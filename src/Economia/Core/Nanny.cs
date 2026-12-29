using System;
using System.Collections.Generic;
using Sims3.Gameplay.ActiveCareer.ActiveCareers;
using Sims3.Gameplay.ActorSystems.Children;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Babá recorrente: com ela contratada, a babá do jogo vem sozinha sempre que um bebê ou criança pequena fica em casa sem ninguém.
    /// Uso a opção que o próprio jogo guarda na família (Household.AutoBabysitter): com ela ligada, ele não pergunta mais se quero
    /// chamar a babá. Aqui eu chamo antes, assim que o último responsável está saindo do lote, para nem o aviso aparecer.
    /// Se a babá vier e não houver filho em casa, eu a dispenso sem cobrar.
    /// </summary>
    public static class Nanny
    {
        private const int EmptyMinutes = 10;   // espero um pouco: o filho pode estar chegando
        private const int CaredMinutes = 30;   // a partir daqui a vinda valeu e é paga

        private static int sEmpty;
        private static int sCared;

        public static bool Hired(Household h)
        {
            return h != null && (h.AutoBabysitter || Store.State(h.HouseholdId).NannyPaused);
        }

        public static bool HasLittleOne(Household h)
        {
            if (h == null) return false;
            foreach (SimDescription d in h.SimDescriptions) if (d != null && d.ToddlerOrBelow) return true;
            return false;
        }

        public static void Hire(Household h)
        {
            Babysitter b = Babysitter.Instance;
            if (h == null || b == null) return;
            Store.State(h.HouseholdId).NannyPaused = false;
            h.AutoBabysitter = true;
            Ui.Notify(Tr.F("Babá recorrente contratada. Quando o bebê ficar sem ninguém em casa, ela vem sozinha. Cada vinda custa {0}.", Bank.Money(b.Cost())));
        }

        public static void Cancel(Household h)
        {
            if (h == null) return;
            Store.State(h.HouseholdId).NannyPaused = false;
            h.AutoBabysitter = false;
            Ui.Notify(Tr.T("Babá recorrente cancelada. O jogo volta a perguntar quando o bebê for ficar sozinho."));
        }

        /// <summary>De minuto em minuto: chamo a babá se quem cuida está saindo de casa ou já saiu.</summary>
        public static void Tick()
        {
            Household h = Household.ActiveHousehold;
            if (!Store.Settings.Enabled || !Hired(h) || h.LotHome == null) return;
            Babysitter b = Babysitter.Instance;
            Lot home = h.LotHome;
            if (b == null) return;
            HouseholdState st = Store.State(h.HouseholdId);
            if (st.NannyPaused) { st.NannyPaused = false; h.AutoBabysitter = true; }
            if (b.IsServiceRequested(home) || b.IsAnySimAssignedToLot(home))
            {
                if (BabyOnTheWay(h, home)) sEmpty = 0;
                else SendAwayIfEmpty(b, home);
                return;
            }
            sEmpty = 0;
            sCared = 0;
            foreach (IBonehildaCoffin c in home.GetObjects<IBonehildaCoffin>())
                if (c.isActiveAndNoBonehilda()) return;   // a Bonehilda cuida, e é o jogo que chama

            int babies, carers, routing;
            Sim any;
            CaregiverRoutingMonitor.CountBabiesToddlersAndCaregivers(h, home, null, out babies, out carers, out routing, out any);
            if (babies == 0 || carers > routing) return;
            int leaving = 0;
            foreach (Sim s in h.Sims)
            {
                if (s == null || s.SimDescription == null) continue;
                if (s.SimDescription.ToddlerOrBelow)
                {
                    if (s.Parent is Vehicle) return;   // está saindo junto, de carro
                    continue;
                }
                if (!s.SimDescription.TeenOrAbove) continue;
                if (TakingBaby(s)) return;
                if (s.LotCurrent == home) { if (Leaving(s, home)) leaving++; }
                else if (ComingBack(s, home)) return;
            }
            if (carers > leaving) return;
            b.MakeServiceRequest(home, true, ObjectGuid.InvalidObjectGuid, true);
        }

        /// <summary>Bebê fora de casa e sem ninguém da família no mesmo lote: está sendo mandado para casa, e a babá tem que esperar por ele.</summary>
        private static bool BabyOnTheWay(Household h, Lot home)
        {
            foreach (Sim s in h.Sims)
            {
                if (s == null || s.SimDescription == null || !s.SimDescription.ToddlerOrBelow || s.LotCurrent == home) continue;
                if (s.Parent is Vehicle || DaycareSituation.GetDaycareSituationForChild(s) != null) continue;
                bool alone = true;
                foreach (Sim a in h.Sims)
                    if (a != null && a.SimDescription != null && a.SimDescription.TeenOrAbove && a.LotCurrent == s.LotCurrent) { alone = false; break; }
                if (alone) return true;
            }
            return false;
        }

        /// <summary>Sem nenhum filho em casa, a babá não fica: se já cuidou, recebe e vai embora; se não cuidou, sai sem cobrar.</summary>
        private static void SendAwayIfEmpty(Babysitter b, Lot home)
        {
            List<Sim> sitters = b.GetSimsAssignedToLot(home);
            foreach (Sim s in Babysitter.GetExtendedHouseholdSims(home))
            {
                if (s == null || s.SimDescription == null || !s.SimDescription.ChildOrBelow || s.LotCurrent != home) continue;
                sEmpty = 0;
                foreach (Sim w in sitters) if (w.LotCurrent == home) { sCared++; break; }
                return;
            }
            if (++sEmpty < EmptyMinutes) return;
            bool paid = sCared >= CaredMinutes;
            sEmpty = 0;
            sCared = 0;
            b.ClearServiceForLot(home);
            foreach (Sim w in sitters)
            {
                BabysitterSituationBase job = ServiceSituation.FindServiceSituationInvolving(w) as BabysitterSituationBase;
                if (job == null) continue;
                if (paid) job.SetToJobDone();
                else job.Exit();
            }
            if (!paid) Ui.Notify(Tr.T("A babá foi dispensada sem cobrar: nenhum filho está em casa."));
        }

        /// <summary>Está com o bebê no colo, indo pegar ou saindo junto com ele.</summary>
        private static bool TakingBaby(Sim s)
        {
            if (s.CarryingChildPosture != null) return true;
            GoHereWithSituation trip = s.GetSituationOfType<GoHereWithSituation>();
            if (trip != null)
                foreach (Sim f in trip.Followers)
                    if (f != null && f.SimDescription != null && f.SimDescription.ToddlerOrBelow) return true;
            if (s.InteractionQueue != null)
                foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                    if (i is PickUpChild) return true;
            return false;
        }

        private static bool Leaving(Sim s, Lot home)
        {
            Vector3 to;
            if (!s.IsRouting || s.SimRoutingComponent == null || !s.SimRoutingComponent.GetDestination(out to)) return false;
            LotLocation at = LotLocation.Invalid;
            return World.GetLotLocation(to, ref at) != home.LotId;
        }

        private static bool ComingBack(Sim s, Lot home)
        {
            InteractionInstance i = s.InteractionQueue != null ? s.InteractionQueue.GetHeadInteraction() : null;
            return i != null && i.GetTargetLot() == home;
        }
    }
}
