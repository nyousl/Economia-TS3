using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Janela propria "Contas e servicos" (layout "EconomiaBills" dentro do pacote, desenhado em tools/layout_tool.py).
    /// Se o layout nao carregar, cai na lista rolavel (Ui.Scroll).
    /// </summary>
    public class BillsDialog : PausedDialog
    {
        public static string Step = "";
        public bool Attached;
        internal static readonly string[] Kinds = new string[] { "IPTU", "Água", "Energia", "Telefone", "Internet", "Telefone fixo", "Assinatura de TV", "Gás encanado", "IPVA" };

        public static void Show(Sim sim)
        {
            Household h = sim.Household;
            string why = "";
            try
            {
                if (ModalDialog.EnableModalDialogs)
                {
                    Step = "criar janela";
                    BillsDialog d = new BillsDialog(sim);
                    if (d.mModalDialogWindow != null && !d.Attached)
                    {
                        why = "a janela ficou sem janela-pai (não aparece na tela)";
                        try { d.Dispose(); } catch (Exception) { }
                    }
                    else if (d.mModalDialogWindow != null)
                    {
                        Step = "abrir (StartModal)";
                        d.StartModal();
                        return;
                    }
                    why = "o jogo não carregou o layout EconomiaBills (janela nula)";
                }
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + " em [" + Step + "]: " + ex.Message + " | " + (ex.StackTrace ?? "").Replace("\r", "").Replace("\n", " / ");
                Core.Log.Write("BillsDialog: " + ex);
            }
            Ui.Scroll(Tr.T("Contas em aberto"), (why.Length > 0 ? "[Janela nova indisponível: " + why + "]\n\n" : "") + Statement.OpenBills(h));
        }

        private BillsDialog(Sim sim)
            : base("EconomiaBills", PauseMode.NoPause)
        {
            if (mModalDialogWindow == null) return;
            Step = "ctor: dados";
            Household h = sim.Household;
            int today = Bank.Today;
            List<BillRecord> open = Bills.Open(h);

            Step = "ctor: estimativa";
            int daysLeft;
            float progress = Bills.CycleProgress(h, out daysLeft);
            int est = 0, sofar = 0, fines = 0, openTotal = 0, dueToday = 0, late = 0;
            for (int i = 0; i < Kinds.Length; i++)
            {
                int full = Bills.Projected(h, Kinds[i]);
                est += full;
                int now = (int)(full * progress);     // consumo acumulado: zera quando a conta chega e sobe dia a dia
                sofar += now;
                SetText(100 + i, Bank.Money(now));
            }
            foreach (BillRecord b in open)
            {
                fines += b.Penalty;
                openTotal += b.Total;
                if (today == b.DueDay) dueToday++;
                else if (today > b.DueDay) late++;
            }
            SetText(109, Bank.Money(fines));
            SetText(120, Bank.Money(sofar));

            Step = "ctor: saldo";
            SetText(130, Bank.Money(Bank.Shown(sim.SimDescription)));
            SetText(131, Bank.Money(Bank.FamilyPool(h)));
            SetText(132, open.Count + " (" + Bank.Money(openTotal) + ")");
            SetText(133, dueToday.ToString());
            SetText(134, late.ToString());
            string next = !Store.Settings.BillsEnabled ? "-" : daysLeft <= 0 ? Tr.T("hoje") : daysLeft == 1 ? Tr.T("amanhã") : Tr.F("em {0} dias", daysLeft);
            SetText(135, next);
            int parcelSum;
            string parcels = Debts.HouseholdParcels(h, out parcelSum);
            SetText(140, Tr.F("{0}Consumo deste ciclo até hoje. Começa em zero quando a conta chega e sobe a cada dia até o valor cheio previsto ({1}), que chega {2}.", (parcels.Length > 0 ? Tr.F("Dívidas entre Sims (cobradas todo dia, {0}): {1}.\n", Bank.Money(parcelSum), parcels) : ""), Bank.Money(est), next));

            Step = "ctor: centralizar";
            Step = "ctor: anexar";
            if (mModalDialogWindow.Parent == null)
            {
                Window root = UIManager.GetMainWindow();
                if (root != null) root.AddChild(mModalDialogWindow);
            }
            Attached = mModalDialogWindow.Parent != null;
            if (!Attached) return;
            Step = "ctor: centralizar";
            mModalDialogWindow.CenterInParent();
            Step = "ctor: botao";
            Button ok = mModalDialogWindow.GetChildByID(2u, true) as Button;
            if (ok != null) ok.Click += OnOk;
            OkayID = 2u;
            SelectedID = 2u;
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

        protected override bool OnEnd(uint endID)
        {
            return true;
        }
    }
}
