using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Monto aqui as abas do Banco, que fiz para as AÇÕES: Minha conta, Empréstimos, Mesada, Conta conjunta, Doar, Extrato e Cofre.
    /// Contas, pensões e transporte deixei só na Central financeira (CentralPages).
    /// Uso só as funções das regras (Bank, Bills, Debts, Loans, Allowances, Joints, Donations).
    /// </summary>
    public static class BankPages
    {
        public static bool Show(Sim sim) { return Show(sim, 0); }

        public static bool Show(Sim sim, int tab)
        {
            sFilter = 0;
            return BankWindow.Show(Tr.F("Banco BankruptSim - {0}", sim.SimDescription.FirstName), delegate { return Build(sim); }, tab);
        }

        private static List<BankTab> Build(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            EconomySettings st = Store.Settings;
            List<BankTab> l = new List<BankTab>();
            l.Add(Account(sim));
            if (Loans.Enabled && me.YoungAdultOrAbove) l.Add(LoansTab(sim));
            if (st.AllowanceEnabled) l.Add(AllowanceTab(sim));
            if (me.YoungAdultOrAbove) l.Add(JointTab(sim));
            if (me.YoungAdultOrAbove) l.Add(GivingTab(sim));
            l.Add(ExtractTab(h));
            l.Add(VaultTab(sim));
            return l;
        }

        private static bool CanPiggy(SimDescription me) { return !me.ChildOrBelow || me.Child; }

        // ---------------- Minha conta ----------------
        private static BankTab Account(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            BankTab t = new BankTab(Tr.T("Minha conta"), Tr.T("Item"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate
            {
                Bank.Normalize(h);
                SimAccount a = Bank.Account(me, false);
                return Tr.F("{0} · Saldo {1} · Família {2} · Cofrinho {3}", me.FullName, Bank.Money(Bank.Shown(me)), Bank.Money(Bank.FamilyPool(h)), Bank.Money(a != null ? a.Savings : 0));
            };
            t.Rows = delegate
            {
                Bank.Normalize(h);
                List<BankRow> r = new List<BankRow>();
                SimAccount a = Bank.Account(me, false);
                int there;
                bool other = BillsApi.Balance(me, out there);
                r.Add(new BankRow(Tr.T("Saldo pessoal"), other ? Tr.F("controlado por: {0}", BillsApi.Owner) : Tr.T("disponível"), other ? there : Bank.Personal(me)).Plain());
                r.Add(new BankRow(Tr.T("Fundo da família"), Tr.T("compartilhado"), Bank.FamilyPool(h)).Plain());
                if (CanPiggy(me))
                    r.Add(new BankRow(Tr.T("Cofrinho"), BillsApi.SavingsTaken ? Tr.F("controlado por: {0}", BillsApi.Owner) : Tr.F("rende {0},{1}% por semana", (Store.Settings.SavingsInterestx10 / 10), (Store.Settings.SavingsInterestx10 % 10)), a != null ? a.Savings : 0).Plain());
                int open = Bills.OpenTotal(h);
                if (!BillsApi.Taken || open > 0) r.Add(new BankRow(Tr.T("Contas e impostos em aberto"), Tr.F("{0} conta(s)", Bills.Open(h).Count), -open));
                int debt = Loans.Debt(me);
                if (debt > 0) r.Add(new BankRow(Tr.T("Empréstimos a pagar"), Tr.F("{0} empréstimo(s)", Loans.Active(me).Count), -debt));
                return r;
            };
            // com o banco de outro mod não há mão: nada para passar entre o Sim e a família
            if (!BillsApi.HandTaken(h)) t.Btn(Tr.T("Para a família..."), false, true, delegate
            {
                int max = Bank.Personal(me), v;
                if (max <= 0) { Ui.Notify(Tr.T("Saldo individual vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Transferir para a família"), Tr.F("Seu saldo: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferToFamily(me, v))));
            });
            if (!BillsApi.HandTaken(h)) t.Btn(Tr.T("Da família..."), false, true, delegate
            {
                Bank.Normalize(h);
                int max = Bank.FamilyPool(h), v;
                if (max <= 0) { Ui.Notify(Tr.T("Fundo da família vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Pegar do fundo da família"), Tr.F("Fundo da família: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferFromFamily(me, v))));
            });
            if (CanPiggy(me) && !BillsApi.SavingsTaken)
            {
                t.Btn(Tr.T("Guardar no cofrinho..."), false, true, delegate
                {
                    int max = Bank.Spendable(me), v;
                    if (max <= 0) { Ui.Notify(Tr.T("Saldo vazio.")); return; }
                    if (!Ui.AskInt(Tr.T("Guardar"), Bank.SpendableText(me, max), max, 1, max, out v)) return;
                    Ui.Notify(Tr.F("Guardado: {0}", Bank.Money(Bank.ToSavings(me, v))));
                });
                t.Btn(Tr.T("Tirar do cofrinho..."), false, true, delegate
                {
                    SimAccount a = Bank.Account(me, true);
                    int v;
                    if (a.Savings <= 0) { Ui.Notify(Tr.T("Cofrinho vazio.")); return; }
                    if (!Ui.AskInt(Tr.T("Tirar"), Tr.F("Guardado: {0}", Bank.Money(a.Savings)), a.Savings, 1, a.Savings, out v)) return;
                    Bank.FromSavings(me, v);
                    Ui.Notify(Tr.F("Retirado: {0}", Bank.Money(v)));
                });
            }
            t.Hint = Tr.T("Para pagar contas e pensões, abra a Central financeira.");
            return t;
        }

        // ---------------- Extrato ----------------
        /// <summary>Filtro do extrato: 0 tudo, 1 entradas, 2 saidas, 3 dentro de casa. Volta a "tudo" ao abrir a janela.</summary>
        internal static int sFilter;

        /// <summary>Dinheiro que so mudou de mao dentro da casa: linha sem valor, ou o par saida/entrada de Bank.Transfer.</summary>
        private static bool Inside(Txn x, List<Txn> mine)
        {
            if (x.Amount == 0) return true;
            foreach (Txn y in mine)
                if (y != x && y.Amount == -x.Amount && y.Day == x.Day && y.Kind == x.Kind && y.Text == x.Text && y.SimId != x.SimId) return true;
            return false;
        }

        private static List<Txn> Mine(Household h)
        {
            List<Txn> l = new List<Txn>();
            foreach (Txn x in Store.Data.Transactions) if (x != null && x.HouseholdId == h.HouseholdId) l.Add(x);
            return l;
        }

        internal static BankTab ExtractTab(Household h)
        {
            BankTab t = new BankTab(Tr.T("Extrato"), Tr.T("Movimentação"), Tr.T("Quando / quem"), Tr.T("Valor"));
            t.Summary = delegate
            {
                int plus = 0, minus = 0;
                List<Txn> mine = Mine(h);
                foreach (Txn x in mine)
                {
                    if (Inside(x, mine)) continue;
                    if (x.Amount > 0) plus += x.Amount; else minus -= x.Amount;
                }
                string f = sFilter == 1 ? Tr.T("Entradas") : sFilter == 2 ? Tr.T("Saídas") : sFilter == 3 ? Tr.T("Dentro de casa") : Tr.T("Tudo");
                return Tr.F("{0} · últimos {1} dias · entrou {2} · saiu {3}", f, Math.Max(1, Store.Settings.StatementDays), Bank.Money(plus), Bank.Money(minus));
            };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                List<Txn> mine = Mine(h);
                int today = Bank.Today;
                for (int i = mine.Count - 1; i >= 0 && r.Count < 150; i--)
                {
                    Txn x = mine[i];
                    if (sFilter != 0)
                    {
                        bool inside = Inside(x, mine);
                        if (sFilter == 3 ? !inside : inside || (sFilter == 1) != (x.Amount > 0)) continue;
                    }
                    int ago = today - x.Day;
                    string when = ago <= 0 ? Tr.T("Hoje") : ago == 1 ? Tr.T("Ontem") : Tr.F("Dia {0}", x.Day);
                    SimDescription who = x.SimId != 0 ? SimDescription.Find(x.SimId) : null;
                    when += " · " + (who != null ? who.FirstName : Tr.T("família"));
                    BankRow row = new BankRow(TxnLine.Of(x, false), when, x.Amount);
                    if (x.Amount == 0) row.NoValue();
                    r.Add(row);
                }
                return r;
            };
            t.Btn(Tr.T("Tudo"), false, false, delegate { sFilter = 0; });
            t.Btn(Tr.T("Entradas"), false, false, delegate { sFilter = 1; });
            t.Btn(Tr.T("Saídas"), false, false, delegate { sFilter = 2; });
            t.Btn(Tr.T("Dentro de casa"), false, false, delegate { sFilter = 3; });
            t.Hint = Tr.T("\"Dentro de casa\" é o dinheiro que só mudou de mão na família (mesada, cofrinho, transferências).");
            return t;
        }

        // ---------------- Empréstimos: tipos e empréstimos ativos na mesma tabela ----------------
        private static BankTab LoansTab(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            BankTab t = new BankTab(Tr.T("Empréstimos"), Tr.T("Empréstimo"), Tr.T("Condições"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.F("{0} empréstimo(s) ativo(s) · Falta pagar {1}", Loans.Active(me).Count, Bank.Money(Loans.Debt(me))); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                foreach (LoanRecord x in Loans.Active(me))
                {
                    string parc = Tr.F("{0} de {1} · {2} · próxima em {3} dia(s)", x.InstallmentsTotal - x.InstallmentsLeft, x.InstallmentsTotal, Bank.Money(x.Installment), Math.Max(0, x.NextDueDay - Bank.Today));
                    r.Add(new BankRow(Tr.F("#{0} {1}", x.Id, Tr.T(x.Kind)), parc, -x.Remaining).With(x));
                }
                foreach (string k in new string[] { Loans.Personal, Loans.Vehicle, Loans.Home })
                {
                    int limit, rate, n;
                    Loans.Terms(k, out limit, out rate, out n);
                    r.Add(new BankRow(Tr.F("Pedir: {0}", Tr.T(k)), Tr.F("até {0} parcelas", n), 0).Text(Tr.F("até {0}", Bank.Money(limit))).With(k));
                }
                return r;
            };
            t.For(Tr.T("Pedir..."), true, delegate (BankRow row) { return row != null && row.Tag is string; },
                Tr.T("Escolha na tabela um tipo de empréstimo (linhas \"Pedir\")."), delegate (BankRow row)
            {
                string kind = row.Tag as string;
                if (kind == null) return;
                int lim, rt, nn, v;
                Loans.Terms(kind, out lim, out rt, out nn);
                string name = Tr.T(kind);
                if (!Ui.AskInt(name, Tr.F("Limite: {0}. {1}\nQuanto pedir?", Bank.Money(lim), Loans.Simulate(kind, lim)), Math.Min(lim, 1000), 1, Math.Max(1, lim), out v)) return;
                if (!Ui.Confirm(Tr.F("{0} de {1}:\n{2}\n\nContratar?", name, Bank.Money(v), Loans.Simulate(kind, v)), Tr.T("Contratar"), Tr.T("Cancelar"))) return;
                string err = Loans.Take(me, kind, v);
                Ui.Notify(err ?? Tr.F("Empréstimo aprovado: {0} no saldo de {1}.", Bank.Money(v), me.FirstName));
            });
            t.For(Tr.T("Pagar parcela"), false, delegate (BankRow row) { return row != null && row.Tag is LoanRecord; },
                Tr.T("Escolha na tabela um empréstimo seu (linhas com #)."), delegate (BankRow row)
            {
                LoanRecord x = row.Tag as LoanRecord;
                if (x != null && !Loans.PayInstallment(x, me)) Ui.Notify(Tr.F("Sem dinheiro para a parcela ({0}).", Bank.Money(x.Installment)));
            });
            t.For(Tr.T("Quitar..."), true, delegate (BankRow row) { return row != null && row.Tag is LoanRecord; },
                Tr.T("Escolha na tabela um empréstimo seu (linhas com #)."), delegate (BankRow row)
            {
                LoanRecord x = row.Tag as LoanRecord;
                if (x == null) return;
                int pay = Loans.Payoff(x);
                if (!Ui.Confirm(Tr.F("Quitar o empréstimo #{0} hoje por {1}?", x.Id, Bank.Money(pay)), Tr.T("Quitar"), Tr.T("Cancelar"))) return;
                Ui.Notify(Loans.PayOff(x, me) ? Tr.T("Empréstimo quitado.") : Tr.F("Sem dinheiro para quitar ({0}).", Bank.Money(pay)));
            });
            t.Hint = Tr.T("Escolha um tipo de empréstimo e clique em Pedir, ou um empréstimo seu para pagar.");
            return t;
        }

        // ---------------- Mesada ----------------
        private static string AllowanceText(AllowanceRecord a)
        {
            SimDescription p = SimDescription.Find(a.ParentId);
            string who = p != null ? p.FirstName : "?";
            if (a.Amount > 0 && a.PaysChores) return Tr.F("{0} · a cada {1} dia(s) + {2} por tarefa", who, Store.Settings.AllowanceIntervalDays, Bank.Money(a.ChorePay));
            if (a.Amount > 0) return Tr.F("{0} · a cada {1} dia(s)", who, Store.Settings.AllowanceIntervalDays);
            return Tr.F("{0} · {1} por tarefa feita", who, Bank.Money(a.ChorePay));
        }

        private static BankTab AllowanceTab(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            BankTab t = new BankTab(Tr.T("Mesada"), Tr.T("Filho"), Tr.T("Paga por"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.T("Mesadas que você paga e a sua mesada"); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                AllowanceRecord mine = Allowances.Find(me.SimDescriptionId);
                if (mine != null && mine.Active)
                    r.Add(new BankRow(Tr.F("{0} (você)", me.FirstName), AllowanceText(mine), mine.Amount > 0 ? mine.Amount : mine.ChorePay).Plain());
                foreach (AllowanceRecord a in Allowances.ByParent(me.SimDescriptionId))
                {
                    if (!a.Active) continue;
                    SimDescription c = SimDescription.Find(a.ChildId);
                    r.Add(new BankRow(c != null ? c.FullName : "?", AllowanceText(a), a.Amount > 0 ? a.Amount : a.ChorePay).Plain().With(a));
                }
                return r;
            };
            t.Btn(Tr.T("Mudar valor..."), true, true, delegate (BankRow row)
            {
                AllowanceRecord a = row.Tag as AllowanceRecord;
                if (a == null) return;
                int max = Math.Max(1, Store.Settings.AllowanceMax), val;
                if (a.Amount > 0)
                {
                    if (Ui.AskInt(Tr.T("Mesada"), Tr.F("Novo valor (máximo {0})", Bank.Money(max)), a.Amount, 1, max, out val)) { a.Amount = val; Ui.Notify(Tr.F("Mesada agora é {0}.", Bank.Money(val))); }
                }
                else if (a.PaysChores)
                {
                    if (Ui.AskInt(Tr.T("Tarefas"), Tr.F("Novo valor por tarefa (máximo {0})", Bank.Money(max)), a.ChorePay, 1, max, out val)) { a.ChorePay = val; Ui.Notify(Tr.F("Cada tarefa agora vale {0}.", Bank.Money(val))); }
                }
            });
            t.Btn(Tr.T("Parar..."), true, true, delegate (BankRow row)
            {
                AllowanceRecord a = row.Tag as AllowanceRecord;
                if (a == null) return;
                if (!Ui.Confirm(Tr.F("Parar a mesada e o pagamento de tarefas de {0}?", row.A), Tr.T("Parar"), Tr.T("Cancelar"))) return;
                a.Amount = 0; a.PaysChores = false; a.Active = false;
                Ui.Notify(Tr.T("Mesada encerrada."));
            });
            t.Btn(Tr.T("Tarefas de hoje..."), false, true, delegate { Ui.Scroll(Tr.T("Tarefas de hoje"), Chores.TodayText(me)); });
            t.Hint = Tr.T("Para dar ou pedir mesada, clique no Sim: menu Mesada.");
            return t;
        }

        // ---------------- Conta conjunta ----------------
        private static BankTab JointTab(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            BankTab t = new BankTab(Tr.T("Conta conjunta"), Tr.T("Item"), Tr.T("Detalhe"), Tr.T("Valor"));
            JointAccount j = Joints.Of(me);
            t.Summary = delegate
            {
                JointAccount x = Joints.Of(me);
                if (x == null) return Tr.T("Você não tem conta conjunta.");
                SimDescription o = Joints.Partner(x, me);
                return Tr.F("Conta conjunta com {0} · Saldo {1}", o != null ? o.FirstName : "?", Bank.Money(x.Balance));
            };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                JointAccount x = Joints.Of(me);
                if (x == null)
                {
                    foreach (SimDescription sd in sim.Household.AllSimDescriptions)
                    {
                        if (sd == null || sd == me || sd.IsDead || !sd.IsHuman || !sd.YoungAdultOrAbove || Joints.Of(sd) != null) continue;
                        r.Add(new BankRow(sd.FullName, Tr.T("pode abrir a conta com você"), 0).NoValue().With(sd));
                    }
                    if (r.Count == 0) r.Add(new BankRow(Tr.T("Não há outro adulto livre na casa para abrir conta conjunta."), "", 0).NoValue());
                    return r;
                }
                SimDescription a = SimDescription.Find(x.MemberA), b = SimDescription.Find(x.MemberB);
                r.Add(new BankRow(Tr.T("Saldo da conta"), Tr.T("dos dois titulares"), x.Balance).Plain());
                r.Add(new BankRow(Tr.T("Titular"), a != null ? a.FullName : "?", 0).NoValue());
                r.Add(new BankRow(Tr.T("Titular"), b != null ? b.FullName : "?", 0).NoValue());
                r.Add(new BankRow(Tr.T("Parte do salário enviada"), Tr.F("{0}% da parte individual", x.SalaryPct), 0).NoValue());
                r.Add(new BankRow(BillsApi.HandTaken(me.Household) ? Tr.T("Fundo da família") : Tr.T("Seu saldo pessoal"), Tr.T("para depositar"), Bank.Spendable(me)).Plain());
                return r;
            };
            if (j == null)
            {
                t.For(Tr.T("Criar..."), true, delegate (BankRow row) { return row != null && row.Tag is SimDescription; },
                    Tr.T("Escolha na tabela com quem abrir a conta."), delegate (BankRow row)
                {
                    SimDescription o = row.Tag as SimDescription;
                    if (o == null) return;
                    int pct;
                    if (!Ui.AskInt(Tr.T("Conta conjunta"), Tr.T("Que parte da sua parte individual de cada salário vai para a conta conjunta? (0 a 100)"), 0, 0, 100, out pct)) return;
                    if (!Ui.Confirm(Tr.F("Abrir conta conjunta entre {0} e {1}?", me.FullName, o.FullName), Tr.T("Abrir"), Tr.T("Cancelar"))) return;
                    string err = Joints.Create(me, o, pct);
                    Ui.Notify(err != null ? Tr.T(err) : Tr.F("Conta conjunta aberta com {0}.", o.FirstName));
                });
                t.Hint = Tr.T("Escolha na tabela com quem abrir a conta e clique em Criar.");
            }
            else
            {
                t.Btn(Tr.T("Depositar..."), false, true, delegate
                {
                    JointAccount x = Joints.Of(me);
                    int max = Bank.Spendable(me), v;
                    if (x == null) return;
                    if (max <= 0) { Ui.Notify(Tr.T("Seu saldo está vazio.")); return; }
                    if (Ui.AskInt(Tr.T("Depositar"), Bank.SpendableText(me, max), max, 1, max, out v)) Ui.Notify(Tr.F("Depositado: {0}", Bank.Money(Joints.Deposit(me, x, v))));
                });
                t.Btn(Tr.T("Sacar..."), false, true, delegate
                {
                    JointAccount x = Joints.Of(me);
                    int v;
                    if (x == null) return;
                    if (x.Balance <= 0) { Ui.Notify(Tr.T("A conta conjunta está vazia.")); return; }
                    if (Ui.AskInt(Tr.T("Sacar"), Tr.F("Saldo: {0}", Bank.Money(x.Balance)), x.Balance, 1, x.Balance, out v)) Ui.Notify(Tr.F("Sacado: {0}", Bank.Money(Joints.Withdraw(me, x, v))));
                });
                t.Btn(Tr.T("Mudar a parte..."), false, true, delegate
                {
                    JointAccount x = Joints.Of(me);
                    int v;
                    if (x == null) return;
                    if (Ui.AskInt(Tr.T("Salário"), Tr.T("Que parte da sua parte individual de cada salário vai para a conta conjunta?"), x.SalaryPct, 0, 100, out v))
                    {
                        x.SalaryPct = v;
                        Ui.Notify(Tr.F("Agora {0}% do salário vai para a conta conjunta.", v));
                    }
                });
                t.Btn(Tr.T("Encerrar..."), false, true, delegate
                {
                    JointAccount x = Joints.Of(me);
                    if (x == null) return;
                    if (Ui.Confirm(Tr.F("Encerrar a conta conjunta? O saldo de {0} será dividido entre os dois.", Bank.Money(x.Balance)), Tr.T("Encerrar"), Tr.T("Cancelar")))
                    {
                        Joints.Close(x);
                        Ui.Notify(Tr.T("Conta conjunta encerrada."));
                    }
                });
            }
            return t;
        }

        /// <summary>
        /// Monto a linha da pensão dos filhos: na coluna do meio ponho a situação e o último pagamento; o valor é o combinado "por
        /// semana", sem sinal nem cor, para não parecer dinheiro já recebido. O que entrou de verdade está no extrato.
        /// </summary>
        internal static BankRow SupportRow(string who, ChildSupportRecord c)
        {
            string when = ChildSupport.StatusText(c);
            if (c.Owed + c.Overdue > 0) when += Tr.F(" · deve {0}", Bank.Money(c.Owed + c.Overdue));
            if (c.LastPaid > 0) when += Tr.F(" · pagou {0} no dia {1}", Bank.Money(c.LastPaid), c.LastPaidDay);
            BankRow r = new BankRow(who, when, 0).NoValue().With(c);
            bool on = c.Status == ChildSupport.Agreed || c.Status == ChildSupport.Court;
            return on ? r.Text(Tr.F("{0}/semana", Bank.Money(ChildSupport.WeeklyOf(c)))) : r;
        }

        /// <summary>Paga so a pensao da linha escolhida (dos filhos ou alimenticia).</summary>
        internal static void PaySupport(BankRow row, Household h)
        {
            ChildSupportRecord c = row.Tag as ChildSupportRecord;
            if (c != null) { Ui.Notify(ChildSupport.Pay(h, null, c)); return; }
            AlimonyRecord a = row.Tag as AlimonyRecord;
            if (a != null) Divorces.PayAlimonyOne(a);
        }

        // ---------------- Doar ----------------
        private static BankTab GivingTab(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            Household h = sim.Household;
            BankTab t = new BankTab(Tr.T("Doar"), Tr.T("Família"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.F("Seu saldo {0} · Fundo da família {1}", Bank.Money(Bank.Shown(me)), Bank.Money(Bank.FamilyPool(h))); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                foreach (Household o in Household.sHouseholdList)
                {
                    if (o == null || o == h || o.IsServiceNpcHousehold || o.IsTouristHousehold || o.IsAlienHousehold || o.IsPreviousTravelerHousehold || o.LotHome == null) continue;
                    int people = 0;
                    foreach (SimDescription sd in o.AllSimDescriptions) if (sd != null) people++;
                    r.Add(new BankRow(Tr.F("Família {0}", o.Name), Tr.F("{0} morador(es) · doar", people), 0).NoValue().With(o));
                }
                List<Txn> all = Store.Data.Transactions;
                int n = 0;
                for (int i = all.Count - 1; i >= 0 && n < 40; i--)
                {
                    Txn x = all[i];
                    if (x.HouseholdId != h.HouseholdId || x.Kind == null || x.Kind.IndexOf("Doaç") < 0 && x.Kind.IndexOf("Doac") < 0) continue;
                    r.Add(new BankRow(TxnLine.Of(x, false), Tr.F("Dia {0}", x.Day), x.Amount));
                    n++;
                }
                return r;
            };
            t.For(Tr.T("Doar..."), true, delegate (BankRow row) { return row != null && row.Tag is Household; },
                Tr.T("Escolha na tabela a família que vai receber."), delegate (BankRow row)
            {
                Household to = row.Tag as Household;
                if (to == null) return;
                int max = sim.Household.FamilyFunds, v;
                if (!Ui.AskInt(Tr.F("Doar para {0}", to.Name), Tr.F("Quanto doar? (disponível {0})", Bank.Money(max)), Math.Min(500, max), 1, Math.Max(1, max), out v)) return;
                string err = Donations.Give(me, to, v);
                Ui.Notify(err ?? Tr.F("Doado {0} para a família {1}.", Bank.Money(v), to.Name));
            });
            t.Hint = Tr.T("Escolha uma família na tabela e clique em Doar.");
            return t;
        }

        /// <summary>Doar a outra familia (mesmo fluxo do menu BankruptSim › Doações).</summary>
        public static void Donate(Sim s)
        {
            List<Household> hs = new List<Household>();
            List<string> names = new List<string>();
            foreach (Household h in Household.sHouseholdList)
            {
                if (h == null || h == s.Household || h.IsServiceNpcHousehold || h.IsTouristHousehold || h.IsAlienHousehold || h.IsPreviousTravelerHousehold || h.LotHome == null) continue;
                hs.Add(h); names.Add(h.Name);
            }
            if (hs.Count == 0) { Ui.Notify(Tr.T("Nenhuma outra família encontrada.")); return; }
            int i = Ui.Pick(Tr.T("Doar para qual família?"), names, null, Tr.T("Doar"), Tr.T("Cancelar"));
            if (i < 0) return;
            int max = s.Household.FamilyFunds, v;
            if (!Ui.AskInt(Tr.F("Doar para {0}", hs[i].Name), Tr.F("Quanto doar? (disponível {0})", Bank.Money(max)), Math.Min(500, max), 1, Math.Max(1, max), out v)) return;
            string err = Donations.Give(s.SimDescription, hs[i], v);
            Ui.Notify(err ?? Tr.F("Doado {0} para a família {1}.", Bank.Money(v), hs[i].Name));
        }

        // ---------------- Cofre do governo (antes era um submenu do BankruptSim) ----------------
        private static BankTab VaultTab(Sim sim)
        {
            SimDescription me = sim.SimDescription;
            BankTab t = new BankTab(Tr.T("Cofre do governo"), Tr.T("Item"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.F("Cofre do governo: {0}", Bank.Money(Store.Data.VaultBalance)); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                r.Add(new BankRow(Tr.T("Saldo do cofre"), Tr.T("recebe impostos e paga benefícios"), Store.Data.VaultBalance).Plain());
                r.Add(new BankRow(Tr.T("Fundador"), Tr.T("só um Fundador pode sacar para obra pública"), 0).Text(Tr.T(Taxes.IsFounder(me) ? "Sim" : "Não")));
                return r;
            };
            t.Btn(Tr.T(Taxes.IsFounder(me) ? "Remover título de Fundador" : "Tornar este Sim Fundador"), false, false, delegate
            {
                bool now = !Taxes.IsFounder(me);
                Taxes.SetFounder(me, now);
                Ui.Notify(now ? Tr.F("{0} agora é Fundador.", me.FullName) : Tr.F("{0} deixou de ser Fundador.", me.FullName));
            });
            if (Taxes.IsFounder(me))
                t.Btn(Tr.T("Sacar para obra pública..."), false, true, delegate
                {
                    int v, max = Store.Data.VaultBalance;
                    if (max <= 0) { Ui.Notify(Tr.T("O cofre está vazio.")); return; }
                    if (!Ui.AskInt(Tr.T("Obra pública"), Tr.F("Cofre: {0}. Quanto sacar?", Bank.Money(max)), max, 1, max, out v)) return;
                    string err = Taxes.FounderWithdraw(me, v);
                    Ui.Notify(err ?? Tr.F("Sacado {0} para obra pública. O valor está no saldo de {1}.", Bank.Money(v), me.FirstName));
                });
            t.Hint = Tr.T("O cofre recebe os impostos da cidade e paga os benefícios sociais.");
            return t;
        }

        // ---------------- Transporte ----------------
        /// <summary>Mostro esta aba na Central financeira.</summary>
        internal static BankTab TransportTab(Household h)
        {
            BankTab t = new BankTab(Tr.T("Transporte"), Tr.T("Viagem"), Tr.T("Dia"), Tr.T("Valor"));
            t.Summary = delegate
            {
                int week = 0, today = Bank.Today;
                foreach (Txn x in Store.Data.Totals)
                    if (x.HouseholdId == h.HouseholdId && x.Kind == "Transporte" && today - x.Day < 7) week += -x.Amount;
                return Store.Settings.TransportEnabled ? Tr.F("Gastos com transporte nos últimos 7 dias: {0}", Bank.Money(week)) : Tr.T("A cobrança de transporte está desligada.");
            };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                List<Txn> all = Store.Data.Transactions;
                for (int i = all.Count - 1; i >= 0 && r.Count < 80; i--)
                {
                    Txn x = all[i];
                    if (x.HouseholdId != h.HouseholdId || x.Kind != "Transporte") continue;
                    SimDescription sd = SimDescription.Find(x.SimId);
                    r.Add(new BankRow((x.Text ?? "") + (sd != null ? " · " + sd.FirstName : ""), Tr.F("Dia {0}", x.Day), x.Amount));
                }
                return r;
            };
            t.Open(Tr.T("Configurações..."), delegate { SettingsDialog.Show(); });
            t.Hint = Tr.T("Preços de táxi e metrô: Configurações › Transporte.");
            return t;
        }
    }
}
