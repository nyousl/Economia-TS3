using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>
    /// Conta conjunta de dois Sims da mesma casa. O saldo e dinheiro real do jogo (parte do total, como o saldo individual);
    /// ao encerrar, divide em partes iguais entre os dois. Pode receber uma parte do salario e pagar as contas da casa.
    /// </summary>
    public static class Joints
    {
        public static JointAccount Of(SimDescription sd)
        {
            if (sd == null) return null;
            foreach (JointAccount j in Store.Data.Joints)
            {
                if (j.MemberA == sd.SimDescriptionId || j.MemberB == sd.SimDescriptionId) return j;
            }
            return null;
        }

        public static SimDescription Partner(JointAccount j, SimDescription sd)
        {
            return SimDescription.Find(j.MemberA == sd.SimDescriptionId ? j.MemberB : j.MemberA);
        }

        /// <summary>Retorna null se criou, ou o motivo da recusa.</summary>
        public static string Create(SimDescription a, SimDescription b, int salaryPct)
        {
            if (a == null || b == null || a == b) return Tr.T("Escolha outro Sim.");
            if (a.Household == null || a.Household != b.Household) return Tr.T("Os dois precisam morar na mesma casa.");
            if (!a.YoungAdultOrAbove || !b.YoungAdultOrAbove) return Tr.T("Somente jovens adultos ou mais velhos abrem conta conjunta.");
            if (Of(a) != null || Of(b) != null) return Tr.T("Um dos dois já tem conta conjunta.");
            JointAccount j = new JointAccount();
            j.Id = Store.NewId();
            j.HouseholdId = a.Household.HouseholdId;
            j.MemberA = a.SimDescriptionId;
            j.MemberB = b.SimDescriptionId;
            j.SalaryPct = Math.Max(0, Math.Min(100, salaryPct));
            Store.Data.Joints.Add(j);
            Moods.Give(a, Mood.JointOpen);
            Moods.Give(b, Mood.JointOpen);
            Bank.AddTxn(j.HouseholdId, a.SimDescriptionId, "Conta conjunta", 0, "Aberta por " + a.FullName + " e " + b.FullName);
            return null;
        }

        public static int Deposit(SimDescription sd, JointAccount j, int amount)
        {
            SimAccount a = Bank.Account(sd, true);
            int v = Math.Max(0, Math.Min(amount, Bank.Spendable(sd)));
            a.Balance -= Math.Min(a.Balance, v);
            j.Balance += v;
            if (v > 0) Bank.AddTxn(j.HouseholdId, sd.SimDescriptionId, "Conta conjunta", 0, "Depósito de " + Bank.Money(v));
            return v;
        }

        public static int Withdraw(SimDescription sd, JointAccount j, int amount)
        {
            int v = Math.Max(0, Math.Min(amount, j.Balance));
            j.Balance -= v;
            if (!BillsApi.HandTaken(sd.Household)) Bank.Account(sd, true).Balance += v;
            if (v > 0) Bank.AddTxn(j.HouseholdId, sd.SimDescriptionId, "Conta conjunta", 0, "Saque de " + Bank.Money(v));
            return v;
        }

        /// <summary>Encerra: divide o saldo entre os dois (ou para quem ficou). Sem ninguem, volta ao fundo da familia.</summary>
        public static void Close(JointAccount j)
        {
            SimDescription a = SimDescription.Find(j.MemberA), b = SimDescription.Find(j.MemberB);
            bool okA = a != null && !a.IsDead && a.Household != null && a.Household.HouseholdId == j.HouseholdId;
            bool okB = b != null && !b.IsDead && b.Household != null && b.Household.HouseholdId == j.HouseholdId;
            int bal = j.Balance;
            j.Balance = 0;
            Store.Data.Joints.Remove(j);
            if (okA && okB)
            {
                Bank.Account(a, true).Balance += bal - bal / 2;
                Bank.Account(b, true).Balance += bal / 2;
            }
            else if (okA) Bank.Account(a, true).Balance += bal;
            else if (okB) Bank.Account(b, true).Balance += bal;
            // sem ninguem: o valor continua no total do jogo, agora como fundo da familia
        }

        public static void CloseBetween(SimDescription a, SimDescription b)
        {
            JointAccount j = Of(a);
            if (j != null && Partner(j, a) == b) Close(j);
        }

        /// <summary>Encerra contas de quem morreu ou saiu da casa.</summary>
        public static void Validate(Household h)
        {
            foreach (JointAccount j in new List<JointAccount>(Store.Data.Joints))
            {
                if (j.HouseholdId != h.HouseholdId) continue;
                SimDescription a = SimDescription.Find(j.MemberA), b = SimDescription.Find(j.MemberB);
                bool okA = a != null && !a.IsDead && a.Household == h;
                bool okB = b != null && !b.IsDead && b.Household == h;
                if (!okA || !okB) Close(j);
            }
        }

        /// <summary>Paga as contas em aberto usando o dinheiro da conta conjunta. Retorna quantas pagou.</summary>
        public static int PayBills(Household h, JointAccount j, out int paid)
        {
            paid = 0;
            int open = Bills.OpenTotal(h);
            int move = Math.Min(j.Balance, open);
            if (move <= 0) return 0;
            // o dinheiro passa pelo fundo da familia e e cobrado conta a conta; o que sobrar volta para a conta conjunta
            j.Balance -= move;                     // o valor passa a ser fundo da familia (o total do jogo nao muda)
            List<BillRecord> open2 = Bills.Open(h);
            open2.Sort(delegate (BillRecord x, BillRecord y) { return x.DueDay.CompareTo(y.DueDay); });
            int n = 0;
            foreach (BillRecord b in open2)
            {
                if (paid + b.Total > move) break;    // so paga o que a conta conjunta cobre
                int t = b.Total;
                if (!Bills.Pay(b, null)) break;
                paid += t;
                n++;
            }
            j.Balance += move - paid;              // o que sobrou volta para a conta conjunta
            return n;
        }

        // ---------------- menu ----------------

        public static void Menu(Sim s)
        {
            SimDescription me = s.SimDescription;
            JointAccount j = Of(me);
            if (j == null) { CreateFlow(s); return; }

            while (true)
            {
                j = Of(me);
                if (j == null) return;
                SimDescription other = Partner(j, me);
                List<string> acts = new List<string>();
                List<string> vals = new List<string>();
                acts.Add("Ver saldo"); vals.Add(Bank.Money(j.Balance));
                acts.Add("Depositar..."); vals.Add(Bank.SpendableText(me, Bank.Spendable(me)));
                acts.Add("Sacar..."); vals.Add("");
                acts.Add("Pagar contas pela conta conjunta"); vals.Add(Bank.Money(Bills.OpenTotal(s.Household)) + " em aberto");
                acts.Add("Parte do salário enviada para ela"); vals.Add(j.SalaryPct + "%");
                acts.Add("Encerrar conta conjunta"); vals.Add("");
                int k = Ui.Pick(Tr.F("Conta conjunta com {0}", (other != null ? other.FirstName : "?")), acts, vals, Tr.T("OK"), Tr.T("Voltar"));
                if (k < 0) return;
                int v;
                switch (k)
                {
                    case 0:
                        Ui.Show(Tr.T("Conta conjunta"), Tr.F("Saldo: {0}\nTitulares: {1} e {2}\nSalario enviado: {3}% da parte individual.", Bank.Money(j.Balance), me.FullName, (other != null ? other.FullName : "?"), j.SalaryPct));
                        break;
                    case 1:
                        {
                            int max = Bank.Spendable(me);
                            if (max <= 0) { Ui.Notify(Tr.T("Seu saldo está vazio.")); break; }
                            if (Ui.AskInt(Tr.T("Depositar"), Bank.SpendableText(me, max), max, 1, max, out v)) Ui.Notify(Tr.F("Depositado: {0}", Bank.Money(Deposit(me, j, v))));
                            break;
                        }
                    case 2:
                        {
                            if (j.Balance <= 0) { Ui.Notify(Tr.T("A conta conjunta está vazia.")); break; }
                            if (Ui.AskInt(Tr.T("Sacar"), Tr.F("Saldo: {0}", Bank.Money(j.Balance)), j.Balance, 1, j.Balance, out v)) Ui.Notify(Tr.F("Sacado: {0}", Bank.Money(Withdraw(me, j, v))));
                            break;
                        }
                    case 3:
                        {
                            int paid;
                            int n = PayBills(s.Household, j, out paid);
                            Ui.Notify(n > 0 ? Tr.F("{0} conta(s) paga(s): {1}", n, Bank.Money(paid)) : Tr.T("Nenhuma conta paga (sem contas em aberto ou conta conjunta vazia)."));
                            break;
                        }
                    case 4:
                        if (Ui.AskInt(Tr.T("Salário"), Tr.T("Que parte da sua parte individual de cada salário vai para a conta conjunta?"), j.SalaryPct, 0, 100, out v))
                        {
                            j.SalaryPct = v;
                            Ui.Notify(Tr.F("Agora {0}% do salário vai para a conta conjunta.", v));
                        }
                        break;
                    case 5:
                        if (Ui.Confirm(Tr.F("Encerrar a conta conjunta? O saldo de {0} será dividido entre os dois.", Bank.Money(j.Balance)), Tr.T("Encerrar"), Tr.T("Cancelar")))
                        {
                            Close(j);
                            Ui.Notify(Tr.T("Conta conjunta encerrada."));
                            return;
                        }
                        break;
                }
            }
        }

        private static void CreateFlow(Sim s)
        {
            SimDescription me = s.SimDescription;
            if (!me.YoungAdultOrAbove) { Ui.Notify(Tr.T("Somente jovens adultos ou mais velhos abrem conta conjunta.")); return; }
            List<SimDescription> cands = new List<SimDescription>();
            List<string> names = new List<string>();
            foreach (SimDescription sd in s.Household.AllSimDescriptions)
            {
                if (sd == null || sd == me || sd.IsDead || !sd.IsHuman || !sd.YoungAdultOrAbove || Of(sd) != null) continue;
                cands.Add(sd); names.Add(sd.FullName);
            }
            if (cands.Count == 0) { Ui.Notify(Tr.T("Não há outro adulto livre na casa para abrir conta conjunta.")); return; }
            int i = Ui.Pick(Tr.T("Conta conjunta com quem?"), names, null, Tr.T("Escolher"), Tr.T("Cancelar"));
            if (i < 0) return;
            int pct;
            if (!Ui.AskInt(Tr.T("Conta conjunta"), Tr.T("Que parte da sua parte individual de cada salário vai para a conta conjunta? (0 a 100)"), 0, 0, 100, out pct)) return;
            if (!Ui.Confirm(Tr.F("Abrir conta conjunta entre {0} e {1}?", me.FullName, cands[i].FullName), Tr.T("Abrir"), Tr.T("Cancelar"))) return;
            string err = Create(me, cands[i], pct);
            Ui.Notify(err ?? Tr.F("Conta conjunta aberta com {0}.", cands[i].FirstName));
        }
    }
}
