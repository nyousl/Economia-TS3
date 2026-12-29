using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.ChildAndTeenUpdates;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Economia.Core
{
    /// <summary>
    /// Educacao: pais ou cuidador mandam o dependente (crianca, adolescente ou adulto com traco Infantil) repreender, limpar a casa
    /// e fazer a licao de casa (so crianca/adolescente). Crianca sem pais na casa, ou adulto Infantil, escolhe um cuidador.
    /// Nao mexe em nenhum metodo do jogo: usa o sistema de punicao publico e empurra interacoes na fila do Sim.
    /// </summary>
    public static class Education
    {
        public const int Scold = 0, Clean = 1, Homework = 2, TimeOut = 3, Ground = 4, Ban = 5;
        /// <summary>Pedacos do nome das interacoes de limpeza (as mesmas que um Sim Ordeiro faz sozinho). So entram as que passam no Test do jogo.</summary>
        private static readonly string[] CleanKeys = new string[] { "Clean", "Scrub", "Mop", "WashDishes", "PutAway", "PutInSink", "MakeBed", "EmptyTrash", "TakeOutTrash", "Repair" };
        private const int MaxCleanJobs = 8;

        private static string N(SimDescription sd) { return sd == null ? "?" : sd.FullName; }

        public static bool Dependent(SimDescription sd) { return Allowances.Eligible(sd); }

        public static GuardianRecord GuardianOf(SimDescription dep)
        {
            foreach (GuardianRecord g in Store.Data.Guardians)
            {
                if (g.DependentId == dep.SimDescriptionId) return g;
            }
            return null;
        }

        /// <summary>Tem pai/mae vivo morando na mesma casa?</summary>
        public static bool HasParentAtHome(SimDescription dep)
        {
            foreach (SimDescription p in Allowances.Parents(dep))
            {
                if (p.Household == dep.Household) return true;
            }
            return false;
        }

        /// <summary>Pode escolher cuidador: crianca/adolescente sem pais na casa, ou adulto com traco Infantil.</summary>
        public static bool CanChooseGuardian(SimDescription dep)
        {
            if (!Dependent(dep) || dep.Household == null) return false;
            if (dep.Child || dep.Teen) return !HasParentAtHome(dep);
            return true;
        }

        /// <summary>Quem manda: pai/mae do dependente ou o cuidador escolhido, na mesma casa.</summary>
        public static bool IsAuthority(SimDescription actor, SimDescription dep)
        {
            if (actor == null || dep == null || actor == dep || !actor.ChildOrAbove || actor.Child || actor.Teen) return false;
            if (actor.Household == null || actor.Household != dep.Household || !Dependent(dep) || actor.IsDead) return false;
            if (Dependent(actor) && !dep.Child && !dep.Teen && !Dependent(dep)) return false;
            foreach (SimDescription p in Allowances.Parents(dep))
            {
                if (p == actor) return true;
            }
            GuardianRecord g = GuardianOf(dep);
            return g != null && g.GuardianId == actor.SimDescriptionId;
        }

        public static void SetGuardian(SimDescription dep, SimDescription guardian)
        {
            GuardianRecord g = GuardianOf(dep);
            if (g == null) { g = new GuardianRecord(); g.DependentId = dep.SimDescriptionId; Store.Data.Guardians.Add(g); }
            g.GuardianId = guardian.SimDescriptionId;
            Ui.Show(Tr.T("Cuidador"), Tr.F("{0} agora é o cuidador de {1} e pode repreender e mandar limpar a casa{2}", N(guardian), N(dep), (dep.Child || dep.Teen ? Tr.T(" e fazer a lição de casa.") : ".")));
        }

        public static void ClearGuardian(SimDescription dep)
        {
            Store.Data.Guardians.RemoveAll(delegate (GuardianRecord x) { return x.DependentId == dep.SimDescriptionId; });
            Ui.Notify(Tr.F("{0} ficou sem cuidador.", N(dep)));
        }

        /// <summary>Limpa registros de cuidador de Sims que morreram, sairam da casa ou ganharam pais em casa.</summary>
        public static void Daily()
        {
            Store.Data.Guardians.RemoveAll(delegate (GuardianRecord x)
            {
                SimDescription d = SimDescription.Find(x.DependentId), g = SimDescription.Find(x.GuardianId);
                return d == null || g == null || d.IsDead || g.IsDead || d.Household == null || d.Household != g.Household;
            });
        }

        public static void Run(int mode, SimDescription actor, SimDescription target)
        {
            if (!IsAuthority(actor, target)) { Ui.Show(Tr.T("Educação"), Tr.F("Você não tem autoridade sobre {0}.", N(target))); return; }
            Sim a = actor.CreatedSim, t = target.CreatedSim;
            if (a == null || t == null) return;
            if (mode == Scold) DoScold(a, t);
            else if (mode == TimeOut || mode == Ground || mode == Ban) DoPunish(mode, a, t);
            else if (mode == Clean) DoClean(t);
            else DoHomework(t);
        }

        /// <summary>Gerenciador de punicao do jogo (so crianca/adolescente jogavel); null para os demais.</summary>
        public static Punishment ManagerOf(Sim t)
        {
            try { return Punishment.GetPunishmentManagerFromSim(t); }
            catch (Exception) { return null; }
        }

        private static object Call(Punishment m, string name, params object[] args)
        {
            MethodInfo mi = typeof(Punishment).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (mi == null) throw new InvalidOperationException("metodo " + name + " não encontrado");
            return mi.Invoke(m, args);
        }

        /// <summary>Prepara a punicao como o jogo faz ao repreender: registra o momento, o topico e o moodlet "Em apuros".</summary>
        private static void Prepare(Punishment m, Sim t)
        {
            try { Call(m, "ApplyPendingDeviantBehaviors"); } catch (Exception ex) { Log.Write("Punicao prep1: " + ex.Message); }
            try
            {
                FieldInfo f = typeof(Punishment).GetField("mLastScoldTime", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (f != null) f.SetValue(m, SimClock.CurrentTime());
            }
            catch (Exception ex) { Log.Write("Punicao prep2: " + ex.Message); }
            try { ActiveTopic.AddToSim(t, "IsPunished"); } catch (Exception ex) { Log.Write("Punicao prep3: " + ex.Message); }
            try { Call(m, "ApplyPunishmentBuff", BuffNames.GotInTrouble); } catch (Exception ex) { Log.Write("Punicao prep4: " + ex.Message); }
        }

        private static bool sScoldAges;

        /// <summary>
        /// O social "Punishment Scold" do jogo (o mesmo que o sistema de punicao usa, com a animacao de bronca) so aceita
        /// crianca como alvo. Como o mod do Icarus faz, ampliamos as idades nos dados do social (ActionData, nao e patch):
        /// alvo crianca ate idoso (adulto com traco Infantil) e quem da a bronca de adolescente para cima.
        /// </summary>
        private static void AllowScoldAges()
        {
            if (sScoldAges) return;
            sScoldAges = true;
            try
            {
                ActionData d = ActionData.Get("Punishment Scold");
                if (d == null) return;
                Widen(d, "mTargetAgeAllowed", CASAGSAvailabilityFlags.HumanChild | CASAGSAvailabilityFlags.HumanTeen | CASAGSAvailabilityFlags.HumanYoungAdult | CASAGSAvailabilityFlags.HumanAdult | CASAGSAvailabilityFlags.HumanElder);
                Widen(d, "mActorAgeAllowed", CASAGSAvailabilityFlags.HumanTeen | CASAGSAvailabilityFlags.HumanYoungAdult | CASAGSAvailabilityFlags.HumanAdult | CASAGSAvailabilityFlags.HumanElder);
            }
            catch (Exception ex) { Log.Write("Bronca idades: " + ex.Message); }
        }

        private static void Widen(ActionData d, string field, CASAGSAvailabilityFlags add)
        {
            FieldInfo f = typeof(ActionDataBase).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) return;
            f.SetValue(d, (CASAGSAvailabilityFlags)f.GetValue(d) | add);
        }

        /// <summary>Anda ate o dependente e faz a animacao de bronca do jogo; se nao der, usa "Yell At".</summary>
        public delegate void AfterScold();

        /// <summary>
        /// Anda ate o dependente e faz a animacao de bronca do jogo (ou "Yell At"). O castigo so e aplicado quando o social
        /// termina (CleanupCallback do SocialInteractionA, chamado pelo proprio jogo ao fim da interacao), como no jogo normal:
        /// primeiro a bronca, depois o cantinho/molho. Se o social nao entrar na fila, aplica na hora.
        /// </summary>
        public static void PlayScold(Sim a, Sim t, AfterScold after)
        {
            AllowScoldAges();
            bool done = false;
            SocialInteractionA.SocialInteractionSetupCallback cb = delegate (SocialInteractionA ii)
            {
                if (done) return;
                done = true;
                try { if (after != null) after(); } catch (Exception ex) { Log.Write("Depois da bronca: " + ex.Message); }
            };
            bool ok = false;
            try { ok = Sim.ForceSocialWithCleanupCallback(a, t, "Punishment Scold", InteractionPriorityLevel.UserDirected, true, false, false, cb); }
            catch (Exception ex) { Log.Write("Bronca social: " + ex.Message); }
            if (!ok)
            {
                try { ok = Sim.ForceSocialWithCleanupCallback(a, t, "Yell At", InteractionPriorityLevel.UserDirected, true, false, false, cb); }
                catch (Exception ex) { Log.Write("Repreender social: " + ex.Message); }
            }
            if (!ok) cb(null);
        }

        private static void DoScold(Sim a, Sim t)
        {
            PlayScold(a, t, delegate { ApplyScold(a, t); });
        }

        private static void ApplyScold(Sim a, Sim t)
        {
            Punishment m = ManagerOf(t);
            try
            {
                if (m != null) { Prepare(m, t); Call(m, "TriggerLowPunishment", a); }
                else t.BuffManager.AddElement(BuffNames.GotInTrouble, Origin.None);
            }
            catch (Exception ex) { Log.Write("Repreender: " + ex.Message); }
            Ui.Notify(Tr.F("{0} repreendeu {1}.", N(a.SimDescription), N(t.SimDescription)));
        }

        /// <summary>Cantinho do castigo, ficar de molho (grounded) e banir objeto, com os mesmos efeitos do sistema de punicao do jogo.</summary>
        private static void DoPunish(int mode, Sim a, Sim t)
        {
            Punishment m0 = ManagerOf(t);
            if (m0 == null && mode == Ban) { Ui.Show(Tr.T("Educação"), Tr.F("{0} não pode receber esse castigo (só criança ou adolescente jogável).", N(t.SimDescription))); return; }
            object banned = null;
            if (mode == Ban) { banned = PickBannedType(t); if (banned == null) return; }
            // como no jogo: primeiro a bronca (animacao), so depois o castigo
            PlayScold(a, t, delegate { ApplyPunish(mode, a, t, banned); });
        }

        private static void ApplyPunish(int mode, Sim a, Sim t, object banned)
        {
            if (t == null || t.HasBeenDestroyed) return;
            Punishment m = ManagerOf(t);
            try
            {
                if (m == null)
                {
                    if (mode == Ground)
                    {
                        t.BuffManager.RemoveElement(BuffNames.Grounded);
                        t.BuffManager.AddElement(BuffNames.Grounded, Origin.None);
                        GoHome(t);
                        Ui.Notify(Tr.F("{0} ficou de molho: não pode sair de casa.", N(t.SimDescription)));
                        return;
                    }
                    t.BuffManager.RemoveElement(BuffNames.GotInTrouble);
                    t.BuffManager.AddElement(BuffNames.GotInTrouble, Origin.None);
                    t.BuffManager.AddElement(BuffNames.GotPutInTimeOut, Origin.None);
                    t.InteractionQueue.AddNext(Punishment.DoTimeOut.Singleton.CreateInstance(t, t, new InteractionPriority(InteractionPriorityLevel.High), false, true));
                    Ui.Notify(Tr.F("{0} foi para o cantinho do castigo.", N(t.SimDescription)));
                    return;
                }
                if (mode == Ban)
                {
                    Prepare(m, t);
                    Call(m, "TriggerMediumPunishment", a, banned);
                    Ui.Notify(Tr.F("{0} ficou proibido(a) de usar um objeto de diversão.", N(t.SimDescription)));
                    return;
                }
                Prepare(m, t);
                if (mode == TimeOut) { Call(m, "TriggerMediumLowPunishment", a); Ui.Notify(Tr.F("{0} foi para o cantinho do castigo.", N(t.SimDescription))); }
                else
                {
                    Call(m, "TriggerHighPunishment", a);
                    if (!t.BuffManager.HasElement(BuffNames.Grounded)) t.BuffManager.AddElement(BuffNames.Grounded, Origin.None);
                    GoHome(t);
                    Ui.Notify(Tr.F("{0} ficou de molho: não pode sair de casa enquanto durar o castigo.", N(t.SimDescription)));
                }
            }
            catch (Exception ex)
            {
                Log.Write("Castigo " + mode + ": " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message));
                Ui.Show(Tr.T("Educação"), Tr.T("Não consegui aplicar o castigo."));
            }
        }

        /// <summary>De molho fora de casa: manda voltar para casa (Sim.MakeSimGoHome do jogo).</summary>
        private static void GoHome(Sim t)
        {
            try { if (t.LotHome != null && t.LotCurrent != t.LotHome) Sim.MakeSimGoHome(t, false); }
            catch (Exception ex) { Log.Write("Molho casa: " + ex.Message); }
        }

        private static CASAgeGenderFlags AgeFlagsFor(Punishment.BannedFunObjectType bt)
        {
            MethodInfo mi = typeof(Punishment).GetMethod("GetAgeFlagsForBannedObjectType", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            return mi == null ? CASAgeGenderFlags.None : (CASAgeGenderFlags)mi.Invoke(null, new object[] { bt });
        }

        /// <summary>Objetos de diversão da casa que o jogo permite banir para a idade do Sim (TV, computador, videogame...). Escolha numa lista.</summary>
        private static object PickBannedType(Sim t)
        {
            List<Punishment.BannedFunObjectType> types = new List<Punishment.BannedFunObjectType>();
            List<string> names = new List<string>();
            Lot lot = t.LotHome;
            if (lot == null) { Ui.Show(Tr.T("Educação"), Tr.T("Não achei a casa do Sim.")); return null; }
            CASAgeGenderFlags age = t.SimDescription.Age;
            foreach (Punishment.IPunishmentBannableFunObject o in lot.GetObjects<Punishment.IPunishmentBannableFunObject>())
            {
                Punishment.BannedFunObjectType bt = o.BannedFunObjectType;
                if ((age & AgeFlagsFor(bt)) == 0 || types.Contains(bt)) continue;
                types.Add(bt);
                GameObject go = o as GameObject;
                names.Add(go != null ? go.GetLocalizedName() : bt.ToString());
            }
            if (types.Count == 0) { Ui.Show(Tr.T("Educação"), Tr.F("Não há objetos que possam ser proibidos para {0}.", N(t.SimDescription))); return null; }
            int pick = Ui.Pick(Tr.T("Banir objeto"), names, null, Tr.T("Banir"), Tr.T("Cancelar"));
            return pick < 0 ? null : (object)types[pick];
        }

        private static void Push(Sim t, InteractionDefinition def, IGameObject obj)
        {
            InteractionInstance i = def.CreateInstance(obj, t, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
            t.InteractionQueue.Add(i);
        }

        /// <summary>Lição de casa do Sim: no inventário ou no lote (null se não houver).</summary>
        private static Sims3.Gameplay.Objects.Miscellaneous.Homework FindHomework(Sim t)
        {
            if (t.Inventory != null)
            {
                List<Sims3.Gameplay.Objects.Miscellaneous.Homework> inv = t.Inventory.FindAll<Sims3.Gameplay.Objects.Miscellaneous.Homework>(false);
                if (inv != null && inv.Count > 0) return inv[0];
            }
            if (t.LotCurrent != null)
            {
                Sims3.Gameplay.Objects.Miscellaneous.Homework[] onLot = Sims3.Gameplay.Queries.GetObjects<Sims3.Gameplay.Objects.Miscellaneous.Homework>(t.LotCurrent);
                if (onLot != null && onLot.Length > 0) return onLot[0];
            }
            return null;
        }

        /// <summary>Empurra até max ações do lote cujo nome contém uma das chaves e que o jogo deixaria fazer agora.</summary>
        private static int PushJobs(Sim t, string[] keys, int max)
        {
            int pushed = 0;
            Lot lot = t.LotCurrent;
            if (lot == null) return 0;
            foreach (GameObject obj in Sims3.Gameplay.Queries.GetObjects<GameObject>(lot))
            {
                if (pushed >= max) break;
                if (obj == null || obj.InWorld == false || obj is Sim) continue;
                List<InteractionObjectPair> list = obj.GetAllInteractionsForActor(t);
                if (list == null) continue;
                foreach (InteractionObjectPair iop in list)
                {
                    if (iop == null || iop.InteractionDefinition == null) continue;
                    string full = iop.InteractionDefinition.GetType().FullName;
                    if (full.IndexOf("DEBUG", StringComparison.Ordinal) >= 0) continue;
                    bool match = false;
                    foreach (string k in keys) if (full.IndexOf(k, StringComparison.Ordinal) >= 0) { match = true; break; }
                    if (!match || full.IndexOf("Repair", StringComparison.Ordinal) >= 0 && !t.SimDescription.TeenOrAbove) continue;
                    // só o que o jogo deixaria fazer agora (objeto sujo, quebrado, louça para lavar...), como a autonomia do Ordeiro
                    InteractionInstanceParameters p = new InteractionInstanceParameters(iop, t, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
                    GreyedOutTooltipCallback grey = null;
                    if (!IUtil.IsPass(iop.InteractionDefinition.Test(ref p, ref grey))) continue;
                    Push(t, iop.InteractionDefinition, iop.Target);
                    pushed++;
                    break;   // uma por objeto
                }
            }
            return pushed;
        }

        /// <summary>Tarefas automáticas: manda o Sim fazer as tarefas do dia que faltam (bits de Chores). Devolve quantas mandou.</summary>
        public static int AutoChores(Sim t, int missing)
        {
            int pushed = 0;
            try
            {
                if ((missing & Chores.Homework) != 0)
                {
                    Sims3.Gameplay.Objects.Miscellaneous.Homework hw = FindHomework(t);
                    if (hw != null) { Push(t, Sims3.Gameplay.Objects.Miscellaneous.Homework.GetHomework.SingletonDoHomework, hw); pushed++; }
                }
                List<string> keys = new List<string>();
                if ((missing & Chores.Dishes) != 0) { keys.Add("WashDishes"); keys.Add("Dishwasher"); }
                if ((missing & Chores.Plants) != 0) keys.Add("WaterPlant");
                if ((missing & Chores.Bed) != 0) keys.Add("MakeBed");
                if ((missing & Chores.Trash) != 0) { keys.Add("EmptyTrash"); keys.Add("TakeOutTrash"); }
                if (keys.Count > 0) pushed += PushJobs(t, keys.ToArray(), 4);
            }
            catch (Exception ex) { Log.Write("AutoChores: " + ex.Message); }
            return pushed;
        }

        private static void DoHomework(Sim t)
        {
            if (!t.SimDescription.Child && !t.SimDescription.Teen) { Ui.Show(Tr.T("Educação"), Tr.T("Adultos não têm lição de casa.")); return; }
            try
            {
                Sims3.Gameplay.Objects.Miscellaneous.Homework hw = FindHomework(t);
                if (hw == null) { Ui.Show(Tr.T("Educação"), Tr.F("{0} não tem lição de casa agora.", N(t.SimDescription))); return; }
                Push(t, Sims3.Gameplay.Objects.Miscellaneous.Homework.GetHomework.SingletonDoHomework, hw);
                Ui.Notify(Tr.F("{0} foi fazer a lição de casa.", N(t.SimDescription)));
            }
            catch (Exception ex)
            {
                Log.Write("Licao: " + ex.Message);
                Ui.Show(Tr.T("Educação"), Tr.T("Não consegui mandar fazer a lição de casa."));
            }
        }

        /// <summary>Procura no lote objetos com as tarefas da casa (louça, cama, plantas, lixo) e empurra ate uma de cada na fila do Sim.</summary>
        private static void DoClean(Sim t)
        {
            int pushed = 0;
            try { pushed = PushJobs(t, CleanKeys, MaxCleanJobs); }
            catch (Exception ex) { Log.Write("Limpar: " + ex.Message); }
            if (pushed > 0) Ui.Notify(Tr.F("{0} foi cuidar da casa ({1} tarefa(s)).", N(t.SimDescription), pushed));
            else Ui.Show(Tr.T("Educação"), Tr.F("A casa já está limpa: não há nada sujo, quebrado ou fora do lugar para {0} arrumar agora.", N(t.SimDescription)));
        }
    }
}
