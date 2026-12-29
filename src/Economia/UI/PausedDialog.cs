using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace Economia
{
    /// <summary>
    /// Base das minhas janelas: pausa o jogo enquanto alguma estiver aberta e volta para a velocidade de antes quando a última fecha.
    /// Só travo o relógio: não uso PauseSimulator aqui porque ele também segura quem abriu a janela.
    /// </summary>
    public abstract class PausedDialog : ModalDialog
    {
        private static readonly List<PausedDialog> sOpen = new List<PausedDialog>();
        private static bool sLocked;
        private readonly bool mHold;

        protected PausedDialog(string layout, PauseMode pause) : base(layout, 2, false, pause, null)
        {
            mHold = pause == PauseMode.NoPause;   // nos outros modos o próprio jogo já pausa
        }

        /// <summary>Ao trocar de mundo: esqueço as janelas que ficaram abertas e solto o relógio, se fui eu que travei.</summary>
        public static void Reset()
        {
            sOpen.Clear();
            if (sLocked) Responder.Instance.ClockSpeedModel.JustUnlockGameSpeed();
            sLocked = false;
        }

        protected override void StartModal()
        {
            if (mHold && !sOpen.Contains(this))
            {
                // se outra janela do jogo já travou, quem destrava é ela
                if (sOpen.Count == 0 && !Responder.Instance.ClockSpeedModel.GameSpeedLocked)
                {
                    Responder.Instance.ClockSpeedModel.LockGameSpeed(Gameflow.GameSpeed.Pause);
                    sLocked = true;
                }
                sOpen.Add(this);
            }
            base.StartModal();
        }

        protected override void StopModal()
        {
            try { base.StopModal(); }
            finally { Release(); }
        }

        public override void Dispose()
        {
            try { base.Dispose(); }
            finally { Release(); }
        }

        private void Release()
        {
            if (!sOpen.Remove(this) || sOpen.Count > 0 || !sLocked) return;
            sLocked = false;
            Responder.Instance.ClockSpeedModel.UnlockGameSpeed();
        }
    }
}
