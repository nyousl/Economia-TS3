using System;
using System.Collections.Generic;
using System.Text;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>Linha curta do extrato para as janelas (Central e Banco): "Dia N - Tipo - detalhe resumido", até ~52 letras.</summary>
    public static class TxnLine
    {
        private const int Max = 52;

        /// <summary>Tipos gravados por versões antigas sem acento: mostrados com acento.</summary>
        public static string Name(string k)
        {
            switch (k)
            {
                case "Agua": return "Água";
                case "Gas": return "Gás";
                case "Gas encanado": return "Gás encanado";
                case "Eletricidade": return "Energia";
                case "Salario": return "Salário";
                case "Bonus": return "Bônus";
                case "Ferias": return "Férias";
                case "Heranca": return "Herança";
                case "Quitacao": return "Quitação";
                case "Transferencia": return "Transferência";
                case "Doacao enviada": return "Doação enviada";
                case "Divida ativa": return "Dívida ativa";
                case "Imposto patrimonio": return "Imposto patrimônio";
                case "Multa emprestimo": return "Multa empréstimo";
                case "Obra publica": return "Obra pública";
                default: return k ?? "";
            }
        }

        /// <summary>Tipo ja traduzido. "Conta Água" vira "Conta" + "Água", cada parte com a sua traducao.</summary>
        public static string Kind(string k)
        {
            k = Name(k);
            if (k.StartsWith("Conta ") && k != "Conta conjunta") return Tr.F("Conta: {0}", Tr.T(Name(k.Substring(6))));
            return Tr.T(k);
        }

        /// <summary>"Fulano -> Beltrana (filho: Ana)" vira "recebida de Fulano, por Ana" ou "paga a Beltrana, por Ana".</summary>
        private static string Support(Txn t)
        {
            string d = t.Text ?? "";
            int ar = d.IndexOf(" -> ");
            if (ar < 0) return null;
            string from = d.Substring(0, ar), to = d.Substring(ar + 4), kid = "";
            int c = from.LastIndexOf(": ");
            if (c >= 0) from = from.Substring(c + 2);                    // "Atraso descontado: Fulano"
            int p = to.LastIndexOf(" (");
            if (p > 0)
            {
                kid = to.Substring(p + 2).TrimEnd(')');
                int k = kid.IndexOf(": ");
                if (k >= 0) kid = kid.Substring(k + 2);
                to = to.Substring(0, p);
            }
            string s = t.Amount > 0 ? Tr.F("recebida de {0}", from) : Tr.F("paga a {0}", to);
            return kid.Length > 0 ? s + Tr.F(", por {0}", kid) : s;
        }

        public static string Of(Txn t) { return Of(t, true); }

        /// <summary>withDay=false: sem o "Dia N - " do começo (as tabelas já têm a coluna Dia).</summary>
        public static string Of(Txn t, bool withDay)
        {
            string kind = Kind(t.Kind);
            string d = t.Text ?? "";
            if (t.Kind == "Contas pagas no correio" && d.IndexOf(',') >= 0)
                d = Tr.F("{0} conta(s)", d.Split(',').Length);          // saves antigos: lista inteira das contas
            int cut = d.IndexOfAny(new char[] { ':', '(' });
            if (t.Kind == "Pensão dos filhos" || t.Kind == "Pensão alimentícia") { string sup = Support(t); if (sup != null) { d = sup; cut = -1; } }
            if (cut > 0) d = d.Substring(0, cut).TrimEnd();             // "Fulano: §x ao Sim..." -> "Fulano"
            string s = (withDay ? Tr.F("Dia {0} - {1}", t.Day, kind) : kind) + (d.Length > 0 ? " - " + d : "");
            return s.Length > Max ? s.Substring(0, Max - 3).TrimEnd() + "..." : s;
        }
    }

    /// <summary>Extrato e resumos semanal/mensal (texto mostrado na caixa de correio, computador ou celular).</summary>
    public static class Statement
    {
        public static string Balances(Household h)
        {
            Bank.Normalize(h);
            StringBuilder b = new StringBuilder();
            b.Append(Tr.T("Fundo total do jogo: ")).Append(Bank.Money(h.FamilyFunds)).Append('\n');
            b.Append(Tr.T("Fundo da família: ")).Append(Bank.Money(Bank.FamilyPool(h))).Append('\n');
            foreach (SimDescription sd in h.AllSimDescriptions)
            {
                if (sd == null || !sd.IsHuman) continue;
                b.Append("  ").Append(sd.FullName).Append(": ").Append(Bank.Money(Bank.Shown(sd)));
                SimAccount sav = Bank.Account(sd, false);
                if (sav != null && sav.Savings > 0) b.Append(Tr.T(" + cofrinho ")).Append(Bank.Money(sav.Savings));
                if (Taxes.IsFounder(sd)) b.Append(Tr.T(" [Fundador]"));
                int debt = Loans.Debt(sd);
                if (debt > 0) b.Append(Tr.T(" (dívida ")).Append(Bank.Money(debt)).Append(')');
                b.Append('\n');
            }
            foreach (JointAccount j in Store.Data.Joints)
            {
                if (j.HouseholdId != h.HouseholdId) continue;
                SimDescription x = SimDescription.Find(j.MemberA), y = SimDescription.Find(j.MemberB);
                b.Append(Tr.T("Conta conjunta ")).Append(x != null ? x.FirstName : "?").Append(Tr.T(" e ")).Append(y != null ? y.FirstName : "?")
                 .Append(": ").Append(Bank.Money(j.Balance)).Append('\n');
            }
            int open = Bills.OpenTotal(h);
            if (open > 0) b.Append(Tr.T("Contas em aberto: ")).Append(Bank.Money(open)).Append('\n');
            b.Append(Tr.T("Cofre do governo: ")).Append(Bank.Money(Store.Data.VaultBalance));
            return b.ToString();
        }

        public static string Summary(Household h, int days)
        {
            int from = Bank.Today - days;
            Dictionary<string, int> byKind = new Dictionary<string, int>();
            int inSum = 0, outSum = 0;
            foreach (Txn t in Store.Data.Totals)
            {
                if (t.HouseholdId != h.HouseholdId || t.Day <= from) continue;
                int v;
                byKind.TryGetValue(t.Kind, out v);
                byKind[t.Kind] = v + t.Amount;
                if (t.Amount > 0) inSum += t.Amount; else outSum -= t.Amount;
            }
            StringBuilder b = new StringBuilder();
            b.Append(Tr.T("Últimos ")).Append(days).Append(Tr.T(" dias\nEntradas: ")).Append(Bank.Money(inSum))
             .Append(Tr.T("\nSaídas: ")).Append(Bank.Money(outSum)).Append('\n');
            foreach (KeyValuePair<string, int> kv in byKind)
            {
                if (kv.Value == 0) continue;
                b.Append("  ").Append(Tr.T(kv.Key)).Append(": ").Append(kv.Value > 0 ? "+" : "-").Append(Bank.Money(Math.Abs(kv.Value))).Append('\n');
            }
            return b.ToString();
        }

        public static string History(Household h, int max)
        {
            List<Txn> l = new List<Txn>();
            foreach (Txn t in Store.Data.Transactions)
            {
                if (t.HouseholdId == h.HouseholdId) l.Add(t);
            }
            StringBuilder b = new StringBuilder();
            int start = Math.Max(0, l.Count - max);
            for (int i = l.Count - 1; i >= start; i--)
            {
                Txn t = l[i];
                b.Append(Tr.T("Dia ")).Append(t.Day).Append(" - ").Append(Tr.T(t.Kind));
                if (t.Amount != 0) b.Append(' ').Append(t.Amount > 0 ? "+" : "-").Append(Bank.Money(Math.Abs(t.Amount)));
                if (t.Text.Length > 0) b.Append(" - ").Append(t.Text);
                b.Append('\n');
            }
            if (l.Count == 0) b.Append(Tr.T("Nenhuma movimentação registrada ainda."));
            return b.ToString();
        }

        public static string OpenBills(Household h)
        {
            StringBuilder b = new StringBuilder();
            int today = Bank.Today;
            foreach (BillRecord r in Bills.Open(h))
            {
                b.Append('#').Append(r.Id).Append(' ').Append(Tr.T(r.Kind)).Append(": ").Append(Bank.Money(r.Total));
                if (r.Penalty > 0) b.Append(Tr.T(" (multa/juros ")).Append(Bank.Money(r.Penalty)).Append(')');
                int d = r.DueDay - today;
                if (d >= 0) b.Append(Tr.T(" - vence em ")).Append(d).Append(Tr.T(" dia(s)"));
                else b.Append(Tr.T(" - ATRASADA há ")).Append(-d).Append(Tr.T(" dia(s)"));
                b.Append('\n');
            }
            if (b.Length == 0) b.Append(Tr.T("Nenhuma conta em aberto."));
            return b.ToString();
        }

        public static string BillHistory(Household h)
        {
            StringBuilder b = new StringBuilder();
            List<BillRecord> all = new List<BillRecord>();
            foreach (BillRecord r in Store.Data.Bills)
            {
                if (r.HouseholdId == h.HouseholdId && (r.Paid || !BillsApi.Paused(r.Kind))) all.Add(r);
            }
            for (int i = all.Count - 1; i >= Math.Max(0, all.Count - 25); i--)
            {
                BillRecord r = all[i];
                b.Append(Tr.T("Dia ")).Append(r.IssuedDay).Append(" #").Append(r.Id).Append(' ').Append(Tr.T(r.Kind)).Append(' ').Append(Bank.Money(r.Total));
                b.Append(r.Paid ? Tr.F(" - paga no dia {0}", r.PaidDay) : Tr.T(" - em aberto")).Append('\n');
            }
            if (all.Count == 0) b.Append(Tr.T("Nenhuma conta emitida ainda."));
            return b.ToString();
        }

        public static string LoansText(Household h)
        {
            StringBuilder b = new StringBuilder();
            foreach (LoanRecord l in Store.Data.Loans)
            {
                if (l.HouseholdId != h.HouseholdId) continue;
                SimDescription sd = SimDescription.Find(l.SimId);
                b.Append('#').Append(l.Id).Append(' ').Append(Tr.T(l.Kind)).Append(" - ").Append(sd != null ? sd.FullName : "?").Append('\n');
                if (l.Remaining <= 0)
                {
                    b.Append(Tr.T("   Quitado.\n"));
                    continue;
                }
                b.Append(Tr.T("   Falta ")).Append(Bank.Money(l.Remaining)).Append(Tr.T(" em ")).Append(l.InstallmentsLeft).Append(Tr.T(" parcela(s) de "))
                 .Append(Bank.Money(l.Installment)).Append(Tr.T(". Próxima em ")).Append(Math.Max(0, l.NextDueDay - Bank.Today))
                 .Append(Tr.T(" dia(s). Quitar hoje: ")).Append(Bank.Money(Loans.Payoff(l)));
                if (l.LateCount > 0) b.Append(Tr.T(". Atrasos: ")).Append(l.LateCount);
                b.Append('\n');
            }
            if (b.Length == 0) b.Append(Tr.T("Nenhum empréstimo."));
            return b.ToString();
        }
    }
}
