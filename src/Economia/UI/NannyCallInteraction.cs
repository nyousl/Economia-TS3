using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>No telefone, em "Serviços...": contratar ou cancelar a babá recorrente (Core/Nanny.cs).</summary>
    public sealed class NannyCallInteraction : ImmediateInteraction<Sim, Phone>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Phone, NannyCallInteraction>
        {
            public override string[] GetPath(bool isFemale)
            {
                return new string[] { Localization.LocalizeString("Gameplay/Objects/Electronics/Phone:Services") + Localization.Ellipsis };
            }

            protected override string GetInteractionName(Sim actor, Phone target, InteractionObjectPair iop)
            {
                return Tr.T(Nanny.Hired(actor.Household) ? "Cancelar babá recorrente" : "Contratar babá recorrente");
            }

            protected override bool Test(Sim actor, Phone target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold || !actor.SimDescription.TeenOrAbove) return false;
                if (Nanny.Hired(actor.Household)) return true;
                return Babysitter.Instance != null && Nanny.HasLittleOne(actor.Household);
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool RunFromInventory() { return Run(); }

        protected override bool Run()
        {
            try
            {
                Household h = Actor.Household;
                if (Nanny.Hired(h)) Nanny.Cancel(h);
                else Nanny.Hire(h);
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro: {0}", ex.Message)); }
            return true;
        }
    }
}
