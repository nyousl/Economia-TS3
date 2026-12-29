using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Socializing;
using Sims3.UI.Controller;

namespace Economia.Core
{
    /// <summary>
    /// O filho implora para os pais separados voltarem. Cada um decide sozinho se perdoa, sem perguntar ao jogador:
    /// quanto melhor a relação, maior a chance. Se os dois perdoam, voltam a ser namorados.
    /// Ninguém muda de casa: morar junto continua sendo pelo jogo.
    /// </summary>
    public static class ParentsBack
    {
        private const int WaitDays = 3;

        private static readonly Dictionary<ulong, int> sLast = new Dictionary<ulong, int>();
        private static readonly Random sRnd = new Random();

        public static void Reset() { sLast.Clear(); }

        /// <summary>O outro pai/mãe do filho, se os dois estão separados; null se não há ou se já estão juntos.</summary>
        public static SimDescription Other(SimDescription kid, SimDescription parent)
        {
            if (kid == null || parent == null || !kid.IsHuman || !(kid.Child || kid.Teen)) return null;
            List<SimDescription> ps = Allowances.Parents(kid);
            if (!ps.Contains(parent)) return null;
            foreach (SimDescription p in ps)
            {
                if (p == parent) continue;
                if (parent.Partner == p) return null;
                Relationship r = Relationship.Get(parent, p, false);
                return r != null && r.AreRomantic() ? null : p;
            }
            return null;
        }

        /// <summary>Dias que faltam para o filho poder implorar de novo (0 = já pode).</summary>
        public static int Wait(SimDescription kid)
        {
            int day;
            if (!sLast.TryGetValue(kid.SimDescriptionId, out day)) return 0;
            return Math.Max(0, day + WaitDays - Bank.Today);
        }

        public static void Beg(SimDescription kid, SimDescription parent)
        {
            SimDescription other = Other(kid, parent);
            if (other == null || Wait(kid) > 0) return;
            sLast[kid.SimDescriptionId] = Bank.Today;
            Ui.Notify(Tr.F("{0} implorou para {1} voltar com {2}.", kid.FirstName, parent.FirstName, other.FirstName));
            Relationship r = Relationship.Get(parent, other, true);
            if (r == null) return;
            SimDescription taken = parent.Partner != null ? parent : other.Partner != null ? other : null;
            if (taken != null)
            {
                Ui.Notify(Tr.F("Não vai dar para voltar: {0} já está com outra pessoa.", taken.FirstName));
                Moods.Give(kid, Mood.ParentsApart);
                return;
            }
            bool can = parent.CanHaveRomanceWith(other);
            bool a = can && Forgives(r), b = can && Forgives(r);
            if (a && b && Reunite(kid, parent, other, r)) return;
            if (a != b)
            {
                Allowances.ChangeLiking(parent, other, -5);
                Ui.Notify(Tr.F("{0} perdoou e quis tentar de novo, mas {1} não aceitou.", (a ? parent : other).FirstName, (a ? other : parent).FirstName));
            }
            else
            {
                Ui.Notify(Tr.F("{0} explicou para {1} que não dá mais certo com {2} e pediu para esquecer essa ideia.", parent.FirstName, kid.FirstName, other.FirstName));
                Allowances.ChangeLiking(kid, parent, -5);
            }
            Moods.Give(kid, Mood.ParentsApart);
        }

        /// <summary>A decisão de um dos pais: 50% numa relação neutra, de 10% (se odeiam) a 90% (se adoram).</summary>
        private static bool Forgives(Relationship r)
        {
            return sRnd.Next(100) < Math.Max(10, Math.Min(90, 50 + (int)(r.LTR.Liking / 2f)));
        }

        /// <summary>Os dois voltam a ser namorados, e o jogo marca um como par do outro. False se o jogo não deixou.</summary>
        private static bool Reunite(SimDescription kid, SimDescription parent, SimDescription other, Relationship r)
        {
            r.ForceChangeState(LongTermRelationshipTypes.Partner);
            if (parent.Partner != other) return false;
            Ui.Notify(Tr.F("{0} e {1} se perdoaram e voltaram a namorar! {2} não cabe em si de alegria.", parent.FirstName, other.FirstName, kid.FirstName));
            Moods.Give(kid, Mood.ParentsHope);
            return true;
        }
    }
}
