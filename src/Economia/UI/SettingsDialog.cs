using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.SimIFace;
using Sims3.UI;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Janela "Configuracoes da economia" (layout "EconomiaSettings", desenhado em tools/layout_tool.py build_settings_game).
    /// Categorias a esquerda, 12 opcoes por pagina a direita; clicar numa opcao liga/desliga ou pede o numero.
    /// Se o layout nao carregar, o menu antigo (Configuracoes > categoria > opcao) continua funcionando.
    /// </summary>
    public class SettingsDialog : PausedDialog
    {
        private const int Rows = 12, Tabs = 14;
        private readonly List<string> mCats = new List<string>();
        private int mCat, mPage;
        public bool Attached;

        public static bool Show()
        {
            if (SettingsPages.Show()) return true;   // janela nova (lista + tabela do jogo); esta fica de reserva
            string why = "";
            try
            {
                if (ModalDialog.EnableModalDialogs)
                {
                    SettingsDialog d = new SettingsDialog();
                    if (d.mModalDialogWindow != null && d.Attached) { d.StartModal(); return true; }
                    why = d.mModalDialogWindow == null ? "layout não carregou" : "janela sem pai";
                    try { d.Dispose(); } catch (Exception) { }
                }
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                Core.Log.Write("SettingsDialog: " + ex);
            }
            Ui.Notify(Tr.F("Janela de configurações indisponível ({0}); abrindo a lista.", why));
            return false;
        }

        private SettingsDialog()
            : base("EconomiaSettings", PauseMode.NoPause)
        {
            if (mModalDialogWindow == null) return;
            foreach (SettingDef d in SettingDef.All)
                if (!mCats.Contains(d.Category)) mCats.Add(d.Category);

            for (int i = 0; i < Tabs; i++) Hook(200 + i);
            for (int i = 0; i < Rows; i++) { Hook(300 + i); Hook(340 + i); Hook(360 + i); }
            Hook(261); Hook(262);
            SetText(3, Tr.T("Configurações da economia"));
            SetText(263, Tr.T("Clique na categoria e depois na opção para mudar."));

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
            Refresh();
        }

        private void Hook(int id)
        {
            WindowBase w = mModalDialogWindow.GetChildByID((uint)id, true);
            Button b = w as Button;
            if (b != null) b.Click += OnClick;
        }

        private List<SettingDef> Current()
        {
            List<SettingDef> l = new List<SettingDef>();
            if (mCat < 0 || mCat >= mCats.Count) return l;
            foreach (SettingDef d in SettingDef.All)
                if (d.Category == mCats[mCat]) l.Add(d);
            return l;
        }

        private int Pages(List<SettingDef> l) { return Math.Max(1, (l.Count + Rows - 1) / Rows); }

        private void Refresh()
        {
            for (int i = 0; i < Tabs; i++)
                SetButton(200 + i, i < mCats.Count ? Tr.T(mCats[i]) : null, i == mCat);
            List<SettingDef> l = Current();
            int pages = Pages(l);
            if (mPage >= pages) mPage = pages - 1;
            SetText(250, mCat < mCats.Count ? Tr.T(mCats[mCat]).ToUpper() : "");
            EconomySettings st = Store.Settings;
            for (int i = 0; i < Rows; i++)
            {
                int k = mPage * Rows + i;
                SetButton(300 + i, k < l.Count ? Tr.T(l[k].Label) : null, false);
                SetText(320 + i, k < l.Count ? (l[k].ValueText(st)) : "");
                bool num = k < l.Count && !l[k].IsBool;
                SetButton(340 + i, num ? "-" : null, false);
                SetButton(360 + i, num ? "+" : null, false);
            }
            SetText(260, Tr.T("Página") + " " + (mPage + 1) + " " + Tr.T("de") + " " + pages);
            SetButton(261, mPage > 0 ? Tr.T("< Anterior") : null, false);
            SetButton(262, mPage < pages - 1 ? Tr.T("Próxima >") : null, false);
        }

        private void OnClick(WindowBase sender, UIButtonClickEventArgs e)
        {
            e.Handled = true;
            try
            {
                int id = (int)sender.ID;
                if (id >= 200 && id < 200 + Tabs)
                {
                    if (id - 200 < mCats.Count) { mCat = id - 200; mPage = 0; }
                }
                else if (id == 261) { if (mPage > 0) mPage--; }
                else if (id == 262) { mPage++; }
                else
                {
                    int dir = id >= 360 ? 1 : id >= 340 ? -1 : 0;
                    int row = id >= 360 ? id - 360 : id >= 340 ? id - 340 : id - 300;
                    List<SettingDef> l = Current();
                    int k = mPage * Rows + row;
                    if (row >= 0 && row < Rows && k < l.Count) Change(l[k], dir);
                }
                Refresh();
            }
            catch (Exception ex) { Core.Log.Write("SettingsDialog click: " + ex); }
        }

        /// <summary>Sim/Nao: o clique na linha troca. Numero: - e + somam um passo (nada de caixa de digitar: travava o jogo).</summary>
        private static void Change(SettingDef def, int dir)
        {
            EconomySettings st = Store.Settings;
            if (def.IsBool) { def.SetB(st, !def.GetB(st)); return; }
            if (dir == 0) return;
            def.SetI(st, Next(def, def.GetI(st), dir));
        }

        /// <summary>Calculo o próximo valor ao clicar em - ou +. O passo depende do valor atual (1 em 1 até 10, depois 5, 10, 50...)
        /// e encaixo o resultado num múltiplo do passo: de 7, "+" vai a 8 e "-" a 6; de 1 dá para voltar a 7.</summary>
        public static int Next(SettingDef def, int v, int dir)
        {
            int s = Step(def, dir > 0 ? v : v - 1);
            int n = dir > 0 ? (Floor(v, s) + s) : (Ceil(v, s) - s);
            return Math.Max(def.Min, Math.Min(def.Max, n));
        }

        private static int Step(SettingDef def, int v)
        {
            if (def.Suffix == "%") return v < 10 ? 1 : 5;
            if (def.Suffix == "x10") return v < 20 ? 1 : 5;   // décimos de ponto: 0,1% até 2%, depois 0,5%
            v = Math.Abs(v);
            if (v < 10) return 1;
            if (v < 50) return 5;
            if (v < 100) return 10;
            if (v < 500) return 50;
            if (v < 1000) return 100;
            if (v < 5000) return 500;
            if (v < 10000) return 1000;
            if (v < 50000) return 5000;
            return 10000;
        }

        private static int Floor(int v, int s) { return v >= 0 ? v / s * s : -((-v + s - 1) / s * s); }
        private static int Ceil(int v, int s) { return -Floor(-v, s); }

        /// <summary>Texto nulo esconde o botao (vagas sem categoria/opcao).</summary>
        private void SetButton(int id, string caption, bool selected)
        {
            Button b = mModalDialogWindow.GetChildByID((uint)id, true) as Button;
            if (b == null) return;
            b.Visible = caption != null;
            b.Caption = "";   // a bolinha e fixa 22x22; o texto fica no Text ID + 1000 (tools/layout_tool.py lb)
            if (id >= 200 && id < 200 + Tabs) b.Selected = selected;
            Text t = mModalDialogWindow.GetChildByID((uint)(id + 1000), true) as Text;
            if (t != null) { t.Visible = caption != null; t.Caption = caption ?? ""; }
        }

        private void SetText(int id, string value)
        {
            Text t = mModalDialogWindow.GetChildByID((uint)id, true) as Text;
            if (t != null) t.Caption = value;
        }

        private void OnOk(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            eventArgs.Handled = true;
            EndDialog(eventArgs.ButtonID);
        }

        protected override bool OnEnd(uint endID) { return true; }
    }
}
