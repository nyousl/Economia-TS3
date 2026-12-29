using System;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>Moodlets proprios do mod (nome, texto e icone no pacote). Cada um dispara em um evento da economia.</summary>
    public enum Mood
    {
        Salary, BillsOk, Allowance, ChoresDone, Donation, DebtFree, Winner, Loser,
        InDebt, BillStress, Disappointed, NoAllowance, Repo, Calote, GaveUpAllowance, ProudParent,
        SupportReceived, SupportPaid, SupportDue, SupportRefused, Arrested, CourtWon, CourtLost, AppealWon, AppealLost, VisitComing, VisitTime,
        MissingChild, ChildBack, HostJoy, AtOtherHouse, BackHome, GrandparentsTrip,
        LoanApproved, LoanLate, DebtPaid, FriendHelp, BorrowRefused, JointOpen, Generous, GovHelp, SavingsGrew,
        ParentsHope, ParentsApart, CustodyWon, CustodyLost
    }

    /// <summary>
    /// O jogo carrega os buffs de uma tabela XmlDbData (BuffManager.CreateBuffTable, na inicializacao). O mod entrega a sua tabela num
    /// recurso proprio (tools/buffs_def.py) e a registra aqui com o mesmo parser do jogo (BuffManager.ParseBuffData, modo "store",
    /// que aceita "Nome=guid"). Os textos vem do STBL do pacote com as chaves Gameplay/Excel/buffs/BuffList:EcoNome.
    /// </summary>
    public static class Moods
    {
        private static bool sTried;
        private static bool sLoaded;

        public static ulong Fnv64(string text)
        {
            ulong h = 0xCBF29CE484222325UL;
            foreach (char ch in text.ToLowerInvariant())
            {
                unchecked { h = (h * 0x100000001B3UL) ^ ch; }
            }
            return h;
        }

        public static ulong Guid(Mood m)
        {
            return Fnv64("economia.buff." + m.ToString());
        }

        private static bool Register()
        {
            if (sTried) return sLoaded;
            sTried = true;
            try
            {
                ResourceKey key = new ResourceKey(Fnv64("economia_buffs"), 0x0333406C, 0);
                XmlDbData data = XmlDbData.ReadData(key, true);
                if (data == null) return false;
                MethodInfo parse = typeof(BuffManager).GetMethod("ParseBuffData", BindingFlags.NonPublic | BindingFlags.Static);
                if (parse == null) return false;
                parse.Invoke(null, new object[] { data, true });
                sLoaded = true;
            }
            catch (Exception ex)
            {
                Log.Write("Moodlets: " + ex.Message);
            }
            return sLoaded;
        }

        /// <summary>Registra os moodlets ao carregar o mundo.</summary>
        public static void Attach()
        {
            sTried = false;
            sLoaded = false;
            Register();
        }

        public static void Give(SimDescription sd, Mood m)
        {
            if (sd == null) return;
            Give(sd.CreatedSim, m);
        }

        public static void Give(Sim sim, Mood m)
        {
            try
            {
                if (sim == null || !Store.Settings.Enabled || !Store.Settings.MoodletsEnabled) return;
                if (sim.SimDescription == null || !sim.SimDescription.ChildOrAbove || sim.BuffManager == null) return;
                if (!Register()) return;
                sim.BuffManager.AddElement(Guid(m), Origin.None);
            }
            catch (Exception ex)
            {
                Log.Write("Moodlet " + m + ": " + ex.Message);
            }
        }

        /// <summary>Tira o moodlet quando o motivo acabou (pagou a pensao, o filho voltou).</summary>
        public static void Take(SimDescription sd, Mood m)
        {
            try
            {
                Sim sim = sd != null ? sd.CreatedSim : null;
                if (sim != null && sim.BuffManager != null && sim.BuffManager.HasElement((BuffNames)Guid(m))) sim.BuffManager.RemoveElement((BuffNames)Guid(m));
            }
            catch (Exception ex) { Log.Write("Moodlet (tirar) " + m + ": " + ex.Message); }
        }

        /// <summary>Todos os Sims da casa (criancas e mais velhos) ganham o moodlet.</summary>
        public static void GiveAll(Household h, Mood m)
        {
            if (h == null) return;
            foreach (Sim sim in new System.Collections.Generic.List<Sim>(h.Sims)) Give(sim, m);
        }
    }
}
