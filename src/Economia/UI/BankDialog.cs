using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Banco BankruptSim numa janela so: conta, emprestimos/financiamentos, cofrinho, conta conjunta, extrato e configuracoes.
    /// Botoes que pedem valor usam TabRow.Ask: a janela fecha, a caixa de digitar do jogo abre e o banco reabre na mesma aba.
    /// </summary>
    public static class BankDialog
    {
        public static bool Show(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            List<TabPage> pages = new List<TabPage>();

            TabPage p = new TabPage(Tr.T("Minha conta"), delegate { return Account(sim); });
            p.Footer = Tr.T("Botões com \"...\" fecham o banco, pedem o valor e abrem o banco de novo.");
            pages.Add(p);

            if (Loans.Enabled && me.YoungAdultOrAbove)
            {
                p = new TabPage(Tr.T("Empréstimos"), delegate { return LoanRows(sim); });
                p.Footer = Tr.T("Parcelas descontadas automaticamente; atrasos geram multa.");
                pages.Add(p);
            }
            if (!BillsApi.SavingsTaken && (!me.ChildOrBelow || me.Child))
            {
                p = new TabPage(Tr.T("Cofrinho"), delegate { return Piggy(sim); });
                p.Footer = Tr.F("Rende {0},{1}% por semana (pago pelo cofre do governo).", (Store.Settings.SavingsInterestx10 / 10), (Store.Settings.SavingsInterestx10 % 10));
                pages.Add(p);
            }
            if (me.YoungAdultOrAbove)
                pages.Add(new TabPage(Tr.T("Conta conjunta"), delegate { return JointRows(sim); }));

            p = new TabPage(Tr.T("Extrato"), delegate { return Extract(h); });
            pages.Add(p);

            pages.Add(new TabPage(Tr.T("Configurações"), delegate
            {
                List<TabRow> l = new List<TabRow>();
                TabRow cfg = new TabRow(Tr.T("Opções do mod (contas, impostos, salário...)"), "").Ask(Tr.T("Abrir..."), delegate { SettingsDialog.Show(); });
                cfg.Reopen = false;
                l.Add(cfg);
                l.Add(new TabRow(Tr.T("Versão do mod"), EconomiaPlugin.Versao));
                return l;
            }));

            return TabWindow.Show(Tr.F("Banco BankruptSim - {0}", me.FirstName), pages);
        }

        private static List<TabRow> Account(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            Bank.Normalize(h);
            List<TabRow> l = new List<TabRow>();
            l.Add(new TabRow(Tr.T("Meu saldo"), Bank.Money(Bank.Shown(me))));
            l.Add(new TabRow(Tr.T("Fundo da família"), Bank.Money(Bank.FamilyPool(h))));
            l.Add(new TabRow(Tr.T("Do meu saldo para a família"), "").Ask(Tr.T("Transferir..."), delegate
            {
                int max = Bank.Personal(me), v;
                if (max <= 0) { Ui.Notify(Tr.T("Saldo individual vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Transferir para a família"), Tr.F("Seu saldo: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferToFamily(me, v))));
            }));
            l.Add(new TabRow(Tr.T("Da família para o meu saldo"), "").Ask(Tr.T("Transferir..."), delegate
            {
                Bank.Normalize(h);
                int max = Bank.FamilyPool(h), v;
                if (max <= 0) { Ui.Notify(Tr.T("Fundo da família vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Pegar do fundo da família"), Tr.F("Fundo da família: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferFromFamily(me, v))));
            }));
            int open = Bills.OpenTotal(h);
            TabRow bills = new TabRow(Tr.T("Contas e impostos em aberto"), Bank.Money(open));
            if (open > 0) bills.Ask(Tr.T("Pagar..."), delegate { Menu.PayAllBills(sim); });
            l.Add(bills);
            int debt = Loans.Debt(me);
            if (debt > 0) l.Add(new TabRow(Tr.T("Empréstimos a pagar"), Bank.Money(debt)));
            l.Add(new TabRow(Tr.T("Cofre do governo"), Bank.Money(Store.Data.VaultBalance)));
            return l;
        }

        private static List<TabRow> LoanRows(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            List<TabRow> l = new List<TabRow>();
            l.Add(LoanOffer(me, Loans.Personal, Tr.T("Empréstimo pessoal")));
            l.Add(LoanOffer(me, Loans.Vehicle, Tr.T("Financiamento de veículo")));
            l.Add(LoanOffer(me, Loans.Home, Tr.T("Financiamento imobiliário")));
            foreach (LoanRecord r in Loans.Active(me))
            {
                LoanRecord loan = r;
                l.Add(new TabRow(Tr.F("#{0} {1}: {2}x {3}, próxima em {4} dia(s)", r.Id, Tr.T(r.Kind), r.InstallmentsLeft, Bank.Money(r.Installment), Math.Max(0, r.NextDueDay - Bank.Today)), Bank.Money(r.Remaining))
                    .Ask(Tr.T("Quitar..."), delegate
                    {
                        int pay = Loans.Payoff(loan);
                        if (!Ui.Confirm(Tr.F("Quitar o empréstimo #{0} hoje por {1}?", loan.Id, Bank.Money(pay)), Tr.T("Quitar"), Tr.T("Cancelar"))) return;
                        Ui.Notify(Loans.PayOff(loan, me) ? Tr.T("Empréstimo quitado.") : Tr.F("Sem dinheiro para quitar ({0}).", Bank.Money(pay)));
                    }));
            }
            return l;
        }

        private static TabRow LoanOffer(SimDescription me, string kind, string label)
        {
            int limit, rate, n;
            Loans.Terms(kind, out limit, out rate, out n);
            return new TabRow(Tr.F("{0} (até {1} parcelas)", label, n), Tr.F("até {0}", Bank.Money(limit))).Ask(Tr.T("Pedir..."), delegate
            {
                int v;
                if (!Ui.AskInt(label, Tr.F("Limite: {0}. {1}\nQuanto pedir?", Bank.Money(limit), Loans.Simulate(kind, limit)),
                    Math.Min(limit, 1000), 1, Math.Max(1, limit), out v)) return;
                if (!Ui.Confirm(Tr.F("{0} de {1}:\n{2}\n\nContratar?", label, Bank.Money(v), Loans.Simulate(kind, v)), Tr.T("Contratar"), Tr.T("Cancelar"))) return;
                string err = Loans.Take(me, kind, v);
                Ui.Notify(err ?? Tr.F("Empréstimo aprovado: {0} no saldo de {1}.", Bank.Money(v), me.FirstName));
            });
        }

        private static List<TabRow> Piggy(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            SimAccount acc = Bank.Account(me, false);
            List<TabRow> l = new List<TabRow>();
            l.Add(new TabRow(Tr.T("Guardado no cofrinho"), Bank.Money(acc != null ? acc.Savings : 0)));
            l.Add(new TabRow(Tr.T("Meu saldo"), Bank.Money(Bank.Shown(me))));
            l.Add(new TabRow(Tr.T("Guardar dinheiro"), "").Ask(Tr.T("Guardar..."), delegate
            {
                int max = Bank.Spendable(me), v;
                if (max <= 0) { Ui.Notify(Tr.T("Saldo vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Guardar"), Bank.SpendableText(me, max), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Guardado: {0}", Bank.Money(Bank.ToSavings(me, v))));
            }));
            l.Add(new TabRow(Tr.T("Tirar dinheiro"), "").Ask(Tr.T("Tirar..."), delegate
            {
                SimAccount a = Bank.Account(me, true);
                int v;
                if (a.Savings <= 0) { Ui.Notify(Tr.T("Cofrinho vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Tirar"), Tr.F("Guardado: {0}", Bank.Money(a.Savings)), a.Savings, 1, a.Savings, out v)) return;
                Bank.FromSavings(me, v);
                Ui.Notify(Tr.F("Retirado: {0}", Bank.Money(v)));
            }));
            return l;
        }

        private static List<TabRow> JointRows(Sim sim)
        {
            List<TabRow> l = new List<TabRow>();
            JointAccount j = Joints.Of(sim.SimDescription);
            if (j == null)
                l.Add(new TabRow(Tr.T("Você não tem conta conjunta."), "").Ask(Tr.T("Criar..."), delegate { Joints.Menu(sim); }));
            else
            {
                SimDescription x = SimDescription.Find(j.MemberA), y = SimDescription.Find(j.MemberB);
                l.Add(new TabRow(Tr.F("Conta de {0} e {1}", (x != null ? x.FirstName : "?"), (y != null ? y.FirstName : "?")), Bank.Money(j.Balance)));
                l.Add(new TabRow(Tr.T("Parte do salário que entra na conta"), j.SalaryPct + "%"));
                l.Add(new TabRow(Tr.T("Depositar, sacar, mudar a parte ou fechar"), "").Ask(Tr.T("Opções..."), delegate { Joints.Menu(sim); }));
            }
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
                l.Add(new TabRow(TxnLine.Of(t),
                    t.Amount == 0 ? "" : (t.Amount > 0 ? "+" : "-") + Bank.Money(Math.Abs(t.Amount))));
            }
            return l;
        }
    }
}
