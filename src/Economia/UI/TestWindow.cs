using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.UI;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Janela de TESTE (layout "EconomiaTeste"): uso para conferir em jogo se a tabela do próprio jogo (TableContainer +
    /// ColumnControl + célula "TableText", como na janela de Imobiliária) funciona num layout do mod: cabeçalho, linhas com
    /// cor alternada, rolagem, clicar numa linha e ordenar pela coluna. Nada aqui muda dinheiro: só mostro.
    /// </summary>
    public class TestWindow : PausedDialog
    {
        private const uint TableId = 500u;
        private static readonly string[] TabNames = { "Extrato", "Contas", "Moradores", "Rolagem (30 linhas)" };

        private readonly Sim mSim;
        private int mTab;
        private TableContainer mTable;
        private readonly List<string> mLabels = new List<string>();
        public bool Attached;

        public static void Show(Sim sim)
        {
            string why = "";
            try
            {
                if (ModalDialog.EnableModalDialogs)
                {
                    TestWindow d = new TestWindow(sim);
                    if (d.mModalDialogWindow != null && d.Attached) { d.StartModal(); return; }
                    why = d.mModalDialogWindow == null ? "layout não carregou" : "janela sem pai";
                    try { d.Dispose(); } catch (Exception) { }
                }
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                Log.Write("TestWindow: " + ex);
            }
            Ui.Notify(Tr.F("Janela \"{0}\" indisponível ({1}).", Tr.T("Teste da tabela do jogo"), why));
        }

        private TestWindow(Sim sim)
            : base("EconomiaTeste", PauseMode.NoPause)
        {
            mSim = sim;
            if (mModalDialogWindow == null) return;
            for (int i = 0; i < TabNames.Length; i++)
            {
                Button b = mModalDialogWindow.GetChildByID((uint)(200 + i), true) as Button;
                if (b != null) b.Click += OnTab;
            }
            if (mModalDialogWindow.Parent == null)
            {
                Window root = UIManager.GetMainWindow();
                if (root != null) root.AddChild(mModalDialogWindow);
            }
            Attached = mModalDialogWindow.Parent != null;
            if (!Attached) return;
            mModalDialogWindow.CenterInParent();
            Button ok = mModalDialogWindow.GetChildByID(2u, true) as Button;
            if (ok != null) ok.Click += OnOk;
            OkayID = 2u;
            SelectedID = 2u;

            mTable = mModalDialogWindow.GetChildByID(TableId, true) as TableContainer;
            if (mTable != null) mTable.SelectionChanged += OnRowSelected;
            SetText(3, Tr.T("Teste da tabela do jogo"));
            Fill();
        }

        private void OnTab(WindowBase sender, UIButtonClickEventArgs e)
        {
            e.Handled = true;
            int t = (int)sender.ID - 200;
            if (t >= 0 && t < TabNames.Length && t != mTab) { mTab = t; Fill(); }
        }

        /// <summary>Monta a aba atual: cabecalhos e linhas da tabela.</summary>
        private void Fill()
        {
            for (int i = 0; i < TabNames.Length; i++) SetButton(200 + i, Tr.T(TabNames[i]), i == mTab);
            SetText(250, Tr.T(TabNames[mTab]).ToUpper());
            if (mTable == null)
            {
                SetText(263, Tr.T("A tabela do jogo não carregou nesta janela (o teste falhou)."));
                return;
            }
            try
            {
                mTable.Clear();
                mLabels.Clear();
                Household h = mSim != null ? mSim.Household : null;
                switch (mTab)
                {
                    case 0:
                        Headers(Tr.T("Movimentação"), Tr.T("Dia"), Tr.T("Valor"));
                        if (h != null)
                        {
                            List<Txn> all = Store.Data.Transactions;
                            for (int i = all.Count - 1, n = 0; i >= 0 && n < 60; i--)
                            {
                                Txn t = all[i];
                                if (t.HouseholdId != h.HouseholdId) continue;
                                Row(TxnLine.Of(t), Tr.F("Dia {0}", t.Day), t.Amount, true);
                                n++;
                            }
                        }
                        break;
                    case 1:
                        Headers(Tr.T("Conta"), Tr.T("Vence"), Tr.T("Valor"));
                        if (h != null)
                        {
                            foreach (BillRecord r in Bills.Open(h))
                            {
                                int left = r.DueDay - Bank.Today;
                                Row(Tr.T(r.Kind), left < 0 ? Tr.T("Atrasada") : Tr.F("em {0} dia(s)", left), r.Amount + r.Penalty, false);
                            }
                        }
                        break;
                    case 2:
                        Headers(Tr.T("Sim"), Tr.T("Idade"), Tr.T("Saldo"));
                        if (h != null)
                        {
                            foreach (SimDescription sd in h.AllSimDescriptions)
                                Row(sd.FullName, Tr.T(Age(sd)), Bank.Personal(sd), false);
                        }
                        break;
                    default:
                        Headers(Tr.T("Linha"), Tr.T("Par ou ímpar"), Tr.T("Número"));
                        for (int i = 1; i <= 30; i++) Row(Tr.F("Linha de teste {0}", i), Tr.T(i % 2 == 0 ? "Par" : "Ímpar"), i * 10, false);
                        break;
                }
                if (mLabels.Count == 0) Row(Tr.T("Nada por aqui."), "", 0, false);
                SetText(263, Tr.F("{0} linha(s). Clique numa linha ou no título de uma coluna para ordenar.", mLabels.Count));
            }
            catch (Exception ex)
            {
                Log.Write("TestWindow fill: " + ex);
                SetText(263, Tr.F("Erro ao montar a tabela: {0}", ex.Message));
            }
        }

        private static string Age(SimDescription sd)
        {
            if (sd.Elder) return "Idoso";
            if (sd.Adult) return "Adulto";
            if (sd.YoungAdult) return "Jovem adulto";
            if (sd.Teen) return "Adolescente";
            if (sd.Child) return "Criança";
            return "Bebê";
        }

        /// <summary>O texto do cabecalho fica no botao do ColumnControl (ID 97608833, ColumnControl.cs).</summary>
        private void Headers(params string[] names)
        {
            int k = 0;
            for (uint i = 0; k < names.Length; i++)
            {
                WindowBase w = mTable.GetChildByIndex(i);
                if (w == null) break;
                ColumnControl c = w as ColumnControl;
                if (c == null) continue;
                Button hb = c.GetChildByID(97608833u, true) as Button;
                if (hb != null) hb.Caption = names[k];
                k++;
            }
        }

        /// <summary>Uma linha: texto, texto e numero (dinheiro com TableMoneyController, como o preco na Imobiliaria).</summary>
        private void Row(string a, string b, int value, bool signed)
        {
            TableRow row = mTable.CreateRow();
            List<WindowBase> cells = row.CellWindows;
            if (cells.Count < 3 || cells[0] == null || cells[1] == null || cells[2] == null) return;
            row.CellControllers.Add(new TableTextController(cells[0]) { Entry = a });
            row.CellControllers.Add(new TableTextController(cells[1]) { Entry = b });
            if (signed)
                row.CellControllers.Add(new TableTextController(cells[2]) { Entry = value == 0 ? "" : (value > 0 ? "+" : "-") + Bank.Money(Math.Abs(value)) });
            else
                row.CellControllers.Add(new TableMoneyController(cells[2]) { Number = value });
            row.RowController = mLabels.Count;
            mLabels.Add(a);
            mTable.AddRow(row);
        }

        private void OnRowSelected(WindowBase sender, UISelectionChangeEventArgs e)
        {
            try
            {
                int i = mTable.SelectedItem;
                if (i < 0) return;
                TableRow r = mTable.GetRow(i);
                if (r != null && r.RowController is int && (int)r.RowController < mLabels.Count)
                    SetText(263, Tr.F("Selecionado: {0}", mLabels[(int)r.RowController]));
            }
            catch (Exception ex) { Log.Write("TestWindow select: " + ex.Message); }
        }

        private void SetButton(int id, string caption, bool selected)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b == null) return;
            b.Visible = caption != null;
            b.Caption = "";
            b.Selected = selected;
            Text t = mModalDialogWindow.GetChildByID((uint)(id + 1000), true) as Text;
            if (t != null) { t.Visible = caption != null; t.Caption = caption ?? ""; }
        }

        private void SetText(int id, string value)
        {
            Text t = mModalDialogWindow.GetChildByID((uint)id, true) as Text;
            if (t != null) t.Caption = value ?? "";
        }

        private void OnOk(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            eventArgs.Handled = true;
            EndDialog(eventArgs.ButtonID);
        }

        protected override bool OnEnd(uint endID) { return true; }
    }
}
