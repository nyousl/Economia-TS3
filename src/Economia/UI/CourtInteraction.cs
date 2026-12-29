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
    /// Prefeitura: "BankruptSim > Entrar com ação de pensão". Quem cuida de um filho cujo pai/mae recusou (ou nao respondeu)
    /// a pensao entra na prefeitura (RabbitHoleInteraction, como "Mudar nome" do jogo), fica um tempo e sai com a pensao
    /// da justica decidida (ChildSupport.Judge). Mesmo horario do "Mudar nome" do jogo: 9h as 18h.
    /// </summary>
    public sealed class CourtInteraction : RabbitHole.RabbitHoleInteraction<Sim, CityHall>
    {
        public sealed class Definition : InteractionDefinition<Sim, CityHall, CourtInteraction>
        {
            protected override string GetInteractionName(Sim actor, CityHall target, InteractionObjectPair iop)
            {
                return Tr.T("Entrar com ação de pensão");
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
                    if (ChildSupport.CourtCases(actor.SimDescription).Count == 0) return false;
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

        public static readonly Definition Singleton = new Definition();

        protected override bool InRabbitHole()
        {
            bool ok = DoTimedLoop(120f);
            if (!ok) return false;
            try
            {
                string text = ChildSupport.Judge(Actor.SimDescription, Bank.Today);
                Ui.Notify(text.Length > 0 ? text : Tr.T("Não havia pensão recusada para levar à justiça."));
            }
            catch (Exception ex) { Log.Write("Justiça: " + ex.Message); }
            return true;
        }
    }
}
