using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Economia.Core
{
    /// <summary>
    /// Faço a polícia ir até o lote onde o Sim está e levar ele preso. O jogo não tem essa cena pronta, então juntei:
    ///  - CaughtSituation (Sim pelado/pichando): carro vem ate o lote, "Policeman Arrest Burglar", Sim entra no carro;
    ///  - SimArrestSituation (carreira de crime): carro vai a delegacia e o Sim entra preso (GoToJail).
    /// O carro da policia e DESTRUIDO quando vai embora (DriveAwayInServiceCar) e quem estiver dentro some junto: por isso
    /// o Sim sai do carro (GetOut, como o GoToCulpritsHome do jogo) ANTES de ir para a cela, o policial so vai embora quando
    /// o Sim ja esta dentro da delegacia, e o carro nunca e destruido com passageiro que nao seja o policial.
    /// Sim dentro de um predio: ChildSupport usa a SimArrestSituation do proprio jogo, nao esta.
    /// </summary>
    public class ChildSupportArrestSituation : RootSituation
    {
        public Sim SimToArrest;
        public Sim Cop;
        public CarService CopCar;
        public IPoliceStation Station;
        public bool Failed;

        /// <summary>Sims cuja ultima busca falhou: na proxima hora vao sozinhos a delegacia (memoria).</summary>
        public static List<ulong> sFailedFor = new List<ulong>();

        private ChildSupportArrestSituation() { }

        private ChildSupportArrestSituation(Lot lot, Sim sim, IPoliceStation station) : base(lot)
        {
            SimToArrest = sim;
            Station = station;
        }

        public static ChildSupportArrestSituation Start(Sim sim, IPoliceStation station)
        {
            if (sim == null || sim.HasBeenDestroyed || station == null || sim.LotCurrent == null || !(station is RabbitHole)) return null;
            if (CarNpcManager.Singleton == null || sim.Posture is SittingInVehicle) return null;
            ChildSupportArrestSituation s = null;
            try
            {
                s = new ChildSupportArrestSituation(sim.LotCurrent, sim, station);
                s.SetState(new CreateCopAndRoute(s));
                if (s.Failed || s.SituationExited) return null;
                return s;
            }
            catch (Exception ex)
            {
                Log.Write("Prisão com polícia: " + ex.Message);
                try { if (s != null && !s.SituationExited) { s.Failed = true; s.Exit(); } } catch (Exception) { }
                return null;
            }
        }

        public static bool Busy(Sim sim)
        {
            if (sim == null) return false;
            foreach (ChildSupportArrestSituation s in GetSituations<ChildSupportArrestSituation>())
                if (s.SimToArrest == sim && !s.SituationExited && !s.Failed) return true;
            return false;
        }

        // ---------------- carro: nunca apagar ninguem ----------------

        /// <summary>Alguem que nao e o policial esta dentro do carro.</summary>
        public bool SomeoneElseInCar()
        {
            try
            {
                if (CopCar == null || CopCar.HasBeenDestroyed) return false;
                foreach (Sim p in CopCar.Passengers) if (p != null && p != Cop) return true;
                if (CopCar.Driver != null && CopCar.Driver != Cop) return true;
                SittingInVehicle sv = SimToArrest != null && !SimToArrest.HasBeenDestroyed ? SimToArrest.Posture as SittingInVehicle : null;
                return sv != null && sv.Container == CopCar;
            }
            catch (Exception) { return true; }   // na duvida, trata como ocupado (nao destroi)
        }

        /// <summary>Tira do carro todo mundo que nao e o policial.</summary>
        public void UnloadOthers()
        {
            try
            {
                if (CopCar == null || CopCar.HasBeenDestroyed) return;
                foreach (Sim p in CopCar.Passengers) if (p != null && p != Cop) CopCar.GetOut(p);
                if (CopCar.Driver != null && CopCar.Driver != Cop) CopCar.GetOut(CopCar.Driver);
            }
            catch (Exception ex) { Log.Write("Polícia (tirar do carro): " + ex.Message); }
        }

        /// <summary>Policial vai embora a pe; o carro fica (nunca destroi com alguem dentro).</summary>
        public void CopLeavesWithoutCar()
        {
            CopCar = null;
            try { if (Cop != null && !Cop.HasBeenDestroyed) Sim.MakeSimGoHome(Cop, false); } catch (Exception) { }
            if (!SituationExited) Exit();
        }

        public void Fail()
        {
            if (Failed || SituationExited) return;
            Failed = true;
            try { if (SimToArrest != null) { ulong id = SimToArrest.SimDescription.SimDescriptionId; if (!sFailedFor.Contains(id)) sFailedFor.Add(id); } } catch (Exception) { }
            UnloadOthers();
            if (SomeoneElseInCar()) { CopLeavesWithoutCar(); return; }
            if (Cop != null && CopCar != null)
            {
                try { SetState(new RideOff(this)); return; } catch (Exception) { }
            }
            Exit();
        }

        public override void PostLoad()
        {
            base.PostLoad();
            // Prisao salva no meio: cancela (o mod refaz na hora seguinte).
            Failed = true;
            AlarmManager.Global.AddAlarm(1f, TimeUnit.Minutes, delegate
            {
                try { UnloadOthers(); if (SomeoneElseInCar()) CopCar = null; if (!SituationExited) Exit(); } catch (Exception) { }
            }, "Economia: prisão cancelada", AlarmType.NeverPersisted, null);
        }

        protected override void OnParticipantDeleted(Sim participant)
        {
            if (participant == Cop || participant == SimToArrest)
            {
                try { UnloadOthers(); if (SomeoneElseInCar()) CopCar = null; } catch (Exception) { }
                if (!SituationExited) Exit();
            }
        }

        public override void Dispose()
        {
            if (CopCar != null)
            {
                UnloadOthers();
                if (!SomeoneElseInCar()) { try { CopCar.Destroy(); } catch (Exception) { } }
                CopCar = null;
            }
            base.Dispose();
        }

        // ---------------- estados ----------------

        private class CreateCopAndRoute : ChildSituation<ChildSupportArrestSituation>
        {
            protected CreateCopAndRoute() { }
            public CreateCopAndRoute(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                SimDescription sd = CaughtSituation.CreateNewCopFromPool();
                if (sd == null) { parent.Failed = true; parent.Exit(); return; }
                if (sd.CreatedSim != null)
                {
                    parent.Cop = sd.CreatedSim;
                    parent.Cop.SwitchToOutfitWithoutSpin(OutfitCategories.Career);
                }
                else
                {
                    SimOutfit outfit = sd.GetOutfit(OutfitCategories.Career, 0);
                    parent.Cop = outfit == null ? sd.Instantiate(sd.LotHome) : sd.Instantiate(sd.LotHome, outfit.Key);
                }
                if (parent.Cop == null) { parent.Failed = true; parent.Exit(); return; }
                parent.CopCar = CarNpcManager.Singleton.CreateServiceCar(ServiceType.Police);
                if (parent.CopCar == null) { parent.Failed = true; parent.Exit(); return; }
                ForceSituationSpecificInteraction(parent.SimToArrest, parent.Cop, new DriveToCulprit.Definition(parent), null, OnCompletion, OnFailure,
                    new InteractionPriority(InteractionPriorityLevel.High));
            }

            private void OnCompletion(Sim actor, float x) { Parent.SetState(new MakeArrest(Parent)); }
            private void OnFailure(Sim actor, float x) { Parent.Fail(); }
        }

        private class MakeArrest : ChildSituation<ChildSupportArrestSituation>
        {
            protected MakeArrest() { }
            public MakeArrest(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                Sim cop = parent.Cop;
                RequestWalkStyle(cop, Sim.WalkStyle.Run);
                ActiveTopic.AddToSim(cop, "Policeman Arrest Burglar", (SimDescription)null);
                cop.GreetSimOnLot(parent.SimToArrest.LotCurrent);
                parent.SimToArrest.InteractionQueue.CancelAllInteractions();
                SituationSocial.Definition i = new SituationSocial.Definition("Policeman Arrest Burglar", new string[0], null, false);
                InteractionInstance ii = ForceSituationSpecificInteraction(parent.SimToArrest, cop, i, null, ArrestFinished, ArrestFailure);
                if (ii == null) { parent.Fail(); return; }
                ii.CancellableByPlayer = false;
                ii.SetPriority(new InteractionPriority(InteractionPriorityLevel.RequiredNPCBehavior));
            }

            private void ArrestFinished(Sim actor, float x)
            {
                UnrequestWalkStyle(actor, Sim.WalkStyle.Run);
                ForceSituationSpecificInteraction(Parent.CopCar, Parent.Cop, CaughtSituation.GoToPoliceCar.Singleton, null, null, null);
                Parent.SetState(new GetCulpritInCar(Parent));
            }

            private void ArrestFailure(Sim actor, float x)
            {
                UnrequestWalkStyle(actor, Sim.WalkStyle.Run);
                Parent.Fail();
            }
        }

        private class GetCulpritInCar : ChildSituation<ChildSupportArrestSituation>
        {
            protected GetCulpritInCar() { }
            public GetCulpritInCar(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                parent.SimToArrest.InteractionQueue.CancelAllInteractions();
                ForceSituationSpecificInteraction(parent.CopCar, parent.SimToArrest, new GetInPoliceCar.Definition(parent), null, OnCompletion, OnFailure,
                    new InteractionPriority(InteractionPriorityLevel.High));
            }

            private void OnCompletion(Sim actor, float x)
            {
                if (Parent.SomeoneElseInCar()) Parent.SetState(new DriveToStation(Parent));
                else Parent.Fail();
            }
            private void OnFailure(Sim actor, float x) { Parent.Fail(); }
        }

        private class DriveToStation : ChildSituation<ChildSupportArrestSituation>
        {
            protected DriveToStation() { }
            public DriveToStation(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                ForceSituationSpecificInteraction(parent.SimToArrest, parent.Cop, new DriveCulpritToStation.Definition(parent), null, Done, Done,
                    new InteractionPriority(InteractionPriorityLevel.High));
            }

            // Chegando ou nao, o Sim sai do carro e vai para a cela (se o carro nao chegou, ele vai a pe).
            private void Done(Sim actor, float x) { if (!Parent.SituationExited) Parent.SetState(new ThrowInJail(Parent)); }
        }

        private class ThrowInJail : ChildSituation<ChildSupportArrestSituation>
        {
            private int mTries;

            protected ThrowInJail() { }
            public ThrowInJail(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                Sim sim = parent.SimToArrest;
                // 1) o Sim sai do carro primeiro (como o GoToCulpritsHome do jogo faz com GetOut(Target))
                parent.UnloadOthers();
                // 2) a espera dele (PoliceSituation.Wait) termina e a ida para a cela entra na frente
                sim.AddExitReason(ExitReason.CanceledByScript);
                InteractionInstance jail = parent.Station.GetGoToJailDefinition().CreateInstance(parent.Station, sim,
                    new InteractionPriority(InteractionPriorityLevel.High), false, false);
                sim.InteractionQueue.AddNext(jail);
                // 3) o policial desce e espera ao lado do carro
                try { if (parent.CopCar.Driver == parent.Cop) parent.CopCar.GetOut(parent.Cop); } catch (Exception) { }
                AlarmManager.Global.AddAlarm(5f, TimeUnit.Minutes, Check, "Economia: policial espera", AlarmType.NeverPersisted, null);
            }

            // 4) so vai embora quando o Sim esta dentro da delegacia e ninguem mais esta no carro (no maximo ~2 horas)
            private void Check()
            {
                try
                {
                    if (Parent.SituationExited) return;
                    Sim sim = Parent.SimToArrest;
                    bool inside = sim == null || sim.HasBeenDestroyed || sim.Posture is InRabbitHolePosture;
                    if (Parent.SomeoneElseInCar()) Parent.UnloadOthers();
                    if ((!inside || Parent.SomeoneElseInCar()) && ++mTries < 24)
                    {
                        AlarmManager.Global.AddAlarm(5f, TimeUnit.Minutes, Check, "Economia: policial espera", AlarmType.NeverPersisted, null);
                        return;
                    }
                    if (Parent.SomeoneElseInCar()) { Parent.CopLeavesWithoutCar(); return; }
                    Parent.SetState(new RideOff(Parent));
                }
                catch (Exception) { try { Parent.CopLeavesWithoutCar(); } catch (Exception) { } }
            }
        }

        private class RideOff : ChildSituation<ChildSupportArrestSituation>
        {
            protected RideOff() { }
            public RideOff(ChildSupportArrestSituation parent) : base(parent) { }

            public override void Init(ChildSupportArrestSituation parent)
            {
                parent.UnloadOthers();
                if (parent.SomeoneElseInCar() || parent.Cop == null || parent.CopCar == null) { parent.CopLeavesWithoutCar(); return; }
                InteractionInstance ii = ForceSituationSpecificInteraction(parent.Lot, parent.Cop, new DriveAwayInServiceCar.Definition(parent.CopCar), null, ExitSituation, ExitSituation);
                if (ii == null) { parent.CopLeavesWithoutCar(); return; }
                parent.CopCar = null; // o DriveAwayInServiceCar leva e destroi o carro (vazio)
            }

            private void ExitSituation(Sim actor, float x) { if (!Parent.SituationExited) Parent.Exit(); }
        }

        // ---------------- interacoes (copias das do CaughtSituation/SimArrestSituation, ligadas a esta situacao) ----------------

        public sealed class DriveToCulprit : Interaction<Sim, Sim>
        {
            [DoesntRequireTuning]
            public sealed class Definition : InteractionDefinition<Sim, Sim, DriveToCulprit>
            {
                public ChildSupportArrestSituation Situation;
                public Definition() { }
                public Definition(ChildSupportArrestSituation s) { Situation = s; }
                protected override string GetInteractionName(Sim a, Sim target, InteractionObjectPair interaction) { return "PickUpCulprit"; }
                protected override bool Test(Sim a, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return true; }
            }

            protected override bool Run()
            {
                ChildSupportArrestSituation s = (InteractionDefinition as Definition).Situation;
                if (s == null || s.CopCar == null || Target.LotCurrent == null) return false;
                if (!CarNpcManager.Singleton.DriveToLotInServiceCarWithinTime(s.CopCar, Actor, Target.LotCurrent, 10f, true)) return false;
                s.CopCar.GetOut(Actor);
                return true;
            }
        }

        public sealed class GetInPoliceCar : Interaction<Sim, IGameObject>
        {
            [DoesntRequireTuning]
            public sealed class Definition : InteractionDefinition<Sim, IGameObject, GetInPoliceCar>
            {
                public ChildSupportArrestSituation Situation;
                public Definition() { }
                public Definition(ChildSupportArrestSituation s) { Situation = s; }
                protected override string GetInteractionName(Sim a, IGameObject target, InteractionObjectPair interaction)
                {
                    return Localization.LocalizeString(a.IsFemale, "Gameplay/Objects/RabbitHoles/PoliceStation/GoToJail:InteractionName");
                }
                protected override bool Test(Sim a, IGameObject target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return true; }
            }

            public override void ConfigureInteraction() { base.CancellableByPlayer = false; }

            protected override bool Run()
            {
                ChildSupportArrestSituation s = (InteractionDefinition as Definition).Situation;
                if (s == null || s.CopCar == null) return false;
                Actor.PopCanePostureIfNecessary();
                if (!s.CopCar.RouteToAndGetIn(Actor, false)) return false;
                InteractionInstance wait = PoliceSituation.Wait.Singleton.CreateInstance(Actor, Actor, new InteractionPriority(InteractionPriorityLevel.High), false, false);
                Actor.InteractionQueue.PushAsContinuation(wait, true);
                return true;
            }
        }

        public sealed class DriveCulpritToStation : Interaction<Sim, Sim>
        {
            [DoesntRequireTuning]
            public sealed class Definition : InteractionDefinition<Sim, Sim, DriveCulpritToStation>
            {
                public ChildSupportArrestSituation Situation;
                public Definition() { }
                public Definition(ChildSupportArrestSituation s) { Situation = s; }
                protected override string GetInteractionName(Sim a, Sim target, InteractionObjectPair interaction) { return "DriveToJail"; }
                protected override bool Test(Sim a, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return true; }
            }

            protected override bool Run()
            {
                ChildSupportArrestSituation s = (InteractionDefinition as Definition).Situation;
                RabbitHole rh = s == null ? null : s.Station as RabbitHole;
                if (rh == null || s.CopCar == null || rh.RabbitHoleProxy == null) return false;
                if (!s.CopCar.RouteToAndGetIn(Actor, true)) return false;
                return CarNpcManager.Singleton.DriveToLotInCar(s.CopCar, Actor, rh.RabbitHoleProxy.LotCurrent, false);
            }
        }
    }
}
