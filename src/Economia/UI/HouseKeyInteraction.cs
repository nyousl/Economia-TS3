using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>"Chave da casa": dar a chave para um Sim de outra casa ou pedir de volta.</summary>
    public sealed class HouseKeyInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, HouseKeyInteraction>
        {
            public bool Back;
            public Definition() { }
            public Definition(bool back) { Back = back; }

            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }

            public override string[] GetPath(bool isFemale) { return Tr.T(new string[] { "Chave da casa" }); }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Back ? "Pedir a chave de volta" : "Dar a chave da casa");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target || !Store.Settings.Enabled || TownKeys.Active) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold || actor.LotHome == null) return false;
                SimDescription a = actor.SimDescription, t = target.SimDescription;
                if (!a.TeenOrAbove || !t.IsHuman || !t.TeenOrAbove) return false;
                if (t.Household == null || t.Household == a.Household || t.Household.IsSpecialHousehold || t.LotHome == null) return false;
                try
                {
                    if (HouseKey.Has(t, a.Household) != Back) return false;
                    if (Back || HouseKey.CanGive(a, t)) return true;
                    greyedOutTooltipCallback = CreateTooltipCallback(Tr.T("Só para amigos, interesses românticos ou o pai/mãe dos filhos da casa."));
                    return false;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition GiveDef = new Definition(false);
        public static readonly Definition BackDef = new Definition(true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            // primeiro os dois conversam; a chave muda de mão quando a conversa termina
            SimDescription a = Actor.SimDescription, t = Target.SimDescription;
            bool back = d.Back, done = false;
            Sims3.Gameplay.Autonomy.Callback next = delegate (Sim s, float x)
            {
                if (done) return;
                done = true;
                Allowances.Later(delegate { Act(back, a, t); });
            };
            if (!Allowances.PushSocial(a, t, "Chat", next) && !done) { done = true; Act(back, a, t); }
            return true;
        }

        private static void Act(bool back, SimDescription a, SimDescription t)
        {
            try { if (back) HouseKey.TakeBack(a, t); else HouseKey.Give(a, t); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro no pedido: {0}", ex.Message)); }
        }
    }
}
