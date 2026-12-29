using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Skills;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Mentoria: um Sim com habilidade nivel 5 ou mais ensina outro Sim (da familia ou NPC). Os dois ficam conversando
    /// (social "Chat" do jogo, empurrado de novo se a conversa acabar) e a cada 10 minutos de jogo o aluno ganha pontos
    /// na habilidade (Skill.AddSkillPointsLevelClamped, sem passar do nivel do mentor). Dura ate 3 horas, ou ate o aluno
    /// alcancar o mentor, ou ate um dos dois sair do lote. Nao mexe em metodo do jogo: so alarme + interacao.
    /// </summary>
    public static class Mentoring
    {
        public const int MinLevel = 5;
        private const int TickMinutes = 10, MaxTicks = 18;   // 3 horas de jogo
        private const float FractionPerTick = 0.12f;           // 12% do nivel atual a cada 10 minutos (~1h20 por nivel)

        private sealed class Session
        {
            public Sim Mentor, Student;
            public SkillNames Skill;
            public int Ticks, StartLevel;
            public AlarmHandle Alarm = AlarmHandle.kInvalidHandle;
        }

        private static readonly List<Session> sSessions = new List<Session>();

        /// <summary>Habilidades que o mentor pode ensinar ao aluno: nivel do mentor &gt;= 5 e maior que o do aluno, e o aluno pode ter a habilidade.</summary>
        public static List<SkillNames> Teachable(Sim mentor, Sim student)
        {
            List<SkillNames> list = new List<SkillNames>();
            if (mentor == null || student == null || mentor.SkillManager == null || student.SkillManager == null) return list;
            foreach (Skill global in SkillManager.SkillDictionary)
            {
                if (global == null) continue;
                Skill mine = mentor.SkillManager.GetElement(global.Guid);
                if (mine == null || mine.SkillLevel < MinLevel || mine.IsHiddenSkill()) continue;
                if ((global.AvailableAgeSpecies & student.SimDescription.GetCASAGSAvailabilityFlags()) == 0) continue;
                Skill theirs = student.SkillManager.GetElement(global.Guid);
                if (theirs != null && theirs.SkillLevel >= mine.SkillLevel) continue;
                list.Add(global.Guid);
            }
            return list;
        }

        public static bool CanTeach(Sim mentor, Sim student)
        {
            if (mentor == null || student == null || mentor == student) return false;
            if (mentor.SimDescription.ChildOrBelow || student.SimDescription.ToddlerOrBelow) return false;
            foreach (Session s in sSessions) if (s.Mentor == mentor) return false;
            return Teachable(mentor, student).Count > 0;
        }

        /// <summary>Escolhe a habilidade numa lista e comeca a aula.</summary>
        public static void Start(Sim mentor, Sim student)
        {
            List<SkillNames> skills = Teachable(mentor, student);
            if (skills.Count == 0) { Ui.Show(Tr.T("Ensinar"), Tr.F("{0} não tem habilidade nível {1}+ maior que a de {2}.", mentor.SimDescription.FirstName, MinLevel, student.SimDescription.FirstName)); return; }
            List<string> names = new List<string>();
            foreach (SkillNames sn in skills)
            {
                Skill m = mentor.SkillManager.GetElement(sn);
                Skill t = student.SkillManager.GetElement(sn);
                names.Add(Skill.GetLocalizedSkillName(sn, student.SimDescription) + " (mentor " + m.SkillLevel + ", aluno " + (t != null ? t.SkillLevel : 0) + ")");
            }
            int pick = Ui.Pick(Tr.T("Ensinar habilidade"), names, null, Tr.T("Ensinar"), Tr.T("Cancelar"));
            if (pick < 0) return;
            Session s = new Session();
            s.Mentor = mentor; s.Student = student; s.Skill = skills[pick];
            Skill st = student.SkillManager.GetElement(s.Skill) ?? student.SkillManager.AddElement(s.Skill);
            if (st == null) { Ui.Show(Tr.T("Ensinar"), Tr.F("{0} não pode aprender essa habilidade.", student.SimDescription.FirstName)); return; }
            s.StartLevel = st.SkillLevel;
            Chat(s);
            sSessions.Add(s);
            s.Alarm = AlarmManager.Global.AddAlarmRepeating(TickMinutes, TimeUnit.Minutes, delegate { Tick(s); }, TickMinutes, TimeUnit.Minutes,
                "Economia mentoria", AlarmType.NeverPersisted, null);
            Ui.Notify(Tr.F("{0} começou a ensinar {1} para {2}. Fiquem conversando: a habilidade sobe enquanto estiverem juntos (até 3 horas).", mentor.SimDescription.FirstName, Skill.GetLocalizedSkillName(s.Skill, student.SimDescription), student.SimDescription.FirstName));
        }

        private static void Chat(Session s)
        {
            try
            {
                InteractionInstance cur = s.Mentor.InteractionQueue.GetCurrentInteraction();
                if (cur is SocialInteraction) return;
                Sim.ForceSocial(s.Mentor, s.Student, "Chat", InteractionPriorityLevel.UserDirected, true);
            }
            catch (Exception ex) { Log.Write("Mentoria chat: " + ex.Message); }
        }

        private static void Tick(Session s)
        {
            try
            {
                s.Ticks++;
                if (s.Mentor == null || s.Student == null || s.Mentor.HasBeenDestroyed || s.Student.HasBeenDestroyed) { End(s, "a aula foi interrompida"); return; }
                if (s.Mentor.LotCurrent == null || s.Mentor.LotCurrent != s.Student.LotCurrent) { End(s, "um dos dois saiu"); return; }
                Skill m = s.Mentor.SkillManager.GetElement(s.Skill);
                Skill t = s.Student.SkillManager.GetElement(s.Skill);
                if (m == null || t == null) { End(s, "a habilidade sumiu"); return; }
                if (t.SkillLevel >= m.SkillLevel) { End(s, "o aluno alcançou o mentor"); return; }
                int[] pts = t.PointsForNextLevel;
                if (pts != null && t.SkillLevel < pts.Length)
                {
                    int prev = t.SkillLevel > 0 ? pts[t.SkillLevel - 1] : 0;
                    float gain = Math.Max(1f, (pts[t.SkillLevel] - prev) * FractionPerTick);
                    t.AddSkillPointsLevelClamped(gain, m.SkillLevel);
                }
                if (s.Ticks >= MaxTicks) { End(s, "a aula acabou"); return; }
                Chat(s);
            }
            catch (Exception ex) { Log.Write("Mentoria: " + ex.Message); End(s, "erro"); }
        }

        private static void End(Session s, string why)
        {
            if (s.Alarm != AlarmHandle.kInvalidHandle) { try { AlarmManager.Global.RemoveAlarm(s.Alarm); } catch { } s.Alarm = AlarmHandle.kInvalidHandle; }
            sSessions.Remove(s);
            try
            {
                Skill t = s.Student != null && s.Student.SkillManager != null ? s.Student.SkillManager.GetElement(s.Skill) : null;
                int now = t != null ? t.SkillLevel : s.StartLevel;
                Ui.Notify(Tr.F("Mentoria ({0}): {1} foi do nível {2} para o {3} em {4}.", why, s.Student.SimDescription.FirstName, s.StartLevel, now, Skill.GetLocalizedSkillName(s.Skill, s.Student.SimDescription)));
            }
            catch (Exception) { }
        }
    }
}
