using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Acoes de pagar da caixa de correio (Contas e impostos > Pagar ...): o Sim vai ate a caixa e faz a mesma
    /// animacao de "Pagar contas" do jogo (Mailbox.PayAllBills: estado "mailbox", "Pay Bills s1..s4"), e so
    /// entao o mod paga. Tuning de interacao no pacote (tools/build_package.py), como o de PayAllBills.
    /// </summary>
    public sealed class MailFinanceInteraction : Interaction<Sim, Mailbox>
    {
        public sealed class Definition : InteractionDefinition<Sim, Mailbox, MailFinanceInteraction>
        {
            public FinanceAction Action;

            public Definition() { }

            public Definition(FinanceAction action) { Action = action; }

            public override string[] GetPath(bool isFemale)
            {
                if (Action == null || Action.Path == null || Action.Path.Length == 0) return base.GetPath(isFemale);
                return Tr.T(Action.Path);
            }

            protected override string GetInteractionName(Sim actor, Mailbox target, InteractionObjectPair iop)
            {
                if (Action == null) return Ui.Title;
                try
                {
                    if (Action.Name != null) return Action.Name(actor);
                }
                catch (Exception) { }
                return Tr.T(Action.Label);
            }

            protected override bool Test(Sim actor, Mailbox target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || Action == null || actor == null) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                if (!Store.Settings.Enabled && !Action.EvenIfDisabled) return false;
                try { return Action.Visible == null || Action.Visible(actor); }
                catch (Exception) { return false; }
            }
        }

        private IGameObject mBillProp;

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || d.Action == null || Actor == null || Target == null) return false;
            MailboxDoor door = Target.GetDoorOfSim(Actor) ?? Target.GetAnyDoor();
            if (door == null || !Actor.RouteToSlotAndCheckInUse(Target, door.Slot) || Actor.HasExitReason(ExitReason.Canceled))
                return false;
            bool animated = false;
            try
            {
                StandardEntry();
                EnterStateMachine("mailbox", "Enter", "x", "mailbox");
                SetActor("wallMailboxes", Target);
                SetParameter("IsWallMailbox", Target.IsWallMailboxVariant);
                door.SetAnimParams(mCurrentStateMachine);
                SetParameter("IsFlagAlreadyUp", Target.FlagUp);
                mBillProp = GlobalFunctions.CreateObjectOutOfWorld("Bill", "Sims3.Gameplay.Core.Null", null);
                SetActor("bills", mBillProp);
                SetParameter("IsBillInHand", false);
                door.UnsetProductVersionForDoorAnim(mCurrentStateMachine);
                AnimateSim("Pay Bills s1");
                door.SetProductVersionForDoorAnim(mCurrentStateMachine);
                AnimateSim("Pay Bills s2");
                door.UnsetProductVersionForDoorAnim(mCurrentStateMachine);
                AnimateSim("Pay Bills s3");
                door.SetProductVersionForDoorAnim(mCurrentStateMachine);
                AnimateSim("Pay Bills s4");
                door.UnsetProductVersionForDoorAnim(mCurrentStateMachine);
                AnimateSim("Pay Bills");
                animated = true;
            }
            catch (Exception ex) { Log.Write("Correio (animação): " + ex.Message); }

            try { d.Action.Run(Actor); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro em '{0}': {1}", d.Action.Label, ex.Message)); }

            try
            {
                if (mBillProp != null) { mBillProp.Destroy(); mBillProp = null; }
                if (animated) AnimateSim("Exit");
                StandardExit();
            }
            catch (Exception ex) { Log.Write("Correio (saída): " + ex.Message); }
            return true;
        }

        public override void Cleanup()
        {
            if (mBillProp != null) { mBillProp.Destroy(); mBillProp = null; }
            base.Cleanup();
        }
    }
}
