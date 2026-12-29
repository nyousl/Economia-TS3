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
    /// No telefone (celular e fixo), dentro de "Ligar para Sim..." do proprio jogo: "Pedir pensão dos filhos".
    /// Escolhe o pai/mae, o Sim faz a ligacao "Conversar" do jogo e a resposta vem quando ela termina.
    /// </summary>
    public sealed class ChildSupportCallInteraction : ImmediateInteraction<Sim, Phone>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Phone, ChildSupportCallInteraction>
        {
            public override string[] GetPath(bool isFemale)
            {
                // a mesma pasta das ligacoes do jogo (Phone.Call.CallSimPath)
                return new string[] { Localization.LocalizeString("Gameplay/Objects/Electronics/Phone/Call:CallSim") };
            }

            protected override string GetInteractionName(Sim actor, Phone target, InteractionObjectPair iop)
            {
                return Tr.T("Pedir pensão dos filhos");
            }

            protected override bool Test(Sim actor, Phone target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || !Store.Settings.Enabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try { return ChildSupport.PayersToAsk(actor.SimDescription).Count > 0; }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool RunFromInventory()
        {
            return Run();
        }

        protected override bool Run()
        {
            try
            {
                Sim s = Actor;
                SimDescription me = s.SimDescription;
                List<SimDescription> ps = ChildSupport.PayersToAsk(me);
                if (ps.Count == 0) { Ui.Notify(Tr.T("Não há pensão para pedir a este Sim.")); return false; }
                int i = 0;
                if (ps.Count > 1)
                {
                    List<string> names = new List<string>(), info = new List<string>();
                    foreach (SimDescription p in ps)
                    {
                        names.Add(p.FullName);
                        List<string> k = new List<string>();
                        foreach (SimDescription c in ChildSupport.KidsToAsk(me, p)) k.Add(c.FirstName);
                        info.Add(string.Join(", ", k.ToArray()));
                    }
                    i = Ui.Pick(Tr.T("Pedir pensão dos filhos"), names, info, Tr.T("Ligar"), Tr.T("Cancelar"));
                    if (i < 0) return false;
                }
                SimDescription payer = ps[i];
                Social.CallThen(s, Target, payer, delegate { Ui.Notify(ChildSupport.Ask(me, payer, Bank.Today), Note.Alimony); });
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na pensão: {0}", ex.Message)); }
            return true;
        }
    }
}
