using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;

namespace Economia.Core
{
    /// <summary>
    /// SocialBenefits: aposentadoria (idosos), pensao pai/mae solo, auxilio-desemprego e baixa renda.
    /// Por padrao saem do cofre do governo (sem cofre, sem beneficio = sem criar dinheiro).
    /// Auxilio-invalidez nao existe: o jogo base nao tem um estado de "invalidez" para detectar.
    /// </summary>
    public static class Benefits
    {
        public static void Daily(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            if (!s.BenefitsEnabled) return;
            HouseholdState st = Store.State(h.HouseholdId);
            if (st.LastBenefitDay < 0) { st.LastBenefitDay = today; return; }
            if (today - st.LastBenefitDay < Math.Max(1, s.BenefitIntervalDays)) return;
            st.LastBenefitDay = today;

            int total = 0;
            List<string> lines = new List<string>();
            List<SimDescription> adults = new List<SimDescription>();
            int kids = 0;
            foreach (SimDescription sd in h.AllSimDescriptions)
            {
                if (sd == null || sd.IsDead || !sd.IsHuman) continue;
                if (sd.YoungAdultOrAbove) adults.Add(sd);
                // Filho que ja recebe pensao do outro pai/mae (combinada ou da justica) nao conta para o beneficio solo.
                else if ((sd.TeenOrAbove || sd.Child || sd.Toddler || sd.Baby) && !ChildSupport.Receives(sd)) kids++;
            }

            foreach (SimDescription sd in adults)
            {
                if (sd.Elder)
                {
                    bool hasGamePension = sd.CareerManager != null && sd.CareerManager.RetiredCareer != null;
                    if (!(s.RetirementSkipGamePension && hasGamePension))
                    {
                        total += Pay(h, sd, s.RetirementAmount, "Aposentadoria", lines);
                    }
                }
                else if (sd.Occupation == null)
                {
                    total += Pay(h, sd, s.UnemploymentAmount, "Auxílio-desemprego", lines);
                }
            }

            if (adults.Count == 1 && kids > 0)
            {
                total += Pay(h, adults[0], s.SingleParentPerChild * kids, "Pensão pai/mãe solo", lines);
            }

            if (h.FamilyFunds < s.LowIncomeThreshold)
            {
                total += Pay(h, null, s.LowIncomeAmount, "Auxílio baixa renda", lines);
            }

            if (total > 0) foreach (SimDescription sd in adults) Moods.Give(sd, Mood.GovHelp);
            if (total > 0 && h == Household.ActiveHousehold)
            {
                Ui.Notify(Tr.F("Benefícios recebidos: {0}\n{1}", Bank.Money(total), string.Join("\n", lines.ToArray())), Note.Benefits);
            }
        }

        private static int Pay(Household h, SimDescription sd, int amount, string kind, List<string> lines)
        {
            EconomySettings s = Store.Settings;
            if (amount <= 0) return 0;
            if (s.BenefitsFromVault)
            {
                amount = Math.Min(amount, Store.Data.VaultBalance);
                if (amount <= 0) return 0;
                Store.Data.VaultBalance -= amount;
            }
            int tax = (int)((long)amount * Math.Max(0, Math.Min(100, s.BenefitTaxPct)) / 100);
            int net = amount - tax;
            if (tax > 0) Store.Data.VaultBalance += tax;
            int before = h.FamilyFunds;
            Bank.Deposit(h, sd, net, sd != null ? net : 0, kind, sd != null ? sd.FullName : "Família");
            int got = h.FamilyFunds - before;
            if (s.BenefitsFromVault && got < net) Store.Data.VaultBalance += net - got;
            lines.Add(kind + (sd != null ? " (" + sd.FirstName + ")" : "") + ": " + Bank.Money(got));
            return got;
        }
    }
}
