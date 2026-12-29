using System;
using System.Reflection;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.RealEstate;

namespace Economia.Core
{
    /// <summary>
    /// A conta semanal do proprio jogo (Mailbox.CreateRegularBillForHousehold) cobra 4,5% do patrimonio e chega no correio
    /// segunda e quinta. Com as contas do mod ligadas isso vira cobranca em dobro, entao este modulo zera a aliquota tunavel
    /// (Mailbox.kPercentageOfWealthBilled) enquanto "Substituir a conta semanal do jogo" estiver ligado e restaura o valor original
    /// ao desligar ou sair do mundo. Nao e patch: e o mesmo campo [Tunable] que o XML de tuning do jogo preenche.
    /// </summary>
    public static class GameBills
    {
        private static FieldInfo sField;
        private static bool sLooked;
        private static bool sHaveOriginal;
        private static float sOriginal;
        private static bool sHaveOriginalVac;
        private static float sOriginalVac;

        private static FieldInfo Field
        {
            get
            {
                if (!sLooked)
                {
                    sLooked = true;
                    sField = typeof(Mailbox).GetField("kPercentageOfWealthBilled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                }
                return sField;
            }
        }

        public static void Sync()
        {
            try
            {
                FieldInfo f = Field;
                if (f == null) return;
                bool replace = Store.Settings.Enabled && Store.Settings.ReplaceGameBills && Store.Settings.BillsEnabled && !BillsApi.Taken;
                if (replace)
                {
                    if (!sHaveOriginal) { sOriginal = (float)f.GetValue(null); sHaveOriginal = true; }
                    if ((float)f.GetValue(null) != 0f) f.SetValue(null, 0f);
                    // a conta do jogo tambem cobra um percentual das casas de ferias
                    if (!sHaveOriginalVac) { sOriginalVac = RealEstateManager.kPercentageOfVacationHomeValueBilled; sHaveOriginalVac = true; }
                    RealEstateManager.kPercentageOfVacationHomeValueBilled = 0f;
                }
                else
                {
                    // devolvo uma vez só: depois disso outro mod pode mudar este valor sem eu mexer
                    if (sHaveOriginal) { f.SetValue(null, sOriginal); sHaveOriginal = false; }
                    if (sHaveOriginalVac) { RealEstateManager.kPercentageOfVacationHomeValueBilled = sOriginalVac; sHaveOriginalVac = false; }
                }
            }
            catch (Exception ex)
            {
                Log.Write("GameBills: " + ex.Message);
            }
        }

        public static void Restore()
        {
            try
            {
                if (sHaveOriginal && Field != null) Field.SetValue(null, sOriginal);
                if (sHaveOriginalVac) RealEstateManager.kPercentageOfVacationHomeValueBilled = sOriginalVac;
            }
            catch { }
        }
    }
}
