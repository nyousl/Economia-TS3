using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.SimIFace;
using Sims3.UI;
using Economia.Core;

namespace Economia
{
    /// <summary>Uma linha da tabela do Banco: duas colunas de texto e um valor (dinheiro).</summary>
    public class BankRow
    {
        public string A = "", B = "";
        /// <summary>Texto da 3a coluna no lugar do dinheiro (ex.: "Sim", "30%").</summary>
        public string C;
        public int Value;
        public bool HasValue = true;
        /// <summary>Valor com sinal e cor: verde entrada, vermelho saida.</summary>
        public bool Signed = true;
        public object Tag;
        public BankRow(string a, string b, int value) { A = a ?? ""; B = b ?? ""; Value = value; }
        public BankRow NoValue() { HasValue = false; return this; }
        public BankRow Plain() { Signed = false; return this; }
        public BankRow Text(string c) { C = c; return this; }
        public BankRow With(object tag) { Tag = tag; return this; }
    }

    /// <summary>Botao de acao da aba. NeedsRow: age na linha escolhida. Ask: pede valor/escolha (fecha e reabre o banco).</summary>
    public class BankButton
    {
        public string Label;
        public bool NeedsRow, Ask;
        /// <summary>false: depois de perguntar NAO reabre o banco (o botao abre outra janela, ex.: Configuracoes).</summary>
        public bool Reopen = true;
        /// <summary>true: depois de agir, fecha a janela (botões "Escolher" e "Cancelar" da janela de escolha).</summary>
        public bool Close;
        /// <summary>Só age se a linha escolhida passar aqui (ex.: só linhas de família); senão mostra NeedText no rodapé.</summary>
        public BankWindow.RowOk Accepts;
        public string NeedText;
        public BankWindow.RowAct Act;
        public BankButton(string label, bool needsRow, bool ask, BankWindow.RowAct act) { Label = label; NeedsRow = needsRow; Ask = ask; Act = act; }
    }

    /// <summary>Uma aba: nome, resumo, 3 cabecalhos, linhas (montadas na hora) e ate 4 botoes.</summary>
    public class BankTab
    {
        public string Name, Hint = "";
        public string[] Heads = new string[3];
        public BankWindow.TextFn Summary;
        public BankWindow.RowsFn Rows;
        public List<BankButton> Buttons = new List<BankButton>();
        public BankTab(string name, string h1, string h2, string h3) { Name = name; Heads = new string[] { h1, h2, h3 }; }
        public BankTab Btn(string label, bool needsRow, bool ask, BankWindow.RowAct act) { Buttons.Add(new BankButton(label, needsRow, ask, act)); return this; }
        /// <summary>Botão que age só num tipo de linha (accepts); need = aviso no rodapé quando a linha é de outro tipo.</summary>
        public BankTab For(string label, bool ask, BankWindow.RowOk accepts, string need, BankWindow.RowAct act)
        {
            BankButton b = new BankButton(label, true, ask, act);
            b.Accepts = accepts; b.NeedText = need;
            Buttons.Add(b);
            return this;
        }
        /// <summary>Botao que abre outra janela: fecha o banco e nao reabre (evita uma janela por cima da outra).</summary>
        public BankTab Open(string label, BankWindow.RowAct act) { BankButton b = new BankButton(label, false, true, act); b.Reopen = false; Buttons.Add(b); return this; }
    }

    /// <summary>
    /// Esta é a janela que uso no Banco, na Central e nas Configurações (layout "EconomiaBanco", tools/layout_tool.py
    /// build_bank_game): abas à esquerda (200..207), resumo (251), a tabela do próprio jogo (500) e até 4 botões (600..603).
    /// Não abro caixa de digitar com a janela aberta: os botões "Ask" fecham, perguntam num Task e reabrem na mesma aba.
    /// </summary>
    public class BankWindow : PausedDialog
    {
        public delegate void RowAct(BankRow row);
        public delegate string TextFn();
        public delegate List<BankRow> RowsFn();
        public delegate List<BankTab> TabsFn();
        public delegate bool RowOk(BankRow row);

        private const int MaxTabs = 8, MaxButtons = 4;
        private const uint TableId = 500u, GridId = 400u;
        private const uint EntryText = 3221225489u, EntryShade = 3221225490u;   // TutorialetteEntry (TutorialetteDialog.cs)
        private static readonly Color Red = new Color(0xffb02020), Green = new Color(0xff1f7a2e), Blue = new Color(0xff0b246e);

        private readonly string mTitle;
        private readonly TabsFn mBuild;
        private List<BankTab> mTabs;
        private int mTab;
        private TableContainer mTable;
        private ItemGrid mGrid;
        private List<BankRow> mRows = new List<BankRow>();
        public bool Attached;

        /// <summary>Abre o banco; false se o layout nao carregou (quem chama abre o banco antigo).</summary>
        private static int sPicked;

        /// <summary>
        /// Janela de escolha no estilo do Banco, no lugar da lista do jogo (ObjectPicker), que saía com título repetido,
        /// cabeçalho vazio e nomes no meio. Espera o jogador fechar (StartModal segura até fechar, como o ObjectPickerDialog).
        /// Devolve o índice escolhido, -1 se cancelou, ou -2 se a janela não carregou (quem chama usa a lista do jogo).
        /// </summary>
        public static int Pick(string title, string head1, string head2, List<string> names, List<string> details, string ok)
        {
            sPicked = -1;
            BankTab t = new BankTab(title, head1, head2, "");
            t.Summary = delegate { return Tr.T("Escolha uma linha na tabela e clique no botão."); };
            t.Rows = delegate
            {
                List<BankRow> r = new List<BankRow>();
                for (int i = 0; i < names.Count; i++)
                    r.Add(new BankRow(names[i], details != null && i < details.Count ? details[i] : "", 0).NoValue().With(i));
                return r;
            };
            BankButton yes = new BankButton(ok, true, false, delegate (BankRow row) { if (row != null && row.Tag is int) sPicked = (int)row.Tag; });
            yes.Close = true;
            BankButton no = new BankButton(Tr.T("Cancelar"), false, false, delegate { sPicked = -1; });
            no.Close = true;
            t.Buttons.Add(yes);
            t.Buttons.Add(no);
            t.Hint = Tr.T("Escolha uma linha e clique no botão.");
            List<BankTab> one = new List<BankTab>();
            one.Add(t);
            // PauseSimulator: o StartModal segura esta tarefa até fechar (ModalDialog.Pause), como a lista do jogo
            if (!Show(title, delegate { return one; }, 0, PauseMode.PauseSimulator)) return -2;
            return sPicked;
        }

        public static bool Show(string title, TabsFn build, int tab) { return Show(title, build, tab, PauseMode.NoPause); }

        private static bool Show(string title, TabsFn build, int tab, PauseMode pause)
        {
            string why = "";
            try
            {
                if (ModalDialog.EnableModalDialogs)
                {
                    BankWindow d = new BankWindow(title, build, tab, pause);
                    if (d.mModalDialogWindow != null && d.Attached && d.mTable != null) { d.StartModal(); return true; }
                    why = d.mModalDialogWindow == null ? "layout não carregou" : (d.mTable == null ? "tabela não carregou" : "janela sem pai");
                    try { d.Dispose(); } catch (Exception) { }
                }
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                Log.Write("BankWindow: " + ex);
            }
            Log.Write("BankWindow indisponivel: " + why);
            return false;
        }

        private BankWindow(string title, TabsFn build, int tab, PauseMode pause)
            : base("EconomiaBanco", pause)
        {
            mTitle = title;
            mBuild = build;
            if (mModalDialogWindow == null) return;
            for (int i = 0; i < MaxButtons; i++) Hook(600 + i);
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
            if (mTable == null) return;
            mTable.SelectionChanged += OnRowSelected;
            mGrid = mModalDialogWindow.GetChildByID(GridId, true) as ItemGrid;
            if (mGrid != null) mGrid.ItemClicked += OnTabClicked;
            mTabs = build() ?? new List<BankTab>();
            mTab = tab >= 0 && tab < mTabs.Count ? tab : 0;
            Fill();
            FillTabs();
            mModalDialogWindow.Tick += OnWindowTick;
            mTable.Tick += OnWindowTick;   // a propria tabela recebe Tick (TableContainer usa base.Tick)
        }

        /// <summary>
        /// A tabela do jogo, ao terminar de carregar, fica marcada "conteúdo mudou" (AddColumn) e no primeiro Flush do Tick
        /// chama Clear(), apagando as linhas postas antes (TableContainer.Flush). Se isso acontecer, as linhas voltam aqui.
        /// </summary>
        private void OnWindowTick(WindowBase sender, UIEventArgs e)
        {
            try
            {
                if (mTable == null || mRows.Count == 0 || mTable.NumberRows > 0) return;
                List<BankRow> again = mRows;
                mRows = new List<BankRow>();
                foreach (BankRow r in again) AddRow(r);
            }
            catch (Exception ex) { Log.Write("BankWindow tick: " + ex.Message); }
        }

        private void Hook(int id)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b != null) b.Click += OnClick;
        }

        private BankTab Cur { get { return mTab >= 0 && mTab < mTabs.Count ? mTabs[mTab] : null; } }

        /// <summary>Monta a aba atual: abas, resumo, cabecalhos, linhas e botoes.</summary>
        private void Fill()
        {
            SetText(3, mTitle);
            if (mGrid != null && mTab < mGrid.Count && mGrid.SelectedItem != mTab) mGrid.SelectedItem = mTab;
            BankTab t = Cur;
            SetText(250, t != null ? t.Name.ToUpper() : "");
            string summary = "";
            if (t != null && t.Summary != null)
            {
                try { summary = t.Summary(); } catch (Exception ex) { Log.Write("BankWindow summary: " + ex.Message); }
            }
            SetText(251, summary);
            for (int i = 0; i < MaxButtons; i++)
                SetAction(600 + i, t != null && i < t.Buttons.Count ? t.Buttons[i].Label : null);
            SetText(263, t != null ? t.Hint : "");

            try
            {
                mTable.Clear();
                mRows = new List<BankRow>();
                if (t == null) return;
                Headers(t.Heads);
                List<BankRow> rows = null;
                try { rows = t.Rows(); }
                catch (Exception ex) { Log.Write("BankWindow rows: " + ex); rows = new List<BankRow>(); rows.Add(new BankRow(Tr.F("Erro ao montar esta aba: {0}", ex.Message), "", 0).NoValue()); }
                if (rows == null || rows.Count == 0) { rows = new List<BankRow>(); rows.Add(new BankRow(Tr.T("Nada por aqui."), "", 0).NoValue()); }
                foreach (BankRow r in rows) AddRow(r);
            }
            catch (Exception ex)
            {
                Log.Write("BankWindow fill: " + ex);
                SetText(263, Tr.F("Erro ao montar a tabela: {0}", ex.Message));
            }
        }

        /// <summary>O texto do cabecalho fica no botao do ColumnControl (ID 97608833, ColumnControl.cs).</summary>
        private void Headers(string[] names)
        {
            int k = 0;
            for (uint i = 0; k < names.Length; i++)
            {
                WindowBase w = mTable.GetChildByIndex(i);
                if (w == null) break;
                ColumnControl c = w as ColumnControl;
                if (c == null) continue;
                Button hb = c.GetChildByID(97608833u, true) as Button;
                if (hb != null) hb.Caption = names[k] ?? "";
                k++;
            }
        }

        private void AddRow(BankRow r)
        {
            TableRow row = mTable.CreateRow();
            List<WindowBase> cells = row.CellWindows;
            if (cells.Count < 3 || cells[0] == null || cells[1] == null || cells[2] == null) return;
            // a tabela do jogo reordena a cada AddRow pela coluna escolhida: a 1a coluna ordena pela ordem do mod
            // célula nunca vazia: " " no lugar de "" (linhas só com células vazias não apareciam)
            row.CellControllers.Add(new TableTextController(cells[0]) { Entry = NotEmpty(r.A), SortValue = mRows.Count });
            row.CellControllers.Add(new TableTextController(cells[1]) { Entry = NotEmpty(r.B) });
            TableTextController v = new TableTextController(cells[2]);
            if (r.C != null) v.Entry = r.C;
            else if (!r.HasValue) v.Entry = " ";
            else if (!r.Signed) v.Entry = Bank.Money(r.Value);
            else v.Entry = r.Value == 0 ? "—" : (r.Value > 0 ? "+" : "-") + Bank.Money(Math.Abs(r.Value));
            if (r.C == null && r.HasValue && r.Signed) v.Color = r.Value < 0 ? Red : (r.Value > 0 ? Green : Blue);
            v.SortValue = r.HasValue ? r.Value : -1000000000;
            row.CellControllers.Add(v);
            row.RowController = mRows.Count;
            mRows.Add(r);
            mTable.AddRow(row);
        }

        private static string NotEmpty(string s) { return string.IsNullOrEmpty(s) ? " " : s; }

        /// <summary>Volta a escolher a mesma linha depois de remontar (para clicar - / + varias vezes seguidas).</summary>
        private void Reselect(int index)
        {
            if (index < 0) return;
            try
            {
                for (int i = 0; i < mTable.NumberRows; i++)
                {
                    TableRow r = mTable.GetRow(i);
                    if (r != null && r.RowController is int && (int)r.RowController == index) { mTable.SelectedItem = i; return; }
                }
            }
            catch (Exception ex) { Log.Write("BankWindow reselect: " + ex.Message); }
        }

        /// <summary>Linha escolhida (a tabela pode ter sido ordenada: o indice da linha fica no RowController).</summary>
        private BankRow Selected()
        {
            try
            {
                int i = mTable.SelectedItem;
                if (i < 0) return null;
                TableRow r = mTable.GetRow(i);
                if (r != null && r.RowController is int && (int)r.RowController < mRows.Count) return mRows[(int)r.RowController];
            }
            catch (Exception ex) { Log.Write("BankWindow selected: " + ex.Message); }
            return null;
        }

        private void OnRowSelected(WindowBase sender, UISelectionChangeEventArgs e)
        {
            BankRow r = Selected();
            if (r != null && r.Tag != null) SetText(263, Tr.F("Selecionado: {0}", r.A));
        }

        private void OnClick(WindowBase sender, UIButtonClickEventArgs e)
        {
            e.Handled = true;
            try
            {
                int id = (int)sender.ID;
                if (id < 600 || id >= 600 + MaxButtons) return;
                BankTab t = Cur;
                if (t == null || id - 600 >= t.Buttons.Count) return;
                BankButton b = t.Buttons[id - 600];
                BankRow row = Selected();
                if (b.NeedsRow && (row == null || row.Tag == null)) { SetText(263, b.NeedText ?? Tr.T("Escolha uma linha na tabela primeiro.")); return; }
                if (b.Accepts != null && !b.Accepts(row)) { SetText(263, b.NeedText ?? Tr.T("Escolha uma linha na tabela primeiro.")); return; }
                if (b.Ask)
                {
                    // caixa de digitar aberta de dentro da janela trava o jogo: fecha, pergunta num Task do simulador e reabre
                    string title = mTitle; TabsFn build = mBuild; int tab = mTab;
                    EndDialog(2u);
                    Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate
                    {
                        try { b.Act(row); } catch (Exception ex) { Log.Write("BankWindow ask: " + ex); }
                        if (b.Reopen) Show(title, build, tab);
                    }));
                    return;
                }
                if (b.Close)
                {
                    b.Act(row);
                    EndDialog(2u);
                    return;
                }
                b.Act(row);
                int keep = row != null ? mRows.IndexOf(row) : -1;
                mTabs = mBuild() ?? new List<BankTab>();   // dados mudaram: remonta
                if (mTab >= mTabs.Count) mTab = 0;
                FillTabs();
                Fill();
                Reselect(keep);
            }
            catch (Exception ex) { Log.Write("BankWindow click: " + ex); }
        }

        /// <summary>Lista da esquerda igual a da janela de Licoes: cada linha e o layout TutorialetteEntry do jogo.</summary>
        private void FillTabs()
        {
            if (mGrid == null) { SetText(263, Tr.T("A lista de abas não carregou.")); return; }
            int added = 0;
            try
            {
                mGrid.Clear();
                // Uso uma cópia própria da linha (EconomiaLinha), que o patch da Cloud UI recolore;
                // se ela não carregar, uso a do jogo (TutorialetteEntry), que é igual.
                ResourceKey key = ResourceKey.CreateUILayoutKey("EconomiaLinha", 0u);
                ResourceKey game = ResourceKey.CreateUILayoutKey("TutorialetteEntry", 0u);
                for (int i = 0; i < mTabs.Count; i++)
                {
                    Layout lay = null;
                    try { lay = UIManager.LoadLayout(key); } catch { lay = null; }
                    if (lay == null || lay.GetWindowByExportID(1) == null) lay = UIManager.LoadLayout(game);
                    WindowBase w = lay != null ? lay.GetWindowByExportID(1) : null;
                    if (w == null) continue;
                    Text tx = w.GetChildByID(EntryText, true) as Text;
                    if (tx != null) tx.Caption = mTabs[i].Name;
                    WindowBase shade = w.GetChildByID(EntryShade, true);
                    if (shade != null && i % 2 == 0) shade.Visible = false;
                    WindowBase icon = w.GetChildByID(1u, true);   // icone do jogo base (o mesmo das licoes)
                    if (icon != null) icon.Visible = true;
                    mGrid.AddItem(new ItemGridCellItem(w, i));
                    added++;
                }
                mGrid.SelectedItem = mTab;
                if (added == 0) SetText(263, Tr.T("A lista de abas ficou vazia (o jogo não carregou as linhas)."));
            }
            catch (Exception ex)
            {
                Log.Write("BankWindow tabs: " + ex);
                SetText(263, Tr.F("Erro na lista de abas: {0}", ex.GetType().Name + " " + ex.Message));
            }
        }

        private void OnTabClicked(ItemGrid sender, ItemGridCellClickEvent e)
        {
            try
            {
                if (!(e.mTag is int)) return;
                int i = (int)e.mTag;
                if (i >= 0 && i < mTabs.Count && i != mTab) { mTab = i; Fill(); }
            }
            catch (Exception ex) { Log.Write("BankWindow tab click: " + ex); }
        }

        /// <summary>Botao de texto do jogo (copiado da ThreeButtonDialog): o texto vai no proprio botao.</summary>
        private void SetAction(int id, string caption)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b == null) return;
            b.Visible = caption != null;
            b.Caption = caption ?? "";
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
