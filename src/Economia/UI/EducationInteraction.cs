using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>Menu "Educação" no Sim dependente: Repreender, Mandar limpar a casa, Mandar fazer a lição de casa.</summary>
    public sealed class EducationInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, EducationInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public int Mode;

            public Definition() { }

            public Definition(int mode) { Mode = mode; }

            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Educação" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                switch (Mode)
                {
                    case Education.Scold: return Tr.T("Repreender");
                    case Education.Clean: return Tr.T("Mandar limpar a casa");
                    case Education.TimeOut: return Tr.T("Cantinho do castigo");
                    case Education.Ground: return Tr.T("Ficar de molho");
                    case Education.Ban: return Tr.T("Banir objeto");
                    default: return Tr.T("Mandar fazer a lição de casa");
                }
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null) return false;
                if (!Store.Settings.Enabled || Store.Settings.EducationOff) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    if (!Education.IsAuthority(actor.SimDescription, target.SimDescription)) return false;
                    if (Mode == Education.Homework) return target.SimDescription.Child || target.SimDescription.Teen;
                    if (Mode == Education.Ban) return Education.ManagerOf(target) != null;
                    return true;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition ScoldDef = new Definition(Education.Scold);
        public static readonly Definition CleanDef = new Definition(Education.Clean);
        public static readonly Definition HomeworkDef = new Definition(Education.Homework);
        public static readonly Definition TimeOutDef = new Definition(Education.TimeOut);
        public static readonly Definition GroundDef = new Definition(Education.Ground);
        public static readonly Definition BanDef = new Definition(Education.Ban);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            try { Education.Run(d.Mode, Actor.SimDescription, Target.SimDescription); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na educação: {0}", ex.Message)); }
            return true;
        }
    }

    /// <summary>No futuro cuidador: o dependente clica nele e escolhe "Escolher como cuidador" (ou remove).</summary>
    public sealed class GuardianInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, GuardianInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public bool Remove;

            public Definition() { }

            public Definition(bool remove) { Remove = remove; }

            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Educação" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Remove ? "Deixar de ser meu cuidador" : "Escolher como cuidador");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled || Store.Settings.EducationOff) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold || actor.Household != target.Household) return false;
                try
                {
                    SimDescription dep = actor.SimDescription, g = target.SimDescription;
                    if (!Education.CanChooseGuardian(dep)) return false;
                    if (g.IsDead || !g.YoungAdultOrAbove || Education.Dependent(g)) return false;
                    GuardianRecord cur = Education.GuardianOf(dep);
                    bool isCurrent = cur != null && cur.GuardianId == g.SimDescriptionId;
                    return Remove ? isCurrent : !isCurrent;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition ChooseDef = new Definition(false);
        public static readonly Definition RemoveDef = new Definition(true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            try
            {
                if (d.Remove) Education.ClearGuardian(Actor.SimDescription);
                else Education.SetGuardian(Actor.SimDescription, Target.SimDescription);
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro no cuidador: {0}", ex.Message)); }
            return true;
        }
    }
}
