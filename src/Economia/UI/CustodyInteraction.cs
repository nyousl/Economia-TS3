using System;
using System.Collections.Generic;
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
    /// Prefeitura: "BankruptSim > Lutar pela guarda" e o nome do filho. O Sim entra no fórum, aparecem as escolhas (como as do emprego) e a
    /// sentença sai no fim (Custody).
    /// </summary>
    public sealed class CustodyInteraction : RabbitHole.RabbitHoleInteraction<Sim, CityHall>
    {
        public sealed class Definition : InteractionDefinition<Sim, CityHall, CustodyInteraction>
        {
            public ulong KidId;
            public Definition() { }
            public Definition(SimDescription kid) { KidId = kid.SimDescriptionId; }

            public SimDescription Kid { get { return KidId != 0 ? SimDescription.Find(KidId) : null; } }

            protected override string GetInteractionName(Sim actor, CityHall target, InteractionObjectPair iop)
            {
                SimDescription kid = Kid;
                return kid != null ? kid.FullName : "";
            }

            public override string[] GetPath(bool isFemale)
            {
                return new string[] { Tr.T(Ui.Title), Tr.T("Lutar pela guarda") };
            }

            protected override void AddInteractions(InteractionObjectPair iop, Sim actor, CityHall target, List<InteractionObjectPair> results)
            {
                try
                {
                    if (actor == null || actor.Household == null || actor.Household != Household.ActiveHousehold) return;
                    foreach (SimDescription kid in Custody.Kids(actor.SimDescription))
                        results.Add(new InteractionObjectPair(new Definition(kid), iop.Target));
                }
                catch (Exception ex) { Log.Write("Guarda (menu): " + ex.Message); }
            }

            protected override bool Test(Sim actor, CityHall target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || actor.SimDescription == null || Kid == null) return false;
                if (!Store.Settings.Enabled || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    string no = Custody.WhyNot(actor.SimDescription, Kid);
                    if (no == null && !SimClock.IsTimeBetweenTimes(9f, 18f)) no = Tr.T("A prefeitura atende das 9h às 18h.");
                    if (no == null) return true;
                    greyedOutTooltipCallback = delegate { return no; };
                    return false;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool BeforeRouting(Sim actor)
        {
            Definition d = InteractionDefinition as Definition;
            return d != null && d.Kid != null && Custody.Confirm(actor.SimDescription, d.Kid) && base.BeforeRouting(actor);
        }

        protected override bool InRabbitHole()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || d.Kid == null) return false;
            SimDescription me = Actor.SimDescription, kid = d.Kid;
            int good = 0, bad = 0;
            foreach (int q in Custody.Draw())
            {
                if (!DoTimedLoop(40f)) return false;
                if (good + bad == 0)
                {
                    string no = Custody.WhyNot(me, kid);
                    if (no != null) { Ui.Notify(no); return false; }
                    Custody.Begin(kid);
                }
                if (Custody.Ask(q, me, kid)) good++; else bad++;
            }
            try { Custody.Verdict(me, kid, good, bad); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro: {0}", ex.Message)); }
            return true;
        }
    }
}
