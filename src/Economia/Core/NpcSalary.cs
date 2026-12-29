using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Utilities;

namespace Economia.Core
{
    /// <summary>
    /// Salario dos NPCs. A progressao da historia do proprio jogo da emprego e promocao aos Sims das outras familias,
    /// mas o salario so entra quando o Sim vai fisicamente ao trabalho (Career.FinishWorking, que exige mTimeStartedWork)
    /// e quem nao esta carregado no mapa nunca vai. Aqui, a cada hora: todo Sim com emprego (Career, inclusive meio
    /// periodo) de uma familia que nao e a jogada recebe, no fim do expediente de um dia de trabalho, o salario do dia
    /// do cargo atual (PayPerHourOrStipend x DayLength), como o Sim do jogador ao voltar do trabalho.
    /// Nao paga duas vezes: pula quem o jogo ja pagou hoje (GotPaid de salario, anotado em Bank.OnGotPaid) e quem
    /// esta no trabalho. Familias acompanhadas pelo banco pagam imposto e dividem como o salario do jogador.
    /// Empurrao de carreira (como o JobPerformanceScenario do NRaas StoryProgression, mas sem carregar o Sim no mapa):
    /// no fim do expediente o Sim ganha desempenho do dia (Career.AddPerformance), de 20% a 60% do maximo por hora do
    /// cargo vezes as horas, mais ou menos pelos tracos. Ao chegar a 100, Career.PromoteIfShould do proprio jogo
    /// promove (ou da aumento no ultimo nivel), com o bonus de promocao do jogo.
    /// </summary>
    public static class NpcSalary
    {
        /// <summary>Anota que o jogo pagou o salario deste Sim hoje (para o mod nao pagar de novo).</summary>
        public static void GamePaid(SimDescription sd)
        {
            if (sd != null) Mark(sd.SimDescriptionId, Bank.Today);
        }

        private static bool PaidToday(ulong id, int today)
        {
            foreach (NpcPayRecord r in Store.Data.NpcPays)
                if (r.SimId == id) return r.Day == today;
            return false;
        }

        private static void Mark(ulong id, int today)
        {
            foreach (NpcPayRecord r in Store.Data.NpcPays)
                if (r.SimId == id) { r.Day = today; return; }
            NpcPayRecord n = new NpcPayRecord();
            n.SimId = id; n.Day = today;
            Store.Data.NpcPays.Add(n);
        }

        public static void Hourly()
        {
            EconomySettings s = Store.Settings;
            if (!s.Enabled || !s.NpcSalaryEnabled) return;
            int today = Bank.Today;
            float hour = SimClock.HoursPassedOfDay;
            DaysOfTheWeek day = SimClock.CurrentDayOfWeek;
            foreach (Household h in new List<Household>(Household.sHouseholdList))
            {
                if (!ChildSupport.ValidHousehold(h) || h == Household.ActiveHousehold) continue;
                foreach (SimDescription sd in h.AllSimDescriptions)
                {
                    try { PayIfDue(h, sd, today, hour, day); }
                    catch (Exception ex) { Log.Write("Salário NPC: " + ex.Message); }
                }
            }
            Store.Data.NpcPays.RemoveAll(delegate (NpcPayRecord r) { return today - r.Day > 2; });
        }

        private static void PayIfDue(Household h, SimDescription sd, int today, float hour, DaysOfTheWeek day)
        {
            if (sd == null || sd.IsDead) return;
            Career c = sd.Occupation as Career;
            if (c == null || c.CurLevel == null) return;
            if ((c.DaysOfWeekToWork & day) == 0) return;
            float finish = c.FinishTime % 24f;
            if (hour < finish) return;               // o expediente de hoje ainda nao acabou
            if (c.IsAtWork || PaidToday(sd.SimDescriptionId, today)) return;
            float len = c.DayLength;
            if (len <= 0f) return;
            int pay = (int)(c.PayPerHourOrStipend * len);
            Mark(sd.SimDescriptionId, today);
            if (pay <= 0) { WorkDay(c, sd, len); return; }
            sd.ModifyFunds(pay);
            if (Bank.IsTracked(h)) Taxes.OnIncome(h, sd, pay, GotPaidEvent.PayType.kCareerNormalPay);
            WorkDay(c, sd, len);
        }

        private static readonly Random sRnd = new Random();

        /// <summary>Desempenho de um dia de trabalho e promocao (regras do proprio jogo em PromoteIfShould).</summary>
        private static void WorkDay(Career c, SimDescription sd, float hours)
        {
            try
            {
                float effort = 0.2f + (float)sRnd.NextDouble() * 0.4f;
                if (sd.HasTrait(TraitNames.Ambitious)) effort += 0.15f;
                if (sd.HasTrait(TraitNames.Workaholic)) effort += 0.15f;
                if (sd.HasTrait(TraitNames.Genius)) effort += 0.05f;
                if (sd.HasTrait(TraitNames.Perfectionist)) effort += 0.05f;
                if (sd.HasTrait(TraitNames.CouchPotato)) effort -= 0.15f;
                if (sd.HasTrait(TraitNames.Slob)) effort -= 0.05f;
                if (sd.HasTrait(TraitNames.Loser)) effort -= 0.1f;
                effort = Math.Max(0.05f, Math.Min(1f, effort));
                c.AddPerformance(c.MaxPerfFlowPerHour * hours * effort);
                if (c.Performance >= 100f) c.PromoteIfShould();
            }
            catch (Exception ex) { Log.Write("Carreira NPC: " + ex.Message); }
        }
    }
}
