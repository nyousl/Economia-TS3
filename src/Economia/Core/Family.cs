using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;

namespace Economia.Core
{
    /// <summary>
    /// Mesada: criancas, adolescentes e Sims com o traco Infantil (TraitNames.Childish) pedem aos pais.
    /// O jogador decide; se recusar, o filho disputa pedra-papel-tesoura (melhor de 5 pontos) com chance baixa de ganhar.
    /// O dinheiro sempre sai do pai/mae (nunca e criado).
    /// </summary>
    public static class Allowances
    {
        public static readonly Random Rnd = new Random();

        public static int Today { get { return Bank.Today; } }

        public static bool Eligible(SimDescription sd)
        {
            if (sd == null || sd.IsDead || !sd.IsHuman) return false;
            if (sd.Child || sd.Teen) return true;
            return sd.YoungAdultOrAbove && sd.HasTrait(TraitNames.Childish);
        }

        public static List<SimDescription> Parents(SimDescription sd)
        {
            List<SimDescription> l = new List<SimDescription>();
            try
            {
                Genealogy g = sd.Genealogy;
                if (g == null || g.Parents == null) return l;
                foreach (Genealogy p in g.Parents)
                {
                    SimDescription ps = p != null ? p.SimDescription : null;
                    if (ps != null && !ps.IsDead && ps.Household != null && ps.YoungAdultOrAbove) l.Add(ps);
                }
            }
            catch (Exception ex) { Log.Write("Parents: " + ex.Message); }
            return l;
        }

        public static AllowanceRecord Find(ulong childId)
        {
            foreach (AllowanceRecord r in Store.Data.Allowances)
            {
                if (r.ChildId == childId) return r;
            }
            return null;
        }

        public static List<AllowanceRecord> ByParent(ulong parentId)
        {
            List<AllowanceRecord> l = new List<AllowanceRecord>();
            foreach (AllowanceRecord r in Store.Data.Allowances)
            {
                if (r.ParentId == parentId && r.Active) l.Add(r);
            }
            return l;
        }

        public static void Say(SimDescription about, string text) { Say(about, text, Note.Allowance); }

        public static void Say(SimDescription about, string text, Note kind)
        {
            if (about != null && about.Household != null && about.Household == Household.ActiveHousehold) Ui.Notify(text, kind);
        }

        // ---------------- pedido ----------------

        /// <summary>Quais pedidos o filho pode fazer a este pai/mae (nada e ativado sem o pai/mae aceitar).</summary>
        public static bool CanAsk(SimDescription child, SimDescription parent, bool chores)
        {
            if (!Store.Settings.AllowanceEnabled || !Eligible(child) || parent == null || parent.IsDead) return false;
            bool isParent = false;
            foreach (SimDescription p in Parents(child)) { if (p.SimDescriptionId == parent.SimDescriptionId) isParent = true; }
            if (!isParent) return false;
            AllowanceRecord r = Find(child.SimDescriptionId);
            if (r == null || !r.Active) return true;
            if (r.ParentId != parent.SimDescriptionId) return false;
            return chores ? !r.PaysChores : r.Amount <= 0;
        }

        /// <summary>
        /// Pedido do filho ao pai/mae (interacao "Pedir algo" no Sim). O jogador decide aceitar ou recusar;
        /// se recusar, o filho disputa pedra-papel-tesoura (chance baixa de ganhar). Aceito, abre o menu onde o pai/mae escolhe o valor.
        /// </summary>
        public static void Ask(SimDescription c, SimDescription p, bool chores)
        {
            EconomySettings st = Store.Settings;
            if (!CanAsk(c, p, chores)) { Ui.Notify(Tr.T("Este pedido não está disponível agora.")); return; }
            AllowanceRecord rec = Find(c.SimDescriptionId);
            if (rec != null && Today - rec.LastRequestDay < st.AllowanceCooldownDays)
            {
                Ui.Notify(Tr.F("O último pedido foi recusado. Tente de novo em {0} dia(s).", (st.AllowanceCooldownDays - (Today - rec.LastRequestDay))));
                return;
            }
            // 1) Os dois conversam (social "Chat" do jogo); 2) vem o pedido; 3) se recusado, pedra-papel-tesoura (social "RoShamBo").
            bool done = false;
            Sims3.Gameplay.Autonomy.Callback next = delegate (Sim s, float x)
            {
                if (done) return;
                done = true;
                Later(delegate { Decide(c, p, chores); });
            };
            if (!PushSocial(c, p, "Chat", next)) { if (!done) { done = true; Decide(c, p, chores); } }
        }

        /// <summary>Adia um trecho para um alarme curto: callbacks de interacao nao devem abrir dialogos direto.</summary>
        public delegate void Step();

        public static void Later(Step a)
        {
            Sims3.Gameplay.Utilities.AlarmManager.Global.AddAlarm(1f, Sims3.Gameplay.Utilities.TimeUnit.Seconds, delegate
            {
                try { a(); } catch (Exception ex) { Log.Write("Pedido: " + ex.Message); }
            }, "Economia pedido", Sims3.Gameplay.Utilities.AlarmType.NeverPersisted, null);
        }

        /// <summary>
        /// Empurra uma social do jogo (SocialInteractionA, pela chave da acao: "Chat", "RoShamBo") do Sim a para o Sim b.
        /// Retorna false se os Sims nao estao no mundo ou a social nao pode rodar agora; done e chamado ao terminar ou falhar.
        /// </summary>
        public static bool PushSocial(SimDescription a, SimDescription b, string key, Sims3.Gameplay.Autonomy.Callback done)
        {
            try
            {
                Sim sa = a.CreatedSim, sb = b.CreatedSim;
                if (sa == null || sb == null || sa == sb) return false;
                SocialInteractionA.Definition def = new SocialInteractionA.Definition(key, new string[0], null, false);
                Sims3.Gameplay.Interactions.InteractionInstance inst = def.CreateInstanceWithCallbacks(sb, sa,
                    new Sims3.Gameplay.Interactions.InteractionPriority(Sims3.Gameplay.Interactions.InteractionPriorityLevel.UserDirected),
                    false, true, null, done, done);
                if (inst == null) return false;
                return sa.InteractionQueue.Add(inst);
            }
            catch (Exception ex)
            {
                Log.Write("Social " + key + ": " + ex.Message);
                return false;
            }
        }

        private static void Decide(SimDescription c, SimDescription p, bool chores)
        {
            EconomySettings st = Store.Settings;
            if (!CanAsk(c, p, chores)) return;
            string what = chores ? "pagamento por tarefas de casa feitas (no fim de cada " + st.AllowanceIntervalDays + " dias)"
                : "mesada a cada " + st.AllowanceIntervalDays + " dia(s)";
            bool accept = Ui.Confirm(Tr.F("{0} recebe o pedido de {1}:\n{2}.\n\nAceitar?", p.FullName, c.FullName, what), Tr.T("Aceitar"), Tr.T("Recusar"));
            if (accept) { Approve(c, p, chores, null); return; }

            // Recusou: eles jogam pedra-papel-tesoura com a animacao do jogo; o placar sai quando a partida termina.
            bool played = false;
            Sims3.Gameplay.Autonomy.Callback after = delegate (Sim s, float x)
            {
                if (played) return;
                played = true;
                Later(delegate { Duel(c, p, chores); });
            };
            if (!PushSocial(c, p, "RoShamBo", after)) { if (!played) { played = true; Duel(c, p, chores); } }
        }

        private static void Duel(SimDescription c, SimDescription p, bool chores)
        {
            bool childWins = Rnd.Next(100) < Math.Max(0, Math.Min(100, Store.Settings.RpsChildWinPct));
            RpsResult r = Rps.PlayFor(childWins ? 1 : 2, Rps.Rounds);
            string game = Rps.Report(c, p, r);
            Rps.Reward(c, p, r);
            if (r.Winner != 1)
            {
                AllowanceRecord rec = Find(c.SimDescriptionId);
                if (rec == null) { rec = new AllowanceRecord(); rec.Id = Store.NewId(); rec.ChildId = c.SimDescriptionId; Store.Data.Allowances.Add(rec); }
                rec.LastRequestDay = Today;
                Ui.Show(Tr.T("Pedido recusado"), Tr.F("{0}\n\nO pedido não foi aprovado desta vez. Tente de novo mais tarde.", game));
                return;
            }
            Approve(c, p, chores, game + "\n\n");
        }

        private static void Approve(SimDescription c, SimDescription p, bool chores, string prefix)
        {
            EconomySettings st = Store.Settings;
            AllowanceRecord rec = Find(c.SimDescriptionId);

            // Aceito: o pai/mae escolhe o valor neste menu.
            int v;
            int max = Math.Max(1, st.AllowanceMax);
            string title = Tr.T(chores ? "Valor por tarefa feita" : "Valor da mesada");
            string prompt = (prefix ?? "") + (chores
                ? Tr.F("{0}, quanto vai pagar por tarefa feita a {1}? (máximo {2})", p.FirstName, c.FirstName, Bank.Money(max))
                : Tr.F("{0}, quanto vai pagar a cada {1} dia(s) a {2}? (máximo {3})", p.FirstName, st.AllowanceIntervalDays, c.FirstName, Bank.Money(max)));
            if (!Ui.AskInt(title, prompt, Math.Min(chores ? st.ChorePay : st.AllowanceDefault, max), 1, max, out v))
            {
                Ui.Notify(Tr.T("Nenhum valor definido; nada foi ativado."));
                return;
            }

            Activate(c, p, chores, v);
            Ui.Show(chores ? Tr.T("Tarefas pagas") : Tr.T("Mesada aprovada"), Tr.F("{0} vai pagar {1}{2}", p.FullName, Bank.Money(v), (chores ? Tr.F(" por tarefa feita por {0}, no fim do ciclo.", c.FirstName) : Tr.F(" a cada {0} dia(s) a {1}. Faça as tarefas de casa todos os dias!", st.AllowanceIntervalDays, c.FirstName))));
        }

        /// <summary>Liga a mesada (ou o dinheiro por tarefas) do filho, paga por esse pai/mae, com o valor dado.</summary>
        private static void Activate(SimDescription c, SimDescription p, bool chores, int v)
        {
            EconomySettings st = Store.Settings;
            AllowanceRecord rec = Find(c.SimDescriptionId);
            if (rec == null) { rec = new AllowanceRecord(); rec.Id = Store.NewId(); rec.ChildId = c.SimDescriptionId; Store.Data.Allowances.Add(rec); }
            bool fresh = !rec.Active;
            rec.ParentId = p.SimDescriptionId;
            rec.LastRequestDay = Today;
            if (chores) { rec.PaysChores = true; rec.ChorePay = v; } else rec.Amount = v;
            if (fresh)
            {
                rec.Active = true;
                rec.StartDay = Today;
                rec.NextDay = Today + Math.Max(1, st.AllowanceIntervalDays);
                rec.Missed = 0; rec.MissedThisCycle = 0; rec.ChoresDone = 0;
            }
            Bank.AddTxn(c.Household != null ? c.Household.HouseholdId : 0, c.SimDescriptionId, chores ? "Pagamento de tarefas" : "Mesada", 0,
                p.FullName + " paga " + Bank.Money(v) + (chores ? " por tarefa" : " a cada " + st.AllowanceIntervalDays + " dia(s)"));
        }

        /// <summary>"Dar mesada": o pai/mae pode dar se o filho ainda nao recebe mesada (de ninguem).</summary>
        public static bool CanGive(SimDescription parent, SimDescription child)
        {
            if (!Store.Settings.AllowanceEnabled || !Eligible(child) || parent == null || parent.IsDead) return false;
            bool isParent = false;
            foreach (SimDescription x in Parents(child)) if (x.SimDescriptionId == parent.SimDescriptionId) isParent = true;
            if (!isParent) return false;
            AllowanceRecord r = Find(child.SimDescriptionId);
            if (r == null || !r.Active) return true;
            return r.ParentId == parent.SimDescriptionId && r.Amount <= 0;
        }

        /// <summary>O pai/mae conversa com o filho ("Chat") e, quando a conversa termina, a mesada comeca no valor sugerido (padrao 100).</summary>
        public static void Give(SimDescription p, SimDescription c)
        {
            if (!CanGive(p, c)) return;
            bool done = false;
            Sims3.Gameplay.Autonomy.Callback after = delegate (Sim sim, float x)
            {
                if (done) return;
                done = true;
                Later(delegate { Granted(p, c); });
            };
            if (!PushSocial(p, c, "Chat", after)) { if (!done) { done = true; Granted(p, c); } }
        }

        private static void Granted(SimDescription p, SimDescription c)
        {
            if (!CanGive(p, c)) return;
            EconomySettings st = Store.Settings;
            int v = st.AllowanceDefault > 0 ? st.AllowanceDefault : 100;
            v = Math.Min(v, Math.Max(1, st.AllowanceMax));
            Activate(c, p, false, v);
            Say(c, Tr.F("{0} deu mesada a {1}: {2} a cada {3} dia(s). Faça as tarefas de casa todos os dias!", p.FirstName, c.FirstName, Bank.Money(v), st.AllowanceIntervalDays));
        }
        /// <summary>
        /// "Lutar contra": so para RP. O Sim desafia outro Sim e eles jogam pedra-papel-tesoura (social "RoShamBo" do jogo);
        /// 50% de chance para cada um e nenhum efeito em dinheiro.
        /// </summary>
        public static void Fight(SimDescription a, SimDescription b)
        {
            if (a == null || b == null || a.SimDescriptionId == b.SimDescriptionId) return;
            bool played = false;
            Sims3.Gameplay.Autonomy.Callback after = delegate (Sim sim, float x)
            {
                if (played) return;
                played = true;
                Later(delegate { FightResult(a, b); });
            };
            if (!PushSocial(a, b, "RoShamBo", after)) { if (!played) { played = true; FightResult(a, b); } }
        }

        /// <summary>Mesada (chores=false) ou dinheiro por tarefas (chores=true) ativo do filho que esse adulto pode cancelar
        /// (quem paga ou um dos pais).</summary>
        public static AllowanceRecord Cancellable(SimDescription child, SimDescription adult, bool chores)
        {
            if (child == null || adult == null || child.SimDescriptionId == adult.SimDescriptionId) return null;
            AllowanceRecord r = Find(child.SimDescriptionId);
            if (r == null || !r.Active || (chores ? !r.PaysChores : r.Amount <= 0)) return null;
            if (r.ParentId == adult.SimDescriptionId) return r;
            foreach (SimDescription p in Parents(child)) if (p.SimDescriptionId == adult.SimDescriptionId) return r;
            return null;
        }

        /// <summary>O filho conversa com o pai/mae e abre mao: acaba a mesada (ou o dinheiro por tarefas) e a relacao sobe.</summary>
        public static void GiveUp(SimDescription c, SimDescription p, bool chores)
        {
            if (Cancellable(c, p, chores) == null) return;
            bool done = false;
            Sims3.Gameplay.Autonomy.Callback after = delegate (Sim sim, float x)
            {
                if (done) return;
                done = true;
                Later(delegate { EndByChild(c, p, chores); });
            };
            if (!PushSocial(c, p, "Chat", after)) { if (!done) { done = true; EndByChild(c, p, chores); } }
        }

        private static void EndByChild(SimDescription c, SimDescription p, bool chores)
        {
            AllowanceRecord r = Cancellable(c, p, chores);
            if (r == null) return;
            Stop(r, chores);
            ChangeLiking(c, p, Store.Settings.AllowanceGiveUpLiking);
            Moods.Give(c, Mood.GaveUpAllowance);
            Moods.Give(p, Mood.ProudParent);
            Say(c, chores ? Tr.F("{0} abriu mão do dinheiro por tarefas feitas. {1} ficou orgulhoso(a).", c.FirstName, p.FirstName)
                          : Tr.F("{0} abriu mão da mesada. {1} ficou orgulhoso(a).", c.FirstName, p.FirstName));
        }

        /// <summary>O pai/mae corta: primeiro a bronca do jogo (como Repreender), depois acaba a mesada (ou o dinheiro por tarefas) e a relacao desce.</summary>
        public static void Cut(Sim p, Sim c, bool chores)
        {
            if (p == null || c == null || Cancellable(c.SimDescription, p.SimDescription, chores) == null) return;
            Education.PlayScold(p, c, delegate
            {
                AllowanceRecord r = Cancellable(c.SimDescription, p.SimDescription, chores);
                if (r == null) return;
                Stop(r, chores);
                ChangeLiking(c.SimDescription, p.SimDescription, -Store.Settings.AllowanceCutLiking);
                Moods.Give(c.SimDescription, Mood.NoAllowance);
                Say(c.SimDescription, chores ? Tr.F("{0} cortou o dinheiro por tarefas feitas de {1}.", p.SimDescription.FirstName, c.SimDescription.FirstName)
                                             : Tr.F("{0} cortou a mesada de {1}.", p.SimDescription.FirstName, c.SimDescription.FirstName));
            });
        }

        /// <summary>Acaba so a parte escolhida; o registro fica ativo se a outra parte continua.</summary>
        private static void Stop(AllowanceRecord r, bool chores)
        {
            if (chores) { r.PaysChores = false; r.ChoresDone = 0; }
            else { r.Amount = 0; r.MissedThisCycle = 0; r.Missed = 0; }
            if (r.Amount <= 0 && !r.PaysChores) r.Active = false;
        }

        /// <summary>Muda a relacao (Liking, -100 a 100) entre os dois Sims, com o efeito visual do jogo quando os dois estao no mundo.</summary>
        public static void ChangeLiking(SimDescription a, SimDescription b, int change)
        {
            if (change == 0 || a == null || b == null) return;
            try
            {
                Relationship rel = Relationship.Get(a, b, true);
                if (rel == null || rel.LTR == null) return;
                Sim sa = a.CreatedSim, sb = b.CreatedSim;
                if (sa != null && sb != null) rel.LTR.UpdateLikingAndShowLikingVFX(change, sa, sb);
                else rel.LTR.UpdateLiking(change);
            }
            catch (Exception ex) { Log.Write("Relacao: " + ex.Message); }
        }

        private static void FightResult(SimDescription a, SimDescription b)
        {
            RpsResult r = Rps.Play(Rps.Rounds);
            Rps.Reward(a, b, r);
            Ui.Show(Tr.T("Pedra, papel e tesoura"), Rps.Report(a, b, r));
        }

        // ---------------- processamento diario ----------------

        public static void Daily(int today)
        {
            EconomySettings st = Store.Settings;
            if (!st.AllowanceEnabled) return;
            foreach (AllowanceRecord r in new List<AllowanceRecord>(Store.Data.Allowances))
            {
                if (!r.Active) continue;
                SimDescription c = SimDescription.Find(r.ChildId);
                SimDescription p = SimDescription.Find(r.ParentId);
                if (c == null || c.IsDead || !Eligible(c)) { r.Active = false; continue; }
                if (p == null || p.IsDead) { r.Active = false; Say(c, Tr.F("{0}: a mesada acabou porque o pagador não está mais disponível.", c.FirstName)); continue; }

                CheckYesterday(r, c, p, today);
                if (!r.Active) continue;
                if (today < r.NextDay) continue;
                // Aba Automatico desligada: quem paga (familia jogada) paga na caixa de correio; o mod so avisa no dia.
                if (!st.AutoPayAllowance && p.Household != null && p.Household == Household.ActiveHousehold)
                {
                    if (today == r.NextDay)
                        Say(p, Tr.F("A mesada de {0} venceu: {1}. {2} paga na caixa de correio (Contas e impostos › Pagar mesada).", c.FirstName, Bank.Money(DueAmount(r)), p.FirstName));
                    continue;
                }
                Pay(r, c, p, today);
            }
            Chores.Prune(today);
        }

        private static int DueAmount(AllowanceRecord r)
        {
            int penalty = (int)((long)r.Amount * Math.Max(0, Store.Settings.ChoreMissPenaltyPct) / 100 * r.MissedThisCycle);
            int chores = r.PaysChores ? r.ChoresDone * Math.Max(0, r.ChorePay) : 0;
            return Math.Max(0, r.Amount - penalty) + chores;
        }

        /// <summary>Mesadas vencidas que esse Sim paga (pagamento manual, caixa de correio).</summary>
        public static List<AllowanceRecord> DueBy(SimDescription p)
        {
            List<AllowanceRecord> l = new List<AllowanceRecord>();
            if (p == null || !Store.Settings.AllowanceEnabled) return l;
            foreach (AllowanceRecord r in Store.Data.Allowances)
                if (r.Active && r.ParentId == p.SimDescriptionId && Bank.Today >= r.NextDay) l.Add(r);
            return l;
        }

        public static int DueTotal(SimDescription p) { int t = 0; foreach (AllowanceRecord r in DueBy(p)) t += DueAmount(r); return t; }

        /// <summary>Paga agora as mesadas vencidas desse Sim (caixa de correio).</summary>
        public static void PayDue(SimDescription p)
        {
            foreach (AllowanceRecord r in DueBy(p))
            {
                SimDescription c = SimDescription.Find(r.ChildId);
                if (c != null) Pay(r, c, p, Bank.Today);
            }
        }

        private static void CheckYesterday(AllowanceRecord r, SimDescription c, SimDescription p, int today)
        {
            EconomySettings st = Store.Settings;
            int y = today - 1;
            int req = Chores.Required(c);
            if (req == 0 || y < r.StartDay || r.Amount <= 0) return;
            if ((Chores.MaskOf(c, y) & req) == req) { r.Missed = 0; return; }

            r.Missed++;
            r.MissedThisCycle++;
            string dis = p.IsFemale ? "desapontada" : "desapontado";
            if (st.ChoreMaxMisses > 0 && r.Missed >= st.ChoreMaxMisses)
            {
                r.Active = false;
                Say(c, Tr.F("{0} cortou a mesada de {1} depois de {2} dias sem tarefas. Você pode pedir de novo depois.", p.FirstName, c.FirstName, r.Missed));
                Bank.AddTxn(c.Household != null ? c.Household.HouseholdId : 0, c.SimDescriptionId, "Mesada", 0, "Mesada cortada por falta de tarefas");
                Moods.Give(c, Mood.NoAllowance);
                Moods.Give(p, Mood.Disappointed);
                return;
            }
            Say(c, Tr.F("{0} está {1} com {2}: as tarefas de casa de ontem ficaram sem fazer ({3}{4} dia(s) seguido(s)). Seja melhor!", p.FirstName, dis, c.FirstName, r.Missed, (st.ChoreMaxMisses > 0 ? "/" + st.ChoreMaxMisses : "")), Note.Chores);
            Moods.Give(p, Mood.Disappointed);
        }

        private static void Pay(AllowanceRecord r, SimDescription c, SimDescription p, int today)
        {
            EconomySettings st = Store.Settings;
            int penalty = (int)((long)r.Amount * Math.Max(0, st.ChoreMissPenaltyPct) / 100 * r.MissedThisCycle);
            int allowance = Math.Max(0, r.Amount - penalty);
            int chores = r.PaysChores ? r.ChoresDone * Math.Max(0, r.ChorePay) : 0;
            int total = allowance + chores;
            if (total <= 0)
            {
                Moods.Give(c, Mood.NoAllowance);
                if (r.Amount > 0) Say(c, Tr.F("{0} ficou sem mesada esta vez (descontos de {1}).", c.FirstName, Bank.Money(penalty)));
                else Say(c, Tr.F("{0} não fez nenhuma tarefa paga neste ciclo.", c.FirstName));
                Reset(r, today);
                return;
            }

            string text = Tr.F("Mesada de {0} paga por {1}", c.FullName, p.FullName);
            if (!Bank.Transfer(p, c, total, "Mesada", text))
            {
                r.NextDay = today + 1;   // tenta de novo amanha
                Say(p, Tr.F("{0} não tem dinheiro para a mesada de {1} ({2}). Nova tentativa amanhã.", p.FirstName, c.FirstName, Bank.Money(total)));
                return;
            }
            int toSave = (int)((long)total * Math.Max(0, Math.Min(100, st.AllowanceSavePct)) / 100);
            int saved = toSave > 0 && !BillsApi.SavingsTaken ? Bank.ToSavings(c, toSave) : 0;
            string msg = Tr.F("{0} recebeu {1} de mesada de {2}", c.FirstName, Bank.Money(total), p.FirstName);
            if (penalty > 0) msg += Tr.F(" (descontos por tarefas não feitas: {0})", Bank.Money(penalty));
            if (chores > 0) msg += Tr.F(". Tarefas pagas: {0} x {1}", r.ChoresDone, Bank.Money(r.ChorePay));
            if (saved > 0) msg += Tr.F(". {0} foram para o cofrinho", Bank.Money(saved));
            Say(c, msg + ".");
            Say(p, msg + ".");
            Moods.Give(c, Mood.Allowance);
            Reset(r, today);
        }

        private static void Reset(AllowanceRecord r, int today)
        {
            r.NextDay = today + Math.Max(1, Store.Settings.AllowanceIntervalDays);
            r.MissedThisCycle = 0;
            r.ChoresDone = 0;
        }
    }

    /// <summary>Tarefas de casa: o jogo avisa quando o Sim faz cada uma (eventos publicos); o mod so anota.</summary>
    public static class Chores
    {
        public const int Homework = 1, Dishes = 2, Plants = 4, Bed = 8, Trash = 16;

        private static readonly List<EventListener> sListeners = new List<EventListener>();

        public static void Attach()
        {
            Detach();
            sListeners.Add(EventTracker.AddListener(EventTypeId.kDidHomework, delegate (Event e) { return Mark(e, Homework); }));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kWashedOneDish, delegate (Event e) { return Mark(e, Dishes); }));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kWateredPlant, delegate (Event e) { return Mark(e, Plants); }));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kMadeBed, delegate (Event e) { return Mark(e, Bed); }));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kTookOutTrash, delegate (Event e) { return Mark(e, Trash); }));
        }

        public static void Detach()
        {
            foreach (EventListener l in sListeners)
            {
                try { EventTracker.RemoveListener(l); } catch { }
            }
            sListeners.Clear();
        }

        public static string Name(int bit)
        {
            switch (bit)
            {
                case Homework: return "Lição de casa";
                case Dishes: return "Lavar louça";
                case Plants: return "Regar plantas";
                case Bed: return "Arrumar a cama";
                default: return "Levar o lixo";
            }
        }

        public static int Required(SimDescription sd)
        {
            EconomySettings s = Store.Settings;
            int m = 0;
            if (s.ChoreHomework && (sd.Child || sd.Teen)) m |= Homework;
            if (s.ChoreDishes) m |= Dishes;
            if (s.ChorePlants) m |= Plants;
            if (s.ChoreBed) m |= Bed;
            if (s.ChoreTrash) m |= Trash;
            return m;
        }

        public static int MaskOf(SimDescription sd, int day)
        {
            foreach (ChoreDay d in Store.Data.ChoreDays)
            {
                if (d.SimId == sd.SimDescriptionId && d.Day == day) return d.Mask;
            }
            return 0;
        }

        private static ListenerAction Mark(Event e, int bit)
        {
            try
            {
                Sim sim = e.Actor as Sim;
                if (sim != null && sim.SimDescription != null) Mark(sim.SimDescription, bit);
            }
            catch (Exception ex) { Log.Write("Chores: " + ex.Message); }
            return ListenerAction.Keep;
        }

        public static void Mark(SimDescription sd, int bit)
        {
            if (!Store.Settings.Enabled || !Store.Settings.AllowanceEnabled || !Allowances.Eligible(sd)) return;
            if ((Required(sd) & bit) == 0) return;
            int today = Bank.Today;
            ChoreDay day = null;
            foreach (ChoreDay d in Store.Data.ChoreDays)
            {
                if (d.SimId == sd.SimDescriptionId && d.Day == today) { day = d; break; }
            }
            if (day == null)
            {
                day = new ChoreDay();
                day.SimId = sd.SimDescriptionId;
                day.Day = today;
                Store.Data.ChoreDays.Add(day);
            }
            if ((day.Mask & bit) != 0) return;
            day.Mask |= bit;

            AllowanceRecord rec = Allowances.Find(sd.SimDescriptionId);
            if (rec != null && rec.Active) rec.ChoresDone++;
            int req = Required(sd);
            int done = 0, total = 0;
            for (int b = 1; b <= Trash; b <<= 1)
            {
                if ((req & b) == 0) continue;
                total++;
                if ((day.Mask & b) != 0) done++;
            }
            string extra = done == total ? Tr.T(" Todas as tarefas de hoje foram feitas!") : "";
            if (rec != null && rec.Active && rec.PaysChores) extra += Tr.F(" (+{0} no fim do ciclo)", Bank.Money(rec.ChorePay));
            if (done == total) Moods.Give(sd, Mood.ChoresDone);
            Allowances.Say(sd, Tr.F("{0}: {1} feito(a)! {2}/{3}.{4}", sd.FirstName, Name(bit), done, total, extra), Note.Chores);
        }

        /// <summary>Quantas tarefas de hoje ainda faltam.</summary>
        public static int PendingCount(SimDescription sd)
        {
            int req = Required(sd), mask = MaskOf(sd, Bank.Today), n = 0;
            for (int bit = 1; bit <= Trash; bit <<= 1)
                if ((req & bit) != 0 && (mask & bit) == 0) n++;
            return n;
        }

        /// <summary>Texto do "Tarefas que faltam": primeiro as que ainda não foram feitas, depois as feitas.</summary>
        public static string PendingText(SimDescription sd)
        {
            int req = Required(sd), mask = MaskOf(sd, Bank.Today);
            System.Text.StringBuilder todo = new System.Text.StringBuilder(), done = new System.Text.StringBuilder();
            for (int bit = 1; bit <= Trash; bit <<= 1)
            {
                if ((req & bit) == 0) continue;
                if ((mask & bit) == 0) todo.Append("- ").Append(Tr.T(Name(bit))).Append('\n');
                else done.Append("- ").Append(Tr.T(Name(bit))).Append('\n');
            }
            if (todo.Length == 0 && done.Length == 0) return Tr.T("Nenhuma tarefa configurada.");
            string s = todo.Length > 0 ? Tr.T("Ainda falta fazer hoje:") + "\n" + todo : Tr.T("Todas as tarefas de hoje foram feitas!") + "\n";
            if (done.Length > 0) s += "\n" + Tr.T("Já feitas:") + "\n" + done;
            AllowanceRecord rec = Allowances.Find(sd.SimDescriptionId);
            if (rec != null && rec.Active && rec.PaysChores) s += "\n" + Tr.F("Cada tarefa feita vale {0}.", Bank.Money(rec.ChorePay));
            return s;
        }

        public static string TodayText(SimDescription sd)
        {
            int req = Required(sd), mask = MaskOf(sd, Bank.Today);
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            for (int bit = 1; bit <= Trash; bit <<= 1)
            {
                if ((req & bit) == 0) continue;
                b.Append((mask & bit) != 0 ? Tr.T("[x] ") : "[ ] ").Append(Name(bit)).Append('\n');
            }
            if (b.Length == 0) b.Append(Tr.T("Nenhuma tarefa configurada."));
            AllowanceRecord rec = Allowances.Find(sd.SimDescriptionId);
            if (rec != null && rec.Active)
            {
                if (rec.Amount > 0) b.Append(Tr.T("\nMesada: ")).Append(Bank.Money(rec.Amount)); b.Append(Tr.T("\nPróximo pagamento em ")).Append(Math.Max(0, rec.NextDay - Bank.Today)).Append(Tr.T(" dia(s)"));
                if (rec.PaysChores) b.Append(Tr.T("\nTarefas pagas neste ciclo: ")).Append(rec.ChoresDone).Append(Tr.T(" x ")).Append(Bank.Money(rec.ChorePay));
                if (rec.Missed > 0) b.Append(Tr.T("\nDias seguidos sem tarefas: ")).Append(rec.Missed);
            }
            return b.ToString();
        }

        /// <summary>Uma vez por dia, na hora configurada: crianças e adolescentes da casa ativa que estão em casa, acordados,
        /// e ainda não fizeram todas as tarefas do dia vão fazer as que faltam (lição, louça, plantas, cama, lixo).</summary>
        public static void Hourly(Household h)
        {
            EconomySettings s = Store.Settings;
            if (h == null || s.AutoChoresOff || h.LotHome == null) return;
            int hour = s.AutoChoresHour > 0 ? s.AutoChoresHour : 17;
            if ((int)SimClock.HoursPassedOfDay != hour) return;
            int today = Bank.Today;
            if (Store.Data.LastAutoChoresDay == today) return;
            Store.Data.LastAutoChoresDay = today;
            foreach (Sim sim in new List<Sim>(h.Sims))
            {
                try
                {
                    SimDescription sd = sim.SimDescription;
                    if (sd == null || !(sd.Child || sd.Teen) || sim.LotCurrent != h.LotHome || sim.IsSleeping) continue;
                    int req = Required(sd);
                    int missing = req & ~MaskOf(sd, today);
                    if (missing == 0) continue;
                    int n = Education.AutoChores(sim, missing);
                    if (n > 0) Allowances.Say(sd, Tr.F("{0} foi fazer as tarefas que faltavam hoje ({1}).", sd.FirstName, n), Note.Chores);
                }
                catch (Exception ex) { Log.Write("Tarefas sozinhos: " + ex.Message); }
            }
        }

        public static void Prune(int today)
        {
            Store.Data.ChoreDays.RemoveAll(delegate (ChoreDay d) { return today - d.Day > 14; });
        }
    }

    /// <summary>Cofrinho: o dinheiro e do Sim; o rendimento semanal e pago pelo cofre do governo (nunca criado do nada).</summary>
    public static class Savings
    {
        public static void Daily(int today)
        {
            EconomySettings st = Store.Settings;
            if (BillsApi.SavingsTaken || Store.Data.LastSavingsDay < 0) { Store.Data.LastSavingsDay = today; return; }
            if (today - Store.Data.LastSavingsDay < 7) return;
            Store.Data.LastSavingsDay = today;
            foreach (SimAccount a in Store.Data.Accounts)
            {
                if (a.Savings <= 0) continue;
                Household h = Bank.FindHousehold(a.HouseholdId);
                if (h == null) continue;
                int interest = (int)((long)a.Savings * st.SavingsInterestx10 / 1000);
                interest = Math.Min(interest, Store.Data.VaultBalance);
                if (interest <= 0) continue;
                Store.Data.VaultBalance -= Add(h, a, interest);
            }
        }

        /// <summary>Rendimento: põe dinheiro novo no cofrinho do Sim. Devolve quanto entrou (o jogo tem um teto).</summary>
        internal static int Add(Household h, SimAccount a, int amount)
        {
            int before = h.FamilyFunds;
            Bank.ModifyGameFunds(h, amount);
            int real = h.FamilyFunds - before;
            a.Savings += real;
            Bank.AddTxn(h.HouseholdId, a.SimId, "Rendimento cofrinho", real, "");
            if (real > 0) Moods.Give(SimDescription.Find(a.SimId), Mood.SavingsGrew);
            return real;
        }
    }

    /// <summary>Doacoes ocasionais de outras familias e doacao manual.</summary>
    public static class Donations
    {
        public static void Daily(Household h, int today)
        {
            EconomySettings st = Store.Settings;
            if (!st.DonationEnabled || st.DonationPerSim <= 0) return;
            HouseholdState state = Store.State(h.HouseholdId);
            if (state.LastDonationDay < 0) { state.LastDonationDay = today; return; }
            if (today - state.LastDonationDay < Math.Max(1, st.DonationIntervalDays)) return;
            state.LastDonationDay = today;
            if (Allowances.Rnd.Next(100) >= st.DonationChancePct) return;

            List<SimDescription> members = new List<SimDescription>();
            foreach (SimDescription sd in h.AllSimDescriptions)
            {
                if (sd != null && sd.IsHuman && !sd.IsDead) members.Add(sd);
            }
            int amount = st.DonationPerSim * members.Count;
            if (amount <= 0) return;

            // O doador e outra familia que realmente tem o dinheiro (nada e criado).
            List<Household> donors = new List<Household>();
            foreach (Household o in Household.sHouseholdList)
            {
                if (o == null || o == h || o.IsServiceNpcHousehold || o.IsTouristHousehold || o.IsAlienHousehold || o.IsPreviousTravelerHousehold) continue;
                if (o.FamilyFunds >= amount + 2000) donors.Add(o);
            }
            if (donors.Count == 0) return;
            Household donor = donors[Allowances.Rnd.Next(donors.Count)];
            Bank.Normalize(donor);
            Bank.ModifyGameFunds(donor, -amount);
            Bank.Normalize(donor);
            foreach (SimDescription sd in members)
            {
                Bank.Deposit(h, sd, st.DonationPerSim, st.DonationPerSim, "Doação", "Doação da família " + donor.Name);
            }
            Moods.GiveAll(h, Mood.Donation);
            if (h == Household.ActiveHousehold)
            {
                Ui.Notify(Tr.F("Doação! A família {0} enviou {1} para cada Sim da casa ({2}).", donor.Name, Bank.Money(st.DonationPerSim), Bank.Money(amount)), Note.Donations);
            }
        }

        /// <summary>Doacao manual do Sim para outra familia. Retorna null se deu certo.</summary>
        public static string Give(SimDescription from, Household to, int amount)
        {
            if (from == null || from.Household == null || to == null) return Tr.T("Destino inválido.");
            if (to == from.Household) return Tr.T("Escolha outra família.");
            if (amount <= 0) return Tr.T("Valor inválido.");
            if (!Bank.Withdraw(from.Household, from, amount, true, "Doação enviada", "Para a família " + to.Name)) return Tr.T("Dinheiro insuficiente.");
            Bank.Deposit(to, null, amount, 0, "Doação recebida", "De " + from.FullName);
            Moods.Give(from, Mood.Generous);
            return null;
        }
    }

    /// <summary>Separacao: o mod nota que um casal deixou de ser casado e aplica o acerto e a pensao alimenticia.</summary>
    public static class Divorces
    {
        public static void Daily(int today)
        {
            EconomySettings st = Store.Settings;
            if (!st.DivorceEnabled) return;
            Watch();
            Alimony(today);
        }

        private static SimDescription SpouseOf(SimDescription sd)
        {
            try
            {
                Genealogy g = sd.Genealogy;
                if (g == null || g.Spouse == null) return null;
                return g.Spouse.SimDescription;
            }
            catch { return null; }
        }

        private static void Watch()
        {
            // 1) registra casais atuais das familias acompanhadas
            foreach (Household h in Bank.TrackedHouseholds())
            {
                foreach (SimDescription sd in h.AllSimDescriptions)
                {
                    if (sd == null || sd.IsDead || !sd.IsHuman) continue;
                    SimDescription sp = SpouseOf(sd);
                    if (sp == null || sp.IsDead) continue;
                    bool have = false;
                    foreach (CoupleRecord c in Store.Data.Couples)
                    {
                        if (c.SimId == sd.SimDescriptionId && c.SpouseId == sp.SimDescriptionId) { have = true; break; }
                    }
                    if (!have)
                    {
                        CoupleRecord c = new CoupleRecord();
                        c.SimId = sd.SimDescriptionId; c.SpouseId = sp.SimDescriptionId;
                        Store.Data.Couples.Add(c);
                    }
                }
            }
            // 2) casais que deixaram de ser casados
            foreach (CoupleRecord c in new List<CoupleRecord>(Store.Data.Couples))
            {
                SimDescription a = SimDescription.Find(c.SimId);
                SimDescription b = SimDescription.Find(c.SpouseId);
                if (a == null || b == null || a.IsDead || b.IsDead) { Store.Data.Couples.Remove(c); continue; }
                SimDescription now = SpouseOf(a);
                if (now != null && now.SimDescriptionId == b.SimDescriptionId) continue;
                Store.Data.Couples.Remove(c);
                // remove o registro espelhado e trata o acerto uma unica vez
                Store.Data.Couples.RemoveAll(delegate (CoupleRecord m) { return m.SimId == b.SimDescriptionId && m.SpouseId == a.SimDescriptionId; });
                Settle(a, b);
            }
        }

        private static void Settle(SimDescription a, SimDescription b)
        {
            EconomySettings st = Store.Settings;
            Joints.CloseBetween(a, b);
            int wa = Bank.Personal(a), wb = Bank.Personal(b);
            SimDescription payer = wa >= wb ? a : b;
            SimDescription receiver = payer == a ? b : a;
            int settle = (int)((long)Bank.Personal(payer) * Math.Max(0, st.SettlementPct) / 100);
            string text = Tr.F("{0} e {1} se separaram.", payer.FullName, receiver.FullName);
            if (settle > 0 && Bank.Transfer(payer, receiver, settle, "Acerto da separação", text)) text += Tr.F(" Acerto: {0}.", Bank.Money(settle));
            if (st.AlimonyAmount > 0 && st.AlimonyWeeks > 0)
            {
                AlimonyRecord r = new AlimonyRecord();
                r.Id = Store.NewId();
                r.PayerId = payer.SimDescriptionId;
                r.ReceiverId = receiver.SimDescriptionId;
                r.Amount = st.AlimonyAmount;
                r.WeeksLeft = st.AlimonyWeeks;
                r.NextDay = Bank.Today + 7;
                Store.Data.Alimonies.Add(r);
                text += Tr.F(" Pensão alimentícia: {0} por semana durante {1} semana(s).", Bank.Money(r.Amount), r.WeeksLeft);
            }
            Allowances.Say(payer, text, Note.Alimony);
            if (receiver.Household != payer.Household) Allowances.Say(receiver, text, Note.Alimony);
        }

        private static void Alimony(int today)
        {
            foreach (AlimonyRecord r in new List<AlimonyRecord>(Store.Data.Alimonies))
            {
                SimDescription p = SimDescription.Find(r.PayerId);
                SimDescription q = SimDescription.Find(r.ReceiverId);
                if (p == null || q == null || p.IsDead || q.IsDead || r.WeeksLeft <= 0) { Store.Data.Alimonies.Remove(r); continue; }
                if (today < r.NextDay) continue;
                if (!Store.Settings.AutoPayAlimony && p.Household != null && p.Household == Household.ActiveHousehold)
                {
                    if (today == r.NextDay)
                        Allowances.Say(p, Tr.F("A pensão alimentícia para {0} venceu: {1}. {2} paga na caixa de correio (Contas e impostos › Pagar pensão alimentícia).", q.FirstName, Bank.Money(r.Amount), p.FirstName), Note.Alimony);
                    continue;
                }
                PayAlimony(r, p, q, today);
            }
        }

        /// <summary>Pensoes alimenticias vencidas que esse Sim paga.</summary>
        public static List<AlimonyRecord> AlimonyDueBy(SimDescription p)
        {
            List<AlimonyRecord> l = new List<AlimonyRecord>();
            if (p == null) return l;
            foreach (AlimonyRecord r in Store.Data.Alimonies)
                if (r.PayerId == p.SimDescriptionId && r.WeeksLeft > 0 && Bank.Today >= r.NextDay) l.Add(r);
            return l;
        }

        /// <summary>Paga agora uma pensao alimenticia vencida (linha escolhida na janela).</summary>
        public static void PayAlimonyOne(AlimonyRecord r)
        {
            SimDescription p = SimDescription.Find(r.PayerId), q = SimDescription.Find(r.ReceiverId);
            if (p == null || q == null || q.IsDead || r.WeeksLeft <= 0) return;
            if (Bank.Today < r.NextDay) { Ui.Notify(Tr.T("Nenhuma pensão a pagar agora.")); return; }
            PayAlimony(r, p, q, Bank.Today);
        }

        /// <summary>Paga agora as pensoes alimenticias vencidas desse Sim (caixa de correio).</summary>
        public static void PayAlimonyDue(SimDescription p)
        {
            foreach (AlimonyRecord r in AlimonyDueBy(p))
            {
                SimDescription q = SimDescription.Find(r.ReceiverId);
                if (q != null && !q.IsDead) PayAlimony(r, p, q, Bank.Today);
            }
        }

        private static void PayAlimony(AlimonyRecord r, SimDescription p, SimDescription q, int today)
        {
            {
                if (Bank.Transfer(p, q, r.Amount, "Pensão alimentícia", p.FullName + " -> " + q.FullName))
                {
                    r.WeeksLeft--;
                    r.NextDay = today + 7;
                    Allowances.Say(q, Tr.F("{0} recebeu {1} de pensão alimentícia de {2}.", q.FirstName, Bank.Money(r.Amount), p.FirstName), Note.Alimony);
                    if (r.WeeksLeft <= 0) Store.Data.Alimonies.Remove(r);
                }
                else
                {
                    r.NextDay = today + 1;
                    Allowances.Say(p, Tr.F("{0} não tem dinheiro para a pensão alimentícia ({1}). Nova tentativa amanhã.", p.FirstName, Bank.Money(r.Amount)), Note.Alimony);
                }
            }
        }
    }
}
