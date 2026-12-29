using System;
using System.Collections.Generic;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Fiz as Configurações no mesmo estilo do Banco: categorias na lista à esquerda, opções na tabela do jogo
    /// (Opção | Faixa | Valor) e botões "−", "+" e "Sim / Não" que agem na opção escolhida. Os passos de - e + são os de
    /// SettingsDialog.Next (de 7, "-" vai a 6 e "+" a 8). Não uso caixa de digitar dentro da janela.
    /// </summary>
    public static class SettingsPages
    {
        public static bool Show() { return Show(0); }

        public static bool Show(int tab)
        {
            return BankWindow.Show(Tr.T("Configurações da economia"), Build, tab);
        }

        private static List<BankTab> Build()
        {
            List<string> cats = new List<string>();
            foreach (SettingDef d in SettingDef.All)
                if (!cats.Contains(d.Category)) cats.Add(d.Category);
            List<BankTab> l = new List<BankTab>();
            foreach (string c in cats) l.Add(Tab(c));
            l.Add(Tools());
            return l;
        }

        private static string Range(SettingDef d)
        {
            if (d.IsBool) return Tr.T("Sim ou Não");
            if (d.Suffix == "dia") return Tr.T("dia da semana");
            string suf = d.Suffix == "x10" ? "%" : d.Suffix;
            if (d.Suffix == "x10") return Tr.F("de {0} a {1}", (d.Min / 10) + "," + (d.Min % 10) + suf, (d.Max / 10) + "," + (d.Max % 10) + suf);
            return Tr.F("de {0} a {1}", d.Min + suf, d.Max + suf);
        }

        private static BankTab Tab(string cat)
        {
            BankTab t = new BankTab(Tr.T(cat), Tr.T("Opção"), Tr.T("Faixa"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.T("Escolha uma opção na tabela e use os botões embaixo."); };
            t.Rows = delegate
            {
                EconomySettings st = Store.Settings;
                List<BankRow> r = new List<BankRow>();
                foreach (SettingDef d in SettingDef.All)
                    if (d.Category == cat)
                        r.Add(new BankRow(Tr.T(d.Label), Range(d), 0).Text(d.ValueText(st)).With(d));
                return r;
            };
            t.Btn("−", true, false, delegate (BankRow row) { Change(row, -1); });
            t.Btn("+", true, false, delegate (BankRow row) { Change(row, 1); });
            t.Btn(Tr.T("Sim / Não"), true, false, delegate (BankRow row) { Change(row, 0); });
            t.Hint = Tr.T("− e + mudam números; Sim / Não liga ou desliga. Vale na hora.");
            return t;
        }

        /// <summary>O que antes ficava solto no submenu Configurações do BankruptSim: restaurar, devolver saldos, sobre.</summary>
        private static BankTab Tools()
        {
            BankTab t = new BankTab(Tr.T("Ferramentas"), Tr.T("Item"), Tr.T("Detalhe"), Tr.T("Valor"));
            t.Summary = delegate { return Tr.F("BankruptSim {0}", EconomiaPlugin.Versao); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                r.Add(new BankRow(Tr.T("Versão do mod"), "BankruptSim", 0).Text(EconomiaPlugin.Versao));
                r.Add(new BankRow(Tr.T("Mono Patcher"), "", 0).Text("" + MonoPatcherLib.MonoPatcher.Version));
                return r;
            };
            t.Btn(Tr.T("Restaurar padrões..."), false, true, delegate
            {
                if (!Ui.Confirm(Tr.T("Voltar todas as configurações ao padrão? (saldos, contas e empréstimos não mudam)"), Tr.T("Restaurar"), Tr.T("Cancelar"))) return;
                Store.Data.Settings = new EconomySettings();
                Curfew.Apply();   // o toque de recolher muda o jogo na hora: tem que ser reaplicado
                Ui.Notify(Tr.T("Configurações restauradas."));
            });
            t.Btn(Tr.T("Devolver saldos à família..."), false, true, delegate
            {
                Sims3.Gameplay.CAS.Household h = Sims3.Gameplay.CAS.Household.ActiveHousehold;
                if (h == null) return;
                if (!Ui.Confirm(Tr.T("Zerar os saldos individuais desta família? O dinheiro continua no fundo da família."), Tr.T("Zerar"), Tr.T("Cancelar"))) return;
                foreach (SimAccount acc in Store.Data.Accounts)
                    if (acc.HouseholdId == h.HouseholdId) acc.Balance = 0;
                Ui.Notify(Tr.T("Saldos individuais devolvidos ao fundo da família."));
            });
            t.Hint = Tr.T("Restaurar padrões não mexe em saldos, contas nem empréstimos.");
            return t;
        }

        private static void Change(BankRow row, int dir)
        {
            SettingDef d = row.Tag as SettingDef;
            if (d == null) return;
            EconomySettings st = Store.Settings;
            if (d.IsBool) { d.SetB(st, !d.GetB(st)); return; }   // em opção Sim/Não, qualquer botão troca
            if (dir == 0) return;
            d.SetI(st, SettingsDialog.Next(d, d.GetI(st), dir));
        }
    }
}
