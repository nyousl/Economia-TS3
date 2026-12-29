using System.Collections.Generic;
using Sims3.Gameplay.ActiveCareer.ActiveCareers;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems.Children;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Services;

namespace Economia.Core
{
    /// <summary>
    /// Não deixo visita pegar nem cuidar de bebê e criança pequena por conta própria. Podem: quem mora na casa, o pai e a mãe
    /// dele, a babá e os outros serviços que precisam mexer com criança. O que o jogador manda fazer eu não toco.
    /// </summary>
    public static class BabyGuard
    {
        // quem eu parei: se ficou com o bebê no colo, mando devolver
        private static readonly List<Sim> sStopped = new List<Sim>();

        public static void Reset() { sStopped.Clear(); }

        public static void Tick()
        {
            Household h = Household.ActiveHousehold;
            if (!Store.Settings.Enabled || h == null || h.LotHome == null || !Nanny.HasLittleOne(h)) return;
            foreach (Sim s in new List<Sim>(h.LotHome.GetSims()))
            {
                if (s == null || s.HasBeenDestroyed || s.Household == h || s.InteractionQueue == null || s.SimDescription == null) continue;
                Sim held = s.CarryingChildPosture != null ? s.CarryingChildPosture.Child : null;
                foreach (InteractionInstance i in new List<InteractionInstance>(s.InteractionQueue.InteractionList))
                {
                    Sim kid = i.Target as Sim;
                    if (!i.Autonomous || kid == null || kid.Household != h || !kid.SimDescription.ToddlerOrBelow || !Touches(i, held == kid)) continue;
                    if (Allowed(s, kid) && !SupportVisit.Unasked(s, i)) continue;
                    s.InteractionQueue.CancelInteraction(i, false);
                    if (!sStopped.Contains(s)) sStopped.Add(s);
                }
                GiveBack(s, held);
            }
            for (int k = sStopped.Count - 1; k >= 0; k--)
                if (sStopped[k] == null || sStopped[k].HasBeenDestroyed || sStopped[k].LotCurrent != h.LotHome) sStopped.RemoveAt(k);
        }

        private static void GiveBack(Sim s, Sim held)
        {
            if (!sStopped.Contains(s)) return;
            if (held == null) { sStopped.Remove(s); return; }
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                if (PutsDown(i) || !i.Autonomous) return;   // já vai devolver, ou é ordem do jogador
            InteractionInstance down = PutDownChild.Singleton.CreateInstance(held, s, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
            if (down != null) s.InteractionQueue.AddNext(down);
        }

        /// <summary>É pegar, cuidar ou brincar com ele? Devolver ao berço ou ao chão não conta.</summary>
        private static bool Touches(InteractionInstance i, bool holding)
        {
            if (i.GetType().Namespace != typeof(PickUpChild).Namespace) return false;
            return !holding || !(PutsDown(i) || i is PostureTransitionProxyInteraction);
        }

        // PutDownChildHere e PutChildInCrib são internas do jogo: comparo pelo nome
        private static bool PutsDown(InteractionInstance i)
        {
            string n = i.GetType().Name;
            return n == "PutDownChild" || n == "PutDownChildHere" || n == "PutChildInCrib";
        }

        private static bool Allowed(Sim s, Sim kid)
        {
            if (s.SimDescription.IsBonehilda || Allowances.Parents(kid.SimDescription).Contains(s.SimDescription)) return true;
            if (DaycareSituation.GetDaycareSituationForChild(kid) != null) return true;
            if (s.Service == null) return false;
            switch (s.Service.ServiceType)
            {
                case ServiceType.Babysitter:
                case ServiceType.Butler:
                case ServiceType.Firefighter:
                case ServiceType.Police:
                case ServiceType.GrimReaper:
                case ServiceType.SocialWorkerChildProtection:
                case ServiceType.SocialWorkerAdoption:
                    return true;
            }
            return false;
        }
    }
}
