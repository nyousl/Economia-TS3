using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Vehicles;

namespace Economia.Core
{
    /// <summary>BillsManager: Agua, Energia, Telefone, Internet, Telefone fixo, TV, Gas, IPTU e IPVA, com vencimento, multa, juros e historico.</summary>
    public static class Bills
    {
        public static List<BillRecord> Open(Household h)
        {
            List<BillRecord> l = new List<BillRecord>();
            foreach (BillRecord b in Store.Data.Bills)
            {
                if (!b.Paid && b.HouseholdId == h.HouseholdId && !BillsApi.Paused(b.Kind)) l.Add(b);
            }
            return l;
        }

        public static int OpenTotal(Household h)
        {
            int t = 0;
            foreach (BillRecord b in Open(h)) t += b.Total;
            return t;
        }

        public static int CountVehicles(Household h)
        {
            // Todo veiculo "possuivel" do jogo (IOwnableVehicle: carros, motos, barcos, carro voador...) estacionado no lote,
            // no inventario de cada Sim ou no inventario da familia. Bicicleta e vassoura nao pagam. Cada objeto conta uma vez.
            Dictionary<ulong, bool> seen = new Dictionary<ulong, bool>();
            try
            {
                if (h.LotHome != null)
                    foreach (IOwnableVehicle v in Queries.GetObjects<IOwnableVehicle>(h.LotHome)) Count(v, seen);
                foreach (Sim sim in h.Sims)
                    if (sim != null && sim.Inventory != null)
                        foreach (IOwnableVehicle v in sim.Inventory.FindAll<IOwnableVehicle>(false)) Count(v, seen);
                if (h.SharedFamilyInventory != null && h.SharedFamilyInventory.Inventory != null)
                    foreach (IOwnableVehicle v in h.SharedFamilyInventory.Inventory.FindAll<IOwnableVehicle>(false)) Count(v, seen);
            }
            catch (Exception ex)
            {
                Log.Write("CountVehicles: " + ex.Message);
            }
            return seen.Count;
        }

        private static void Count(IOwnableVehicle v, Dictionary<ulong, bool> seen)
        {
            GameObject go = v as GameObject;
            if (go == null || go.HasBeenDestroyed) return;
            seen[go.ObjectId.Value] = true;
        }

        /// <summary>Tem pelo menos um objeto desse tipo no lote da familia?</summary>
        private static bool Has<T>(Household h) where T : class
        {
            try { return h.LotHome != null && Queries.GetObjects<T>(h.LotHome).Length > 0; }
            catch (Exception ex) { Log.Write("Has: " + ex.Message); return false; }
        }

        /// <summary>Contas de servico sobem com o dinheiro da familia: +WealthScalePct% a cada WealthScaleStep em fundos, ate o teto.</summary>
        public static int Scaled(Household h, int amount)
        {
            EconomySettings s = Store.Settings;
            if (!s.WealthScaleEnabled || s.WealthScaleStep <= 0) return amount;
            long steps = Math.Max(0, h.FamilyFunds) / s.WealthScaleStep;
            long pct = Math.Min(Math.Max(0, s.WealthScaleMax), steps * Math.Max(0, s.WealthScalePct));
            return (int)(amount + (long)amount * pct / 100);
        }

        /// <summary>Valor que a conta deste tipo teria se fosse emitida agora (mesmas regras de Daily). 0 se nao se aplica.</summary>
        public static int Projected(Household h, string kind)
        {
            EconomySettings s = Store.Settings;
            if (!s.BillsEnabled || h == null || h.LotHome == null) return 0;
            int n = h.NumMembers, v = 0;
            switch (kind)
            {
                case "Água": v = s.WaterEnabled ? Scaled(h, s.WaterBase + s.WaterPerSim * n) : 0; break;
                case "Energia": v = s.PowerEnabled ? Scaled(h, s.PowerBase + s.PowerPerSim * n) : 0; break;
                case "Telefone": v = s.PhoneEnabled ? Scaled(h, s.PhonePerSim * n) : 0; break;
                case "Internet": v = s.InternetEnabled && Has<Sims3.Gameplay.Objects.Electronics.Computer>(h) ? Scaled(h, s.InternetPrice) : 0; break;
                case "Telefone fixo": v = s.LandlineEnabled && Has<Sims3.Gameplay.Objects.Electronics.PhoneHome>(h) ? Scaled(h, s.LandlinePrice) : 0; break;
                case "Gás encanado": v = s.GasEnabled && (Has<Sims3.Gameplay.Objects.Appliances.Stove>(h) || Has<Sims3.Gameplay.Objects.Appliances.Grill>(h)) ? Scaled(h, s.GasPrice) : 0; break;
                case "Assinatura de TV": v = s.TvEnabled && Has<Sims3.Gameplay.Objects.Electronics.TV>(h) ? Scaled(h, s.TvPrice) : 0; break;
                case "IPTU": v = s.IptuEnabled ? (int)((long)h.LotHome.Cost * s.IptuRatex10 / 1000) : 0; break;
                case "IPVA": v = s.IpvaEnabled ? CountVehicles(h) * s.IpvaPerVehicle : 0; break;
            }
            return v < Math.Max(0, s.MinimumBill) ? 0 : v;
        }

        /// <summary>Quanto do ciclo atual ja passou (0 a 1): a estimativa cresce dia a dia ate o valor real, que chega com a conta.</summary>
        public static float CycleProgress(Household h, out int daysLeft)
        {
            EconomySettings s = Store.Settings;
            int today = Bank.Today;
            HouseholdState st = Store.State(h.HouseholdId);
            bool weekly = s.BillWeekday >= 0 && s.BillWeekday <= 6;
            int period, elapsed;
            if (weekly)
            {
                period = 7;
                int dow = Sims3.Gameplay.Utilities.SimClock.DayToInt(Sims3.Gameplay.Utilities.SimClock.CurrentDayOfWeek);
                int since = (dow - s.BillWeekday + 7) % 7;
                elapsed = since == 0 ? (st.LastBillDay == today ? 0 : 7) : since;
            }
            else
            {
                period = Math.Max(1, s.BillIntervalDays);
                elapsed = st.LastBillDay < 0 ? 0 : Math.Min(period, today - st.LastBillDay);
            }
            daysLeft = Math.Max(0, period - elapsed);
            return Math.Max(0f, Math.Min(1f, (float)elapsed / period));
        }

        /// <summary>
        /// Cobranca avulsa sem dinheiro na hora (ex.: transporte): soma numa conta em aberto do mesmo tipo emitida hoje
        /// ou abre uma nova, com o prazo normal de pagamento (depois multa e Repoman como as outras contas).
        /// </summary>
        public static void AddCharge(Household h, string kind, int amount)
        {
            if (h == null || amount <= 0) return;
            int today = Bank.Today;
            foreach (BillRecord r in Store.Data.Bills)
            {
                if (!r.Paid && r.HouseholdId == h.HouseholdId && r.Kind == kind && r.IssuedDay == today) { r.Amount += amount; return; }
            }
            BillRecord b = new BillRecord();
            b.Id = Store.NewId();
            b.HouseholdId = h.HouseholdId;
            b.Kind = kind;
            b.Amount = amount;
            b.IssuedDay = today;
            b.DueDay = today + Math.Max(0, Store.Settings.BillDueDays);
            b.ToVault = false;
            Store.Data.Bills.Add(b);
        }

        private static void Issue(Household h, string kind, int amount, bool toVault, int today)
        {
            if (amount < Math.Max(0, Store.Settings.MinimumBill)) return;
            BillRecord b = new BillRecord();
            b.Id = Store.NewId();
            b.HouseholdId = h.HouseholdId;
            b.Kind = kind;
            b.Amount = amount;
            b.IssuedDay = today;
            b.DueDay = today + Math.Max(0, Store.Settings.BillDueDays);
            b.ToVault = toVault;
            Store.Data.Bills.Add(b);
        }

        public static void Daily(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            HouseholdState st = Store.State(h.HouseholdId);

            // Outro mod controla as contas da semana: as minhas em aberto ficam paradas (o prazo anda junto) e não gero novas.
            if (BillsApi.Taken)
            {
                foreach (BillRecord b in Store.Data.Bills)
                    if (!b.Paid && b.HouseholdId == h.HouseholdId && BillsApi.Paused(b.Kind)) b.DueDay++;
                st.LastBillDay = today;
            }

            // 1) Emissao
            if (!BillsApi.Taken && s.BillsEnabled && h.LotHome != null)
            {
                bool weekly = s.BillWeekday >= 0 && s.BillWeekday <= 6;
                bool issueNow;
                if (weekly)
                {
                    // Toda semana no dia escolhido (padrao: segunda), como a conta semanal do proprio jogo.
                    int dow = Sims3.Gameplay.Utilities.SimClock.DayToInt(Sims3.Gameplay.Utilities.SimClock.CurrentDayOfWeek);
                    issueNow = dow == s.BillWeekday && st.LastBillDay != today;
                }
                else if (st.LastBillDay < 0) { st.LastBillDay = today; issueNow = false; }    // primeira cobranca so depois de um ciclo
                else issueNow = today - st.LastBillDay >= Math.Max(1, s.BillIntervalDays);
                if (issueNow) IssueAll(h, today);
            }

            // 2) Familias que voce nao esta jogando: pagam sozinhas, sem papel no correio, sem multa e sem Repoman.
            if (h != Household.ActiveHousehold)
            {
                PayNpc(h, today);
                return;
            }

            // 2b) Pagar contas automaticamente (opcao): paga tudo o que der, do fundo da familia
            if (s.AutoPayBills) AutoPay(h);

            Late(h, today);
        }

        /// <summary>Paga sozinho as contas em aberto (opcao "Pagar contas automaticamente").</summary>
        public static void AutoPay(Household h)
        {
            if (h == null || OpenTotal(h) <= 0) return;
            int paid;
            int n = PayAll(h, null, out paid);
            int left = OpenTotal(h);
            if (h != Household.ActiveHousehold) return;
            if (n > 0)
                Ui.Notify(Tr.F("Pagamento automático: {0} conta(s) paga(s), {1}{2}", n, Bank.Money(paid),
                    (left > 0 ? Tr.F(". Faltou dinheiro para {0}.", Bank.Money(left)) : ".")), Note.Bills);
            else
                Ui.Notify(Tr.F("Pagamento automático: falta dinheiro para pagar as contas ({0}).", Bank.Money(left)), Note.Bills);
        }

        /// <summary>Emite as contas da semana agora (dia de contas; tambem usado pelo comando de teste).</summary>
        public static void IssueAll(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            HouseholdState st = Store.State(h.HouseholdId);
            if (h.LotHome == null || BillsApi.Taken) return;
                {
                    st.LastBillDay = today;
                    int n = h.NumMembers;
                    int issued = 0, sum = 0;
                    int before = Store.Data.Bills.Count;
                    if (s.WaterEnabled) Issue(h, "Água", Scaled(h, s.WaterBase + s.WaterPerSim * n), s.UtilitiesToVault, today);
                    if (s.PowerEnabled) Issue(h, "Energia", Scaled(h, s.PowerBase + s.PowerPerSim * n), s.UtilitiesToVault, today);
                    if (s.PhoneEnabled) Issue(h, "Telefone", Scaled(h, s.PhonePerSim * n), s.UtilitiesToVault, today);
                    if (s.InternetEnabled && Has<Sims3.Gameplay.Objects.Electronics.Computer>(h)) Issue(h, "Internet", Scaled(h, s.InternetPrice), s.UtilitiesToVault, today);
                    if (s.LandlineEnabled && Has<Sims3.Gameplay.Objects.Electronics.PhoneHome>(h)) Issue(h, "Telefone fixo", Scaled(h, s.LandlinePrice), s.UtilitiesToVault, today);
                    if (s.GasEnabled && (Has<Sims3.Gameplay.Objects.Appliances.Stove>(h) || Has<Sims3.Gameplay.Objects.Appliances.Grill>(h))) Issue(h, "Gás encanado", Scaled(h, s.GasPrice), s.UtilitiesToVault, today);
                    if (s.TvEnabled && Has<Sims3.Gameplay.Objects.Electronics.TV>(h)) Issue(h, "Assinatura de TV", Scaled(h, s.TvPrice), s.UtilitiesToVault, today);
                    if (s.IptuEnabled) Issue(h, "IPTU", (int)((long)h.LotHome.Cost * s.IptuRatex10 / 1000), true, today);
                    if (s.IpvaEnabled) Issue(h, "IPVA", CountVehicles(h) * s.IpvaPerVehicle, true, today);
                    List<BillRecord> fresh = new List<BillRecord>();
                    for (int i = before; i < Store.Data.Bills.Count; i++) { issued++; sum += Store.Data.Bills[i].Amount; fresh.Add(Store.Data.Bills[i]); }
                    MailBills.Deliver(h, fresh);
                    bool mailed = fresh.Count > 0 && fresh[0].MailBillId != 0;
                    if (issued > 0 && h == Household.ActiveHousehold)
                    {
                        if (mailed)
                            Ui.Notify(Tr.F("{0} conta(s) emitida(s): {1}. O carteiro vai deixar o papel da conta no correio: pague no correio em até 3 dias, senão o Repoman vem. Também dá para pagar em BankruptSim.", issued, Bank.Money(sum)), Note.Bills);
                        else
                            Ui.Notify(Tr.F("{0} conta(s) chegaram: {1}. Vencimento em {2} dia(s). Pague clicando na caixa de correio (Contas e impostos) ou no computador/celular (BankruptSim).", issued, Bank.Money(sum), s.BillDueDays), Note.Bills);
                    }
                }
        }

        /// <summary>Atraso das contas da familia jogada: multa, juros, debito automatico, lembretes e Repoman.</summary>
        public static void Late(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            // 3) Atraso: multa uma vez, juros por dia, debito automatico (um aviso so para todas)
            int debited = 0, debitedSum = 0;
            foreach (BillRecord b in Open(h))
            {
                if (today <= b.DueDay) continue;
                if (!b.FineApplied)
                {
                    b.FineApplied = true;
                    b.Penalty += (int)((long)b.Amount * s.BillFinePct / 100);
                }
                b.Penalty += (int)((long)b.Amount * s.BillInterestPerDayx10 / 1000);
                if (b.MailBillId != 0) continue;     // papel no correio: o proprio jogo chama o Repoman no 3o dia
                if (s.AutoDebitAfterLateDays > 0 && today - b.DueDay >= s.AutoDebitAfterLateDays)
                {
                    int t = b.Total;
                    bool ok;
                    Quiet = true;
                    try { ok = Pay(b, null); } finally { Quiet = false; }
                    if (ok) { debited++; debitedSum += t; }
                }
            }
            if (debited > 0 && h == Household.ActiveHousehold)
                Ui.Notify(Tr.F("{0} conta(s) atrasada(s) paga(s) com o dinheiro da família: {1}.", debited, Bank.Money(debitedSum)), Note.Bills);

            Remind(h, today);
            SendToRepo(h, today);
            Stress(h, today);
        }

        /// <summary>
        /// Contas de uma familia que voce nao esta jogando (como o "UnifiedBilling" do NRaas StoryProgression Money):
        /// o valor sai direto do fundo da familia no dia em que a conta chega e vai todo para o cofre do governo.
        /// Faltando dinheiro, paga o que tiver e o resto fica aberto, sem multa nem juros, pago nos dias seguintes.
        /// </summary>
        private static void PayNpc(Household h, int today)
        {
            foreach (BillRecord b in Open(h))
            {
                if (h.FamilyFunds <= 0) return;
                if (b.MailBillId != 0) continue;   // papel no correio de quando a familia era jogada: fica para o correio
                int want = b.Total;
                int before = h.FamilyFunds;
                Bank.ModifyGameFunds(h, -Math.Min(want, before));
                int paid = before - h.FamilyFunds;
                if (paid <= 0) return;
                Store.Data.VaultBalance += paid;
                Bank.AddTxn(h.HouseholdId, 0, "Conta " + b.Kind, -paid, paid < want ? Tr.F("Falta {0}", Bank.Money(want - paid)) : "Conta #" + b.Id);
                if (paid >= want)
                {
                    b.Paid = true;
                    b.PaidDay = today;
                }
                else
                {
                    int left = want - paid;
                    b.Penalty = Math.Min(b.Penalty, left);
                    b.Amount = left - b.Penalty;
                }
            }
        }

        /// <summary>Moodlets de divida: conta vencida deixa a casa endividada; muitas contas abertas dao preocupacao.</summary>
        private static void Stress(Household h, int today)
        {
            if (h != Household.ActiveHousehold) return;
            List<BillRecord> open = Open(h);
            bool late = false;
            foreach (BillRecord b in open) { if (today > b.DueDay) late = true; }
            if (late) Moods.GiveAll(h, Mood.InDebt);
            if (open.Count >= 3) Moods.GiveAll(h, Mood.BillStress);
        }

        /// <summary>Junto todas as contas que estão vencendo em um aviso só, e só para a família que está sendo jogada.</summary>
        private static void Remind(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            if (!s.BillReminders || h != Household.ActiveHousehold) return;
            int n = 0, sum = 0, d = int.MaxValue;
            foreach (BillRecord b in Open(h))
            {
                if (b.Reminded || b.DueDay - today > s.BillReminderDays) continue;
                b.Reminded = true;
                n++;
                sum += b.Total;
                d = Math.Min(d, b.DueDay - today);
            }
            if (n == 0) return;
            string total = Bank.Money(sum);
            Ui.Notify(d > 0 ? Tr.F("Suas contas vencem em {0} dia(s): {1} conta(s), total {2}. Pague na caixa de correio.", d, n, total)
                : d == 0 ? Tr.F("Suas contas vencem HOJE: {0} conta(s), total {1}. Pague na caixa de correio.", n, total)
                : Tr.F("Você tem contas atrasadas: {0} conta(s), total {1}. Pague na caixa de correio.", n, total));
        }

        /// <summary>
        /// Conta muito atrasada vira divida ativa: o valor entra em Household.DelinquentFunds e o Repoman do jogo
        /// (Repoman.Instance.MakeServiceRequest) vem: se a familia tem dinheiro ele cobra o valor, senao retoma objetos ate cobrir a divida.
        /// So vale para a familia jogada, porque o Repoman so existe no lote ativo.
        /// </summary>
        private static void SendToRepo(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            if (!s.RepoEnabled || h != Household.ActiveHousehold || h.LotHome == null) return;
            int debt = 0;
            string kinds = "";
            foreach (BillRecord b in Open(h))
            {
                if (b.MailBillId != 0 || today - b.DueDay < Math.Max(1, s.RepoAfterLateDays)) continue;
                debt += b.Total;
                kinds += (kinds.Length > 0 ? ", " : "") + b.Kind;
                b.ToRepo = true;
                b.Paid = true;
                b.PaidDay = today;
                Bank.AddTxn(h.HouseholdId, 0, "Dívida ativa", 0, "Conta " + b.Kind + " de " + Bank.Money(b.Total) + " entregue ao Repoman");
            }
            if (debt <= 0) return;
            try
            {
                Sims3.Gameplay.Services.Repoman repo = Sims3.Gameplay.Services.Repoman.Instance;
                if (repo == null)
                {
                    // Sem Repoman neste mundo: cobra direto o que der.
                    int take = Math.Min(debt, h.FamilyFunds);
                    if (take > 0) Bank.ModifyGameFunds(h, -take);
                    Ui.Notify(Tr.F("Contas muito atrasadas ({0}) foram cobradas: {1}.", kinds, Bank.Money(take)), Note.Bills);
                    return;
                }
                h.DelinquentFunds += debt;
                Moods.GiveAll(h, Mood.Repo);
                if (!repo.IsServiceRequested(h.LotHome) && !repo.IsAnySimAssignedToLot(h.LotHome))
                {
                    repo.MakeServiceRequest(h.LotHome, true, Sims3.SimIFace.ObjectGuid.InvalidObjectGuid);
                }
                Ui.Notify(Tr.F("Contas muito atrasadas ({0}, {1}). O Repoman foi chamado: ele cobra o dinheiro ou leva objetos da casa até cobrir a dívida.", kinds, Bank.Money(debt)), Note.Bills);
            }
            catch (Exception ex)
            {
                Log.Write("Repo: " + ex.Message);
            }
        }

        /// <summary>Paga uma conta. payer pode ser null (debito da familia).</summary>
        public static bool Pay(BillRecord b, SimDescription payer)
        {
            if (b == null || b.Paid) return true;
            Household h = Bank.FindHousehold(b.HouseholdId);
            if (h == null) return false;
            int total = b.Total;
            bool personalFirst = payer != null && Store.Settings.BillsPersonalFirst;
            if (!Bank.Withdraw(h, payer, total, personalFirst, "Conta " + b.Kind, "Conta #" + b.Id + (b.Penalty > 0 ? " (com " + Bank.Money(b.Penalty) + " de multa/juros)" : "")))
            {
                return false;
            }
            if (b.ToVault) Store.Data.VaultBalance += total;
            b.Paid = true;
            b.PaidDay = Bank.Today;
            if (payer != null && Open(h).Count == 0) Moods.Give(payer, Mood.BillsOk);
            if (b.MailBillId != 0) MailBills.Sync(h);
            if (!Quiet && h == Household.ActiveHousehold)
                Ui.Notify(Tr.F("{0} pagou a conta de {1} ({2}).", (payer != null ? payer.FirstName : Tr.T("A família")), b.Kind, Bank.Money(total)), Note.Bills);
            return true;
        }

        /// <summary>Paga todas as contas em aberto, da mais antiga para a mais nova. Retorna quantas pagou.</summary>
        /// <summary>Durante PayAll um aviso por conta seria demais: quem chama mostra o total.</summary>
        public static bool Quiet;

        public static int PayAll(Household h, SimDescription payer, out int paidTotal)
        {
            paidTotal = 0;
            int n = 0;
            List<BillRecord> open = Open(h);
            open.Sort(delegate (BillRecord x, BillRecord y) { return x.DueDay.CompareTo(y.DueDay); });
            Quiet = true;
            try
            {
                foreach (BillRecord b in open)
                {
                    int t = b.Total;
                    if (!Pay(b, payer)) break;
                    paidTotal += t;
                    n++;
                }
            }
            finally { Quiet = false; }
            return n;
        }

        /// <summary>Remove do save contas pagas muito antigas (mantem as ultimas para o historico).</summary>
        public static void Prune(int today)
        {
            Store.Data.Bills.RemoveAll(delegate (BillRecord b) { return b.Paid && today - b.PaidDay > 56; });
        }
    }
}
