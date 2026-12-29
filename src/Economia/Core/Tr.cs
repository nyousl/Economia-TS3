using System;
using System.Collections.Generic;
using System.Text;
using Sims3.Gameplay.Utilities;

namespace Economia.Core
{
    /// <summary>
    /// Textos do mod pelo STBL do jogo (idioma do jogo), com o português do código como reserva.
    /// A chave de cada texto é FNV-1a 64 do UTF-8 de "economia:" + texto em português (a mesma conta de tools/textos.py,
    /// que gera o STBL a partir das strings do código). Se o STBL não tiver a chave, mostra o próprio português.
    /// Traduzir só na hora de mostrar: o código continua comparando os textos em português.
    /// </summary>
    public static class Tr
    {
        private static readonly Dictionary<string, string> sCache = new Dictionary<string, string>();

        public static ulong Key(string pt)
        {
            ulong h = 0xcbf29ce484222325UL;
            foreach (byte b in Encoding.UTF8.GetBytes("economia:" + pt))
            {
                h ^= b;
                h *= 0x100000001b3UL;
            }
            return h;
        }

        public static string T(string pt)
        {
            if (string.IsNullOrEmpty(pt)) return pt;
            string s;
            if (sCache.TryGetValue(pt, out s)) return s;
            s = pt;
            try
            {
                ulong k = Key(pt);
                if (Localization.HasLocalizationString(k))
                {
                    string loc = Localization.LocalizeString(k);
                    if (!string.IsNullOrEmpty(loc)) s = loc;
                }
            }
            catch (Exception ex) { Log.Write("Tr: " + ex.Message); }
            if (sCache.Count < 4000) sCache[pt] = s;
            return s;
        }

        /// <summary>Texto com partes que mudam: modelo em português com {0}, {1}... (string.Format) e os valores.
        /// Se a tradução tiver marcadores errados, usa o modelo em português.</summary>
        public static string F(string pt, params object[] args)
        {
            try { return string.Format(T(pt), args); }
            catch (FormatException)
            {
                try { return string.Format(pt, args); } catch (FormatException) { return pt; }
            }
        }

        public static string[] T(string[] pts)
        {
            if (pts == null) return null;
            string[] r = new string[pts.Length];
            for (int i = 0; i < pts.Length; i++) r[i] = T(pts[i]);
            return r;
        }
    }
}
