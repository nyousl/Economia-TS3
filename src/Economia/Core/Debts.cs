using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>
    /// Dividas entre Sims: Cobrar dinheiro, Emprestar dinheiro e Pedir dinheiro emprestado. Sem juros, ate 3 parcelas diarias.
    /// O dinheiro nunca e criado: sai da conta de um Sim (ou do fundo da familia dele) e entra na do outro (Bank.Transfer).
    /// </summary>
    public static class Debts
    {
        private static readonly Random Rnd = new Random();

        private static string N(SimDescription sd) { return sd == null ? "?" : sd.FullName; }

        public static int MaxParcels { get { return Math.Max(1, Math.Min(3, Store.Settings.DebtMaxInstallments)); } }

        public static DebtRecord Find(SimDescription creditor, SimDescription debtor)
        {
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (!d.Done && d.CreditorId == creditor.SimDescriptionId && d.DebtorId == debtor.SimDescriptionId) return d;
            }
            return null;
        }

        /// <summary>Quanto o Sim consegue dar agora (saldo proprio + fundo da familia).</summary>
        public static int Available(SimDescription sd)
        {
            if (sd.Household == null) return 0;
            return Bank.Personal(sd) + Bank.FamilyPool(sd.Household);
        }

        /// <summary>Quem decide: Sim da familia ativa responde pelo jogador (pergunta); os outros decidem sozinhos.</summary>
        private static bool Accepts(SimDescription decider, string question)
        {
            if (decider.Household == Household.ActiveHousehold) return Ui.Confirm(question, Tr.T("Aceitar"), Tr.T("Recusar"));
            return Rnd.Next(100) >= Math.Max(0, Math.Min(100, Store.Settings.DebtRefusePct));
        }

        private static bool Ok(SimDescription a, SimDescription b)
        {
            return Store.Settings.Enabled && !Store.Settings.DebtsOff && a != null && b != null && a != b && a.Household != null && b.Household != null;
        }

        private static DebtRecord New(SimDescription creditor, SimDescription debtor, int amount, int parcels)
        {
            DebtRecord d = new DebtRecord();
            d.Id = Store.NewId();
            d.CreditorId = creditor.SimDescriptionId;
            d.DebtorId = debtor.SimDescriptionId;
            d.Original = amount;
            d.Remaining = amount;
            d.InstallmentsLeft = parcels;
            d.Installment = (amount + parcels - 1) / parcels;
            d.StartDay = Bank.Today;
            d.NextDueDay = Bank.Today + 1;
            Store.Data.Debts.Add(d);
            return d;
        }

        private static bool Ask(string title, string what, int max, out int amount, out int parcels)
        {
            parcels = 1; amount = 0;
            if (!Ui.AskInt(title, what, Math.Min(100, max), 1, max, out amount)) return false;
            return Ui.AskInt(title, Tr.F("Em quantas parcelas diárias? (1 a {0})", MaxParcels), 1, 1, MaxParcels, out parcels);
        }

        /// <summary>Emprestar dinheiro: o credor (ator) entrega agora; o devedor (alvo) paga em parcelas.</summary>
        public static void Lend(SimDescription creditor, SimDescription debtor)
        {
            if (!Ok(creditor, debtor)) return;
            if (Find(creditor, debtor) != null) { Ui.Show(Tr.T("Emprestar dinheiro"), Tr.F("{0} ainda deve a você. Espere quitar antes de emprestar de novo.", N(debtor))); return; }
            int max = Available(creditor);
            if (max <= 0) { Ui.Show(Tr.T("Emprestar dinheiro"), Tr.T("Você não tem dinheiro disponível.")); return; }
            int amount, parcels;
            if (!Ask("Emprestar a " + N(debtor), "Quanto emprestar?", max, out amount, out parcels)) return;
            if (!Accepts(debtor, N(creditor) + " oferece emprestar " + Bank.Money(amount) + " em " + parcels + " parcela(s) diária(s)."))
            {
                Ui.Show(Tr.T("Emprestar dinheiro"), Tr.F("{0} recusou o empréstimo.", N(debtor))); return;
            }
            if (!Bank.Transfer(creditor, debtor, amount, "Empréstimo entre Sims", N(creditor) + " emprestou a " + N(debtor))) { Ui.Show(Tr.T("Emprestar dinheiro"), Tr.T("Não foi possível transferir o dinheiro.")); return; }
            DebtRecord d = New(creditor, debtor, amount, parcels);
            Moods.Give(debtor, Mood.FriendHelp);
            Ui.Show(Tr.T("Emprestar dinheiro"), Tr.F("{0} recebeu {1} e pagará {2} por dia, em {3} parcela(s).", N(debtor), Bank.Money(amount), Bank.Money(d.Installment), parcels));
        }

        /// <summary>Pedir dinheiro emprestado: o devedor (ator) pede; o credor (alvo) decide e entrega.</summary>
        public static void Borrow(SimDescription debtor, SimDescription creditor)
        {
            if (!Ok(creditor, debtor)) return;
            if (Find(creditor, debtor) != null) { Ui.Show(Tr.T("Pedir emprestado"), Tr.F("Você ainda deve a {0}.", N(creditor))); return; }
            int max = Available(creditor);
            if (max <= 0) { Ui.Show(Tr.T("Pedir emprestado"), Tr.F("{0} não tem dinheiro disponível.", N(creditor))); return; }
            int amount, parcels;
            if (!Ask("Pedir a " + N(creditor), "Quanto pedir emprestado?", max, out amount, out parcels)) return;
            if (!Accepts(creditor, N(debtor) + " pede " + Bank.Money(amount) + " emprestados, em " + parcels + " parcela(s) diária(s)."))
            {
                Moods.Give(debtor, Mood.BorrowRefused);
                Ui.Show(Tr.T("Pedir emprestado"), Tr.F("{0} recusou o pedido.", N(creditor))); return;
            }
            if (!Bank.Transfer(creditor, debtor, amount, "Empréstimo entre Sims", N(creditor) + " emprestou a " + N(debtor))) { Ui.Show(Tr.T("Pedir emprestado"), Tr.T("Não foi possível transferir o dinheiro.")); return; }
            DebtRecord d = New(creditor, debtor, amount, parcels);
            Moods.Give(debtor, Mood.FriendHelp);
            Ui.Show(Tr.T("Pedir emprestado"), Tr.F("Você recebeu {0} de {1}. Pagará {2} por dia.", Bank.Money(amount), N(creditor), Bank.Money(d.Installment)));
        }

        /// <summary>Cobrar dinheiro: se ja existe divida, cobra a parcela agora; senao propoe uma nova cobranca (sem repetir).</summary>
        public static void Charge(SimDescription creditor, SimDescription debtor)
        {
            if (!Ok(creditor, debtor)) return;
            DebtRecord d = Find(creditor, debtor);
            if (d != null)
            {
                if (!Accepts(debtor, Tr.F("{0} cobra {1} (restam {2}).", N(creditor), Bank.Money(NextParcel(d)), Bank.Money(d.Remaining))))
                {
                    if (debtor.Household != Household.ActiveHousehold) Calote(creditor, debtor);
                    else Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} não quis pagar agora.", N(debtor)));
                    return;
                }
                int before = d.Remaining;
                if (Pay(d)) Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} pagou {1} a {2}{3}", N(debtor), Bank.Money(before - d.Remaining), N(creditor), (d.Done ? Tr.T(". Dívida quitada!") : Tr.F(". Restam {0}.", Bank.Money(d.Remaining)))));
                else Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} e a família dele(a) estão sem dinheiro agora (restam {1}).", N(debtor), Bank.Money(d.Remaining)));
                return;
            }
            // Cobrar e so o valor (parcelas sao so de emprestimo). Quem aceita paga na hora com o que tiver (saldo + fundo da
            // familia); o que faltar fica como divida, cobrada todo dia ate quitar.
            int amount;
            if (!Ui.AskInt(Tr.F("Cobrar de {0}", N(debtor)), Tr.T("Quanto cobrar?"), 100, 1, 10000, out amount)) return;
            if (!Accepts(debtor, Tr.F("{0} cobra {1}.", N(creditor), Bank.Money(amount))))
            {
                Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} recusou a cobrança.", N(debtor))); return;
            }
            DebtRecord n = New(creditor, debtor, amount, 1);
            Pay(n);
            int paid = amount - n.Remaining;
            if (n.Done)
                Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} pagou {1} a {2}.", N(debtor), Bank.Money(paid), N(creditor)));
            else if (paid > 0)
                Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} pagou {1} agora, tudo o que tinha. Os {2} que faltam serão cobrados todo dia até quitar.", N(debtor), Bank.Money(paid), Bank.Money(n.Remaining)));
            else
                Ui.Show(Tr.T("Cobrar dinheiro"), Tr.F("{0} aceitou, mas a família dele(a) está sem dinheiro agora. Os {1} serão cobrados todo dia até quitar.", N(debtor), Bank.Money(n.Remaining)));
        }

        /// <summary>
        /// Calote de um Sim nao controlado: o credor ganha o moodlet e escolhe brigar (interacao "Fight!" do jogo, cancelavel),
        /// chamar a policia (o devedor e levado para casa, sem outra consequencia) ou deixar para la. A divida continua valendo.
        /// </summary>
        private static void Calote(SimDescription creditor, SimDescription debtor)
        {
            Moods.Give(creditor, Mood.Calote);
            List<string> names = new List<string>();
            names.Add("Brigar com " + N(debtor));
            names.Add("Chamar a polícia");
            names.Add("Deixar para lá");
            int pick = Ui.Pick(Tr.T("Levei um calote"), names, null, Tr.T("Escolher"), Tr.T("Deixar para lá"));
            Sim a = creditor.CreatedSim, b = debtor.CreatedSim;
            if (pick == 0 && a != null && b != null)
            {
                try { Sim.ForceSocial(a, b, "Fight!", Sims3.Gameplay.Interactions.InteractionPriorityLevel.UserDirected, true); }
                catch (Exception ex) { Log.Write("Calote briga: " + ex.Message); }
            }
            else if (pick == 1 && b != null)
            {
                try
                {
                    Ui.Show(Tr.T("Polícia"), Tr.F("A polícia levou {0} para casa. A dívida continua valendo.", N(debtor)));
                    b.SetToResetAndSendHome();
                }
                catch (Exception ex) { Log.Write("Calote policia: " + ex.Message); }
            }
        }

        /// <summary>Valor da proxima parcela (a ultima leva o resto).</summary>
        public static int NextParcel(DebtRecord d)
        {
            return d.InstallmentsLeft <= 1 ? d.Remaining : Math.Min(d.Installment, d.Remaining);
        }

        /// <summary>Texto da parcela para as listas de contas: "Dívida com Fulano - parcela 2 de 3 - vence amanhã".</summary>
        public static string ParcelText(DebtRecord d, SimDescription db, SimDescription cr)
        {
            int total = d.Installment > 0 ? Math.Max(d.InstallmentsLeft, (d.Original + d.Installment - 1) / d.Installment) : d.InstallmentsLeft;
            int num = total - d.InstallmentsLeft + 1;
            int days = d.NextDueDay - Bank.Today;
            string when = days > 1 ? Tr.F("vence em {0} dias", days) : days == 1 ? Tr.T("vence amanhã") : days == 0 ? Tr.T("vence hoje") : Tr.T("ATRASADA");
            return Tr.F("{0} deve a {1} - parcela {2} de {3} - {4}", (db != null ? db.FirstName : "?"), (cr != null ? cr.FullName : "?"), num, total, when);
        }

        /// <summary>Parcelas que a familia deve, em texto (para a janela de contas e avisos).</summary>
        public static string HouseholdParcels(Household h, out int sum)
        {
            sum = 0;
            string t = "";
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (d.Done) continue;
                SimDescription db = SimDescription.Find(d.DebtorId);
                if (db == null || db.Household != h) continue;
                int p = NextParcel(d);
                sum += p;
                t += (t.Length > 0 ? "; " : "") + ParcelText(d, db, SimDescription.Find(d.CreditorId)) + ": " + Bank.Money(p);
            }
            return t;
        }

        /// <summary>Paga a proxima parcela. Falha (sem dinheiro) nao altera nada.</summary>
        public static bool Pay(DebtRecord d)
        {
            SimDescription cr = SimDescription.Find(d.CreditorId), db = SimDescription.Find(d.DebtorId);
            if (cr == null || db == null || cr.Household == null || db.Household == null) { d.Done = true; return false; }
            int amt = d.InstallmentsLeft <= 1 ? d.Remaining : Math.Min(d.Installment, d.Remaining);
            if (amt <= 0) { d.Done = true; return true; }
            // Paga com o saldo do Sim e, se faltar, com o fundo da familia dele. Sem o valor inteiro, paga o que tiver
            // (o resto continua na divida e e cobrado de novo amanha).
            Bank.Normalize(db.Household);
            int pay = Math.Min(amt, Available(db));
            if (pay <= 0) return false;
            if (!Bank.Transfer(db, cr, pay, "Pagamento de dívida", N(db) + " pagou a " + N(cr))) return false;
            d.Remaining -= pay;
            if (pay >= amt && d.InstallmentsLeft > 1) d.InstallmentsLeft--;
            d.NextDueDay = Bank.Today + 1;
            if (d.Remaining <= 0) { d.Remaining = 0; d.InstallmentsLeft = 0; d.Done = true; Moods.Give(cr, Mood.DebtPaid); }
            return true;
        }

        /// <summary>
        /// Todo dia (uma vez, para todas as familias, inclusive as nao jogadas): cobra as parcelas vencidas.
        /// Antes so rodava para as familias acompanhadas pelo banco, e a divida de um Sim de fora nunca era cobrada.
        /// </summary>
        public static void DailyAll(int today)
        {
            if (Store.Settings.DebtsOff) return;
            List<DebtRecord> list = new List<DebtRecord>(Store.Data.Debts);
            foreach (DebtRecord d in list)
            {
                if (d.Done || d.NextDueDay > today) continue;
                SimDescription db = SimDescription.Find(d.DebtorId), cr = SimDescription.Find(d.CreditorId);
                // Aba Automatico desligada: o devedor jogado paga na caixa de correio; o mod so avisa uma vez por dia.
                if (!Store.Settings.AutoPayDebts && Active(db))
                {
                    if (d.LastNoticeDay != today)
                    {
                        d.LastNoticeDay = today;
                        Ui.Notify(Tr.F("A parcela da dívida de {0} com {1} venceu. Pague na caixa de correio (Contas e impostos › Pagar dívidas).", N(db), N(cr)), Note.Loans);
                    }
                    continue;
                }
                int before = d.Remaining;
                if (Pay(d)) { Received(cr, db, before - d.Remaining, d); continue; }
                if (d.Done || db == null) continue;
                if (d.LastNoticeDay != today && (Active(db) || Active(cr)))
                {
                    d.LastNoticeDay = today;
                    Ui.Notify(Tr.F("{0} está sem dinheiro para pagar a parcela da dívida com {1} (restam {2}).", N(db), N(cr), Bank.Money(d.Remaining)), Note.Loans);
                }
            }
            Store.Data.Debts.RemoveAll(delegate (DebtRecord x) { return x.Done && today - x.NextDueDay > 14; });
        }

        /// <summary>Parcelas vencidas que esse Sim deve (pagamento manual, caixa de correio).</summary>
        public static List<DebtRecord> DueBy(SimDescription db)
        {
            List<DebtRecord> l = new List<DebtRecord>();
            if (db == null || Store.Settings.DebtsOff) return l;
            foreach (DebtRecord d in Store.Data.Debts)
                if (!d.Done && d.DebtorId == db.SimDescriptionId && d.NextDueDay <= Bank.Today) l.Add(d);
            return l;
        }

        public static int DueTotal(SimDescription db)
        {
            int t = 0;
            foreach (DebtRecord d in DueBy(db)) t += d.InstallmentsLeft <= 1 ? d.Remaining : Math.Min(d.Installment, d.Remaining);
            return t;
        }

        /// <summary>Paga agora as parcelas vencidas desse Sim; devolve o aviso.</summary>
        public static string PayDue(SimDescription db)
        {
            string t = "";
            foreach (DebtRecord d in DueBy(db))
            {
                SimDescription cr = SimDescription.Find(d.CreditorId);
                int before = d.Remaining;
                if (Pay(d)) Received(cr, db, before - d.Remaining, d);
                else if (!d.Done) t += (t.Length > 0 ? "\n" : "") + Tr.F("{0} está sem dinheiro para pagar a parcela da dívida com {1} (restam {2}).", N(db), N(cr), Bank.Money(d.Remaining));
            }
            return t;
        }

        private static bool Active(SimDescription sd) { return sd != null && sd.Household != null && sd.Household == Household.ActiveHousehold; }

        /// <summary>Aviso de parcela paga para quem esta sendo jogado (credor ou devedor).</summary>
        private static void Received(SimDescription cr, SimDescription db, int amount, DebtRecord d)
        {
            if (amount <= 0 || !(Active(cr) || Active(db))) return;
            Ui.Notify(Tr.F("{0} pagou {1} a {2}{3}", N(db), Bank.Money(amount), N(cr), (d.Done ? Tr.T(". Dívida quitada!") : Tr.F(". Restam {0}.", Bank.Money(d.Remaining)))), Note.Loans);
        }
        public static string Report(SimDescription sd)
        {
            string t = "";
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (d.Done) continue;
                if (d.DebtorId == sd.SimDescriptionId) t += Tr.F("Você deve {0} a {1} ({2} parcela(s))\n", Bank.Money(d.Remaining), N(SimDescription.Find(d.CreditorId)), d.InstallmentsLeft);
                else if (d.CreditorId == sd.SimDescriptionId) t += Tr.F("{0} deve {1} a você ({2} parcela(s))\n", N(SimDescription.Find(d.DebtorId)), Bank.Money(d.Remaining), d.InstallmentsLeft);
            }
            return t.Length == 0 ? Tr.T("Nenhuma dívida entre Sims.") : t.TrimEnd('\n');
        }

        /// <summary>Alguém da casa deve ou tem a receber de outro Sim (dívida não quitada).</summary>
        public static bool HouseholdHasDebts(Household h)
        {
            if (h == null) return false;
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (d.Done) continue;
                foreach (SimDescription sd in h.SimDescriptions)
                    if (d.DebtorId == sd.SimDescriptionId || d.CreditorId == sd.SimDescriptionId) return true;
            }
            return false;
        }

        /// <summary>Caixa de correio: dívidas entre Sims de cada morador, com quanto falta e quando vence a parcela.</summary>
        public static string HouseholdReport(Household h)
        {
            if (h == null) return Tr.T("Nenhuma dívida entre Sims.");
            string t = "";
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (d.Done) continue;
                SimDescription db = SimDescription.Find(d.DebtorId), cr = SimDescription.Find(d.CreditorId);
                bool mine = (db != null && db.Household == h) || (cr != null && cr.Household == h);
                if (mine) t += ParcelText(d, db, cr) + " " + Tr.F("(restam {0})", Bank.Money(d.Remaining)) + "\n";
            }
            return t.Length == 0 ? Tr.T("Nenhuma dívida entre Sims.") : t.TrimEnd('\n');
        }
    }
}
