using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>"Pedir algo": consertar os objetos quebrados da casa, ou o filho implorar para os pais voltarem.</summary>
    public sealed class HelpInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, HelpInteraction>
        {
            public bool Beg;
            public Definition() { }
            public Definition(bool beg) { Beg = beg; }

            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }

            public override string[] GetPath(bool isFemale) { return Tr.T(new string[] { "Pedir algo" }); }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Beg ? "Implorar para vocês voltarem" : "Consertar objetos quebrados");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    if (!Beg) return HomeHelp.CanAskRepair(actor, target);
                    if (ParentsBack.Other(actor.SimDescription, target.SimDescription) == null) return false;
                    int wait = ParentsBack.Wait(actor.SimDescription);
                    if (wait == 0) return true;
                    greyedOutTooltipCallback = CreateTooltipCallback(Tr.F("Já implorou há pouco tempo. Tente de novo em {0} dias.", wait));
                    return false;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition RepairDef = new Definition(false);
        public static readonly Definition BegDef = new Definition(true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            // primeiro os dois conversam; a resposta sai quando a conversa termina
            SimDescription a = Actor.SimDescription, t = Target.SimDescription;
            bool beg = d.Beg, done = false;
            Sims3.Gameplay.Autonomy.Callback next = delegate (Sim s, float x)
            {
                if (done) return;
                done = true;
                Allowances.Later(delegate { Act(beg, a, t); });
            };
            if (!Allowances.PushSocial(a, t, "Chat", next) && !done) { done = true; Act(beg, a, t); }
            return true;
        }

        private static void Act(bool beg, SimDescription a, SimDescription t)
        {
            try { if (beg) ParentsBack.Beg(a, t); else HomeHelp.AskRepair(a, t); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro no pedido: {0}", ex.Message)); }
        }
    }

    /// <summary>
    /// No telefone, dentro de "Ligar para Sim...": "Pedir ajuda em casa". Escolho o pai/mãe dos filhos ou o namorado que mora
    /// fora, o Sim liga e a resposta vem quando a ligação termina (HomeHelp.Call).
    /// </summary>
    public sealed class HelpCallInteraction : ImmediateInteraction<Sim, Phone>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Phone, HelpCallInteraction>
        {
            public override string[] GetPath(bool isFemale)
            {
                return new string[] { Localization.LocalizeString("Gameplay/Objects/Electronics/Phone/Call:CallSim") };
            }

            protected override string GetInteractionName(Sim actor, Phone target, InteractionObjectPair iop)
            {
                return Tr.T("Pedir ajuda em casa");
            }

            protected override bool Test(Sim actor, Phone target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try { return HomeHelp.Helpers(actor.SimDescription).Count > 0; }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool RunFromInventory() { return Run(); }

        protected override bool Run()
        {
            try
            {
                Sim s = Actor;
                SimDescription me = s.SimDescription;
                List<SimDescription> ps = HomeHelp.Helpers(me);
                if (ps.Count == 0) return false;
                int i = 0;
                if (ps.Count > 1)
                {
                    List<string> names = new List<string>();
                    foreach (SimDescription p in ps) names.Add(p.FullName);
                    i = Ui.Pick(Tr.T("Pedir ajuda em casa"), names, null, Tr.T("Ligar"), Tr.T("Cancelar"));
                    if (i < 0) return false;
                }
                SimDescription who = ps[i];
                Social.CallThen(s, Target, who, delegate { HomeHelp.Call(me, who); });
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro: {0}", ex.Message)); }
            return true;
        }
    }
}
