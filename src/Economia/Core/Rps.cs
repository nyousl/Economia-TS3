using System;
using System.Text;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>Resultado de uma partida: rodadas realmente disputadas, vitorias de cada lado e empates.</summary>
    public class RpsResult
    {
        public int Rounds;
        public int WinsA;
        public int WinsB;
        public int Ties;
        /// <summary>1 = A venceu, 2 = B venceu, 0 = partida empatada.</summary>
        public int Winner;
    }

    /// <summary>
    /// Pedra, papel e tesoura do mod: cada rodada sorteia a jogada dos dois Sims (pedra vence tesoura, tesoura vence papel,
    /// papel vence pedra; jogadas iguais empatam e nao dao ponto). Vitorias + vitorias + empates = rodadas, sempre,
    /// entao o placar nunca fica impossivel. A animacao do jogo e so cenario: o mod nao consegue ler o resultado dela.
    /// </summary>
    public static class Rps
    {
        private static readonly Random sRnd = Allowances.Rnd;
        private static int sLastWin = -1, sLastLose = -1, sLastTie = -1;

        private static readonly string[] WinLines = new string[]
        {
            "Parece que hoje a sorte está do meu lado!",
            "Você quase conseguiu me vencer!",
            "Essa vitória foi minha!",
            "Acho que preciso de um adversário melhor!",
            "Foi uma boa partida, mas a vitória é minha!",
            "Hoje eu estava inspirado!"
        };

        private static readonly string[] LoseLines = new string[]
        {
            "Dessa vez você levou a melhor!",
            "Não acredito que perdi!",
            "Muito bem, você venceu!",
            "Quero uma revanche!",
            "Perdi por pouco, mas ainda me desforro!",
            "Você jogou melhor que eu hoje."
        };

        private static readonly string[] TieLines = new string[]
        {
            "Parece que estamos empatados!",
            "Ninguém conseguiu levar a melhor desta vez!",
            "Acho que precisamos de mais uma rodada!",
            "Que partida equilibrada!"
        };

        /// <summary>Numero de rodadas da partida (configuravel, 1 a 15; padrao 5).</summary>
        public static int Rounds
        {
            get
            {
                int r = Store.Settings.RpsRounds;
                if (r <= 0) r = 5;
                return Math.Min(r, 15);
            }
        }

        /// <summary>Joga a partida inteira: 0 = pedra, 1 = papel, 2 = tesoura.</summary>
        public static RpsResult Play(int rounds)
        {
            RpsResult r = new RpsResult();
            r.Rounds = Math.Max(1, rounds);
            for (int i = 0; i < r.Rounds; i++)
            {
                int a = sRnd.Next(3), b = sRnd.Next(3);
                if (a == b) r.Ties++;
                else if ((a == 0 && b == 2) || (a == 2 && b == 1) || (a == 1 && b == 0)) r.WinsA++;
                else r.WinsB++;
            }
            r.Winner = r.WinsA > r.WinsB ? 1 : r.WinsB > r.WinsA ? 2 : 0;
            return r;
        }

        /// <summary>
        /// Joga partidas ate sair o vencedor desejado (1 = A, 2 = B). Usado quando a chance de vitoria vem das configuracoes
        /// (ex.: a chance do filho na disputa da mesada). O placar continua sendo de rodadas reais.
        /// </summary>
        public static RpsResult PlayFor(int wanted, int rounds)
        {
            RpsResult r = Play(rounds);
            for (int i = 0; i < 60 && r.Winner != wanted; i++) r = Play(rounds);
            return r;
        }

        private static string Pick(string[] lines, ref int last)
        {
            int i = sRnd.Next(lines.Length);
            if (lines.Length > 1 && i == last) i = (i + 1 + sRnd.Next(lines.Length - 1)) % lines.Length;
            last = i;
            return lines[i];
        }

        private static string Plural(int n, string one, string many)
        {
            return n + " " + (n == 1 ? one : many);
        }

        /// <summary>Texto do resultado: placar real, rodadas, empates e uma fala de cada Sim.</summary>
        public static string Report(SimDescription a, SimDescription b, RpsResult r)
        {
            StringBuilder s = new StringBuilder();
            string ties = r.Ties > 0 ? " (" + Plural(r.Ties, "empate", "empates") + ")" : "";
            if (r.Winner == 0)
            {
                s.Append(Tr.T("A partida terminou empatada por ")).Append(r.WinsA).Append(Tr.T(" a ")).Append(r.WinsB)
                    .Append(Tr.T(" em ")).Append(Plural(r.Rounds, "rodada", "rodadas")).Append(ties).Append(".");
                string line = Pick(TieLines, ref sLastTie);
                s.Append(Tr.T("\n\n")).Append(a.FirstName).Append(": \"").Append(line).Append("\"");
                return s.ToString();
            }
            SimDescription w = r.Winner == 1 ? a : b, l = r.Winner == 1 ? b : a;
            int ws = r.Winner == 1 ? r.WinsA : r.WinsB, ls = r.Winner == 1 ? r.WinsB : r.WinsA;
            s.Append(w.FirstName).Append(Tr.T(" venceu ")).Append(l.FirstName).Append(Tr.T(" por ")).Append(ws).Append(Tr.T(" a ")).Append(ls)
                .Append(Tr.T(" em ")).Append(Plural(r.Rounds, "rodada", "rodadas")).Append(ties).Append(".");
            s.Append(Tr.T("\n\n")).Append(w.FirstName).Append(": \"").Append(Pick(WinLines, ref sLastWin)).Append("\"");
            s.Append(Tr.T("\n")).Append(l.FirstName).Append(": \"").Append(Pick(LoseLines, ref sLastLose)).Append("\"");
            return s.ToString();
        }

        /// <summary>Moodlets de vencedor e perdedor (nao dao nada em caso de empate).</summary>
        public static void Reward(SimDescription a, SimDescription b, RpsResult r)
        {
            if (r.Winner == 1) { Moods.Give(a, Mood.Winner); Moods.Give(b, Mood.Loser); }
            else if (r.Winner == 2) { Moods.Give(b, Mood.Winner); Moods.Give(a, Mood.Loser); }
        }
    }
}
