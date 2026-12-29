using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Menu "Dias fora de casa". Clique no filho:
    /// "Passar uns dias com o outro pai ou mãe" (recém-nascido a adolescente). Clique no próprio Sim adulto:
    /// "Buscar filho na casa do outro pai ou mãe" (quando há um filho lá).
    /// </summary>
    public sealed class StayInteraction : ImmediateInteraction<Sim, Sim>
    {
        public const int OtherParent = 1, Fetch = 2;

        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, StayInteraction>
        {
            public int Mode;
            public Definition() { }
            public Definition(int mode) { Mode = mode; }

            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }

            public override string[] GetPath(bool isFemale) { return Tr.T(new string[] { "Dias fora de casa" }); }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                if (Mode == OtherParent) return Tr.T("Passar uns dias com o outro pai ou mãe");
                return Tr.T("Buscar filho na casa do outro pai ou mãe");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    if (!actor.SimDescription.YoungAdultOrAbove) return false;
                    if (Mode == Fetch) return actor == target && ChildStay.AtOtherParent(actor.Household).Count > 0;
                    return actor != target && Fits(actor, target, Mode);
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition OtherParentDef = new Definition(OtherParent);
        public static readonly Definition FetchDef = new Definition(Fetch);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            Do(Actor, Target, d.Mode);
            return true;
        }

        internal static bool Fits(Sim actor, Sim target, int mode)
        {
            SimDescription kid = target.SimDescription;
            if (kid == null || target.Household != actor.Household || !kid.IsHuman || ChildStay.IsAway(kid)) return false;
            return kid.TeenOrBelow && ChildStay.OtherParents(kid).Count > 0;
        }

        /// <summary>Celular e computador (BankruptSim › Dias fora de casa): ha algum filho que pode ir?</summary>
        internal static bool AnyKid(Sim actor, int mode)
        {
            if (actor == null || actor.Household == null || !actor.SimDescription.YoungAdultOrAbove) return false;
            if (mode == Fetch) return ChildStay.AtOtherParent(actor.Household).Count > 0;
            foreach (Sim k in actor.Household.Sims) if (k != actor && Fits(actor, k, mode)) return true;
            return false;
        }

        private static void Do(Sim Actor, Sim Target, int mode)
        {
            try
            {
                if (mode == Fetch)
                {
                    List<ChildStayRecord> rs = ChildStay.AtOtherParent(Actor.Household);
                    if (rs.Count == 0) { Ui.Notify(Tr.T("Nenhum filho está na casa do outro pai ou mãe.")); return; }
                    List<string> names = new List<string>();
                    foreach (ChildStayRecord r in rs) { SimDescription c = SimDescription.Find(r.ChildId); names.Add(c != null ? c.FullName : "?"); }
                    int k = rs.Count == 1 ? 0 : Ui.Pick(Tr.T("Buscar quem?"), names, null, Tr.T("Buscar"), Tr.T("Cancelar"));
                    if (k >= 0) ChildStay.Fetch(Actor, rs[k]);
                    return;
                }
                SimDescription kid = Target.SimDescription;
                List<SimDescription> ps = ChildStay.OtherParents(kid);
                if (ps.Count == 0) { Ui.Notify(Tr.F("{0} não tem pai ou mãe morando em outra casa.", kid.FirstName)); return; }
                SimDescription host = ps[0];
                if (ps.Count > 1)
                {
                    List<string> names = new List<string>();
                    foreach (SimDescription p in ps) names.Add(p.FullName);
                    int i = Ui.Pick(Tr.T("Com quem?"), names, null, Tr.T("Escolher"), Tr.T("Cancelar"));
                    if (i < 0) return;
                    host = ps[i];
                }
                int n = PickDays(Tr.F("Quantos dias {0} fica com {1}?", kid.FirstName, host.FirstName));
                if (n > 0) ChildStay.SendToOtherParent(Target, host, n);
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro: {0}", ex.Message)); }
        }

        internal static int PickDays(string title)
        {
            List<string> names = new List<string>();
            for (int d = ChildStay.MinDays; d <= ChildStay.MaxDays; d++) names.Add(Tr.F("{0} dias", d));
            int i = Ui.Pick(title, names, null, Tr.T("Escolher"), Tr.T("Cancelar"));
            return i >= 0 ? ChildStay.MinDays + i : 0;
        }
    }
}
