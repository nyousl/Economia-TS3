using System;
using System.Reflection;
using Economia.Core;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;
using Sims3.UI;

namespace Economia
{
    /// <summary>
    /// Mostra no contador de dinheiro do canto da tela (Sims3.UI.Hud.PuckController.mFunds):
    ///   - modo vivo: o saldo individual do Sim ativo;
    ///   - modo construcao/compra: o fundo da familia.
    /// O tooltip mostra os dois e o total do jogo.
    /// Sem patch: o jogo reescreve o texto com o total quando o dinheiro muda; esta tarefa corrige logo em seguida.
    /// Campos privados lidos por reflexao (internal class Puck / PuckController, confirmados no UI.dll 1.67).
    /// </summary>
    public class HudMoney : Task
    {
        private static HudMoney sTask;
        private static FieldInfo sPuckInstance;
        private static FieldInfo sPuckController;
        private static FieldInfo sFundsText;
        private static bool sBroken;

        private bool mStop;
        private string mLastTip;
        private static string sGameTip;     // dica original do jogo, para devolver
        private static bool sMine;          // o número da tela está comigo

        public static void Start()
        {
            Stop();
            if (sBroken) return;
            sTask = new HudMoney();
            Simulator.AddObject(sTask);
        }

        public static void Stop()
        {
            if (sTask != null)
            {
                sTask.mStop = true;
                sTask = null;
            }
        }

        public override void Simulate()
        {
            while (!mStop)
            {
                try
                {
                    Refresh();
                }
                catch (Exception ex)
                {
                    sBroken = true;
                    Log.Write("HudMoney: " + ex.Message);
                    return;
                }
                Simulator.Sleep(10);
            }
        }

        private static Text FindFundsText()
        {
            if (sFundsText == null)
            {
                Assembly ui = typeof(Text).Assembly;
                Type puck = ui.GetType("Sims3.UI.Hud.Puck");
                Type ctrl = ui.GetType("Sims3.UI.Hud.PuckController");
                if (puck == null || ctrl == null) throw new Exception("Puck/PuckController não encontrados");
                sPuckInstance = puck.GetField("sInstance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                sPuckController = puck.GetField("mPuckController", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                sFundsText = ctrl.GetField("mFunds", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (sPuckInstance == null || sPuckController == null || sFundsText == null) throw new Exception("campos do HUD não encontrados");
            }
            object p = sPuckInstance.GetValue(null);
            if (p == null) return null;
            object c = sPuckController.GetValue(p);
            if (c == null) return null;
            return sFundsText.GetValue(c) as Text;
        }

        public static string Fmt(int v)
        {
            string s = Math.Abs(v).ToString();
            string o = "";
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (s.Length - i) % 3 == 0) o += ".";
                o += s[i];
            }
            return "§ " + (v < 0 ? "-" : "") + o;
        }

        /// <summary>Volta a mostrar o total do jogo, uma vez só; depois o jogo cuida sozinho.</summary>
        private static void GiveBack()
        {
            if (!sMine) return;
            Household h = Household.ActiveHousehold;
            Text t = h != null ? FindFundsText() : null;
            if (t == null) return;
            t.Caption = EAText.GetMoneyString(h.FamilyFunds);
            t.TooltipText = sGameTip ?? "";
            sMine = false;
        }

        /// <summary>Outro mod cuida do saldo do Sim ativo, mas não me disse o valor: deixo o total do jogo na tela.</summary>
        private static bool OtherSilent()
        {
            Sim sim = Sim.ActiveActor;
            int v;
            return sim != null && BillsApi.HandTaken(sim.Household) && !BillsApi.Balance(sim.SimDescription, out v);
        }

        private void Refresh()
        {
            if (!Store.Settings.Enabled || !Store.Settings.HudShowsPersonal || OtherSilent())
            {
                GiveBack();
                return;
            }
            Sim sim = Sim.ActiveActor;
            if (sim == null || sim.SimDescription == null) return;
            Household h = sim.Household;
            if (h == null || !Bank.IsTracked(h)) return;
            Text t = FindFundsText();
            if (t == null) return;

            if (!sMine)
            {
                sGameTip = t.TooltipText;
                sMine = true;
                mLastTip = null;
            }
            int personal = Bank.Shown(sim.SimDescription);
            int pool = Bank.FamilyPool(h);
            bool build = LotManager.sIsBuildBuyModeOn;
            string caption = Fmt(build ? pool : personal);
            if (t.Caption != caption)
            {
                t.Caption = caption;
            }
            // A dica e refeita sempre que um dos tres valores muda (antes so quando o numero do canto mudava:
            // no modo vivo o canto mostra o saldo do Sim, entao venda/compra da familia deixava a dica velha).
            // O dinheiro do banco do outro mod fica fora do total do jogo, então ali não mostro o total.
            string tip = BillsApi.HandTaken(h) ? Tr.F("{0}: {1} ({2})\nFundo da família: {3}",
                sim.SimDescription.FirstName, Fmt(personal), BillsApi.Owner, Fmt(pool)) : Tr.F("{0}: {1}\nFundo da família: {2}\nTotal (jogo): {3}",
                sim.SimDescription.FirstName, Fmt(personal), Fmt(pool), Fmt(h.FamilyFunds));
            if (tip != mLastTip || t.TooltipText != tip)
            {
                mLastTip = tip;
                t.TooltipText = tip;
            }
        }
    }
}
