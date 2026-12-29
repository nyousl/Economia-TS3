using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Utilities;

namespace Economia.Core
{
    /// <summary>
    /// BankingCore. Modelo de "livro-razao" sobre o dinheiro real do jogo:
    ///   fundo do jogo (Household.FamilyFunds) = soma das contas individuais + fundo da familia.
    /// O fundo da familia nunca e guardado: e sempre derivado (total - soma individual), entao o mod
    /// nao cria nem some com dinheiro; ele so diz de quem e cada parte do total que o jogo ja tem.
    /// Nenhum metodo do jogo e substituido: tudo vem de Household.FamilyFundsChanged e do evento kGotPaid.
    /// </summary>
    public static class Bank
    {
        public const int MaxTransactions = 500;  // linhas do extrato, todas as familias juntas

        private static readonly List<KeyValuePair<Household, Household.FamilyFundsChangedCallback>> sWatches =
            new List<KeyValuePair<Household, Household.FamilyFundsChangedCallback>>();
        private static EventListener sPaidListener;
        private static EventListener sSoldListener;
        // Venda de objeto (inventario, mao do jogo, lojas): o jogo manda kSoldObject e logo depois soma o dinheiro na familia
        // (GameObject.SellBase: NotifySellBase -> SendObjectSoldEvent -> Household.ModifyFamilyFunds), sem GotPaid.
        // Guardamos quem vendeu e, quando o dinheiro sobe no mesmo instante, dividimos como "outras rendas".
        private static Household sSoldHousehold;
        private static SimDescription sSoldSeller;
        private static long sSoldTicks = -1;
        private static int sSuppress;

        // Alguns pagamentos do jogo disparam kGotPaid duas vezes (ferias e aposentadoria em Occupation).
        private static long sLastPaidTicks = -1;
        private static ulong sLastPaidSim;
        private static int sLastPaidAmount;
        private static GotPaidEvent.PayType sLastPaidType;

        public static int Today { get { return SimClock.ElapsedCalendarDays(); } }

        public static string Money(int v) { return "§" + v.ToString("N0"); }

        // ---------------- familias ----------------

        public static bool IsTracked(Household h)
        {
            if (h == null) return false;
            if (h.IsServiceNpcHousehold || h.IsTouristHousehold || h.IsAlienHousehold || h.IsPreviousTravelerHousehold) return false;
            if (h == Household.ActiveHousehold) return true;
            return Store.Settings.IncludeInactiveHouseholds && h.LotHome != null;
        }

        public static List<Household> TrackedHouseholds()
        {
            List<Household> l = new List<Household>();
            foreach (Household h in new List<Household>(Household.sHouseholdList))
            {
                if (IsTracked(h)) l.Add(h);
            }
            return l;
        }

        public static Household FindHousehold(ulong id)
        {
            foreach (Household h in Household.sHouseholdList)
            {
                if (h != null && h.HouseholdId == id) return h;
            }
            return null;
        }

        // ---------------- contas ----------------

        public static SimAccount Account(SimDescription sd, bool create)
        {
            if (sd == null) return null;
            foreach (SimAccount a in Store.Data.Accounts)
            {
                if (a.SimId == sd.SimDescriptionId) return a;
            }
            if (!create) return null;
            SimAccount n = new SimAccount();
            n.SimId = sd.SimDescriptionId;
            n.HouseholdId = sd.Household != null ? sd.Household.HouseholdId : 0;
            Store.Data.Accounts.Add(n);
            return n;
        }

        public static int Personal(SimDescription sd)
        {
            SimAccount a = Account(sd, false);
            return a == null ? 0 : a.Balance;
        }

        /// <summary>Saldo que aparece na tela: o do banco do outro mod, se ele assumiu e informou; senão, o meu.</summary>
        public static int Shown(SimDescription sd)
        {
            int other;
            return BillsApi.Balance(sd, out other) ? other : Personal(sd);
        }

        /// <summary>
        /// De onde o Sim tira para guardar no cofrinho ou na conta conjunta: do que está na mão. Com o banco de outro mod no lugar do
        /// meu a mão não existe, então sai do fundo da família.
        /// </summary>
        public static int Spendable(SimDescription sd)
        {
            if (sd == null || !BillsApi.HandTaken(sd.Household)) return Personal(sd);
            Normalize(sd.Household);
            return FamilyPool(sd.Household);
        }

        /// <summary>O texto que acompanha o valor de Spendable na pergunta.</summary>
        public static string SpendableText(SimDescription sd, int amount)
        {
            return BillsApi.HandTaken(sd.Household) ? Tr.F("Fundo da família: {0}", Money(amount)) : Tr.F("Seu saldo: {0}", Money(amount));
        }

        public static int PersonalSum(Household h)
        {
            int sum = 0;
            foreach (SimAccount a in Store.Data.Accounts)
            {
                if (a.HouseholdId == h.HouseholdId) sum += a.Balance + a.Savings;
            }
            foreach (JointAccount j in Store.Data.Joints)
            {
                if (j.HouseholdId == h.HouseholdId) sum += j.Balance;
            }
            return sum;
        }

        public static int FamilyPool(Household h)
        {
            if (h == null) return 0;
            return Math.Max(0, h.FamilyFunds - PersonalSum(h));
        }

        /// <summary>
        /// Garante a regra do livro-razao: contas seguem o Sim quando ele muda de familia, contas de
        /// Sims mortos ou que sumiram voltam ao fundo da familia, e a soma individual nunca passa do total.
        /// </summary>
        public static void Normalize(Household h)
        {
            if (h == null) return;
            Joints.Validate(h);
            List<SimAccount> mine = new List<SimAccount>();
            foreach (SimAccount a in new List<SimAccount>(Store.Data.Accounts))
            {
                SimDescription sd = SimDescription.Find(a.SimId);
                if (sd == null || sd.IsDead || sd.Household == null)
                {
                    if (a.HouseholdId == h.HouseholdId)
                    {
                        if (a.Balance > 0) AddTxn(h.HouseholdId, a.SimId, "Herança", 0, "Saldo individual voltou ao fundo da família");
                        Store.Data.Accounts.Remove(a);
                    }
                    continue;
                }
                if (a.HouseholdId != sd.Household.HouseholdId && ChildStay.HomeOf(sd) == 0)
                {
                    // Mudou de casa: o jogo ja moveu (ou nao) o dinheiro; o saldo individual segue o Sim
                    // e e recortado abaixo pelo total da nova familia.
                    a.HouseholdId = sd.Household.HouseholdId;
                }
                if (a.HouseholdId == h.HouseholdId) mine.Add(a);
            }

            int total = h.FamilyFunds;
            int sum = 0;
            bool noHand = BillsApi.HandTaken(h);
            foreach (SimAccount a in mine)
            {
                if (noHand && a.Balance > 0)
                {
                    // o banco de outro mod está no lugar do meu: a mão deixa de existir e o dinheiro fica no fundo da família
                    AddTxn(h.HouseholdId, a.SimId, "Transferência", 0, "Sim -> família " + Money(a.Balance));
                    a.Balance = 0;
                }
                if (a.Balance < 0) a.Balance = 0;
                if (a.Savings < 0) a.Savings = 0;
                sum += a.Balance + a.Savings;
            }
            List<JointAccount> myJoints = new List<JointAccount>();
            foreach (JointAccount j in Store.Data.Joints)
            {
                if (j.HouseholdId != h.HouseholdId) continue;
                if (j.Balance < 0) j.Balance = 0;
                myJoints.Add(j);
                sum += j.Balance;
            }
            if (sum <= total) return;

            // Recorta proporcionalmente: a soma individual volta a caber no total do jogo.
            int excess = sum - total;
            foreach (SimAccount a in mine)
            {
                if (excess <= 0) break;
                long cut = (long)excess * a.Balance / Math.Max(1, sum);
                int c = (int)Math.Min(a.Balance, Math.Max(1, cut));
                a.Balance -= c;
            }
            // Arredondamento; se ainda sobrar, o cofrinho e o ultimo a ser recortado
            sum = 0;
            foreach (SimAccount a in mine) sum += a.Balance + a.Savings;
            foreach (JointAccount j in myJoints) sum += j.Balance;
            excess = sum - total;
            foreach (SimAccount a in mine)
            {
                if (excess <= 0) break;
                int c = Math.Min(a.Balance, excess);
                a.Balance -= c;
                excess -= c;
            }
            foreach (SimAccount a in mine)
            {
                if (excess <= 0) break;
                int c = Math.Min(a.Savings, excess);
                a.Savings -= c;
                excess -= c;
            }
            foreach (JointAccount j in myJoints)
            {
                if (excess <= 0) break;
                int c = Math.Min(j.Balance, excess);
                j.Balance -= c;
                excess -= c;
            }
        }

        /// <summary>
        /// Transfere dinheiro de um Sim para outro (mesada, pensao). Na mesma casa o total do jogo nao muda;
        /// em casas diferentes sai de uma e entra na outra. O pagador usa primeiro o proprio saldo.
        /// </summary>
        public static bool Transfer(SimDescription from, SimDescription to, int amount, string kind, string text)
        {
            if (from == null || to == null || amount <= 0) return false;
            Household hf = from.Household, ht = to.Household;
            if (hf == null || ht == null) return false;
            if (hf == ht)
            {
                Normalize(hf);
                SimAccount af = Account(from, true);
                int fromPersonal = Math.Min(af.Balance, amount);
                if (FamilyPool(hf) < amount - fromPersonal) return false;
                af.Balance -= fromPersonal;
                if (!BillsApi.HandTaken(ht))   // sem mão, fica no fundo da família
                    Account(to, true).Balance += amount;
                AddTxn(hf.HouseholdId, from.SimDescriptionId, kind, -amount, text);
                AddTxn(hf.HouseholdId, to.SimDescriptionId, kind, amount, text);
                Normalize(hf);
                return true;
            }
            if (!Withdraw(hf, from, amount, true, kind, text)) return false;
            Deposit(ht, to, amount, amount, kind, text);
            return true;
        }

        /// <summary>Move parte do saldo do Sim para o cofrinho (o total do Sim nao muda).</summary>
        public static int ToSavings(SimDescription sd, int amount)
        {
            SimAccount a = Account(sd, true);
            int v = Math.Max(0, Math.Min(amount, Spendable(sd)));
            a.Balance -= Math.Min(a.Balance, v);
            a.Savings += v;
            if (v > 0 && sd.Household != null) AddTxn(sd.Household.HouseholdId, sd.SimDescriptionId, "Cofrinho", 0, Tr.F("{0} guardou {1}", sd.FirstName, Money(v)));
            return v;
        }

        /// <summary>Tira do cofrinho para o saldo do Sim (o total do Sim nao muda).</summary>
        public static int FromSavings(SimDescription sd, int amount)
        {
            SimAccount a = Account(sd, true);
            int v = Math.Max(0, Math.Min(amount, a.Savings));
            a.Savings -= v;
            if (!BillsApi.HandTaken(sd.Household)) a.Balance += v;
            if (v > 0 && sd.Household != null) AddTxn(sd.Household.HouseholdId, sd.SimDescriptionId, "Cofrinho", 0, Tr.F("{0} tirou {1}", sd.FirstName, Money(v)));
            return v;
        }

        // ---------------- movimentacao feita pelo mod ----------------

        /// <summary>Muda o dinheiro real do jogo sem que o observador trate como compra.</summary>
        public static void ModifyGameFunds(Household h, int delta)
        {
            sSuppress++;
            try { h.ModifyFamilyFunds(delta); }
            finally { sSuppress--; }
        }

        /// <summary>
        /// Entrada de dinheiro de fora (dívida cobrada, pensão, beneficio, emprestimo, saque do cofre). personalShare vai ao Sim.
        /// Com o banco de outro mod no lugar do meu, fica tudo no fundo da família.
        /// </summary>
        public static void Deposit(Household h, SimDescription sd, int amount, int personalShare, string kind, string text)
        {
            if (h == null || amount <= 0) return;
            if (BillsApi.HandTaken(h)) personalShare = 0;
            int before = h.FamilyFunds;
            ModifyGameFunds(h, amount);
            int real = h.FamilyFunds - before;          // o jogo limita a 99.999.999
            if (sd != null && personalShare > 0)
            {
                SimAccount a = Account(sd, true);
                a.Balance += Math.Min(personalShare, real);
            }
            AddTxn(h.HouseholdId, sd != null ? sd.SimDescriptionId : 0, kind, real, text);
            Normalize(h);
        }

        /// <summary>
        /// Saida de dinheiro. Se personalFirst, tira primeiro do saldo do Sim e o resto do fundo da familia;
        /// senao, primeiro da familia e so depois do Sim. Falha (false) se o total do jogo nao cobre.
        /// </summary>
        public static bool Withdraw(Household h, SimDescription sd, int amount, bool personalFirst, string kind, string text)
        {
            if (h == null || amount < 0) return false;
            if (amount == 0) return true;
            Normalize(h);
            if (h.FamilyFunds < amount) return false;

            SimAccount a = sd != null ? Account(sd, false) : null;
            int fromPersonal;
            if (a == null) fromPersonal = 0;
            else if (personalFirst) fromPersonal = Math.Min(a.Balance, amount);
            else fromPersonal = Math.Max(0, amount - FamilyPool(h));
            if (a != null) a.Balance -= Math.Min(a.Balance, fromPersonal);

            ModifyGameFunds(h, -amount);
            AddTxn(h.HouseholdId, sd != null ? sd.SimDescriptionId : 0, kind, -amount, text);
            Normalize(h);
            return true;
        }

        /// <summary>Move dinheiro entre o saldo do Sim e o fundo da familia (o total do jogo nao muda).</summary>
        public static int TransferToFamily(SimDescription sd, int amount)
        {
            SimAccount a = Account(sd, false);
            if (a == null || sd.Household == null) return 0;
            int v = Math.Min(Math.Max(0, amount), a.Balance);
            a.Balance -= v;
            AddTxn(sd.Household.HouseholdId, sd.SimDescriptionId, "Transferência", 0, "Sim -> família " + Money(v));
            return v;
        }

        public static int TransferFromFamily(SimDescription sd, int amount)
        {
            Household h = sd.Household;
            if (h == null || BillsApi.HandTaken(h)) return 0;
            Normalize(h);
            int v = Math.Min(Math.Max(0, amount), FamilyPool(h));
            Account(sd, true).Balance += v;
            AddTxn(h.HouseholdId, sd.SimDescriptionId, "Transferência", 0, "Família -> Sim " + Money(v));
            return v;
        }

        // ---------------- historico ----------------

        /// <summary>
        /// Linha do extrato (todas as familias). Cada linha fica StatementDays dias (padrao 7, em Configuracoes > Geral)
        /// e a lista tem no maximo 500 linhas; passando disso, saem primeiro as linhas das familias que voce nao esta
        /// jogando, para o seu extrato nao sumir. Os resumos do Fundador usam Store.Data.Totals (so da familia jogada).
        /// </summary>
        public static void AddTxn(ulong householdId, ulong simId, string kind, int amount, string text)
        {
            int today = Today;
            Household act = Household.ActiveHousehold;
            ulong actId = act != null ? act.HouseholdId : 0;
            if (householdId == actId) AddTotal(householdId, kind, amount, today);
            Txn t = new Txn();
            t.Day = today;
            t.HouseholdId = householdId;
            t.SimId = simId;
            t.Kind = kind;
            t.Amount = amount;
            t.Text = text ?? "";
            List<Txn> l = Store.Data.Transactions;
            l.Add(t);
            int days = Math.Max(1, Store.Settings.StatementDays);
            l.RemoveAll(delegate (Txn x) { return x == null || today - x.Day >= days; });
            if (l.Count <= MaxTransactions) return;
            for (int i = 0; i < l.Count && l.Count > MaxTransactions; )
            {
                if (l[i].HouseholdId != actId) l.RemoveAt(i); else i++;
            }
            if (l.Count > MaxTransactions) l.RemoveRange(0, l.Count - MaxTransactions);
        }

        public const string GameSpend = "Gastos no jogo", BuildSpend = "Construção e compra";

        /// <summary>
        /// Registro os gastos feitos pelo próprio jogo (compras, serviços, construção), só da família jogada. Uso uma linha por
        /// dia e tipo e vou somando nela, para não encher o extrato.
        /// </summary>
        private static void AddGameSpend(Household h, string kind, int delta)
        {
            if (delta == 0 || h != Household.ActiveHousehold) return;
            List<Txn> l = Store.Data.Transactions;
            for (int i = l.Count - 1; i >= 0 && l[i].Day == Today; i--)
            {
                if (l[i].HouseholdId != h.HouseholdId || l[i].Kind != kind) continue;
                l[i].Amount += delta;
                AddTotal(h.HouseholdId, kind, delta, Today);
                if (l[i].Amount == 0) l.RemoveAt(i);
                return;
            }
            AddTxn(h.HouseholdId, 0, kind, delta, "");
        }

        /// <summary>O papel de conta e pago pelo jogo e ja entrou em "Gastos no jogo": tira de la, para a conta ter a linha dela.</summary>
        public static void TakeFromGameSpend(Household h, int amount)
        {
            List<Txn> l = Store.Data.Transactions;
            for (int i = l.Count - 1; i >= 0 && amount > 0; i--)
            {
                Txn t = l[i];
                if (t.HouseholdId != h.HouseholdId || t.Kind != GameSpend || t.Amount >= 0 || Today - t.Day > 1) continue;
                int c = Math.Min(amount, -t.Amount);
                t.Amount += c;
                amount -= c;
                AddTotal(h.HouseholdId, GameSpend, c, t.Day);
                if (t.Amount == 0) l.RemoveAt(i);
            }
        }

        private static void AddTotal(ulong householdId, string kind, int amount, int today)
        {
            List<Txn> l = Store.Data.Totals;
            int now = Today;
            l.RemoveAll(delegate (Txn x) { return x == null || now - x.Day >= 28; });
            foreach (Txn x in l)
            {
                if (x.Day == today && x.HouseholdId == householdId && x.Kind == kind) { x.Amount += amount; return; }
            }
            Txn s = new Txn();
            s.Day = today;
            s.HouseholdId = householdId;
            s.Kind = kind;
            s.Amount = amount;
            l.Add(s);
        }

        // ---------------- observadores do jogo ----------------

        public static void Attach()
        {
            Detach();
            foreach (Household h in new List<Household>(Household.sHouseholdList))
            {
                if (h == null || h.IsServiceNpcHousehold) continue;
                Household captured = h;
                Household.FamilyFundsChangedCallback cb = delegate (int o, int n) { OnFundsChanged(captured, o, n); };
                h.FamilyFundsChanged += cb;
                sWatches.Add(new KeyValuePair<Household, Household.FamilyFundsChangedCallback>(h, cb));
            }
            sPaidListener = EventTracker.AddListener(EventTypeId.kGotPaid, OnGotPaid);
            sSoldListener = EventTracker.AddListener(EventTypeId.kSoldObject, OnSoldObject);
        }

        public static void Detach()
        {
            foreach (KeyValuePair<Household, Household.FamilyFundsChangedCallback> w in sWatches)
            {
                try { w.Key.FamilyFundsChanged -= w.Value; } catch { }
            }
            sWatches.Clear();
            if (sPaidListener != null)
            {
                try { EventTracker.RemoveListener(sPaidListener); } catch { }
                sPaidListener = null;
            }
            if (sSoldListener != null)
            {
                try { EventTracker.RemoveListener(sSoldListener); } catch { }
                sSoldListener = null;
            }
        }

        public static bool IsWatching(Household h)
        {
            foreach (KeyValuePair<Household, Household.FamilyFundsChangedCallback> w in sWatches)
            {
                if (w.Key == h) return true;
            }
            return false;
        }

        /// <summary>Familias criadas depois do carregamento (mudancas, novas familias).</summary>
        public static void AttachNew()
        {
            foreach (Household h in new List<Household>(Household.sHouseholdList))
            {
                if (h == null || h.IsServiceNpcHousehold || IsWatching(h)) continue;
                Household captured = h;
                Household.FamilyFundsChangedCallback cb = delegate (int o, int n) { OnFundsChanged(captured, o, n); };
                h.FamilyFundsChanged += cb;
                sWatches.Add(new KeyValuePair<Household, Household.FamilyFundsChangedCallback>(h, cb));
            }
        }

        private static void OnFundsChanged(Household h, int oldFunds, int newFunds)
        {
            if (sSuppress > 0) return;
            try
            {
                if (!Store.Settings.Enabled || !IsTracked(h)) return;
                int delta = newFunds - oldFunds;
                bool build = Sims3.Gameplay.Core.LotManager.sIsBuildBuyModeOn;
                if (build) AddGameSpend(h, BuildSpend, delta);          // vender/desfazer no modo compra desconta da mesma linha
                else if (delta < 0) AddGameSpend(h, GameSpend, delta);  // entradas ja sao gravadas por OnGotPaid / OnSoldObject
                if (delta > 0) Taxes.CheckBusinessCollect(h, delta);
                if (delta > 0 && sSoldHousehold == h && sSoldSeller != null && sSoldTicks == SimClock.CurrentTicks)
                {
                    // Dinheiro de venda de objeto: imposto e parte do Sim que vendeu, depois que o jogo terminar a venda.
                    SimDescription seller = sSoldSeller;
                    int amount = delta;
                    sSoldHousehold = null; sSoldSeller = null; sSoldTicks = -1;
                    Sims3.SimIFace.Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate
                    {
                        try { if (seller.Household == h && IsTracked(h)) Taxes.OnIncome(h, seller, amount, SalePay); }
                        catch (Exception ex) { Log.Write("Venda: " + ex.Message); }
                    }));
                }
                // Modo construcao/compra usa o fundo da familia (Normalize so tira das contas se ele acabar).
                if (delta < 0 && Store.Settings.PurchasesPersonalFirst && !BillsApi.HandTaken(h) && !Sims3.Gameplay.Core.LotManager.sIsBuildBuyModeOn)
                {
                    // Gasto feito pelo jogo no modo vivo (compras, servicos...). O Sim ativo paga primeiro.
                    Sim active = Sim.ActiveActor;
                    if (active != null && active.SimDescription != null && active.Household == h)
                    {
                        SimAccount a = Account(active.SimDescription, false);
                        if (a != null && a.Balance > 0)
                        {
                            int take = Math.Min(a.Balance, -delta);
                            a.Balance -= take;
                        }
                    }
                }
                Normalize(h);
            }
            catch (Exception ex)
            {
                Log.Write("OnFundsChanged: " + ex.Message);
            }
        }

        /// <summary>Tipo usado para vendas de objeto sem GotPaid: qualquer kSold* aparece como "Venda" (PayName) e
        /// entra em "Outras rendas: parte do Sim".</summary>
        private const GotPaidEvent.PayType SalePay = GotPaidEvent.PayType.kSoldIngredient;

        private static bool IsSalePay(GotPaidEvent.PayType t)
        {
            return t == GotPaidEvent.PayType.kSoldIngredient || t == GotPaidEvent.PayType.kSoldPainting
                || t == GotPaidEvent.PayType.kSoldRockGem || t == GotPaidEvent.PayType.kSoldInsect
                || t == GotPaidEvent.PayType.kSoldAlchemyItem;
        }

        private static ListenerAction OnSoldObject(Event e)
        {
            try
            {
                if (!Store.Settings.Enabled || Sims3.Gameplay.Core.LotManager.sIsBuildBuyModeOn) return ListenerAction.Keep;
                Sim seller = e.Actor as Sim;
                if (seller == null || seller.SimDescription == null || seller.Household == null) return ListenerAction.Keep;
                if (!IsTracked(seller.Household)) return ListenerAction.Keep;
                // Inseto, pedra, ingrediente, pintura, alquimia: o jogo ja mandou GotPaid neste instante (SoldFor),
                // e essa venda ja foi dividida. Nao dividir de novo.
                if (sLastPaidTicks == SimClock.CurrentTicks && sLastPaidSim == seller.SimDescription.SimDescriptionId
                    && IsSalePay(sLastPaidType)) return ListenerAction.Keep;
                sSoldHousehold = seller.Household;
                sSoldSeller = seller.SimDescription;
                sSoldTicks = SimClock.CurrentTicks;
            }
            catch (Exception ex)
            {
                Log.Write("OnSoldObject: " + ex.Message);
            }
            return ListenerAction.Keep;
        }

        private static ListenerAction OnGotPaid(Event e)
        {
            try
            {
                GotPaidEvent gp = e as GotPaidEvent;
                Sim sim = e.Actor as Sim;
                if (gp == null || sim == null || sim.SimDescription == null) return ListenerAction.Keep;
                if (IsCareerPay(gp.TypeOfPay)) NpcSalary.GamePaid(sim.SimDescription);
                EconomySettings s = Store.Settings;
                if (!s.Enabled) return ListenerAction.Keep;
                SimDescription sd = sim.SimDescription;
                Household h = sd.Household;
                if (!IsTracked(h)) return ListenerAction.Keep;

                int amount = (int)gp.Amount;
                if (amount <= 0) return ListenerAction.Keep;

                long now = SimClock.CurrentTicks;
                if (now == sLastPaidTicks && sd.SimDescriptionId == sLastPaidSim && amount == sLastPaidAmount && gp.TypeOfPay == sLastPaidType)
                {
                    return ListenerAction.Keep;   // evento duplicado do proprio jogo
                }
                sLastPaidTicks = now; sLastPaidSim = sd.SimDescriptionId; sLastPaidAmount = amount; sLastPaidType = gp.TypeOfPay;

                if (IsSalePay(gp.TypeOfPay))
                {
                    // Venda: o jogo manda GotPaid ANTES de somar o dinheiro (SoldFor dentro de NotifySellBase).
                    // Dividir depois que a venda terminar, para o saldo do Sim nao ser cortado pelo total antigo.
                    GotPaidEvent.PayType type = gp.TypeOfPay;
                    Sims3.SimIFace.Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate
                    {
                        try { if (sd.Household == h && IsTracked(h)) Taxes.OnIncome(h, sd, amount, type); }
                        catch (Exception ex) { Log.Write("Venda: " + ex.Message); }
                    }));
                }
                else
                {
                    Taxes.OnIncome(h, sd, amount, gp.TypeOfPay);
                    Moods.Give(sim, Mood.Salary);
                }
            }
            catch (Exception ex)
            {
                Log.Write("OnGotPaid: " + ex.Message);
            }
            return ListenerAction.Keep;
        }

        public static bool IsCareerPay(GotPaidEvent.PayType t)
        {
            return t == GotPaidEvent.PayType.kCareerNormalPay || t == GotPaidEvent.PayType.kCareerBonus
                || t == GotPaidEvent.PayType.kCareerVacationPay;
        }

        public static string PayName(GotPaidEvent.PayType t)
        {
            switch (t)
            {
                case GotPaidEvent.PayType.kCareerNormalPay: return "Salário";
                case GotPaidEvent.PayType.kCareerBonus: return "Bônus";
                case GotPaidEvent.PayType.kCareerRetirementPay: return "Aposentadoria (jogo)";
                case GotPaidEvent.PayType.kCareerVacationPay: return "Férias";
                case GotPaidEvent.PayType.kBookRoyalties: return "Direitos autorais";
                case GotPaidEvent.PayType.kOpportunityReward: return "Recompensa";
                case GotPaidEvent.PayType.kGig: return "Show";
                default: return "Venda";
            }
        }

        /// <summary>Divide uma renda ja creditada pelo jogo: imposto ao cofre, parte ao Sim, resto a familia.</summary>
        public static void SplitIncome(Household h, SimDescription sd, int net, GotPaidEvent.PayType type)
        {
            EconomySettings s = Store.Settings;
            int share;
            if (BillsApi.HandTaken(h)) share = 0;      // outro mod separa a parte do Sim
            else if (IsCareerPay(type))
            {
                if (!s.SalarySplit) share = 0;
                else if (s.SalaryFixedPersonal > 0) share = Math.Min(net, s.SalaryFixedPersonal);
                else share = (int)((long)net * s.SalaryPersonalPct / 100);
            }
            else if (type == GotPaidEvent.PayType.kCareerRetirementPay)
            {
                share = (int)((long)net * s.PensionPersonalPct / 100);
            }
            else
            {
                share = (int)((long)net * s.OtherIncomePersonalPct / 100);
            }
            share = Math.Max(0, Math.Min(share, net));
            JointAccount joint = Joints.Of(sd);
            if (joint != null && joint.SalaryPct > 0 && share > 0)
            {
                int jpart = (int)((long)share * Math.Min(100, joint.SalaryPct) / 100);
                joint.Balance += jpart;
                share -= jpart;
            }
            if (share > 0) Account(sd, true).Balance += share;
            AddTxn(h.HouseholdId, sd.SimDescriptionId, PayName(type), net,
                sd.FullName + ": " + Money(share) + " ao Sim, " + Money(net - share) + " a família");
            Normalize(h);
        }
    }
}
