using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Buscar o filho: vai ate o lote dele (GoToLot do jogo), entra ja recebido e, com bebe ou crianca pequena, passa para a
    /// CarryChildInteraction (cesto). Crianca e adolescente: troca de familia e vai para casa sozinho (ChildStay.PickUp / Back).
    /// </summary>
    public sealed class FetchChildInteraction : Interaction<Sim, Sim>
    {
        [DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, FetchChildInteraction>
        {
            public int StayId;
            public bool Back;
            public Definition() { }
            public Definition(int id, bool back) { StayId = id; Back = back; }
            protected override string GetInteractionName(Sim a, Sim target, InteractionObjectPair interaction)
            {
                return Tr.F(Back ? "Trazer {0} para casa" : "Buscar {0}", target.SimDescription.FirstName);
            }
            protected override bool Test(Sim a, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback) { return !isAutonomous; }
        }

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || ChildStay.ById(d.StayId) == null || Target == null || Target.HasBeenDestroyed) return false;
            int id = d.StayId;
            bool back = d.Back;
            try
            {
                Lot lot = Target.LotCurrent;
                if (lot != null && Actor.LotCurrent != lot)
                {
                    InteractionInstance go = GoToLot.Singleton.CreateInstance(lot, Actor, GetPriority(), false, true);
                    // vai ate o lote e depois volta a esta mesma acao
                    if (go != null && Actor.InteractionQueue.PushAsContinuation(go, true))
                    {
                        Actor.InteractionQueue.PushAsContinuation(new Definition(id, back).CreateInstance(Target, Actor, GetPriority(), false, true), true);
                        return true;
                    }
                }
                if (lot != null) Actor.GreetSimOnLot(lot);
                if (Target.SimDescription.ToddlerOrBelow)
                {
                    // Levo o bebê ou a criança pequena no cesto, com a viagem inteira em uma ação só (CarryChildInteraction).
                    InteractionInstance trip = CarryChildInteraction.Create(Actor, id, back ? CarryChildInteraction.Fetch : CarryChildInteraction.TakeAway, Target.SimDescription);
                    if (trip != null && Actor.InteractionQueue.PushAsContinuation(trip, true)) return true;
                }
            }
            catch (Exception ex) { Log.Write("Buscar filho: " + ex.Message); }
            Done(id, back, Actor);
            return true;
        }

        private static void Done(int id, bool back, Sim carrier)
        {
            ChildStay.Later(delegate { if (back) ChildStay.Back(id, carrier); else ChildStay.PickUp(id, carrier); });
        }
    }
}
