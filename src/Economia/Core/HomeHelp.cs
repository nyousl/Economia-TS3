using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Ajuda em casa. Uso as duas ações que o jogo já tem para os colegas de quarto (RoommateManager.FixObjectsOnLot e
    /// CleanUpLot), que funcionam com qualquer Sim no lote.
    /// Pessoalmente: o Sim que está no lote conserta o que está quebrado. Pelo telefone: ele vem de casa, conserta, limpa e
    /// vai embora. Não guardo nada no save: se carregar o jogo no meio, ele vira uma visita comum.
    /// </summary>
    public static class HomeHelp
    {
        private const float TravelHours = 3f, MaxHours = 4f;
        private const int Going = 0, Fixing = 1, Cleaning = 2;

        private class Job
        {
            public Sim Who;
            public Lot Lot;
            public bool Called;       // veio pelo telefone: limpa também e depois vai embora
            public int Phase, Idle, Tries, Broken, Dirty;
            public float Since;
            public InteractionInstance Go;
        }

        private static readonly List<Job> sJobs = new List<Job>();
        private static readonly Dictionary<ulong, int> sLastDay = new Dictionary<ulong, int>();
        private static readonly Random sRnd = new Random();
        private static AlarmHandle sTick = AlarmHandle.kInvalidHandle;

        private static float Now() { return Bank.Today * 24f + SimClock.HoursPassedOfDay; }

        private static InteractionPriority Prio { get { return new InteractionPriority(InteractionPriorityLevel.UserDirected); } }

        /// <summary>Ao carregar o mundo: esqueço as ajudas de outro save.</summary>
        public static void Reset()
        {
            sJobs.Clear();
            sLastDay.Clear();
            sTick = AlarmHandle.kInvalidHandle;
        }

        public static int CountBroken(Lot lot)
        {
            int n = 0;
            if (lot == null) return 0;
            foreach (GameObject o in lot.GetObjects<GameObject>())
                if (o != null && o.IsRepairable && o.Repairable.Broken) n++;
            return n;
        }

        internal static int CountDirty(Lot lot)
        {
            List<GameObject> l = lot.FindAllObjectsToClean();
            return (l != null ? l.Count : 0) + (lot.HasUnmadeBed() ? 1 : 0);
        }

        private static bool Busy(Sim s)
        {
            foreach (Job j in sJobs) if (j.Who == s) return true;
            return false;
        }

        /// <summary>Amigo ou interesse romântico (namorado, noivo, cônjuge).</summary>
        internal static bool Close(SimDescription a, SimDescription b)
        {
            if (a.Partner == b) return true;
            Relationship r = Relationship.Get(a, b, false);
            return r != null && r.AreFriendsOrRomantic();
        }

        // ---------------- pessoalmente ----------------

        public static bool CanAskRepair(Sim me, Sim who)
        {
            if (me == null || who == null || me == who || me.LotHome == null || who.SimDescription == null) return false;
            if (!me.SimDescription.ChildOrAbove || !who.SimDescription.IsHuman || !who.SimDescription.TeenOrAbove) return false;
            if (who.LotCurrent != me.LotHome || me.LotCurrent != me.LotHome) return false;
            if (who.IsPerformingAService || Busy(who)) return false;
            return CountBroken(me.LotHome) > 0;
        }

        /// <summary>Resposta ao pedido: quem é da casa, amigo ou namorado aceita; quem não gosta recusa; os outros, metade das vezes.</summary>
        public static void AskRepair(SimDescription me, SimDescription who)
        {
            Sim a = me.CreatedSim, s = who.CreatedSim;
            if (a == null || s == null || a.LotHome == null || s.LotCurrent != a.LotHome) { Ui.Notify(Tr.F("{0} já foi embora.", who.FirstName)); return; }
            if (CountBroken(a.LotHome) == 0) { Ui.Notify(Tr.T("Não há mais nada quebrado em casa.")); return; }
            bool yes = who.Household == me.Household || Close(me, who);
            if (!yes)
            {
                Relationship r = Relationship.Get(me, who, false);
                yes = r != null && r.LTR.Liking >= 0f && sRnd.Next(100) < 50;
            }
            if (!yes) { Ui.Notify(Tr.F("{0} não quis consertar nada agora.", who.FirstName)); return; }
            Ui.Notify(Tr.F("{0} aceitou e vai consertar o que está quebrado.", who.FirstName));
            Job j = Add(s, a.LotHome, false);
            j.Phase = Fixing;
            j.Broken = CountBroken(a.LotHome);
            Push(j, RoommateManager.FixObjectsOnLot.Singleton);
        }

        // ---------------- pelo telefone ----------------

        /// <summary>Quem dá para chamar: o pai/mãe dos filhos da casa que mora fora e os namorados que moram fora.</summary>
        public static List<SimDescription> Helpers(SimDescription me)
        {
            List<SimDescription> l = new List<SimDescription>();
            if (me == null || !me.TeenOrAbove || me.Household == null || me.Household.LotHome == null) return l;
            foreach (SimDescription c in me.Household.SimDescriptions)
            {
                if (c == null || !c.TeenOrBelow) continue;
                List<SimDescription> ps = Allowances.Parents(c);
                if (!ps.Contains(me)) continue;
                foreach (SimDescription p in ps) AddHelper(l, me, p);
            }
            AddHelper(l, me, me.Partner);
            foreach (Relationship r in Relationship.GetRelationships(me))
                if (r != null && r.AreRomantic()) AddHelper(l, me, r.GetOtherSimDescription(me));
            return l;
        }

        private static void AddHelper(List<SimDescription> l, SimDescription me, SimDescription p)
        {
            if (p == null || p == me || l.Contains(p) || p.IsDead || !p.IsHuman || !p.TeenOrAbove) return;
            if (p.Household == null || p.Household == me.Household || p.Household.IsSpecialHousehold || p.LotHome == null) return;
            l.Add(p);
        }

        /// <summary>A resposta sai quando a ligação termina. Ele só vem se for amigo ou interesse romântico, de folga, 1 vez por dia.</summary>
        public static void Call(SimDescription me, SimDescription who)
        {
            if (me == null || who == null || me.Household == null || me.Household.LotHome == null || who.LotHome == null) return;
            Lot lot = me.Household.LotHome;
            Sim s = who.CreatedSim;
            if (s != null && (s.LotCurrent == lot || Busy(s) || SupportVisit.Has(s))) { Ui.Notify(Tr.F("{0} já está na sua casa ou a caminho.", who.FirstName)); return; }
            if (!Close(me, who)) { Ui.Notify(Tr.F("{0} não quis vir. Vocês precisam ser amigos ou ter um interesse romântico.", who.FirstName)); return; }
            int day;
            if (sLastDay.TryGetValue(who.SimDescriptionId, out day) && day == Bank.Today) { Ui.Notify(Tr.F("{0} já ajudou hoje. Tente amanhã.", who.FirstName)); return; }
            if (!ChildStay.Free(who) || ChildStay.OnTheWay(who)) { Ui.Notify(Tr.F("{0} está ocupado(a) agora. Ligue de novo mais tarde, das 7h às 21h.", who.FirstName)); return; }
            if (s == null) s = who.Instantiate(who.LotHome);
            if (s == null || s.IsSelectable) return;
            ChildStay.StopLeaving(s);
            s.InteractionQueue.CancelAllInteractions();
            InteractionInstance go = GoToLot.Singleton.CreateInstance(lot, s, Prio, false, false);
            if (go == null || !s.InteractionQueue.Add(go)) { Ui.Notify(Tr.F("{0} não conseguiu vir agora.", who.FirstName)); return; }
            sLastDay[who.SimDescriptionId] = Bank.Today;
            Job j = Add(s, lot, true);
            j.Go = go;
            Ui.Notify(Tr.F("{0} aceitou e está vindo ajudar em casa.", who.FirstName));
        }

        // ---------------- acompanhar ----------------

        private static Job Add(Sim s, Lot lot, bool called)
        {
            Job j = new Job();
            j.Who = s; j.Lot = lot; j.Called = called; j.Since = Now();
            sJobs.Add(j);
            if (sTick == AlarmHandle.kInvalidHandle)
                sTick = AlarmManager.Global.AddAlarmRepeating(2f, TimeUnit.Minutes, Tick, 2f, TimeUnit.Minutes, "Economia ajuda em casa", AlarmType.NeverPersisted, null);
            return j;
        }

        private static void Push(Job j, InteractionDefinition def)
        {
            j.Tries++;
            j.Idle = 0;
            InteractionInstance i = def.CreateInstance(j.Lot, j.Who, Prio, false, j.Who.IsSelectable);
            if (i != null) j.Who.InteractionQueue.Add(i);
        }

        private static void Tick()
        {
            foreach (Job j in sJobs.ToArray())
            {
                bool more = false;
                try { more = Step(j); }
                catch (Exception ex) { Log.Write("Ajuda em casa: " + ex.Message); }
                if (!more) sJobs.Remove(j);
            }
            if (sJobs.Count == 0 && sTick != AlarmHandle.kInvalidHandle)
            {
                AlarmManager.Global.RemoveAlarm(sTick);
                sTick = AlarmHandle.kInvalidHandle;
            }
        }

        /// <summary>Um passo a cada 2 minutos do jogo; false = a ajuda acabou.</summary>
        private static bool Step(Job j)
        {
            Sim s = j.Who;
            if (s == null || s.HasBeenDestroyed || s.InteractionQueue == null) return false;
            float hours = Now() - j.Since;
            if (j.Phase == Going)
            {
                if (s.LotCurrent == j.Lot)
                {
                    s.GreetSimOnLot(j.Lot);      // foi chamado: entra sem tocar a campainha
                    j.Since = Now();
                    j.Broken = CountBroken(j.Lot);
                    j.Dirty = CountDirty(j.Lot);
                    j.Phase = Fixing;
                    if (j.Broken > 0) Push(j, RoommateManager.FixObjectsOnLot.Singleton);
                    return true;
                }
                if (hours < TravelHours && s.InteractionQueue.HasInteraction(j.Go)) return true;
                Ui.Notify(Tr.F("{0} não conseguiu chegar para ajudar.", s.SimDescription.FirstName));
                ChildStay.SendHome(s);
                return false;
            }
            if (s.LotCurrent != j.Lot) { if (j.Called) s.RemoveSimGreetedOnLot(j.Lot); return false; }
            if (hours >= MaxHours) { Finish(j); return false; }

            // espero a fila esvaziar duas vezes seguidas: entre um objeto e outro ela fica vazia por um instante
            InteractionDefinition def = j.Phase == Fixing ? RoommateManager.FixObjectsOnLot.Singleton : RoommateManager.CleanUpLot.Singleton;
            if (s.InteractionQueue.HasInteractionOfType(def)) { j.Idle = 0; return true; }
            if (++j.Idle < 2) return true;

            int left = j.Phase == Fixing ? CountBroken(j.Lot) : CountDirty(j.Lot);
            if (left > 0 && j.Tries < 2) { Push(j, def); return true; }
            if (j.Phase == Fixing && j.Called)
            {
                j.Phase = Cleaning;
                j.Tries = 0;
                Push(j, RoommateManager.CleanUpLot.Singleton);   // também arruma as camas e seca as poças
                return true;
            }
            Finish(j);
            return false;
        }

        private static void Finish(Job j)
        {
            Sim s = j.Who;
            string name = s.SimDescription.FirstName;
            int left = CountBroken(j.Lot), done = Math.Max(0, j.Broken - left);
            if (!j.Called)
            {
                Ui.Notify(left == 0 ? Tr.F("{0} terminou: consertou tudo.", name)
                    : Tr.F("{0} parou de consertar. Consertados: {1}. Ainda quebrados: {2}.", name, done, left));
                return;
            }
            int clean = Math.Max(0, j.Dirty - CountDirty(j.Lot));
            if (j.Broken == 0 && j.Dirty == 0) Ui.Notify(Tr.F("{0} deu uma olhada na casa, estava tudo em ordem, e está indo embora.", name));
            else Ui.Notify(Tr.F("{0} terminou de ajudar e está indo embora. Consertados: {1}. Limpos: {2}.", name, done, clean));
            s.InteractionQueue.CancelAllInteractions();
            s.RemoveSimGreetedOnLot(j.Lot);
            ChildStay.SendHome(s);
        }
    }
}
