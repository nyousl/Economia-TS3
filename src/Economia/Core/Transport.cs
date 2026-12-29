using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Objects.RabbitHoles;
using Sims3.Gameplay.Objects.Vehicles;

namespace Economia.Core
{
    /// <summary>
    /// Cobranca de transporte publico (tudo configuravel em Configuracoes > Transporte):
    /// Taxi e, no mundo do futuro (EP11), hovertaxi e trem flutuante: evento kUsedVehicle (Vehicle.OnCarEntered,
    /// disparado por Sim que entra no veiculo, com o veiculo como alvo). Metro: evento kEnteredRabbithole
    /// (RabbitHole, alvo = RabbitHoleProxy) quando o alvo e um Subway. So Sims da casa ativa pagam.
    /// Paga do saldo do Sim (e depois da familia), como as compras. Sem dinheiro: vira conta "Transporte" a pagar.
    /// </summary>
    public static class Transport
    {
        private static readonly List<EventListener> sListeners = new List<EventListener>();
        private static readonly List<string> sPending = new List<string>();
        private static int sPendingTotal;
        private static string sPendingKind;

        public static void Attach()
        {
            Detach();
            sListeners.Add(EventTracker.AddListener(EventTypeId.kUsedVehicle, OnVehicle));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kEnteredRabbithole, OnRabbitHole));
        }

        public static void Detach()
        {
            foreach (EventListener l in sListeners)
            {
                try { EventTracker.RemoveListener(l); } catch { }
            }
            sListeners.Clear();
        }

        private static ListenerAction OnVehicle(Event e)
        {
            try
            {
                EconomySettings s = Store.Settings;
                object t = e.TargetObject;
                if (t is HoverTaxi) Charge(e.Actor as Sim, "Hovertáxi", s.TransportHoverTaxiOn ? s.TransportHoverTaxiPrice : 0);
                else if (t is HoverTrain) Charge(e.Actor as Sim, "Trem do futuro", s.TransportHoverTrainOn ? s.TransportHoverTrainPrice : 0);
                else if (t is Taxi) Charge(e.Actor as Sim, "Táxi", s.TransportTaxiOn ? s.TransportTaxiPrice : 0);
            }
            catch (Exception ex) { Log.Write("Transporte: " + ex.Message); }
            return ListenerAction.Keep;
        }

        private static ListenerAction OnRabbitHole(Event e)
        {
            try
            {
                EconomySettings s = Store.Settings;
                if (e.TargetObject is Subway) Charge(e.Actor as Sim, "Metrô", s.TransportSubwayOn ? s.TransportSubwayPrice : 0);
            }
            catch (Exception ex) { Log.Write("Transporte: " + ex.Message); }
            return ListenerAction.Keep;
        }

        /// <summary>Preco para a idade do Sim: crianca, adolescente e idoso pagam a % configurada; bebe e crianca pequena nao pagam.</summary>
        public static int Fare(SimDescription sd, int price)
        {
            EconomySettings s = Store.Settings;
            if (sd == null || price <= 0) return 0;
            if (sd.Baby || sd.Toddler) return 0;
            int pct = 100;
            if (sd.Child) pct = s.TransportChildPct;
            else if (sd.Teen) pct = s.TransportTeenPct;
            else if (sd.Elder) pct = s.TransportElderPct;
            return (int)((long)price * Math.Max(0, pct) / 100);
        }

        private static void Charge(Sim sim, string kind, int price)
        {
            EconomySettings s = Store.Settings;
            if (sim == null || !s.Enabled || !s.TransportEnabled || price <= 0) return;
            SimDescription sd = sim.SimDescription;
            Sims3.Gameplay.CAS.Household h = sim.Household;
            if (sd == null || h == null || h != Sims3.Gameplay.CAS.Household.ActiveHousehold) return;
            int fee = Fare(sd, price);
            if (fee <= 0) return;

            string line;
            if (Bank.Withdraw(h, sd, fee, s.PurchasesPersonalFirst, "Transporte", Tr.T(kind)))
            {
                line = Tr.F("{0} pagou {1}", sd.FirstName, Bank.Money(fee));
            }
            else
            {
                Bills.AddCharge(h, "Transporte", fee);
                line = Tr.F("{0} ficou devendo {1} (foi para as contas)", sd.FirstName, Bank.Money(fee));
            }
            Queue(kind, line, fee);
        }

        /// <summary>Junta as cobrancas da mesma viagem (familia entrando no mesmo taxi) num aviso so.</summary>
        private static void Queue(string kind, string line, int fee)
        {
            if (!Store.Settings.NotifyTransport) return;
            bool first = sPending.Count == 0;
            if (!first && sPendingKind != kind) Flush();
            first = sPending.Count == 0;
            sPending.Add(line);
            sPendingTotal += fee;
            sPendingKind = kind;
            if (first) Allowances.Later(Flush);
        }

        private static void Flush()
        {
            if (sPending.Count == 0) return;
            string text = Tr.F("{0}: {1}.", Tr.T(sPendingKind), string.Join("; ", sPending.ToArray()));
            if (sPending.Count > 1) text += " " + Tr.F("Total: {0}.", Bank.Money(sPendingTotal));
            sPending.Clear();
            sPendingTotal = 0;
            Ui.Notify(text, Note.Transport);
        }
    }
}
