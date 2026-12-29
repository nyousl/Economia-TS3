using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Na Central financeira eu mostro tudo da casa inteira; o Banco é para as ações (pedir, guardar, doar).
    /// Abas: Resumo, A pagar, Extrato, Pensões, Empréstimos e dívidas, Histórico de contas, Próximas contas, Transporte.
    /// Se a janela não carregar, quem chama abre a antiga (CentralDialog).
    /// </summary>
    public static class CentralPages
    {
        public static bool Show(Sim sim)
        {
            BankPages.sFilter = 0;
            return BankWindow.Show(Tr.F("Central financeira - {0}", sim.SimDescription.FirstName), delegate { return Build(sim); }, 0);
        }

        private static List<BankTab> Build(Sim sim)
        {
            Household h = sim.Household;
            List<BankTab> l = new List<BankTab>();
            l.Add(Summary(h));
            l.Add(ToPay(sim));
            l.Add(BankPages.ExtractTab(h));
            l.Add(Supports(h));
            l.Add(DebtsTab(h));
            if (!BillsApi.Taken)    // outro mod cuida das contas: o que foi pago lá aparece no extrato
            {
                l.Add(History(h));
                l.Add(Upcoming(h));
            }
            l.Add(BankPages.TransportTab(h));
            return l;
        }

        /// <summary>"em 3 dia(s)", "hoje" ou "atrasada há 2 dia(s)".</summary>
        private static string When(int day)
        {
            int d = day - Bank.Today;
            return d > 0 ? Tr.F("em {0} dia(s)", d) : d == 0 ? Tr.T("hoje") : Tr.F("atrasada há {0} dia(s)", -d);
        }

        private static string First(ulong id)
        {
            SimDescription sd = SimDescription.Find(id);
            return sd != null ? sd.FirstName : "?";
        }

        private static bool Lives(ulong id, Household h)
        {
            SimDescription sd = SimDescription.Find(id);
            return sd != null && sd.Household == h;
        }

        // ---------------- Resumo ----------------
        private static void Money(List<BankRow> r, SimDescription sd)
        {
            SimAccount a = Bank.Account(sd, false);
            r.Add(new BankRow(sd.FullName, Tr.T("saldo pessoal"), Bank.Shown(sd)).Plain());
            if (a != null && a.Savings > 0) r.Add(new BankRow(sd.FullName, Tr.T("cofrinho"), a.Savings).Plain());
        }

        private static BankTab Summary(Household h)
        {
            BankTab t = new BankTab(Tr.T("Resumo"), Tr.T("Quem"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate
            {
                Bank.Normalize(h);
                int late;
                return Tr.F("Dinheiro total da família no jogo: {0}", Bank.Money(h.FamilyFunds)) + Tr.F(" · a pagar {0}", Bank.Money(Total(PayRows(h), out late)));
            };
            t.Rows = delegate
            {
                Bank.Normalize(h);
                List<BankRow> r = new List<BankRow>();
                r.Add(new BankRow(Tr.T("Fundo da família"), Tr.T("compartilhado"), Bank.FamilyPool(h)).Plain());
                foreach (SimDescription sd in h.AllSimDescriptions)
                    if (sd != null && sd.IsHuman) Money(r, sd);
                // Filho na casa do outro pai/mae mora la por uns dias, mas o dinheiro dele continua nesta casa.
                foreach (ChildStayRecord c in Store.Data.ChildStays)
                {
                    SimDescription kid = SimDescription.Find(c.ChildId);
                    if (kid != null && c.HomeHouseholdId == h.HouseholdId && kid.Household != h) Money(r, kid);
                }
                foreach (JointAccount j in Store.Data.Joints)
                {
                    if (j.HouseholdId != h.HouseholdId) continue;
                    r.Add(new BankRow(Tr.F("Conta conjunta {0} e {1}", First(j.MemberA), First(j.MemberB)), Tr.F("{0}% do salário", j.SalaryPct), j.Balance).Plain());
                }
                List<BankRow> pay = PayRows(h);
                int late, sum = Total(pay, out late);
                r.Add(new BankRow(Tr.T("Total a pagar"), late > 0 ? Tr.F("{0} item(ns), {1} em atraso", pay.Count, late) : Tr.F("{0} item(ns)", pay.Count), -sum));
                foreach (ChildStayRecord c in Store.Data.ChildStays)
                {
                    if (c.HomeHouseholdId != h.HouseholdId) continue;
                    string where = c.Kind == ChildStay.Grandparents ? Tr.F("{0} na casa dos avós", First(c.ChildId)) : Tr.F("{0} na casa de {1}", First(c.ChildId), First(c.HostSimId));
                    int d = c.ReturnDay - Bank.Today;
                    r.Add(new BankRow(where, c.State == ChildStay.Going ? Tr.T("está saindo de casa") : d > 0 ? Tr.F("volta em {0} dia(s)", d) : Tr.T("volta hoje"), 0).NoValue());
                }
                r.Add(new BankRow(Tr.T("Cofre do governo"), Tr.T("impostos da cidade"), Store.Data.VaultBalance).Plain());
                return r;
            };
            t.Hint = Tr.T("Dinheiro da casa, total a pagar e filhos que estão fora.");
            return t;
        }

        // ---------------- A pagar ----------------
        private class Due
        {
            public object What;
            public bool Late;
            public Due(object what, bool late) { What = what; Late = late; }
        }

        private static int Total(List<BankRow> rows, out int late)
        {
            int sum = 0;
            late = 0;
            foreach (BankRow x in rows)
            {
                sum -= x.Value;
                Due d = x.Tag as Due;
                if (d != null && d.Late) late++;
            }
            return sum;
        }

        /// <summary>Tudo que a casa inteira tem a pagar: contas, parcelas, pensoes e mesadas vencidas.</summary>
        private static List<BankRow> PayRows(Household h)
        {
            List<BankRow> r = new List<BankRow>();
            int today = Bank.Today;
            foreach (BillRecord b in Bills.Open(h))
            {
                string when = When(b.DueDay) + (b.Penalty > 0 ? " " + Tr.F("(multa {0})", Bank.Money(b.Penalty)) : "");
                r.Add(new BankRow(Tr.F("Conta: {0}", Tr.T(TxnLine.Name(b.Kind))), when, -b.Total).With(new Due(b, today > b.DueDay)));
            }
            foreach (LoanRecord l in Loans.ActiveFor(h))
                r.Add(new BankRow(Tr.F("Parcela do banco: {0}", First(l.SimId)), When(l.NextDueDay), -(l.InstallmentsLeft <= 1 ? l.Remaining : Math.Min(l.Installment, l.Remaining))).With(new Due(l, today > l.NextDueDay || l.LateCount > 0)));
            foreach (DebtRecord d in Store.Data.Debts)
            {
                if (d.Done || !Lives(d.DebtorId, h)) continue;
                r.Add(new BankRow(Tr.F("{0} deve a {1}", First(d.DebtorId), First(d.CreditorId)), When(d.NextDueDay), -Debts.NextParcel(d)).With(new Due(d, today > d.NextDueDay)));
            }
            foreach (ChildSupportRecord c in Store.Data.ChildSupports)
            {
                if (c.Owed + c.Overdue <= 0 || !Lives(c.PayerId, h)) continue;
                r.Add(new BankRow(Tr.F("Pensão de {0}: {1} paga", First(c.ChildId), First(c.PayerId)), c.Overdue > 0 ? Tr.T("em atraso") : When(c.DueDay), -(c.Owed + c.Overdue)).With(new Due(c, c.Overdue > 0 || today > c.DueDay)));
            }
            foreach (SimDescription sd in h.AllSimDescriptions)
            {
                if (sd == null) continue;
                foreach (AlimonyRecord a in Divorces.AlimonyDueBy(sd))
                    r.Add(new BankRow(Tr.F("Pensão alimentícia: {0} a {1}", sd.FirstName, First(a.ReceiverId)), When(a.NextDay), -a.Amount).With(new Due(a, today > a.NextDay)));
                int al = Allowances.DueTotal(sd);
                if (al > 0) r.Add(new BankRow(Tr.F("Mesada que {0} paga", sd.FirstName), Tr.T("hoje"), -al).With(new Due(sd, false)));
            }
            return r;
        }

        private static BankTab ToPay(Sim sim)
        {
            Household h = sim.Household;
            BankTab t = new BankTab(Tr.T("A pagar"), Tr.T("O quê"), Tr.T("Vence"), Tr.T("Valor"));
            t.Summary = delegate
            {
                List<BankRow> rows = PayRows(h);
                int late, sum = Total(rows, out late);
                return Tr.F("{0} item(ns) da casa inteira · Total {1} · {2} em atraso", rows.Count, Bank.Money(sum), late);
            };
            t.Rows = delegate { return PayRows(h); };
            t.Btn(Tr.T("Pagar"), true, false, delegate (BankRow row)
            {
                Due due = row.Tag as Due;
                object w = due != null ? due.What : null;
                bool ok = true;
                if (w is BillRecord) ok = Bills.Pay((BillRecord)w, sim.SimDescription);
                else if (w is LoanRecord) ok = Loans.PayInstallment((LoanRecord)w, SimDescription.Find(((LoanRecord)w).SimId));
                else if (w is DebtRecord) ok = Debts.Pay((DebtRecord)w);
                else if (w is SimDescription) Allowances.PayDue((SimDescription)w);
                else BankPages.PaySupport(new BankRow("", "", 0).With(w), h);
                if (!ok) Ui.Notify(Tr.F("Sem dinheiro para pagar {0} ({1}).", row.A, Bank.Money(-row.Value)));
            });
            t.Btn(Tr.T("Pagar todas as contas..."), false, true, delegate { Menu.PayAllBills(sim); });
            t.Hint = Tr.T("Escolha uma linha e clique em Pagar. \"Pagar todas as contas\" paga só contas e impostos.");
            return t;
        }

        // ---------------- Pensões ----------------
        private static BankTab Supports(Household h)
        {
            BankTab t = new BankTab(Tr.T("Pensões"), Tr.T("Quem paga"), Tr.T("Situação"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.T("Pensões que a casa recebe e paga. O que já entrou ou saiu está no Extrato."); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                foreach (ChildSupportRecord c in Store.Data.ChildSupports)
                {
                    SimDescription kid = SimDescription.Find(c.ChildId);
                    bool gets = kid != null && ChildSupport.HomeOf(kid) == h, pays = Lives(c.PayerId, h);
                    if (!gets && !pays) continue;
                    SimDescription to = kid != null ? ChildSupport.Receiver(kid) : null;
                    r.Add(BankPages.SupportRow(gets ? Tr.F("Recebe: {0} paga por {1}", First(c.PayerId), First(c.ChildId))
                        : Tr.F("Paga: {0} a {1}, por {2}", First(c.PayerId), to != null ? to.FirstName : "?", First(c.ChildId)), c));
                }
                foreach (AlimonyRecord a in Store.Data.Alimonies)
                {
                    bool gets = Lives(a.ReceiverId, h);
                    if (!gets && !Lives(a.PayerId, h)) continue;
                    r.Add(new BankRow(gets ? Tr.F("Recebe: {0} paga a {1} (alimentícia)", First(a.PayerId), First(a.ReceiverId)) : Tr.F("Paga: {0} a {1} (alimentícia)", First(a.PayerId), First(a.ReceiverId)),
                        Tr.F("faltam {0} semana(s)", a.WeeksLeft), 0).Text(Tr.F("{0}/semana", Bank.Money(a.Amount))).With(a));
                }
                return r;
            };
            t.For(Tr.T("Pagar pensão"), true, delegate (BankRow row)
            {
                ChildSupportRecord c = row.Tag as ChildSupportRecord;
                AlimonyRecord a = row.Tag as AlimonyRecord;
                return (c != null && Lives(c.PayerId, h)) || (a != null && Lives(a.PayerId, h));
            }, Tr.T("Escolha uma linha \"Paga\" (pensão que a sua casa paga)."), delegate (BankRow row) { BankPages.PaySupport(row, h); });
            t.Hint = Tr.T("O valor é o combinado por semana; a situação mostra o último pagamento.");
            return t;
        }

        private static BankTab History(Household h)
        {
            BankTab t = new BankTab(Tr.T("Histórico de contas"), Tr.T("Conta"), Tr.T("Situação"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.T("Contas e impostos emitidos, mais recentes primeiro"); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                List<BillRecord> all = Store.Data.Bills;
                for (int i = all.Count - 1; i >= 0 && r.Count < 150; i--)
                {
                    BillRecord b = all[i];
                    if (b.HouseholdId != h.HouseholdId || (!b.Paid && BillsApi.Paused(b.Kind))) continue;
                    string st = b.Paid ? Tr.F("dia {0}, paga no dia {1}", b.IssuedDay, b.PaidDay) : Tr.F("dia {0}, em aberto", b.IssuedDay);
                    r.Add(new BankRow(Tr.T(TxnLine.Name(b.Kind)), st, -b.Total));
                }
                return r;
            };
            return t;
        }

        // ---------------- Empréstimos e dívidas ----------------
        private static BankTab DebtsTab(Household h)
        {
            BankTab t = new BankTab(Tr.T("Empréstimos e dívidas"), Tr.T("Quem"), Tr.T("Parcelas"), Tr.T("Falta pagar"));
            t.Summary = delegate
            {
                int owe = 0, get = 0;
                foreach (LoanRecord l in Loans.ActiveFor(h)) owe += l.Remaining;
                foreach (DebtRecord d in Store.Data.Debts)
                {
                    if (d.Done) continue;
                    if (Lives(d.DebtorId, h)) owe += d.Remaining;
                    if (Lives(d.CreditorId, h)) get += d.Remaining;
                }
                return Tr.F("A casa deve {0} · tem a receber {1}", Bank.Money(owe), Bank.Money(get));
            };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                foreach (LoanRecord l in Loans.ActiveFor(h))
                {
                    string parc = Tr.F("{0} parcela(s) de {1}", l.InstallmentsLeft, Bank.Money(l.Installment)) + " · " + When(l.NextDueDay);
                    if (l.LateCount > 0) parc += Tr.F(" · {0} atraso(s)", l.LateCount);
                    r.Add(new BankRow(Tr.F("{0} deve ao banco ({1})", First(l.SimId), Tr.T(l.Kind)), parc, -l.Remaining));
                }
                foreach (DebtRecord d in Store.Data.Debts)
                {
                    if (d.Done) continue;
                    bool owes = Lives(d.DebtorId, h), gets = Lives(d.CreditorId, h);
                    if (!owes && !gets) continue;
                    r.Add(new BankRow(Tr.F("{0} deve a {1}", First(d.DebtorId), First(d.CreditorId)),
                        Tr.F("{0} parcela(s) de {1}", d.InstallmentsLeft, Bank.Money(Debts.NextParcel(d))) + " · " + When(d.NextDueDay), owes ? -d.Remaining : d.Remaining));
                }
                return r;
            };
            t.Hint = Tr.T("Para pagar uma parcela, use a aba A pagar. Para pedir empréstimo ou quitar, use o Banco.");
            return t;
        }

        // ---------------- Próximas contas ----------------
        private static BankTab Upcoming(Household h)
        {
            BankTab t = new BankTab(Tr.T("Próximas contas"), Tr.T("Item"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate
            {
                if (!Store.Settings.BillsEnabled) return Tr.T("As contas estão desligadas nas configurações.");
                int left, sum = 0;
                Bills.CycleProgress(h, out left);
                foreach (string k in BillsDialog.Kinds) sum += Bills.Projected(h, k);
                return Tr.F("As próximas contas chegam {0}: cerca de {1}", left <= 0 ? Tr.T("hoje") : Tr.F("em {0} dia(s)", left), Bank.Money(sum));
            };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                EconomySettings s = Store.Settings;
                for (int i = 0; i < BillsDialog.Kinds.Length; i++)
                {
                    string k = BillsDialog.Kinds[i];
                    int v = Bills.Projected(h, k);
                    if (v > 0) r.Add(new BankRow(Tr.F("Conta: {0}", Tr.T(k)), Tr.T("previsão"), -v));
                }
                int last = Store.State(h.HouseholdId).LastBenefitDay;
                if (s.BenefitsEnabled && last >= 0)
                    r.Add(new BankRow(Tr.T("Benefícios do governo"), Tr.F("próximo: {0}", When(Math.Max(Bank.Today, last + Math.Max(1, s.BenefitIntervalDays)))), 0).NoValue());
                Auto(r, "Pagar contas e impostos", s.AutoPayBills);
                Auto(r, "Pagar pensão dos filhos", s.AutoPayChildSupport);
                Auto(r, "Pagar parcelas de empréstimo", s.AutoPayLoans);
                Auto(r, "Pagar mesada", s.AutoPayAllowance);
                Auto(r, "Pagar dívidas entre Sims", s.AutoPayDebts);
                Auto(r, "Pagar pensão alimentícia", s.AutoPayAlimony);
                return r;
            };
            t.Hint = Tr.T("O pagamento automático muda em Configurações › Automático.");
            return t;
        }

        private static void Auto(List<BankRow> r, string label, bool on)
        {
            r.Add(new BankRow(Tr.T(label), Tr.T("pagamento automático"), 0).Text(on ? Tr.T("Ligado") : Tr.T("Desligado")));
        }
    }
}
