using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Faço o táxi que leva o filho para a casa dos avós, com base no FreeVacationPickupSituation do jogo: o táxi chega, o filho
    /// entra (GetInCar) e o táxi vai embora. No fim, ChildStay.Gone guarda o inventário e tira o Sim do mundo, e o carro é
    /// destruído. Se algo falhar, ChildStay.Hourly manda o filho assim mesmo depois de 3 horas.
    public class GrandparentsTaxiSituation : RootSituation
    {
        public Sim Kid;
        public int StayId;
        public CarNpcWithNpcDriver Car;
        public bool Boarded;
        private static readonly List<int> sBusy = new List<int>();

        private GrandparentsTaxiSituation() { }

        private GrandparentsTaxiSituation(Lot lot, Sim kid, int stayId) : base(lot)
        {
            Kid = kid;
            StayId = stayId;
            kid.AssignRole(this);
            sBusy.Add(stayId);
            SetState(new CreateCarAndRoute(this));
        }

        public static bool Busy(int stayId) { return sBusy.Contains(stayId); }

        public static bool Start(Sim kid, int stayId)
        {
            try
            {
                if (kid == null || kid.LotHome == null) return false;
                new GrandparentsTaxiSituation(kid.LotHome, kid, stayId);
                return true;
            }
            catch (Exception ex) { Log.Write("Táxi dos avós: " + ex.Message); sBusy.Remove(stayId); return false; }
        }

        private class CreateCarAndRoute : ChildSituation<GrandparentsTaxiSituation>
        {
            protected CreateCarAndRoute() { }
            public CreateCarAndRoute(GrandparentsTaxiSituation parent) : base(parent) { }

            public override void Init(GrandparentsTaxiSituation parent)
            {
                CarNpcWithNpcDriver car = CarNpcManager.Singleton.CreateNpcCarWithDriver(CarNpcManager.NpcCars.Taxi);
                if (car == null) { Exit(); return; }
                Parent.Car = car;
                Sim driver = car.Driver;
                driver.AssignRole(parent);
                ForceSituationSpecificInteraction(driver, driver, new Pickup.Definition(Parent), null, Done, Done, new InteractionPriority(InteractionPriorityLevel.High));
            }

            private void Done(Sim actor, float x) { Exit(); }
        }

        public sealed class Pickup : Interaction<Sim, IGameObject>
        {
            [DoesntRequireTuning]
            public sealed class Definition : InteractionDefinition<Sim, IGameObject, Pickup>
            {
                public GrandparentsTaxiSituation Situation;
                public Definition() { }
                public Definition(GrandparentsTaxiSituation s) { Situation = s; }
                protected override string GetInteractionName(Sim a, IGameObject target, InteractionObjectPair interaction) { return Tr.T("Buscar para a casa dos avós"); }
                protected override bool Test(Sim a, IGameObject target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return true; }
            }

            private GrandparentsTaxiSituation mSit;

            protected override bool Run()
            {
                mSit = (InteractionDefinition as Definition).Situation;
                CarNpcWithNpcDriver car = mSit.Car;
                if (car == null || mSit.Kid == null || mSit.Kid.HasBeenDestroyed) return false;
                if (!CarNpcManager.Singleton.DriveToLotInServiceCarWithinTime(car, car.Driver, mSit.Lot, 10f, true)) return false;
                InteractionInstance get = new GetInCar.Definition(mSit).CreateInstance(mSit.Kid, mSit.Kid, new InteractionPriority(InteractionPriorityLevel.MaxDeath), false, false);
                if (!mSit.Kid.InteractionQueue.Add(get)) return false;
                bool ok = DoLoop(ExitReason.Default, Loop, mCurrentStateMachine, 60f);
                if (ok && mSit.Boarded)
                {
                    Actor.ClearExitReasons();
                    CarNpcManager.Singleton.DriveAwayInNpcCar(car, car.Driver, Actor.LotHome);
                }
                return ok;
            }

            private void Loop(StateMachineClient smc, LoopData ld)
            {
                if (mSit.Boarded || ld.mLifeTime > 120f) Actor.AddExitReason(ExitReason.Finished);
            }
        }

        public sealed class GetInCar : Interaction<Sim, IGameObject>
        {
            [DoesntRequireTuning]
            public sealed class Definition : InteractionDefinition<Sim, IGameObject, GetInCar>
            {
                public GrandparentsTaxiSituation Situation;
                public Definition() { }
                public Definition(GrandparentsTaxiSituation s) { Situation = s; }
                protected override string GetInteractionName(Sim a, IGameObject target, InteractionObjectPair interaction) { return Tr.T("Ir para a casa dos avós"); }
                protected override bool Test(Sim a, IGameObject target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return true; }
            }

            public static readonly InteractionDefinition Singleton = new Definition();

            protected override bool Run()
            {
                GrandparentsTaxiSituation s = (InteractionDefinition as Definition).Situation;
                CarNpcWithNpcDriver car = s.Car;
                if (car == null) return false;
                if (!car.RouteToAndGetIn(Actor, false)) car.PutInPassenger(Actor);
                s.Boarded = true;
                InteractionInstance wait = PoliceSituation.Wait.Singleton.CreateInstance(Actor, Actor, new InteractionPriority(InteractionPriorityLevel.MaxDeath), false, false);
                return Actor.InteractionQueue.PushAsContinuation(wait, true);
            }
        }

        protected override void OnParticipantDeleted(Sim participant)
        {
            if (Car == null || participant == Car.Driver) Exit();
        }

        public override void Dispose()
        {
            try
            {
                sBusy.Remove(StayId);
                ChildStayRecord r = ChildStay.ById(StayId);
                if (Kid != null && !Kid.HasBeenDestroyed)
                {
                    Kid.InteractionQueue.CancelAllInteractionsByType(GetInCar.Singleton);
                    if (Car != null)
                    {
                        foreach (Sim p in Car.Passengers) if (p == Kid) Car.GetOut(Kid);
                    }
                    Kid.UnParent();
                    Kid.InteractionQueue.CancelAllInteractionsByType(PoliceSituation.Wait.Singleton);
                    ChildStay.Gone(r, Kid);   // com ou sem taxi, o filho vai (Kid some do mundo)
                }
                if (Car != null) { Car.Destroy(); Car = null; }
            }
            catch (Exception ex) { Log.Write("Táxi dos avós (fim): " + ex.Message); }
            base.Dispose();
        }
    }
}
