using System;
using System.Reflection;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>
    /// O Town Stories também tem chave da casa. Com ele instalado e com essa parte ligada lá, a minha fica parada: não apareço no menu
    /// nem abro a porta. Só pergunto a ele quem tem a chave, para a visita da pensão entrar direto.
    /// Chamo por reflexão, sem precisar da DLL dele.
    /// </summary>
    public static class TownKeys
    {
        private static bool sLooked;
        private static MethodInfo sOn, sHasKey;

        /// <summary>Ao carregar o mundo: procuro o Town de novo.</summary>
        public static void Reset()
        {
            sLooked = false;
            sOn = null;
            sHasKey = null;
        }

        /// <summary>true = quem cuida das chaves é o Town.</summary>
        public static bool Active
        {
            get
            {
                Look();
                if (sHasKey == null) return false;
                if (sOn == null) return true;
                try { return (bool)sOn.Invoke(null, null); }
                catch (Exception) { return true; }
            }
        }

        public static bool Has(SimDescription who, Household house)
        {
            Look();
            if (sHasKey == null || who == null || house == null) return false;
            try { return (bool)sHasKey.Invoke(null, new object[] { house, who }); }
            catch (Exception ex) { Log.Write("Chave do Town: " + ex.Message); return false; }
        }

        private static void Look()
        {
            if (sLooked) return;
            sLooked = true;
            const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type t = a.GetType("SimTrackerMod.Stay");
                    if (t == null) continue;
                    MethodInfo has = t.GetMethod("HasKey", any, null, new Type[] { typeof(Household), typeof(SimDescription) }, null);
                    if (has == null || has.ReturnType != typeof(bool)) continue;
                    sHasKey = has;
                    MethodInfo on = t.GetMethod("On", any, null, Type.EmptyTypes, null);
                    if (on != null && on.ReturnType == typeof(bool)) sOn = on;
                    return;
                }
                catch (Exception ex) { Log.Write("Chave do Town: " + ex.Message); }
            }
        }
    }
}
