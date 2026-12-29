using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>"Ensinar habilidade..." em qualquer Sim: o Sim ativo com habilidade nivel 5+ ensina o outro (ver Core/Mentoring.cs).</summary>
    public sealed class MentorInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, MentorInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T("Ensinar habilidade...");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled || actor.Household != Household.ActiveHousehold) return false;
                try { return Mentoring.CanTeach(actor, target); }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool Run()
        {
            try { Mentoring.Start(Actor, Target); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na mentoria: {0}", ex.Message)); }
            return true;
        }
    }
}
