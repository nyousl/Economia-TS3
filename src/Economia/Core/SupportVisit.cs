using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.ActorSystems.Children;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Faço quem paga a pensão visitar o FILHO: toca a campainha, espera ser convidado, fica umas 2 h com o filho usando só
    /// ações do próprio jogo e vai embora sozinho.
    /// Primeiro cuido do que falta, como a babá do jogo: fralda, mamadeira ou cadeirão, berço, comida, companhia e dever de casa
    /// (só dos filhos dele). Sem nada para cuidar, brinco com o filho; com ele dormindo, arrumo a casa.
    /// Entre um contato e outro dou uma folga à criança (Rest): nela só cuido do que é urgente.
    /// Bebê e criança pequena: Snuggle, PlayWith, TossInAir, Tickle, PlayPeekAboo (o jogo pega no colo e devolve ao berço).
    /// Criança e adolescente: interações sociais da tabela SocialData_BaseGame permitidas de adulto para C,T.
    /// Não guardo nada no save: se carregar o jogo no meio, ela vira uma visita comum do jogo.
    /// </summary>
    public static class SupportVisit
    {
        private const float StayHours = 2f, BabyRestHours = 0.75f, KidRestHours = 0.25f, WaitHours = 3f, TravelHours = 2f;

        private class Visit
        {
            public Sim Guest;
            public SimDescription Child;
            public Lot Lot;
            public InteractionInstance Go, Act, KidAct;
            public Sim KidDoing;
            public Dictionary<string, float> Tried = new Dictionary<string, float>();
            public float Sent, In = -1f, Retry, Rest;
            public int Acts;
            public string Last;
            public bool WasThere, Asked, Touched;   // Touched: mexeu com a criança, dou folga quando acabar
            public bool Soft;   // Soft: brincando ou arrumando, posso parar para cuidar
        }

        private static readonly List<Visit> sVisits = new List<Visit>();
        private static readonly Random sRnd = new Random();
        private static AlarmHandle sTick = AlarmHandle.kInvalidHandle;

        private static readonly string[] BabyActs = { "Snuggle", "PlayWith" };
        private static readonly string[] ToddlerActs = { "Snuggle", "TossInAir", "Tickle", "PlayPeekAboo", "TeachToWalk", "TeachToTalk" };
        private static readonly string[] KidActs = { "Family Hug", "Ask About School", "Play Catch", "Tell Joke", "Make Silly Face", "Tell Story", "Chat" };

        private static float Now() { return Bank.Today * 24f + SimClock.HoursPassedOfDay; }

        /// <summary>Ao carregar o mundo: esquece visitas de outro save.</summary>
        public static void Reset()
        {
            sVisits.Clear();
            sTick = AlarmHandle.kInvalidHandle;
        }

        public static void Begin(Sim guest, SimDescription child, Lot lot, InteractionInstance go)
        {
            Visit v = new Visit();
            v.Guest = guest; v.Child = child; v.Lot = lot; v.Go = go; v.Sent = Now();
            sVisits.Add(v);
            if (sTick == AlarmHandle.kInvalidHandle)
                sTick = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, Tick, 1f, TimeUnit.Minutes, "Economia visita", AlarmType.NeverPersisted, null);
        }

        /// <summary>Está vindo visitar o filho ou já está com ele.</summary>
        public static bool Has(Sim s)
        {
            foreach (Visit v in sVisits) if (v.Guest == s) return true;
            return false;
        }

        /// <summary>Ação que ele começou sozinho, sem eu mandar. Na visita, sou eu que marco a hora de cuidar e de brincar.</summary>
        internal static bool Unasked(Sim s, InteractionInstance i)
        {
            foreach (Visit v in sVisits) if (v.Guest == s) return v.Act == null || !s.InteractionQueue.HasInteraction(v.Act);
            return false;
        }

        private static void Tick()
        {
            foreach (Visit v in sVisits.ToArray())
            {
                bool more = false;
                try { more = Step(v); }
                catch (Exception ex) { Log.Write("Visita ao filho: " + ex.Message); }
                if (!more) sVisits.Remove(v);
            }
            if (sVisits.Count == 0 && sTick != AlarmHandle.kInvalidHandle)
            {
                AlarmManager.Global.RemoveAlarm(sTick);
                sTick = AlarmHandle.kInvalidHandle;
            }
        }

        /// <summary>Um passo a cada minuto do jogo; false = a visita acabou.</summary>
        private static bool Step(Visit v)
        {
            Sim g = v.Guest;
            if (g == null || g.HasBeenDestroyed || g.InteractionQueue == null || g.IsSelectable) return false;
            float now = Now();
            bool here = g.LotCurrent == v.Lot;
            if (v.In < 0f)
            {
                // com a chave, entra assim que pisa no lote
                if (here && !g.IsGreetedOnLot(v.Lot) && HouseKey.Has(g.SimDescription, v.Lot.Household)) HouseKey.LetIn(g, v.Lot);
                if (here && g.IsGreetedOnLot(v.Lot)) v.In = now;      // convidaram para entrar
                else if (here)
                {
                    v.WasThere = true;
                    if (!v.Asked && NoBell(v.Lot) && SomeoneToAnswer(v.Lot))
                    {
                        v.Asked = true;
                        Allowances.Later(delegate { AskIn(v); });   // dialogo fora do alarme do relogio
                    }
                    return now - v.Sent < WaitHours;
                }
                else if (v.WasThere) return false;                    // ninguem atendeu e ele foi embora
                else if (now - v.Sent >= TravelHours)
                {
                    // nao conseguiu vir a tempo: desiste, para nao aparecer de noite
                    if (v.Go != null && g.InteractionQueue.HasInteraction(v.Go)) g.InteractionQueue.CancelInteraction(v.Go, false);
                    return false;
                }
                else return true;
            }
            if (!here) return false;
            if (v.Child == null || v.Child.IsDead || now - v.In >= StayHours) { Leave(v); return false; }
            bool resting = now < v.Rest;
            if (v.KidAct != null && v.KidDoing != null && !v.KidDoing.HasBeenDestroyed && v.KidDoing.InteractionQueue.HasInteraction(v.KidAct)) return true;
            bool busy = (v.Act != null && g.InteractionQueue.HasInteraction(v.Act))
                || (g.InteractionQueue.Count > 0 && !g.InteractionQueue.IsHeadInteractionAutonomous());
            if (busy)
            {
                // brincando ou arrumando a casa, e uma criança precisa de algo: paro e cuido no próximo minuto
                if (v.Soft && Care(v, true, true)) { v.Soft = false; g.InteractionQueue.CancelAllInteractions(); }
                return true;
            }
            v.Soft = false;
            if (v.Touched)
            {
                v.Touched = false;
                v.Rest = now + (v.Child.ToddlerOrBelow ? BabyRestHours : KidRestHours);
                resting = true;
                if (PutBack(v)) return true;
            }
            if (Care(v, false, resting)) { v.Retry = now + 2f / 60f; return true; }
            if (resting || now < v.Retry) return true;
            v.Retry = now + 5f / 60f;      // entre uma brincadeira e outra, tenta de 5 em 5 minutos
            Sim kid = v.Child.CreatedSim;
            if (kid == null || kid.HasBeenDestroyed || kid.LotCurrent != v.Lot) return true;
            if (kid.IsSleeping) { Tidy(v); return true; }   // nao acorda
            g.InteractionQueue.CancelAutonomousInteractions();   // larga a TV ou o computador
            Next(v, kid);
            v.Soft = true;
            return true;
        }

        /// <summary>
        /// O jogo recusa como porta da frente a porta de um comodo com vaso, banheira ou chuveiro (Lot.ValidateRoomForFrontDoor):
        /// numa casa pequena com o banheiro aberto para a sala, FindFrontDoor da nulo e ninguem toca a campainha. Aqui a porta
        /// externa mais perto da caixa de correio vira a porta CALCULADA (a que o jogo mesmo escolheria). A escolhida pelo
        /// jogador (override) nao e tocada; ao sair do modo construcao o jogo recalcula, e isto roda de novo.
        /// </summary>
        public static void EnsureFrontDoor(Lot lot)
        {
            try
            {
                if (lot == null || !lot.IsResidentialLot || lot.FindCallbox() != null || lot.FindFrontDoor() != null) return;
                Mailbox box = lot.FindMailbox();
                Door best = null;
                float bestD = float.MaxValue;
                foreach (Door d in lot.GetObjects<Door>())
                {
                    if (d == null || d is IAmNotAFrontDoor || d is IElectronicGate) continue;
                    int room = lot.GetRoomConnectedToOutside(d);
                    if (room == 36863 || room == 0) continue;     // nao liga um comodo com a rua
                    float dist = (box != null ? d.GetDistanceToObject(box) : 0f) + Math.Abs(d.Level) * 100f;
                    if (dist < bestD) { best = d; bestD = dist; }
                }
                if (best == null) return;
                lot.SetFrontDoor(best, eFrontDoorType.kFrontDoorTypeCalculated, false);
                lot.FrontDoorCalculatedValidated = true;
            }
            catch (Exception ex) { Log.Write("Porta da frente: " + ex.Message); }
        }

        /// <summary>Casa sem campainha: nenhuma porta que sirva de porta da frente (EnsureFrontDoor ja tentou) e sem interfone.</summary>
        private static bool NoBell(Lot lot)
        {
            return lot.FindFrontDoor() == null && lot.FindCallbox() == null;
        }

        private static bool SomeoneToAnswer(Lot lot)
        {
            if (lot.Household == null) return false;
            foreach (Sim s in lot.Household.Sims)
                if (s != null && s.LotCurrent == lot && s.SimDescription.TeenOrAbove && !s.IsSleeping) return true;
            return false;
        }

        /// <summary>Só em casa sem campainha: assim que ele pisa no lote, toco o som e pergunto se ele pode entrar.</summary>
        private static void AskIn(Visit v)
        {
            Sim g = v.Guest;
            if (g == null || g.HasBeenDestroyed || g.LotCurrent != v.Lot || g.IsGreetedOnLot(v.Lot)) return;
            try
            {
                string bell = v.Lot.Household != null ? v.Lot.Household.DoorbellSound : null;
                Audio.StartObjectSound(g.ObjectId, string.IsNullOrEmpty(bell) ? "Doorbell_ring" : bell, false);
            }
            catch (Exception ex) { Log.Write("Campainha: " + ex.Message); }
            bool ok = Ui.Confirm(Tr.F("{0} chegou para visitar {1} e está esperando do lado de fora.\n\nDeixar entrar?",
                g.SimDescription.FirstName, v.Child.FirstName), Tr.T("Deixar entrar"), Tr.T("Agora não"));
            if (g.HasBeenDestroyed || g.LotCurrent != v.Lot) return;
            // ja respondeu: nao precisa mais ir ate a porta tocar
            if (v.Go != null && g.InteractionQueue.HasInteraction(v.Go)) g.InteractionQueue.CancelInteraction(v.Go, false);
            if (!ok)
            {
                sVisits.Remove(v);
                ChildStay.SendHome(g);
                return;
            }
            if (!VisitSituation.IsVisiting(g)) VisitSituation.SetVisitToVisitorHasRungDoorbell(g, null);
            VisitSituation.OnInvitedIn(g);          // o mesmo caminho do "Convidar para entrar" do jogo
            if (!g.IsGreetedOnLot(v.Lot)) g.GreetSimOnLot(v.Lot);
            Tick();                                  // vai logo ate o filho
        }

        // ---------------- cuidar como a babá ----------------

        /// <summary>
        /// Procuro o primeiro filho dele que precisa de algo (o visitado antes) e mando cuidar. Dos filhos de outros não cuido.
        /// Com onlyLook, só digo se há o que fazer. Não acordo quem dorme nem tiro do colo de outro Sim.
        /// Com urgent (na folga), só bebê e criança pequena com fome, fralda suja ou sono de verdade.
        /// </summary>
        private static bool Care(Visit v, bool onlyLook, bool urgent)
        {
            if (v.Lot.Household == null) return false;
            List<Sim> kids = new List<Sim>();
            foreach (Sim s in v.Lot.Household.Sims)
            {
                if (s == null || s.HasBeenDestroyed || s.LotCurrent != v.Lot || s.IsSleeping || !s.IsHuman || s.Motives == null) continue;
                if (s.SimDescription == v.Child) kids.Insert(0, s);
                else if (s.SimDescription.ChildOrBelow && Allowances.Parents(s.SimDescription).Contains(v.Guest.SimDescription)) kids.Add(s);
            }
            foreach (Sim kid in kids)
            {
                Sim holder = kid.Posture != null ? kid.Posture.Container as Sim : null;
                if (holder != null && holder != kid && holder != v.Guest) continue;
                if (kid.SimDescription.ToddlerOrBelow)
                {
                    if ((urgent ? kid.BuffManager.HasElement(BuffNames.Smelly) : Low(kid, CommodityKind.Hygiene)) && Do(v, kid, "ChangeDiaper", onlyLook)) return true;
                    if (urgent ? kid.Motives.IsHungry() : Low(kid, CommodityKind.Hunger))
                    {
                        if (kid.SimDescription.Baby) { if (Do(v, kid, "GiveBottle", onlyLook)) return true; }
                        else if (Do(v, kid, "FeedToddlerInHighChair", onlyLook) || (!Recent(v, kid, "FeedToddlerInHighChair") && Do(v, kid, "FeedOnFloor", onlyLook))) return true;
                    }
                    if (kid.Motives.IsSleepy() && Do(v, kid, "PutChildInCrib", onlyLook)) return true;
                    if (!onlyLook && !urgent && kid.Motives.IsLonely() && Do(v, kid, "Snuggle", onlyLook)) return true;
                    continue;
                }
                if (urgent) continue;
                if (kid.SimDescription.Child && kid.Motives.IsHungry() && Cook(v, kid, onlyLook)) return true;
                if (HelpHomework(v, kid, onlyLook)) return true;
                if (!onlyLook && kid.Motives.IsLonely() && Do(v, kid, "Chat", onlyLook)) return true;
            }
            return false;
        }

        /// <summary>
        /// Bebê e criança pequena: cuido antes de ficar com fome ou com a fralda suja. A babá espera o aviso porque fica o dia
        /// todo; na visita, que é curta, quase nunca daria tempo. Vai de -100 a 100, e o cuidado enche tudo: não repete à toa.
        /// </summary>
        private static bool Low(Sim kid, CommodityKind need) { return kid.Motives.GetValue(need) < 50f; }

        private static bool Recent(Visit v, Sim kid, string key)
        {
            float until;
            return v.Tried.TryGetValue(kid.SimDescription.SimDescriptionId + key, out until) && Now() < until;
        }

        /// <summary>Não repito o mesmo cuidado com a mesma criança antes desse tempo, dê certo ou não.</summary>
        private static void Wait(Visit v, Sim kid, string key, float hours)
        {
            v.Tried[kid.SimDescription.SimDescriptionId + key] = Now() + hours;
        }

        private static bool Do(Visit v, Sim kid, string key, bool onlyLook)
        {
            if (Recent(v, kid, key)) return false;
            InteractionInstance act = Create(key, v.Guest, kid);
            if (act == null) return false;
            if (onlyLook) return true;
            v.Guest.InteractionQueue.CancelAutonomousInteractions();   // larga a TV ou o computador
            if (!v.Guest.InteractionQueue.Add(act)) return false;
            Wait(v, kid, key, 0.5f);
            v.Act = act;
            v.Touched = true;
            v.Acts++;
            return true;
        }

        /// <summary>Sem comida pronta em casa, faço uma refeição (a mesma ação da babá).</summary>
        private static bool Cook(Visit v, Sim kid, bool onlyLook)
        {
            if (Recent(v, kid, "Cook") || Babysitter.NumFoodOnLot(v.Guest, Quality.Neutral) > 0) return false;
            if (onlyLook) return true;
            Wait(v, kid, "Cook", 1f);
            v.Guest.InteractionQueue.CancelAutonomousInteractions();
            if (!Babysitter.PrepareFood(v.Guest, false)) return false;
            v.Acts++;
            return true;
        }

        /// <summary>Dever de casa: só chamo se a criança está à toa, e uma vez por visita.</summary>
        private static bool HelpHomework(Visit v, Sim kid, bool onlyLook)
        {
            if (Recent(v, kid, "Homework") || kid.School == null || !kid.InteractionQueue.IsHeadInteractionAutonomous()) return false;
            Homework hw = kid.School.OwnersHomework;
            if (hw == null || hw.IsComplete() || (!kid.Inventory.Contains(hw) && hw.LotCurrent != v.Lot)) return false;
            Homework.GetHelpWithHomework act = Homework.GetHelpWithHomework.Singleton.CreateInstance(hw, kid,
                new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true) as Homework.GetHelpWithHomework;
            if (act == null || !act.Test()) return false;
            if (onlyLook) return true;
            Wait(v, kid, "Homework", 24f);
            act.SetHelper(v.Guest);
            v.Guest.InteractionQueue.CancelAutonomousInteractions();
            kid.InteractionQueue.CancelAutonomousInteractions();
            if (!kid.InteractionQueue.Add(act)) return false;
            v.KidAct = act;
            v.KidDoing = kid;
            v.Touched = true;
            v.Acts++;
            return true;
        }

        /// <summary>Terminou e ainda está com a criança no colo: devolve ao berço (ou ao chão), para ela descansar.</summary>
        private static bool PutBack(Visit v)
        {
            Sim held = v.Guest.CarryingChildPosture != null ? v.Guest.CarryingChildPosture.Child : null;
            if (held == null) return false;
            InteractionInstance act = Create("PutChildInCrib", v.Guest, held) ?? Create("PutDownChild", v.Guest, held);
            if (act == null || !v.Guest.InteractionQueue.Add(act)) return false;
            v.Act = act;
            return true;
        }

        /// <summary>Filho dormindo: arrumo a casa, como a babá.</summary>
        private static void Tidy(Visit v)
        {
            Sim g = v.Guest;
            if (Recent(v, g, "Tidy") || HomeHelp.CountDirty(v.Lot) == 0) return;
            Wait(v, g, "Tidy", 0.5f);
            InteractionInstance act = RoommateManager.CleanUpLot.Singleton.CreateInstance(v.Lot, g,
                new InteractionPriority(InteractionPriorityLevel.UserDirected), false, false);
            if (act == null) return;
            g.InteractionQueue.CancelAutonomousInteractions();
            if (!g.InteractionQueue.Add(act)) return;
            v.Act = act;
            v.Soft = true;
        }

        private static void Next(Visit v, Sim kid)
        {
            string[] acts = kid.SimDescription.Baby ? BabyActs : kid.SimDescription.Toddler ? ToddlerActs : KidActs;
            // a primeira e sempre o carinho/abraco; depois sorteia, sem repetir a anterior se der
            int start = v.Acts == 0 ? 0 : sRnd.Next(acts.Length);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < acts.Length; i++)
                {
                    string key = acts[(start + i) % acts.Length];
                    if (pass == 0 && key == v.Last) continue;
                    InteractionInstance act = Create(key, v.Guest, kid);
                    if (act == null || !v.Guest.InteractionQueue.Add(act)) continue;
                    v.Act = act; v.Last = key; v.Acts++; v.Touched = true;
                    return;
                }
            }
        }

        private static InteractionInstance Create(string key, Sim guest, Sim kid)
        {
            try
            {
                InteractionDefinition def = kid.SimDescription.ToddlerOrBelow ? BabyAction(key)
                    : new SocialInteractionA.Definition(key, new string[0], null, false);
                if (def == null) return null;
                InteractionPriority pri = new InteractionPriority(InteractionPriorityLevel.UserDirected);
                InteractionInstance act = def.CreateInstance(kid, guest, pri, false, true);
                if (act != null && act.Test()) return act;
                if (!kid.SimDescription.ToddlerOrBelow) return null;
                // bebe: sem amizade com a casa o jogo so deixa pegar no colo por conta propria (autonomo)
                act = def.CreateInstance(kid, guest, pri, true, true);
                return act != null && act.Test() ? act : null;
            }
            catch (Exception ex) { Log.Write("Visita, " + key + ": " + ex.Message); return null; }
        }

        /// <summary>As acoes com bebe sao classes internas do jogo: o Singleton (publico) e lido por reflexao.</summary>
        private static InteractionDefinition BabyAction(string name)
        {
            Type t = typeof(PickUpChild).Assembly.GetType("Sims3.Gameplay.ActorSystems.Children." + name);
            FieldInfo f = t != null ? t.GetField("Singleton", BindingFlags.Public | BindingFlags.Static) : null;
            return f != null ? f.GetValue(null) as InteractionDefinition : null;
        }

        private static void Leave(Visit v)
        {
            if (v.Acts > 0 && v.Child != null && !v.Child.IsDead)
            {
                Allowances.ChangeLiking(v.Guest.SimDescription, v.Child, 5);
                Moods.Give(v.Child, Mood.VisitTime);
                Ui.Notify(Tr.F("{0} passou um tempo com {1} e está indo embora.", v.Guest.SimDescription.FirstName, v.Child.FirstName), Note.Alimony);
            }
            ChildStay.SendHome(v.Guest);   // com o bebe no colo, o jogo devolve ao berco antes de sair; o vigia manda de novo se ele ficar
        }
    }
}
