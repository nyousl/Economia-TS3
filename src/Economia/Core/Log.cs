using System;
using System.Collections.Generic;
using System.Text;

namespace Economia.Core
{
    /// <summary>
    /// Registro SOMENTE EM MEMORIA (nenhum arquivo e criado). Guarda as ultimas linhas e as
    /// mostra dentro do jogo pelo comando "economia_log". Nunca lanca excecao.
    /// </summary>
    public static class Log
    {
        private const int kMaxLines = 300;
        private static readonly LinkedList<string> sLines = new LinkedList<string>();
        private static readonly object sLock = new object();
        private static int sTotal;

        public static int Total { get { return sTotal; } }

        public static void Write(string message)
        {
            try
            {
                string line = DateTime.Now.ToString("HH:mm:ss") + " " + message;
                lock (sLock)
                {
                    sLines.AddLast(line);
                    sTotal++;
                    while (sLines.Count > kMaxLines) sLines.RemoveFirst();
                }
            }
            catch
            {
            }
        }

        /// <summary>Ultimas "count" linhas, a mais recente por ultimo.</summary>
        public static string Tail(int count)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                lock (sLock)
                {
                    int skip = sLines.Count - count;
                    int i = 0;
                    foreach (string l in sLines)
                    {
                        if (i++ < skip) continue;
                        sb.Append(l).Append('\n');
                    }
                }
            }
            catch
            {
            }
            return sb.Length == 0 ? "(vazio)" : sb.ToString();
        }
    }
}
