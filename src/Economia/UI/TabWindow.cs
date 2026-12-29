using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;
using Economia.Core;

namespace Economia
{
    /// <summary>Uma linha da janela de abas: texto, valor a direita e (opcional) um botao de acao.</summary>
    public class TabRow
    {
        public string Label = "", Value = "", ActionLabel;
        /// <summary>A acao pede valor/escolha: fecha a janela, roda num Task do simulador e reabre na mesma aba.</summary>
        public bool CloseFirst, Reopen = true;
        public TabWindow.RowAction Action;
        public TabRow(string label, string value) { Label = label ?? ""; Value = value ?? ""; }
        public TabRow Act(string label, TabWindow.RowAction a) { ActionLabel = label; Action = a; return this; }
        public TabRow Ask(string label, TabWindow.RowAction a) { ActionLabel = label; Action = a; CloseFirst = true; return this; }
    }

    /// <summary>Uma aba: nome e funcao que monta as linhas na hora (os dados sempre atuais).</summary>
    public class TabPage
    {
        public string Name, Footer = "";
        public TabWindow.RowsBuilder Rows;
        public TabPage(string name, TabWindow.RowsBuilder rows) { Name = name; Rows = rows; }
    }

    /// <summary>
    /// Janela de abas generica (layout "EconomiaTabs", tools/layout_tool.py build_tabs_game): abas a esquerda,
    /// 12 linhas por pagina com botao de acao. Nada aqui abre caixa de digitar (de dentro da janela isso trava o jogo).
    /// </summary>
    public class TabWindow : PausedDialog
    {
        public delegate List<TabRow> RowsBuilder();
        public delegate void RowAction();

        private const int Rows = 12, Tabs = 15;   // 15 abas: layout build_tabs_game
        private readonly string mTitle;
        private readonly List<TabPage> mPages;
        private List<TabRow> mRows = new List<TabRow>();
        private int mTab, mPage;
        public bool Attached;

        /// <summary>Abre a janela; devolve false se o layout nao carregou (quem chama mostra a lista antiga).</summary>
        public static bool Show(string title, List<TabPage> pages) { return Show(title, pages, 0); }

        public static bool Show(string title, List<TabPage> pages, int tab)
        {
            string why = "";
            try
            {
                if (ModalDialog.EnableModalDialogs)
                {
                    TabWindow d = new TabWindow(title, pages);
                    if (tab > 0 && tab < pages.Count && d.mModalDialogWindow != null && d.Attached) { d.mTab = tab; d.Reload(); }
                    if (d.mModalDialogWindow != null && d.Attached) { d.StartModal(); return true; }
                    why = d.mModalDialogWindow == null ? "layout não carregou" : "janela sem pai";
                    try { d.Dispose(); } catch (Exception) { }
                }
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                Core.Log.Write("TabWindow: " + ex);
            }
            Ui.Notify(Tr.F("Janela \"{0}\" indisponível ({1}).", title, why));
            return false;
        }

        private TabWindow(string title, List<TabPage> pages)
            : base("EconomiaTabs", PauseMode.NoPause)
        {
            mTitle = title;
            mPages = pages;
            if (mModalDialogWindow == null) return;
            for (int i = 0; i < Tabs; i++) Hook(200 + i);
            for (int i = 0; i < Rows; i++) { Hook(300 + i); Hook(340 + i); }
            Hook(261); Hook(262);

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
            Reload();
        }

        private void Hook(int id)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b != null) b.Click += OnClick;
        }

        /// <summary>Remonta as linhas da aba atual (depois de uma acao os valores mudam).</summary>
        private void Reload()
        {
            mRows = new List<TabRow>();
            if (mTab >= 0 && mTab < mPages.Count)
            {
                try { mRows = mPages[mTab].Rows() ?? new List<TabRow>(); }
                catch (Exception ex) { Core.Log.Write("TabWindow rows: " + ex); mRows.Add(new TabRow("Erro ao montar esta aba: " + ex.Message, "")); }
            }
            if (mRows.Count == 0) mRows.Add(new TabRow(Tr.T("Nada por aqui."), ""));
            Refresh();
        }

        private void Refresh()
        {
            SetText(3, mTitle);
            for (int i = 0; i < Tabs; i++)
                SetButton(200 + i, i < mPages.Count ? mPages[i].Name : null, i == mTab);
            int pages = Math.Max(1, (mRows.Count + Rows - 1) / Rows);
            if (mPage >= pages) mPage = pages - 1;
            if (mPage < 0) mPage = 0;
            SetText(250, mTab < mPages.Count ? mPages[mTab].Name.ToUpper() : "");
            for (int i = 0; i < Rows; i++)
            {
                int k = mPage * Rows + i;
                TabRow r = k < mRows.Count ? mRows[k] : null;
                SetButton(300 + i, r != null ? r.Label : null, false);
                SetText(320 + i, r != null ? r.Value : "");
                SetButton(340 + i, r != null && r.Action != null ? r.ActionLabel : null, false);
            }
            SetText(260, pages > 1 ? Tr.F("Página {0} de {1}", (mPage + 1), pages) : "");
            SetButton(261, mPage > 0 ? Tr.T("< Anterior") : null, false);
            SetButton(262, mPage < pages - 1 ? Tr.T("Próxima >") : null, false);
            SetText(263, mTab < mPages.Count ? mPages[mTab].Footer : "");
        }

        private void OnClick(WindowBase sender, UIButtonClickEventArgs e)
        {
            e.Handled = true;
            try
            {
                int id = (int)sender.ID;
                if (id >= 200 && id < 200 + Tabs)
                {
                    if (id - 200 < mPages.Count) { mTab = id - 200; mPage = 0; Reload(); }
                    return;
                }
                if (id == 261) { mPage--; Refresh(); return; }
                if (id == 262) { mPage++; Refresh(); return; }
                if (id >= 340 && id < 340 + Rows)
                {
                    int k = mPage * Rows + (id - 340);
                    if (k >= mRows.Count || mRows[k].Action == null) return;
                    TabRow row = mRows[k];
                    if (row.CloseFirst)
                    {
                        // caixa de digitar aberta de dentro da janela trava o jogo: fecha, pergunta num Task do simulador e reabre
                        string title = mTitle; List<TabPage> pages = mPages; int tab = mTab;
                        EndDialog(2u);
                        Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate
                        {
                            try { row.Action(); } catch (Exception ex) { Core.Log.Write("TabWindow ask: " + ex); }
                            if (row.Reopen) Show(title, pages, tab);
                        }));
                        return;
                    }
                    row.Action();
                    Reload();
                }
            }
            catch (Exception ex) { Core.Log.Write("TabWindow click: " + ex); }
        }

        private void SetButton(int id, string caption, bool selected)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b == null) return;
            b.Visible = caption != null;
            b.Caption = "";   // a bolinha e fixa 22x22; o texto fica no Text ID + 1000 (tools/layout_tool.py lb)
            if (id >= 200 && id < 200 + Tabs) b.Selected = selected;
            // linha longa passaria por cima do valor e para fora da janela: corta com "..."
            if (caption != null && id >= 300 && id < 320 && caption.Length > 58) caption = caption.Substring(0, 55).TrimEnd() + "...";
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
