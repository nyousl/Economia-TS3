using System;
using System.Collections.Generic;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Socializing;

namespace Economia.Core
{
    /// <summary>
    /// Luta pela guarda na prefeitura. Aparecem 3 situações como as do emprego (uma opção boa e uma ruim) e o juiz também olha
    /// a relação com o filho, o dinheiro, o emprego, a pensão atrasada e com quem o filho já mora. Quem ganha fica com o filho e
    /// quem perde paga a pensão. A mudança de casa usa a mesma viagem dos dias fora (ChildStay.Custody).
    /// </summary>
    public static class Custody
    {
        public const int WaitDays = 7, Questions = 3;
        private const int PerAnswer = 12;
        private static readonly Random sRnd = new Random();

        // situação, opção boa, opção ruim, o que acontece com a boa e com a ruim ({0} filho, {1} quem briga, {2} o outro)
        private static readonly string[][] sPool =
        {
            new string[] { "{2} levanta a voz no fórum e diz que {1} não cuida bem de {0}. O que {1} faz?",
                "Responder com calma", "Gritar de volta", "O juiz gostou da calma de {1}.", "O juiz mandou {1} se sentar. Pegou mal." },
            new string[] { "O juiz pergunta quem fica com {0} quando {1} sai para trabalhar.",
                "Alguém de confiança", "Ninguém, ora!", "O juiz anotou que {0} está em boas mãos.", "O juiz arregalou os olhos com a resposta de {1}." },
            new string[] { "O juiz quer saber se {2} vai poder visitar {0}.",
                "Claro, sempre que quiser", "Nunca mais!", "O juiz gostou: {0} precisa dos dois.", "O juiz achou {1} sem coração." },
            new string[] { "O juiz pede para ver as contas da casa de {1}.",
                "Mostrar tudo", "Inventar uma desculpa", "A sinceridade de {1} convenceu o juiz.", "O juiz não acreditou na desculpa de {1}." },
            new string[] { "O juiz pergunta o que {1} faz quando {0} apronta.",
                "Conversar e explicar", "Gritar até parar", "O juiz elogiou a paciência de {1}.", "O juiz não gostou nada dessa resposta." },
            new string[] { "{2} começa a chorar na frente do juiz. O que {1} faz?",
                "Oferecer um lenço", "Dar risada", "O juiz viu que {1} respeita {2}.", "O juiz ficou chocado com a risada de {1}." },
            new string[] { "Alguém oferece a {1} uma foto falsa para prejudicar {2} no julgamento.",
                "Recusar a foto", "Usar a foto", "A honestidade de {1} contou pontos com o juiz.", "O juiz descobriu a foto falsa. Que vergonha!" }
        };

        /// <summary>Filhos deste Sim que moram com ele ou com o outro pai/mãe, com os pais em casas diferentes.</summary>
        public static List<SimDescription> Kids(SimDescription me)
        {
            List<SimDescription> l = new List<SimDescription>();
            if (me == null || !me.YoungAdultOrAbove || me.Household == null || me.LotHome == null) return l;
            if (me.Genealogy == null) return l;
            foreach (Genealogy g in me.Genealogy.Children)
            {
                SimDescription kid = g != null ? g.SimDescription : null;
                if (kid != null && !l.Contains(kid) && Other(me, kid) != null) l.Add(kid);
            }
            return l;
        }

        /// <summary>O outro pai/mãe contra quem dá para disputar este filho, ou null.</summary>
        public static SimDescription Other(SimDescription me, SimDescription kid)
        {
            if (kid.IsDead || !kid.IsHuman || !kid.TeenOrBelow || kid.Household == null) return null;
            List<SimDescription> ps = Allowances.Parents(kid);
            if (!ps.Contains(me)) return null;
            foreach (SimDescription p in ps)
            {
                if (p == me || p.IsDead || !p.YoungAdultOrAbove || p.Household == null || p.Household == me.Household) continue;
                if (p.LotHome == null || p.Household.IsSpecialHousehold) continue;
                if (kid.Household == me.Household || kid.Household == p.Household) return p;
            }
            return null;
        }

        /// <summary>Motivo para não poder disputar agora (texto) ou null se pode.</summary>
        public static string WhyNot(SimDescription me, SimDescription kid)
        {
            SimDescription other = Other(me, kid);
            if (other == null) return Tr.T("Não dá para disputar a guarda agora.");
            if (ChildStay.IsAway(kid)) return Tr.F("{0} está passando uns dias fora. Espere voltar.", kid.FirstName);
            int wait = Wait(kid);
            if (wait > 0) return Tr.F("A justiça já decidiu há pouco tempo. Tente de novo em {0} dias.", wait);
            SimDescription guest = kid.Household == me.Household ? other : me;
            if (!guest.Household.CanAddSimDescriptionToHousehold(kid)) return Tr.F("A casa de {0} está cheia.", guest.FirstName);
            try { if (kid.Teen && AgingManager.NumDaysBeforeAging(kid) <= 3) return Tr.F("{0} faz aniversário nesses dias. Espere passar.", kid.FirstName); }
            catch (Exception) { }
            return null;
        }

        private static CustodyRecord Of(SimDescription kid)
        {
            foreach (CustodyRecord r in Store.Data.Custodies) if (r.ChildId == kid.SimDescriptionId) return r;
            return null;
        }

        private static int Wait(SimDescription kid)
        {
            CustodyRecord r = Of(kid);
            return r != null ? Math.Max(0, r.Day + WaitDays - Bank.Today) : 0;
        }

        /// <summary>Marco o dia já na primeira pergunta, para ninguém sair do prédio e tentar de novo.</summary>
        public static void Begin(SimDescription kid)
        {
            CustodyRecord r = Of(kid);
            if (r == null) { r = new CustodyRecord(); r.ChildId = kid.SimDescriptionId; Store.Data.Custodies.Add(r); }
            r.Day = Bank.Today;
        }

        public static bool Confirm(SimDescription me, SimDescription kid)
        {
            SimDescription other = Other(me, kid);
            return other != null && Ui.Confirm(Tr.F("Lutar pela guarda de {0}?\n\nQuem ganhar fica com {0} em casa. Quem perder, {1} ou {2}, paga a pensão.",
                kid.FirstName, me.FirstName, other.FirstName), Tr.T("Sim"), Tr.T("Cancelar"));
        }

        /// <summary>Sorteio as perguntas desta audiência, sem repetir.</summary>
        public static List<int> Draw()
        {
            List<int> all = new List<int>(), l = new List<int>();
            for (int i = 0; i < sPool.Length; i++) all.Add(i);
            while (l.Count < Questions) { int k = sRnd.Next(all.Count); l.Add(all[k]); all.RemoveAt(k); }
            return l;
        }

        /// <summary>
        /// Mostro a situação na mesma janela das escolhas do emprego (duas opções, uma boa e uma ruim, em ordem sorteada) e aviso o que
        /// aconteceu. true = escolheu a boa.
        /// </summary>
        public static bool Ask(int question, SimDescription me, SimDescription kid)
        {
            SimDescription other = Other(me, kid);
            string[] q = sPool[question];
            string k = kid.FirstName, m = me.FirstName, o = other != null ? other.FirstName : "";
            bool goodFirst = sRnd.Next(2) == 0;
            string yes = Tr.T(q[goodFirst ? 1 : 2]), no = Tr.T(q[goodFirst ? 2 : 1]);
            bool good = Occupation.ShowCareerOptionDialog(Tr.F(q[0], k, m, o), yes, no) == goodFirst;
            Ui.Notify(Tr.F(q[good ? 3 : 4], k, m, o));
            return good;
        }

        private static float Liking(SimDescription a, SimDescription b)
        {
            Relationship r = Relationship.Get(a, b, false);
            return r != null ? r.LTR.Liking : 0f;
        }

        private static int Overdue(SimDescription payer, SimDescription kid)
        {
            ChildSupportRecord r = ChildSupport.Find(kid.SimDescriptionId, payer.SimDescriptionId);
            return r != null ? r.Overdue : 0;
        }

        /// <summary>Chance de ganhar (5% a 95%): começa em 50 e cada ponto a favor ou contra soma ou tira.</summary>
        private static int Chance(SimDescription me, SimDescription other, SimDescription kid, int answers)
        {
            int c = 50 + answers * PerAnswer;
            c += Math.Max(-10, Math.Min(10, (int)((Liking(me, kid) - Liking(other, kid)) / 10f)));
            int mine = me.Household.FamilyFunds, theirs = other.Household.FamilyFunds;
            if (mine != theirs) c += mine > theirs ? 5 : -5;
            if (ChildSupport.WeeklyPay(me) > 0) c += 5;
            if (ChildSupport.WeeklyPay(other) > 0) c -= 5;
            if (Overdue(me, kid) > 0) c -= 15;
            if (Overdue(other, kid) > 0) c += 15;
            c += kid.Household == me.Household ? 5 : -5;
            return Math.Max(5, Math.Min(95, c));
        }

        /// <summary>A sentença: decido quem fica com o filho, troco a pensão e mando buscar ou trazer se ele mudar de casa.</summary>
        public static void Verdict(SimDescription me, SimDescription kid, int good, int bad)
        {
            SimDescription other = Other(me, kid);
            if (other == null || ChildStay.IsAway(kid)) { Ui.Notify(Tr.T("Não dá para disputar a guarda agora."), Note.Alimony); return; }
            bool won = sRnd.Next(100) < Chance(me, other, kid, good - bad);
            SimDescription winner = won ? me : other, loser = won ? other : me;
            bool moves = kid.Household != winner.Household;

            string text = won ? Tr.F("{0} ganhou a guarda de {1}!", me.FirstName, kid.FirstName)
                : Tr.F("{0} perdeu: a guarda de {1} ficou com {2}.", me.FirstName, kid.FirstName, other.FirstName);
            text += "\n" + Tr.F("Escolhas boas: {0}. Ruins: {1}. O juiz também olhou a relação com o filho, o dinheiro, o emprego e a pensão.", good, bad);
            if (moves) text += "\n" + (won ? Tr.F("{0} vem morar com você quando {1} estiver de folga para trazer.", kid.FirstName, other.FirstName)
                : Tr.F("{0} vem buscar {1} quando estiver de folga.", other.FirstName, kid.FirstName));
            Ui.Notify(text, Note.Alimony);

            Moods.Give(winner, Mood.CustodyWon);
            Moods.Give(loser, Mood.CustodyLost);
            Allowances.ChangeLiking(me, other, -10);
            // indo para a casa do outro, a pensão só troca quando o filho sair daqui (ChildStay.SwapGoing)
            if (!moves || won) ChildSupport.AfterCustody(kid, winner, loser);
            if (moves) ChildStay.Custody(kid, winner, loser, other);
        }
    }
}
