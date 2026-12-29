using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Economia.Core;

namespace Economia
{
    /// <summary>Central financeira: resumo, extrato, contas em aberto (com Pagar), historico de contas e dividas entre Sims.</summary>
    public static class CentralDialog
    {
        public static bool Show(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            List<TabPage> pages = new List<TabPage>();

            TabPage p = new TabPage(Tr.T("Resumo"), delegate { return Summary(h); });
            p.Footer = Tr.T("Saldos de cada Sim, fundo da família, cofrinho e contas conjuntas.");
            pages.Add(p);

            p = new TabPage(Tr.T("Extrato"), delegate { return Extract(h); });
            p.Footer = Tr.T("Movimentações mais recentes primeiro.");
            pages.Add(p);

            if (!BillsApi.Taken)
            {
                p = new TabPage(Tr.T("Contas em aberto"), delegate { return OpenBills(h, me); });
                p.Footer = Tr.F("\"Pagar\" usa primeiro o saldo de {0}, depois o fundo da família.", me.FirstName);
                pages.Add(p);

                p = new TabPage(Tr.T("Histórico de contas"), delegate { return BillHistory(h); });
                pages.Add(p);
            }

            p = new TabPage(Tr.T("Dívidas entre Sims"), delegate { return DebtRows(me); });
            p.Footer = Tr.T("Empréstimos combinados entre Sims (sem juros).");
            pages.Add(p);

            return TabWindow.Show(Tr.F("Central financeira - {0}", me.FirstName), pages);
        }

        private static List<TabRow> Summary(Household h)
        {
            Bank.Normalize(h);
            List<TabRow> l = new List<TabRow>();
            l.Add(new TabRow(Tr.T("Dinheiro total da família no jogo"), Bank.Money(h.FamilyFunds)));
            l.Add(new TabRow(Tr.T("Fundo da família"), Bank.Money(Bank.FamilyPool(h))));
            foreach (SimDescription sd in h.AllSimDescriptions)
            {
                if (sd == null || !sd.IsHuman) continue;
                string v = Bank.Money(Bank.Shown(sd));
                SimAccount a = Bank.Account(sd, false);
                if (a != null && a.Savings > 0) v += " + " + Bank.Money(a.Savings);
                l.Add(new TabRow("   " + sd.FullName + (a != null && a.Savings > 0 ? " (saldo + cofrinho)" : ""), v));
                int debt = Loans.Debt(sd);
                if (debt > 0) l.Add(new TabRow(Tr.T("      empréstimo do banco a pagar"), Bank.Money(debt)));
            }
            foreach (JointAccount j in Store.Data.Joints)
            {
                if (j.HouseholdId != h.HouseholdId) continue;
                SimDescription x = SimDescription.Find(j.MemberA), y = SimDescription.Find(j.MemberB);
                l.Add(new TabRow(Tr.F("Conta conjunta {0} e {1}", (x != null ? x.FirstName : "?"), (y != null ? y.FirstName : "?")), Bank.Money(j.Balance)));
            }
            if (!BillsApi.Taken) l.Add(new TabRow(Tr.T("Contas em aberto"), Bank.Money(Bills.OpenTotal(h))));
            l.Add(new TabRow(Tr.T("Cofre do governo"), Bank.Money(Store.Data.VaultBalance)));
            return l;
        }

        private static List<TabRow> Extract(Household h)
        {
            List<TabRow> l = new List<TabRow>();
            List<Txn> all = Store.Data.Transactions;
            for (int i = all.Count - 1; i >= 0 && l.Count < 120; i--)
            {
                Txn t = all[i];
                if (t.HouseholdId != h.HouseholdId) continue;
                string label = TxnLine.Of(t);
                l.Add(new TabRow(label, t.Amount == 0 ? "" : (t.Amount > 0 ? "+" : "-") + Bank.Money(Math.Abs(t.Amount))));
            }
            return l;
        }

        private static List<TabRow> OpenBills(Household h, SimDescription me)
        {
            List<TabRow> l = new List<TabRow>();
            int today = Bank.Today;
            foreach (BillRecord r in Bills.Open(h))
            {
                BillRecord bill = r;
                int d = r.DueDay - today;
                string when = d > 0 ? Tr.F("vence em {0} dia(s)", d) : d == 0 ? Tr.T("vence hoje") : Tr.F("ATRASADA há {0} dia(s)", (-d));
                string label = Tr.T(r.Kind) + " - " + when + (r.Penalty > 0 ? " (multa " + Bank.Money(r.Penalty) + ")" : "");
                l.Add(new TabRow(label, Bank.Money(r.Total)).Act(Tr.T("Pagar"), delegate
                {
                    if (!Bills.Pay(bill, me)) Ui.Notify(Tr.F("Sem dinheiro para pagar {0} ({1}).", Tr.T(bill.Kind), Bank.Money(bill.Total)));
                }));
            }
            // Parcelas de dividas entre Sims que alguem da casa deve: aparecem junto com as contas
            foreach (DebtRecord r in Store.Data.Debts)
            {
                if (r.Done) continue;
                SimDescription db = SimDescription.Find(r.DebtorId), cr = SimDescription.Find(r.CreditorId);
                if (db == null || db.Household != h) continue;
                DebtRecord debt = r;
                l.Add(new TabRow(Debts.ParcelText(r, db, cr), Bank.Money(Debts.NextParcel(r))).Act(Tr.T("Pagar"), delegate
                {
                    if (!Debts.Pay(debt)) Ui.Notify(Tr.T("Sem dinheiro para pagar a parcela."));
                }));
            }
            return l;
        }

        private static List<TabRow> BillHistory(Household h)
        {
            List<TabRow> l = new List<TabRow>();
            List<BillRecord> all = Store.Data.Bills;
            for (int i = all.Count - 1; i >= 0 && l.Count < 120; i--)
            {
                BillRecord r = all[i];
                if (r.HouseholdId != h.HouseholdId || (!r.Paid && BillsApi.Paused(r.Kind))) continue;
                l.Add(new TabRow(Tr.F("Dia {0} - {1}{2}", r.IssuedDay, Tr.T(r.Kind), (r.Paid ? Tr.F(" - paga no dia {0}", r.PaidDay) : Tr.T(" - em aberto"))), Bank.Money(r.Total)));
            }
            return l;
        }

        private static List<TabRow> DebtRows(SimDescription me)
        {
            List<TabRow> l = new List<TabRow>();
            foreach (DebtRecord r in Store.Data.Debts)
            {
                if (r.Done) continue;
                DebtRecord debt = r;
                if (r.DebtorId == me.SimDescriptionId)
                {
                    SimDescription cr = SimDescription.Find(r.CreditorId);
                    l.Add(new TabRow(Tr.F("Você deve a {0} ({1} parcela(s))", (cr != null ? cr.FullName : "?"), r.InstallmentsLeft), Bank.Money(r.Remaining))
                        .Act(Tr.T("Pagar"), delegate
                        {
                            if (!Debts.Pay(debt)) Ui.Notify(Tr.T("Sem dinheiro para pagar a parcela."));
                        }));
                }
                else if (r.CreditorId == me.SimDescriptionId)
                {
                    SimDescription db = SimDescription.Find(r.DebtorId);
                    l.Add(new TabRow(Tr.F("{0} deve a você ({1} parcela(s))", (db != null ? db.FullName : "?"), r.InstallmentsLeft), Bank.Money(r.Remaining)));
                }
            }
            return l;
        }
    }
}
