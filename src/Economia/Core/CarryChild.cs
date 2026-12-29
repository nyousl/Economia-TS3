using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.ActorSystems.Children;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Faço a viagem do bebê ou da criança pequena no cesto do jogo (BabyBasket) inteira dentro de uma ação só, porque o jogo
    /// faz o Sim largar o que tem na mão ENTRE ações (InteractionQueue: transição de postura e PutDownCarriedObjects).
    /// O alvo da ação é o próprio Sim que leva: o bebê é destruído e recriado, e se ele fosse o alvo a ação seria cancelada.
    /// Uso o caminho do GoHome do jogo (CreateRoute + Lot.PlanRouteIntoLot): perto vai a pé, longe vai de carro ou táxi, e
    /// GetInVehicleRouteAction já esconde o objeto da mão dentro do carro.
    /// Se a ação for interrompida com o cesto na mão, no Cleanup eu ponho o bebê na casa certa e apago o cesto.
    /// </summary>
    public sealed class CarryChildInteraction : Interaction<Sim, Sim>
    {
        /// <summary>TakeAway: o pai/mae leva para a casa dele. Fetch: o Sim da casa busca e volta. Deliver: o pai/mae traz de volta.</summary>
        public const int TakeAway = 0, Fetch = 1, Deliver = 2;

        [DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, CarryChildInteraction>
        {
            public int StayId;
            public int Mode;
            public ulong KidId;
            public Definition() { }
            public Definition(int id, int mode, ulong kid) { StayId = id; Mode = mode; KidId = kid; }
            protected override string GetInteractionName(Sim a, Sim target, InteractionObjectPair interaction)
            {
                SimDescription sd = SimDescription.Find(KidId);
                return Tr.F(Mode == TakeAway ? "Buscar {0}" : "Trazer {0} para casa", sd != null ? sd.FirstName : "");
            }
            protected override bool Test(Sim a, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return !isAutonomous; }
        }

        private BabyBasket mBasket;
        private Lot mDest;
        private int mBackId;
        private bool mHanding;   // devolvendo o bebe agora (Handover)
        private bool mHanded;    // bebe ja devolvido

        internal static InteractionInstance Create(Sim actor, int stayId, int mode, SimDescription kid)
        {
            return new Definition(stayId, mode, kid.SimDescriptionId).CreateInstance(actor, actor, new InteractionPriority(InteractionPriorityLevel.High), false, false);
        }

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            ChildStayRecord r = d != null ? ChildStay.ById(d.StayId) : null;
            SimDescription sd = r != null ? SimDescription.Find(r.ChildId) : null;
            Sim kid = sd != null ? sd.CreatedSim : null;
            if (kid == null || Actor.LotHome == null) return false;
            Household home = Bank.FindHousehold(r.HomeHouseholdId);
            mDest = d.Mode == Deliver ? (home != null ? home.LotHome : null) : Actor.LotHome;
            if (mDest == null) return false;
            ulong destHousehold = d.Mode == Deliver ? r.HomeHouseholdId : Actor.Household.HouseholdId;

            // 1. ate o bebe
            if (kid.LotCurrent != null && !kid.LotCurrent.IsWorldLot && !GoTo(kid.LotCurrent)) return false;   // ChildStay.Watch resolve depois
            Actor.RouteToObjectRadius(kid, 1.2f);
            Actor.ClearExitReasons();

            // 2. troca de familia (na volta, so quando chegar) e bebe no cesto
            if (d.Mode == TakeAway && !ChildStay.SwapGoing(d.StayId)) return false;
            if (d.Mode == Fetch && !ChildStay.SwapBackOnly(d.StayId)) return false;
            if (d.Mode == Deliver) mBackId = d.StayId;
            InTransit(sd, destHousehold);
            mBasket = PutInBasket(Actor, sd);
            if (mBasket == null)
            {
                Ui.Notify(Tr.T("Não deu para levar o bebê no cesto; ele foi direto para casa."));
                Arrive(sd, mDest);
                GoTo(mDest);
                Leave();
                return true;
            }

            // 3. ate a casa, com o cesto na mao. Na volta (Deliver), o bebe e devolvido assim que ele pisa no lote (OnLotChanged)
            bool arrived;
            if (d.Mode == Deliver)
            {
                mKid = sd;
                Sim.OnLotChangedEvent += OnLotChanged;
                try { arrived = GoTo(mDest); }
                finally { Sim.OnLotChangedEvent -= OnLotChanged; }
                for (int i = 0; i < 20 && mHanding; i++) Simulator.Sleep(5u);
            }
            else arrived = GoTo(mDest);

            // 4. cesto no chao, bebe fora do cesto, cesto apagado
            if (arrived && Actor.CarryStateMachine != null && Actor.GetObjectInRightHand() == mBasket) CarrySystem.PutDownOnFloor(Actor);
            if (Actor.CarryStateMachine != null) CarrySystem.ExitCarry(Actor);   // nao deu para por no chao: solta (antes de apagar)
            Free(mBasket, mDest);
            mBasket.Destroy();
            mBasket = null;   // so agora: ate aqui, se algo falhar, o Cleanup resolve
            if (!mHanded)
            {
                Arrive(sd, mDest);
                Sim there = sd.CreatedSim;
                if (d.Mode == Deliver || (there != null && there.LotCurrent != mDest)) PutInside(sd, mDest);
            }

            // 5. alguem pega o bebe no colo; quem veio de fora vai embora
            Sim baby = sd.CreatedSim;
            Sim taker = d.Mode == Deliver ? Nearest(mDest, baby) : (arrived ? Actor : null);
            if (baby != null && taker != null)
            {
                InteractionInstance take = TakeChild.Singleton.CreateInstance(baby, taker, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
                if (take != null)
                {
                    if (taker == Actor) Actor.InteractionQueue.PushAsContinuation(take, true);
                    else taker.InteractionQueue.Add(take);
                }
            }
            Leave();
            return true;
        }

        private SimDescription mKid;

        /// <summary>
        /// Uso o aviso do jogo de que um Sim mudou de lote: assim que quem traz o bebê pisa no lote, devolvo o bebê à família,
        /// já dentro de casa, e paro a caminhada ali. Se ele vier de carro, não corto o caminho, para ele terminar de estacionar.
        /// </summary>
        private void OnLotChanged(Sim sim, Lot oldLot, Lot newLot)
        {
            if (sim != Actor || newLot != mDest || mHanding || mHanded || mBasket == null) return;
            mHanding = true;
            ChildStay.Later(Handover);   // fora do aviso do jogo
            if (!(Actor.Posture is Sims3.Gameplay.Objects.Vehicles.SittingInVehicle)) Actor.AddExitReason(ExitReason.StageComplete);
        }

        private void Handover()
        {
            try
            {
                if (mBasket == null) return;   // a acao acabou antes
                Free(mBasket, mDest);
                Arrive(mKid, mDest);
                PutInside(mKid, mDest);
                mHanded = true;
            }
            finally { mHanding = false; }
        }

        /// <summary>
        /// Dentro de casa, perto da porta (funcao do proprio jogo). Necessario porque SimDescription.Instantiate(lote) cria o
        /// Sim na CALCADA, fora da tela, a ate 200 m (Service.GetPositionInRandomLot). O bebe ja tem que ser da familia da casa.
        /// </summary>
        internal static void PutInside(SimDescription sd, Lot home)
        {
            Sim baby = sd.CreatedSim;
            if (baby != null && !baby.HasBeenDestroyed && baby.LotHome == home) baby.AttemptToPutInSafeLocation(true);
        }

        /// <summary>Interrompido (reset, cancelado) com o cesto na mao: o bebe vai para a casa certa e o cesto some.</summary>
        public override void Cleanup()
        {
            Sim.OnLotChangedEvent -= OnLotChanged;
            BabyBasket basket = mBasket;
            mBasket = null;
            if (basket != null)
            {
                Lot dest = mDest;
                int backId = mBackId;
                mBackId = 0;
                ChildStay.Later(delegate
                {
                    Free(basket, dest);
                    if (!basket.HasBeenDestroyed) basket.Destroy();
                    if (backId != 0) ChildStay.Back(backId, null);
                });
            }
            base.Cleanup();
        }

        /// <summary>Vai para dentro do lote pelo caminho do GoHome do jogo; tenta de novo se for interrompido.</summary>
        private bool GoTo(Lot lot)
        {
            if (lot != Actor.LotHome) Actor.GreetSimOnLot(lot);
            for (int i = 0; i < 4 && Actor.LotCurrent != lot; i++)
            {
                Actor.ClearExitReasons();
                Route route = Actor.CreateRoute();
                route.DoRouteFail = false;
                route.ExitReasonsInterrupt = mKid != null ? (int)ExitReason.StageComplete : 0;   // so o OnLotChanged para a caminhada
                lot.PlanRouteIntoLot(route, true, Actor);
                if (route.PlanResult.Succeeded()) Actor.DoRoute(route);
                if (Actor.LotCurrent != lot) Simulator.Sleep(30u);
            }
            Actor.ClearExitReasons();
            return Actor.LotCurrent == lot;
        }

        /// <summary>Na volta a troca de familia so acontece aqui; e garante que o bebe exista na casa certa.</summary>
        private void Arrive(SimDescription sd, Lot dest)
        {
            if (mBackId != 0)
            {
                int id = mBackId;
                mBackId = 0;
                ChildStay.Back(id, null);
            }
            Sim baby = sd.CreatedSim;
            if (baby != null && baby.LotCurrent != dest) { baby.Destroy(); baby = null; }
            if (baby == null) sd.Instantiate(dest);
        }

        private void Leave()
        {
            if (Actor.LotCurrent == Actor.LotHome || Actor.IsSelectable) return;
            Sim.MakeSimGoHome(Actor, false, new InteractionPriority(InteractionPriorityLevel.High));
            ChildStay.WatchLeaving(Actor);
        }

        private static Sim Nearest(Lot lot, Sim baby)
        {
            Sim taker = null;
            float best = float.MaxValue;
            if (baby == null) return null;
            foreach (Sim s in lot.GetSims())
            {
                if (s == null || !s.IsHuman || s.Household != baby.Household || !s.SimDescription.TeenOrAbove || s.IsSleeping) continue;
                float dd = (s.Position - baby.Position).LengthSqr();
                if (dd < best) { best = dd; taker = s; }
            }
            return taker;
        }

        // ---------------- cesto ----------------

        /// <summary>O bebe "some" no cesto e o cesto aparece na mao (Pregnancy.HaveBabyHospital). Chamar so de dentro do Run.</summary>
        private static BabyBasket PutInBasket(Sim actor, SimDescription sd)
        {
            BabyBasket basket = null;
            try
            {
                Sim old = sd.CreatedSim;
                if (old != null) old.Destroy();
                Sim b = sd.Instantiate(Vector3.OutOfWorld);
                if (b == null) return null;
                basket = GlobalFunctions.CreateObject("BabyBasket", Vector3.OutOfWorld, 0, Vector3.UnitZ) as BabyBasket;
                if (basket == null) return null;
                List<Sim> list = new List<Sim>();
                list.Add(b);
                basket.AddBabiesToBasket(list);
                CarrySystem.EnterWhileHolding(actor, basket);
                CarrySystem.VerifyAnimationParent(basket, actor);
                if (actor.GetObjectInRightHand() == basket) return basket;
            }
            catch (ResetException) { throw; }
            catch (Exception ex) { Log.Write("Cesto do bebê (pôr): " + ex.Message); }
            if (basket != null) { Free(basket, null); basket.Destroy(); }
            return null;
        }

        /// <summary>Tira os bebes do cesto (Pregnancy.RemoveBabyFromBasket); se o cesto nao esta em dest, o bebe aparece la.</summary>
        private static void Free(BabyBasket basket, Lot dest)
        {
            if (basket == null || basket.BabiesInBasket == null) return;
            foreach (Sim b in basket.BabiesInBasket.ToArray())
            {
                if (b == null || b.HasBeenDestroyed) continue;
                SimDescription sd = b.SimDescription;
                bool raised = basket.Parent != null;   // na mao de alguem ou em cima de um movel
                Pregnancy.RemoveBabyFromBasket(basket, b);
                if (dest != null && (raised || b.LotCurrent != dest)) { b.Destroy(); sd.Instantiate(dest); }
            }
        }

        // ---------------- vigia ----------------

        private static readonly Dictionary<ulong, ulong> sTransitDest = new Dictionary<ulong, ulong>();
        private static readonly Dictionary<ulong, float> sTransitStart = new Dictionary<ulong, float>();
        private static readonly Dictionary<ObjectGuid, float> sLooseBaskets = new Dictionary<ObjectGuid, float>();

        private static float Now() { return Bank.Today * 24f + SimClock.HoursPassedOfDay; }

        private static void InTransit(SimDescription sd, ulong destHouseholdId)
        {
            sTransitDest[sd.SimDescriptionId] = destHouseholdId;
            sTransitStart[sd.SimDescriptionId] = Now();
        }

        /// <summary>
        /// Confiro a cada 15 min (ChildStay.Watch). Se o cesto ficou largado (no chão ou em cima de um móvel) por 30 min, ponho o
        /// bebê na casa da família dele e apago o cesto. Se o bebê ficou 4 h no cesto, ou sumiu com quem levava, ponho ele em casa.
        /// </summary>
        internal static void WatchTransit()
        {
            List<ObjectGuid> seen = new List<ObjectGuid>();
            foreach (BabyBasket basket in Sims3.Gameplay.Queries.GetObjects<BabyBasket>())
            {
                try
                {
                    if (basket == null || basket.HasBeenDestroyed || basket.Parent is Sim) continue;
                    seen.Add(basket.ObjectId);
                    float first;
                    if (!sLooseBaskets.TryGetValue(basket.ObjectId, out first)) { sLooseBaskets[basket.ObjectId] = Now(); continue; }
                    if (Now() - first < 0.5f) continue;
                    Lot home = null;
                    if (basket.BabiesInBasket != null)
                        foreach (Sim b in basket.BabiesInBasket)
                            if (b != null && !b.HasBeenDestroyed && b.LotHome != null) home = b.LotHome;
                    List<Sim> babies = basket.BabiesInBasket != null ? new List<Sim>(basket.BabiesInBasket) : new List<Sim>();
                    List<SimDescription> kids = new List<SimDescription>();
                    foreach (Sim b in babies) if (b != null && !b.HasBeenDestroyed) kids.Add(b.SimDescription);
                    Free(basket, home);
                    basket.Destroy();
                    if (home != null) foreach (SimDescription k in kids) PutInside(k, home);
                }
                catch (Exception ex) { Log.Write("Cesto largado: " + ex.Message); }
            }
            foreach (ObjectGuid g in new List<ObjectGuid>(sLooseBaskets.Keys)) if (!seen.Contains(g)) sLooseBaskets.Remove(g);

            foreach (ulong id in new List<ulong>(sTransitDest.Keys))
            {
                try
                {
                    SimDescription sd = SimDescription.Find(id);
                    Sim kid = sd != null ? sd.CreatedSim : null;
                    BabyBasket basket = kid != null ? kid.Parent as BabyBasket : null;
                    if (sd != null && !sd.IsDead && (kid == null || basket != null) && Now() - sTransitStart[id] < 4f) continue;
                    Household h = Bank.FindHousehold(sTransitDest[id]);
                    sTransitDest.Remove(id);
                    sTransitStart.Remove(id);
                    if (sd == null || sd.IsDead || h == null || h.LotHome == null) continue;
                    if (basket != null) { Free(basket, h.LotHome); basket.Destroy(); }
                    else if (kid == null) sd.Instantiate(h.LotHome);
                    if (basket != null || kid == null) PutInside(sd, h.LotHome);
                }
                catch (Exception ex) { Log.Write("Cesto do bebê (vigia): " + ex.Message); sTransitDest.Remove(id); sTransitStart.Remove(id); }
            }
        }
    }
}
