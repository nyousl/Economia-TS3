using System;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Utilities;

namespace Economia.Core
{
    /// <summary>
    /// Controlo o toque de recolher do jogo, que deixo desligado por padrão. Para desligar, mudo os horários (campos de tuning
    /// do Sim, como o GameBills faz com o Mailbox) para uma hora que nunca chega (25h a 26h: SimClock.IsTimeBetweenTimes dá
    /// sempre falso) e tiro os 4 alarmes globais que o jogo cria no Sim.PostWorldLoadInit. Ligando a opção, volto tudo como era.
    /// </summary>
    public static class Curfew
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly string[] Hours = { "kChildStartCurfewHour", "kChildEndCurfewHour", "kTeenStartCurfewHour", "kTeenEndCurfewHour", "kTeenBreakCurfewHour" };
        private static readonly float[] Never = { 25f, 26f, 25f, 26f, 25.5f };
        private static float[] sOriginal;
        private static bool sOff;

        // alarme -> (campo do handle, metodo do jogo, hora = campo de hora + ajuste)
        private static readonly string[] Handles = { "sChildCurfewAlarmHandle", "sTeenCurfewWarningAlarmHandle", "sTeenCurfewAlarmHandle", "sTeenBreakCurfewAlarmHandle" };
        private static readonly string[] Methods = { "CurfewWarningChild", "CurfewWarningTeen", "EnforceTeenCurfew", "TeenBreakCurfew" };
        private static readonly int[] HourIndex = { 0, 2, 2, 4 };
        private static readonly float[] HourDelta = { -1f, -1f, 0f, 0f };
        private static readonly string[] Names = { "Curfew Child Warning", "Curfew Teen Warning", "Curfew Teen", "Break Curfew Teen" };

        /// <summary>Aplica a opcao. Chamado ao carregar, de hora em hora e quando a opcao muda.</summary>
        public static void Apply()
        {
            try
            {
                bool off = Store.Settings.Enabled && !Store.Settings.GameCurfew;
                if (off) Disable(); else Enable();
            }
            catch (Exception ex) { Log.Write("Toque de recolher: " + ex.Message); }
        }

        private static FieldInfo F(string name) { return typeof(Sim).GetField(name, Any); }

        private static void Disable()
        {
            if (sOriginal == null)
            {
                float[] o = new float[Hours.Length];
                for (int i = 0; i < Hours.Length; i++)
                {
                    FieldInfo f = F(Hours[i]);
                    if (f == null) return;
                    o[i] = (float)f.GetValue(null);
                }
                if (o[0] >= 24f) return;   // ja mexido (nao deveria): nao guarda como original
                sOriginal = o;
            }
            for (int i = 0; i < Hours.Length; i++) F(Hours[i]).SetValue(null, Never[i]);
            // os alarmes sao recriados pelo jogo a cada carga do mundo: tira de novo sempre que existirem
            for (int i = 0; i < Handles.Length; i++)
            {
                FieldInfo h = F(Handles[i]);
                if (h == null) continue;
                AlarmHandle a = (AlarmHandle)h.GetValue(null);
                if (a == AlarmHandle.kInvalidHandle) continue;
                AlarmManager.Global.RemoveAlarm(a);
                h.SetValue(null, AlarmHandle.kInvalidHandle);
            }
            sOff = true;
        }

        private static void Enable()
        {
            if (!sOff || sOriginal == null) return;
            for (int i = 0; i < Hours.Length; i++) F(Hours[i]).SetValue(null, sOriginal[i]);
            for (int i = 0; i < Handles.Length; i++)
            {
                FieldInfo h = F(Handles[i]);
                MethodInfo m = typeof(Sim).GetMethod(Methods[i], Any);
                if (h == null || m == null) continue;
                if ((AlarmHandle)h.GetValue(null) != AlarmHandle.kInvalidHandle) continue;
                AlarmTimerCallback cb = (AlarmTimerCallback)Delegate.CreateDelegate(typeof(AlarmTimerCallback), m);
                AlarmHandle a = AlarmManager.Global.AddAlarmDay(sOriginal[HourIndex[i]] + HourDelta[i], DaysOfTheWeek.All, cb, Names[i], AlarmType.NeverPersisted, null);
                h.SetValue(null, a);
            }
            sOff = false;
        }
    }
}
