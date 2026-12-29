using System;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Relogio do mod: um alarme a cada hora de jogo. Quando o dia muda, roda o processamento diario
    /// (contas, parcelas, beneficios, imposto sobre patrimonio, resumo semanal). LastDailyDay fica no save,
    /// entao carregar um save nao processa o mesmo dia duas vezes.
    /// </summary>
    public static class Scheduler
    {
        private static AlarmHandle sAlarm = AlarmHandle.kInvalidHandle;

        public static void Start()
        {
            Stop();
            sAlarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Hours, OnHour, 1f, TimeUnit.Hours,
                "Economia relogio", AlarmType.NeverPersisted, null);
        }

        public static void Stop()
        {
            if (sAlarm != AlarmHandle.kInvalidHandle)
            {
                try { AlarmManager.Global.RemoveAlarm(sAlarm); } catch { }
                sAlarm = AlarmHandle.kInvalidHandle;
            }
        }

        private static void OnHour()
        {
            try
            {
                Bank.AttachNew();
                GameBills.Sync();
                ServicePrices.Sync();
                try { if (Store.Settings.Enabled && Household.ActiveHousehold != null) { MailBills.Sync(Household.ActiveHousehold); Taxes.SnapshotProperties(Household.ActiveHousehold); Chores.Hourly(Household.ActiveHousehold); } }
                catch (Exception ex) { Log.Write("MailBills: " + ex.Message); }
                try { ChildSupport.Hourly(); } catch (Exception ex) { Log.Write("Pensao (hora): " + ex.Message); }
                Curfew.Apply();
                try { ChildStay.Hourly(); } catch (Exception ex) { Log.Write("Filho fora (hora): " + ex.Message); }
                try { NpcSalary.Hourly(); } catch (Exception ex) { Log.Write("Salario NPC: " + ex.Message); }
                if (!Store.Settings.Enabled) return;
                int today = Bank.Today;
                if (Store.Data.LastDailyDay < 0) { Store.Data.LastDailyDay = today; return; }
                if (today == Store.Data.LastDailyDay) return;
                Store.Data.LastDailyDay = today;
                RunDaily(today);
            }
            catch (Exception ex)
            {
                Log.Write("OnHour: " + ex.Message);
            }
        }

        public static void RunDaily(int today)
        {
            try { Education.Daily(); } catch (Exception ex) { Log.Write("Educacao: " + ex.Message); }
            try { Loans.Handover(today); } catch (Exception ex) { Log.Write("Emprestimos: " + ex.Message); }
            foreach (Household h in Bank.TrackedHouseholds())
            {
                try
                {
                    Bank.Normalize(h);
                    Bills.Daily(h, today);
                    Loans.Daily(h, today);
                    Benefits.Daily(h, today);
                    Taxes.DailyWealthTax(h, today);
                    Donations.Daily(h, today);
                    WeeklySummary(h, today);
                }
                catch (Exception ex)
                {
                    Log.Write("Diario " + h.Name + ": " + ex.Message);
                }
            }
            try { Debts.DailyAll(today); } catch (Exception ex) { Log.Write("Dividas: " + ex.Message); }
            try { Allowances.Daily(today); } catch (Exception ex) { Log.Write("Mesada: " + ex.Message); }
            try { Savings.Daily(today); } catch (Exception ex) { Log.Write("Cofrinho: " + ex.Message); }
            try { Divorces.Daily(today); } catch (Exception ex) { Log.Write("Separacao: " + ex.Message); }
            try { ChildSupport.Daily(today); } catch (Exception ex) { Log.Write("Pensao dos filhos: " + ex.Message); }
            Bills.Prune(today);
            Loans.Prune();
        }

        private static void WeeklySummary(Household h, int today)
        {
            if (h != Household.ActiveHousehold || !Store.Settings.NotifySummary) return;
            // so para casa com um Sim Fundador
            bool founder = false;
            foreach (SimDescription sd in h.AllSimDescriptions) if (sd != null && Taxes.IsFounder(sd)) { founder = true; break; }
            if (!founder) return;
            HouseholdState st = Store.State(h.HouseholdId);
            if (st.LastSummaryDay < 0) { st.LastSummaryDay = today; return; }
            if (today - st.LastSummaryDay < 7) return;
            st.LastSummaryDay = today;
            Ui.Notify(Tr.F("Resumo da semana (veja o extrato completo em BankruptSim):\n{0}", Statement.Summary(h, 7)), Note.Summary);
        }
    }
}
