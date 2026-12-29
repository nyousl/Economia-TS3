using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>
    /// LoanManager: emprestimo pessoal, financiamento de veiculo e imobiliario (juros simples por parcela),
    /// parcelas automaticas, multa por atraso, quitacao antecipada com desconto dos juros futuros e historico.
    /// O banco e externo: o valor emprestado entra no jogo e os juros saem dele.
    /// </summary>
    public static class Loans
    {
        public const string Personal = "Pessoal";
        public const string Vehicle = "Veículo";
        public const string Home = "Imóvel";

        public static void Terms(string kind, out int limit, out int ratex10, out int installments)
        {
            EconomySettings s = Store.Settings;
            if (kind == Vehicle) { limit = s.VehicleLoanLimit; ratex10 = s.VehicleLoanRatex10; installments = s.VehicleLoanInstallments; }
            else if (kind == Home) { limit = s.HomeLoanLimit; ratex10 = s.HomeLoanRatex10; installments = s.HomeLoanInstallments; }
            else { limit = s.PersonalLoanLimit; ratex10 = s.PersonalLoanRatex10; installments = s.PersonalLoanInstallments; }
            installments = Math.Max(1, installments);
        }

        /// <summary>Dá para usar os meus empréstimos: opção ligada e nenhum outro mod no controle.</summary>
        public static bool Enabled { get { return Store.Settings.LoansEnabled && !BillsApi.Taken; } }

        /// <summary>Empréstimos em aberto do Sim. Com outro mod no controle a lista vem vazia, como se eu não tivesse empréstimos.</summary>
        public static List<LoanRecord> Active(SimDescription sd)
        {
            List<LoanRecord> l = new List<LoanRecord>();
            if (BillsApi.Taken) return l;
            foreach (LoanRecord r in Store.Data.Loans)
            {
                if (r.Remaining > 0 && r.SimId == sd.SimDescriptionId) l.Add(r);
            }
            return l;
        }

        public static List<LoanRecord> ActiveFor(Household h)
        {
            List<LoanRecord> l = new List<LoanRecord>();
            if (BillsApi.Taken) return l;
            foreach (LoanRecord r in Store.Data.Loans)
            {
                if (r.Remaining > 0 && r.HouseholdId == h.HouseholdId) l.Add(r);
            }
            return l;
        }

        public static int Debt(SimDescription sd)
        {
            int t = 0;
            foreach (LoanRecord r in Active(sd)) t += r.Remaining;
            return t;
        }

        public static string Simulate(string kind, int amount)
        {
            int limit, rate, n;
            Terms(kind, out limit, out rate, out n);
            int totalDue = amount + (int)((long)amount * rate * n / 1000);
            int inst = (totalDue + n - 1) / n;
            return n + " parcelas de " + Bank.Money(inst) + " a cada " + Store.Settings.LoanInstallmentDays
                + " dia(s). Total " + Bank.Money(totalDue) + " (juros " + (rate / 10) + "," + (rate % 10) + "% por parcela).";
        }

        /// <summary>Retorna null se deu certo, ou o motivo da recusa.</summary>
        public static string Take(SimDescription sd, string kind, int amount)
        {
            EconomySettings s = Store.Settings;
            if (!Enabled) return Tr.T("Empréstimos desativados nas configurações.");
            if (sd == null || sd.Household == null) return Tr.T("Sim sem família.");
            if (!sd.YoungAdultOrAbove) return Tr.T("Somente jovens adultos ou mais velhos podem pedir empréstimo.");
            int limit, rate, n;
            Terms(kind, out limit, out rate, out n);
            if (amount <= 0) return Tr.T("Valor inválido.");
            if (amount > limit) return Tr.F("O limite para {0} é {1}.", Tr.T(kind), Bank.Money(limit));
            if (Active(sd).Count >= Math.Max(1, s.MaxActiveLoansPerSim)) return Tr.T("Este Sim já tem o máximo de empréstimos ativos.");
            foreach (LoanRecord r in Active(sd))
            {
                if (r.LateCount >= 3) return Tr.T("Crédito negado: há parcelas atrasadas.");
            }

            LoanRecord l = new LoanRecord();
            l.Id = Store.NewId();
            l.SimId = sd.SimDescriptionId;
            l.HouseholdId = sd.Household.HouseholdId;
            l.Kind = kind;
            l.Principal = amount;
            l.TotalDue = amount + (int)((long)amount * rate * n / 1000);
            l.Remaining = l.TotalDue;
            l.InstallmentsTotal = n;
            l.InstallmentsLeft = n;
            l.Installment = (l.TotalDue + n - 1) / n;
            l.StartDay = Bank.Today;
            l.NextDueDay = Bank.Today + Math.Max(1, s.LoanInstallmentDays);

            int before = sd.Household.FamilyFunds;
            Bank.Deposit(sd.Household, sd, amount, amount, "Empréstimo " + kind, "Contrato #" + l.Id + ": " + Simulate(kind, amount));
            int got = sd.Household.FamilyFunds - before;
            if (got <= 0) return Tr.T("O fundo da família está no limite do jogo.");
            if (got < amount)
            {
                // O jogo limitou o dinheiro: o contrato fica do tamanho do que entrou.
                l.Principal = got;
                l.TotalDue = got + (int)((long)got * rate * n / 1000);
                l.Remaining = l.TotalDue;
                l.Installment = (l.TotalDue + n - 1) / n;
            }
            Store.Data.Loans.Add(l);
            Moods.Give(sd, Mood.LoanApproved);
            return null;
        }

        /// <summary>Saldo para quitar agora: o que falta menos os juros das parcelas que ainda nao venceram.</summary>
        public static int Payoff(LoanRecord l)
        {
            int interest = l.TotalDue - l.Principal;
            int unearned = l.InstallmentsTotal > 0 ? (int)((long)interest * Math.Max(0, l.InstallmentsLeft - 1) / l.InstallmentsTotal) : 0;
            return Math.Max(0, l.Remaining - unearned);
        }

        private static void DebtFreeCheck(Household h, SimDescription who)
        {
            foreach (LoanRecord r in Store.Data.Loans) if (r.Remaining > 0 && r.HouseholdId == h.HouseholdId) return;
            Moods.Give(who, Mood.DebtFree);
        }

        /// <summary>Pagamento feito no outro mod: só abato da dívida. Devolve quanto abati.</summary>
        internal static int PaidElsewhere(LoanRecord l, int amount, string where)
        {
            int close = Payoff(l), used;
            if (amount >= close)
            {
                used = close;
                l.Remaining = 0;
                l.InstallmentsLeft = 0;
            }
            else
            {
                used = amount;
                l.Remaining -= amount;
                if (amount >= Math.Min(l.Installment, l.Remaining + amount))
                {
                    l.InstallmentsLeft = Math.Max(1, l.InstallmentsLeft - amount / Math.Max(1, l.Installment));
                    l.NextDueDay = Bank.Today + Math.Max(1, Store.Settings.LoanInstallmentDays);
                }
            }
            Bank.AddTxn(l.HouseholdId, l.SimId, "Parcela", 0, Tr.F("Empréstimo #{0}: {1} pago em {2}", l.Id, Bank.Money(used), where));
            Household h = Bank.FindHousehold(l.HouseholdId);
            SimDescription who = SimDescription.Find(l.SimId);
            if (l.Remaining <= 0 && h != null && who != null) DebtFreeCheck(h, who);
            return used;
        }

        public static bool PayOff(LoanRecord l, SimDescription payer)
        {
            if (BillsApi.Taken) return false;
            Household h = Bank.FindHousehold(l.HouseholdId);
            if (h == null) return false;
            int v = Payoff(l);
            if (!Bank.Withdraw(h, payer, v, true, "Quitação", "Empréstimo #" + l.Id + " quitado")) return false;
            l.Remaining = 0;
            l.InstallmentsLeft = 0;
            DebtFreeCheck(h, payer);
            return true;
        }

        public static bool PayInstallment(LoanRecord l, SimDescription payer)
        {
            if (BillsApi.Taken) return false;
            Household h = Bank.FindHousehold(l.HouseholdId);
            if (h == null || l.Remaining <= 0) return false;
            int v = Math.Min(l.Installment, l.Remaining);
            if (l.InstallmentsLeft <= 1) v = l.Remaining;
            if (!Bank.Withdraw(h, payer, v, true, "Parcela", "Empréstimo #" + l.Id + " (" + l.Kind + ")")) return false;
            l.Remaining -= v;
            l.InstallmentsLeft = Math.Max(0, l.InstallmentsLeft - 1);
            l.NextDueDay = Bank.Today + Math.Max(1, Store.Settings.LoanInstallmentDays);
            if (l.Remaining <= 0) DebtFreeCheck(h, payer);
            return true;
        }

        /// <summary>
        /// Uma vez por dia, antes das cobranças: anoto que outro mod está cuidando. Quando ele sai, mesmo que só tenha sido apagado da pasta,
        /// empurro as parcelas vencidas para amanhã, para ninguém levar multa pelo tempo parado.
        /// </summary>
        public static void Handover(int today)
        {
            if (BillsApi.Taken) { Store.Data.LoansElsewhere = true; return; }
            if (!Store.Data.LoansElsewhere) return;
            Store.Data.LoansElsewhere = false;
            foreach (LoanRecord l in Store.Data.Loans) if (l.NextDueDay <= today) l.NextDueDay = today + 1;
        }

        public static void Daily(Household h, int today)
        {
            bool active = h == Household.ActiveHousehold;
            foreach (LoanRecord l in ActiveFor(h))
            {
                SimDescription owner = SimDescription.Find(l.SimId);
                if (owner != null && owner.Household != h) owner = null;
                if (today < l.NextDueDay)
                {
                    // lembrete na vespera, como os avisos das contas
                    if (active && l.NextDueDay - today == 1)
                        Ui.Notify(Tr.F("A parcela do empréstimo {0} vence amanhã: {1}. Deixe o dinheiro na conta.", Tr.T(l.Kind), Bank.Money(Math.Min(l.Installment, l.Remaining))), Note.Loans);
                    continue;
                }
                // Pagamento manual (aba Automatico desligada): no dia avisa; no dia seguinte sem pagar, multa (todo dia ate pagar).
                if (active && !Store.Settings.AutoPayLoans)
                {
                    if (today == l.NextDueDay)
                    {
                        Ui.Notify(Tr.F("A parcela do empréstimo {0} vence hoje: {1}. Pague na caixa de correio (Contas e impostos › Pagar parcelas de empréstimo), senão amanhã tem multa.",
                            Tr.T(l.Kind), Bank.Money(Math.Min(l.Installment, l.Remaining))), Note.Loans);
                        continue;
                    }
                    int lateFee = (int)((long)l.Installment * Store.Settings.LoanLateFeePct / 100);
                    l.Remaining += lateFee;
                    l.Installment += lateFee;
                    l.LateCount++;
                    l.NextDueDay = today;
                    Moods.Give(owner, Mood.LoanLate);
                    Bank.AddTxn(h.HouseholdId, l.SimId, "Multa empréstimo", 0, "Parcela do empréstimo #" + l.Id + " atrasada: +" + Bank.Money(lateFee));
                    Ui.Notify(Tr.F("Parcela do empréstimo {0} atrasada: multa de {1}. Pague na caixa de correio.", Tr.T(l.Kind), Bank.Money(lateFee)), Note.Loans);
                    continue;
                }
                int before = l.Remaining;
                if (PayInstallment(l, owner))
                {
                    if (active) PaidNotice(l, owner, before - l.Remaining);
                    continue;
                }

                // Sem dinheiro: multa e nova tentativa amanha.
                int fee = (int)((long)l.Installment * Store.Settings.LoanLateFeePct / 100);
                l.Remaining += fee;
                l.Installment += fee;
                l.LateCount++;
                l.NextDueDay = today + 1;
                Moods.Give(owner, Mood.LoanLate);
                Bank.AddTxn(h.HouseholdId, l.SimId, "Multa empréstimo", 0, "Parcela do empréstimo #" + l.Id + " atrasada: +" + Bank.Money(fee));
                if (h == Household.ActiveHousehold)
                {
                    Ui.Notify(Tr.F("Parcela do empréstimo {0} não paga por falta de dinheiro. Multa de {1}.", l.Kind, Bank.Money(fee)), Note.Loans);
                }
            }
        }

        /// <summary>Aviso igual ao das contas ("Fulano pagou a conta de Água"): parcela paga, quanto falta e quando vence a proxima.</summary>
        private static void PaidNotice(LoanRecord l, SimDescription payer, int paid)
        {
            string who = payer != null ? payer.FirstName : Tr.T("A família");
            if (l.Remaining <= 0)
            {
                Ui.Notify(Tr.F("{0} pagou a última parcela do empréstimo {1} ({2}). Empréstimo quitado!", who, Tr.T(l.Kind), Bank.Money(paid)), Note.Loans);
                return;
            }
            int n = Math.Max(1, l.InstallmentsTotal - l.InstallmentsLeft);
            int days = Math.Max(1, l.NextDueDay - Bank.Today);
            Ui.Notify(Tr.F("{0} pagou a parcela {1} de {2} do empréstimo {3} ({4}). Restam {5}. Próxima em {6} dia(s).",
                who, n, l.InstallmentsTotal, Tr.T(l.Kind), Bank.Money(paid), Bank.Money(l.Remaining), days), Note.Loans);
        }

        public static void Prune()
        {
            Store.Data.Loans.RemoveAll(delegate (LoanRecord l) { return l.Remaining <= 0 && Bank.Today - l.StartDay > 112; });
        }
    }
}
