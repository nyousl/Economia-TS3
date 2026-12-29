using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.RabbitHoles;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Prefeitura: "BankruptSim > Recorrer da pensão: baixar / aumentar". Quem paga ou quem cuida do filho entra na prefeitura
    /// (como "Entrar com ação de pensão"), fica um tempo e o juiz refaz a conta do valor (ChildSupport.Appeal).
    /// Uma vez a cada 7 dias por pensão; 9h às 18h, como o "Mudar nome" do jogo.
    /// </summary>
    public sealed class AppealInteraction : RabbitHole.RabbitHoleInteraction<Sim, CityHall>
    {
        public sealed class Definition : InteractionDefinition<Sim, CityHall, AppealInteraction>
        {
            public readonly bool Lower;
            public Definition() { }
            public Definition(bool lower) { Lower = lower; }

            protected override string GetInteractionName(Sim actor, CityHall target, InteractionObjectPair iop)
            {
                return Lower ? Tr.T("Recorrer da pensão: baixar o valor") : Tr.T("Recorrer da pensão: aumentar o valor");
            }

            public override string[] GetPath(bool isFemale)
            {
                return new string[] { Tr.T(Ui.Title) };
            }

            protected override bool Test(Sim actor, CityHall target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || actor.SimDescription == null) return false;
                if (!Store.Settings.Enabled || !Store.Settings.ChildSupportEnabled || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    if (ChildSupport.AppealCases(actor.SimDescription).Count == 0) return false;
                    if (!SimClock.IsTimeBetweenTimes(9f, 18f))
                    {
                        greyedOutTooltipCallback = delegate { return Tr.T("A prefeitura atende das 9h às 18h."); };
                        return false;
                    }
                    return true;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Lower = new Definition(true);
        public static readonly Definition Raise = new Definition(false);

        protected override bool InRabbitHole()
        {
            bool ok = DoTimedLoop(120f);
            if (!ok) return false;
            try
            {
                Definition d = InteractionDefinition as Definition;
                string text = ChildSupport.Appeal(Actor.SimDescription, d != null && d.Lower);
                Ui.Notify(text.Length > 0 ? text : Tr.T("Não havia pensão para recorrer."));
            }
            catch (Exception ex) { Log.Write("Recurso da pensão: " + ex.Message); }
            return true;
        }
    }
}
