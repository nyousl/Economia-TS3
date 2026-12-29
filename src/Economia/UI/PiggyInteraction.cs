using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.Objects.Beds;
using Sims3.Gameplay.Objects.ShelvesStorage;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Onde fica o cofrinho de cada Sim: o da criança, embaixo da cama que é dela; do adolescente em diante, no guarda-roupa
    /// que ele escolheu. Só o dono abre.
    /// </summary>
    public static class Piggy
    {
        /// <summary>O Sim é da família jogada, está na casa dele e o cofrinho é nosso (nenhum outro mod assumiu).</summary>
        internal static bool Can(Sim s, GameObject o)
        {
            return s != null && o != null && Store.Settings.Enabled && !BillsApi.SavingsTaken && s.Household != null
                && s.Household == Household.ActiveHousehold && s.LotHome != null && o.LotCurrent == s.LotHome;
        }

        internal static int Saved(Sim s)
        {
            SimAccount a = Bank.Account(s.SimDescription, false);
            return a != null ? a.Savings : 0;
        }

        internal static bool IsPlace(Sim s, GameObject o)
        {
            SimAccount a = Bank.Account(s.SimDescription, false);
            return a != null && a.PiggyPlace != 0 && a.PiggyPlace == o.ObjectId.Value;
        }

        internal static string OpenName(Sim s) { return Tr.F("Abrir o cofrinho ({0})", Bank.Money(Saved(s))); }

        /// <summary>Pergunto quanto tirar e tiro do cofrinho.</summary>
        internal static void Ask(Sim s)
        {
            int saved = Saved(s), v;
            if (saved <= 0) { Ui.Notify(Tr.T("Cofrinho vazio.")); return; }
            if (!Ui.AskInt(Tr.T("Tirar"), Tr.F("Guardado: {0}", Bank.Money(saved)), saved, 1, saved, out v)) return;
            Ui.Notify(Tr.F("Retirado: {0}", Bank.Money(Bank.FromSavings(s.SimDescription, v))));
        }

        /// <summary>Pergunto quanto guardar. O dinheiro sai do saldo do Sim, ou do fundo da família se outro mod assumiu a mão.</summary>
        internal static void AskPut(Sim s)
        {
            int max = Bank.Spendable(s.SimDescription), v;
            if (max <= 0) { Ui.Notify(Tr.T("Saldo vazio.")); return; }
            if (!Ui.AskInt(Tr.T("Guardar"), Bank.SpendableText(s.SimDescription, max), max, 1, max, out v)) return;
            Ui.Notify(Tr.F("Guardado: {0}", Bank.Money(Bank.ToSavings(s.SimDescription, v))));
        }

        /// <summary>Ponho as opções nas camas e guarda-roupas da casa jogada. Roda todo minuto para pegar os recém-comprados.</summary>
        public static void Tick()
        {
            Household h = Household.ActiveHousehold;
            if (h == null || h.LotHome == null) return;
            foreach (Bed b in h.LotHome.GetObjects<Bed>()) Menu.AddTo(b);
            foreach (Dresser d in h.LotHome.GetObjects<Dresser>()) Menu.AddTo(d);
        }
    }

    /// <summary>
    /// Cofrinho da criança: ela se abaixa e procura embaixo da cama, com a animação de procurar monstros (Sobrenatural).
    /// Sem a expansão, ou em cama alta e barraca, que não têm essa animação, só chega perto.
    /// </summary>
    public sealed class PiggyBedInteraction : Interaction<Sim, Bed>
    {
        public sealed class Definition : InteractionDefinition<Sim, Bed, PiggyBedInteraction>
        {
            protected override string GetInteractionName(Sim actor, Bed target, InteractionObjectPair iop) { return Piggy.OpenName(actor); }

            protected override bool Test(Sim actor, Bed target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || !Piggy.Can(actor, target) || !actor.SimDescription.Child || OwnPart(actor, target) == null) return false;
                if (Occupied(target, actor)) return false;
                if (Piggy.Saved(actor) > 0) return true;
                greyedOutTooltipCallback = CreateTooltipCallback(Tr.T("Cofrinho vazio."));
                return false;
            }
        }

        public static readonly InteractionDefinition Singleton = new Definition();

        private bool mInLine;
        private BedData mPart;

        /// <summary>O lado da cama que é desse Sim.</summary>
        private static BedData OwnPart(Sim s, Bed bed)
        {
            if (bed.PartComp == null) return null;
            foreach (BedData p in bed.PartComp.PartDataList.Values) if (p != null && p.Owner == s) return p;
            return null;
        }

        private static bool Occupied(Bed bed, Sim me)
        {
            foreach (BedData p in bed.PartComp.PartDataList.Values)
                if (p != null && p.ContainedSim != null && p.ContainedSim != me && !p.ContainedSim.IsPet) return true;
            return false;
        }

        private bool GoToBedside()
        {
            if (Target.SimLine != null)
            {
                if (!Target.SimLine.WaitForTurn(this, SimQueue.WaitBehavior.CutAheadOfLowerPrioritySims, ExitReason.Default | ExitReason.ObjectStateChanged, 30f)) return false;
                mInLine = true;
            }
            PartData want = OwnPart(Actor, Target), got;
            Slot slot;
            if (want == null || !BedDouble.ShooPetIfNecessary(Actor, Target, ref want)) return false;
            if (!Actor.RouteToUnusedPart(Target.PartComponent.GetParts(), want, out slot, out got)) return false;
            BedData part = got as BedData;
            if (part == null || part.IsRoutingSlotObstructed(Actor) || Occupied(Target, Actor) || !Target.SetContainedObject(part, Actor)) return false;
            mPart = part;
            return true;
        }

        private void LeaveBed()
        {
            if (mPart != null && mPart.ContainedSim == Actor) Target.SetContainedObject(mPart, null);
            mPart = null;
        }

        protected override bool Run()
        {
            if (!GameUtils.IsInstalled(ProductVersion.EP7) || Target is BunkBedUpper || Target is Tent || !Target.CanBeUsedAsBed)
            {
                if (!Actor.RouteToObjectRadius(Target, 1.5f)) return false;
                Piggy.Ask(Actor);
                return true;
            }
            if (!GoToBedside()) return false;
            bool entered = !Target.IsActorUsingMe(Actor), animated = false;
            if (entered) StandardEntry();
            try
            {
                EnterStateMachine("bedcheckformonsters", "Enter_" + mPart.StateNameSuffix, "x", "bed");
                AnimateSim("CheckBed");
                animated = true;
            }
            catch (ResetException) { throw; }
            catch (Exception ex) { Log.Write("Cofrinho na cama: " + ex.Message); }
            Piggy.Ask(Actor);
            if (animated) AnimateSim("SafeExit");
            StandardExit();
            LeaveBed();
            return true;
        }

        public override void Cleanup()
        {
            if (mInLine && Target != null && Target.SimLine != null) Target.SimLine.RemoveFromQueue(Actor);
            mInLine = false;
            LeaveBed();
            base.Cleanup();
        }
    }

    /// <summary>Cofrinho do adolescente em diante: abre a gaveta do guarda-roupa para esconder ali, guardar ou tirar dinheiro.</summary>
    public sealed class PiggyDresserInteraction : Interaction<Sim, Dresser>
    {
        public sealed class Definition : InteractionDefinition<Sim, Dresser, PiggyDresserInteraction>
        {
            public bool Hide;
            public bool Put;
            public Definition() { }
            public Definition(bool hide, bool put) { Hide = hide; Put = put; }

            protected override string GetInteractionName(Sim actor, Dresser target, InteractionObjectPair iop)
            {
                if (Put) return Tr.T("Guardar no cofrinho...");
                return Hide ? Tr.T("Esconder cofrinho aqui") : Piggy.OpenName(actor);
            }

            protected override bool Test(Sim actor, Dresser target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || !Piggy.Can(actor, target) || !actor.SimDescription.TeenOrAbove || target.IsActorTrailerVariant) return false;
                if (Piggy.IsPlace(actor, target) == Hide) return false;
                if (Put)
                {
                    if (Bank.Spendable(actor.SimDescription) > 0) return true;
                    greyedOutTooltipCallback = CreateTooltipCallback(Tr.T("Saldo vazio."));
                    return false;
                }
                if (Hide || Piggy.Saved(actor) > 0) return true;
                greyedOutTooltipCallback = CreateTooltipCallback(Tr.T("Cofrinho vazio."));
                return false;
            }
        }

        public static readonly Definition HideDef = new Definition(true, false);
        public static readonly Definition OpenDef = new Definition(false, false);
        public static readonly Definition PutDef = new Definition(false, true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || !Target.RouteAndOpenDrawer(this, Actor)) return false;
            if (d.Hide)
            {
                Bank.Account(Actor.SimDescription, true).PiggyPlace = Target.ObjectId.Value;
                Ui.Notify(Tr.F("{0} escondeu o cofrinho aqui. Só {0} pode abrir.", Actor.SimDescription.FirstName));
            }
            else if (d.Put) Piggy.AskPut(Actor);
            else Piggy.Ask(Actor);
            return Target.CloseDrawerAndExit(this, Actor);
        }
    }
}
