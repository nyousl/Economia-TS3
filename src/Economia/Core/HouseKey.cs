using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Chave da casa: quem tem a chave entra sem tocar a campainha, nas visitas do mod e nas do próprio jogo.
    /// A chave vale para a família que deu e fica guardada no save até ser pedida de volta.
    /// Se o Town Stories cuida das chaves, esta parte para, e as chaves já dadas ficam guardadas (TownKeys).
    /// </summary>
    public static class HouseKey
    {
        private static AlarmHandle sTick = AlarmHandle.kInvalidHandle;

        /// <summary>Ao carregar o mundo: ligo o relógio que abre a porta para quem tem a chave.</summary>
        public static void Start()
        {
            BabyGuard.Reset();
            TownKeys.Reset();
            if (sTick != AlarmHandle.kInvalidHandle) AlarmManager.Global.RemoveAlarm(sTick);
            sTick = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, Tick, 1f, TimeUnit.Minutes, "Economia chave da casa", AlarmType.NeverPersisted, null);
        }

        private static HouseKeyRecord Find(SimDescription who, Household house)
        {
            if (who == null || house == null) return null;
            foreach (HouseKeyRecord r in Store.Data.HouseKeys)
                if (r.SimId == who.SimDescriptionId && r.HouseholdId == house.HouseholdId) return r;
            return null;
        }

        /// <summary>Vale a chave de quem está cuidando delas: a do Town, se ele assumiu, ou a minha.</summary>
        public static bool Has(SimDescription who, Household house)
        {
            return TownKeys.Active ? TownKeys.Has(who, house) : Find(who, house) != null;
        }

        /// <summary>Quem pode receber: mora em outra casa e é amigo, interesse romântico ou pai/mãe de um filho da família.</summary>
        public static bool CanGive(SimDescription me, SimDescription who)
        {
            if (HomeHelp.Close(me, who)) return true;
            foreach (SimDescription c in me.Household.SimDescriptions)
                if (c != null && c.TeenOrBelow && Allowances.Parents(c).Contains(who)) return true;
            return false;
        }

        public static void Give(SimDescription me, SimDescription who)
        {
            if (TownKeys.Active || me.Household == null || who.Household == me.Household || Has(who, me.Household)) return;
            HouseKeyRecord r = new HouseKeyRecord();
            r.SimId = who.SimDescriptionId;
            r.HouseholdId = me.Household.HouseholdId;
            Store.Data.HouseKeys.Add(r);
            Ui.Notify(Tr.F("{0} agora tem a chave da sua casa e entra direto, sem tocar a campainha.", who.FirstName));
        }

        public static void TakeBack(SimDescription me, SimDescription who)
        {
            HouseKeyRecord r = Find(who, me.Household);
            if (r == null) return;
            Store.Data.HouseKeys.Remove(r);
            Ui.Notify(Tr.F("{0} devolveu a chave da sua casa. Nas próximas visitas, toca a campainha.", who.FirstName));
        }

        /// <summary>Deixo entrar: paro a ida até a campainha e a visita começa já como convidado.</summary>
        public static void LetIn(Sim s, Lot lot)
        {
            foreach (InteractionInstance i in new List<InteractionInstance>(s.InteractionQueue.InteractionList))
                if (i is VisitLot || i is GoToLot) s.InteractionQueue.CancelInteraction(i, false);
            s.GreetSimOnLot(lot);
            VisitSituation.Create(s, lot);
            VisitSituation.SetVisitToSocializing(s);
        }

        /// <summary>De minuto em minuto: quem tem a chave e pisou no lote para visitar entra antes de chegar à campainha.</summary>
        private static void Tick()
        {
            try { Nanny.Tick(); } catch (Exception ex) { Log.Write("Babá: " + ex.Message); }
            try { if (BillsApi.HandTaken(Household.ActiveHousehold)) Bank.Normalize(Household.ActiveHousehold); } catch (Exception ex) { Log.Write("Mão: " + ex.Message); }
            try { Piggy.Tick(); } catch (Exception ex) { Log.Write("Cofrinho: " + ex.Message); }
            try { BabyGuard.Tick(); } catch (Exception ex) { Log.Write("Bebê e visitas: " + ex.Message); }
            try { ChildSupport.StopGameVisits(); } catch (Exception ex) { Log.Write("Visita do jogo: " + ex.Message); }
            try
            {
                Household ah = Household.ActiveHousehold;
                if (!Store.Settings.Enabled || Store.Data.HouseKeys.Count == 0 || ah == null || ah.LotHome == null || TownKeys.Active) return;
                foreach (HouseKeyRecord r in Store.Data.HouseKeys)
                {
                    if (r.HouseholdId != ah.HouseholdId) continue;
                    SimDescription d = SimDescription.Find(r.SimId);
                    Sim s = d != null ? d.CreatedSim : null;
                    if (s == null || s.HasBeenDestroyed || s.IsSelectable || s.InteractionQueue == null) continue;
                    if (s.LotCurrent != ah.LotHome || s.IsGreetedOnLot(ah.LotHome)) continue;
                    if (s.InteractionQueue.GetHeadInteraction() is VisitLot) LetIn(s, ah.LotHome);
                }
            }
            catch (Exception ex) { Log.Write("Chave da casa: " + ex.Message); }
        }
    }
}
