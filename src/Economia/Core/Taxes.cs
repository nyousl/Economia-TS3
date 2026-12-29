using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.SimIFace;
using Sims3.Gameplay.Careers;

namespace Economia.Core
{
    /// <summary>TaxManager + GovernmentVault. Todo imposto sai do dinheiro real da familia e entra no cofre.</summary>
    public static class Taxes
    {
        public static void OnIncome(Household h, SimDescription sd, int amount, GotPaidEvent.PayType type)
        {
            EconomySettings s = Store.Settings;
            int pct = type == GotPaidEvent.PayType.kCareerRetirementPay ? s.BenefitTaxPct : s.IncomeTaxPct;
            if (BillsApi.HandTaken(h)) pct = 0;     // quem separa o salário também cobra o imposto e manda para o cofre
            int tax = (int)((long)amount * Math.Max(0, Math.Min(100, pct)) / 100);
            tax = Math.Min(tax, h.FamilyFunds);
            if (tax > 0)
            {
                int before = h.FamilyFunds;
                Bank.ModifyGameFunds(h, -tax);
                int paid = before - h.FamilyFunds;
                Store.Data.VaultBalance += paid;
                Bank.AddTxn(h.HouseholdId, sd.SimDescriptionId, "Imposto de renda", -paid,
                    pct + "% sobre " + Bank.PayName(type) + " de " + Bank.Money(amount));
            }
            Bank.SplitIncome(h, sd, amount - tax, type);
        }

        // Lucro de sociedade/propriedade (Imobiliaria do jogo): o jogo so faz collector.ModifyFunds(CurrentCollectibleFunds) e zera
        // o valor (PropertyData.CollectedMoney), sem evento proprio. Guardamos quanto cada propriedade tinha para recolher; quando o
        // dinheiro da familia sobe e uma propriedade zerou, foi recolhimento de lucro -> imposto e aviso.
        private static readonly Dictionary<string, int> sCollectible = new Dictionary<string, int>();

        private static string Key(Household h, Sims3.UI.IPropertyData p) { return h.HouseholdId + ":" + p.LotId + ":" + p.ObjectId.Value; }

        /// <summary>Anota o valor a recolher de cada propriedade da familia (chamado a cada hora e depois de cada entrada).</summary>
        public static void SnapshotProperties(Household h)
        {
            try
            {
                if (h == null || h.RealEstateManager == null) return;
                foreach (Sims3.UI.IPropertyData p in h.RealEstateManager.AllProperties)
                    if (p != null) sCollectible[Key(h, p)] = p.CurrentCollectibleFunds;
            }
            catch (Exception ex) { Log.Write("Propriedades: " + ex.Message); }
        }

        public static void CheckBusinessCollect(Household h, int delta)
        {
            try
            {
                if (h == null || h.RealEstateManager == null) return;
                int collected = 0;
                string names = "";
                foreach (Sims3.UI.IPropertyData p in h.RealEstateManager.AllProperties)
                {
                    if (p == null) continue;
                    int before;
                    if (!sCollectible.TryGetValue(Key(h, p), out before)) continue;
                    if (before > 0 && p.CurrentCollectibleFunds == 0)
                    {
                        collected += before;
                        names += (names.Length > 0 ? ", " : "") + p.LocalizedName;
                    }
                }
                SnapshotProperties(h);
                if (collected <= 0) return;
                int amount = Math.Min(collected, delta);
                Sim who = Sim.ActiveActor;
                SimDescription sd = who != null && who.Household == h ? who.SimDescription : null;
                // fora do callback de dinheiro do jogo: cobra no proximo passo da simulacao
                Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate { ChargeBusiness(h, sd, amount, names); }));
            }
            catch (Exception ex) { Log.Write("Lucro sociedade: " + ex.Message); }
        }

        private static void ChargeBusiness(Household h, SimDescription sd, int amount, string names)
        {
            try
            {
                EconomySettings s = Store.Settings;
                int pct = Math.Max(0, Math.Min(100, s.BusinessTaxPct));
                int tax = Math.Min((int)((long)amount * pct / 100), h.FamilyFunds);
                int paid = 0;
                if (tax > 0)
                {
                    int before = h.FamilyFunds;
                    Bank.ModifyGameFunds(h, -tax);
                    paid = before - h.FamilyFunds;
                    Store.Data.VaultBalance += paid;
                    Bank.Normalize(h);
                }
                ulong sid = sd != null ? sd.SimDescriptionId : 0;
                Bank.AddTxn(h.HouseholdId, sid, "Lucro de sociedade", amount, names);
                if (paid > 0) Bank.AddTxn(h.HouseholdId, sid, "Imposto sobre lucro", -paid, pct + "% sobre " + Bank.Money(amount) + " (" + names + ")");
                if (h == Household.ActiveHousehold)
                {
                    string head = sd != null ? Tr.F("{0} recolheu {1} de {2}.", sd.FirstName, Bank.Money(amount), names)
                                             : Tr.F("Lucro recolhido: {0} de {1}.", Bank.Money(amount), names);
                    if (paid > 0) head += " " + Tr.F("Imposto sobre o lucro ({0}%): {1}. Ficou {2}.", pct, Bank.Money(paid), Bank.Money(amount - paid));
                    Ui.Notify(head, Note.Taxes);
                }
            }
            catch (Exception ex) { Log.Write("Imposto lucro: " + ex.Message); }
        }

        /// <summary>Imposto progressivo por faixas sobre o fundo total da familia.</summary>
        public static int WealthTaxFor(int funds)
        {
            EconomySettings s = Store.Settings;
            long tax = 0;
            int b1 = Math.Max(0, s.WealthBracket1);
            int b2 = Math.Max(b1, s.WealthBracket2);
            if (funds > b1) tax += (long)(Math.Min(funds, b2) - b1) * s.WealthRate1x10 / 1000;
            if (funds > b2) tax += (long)(funds - b2) * s.WealthRate2x10 / 1000;
            return (int)Math.Min(tax, funds);
        }

        public static void DailyWealthTax(Household h, int today)
        {
            EconomySettings s = Store.Settings;
            if (!s.WealthTaxEnabled) return;
            HouseholdState st = Store.State(h.HouseholdId);
            if (st.LastWealthTaxDay < 0 || BillsApi.WealthTaken) { st.LastWealthTaxDay = today; return; }
            if (today - st.LastWealthTaxDay < Math.Max(1, s.WealthTaxIntervalDays)) return;
            st.LastWealthTaxDay = today;

            int tax = WealthTaxFor(h.FamilyFunds);
            if (tax <= 0) return;
            // Proporcional: sai do fundo da familia e das contas individuais na mesma proporcao (Normalize recorta).
            int before = h.FamilyFunds;
            Bank.ModifyGameFunds(h, -tax);
            int paid = before - h.FamilyFunds;
            Store.Data.VaultBalance += paid;
            ScaleAccounts(h, before);
            Bank.AddTxn(h.HouseholdId, 0, "Imposto patrimônio", -paid, "Sobre " + Bank.Money(before));
            if (h == Household.ActiveHousehold)
                Ui.Notify(Tr.F("Imposto sobre patrimônio: {0} (família {1}).", Bank.Money(paid), h.Name), Note.Taxes);
        }

        /// <summary>Depois de um debito geral, reduz as contas individuais na mesma proporcao que o total caiu.</summary>
        public static void ScaleAccounts(Household h, int oldTotal)
        {
            if (oldTotal <= 0) return;
            int now = h.FamilyFunds;
            foreach (SimAccount a in Store.Data.Accounts)
            {
                if (a.HouseholdId != h.HouseholdId) continue;
                a.Balance = (int)((long)a.Balance * now / oldTotal);
                a.Savings = (int)((long)a.Savings * now / oldTotal);
            }
            Bank.Normalize(h);
        }

        // ---------------- cofre ----------------

        public static int Vault { get { return Store.Data.VaultBalance; } }

        public static bool VaultPay(int amount)
        {
            if (amount <= 0 || Store.Data.VaultBalance < amount) return false;
            Store.Data.VaultBalance -= amount;
            return true;
        }

        public static bool IsFounder(SimDescription sd)
        {
            SimAccount a = Bank.Account(sd, false);
            return a != null && a.Founder;
        }

        public static void SetFounder(SimDescription sd, bool value)
        {
            Bank.Account(sd, true).Founder = value;
        }

        /// <summary>Saque do cofre por um Fundador, para obras publicas. O dinheiro vai ao saldo do Sim.</summary>
        public static string FounderWithdraw(SimDescription sd, int amount)
        {
            if (!IsFounder(sd)) return Tr.T("Somente um Fundador pode sacar do cofre.");
            if (sd.Household == null) return Tr.T("Sim sem família.");
            if (amount <= 0) return Tr.T("Valor inválido.");
            if (Store.Data.VaultBalance < amount) return Tr.F("O cofre tem só {0}.", Bank.Money(Store.Data.VaultBalance));
            Store.Data.VaultBalance -= amount;
            int before = sd.Household.FamilyFunds;
            Bank.Deposit(sd.Household, sd, amount, amount, "Obra pública", "Saque do cofre por " + sd.FullName);
            int got = sd.Household.FamilyFunds - before;
            if (got < amount) Store.Data.VaultBalance += amount - got;   // teto de dinheiro do jogo: devolve o que nao coube
            return null;
        }
    }
}
