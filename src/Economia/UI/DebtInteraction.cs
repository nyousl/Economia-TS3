using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>Interacoes sociais de dinheiro entre Sims, no submenu "Pedir algo": Cobrar, Emprestar e Pedir emprestado.</summary>
    public sealed class DebtInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, DebtInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public int Mode; // 0 cobrar, 1 emprestar, 2 pedir emprestado, 3 pedir pensao dos filhos

            public Definition() { }

            public Definition(int mode) { Mode = mode; }

            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Pedir algo" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Mode == 0 ? "Cobrar dinheiro" : Mode == 1 ? "Emprestar dinheiro" : Mode == 2 ? "Pedir dinheiro emprestado" : "Pedir pensão dos filhos");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                if (Mode == 3)
                {
                    try
                    {
                        if (ChildSupport.KidsToAsk(actor.SimDescription, target.SimDescription).Count > 0) return true;
                        string why = ChildSupport.WhyNot(actor.SimDescription, target.SimDescription);
                        if (why != null) greyedOutTooltipCallback = InteractionInstance.CreateTooltipCallback(why);
                        return false;
                    }
                    catch (Exception) { return false; }
                }
                if (Store.Settings.DebtsOff) return false;
                return actor.SimDescription.ChildOrAbove && target.SimDescription.ChildOrAbove;
            }
        }

        public static readonly Definition ChargeDef = new Definition(0);
        public static readonly Definition LendDef = new Definition(1);
        public static readonly Definition BorrowDef = new Definition(2);
        public static readonly Definition ChildSupportDef = new Definition(3);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            // Primeiro os dois conversam (social "Chat" do jogo, com animacao); quando a conversa termina abre o pedido.
            SimDescription a = Actor.SimDescription, t = Target.SimDescription;
            int mode = d.Mode;
            bool done = false;
            Sims3.Gameplay.Autonomy.Callback next = delegate (Sim s, float x)
            {
                if (done) return;
                done = true;
                Allowances.Later(delegate { Act(mode, a, t); });
            };
            if (!Allowances.PushSocial(a, t, "Chat", next)) { if (!done) { done = true; Act(mode, a, t); } }
            return true;
        }

        private static void Act(int mode, SimDescription a, SimDescription t)
        {
            try
            {
                if (mode == 0) Debts.Charge(a, t);
                else if (mode == 1) Debts.Lend(a, t);
                else if (mode == 3) Ui.Notify(ChildSupport.Ask(a, t, Bank.Today), Note.Alimony);
                else Debts.Borrow(a, t);
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na dívida: {0}", ex.Message)); }
        }
    }
}
