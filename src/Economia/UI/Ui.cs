using System;
using Economia.Core;
using System.Collections.Generic;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace Economia
{
    /// <summary>Atalhos para as janelas do jogo (as mesmas usadas pelos mods NRaas).</summary>
    /// <summary>Tipos de aviso automatico; cada um pode ser desligado em Configuracoes › Avisos.</summary>
    public enum Note { Chores, Allowance, Donations, Alimony, Bills, Benefits, Loans, Taxes, Summary, Transport }

    public static class Ui
    {
        public const string Title = "BankruptSim";

        public static bool NoteOn(Note n)
        {
            Core.EconomySettings s = Core.Store.Settings;
            switch (n)
            {
                case Note.Chores: return s.NotifyChores;
                case Note.Allowance: return s.NotifyAllowance;
                case Note.Donations: return s.NotifyDonations;
                case Note.Alimony: return s.NotifyAlimony;
                case Note.Bills: return s.NotifyBills;
                case Note.Benefits: return s.NotifyBenefits;
                case Note.Loans: return s.NotifyLoans;
                case Note.Taxes: return s.NotifyTaxes;
                case Note.Summary: return s.NotifySummary;
                case Note.Transport: return s.NotifyTransport;
            }
            return true;
        }

        /// <summary>Aviso automatico de um tipo; nao aparece se o jogador desligou esse tipo.</summary>
        public static void Notify(string text, Note kind)
        {
            if (NoteOn(kind)) Notify(text);
        }

        public static void Notify(string text)
        {
            try
            {
                StyledNotification.Format f = new StyledNotification.Format(text, StyledNotification.NotificationStyle.kGameMessagePositive);
                StyledNotification.Show(f);
            }
            catch (Exception ex)
            {
                Core.Log.Write("Notify: " + ex.Message);
            }
        }

        public static void Show(string title, string text)
        {
            try { SimpleMessageDialog.Show(title, text); }
            catch (Exception ex) { Notify(text + " (" + ex.Message + ")"); }
        }

        public static bool Confirm(string text, string yes, string no)
        {
            try { return TwoButtonDialog.Show(text, yes, no); }
            catch (Exception ex) { Notify(Tr.F("Falha no diálogo: {0}", ex.Message)); return false; }
        }

        /// <summary>Pede um numero. Retorna false se cancelou ou digitou algo invalido.</summary>
        public static bool AskInt(string title, string prompt, int current, int min, int max, out int value)
        {
            value = current;
            string s;
            try { s = StringInputDialog.Show(title, prompt, current.ToString(), true); }
            catch (Exception ex) { Notify(Tr.F("Falha no diálogo: {0}", ex.Message)); return false; }
            if (string.IsNullOrEmpty(s)) return false;
            int v;
            try { v = int.Parse(s.Trim().Replace(".", "").Replace(",", "")); }
            catch { Notify(Tr.F("Número inválido: {0}", s)); return false; }
            if (v < min || v > max)
            {
                Notify(Tr.F("Use um valor entre {0} e {1}.", min, max));
                return false;
            }
            value = v;
            return true;
        }

        /// <summary>Lista de uma escolha so (mesma janela de lista do jogo). Retorna o indice ou -1.</summary>
        public static int Pick(string title, List<string> names, List<string> values, string ok, string cancel)
        {
            // janela de escolha no estilo do Banco; a lista do jogo fica de reserva se ela não carregar
            try
            {
                int r = BankWindow.Pick(title, Tr.T("Nome"), values != null ? Tr.T("Detalhe") : "", names, values, ok);
                if (r != -2) return r;
            }
            catch (Exception ex) { Core.Log.Write("Pick: " + ex.Message); }
            try
            {
                List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
                for (int i = 0; i < names.Count; i++)
                {
                    List<ObjectPicker.ColumnInfo> cols = new List<ObjectPicker.ColumnInfo>();
                    cols.Add(new ObjectPicker.TextColumn(names[i]));
                    cols.Add(new ObjectPicker.TextColumn(values != null && i < values.Count ? values[i] : ""));
                    rows.Add(new ObjectPicker.RowInfo(i, cols));
                }
                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                tabs.Add(new ObjectPicker.TabInfo("shop_all_r2", "", rows));
                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo("Ui/Caption/ObjectPicker:Name", "", 300));
                headers.Add(new ObjectPicker.HeaderInfo("Ui/Caption/ObjectPicker:Value", "", 200));
                List<ObjectPicker.RowInfo> pick = ObjectPickerDialog.Show(true, ModalDialog.PauseMode.PauseSimulator, title, ok, cancel, tabs, headers, 1, false);
                if (pick == null || pick.Count == 0) return -1;
                return (int)pick[0].Item;
            }
            catch (Exception ex)
            {
                Notify(Tr.F("Falha na lista: {0}", ex.Message));
                return -1;
            }
        }

        /// <summary>
        /// Texto longo numa janela de lista do jogo (a mesma do ObjectPicker), que tem barra de rolagem.
        /// Cada linha do texto vira uma linha da lista; linhas muito compridas sao quebradas.
        /// </summary>
        public static void Scroll(string title, string text)
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
                {
                    string l = raw;
                    if (l.Length == 0) { lines.Add(" "); continue; }
                    while (l.Length > 62)
                    {
                        int cut = l.LastIndexOf(' ', 62);
                        if (cut < 20) cut = 62;
                        lines.Add(l.Substring(0, cut));
                        l = l.Substring(cut).TrimStart();
                    }
                    lines.Add(l);
                }
                if (lines.Count <= 6) { Show(title, text); return; }
                List<ObjectPicker.RowInfo> rows = new List<ObjectPicker.RowInfo>();
                for (int i = 0; i < lines.Count; i++)
                {
                    List<ObjectPicker.ColumnInfo> cols = new List<ObjectPicker.ColumnInfo>();
                    cols.Add(new ObjectPicker.TextColumn(lines[i]));
                    rows.Add(new ObjectPicker.RowInfo(i, cols));
                }
                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                tabs.Add(new ObjectPicker.TabInfo("shop_all_r2", title, rows));
                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo("Ui/Caption/ObjectPicker:Name", "", 520));
                ObjectPickerDialog.Show(true, ModalDialog.PauseMode.PauseSimulator, title, "Fechar", "Fechar", tabs, headers, 1, false);
            }
            catch (Exception ex)
            {
                Show(title, text);
                Core.Log.Write("Scroll: " + ex.Message);
            }
        }

        /// <summary>Mostra uma janela alguns segundos depois (a interface nao existe ainda durante o carregamento).</summary>
        public static void ShowLater(string title, string text, float seconds)
        {
            string t = title, m = text;
            AlarmManager.Global.AddAlarm(seconds, TimeUnit.Seconds, delegate { Show(t, m); }, "Economia aviso", AlarmType.NeverPersisted, null);
        }
    }
}
