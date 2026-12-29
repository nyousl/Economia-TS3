using System;
using System.Reflection;
using Sims3.Gameplay.Services;

namespace Economia.Core
{
    /// <summary>
    /// Troco o preço de alguns serviços do jogo (pizza, faxineira e mordomo) pelo que está nas configurações. O telefone e a
    /// cobrança do jogo leem o mesmo valor (kCost do tuning), então nada mais precisa mudar. Com 0, vale o preço do jogo.
    /// </summary>
    public static class ServicePrices
    {
        private static readonly Type[] Kinds = { typeof(PizzaDelivery), typeof(Maid), typeof(Butler) };
        private static readonly int[] sOriginal = { -1, -1, -1 };   // -1: não mexi

        public static void Sync()
        {
            EconomySettings s = Store.Settings;
            Set(0, s.Enabled ? s.PizzaPrice : 0);
            Set(1, s.Enabled ? s.MaidPrice : 0);
            Set(2, s.Enabled ? s.ButlerPrice : 0);
        }

        public static void Restore()
        {
            for (int i = 0; i < Kinds.Length; i++) Set(i, 0);
        }

        private static void Set(int i, int price)
        {
            try
            {
                FieldInfo f = Kinds[i].GetField("kServiceTuning", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Service.ServiceTuning t = f != null ? f.GetValue(null) as Service.ServiceTuning : null;
                if (t == null) return;
                if (price > 0)
                {
                    if (sOriginal[i] < 0) sOriginal[i] = t.kCost;
                    t.kCost = price;
                }
                else if (sOriginal[i] >= 0)
                {
                    t.kCost = sOriginal[i];
                    sOriginal[i] = -1;
                }
            }
            catch (Exception ex) { Log.Write("Preço dos serviços: " + ex.Message); }
        }
    }
}
