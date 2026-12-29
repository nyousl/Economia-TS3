using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Ponho no telefone, no menu "Dias fora de casa", as opções de mandar o filho para fora e de buscar ele de volta.
    /// A pessoa escolhe o filho, o pai/mãe (se houver mais de um) e os dias; o Sim liga (o "Conversar" do jogo) e, quando a
    /// ligação termina, o pai/mãe vem buscar (ChildStay.SendToOtherParent).
    /// </summary>
    public sealed class StayCallInteraction : ImmediateInteraction<Sim, Phone>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Phone, StayCallInteraction>
        {
            public bool Fetch;
            public Definition() { }
            public Definition(bool fetch) { Fetch = fetch; }

            public override string[] GetPath(bool isFemale)
            {
                // Uso um menu próprio no telefone: Dias fora de casa ›
                return Tr.T(new string[] { "Dias fora de casa" });
            }

            protected override string GetInteractionName(Sim actor, Phone target, InteractionObjectPair iop)
            {
                return Tr.T(Fetch ? "Buscar filho na casa do pai ou mãe" : "Mandar passar uns dias com o pai ou mãe");
            }

            protected override bool Test(Sim actor, Phone target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try { return StayInteraction.AnyKid(actor, Fetch ? StayInteraction.Fetch : StayInteraction.OtherParent); }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition(false);
        public static readonly Definition FetchSingleton = new Definition(true);

        protected override bool RunFromInventory() { return Run(); }

        protected override bool Run()
        {
            try
            {
                Sim s = Actor;
                if ((InteractionDefinition as Definition).Fetch)
                {
                    // liga para o pai/mae avisando e vai buscar (ChildStay.Fetch)
                    List<ChildStayRecord> rs = ChildStay.AtOtherParent(s.Household);
                    if (rs.Count == 0) { Ui.Notify(Tr.T("Nenhum filho está na casa do outro pai ou mãe.")); return false; }
                    int k = 0;
                    if (rs.Count > 1)
                    {
                        List<string> names = new List<string>();
                        foreach (ChildStayRecord r in rs) { SimDescription c = SimDescription.Find(r.ChildId); names.Add(c != null ? c.FullName : "?"); }
                        k = Ui.Pick(Tr.T("Buscar quem?"), names, null, Tr.T("Buscar"), Tr.T("Cancelar"));
                        if (k < 0) return false;
                    }
                    ChildStayRecord pick = rs[k];
                    SimDescription other = SimDescription.Find(pick.HostSimId);
                    if (other == null) { ChildStay.Fetch(s, pick); return true; }
                    Social.CallThen(s, Target, other, delegate { ChildStay.Fetch(s, pick); });
                    return true;
                }
                List<Sim> ks = new List<Sim>();
                foreach (Sim k in s.Household.Sims) if (k != s && StayInteraction.Fits(s, k, StayInteraction.OtherParent)) ks.Add(k);
                if (ks.Count == 0) { Ui.Notify(Tr.T("Nenhum filho pode ir agora.")); return false; }
                int i = 0;
                if (ks.Count > 1)
                {
                    List<string> names = new List<string>();
                    foreach (Sim k in ks) names.Add(k.SimDescription.FullName);
                    i = Ui.Pick(Tr.T("Qual filho?"), names, null, Tr.T("Escolher"), Tr.T("Cancelar"));
                    if (i < 0) return false;
                }
                Sim kid = ks[i];
                List<SimDescription> ps = ChildStay.OtherParents(kid.SimDescription);
                SimDescription host = ps[0];
                if (ps.Count > 1)
                {
                    List<string> names = new List<string>();
                    foreach (SimDescription p in ps) names.Add(p.FullName);
                    int j = Ui.Pick(Tr.T("Com quem?"), names, null, Tr.T("Escolher"), Tr.T("Cancelar"));
                    if (j < 0) return false;
                    host = ps[j];
                }
                int days = StayInteraction.PickDays(Tr.F("Quantos dias {0} fica com {1}?", kid.SimDescription.FirstName, host.FirstName));
                if (days <= 0) return false;
                string no = ChildStay.CannotGo(kid, days, ChildStay.OtherParent, host);
                if (no != null) { Ui.Notify(no); return false; }
                Social.CallThen(s, Target, host, delegate { ChildStay.SendToOtherParent(kid, host, days); });
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro: {0}", ex.Message)); }
            return true;
        }
    }
}
