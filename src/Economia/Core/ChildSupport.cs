using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Pensao dos filhos (o mod decide tudo; o jogador so paga quando o Sim dele deve).
    /// Existe quando um filho (bebe ate adolescente) mora numa casa e o pai/mae vivo mora em outra (casado ou nao:
    /// o que vale e morar junto). Termina quando o filho vira jovem adulto ou morre, quem paga morre ou passa a morar com ele.
    ///   - Quem paga e da familia jogada: obrigado. Toda semana vence um valor com 3 dias de prazo (botao "Pagar pensao").
    ///     Sem pagar no prazo, o Sim e preso (GoToJail da delegacia, como no fim da prisao do jogo) e o atraso passa a ser
    ///     descontado sozinho (Overdue). Se atrasar outra semana, e preso de novo.
    ///   - Quem paga e de outra familia: o mod decide pela personalidade se aceita (paga sozinho toda semana) ou recusa.
    ///     Recusou: quem cuida do filho entra com acao na prefeitura (UI/CourtInteraction) e a pensao vira obrigatoria.
    ///   - Valor: o mod decide, de 100 a 1000 por semana (1o filho de cada familia; os outros so o acrescimo), pelo salario e pelo dinheiro da familia de quem paga.
    /// </summary>
    public static class ChildSupport
    {
        public const int Pending = 0, Agreed = 1, Refused = 2, Court = 3;
        public const int MinAmount = 100, MaxAmount = 1000, DaysToPay = 3;
        private static readonly Random sRnd = new Random();
        // Prisao: tentativas da policia do mod por pagador (3 falhas = vai sozinho a delegacia) e teste DEBUG (ignora o horario).
        public static readonly Dictionary<ulong, int> sPoliceTries = new Dictionary<ulong, int>();
        public static bool sDebugAnyHour;
        public const int PoliceFrom = 8, PoliceUntil = 20;

        public static bool ValidHousehold(Household h)
        {
            return h != null && !h.IsServiceNpcHousehold && !h.IsTouristHousehold && !h.IsAlienHousehold && !h.IsPreviousTravelerHousehold;
        }

        public static bool Active(SimDescription sd)
        {
            return sd != null && sd.Household != null && sd.Household == Household.ActiveHousehold;
        }

        private static void SayBoth(ChildSupportRecord r, string text)
        {
            SimDescription p = SimDescription.Find(r.PayerId), c = SimDescription.Find(r.ChildId);
            if (Active(p) || Active(c)) Ui.Notify(text, Note.Alimony);
        }

        public static ChildSupportRecord Find(ulong child, ulong payer)
        {
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
                if (r.ChildId == child && r.PayerId == payer) return r;
            return null;
        }

        /// <summary>Casa do filho para a pensao: a de origem enquanto ele passa uns dias fora (ChildStay).</summary>
        public static Household HomeOf(SimDescription child)
        {
            if (child == null) return null;
            ulong home = ChildStay.HomeOf(child);
            if (home != 0) { Household h = Bank.FindHousehold(home); if (h != null) return h; }
            return child.Household;
        }

        /// <summary>Quem recebe: o outro pai/mae que mora com o filho; se nenhum mora, o primeiro adulto da casa do filho.</summary>
        public static SimDescription Receiver(SimDescription child)
        {
            if (child == null || HomeOf(child) == null) return null;
            foreach (SimDescription p in Allowances.Parents(child))
                if (p.Household == HomeOf(child)) return p;
            foreach (SimDescription sd in HomeOf(child).AllSimDescriptions)
                if (sd != null && !sd.IsDead && sd.YoungAdultOrAbove) return sd;
            return null;
        }

        /// <summary>Pensao que o proprio jogador paga pelo botao (quem paga e da familia jogada).</summary>
        public static bool Manual(ChildSupportRecord r)
        {
            return Active(SimDescription.Find(r.PayerId));
        }

        public static string StatusText(ChildSupportRecord r)
        {
            if (r.Overdue > 0 || (r.Owed > 0 && Manual(r) && Bank.Today >= r.DueDay)) return Tr.T("em atraso");
            switch (r.Status)
            {
                case Pending: return Tr.T("aguardando resposta");
                case Agreed: return Manual(r) ? Tr.T("obrigatória") : Tr.T("combinada");
                case Refused: return Tr.T("recusada");
                default: return Tr.T("da justiça");
            }
        }

        // ---------------- valor e decisao (o mod decide) ----------------

        /// <summary>Salario semanal aproximado do emprego atual (0 sem emprego).</summary>
        public static int WeeklyPay(SimDescription sd)
        {
            try
            {
                Sims3.Gameplay.Careers.Occupation o = sd != null ? sd.Occupation : null;
                if (o == null) return 0;
                float hours = o.DayLength > 0 ? o.DayLength : 8f;
                int days = 0, w = (int)o.DaysOfWeekToWork;
                for (int i = 0; i < 7; i++) if ((w & (1 << i)) != 0) days++;
                if (days == 0) days = 5;
                return (int)Math.Max(0f, o.PayPerHourOrStipend * hours * days);
            }
            catch { return 0; }
        }

        /// <summary>De 100 a 1000: um quarto do salario semanal mais 1/40 do dinheiro da familia de quem paga.</summary>
        public static int AmountFor(SimDescription payer)
        {
            long wealth = payer != null && payer.Household != null ? Math.Max(0, payer.Household.FamilyFunds) : 0;
            long capacity = WeeklyPay(payer) / 4 + wealth / 40;
            long v = MinAmount + (long)(MaxAmount - MinAmount) * Math.Min(capacity, 1000L) / 1000L;
            return (int)(v / 50 * 50);
        }

        /// <summary>
        /// Valor semanal desta pensao. Um pai paga o valor cheio so pelo primeiro filho (o registro mais antigo) de cada
        /// familia; cada filho a mais soma so "Pensão: acréscimo por filho a mais" (padrao 50), e o total para no teto
        /// (padrao 1500). Assim gemeos ou varios filhos nao multiplicam a pensao. Quando o primeiro cresce, o proximo vira o cheio.
        /// </summary>
        public static int WeeklyOf(ChildSupportRecord r)
        {
            if (r == null) return 0;
            EconomySettings s = Store.Settings;
            SimDescription child = SimDescription.Find(r.ChildId);
            Household home = child != null ? HomeOf(child) : null;
            List<ChildSupportRecord> g = new List<ChildSupportRecord>();
            foreach (ChildSupportRecord x in Store.Data.ChildSupports)
            {
                if (x == r || x.PayerId != r.PayerId || (x.Status != Agreed && x.Status != Court)) continue;
                SimDescription c = SimDescription.Find(x.ChildId);
                if (c != null && HomeOf(c) == home) g.Add(x);
            }
            g.Add(r);
            g.Sort(delegate (ChildSupportRecord a, ChildSupportRecord b) { return a.Id.CompareTo(b.Id); });
            int cap = s.ChildSupportCap > 0 ? s.ChildSupportCap : int.MaxValue, total = 0;
            for (int i = 0; i < g.Count; i++)
            {
                int want = i == 0 ? g[i].Amount : Math.Max(0, s.ChildSupportExtraPerChild);
                int v = Math.Max(0, Math.Min(want, cap - total));
                total += v;
                if (g[i] == r) return v;
            }
            return 0;
        }

        /// <summary>Chance (%) de aceitar pagar, pela personalidade.</summary>
        public static int AcceptChance(SimDescription p)
        {
            int c = 65;
            try
            {
                if (p.HasTrait(TraitNames.Good)) c += 20;
                if (p.HasTrait(TraitNames.FamilyOriented)) c += 20;
                if (p.HasTrait(TraitNames.Nurturing)) c += 10;
                if (p.HasTrait(TraitNames.Evil)) c -= 35;
                if (p.HasTrait(TraitNames.MeanSpirited)) c -= 25;
                if (p.HasTrait(TraitNames.CommitmentIssues)) c -= 25;
                if (p.HasTrait(TraitNames.Kleptomaniac)) c -= 15;
                if (p.HasTrait(TraitNames.Frugal)) c -= 10;
                if (p.HasTrait(TraitNames.Grumpy)) c -= 10;
            }
            catch { }
            return Math.Max(5, Math.Min(95, c));
        }

        // ---------------- todo dia ----------------

        public static void Daily(int today)
        {
            if (!Store.Settings.ChildSupportEnabled) return;
            Detect(today);
            foreach (ChildSupportRecord r in new List<ChildSupportRecord>(Store.Data.ChildSupports)) Process(r, today);
        }

        private static void Detect(int today)
        {
            foreach (Household h in new List<Household>(Household.sHouseholdList))
            {
                if (!ValidHousehold(h)) continue;
                foreach (SimDescription child in h.AllSimDescriptions)
                {
                    if (child == null || child.IsDead || !child.IsHuman || !child.TeenOrBelow || ChildStay.IsAway(child)) continue;
                    foreach (SimDescription p in Allowances.Parents(child))
                    {
                        if (p.Household == h || !ValidHousehold(p.Household)) continue;
                        if (!Bank.IsTracked(h) && !Bank.IsTracked(p.Household)) continue;
                        if (Find(child.SimDescriptionId, p.SimDescriptionId) != null) continue;
                        // Filho na casa jogada e quem paga e de outra familia: quem pede e o jogador
                        // (conversando com o Sim ou ligando: Pedir pensao). Nada automatico.
                        if (Active(child) && !Active(p)) continue;
                        SimDescription to = Receiver(child);
                        if (to == null) continue;
                        ChildSupportRecord r = new ChildSupportRecord();
                        r.Id = Store.NewId();
                        r.ChildId = child.SimDescriptionId;
                        r.PayerId = p.SimDescriptionId;
                        r.Amount = AmountFor(p);
                        r.AskedDay = today;
                        if (Active(p))
                        {
                            r.Status = Agreed;
                            r.NextDay = today;   // a primeira semana vence hoje
                        }
                        else
                        {
                            r.Status = Pending;
                            r.NextDay = today + 1;
                            if (Active(child))
                                Ui.Notify(Tr.F("{0} pediu a {1} pensão para {2}: {3} por semana. A resposta sai amanhã.",
                                    to.FirstName, p.FullName, child.FirstName, Bank.Money(WeeklyOf(r))), Note.Alimony);
                        }
                        Store.Data.ChildSupports.Add(r);
                    }
                }
            }
        }

        private static void Process(ChildSupportRecord r, int today)
        {
            SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
            if (child == null || payer == null || child.IsDead || payer.IsDead)
            {
                Store.Data.ChildSupports.Remove(r);
                return;
            }
            if (!child.TeenOrBelow)
            {
                Store.Data.ChildSupports.Remove(r);
                SayBoth(r, Tr.F("{0} virou jovem adulto: a pensão paga por {1} terminou.", child.FirstName, payer.FirstName));
                return;
            }
            if (payer.Household == HomeOf(child))
            {
                Store.Data.ChildSupports.Remove(r);
                // Se a pensão foi criada enquanto o filho só passava uns dias com o outro pai/mãe, apago sem aviso.
                if (ChildStay.IsAway(child)) return;
                SayBoth(r, Tr.F("{0} agora mora com {1}: a pensão terminou.", payer.FirstName, child.FirstName));
                return;
            }
            SimDescription to = Receiver(child);
            if (to == null || payer.Household == null) return;
            bool manual = Active(payer);

            // Quem paga passou a ser da familia jogada: a pensao vira obrigatoria (sem recusar).
            if (manual && (r.Status == Pending || r.Status == Refused)) { r.Status = Agreed; r.NextDay = today; }

            if (r.Status == Pending)
            {
                // filho na casa jogada: espera o jogador pedir (conversa ou telefone); nada automatico
                if (Active(child)) return;
                if (today < r.NextDay) return;
                if (sRnd.Next(100) < AcceptChance(payer))
                {
                    r.Status = Agreed;
                    r.NextDay = today;
                    SayBoth(r, Tr.F("{0} aceitou pagar pensão para {1}: {2} por semana.", payer.FullName, child.FirstName, Bank.Money(WeeklyOf(r))));
                }
                else
                {
                    r.Status = Refused;
                    Moods.Give(to, Mood.SupportRefused);
                    SayBoth(r, Tr.F("{0} se recusou a pagar pensão para {1}. {2} pode entrar com ação na prefeitura: BankruptSim › Entrar com ação de pensão (das 9h às 18h).",
                        payer.FullName, child.FirstName, to.FirstName));
                }
                return;
            }
            if (r.Status == Refused) return;

            // Atraso descontado sozinho (depois da prisao), sempre que houver dinheiro.
            if (r.Overdue > 0)
            {
                int got = PayPart(payer, to, r.Overdue, Tr.F("Atraso descontado: {0} -> {1}", payer.FullName, to.FullName));
                if (got > 0)
                {
                    r.Overdue -= got;
                    r.LastPaid = got; r.LastPaidDay = today;
                    SayBoth(r, r.Overdue > 0
                        ? Tr.F("A justiça descontou {0} de pensão atrasada de {1}. Ainda faltam {2}.", Bank.Money(got), payer.FirstName, Bank.Money(r.Overdue))
                        : Tr.F("A justiça descontou {0} de pensão atrasada de {1}.", Bank.Money(got), payer.FirstName));
                    if (r.Overdue <= 0 && !r.ArrestQueued) r.ArrestPending = false;   // pagou tudo: nao e mais preso
                }
            }

            if (manual)
            {
                bool fresh = false;
                if (today >= r.NextDay)
                {
                    r.Owed += WeeklyOf(r);
                    r.NextDay = today + 7;
                    r.DueDay = today + DaysToPay;
                    fresh = true;
                }
                // Opcao "Pagar pensão automaticamente": paga sozinho o que estiver devendo, se houver dinheiro.
                if (Store.Settings.AutoPayChildSupport && r.Owed + r.Overdue > 0 && !r.ArrestQueued)
                {
                    int due = r.Owed + r.Overdue;
                    SimDescription rcv = Receiver(child);
                    if (rcv != null && Bank.Transfer(payer, rcv, due, "Pensão dos filhos", Tr.F("{0} -> {1} (filho: {2})", payer.FullName, rcv.FullName, child.FirstName)))
                    {
                        r.Owed = 0; r.Overdue = 0; r.ArrestPending = false;
                        r.LastPaid = due; r.LastPaidDay = today;
                        PaidMoods(payer, rcv);
                        Ui.Notify(Tr.F("Pagamento automático: {0} pagou a pensão de {1} ({2}).", payer.FirstName, child.FirstName, Bank.Money(due)), Note.Alimony);
                        return;
                    }
                    if (fresh) Ui.Notify(Tr.F("Pagamento automático: {0} está sem dinheiro para a pensão de {1} ({2}).", payer.FirstName, child.FirstName, Bank.Money(due)), Note.Alimony);
                }
                if (fresh)
                {
                    Ui.Notify(Tr.F("A pensão de {0} chegou na caixa de correio: {1}. {2} tem {3} dias para pagar (caixa de correio › Contas e impostos › Pagar pensão dos filhos), senão será preso.",
                        child.FirstName, Bank.Money(r.Owed), payer.FirstName, DaysToPay), Note.Alimony);
                }
                else if (r.Owed > 0 && today == r.DueDay - 1)
                {
                    Moods.Give(payer, Mood.SupportDue);
                    Ui.Notify(Tr.F("Último dia para {0} pagar a pensão de {1} ({2}). Amanhã a polícia vem buscar.", payer.FirstName, child.FirstName, Bank.Money(r.Owed)), Note.Alimony);
                }
                if (r.Owed > 0 && today >= r.DueDay)
                {
                    r.Overdue += r.Owed;
                    r.Owed = 0;
                    r.ArrestPending = true;
                    sPoliceTries.Remove(r.PayerId);
                    ChildSupportArrestSituation.sFailedFor.Remove(r.PayerId);
                    if (Active(payer))
                        Ui.Notify(Tr.F("O prazo da pensão de {0} acabou. A polícia vem buscar {1} hoje, a partir das {2}h.", child.FirstName, payer.FirstName, PoliceFrom), Note.Alimony);
                }
                return;
            }

            // Pensao paga sozinha (outra familia): combinada ou da justica.
            if (today >= r.NextDay)
            {
                r.Owed += WeeklyOf(r);
                r.NextDay = today + 7;
            }
            if (r.Owed <= 0) return;
            int paid = PayPart(payer, to, r.Owed, Tr.F("{0} -> {1} (filho: {2})", payer.FullName, to.FullName, child.FirstName));
            if (paid > 0)
            {
                r.Owed -= paid;
                r.LastPaid = paid; r.LastPaidDay = today;
                if (r.Owed <= 0) Moods.Give(payer, Mood.SupportPaid);
                SayBoth(r, Tr.F("{0} pagou {1} de pensão para {2}.", payer.FirstName, Bank.Money(paid), child.FirstName));
            }
        }

        /// <summary>Paga o que der (saldo do Sim + fundo da familia), como o Cobrar dinheiro. Retorna quanto pagou.</summary>
        private static int PayPart(SimDescription payer, SimDescription to, int amount, string text)
        {
            if (payer.Household == null || amount <= 0) return 0;
            Bank.Normalize(payer.Household);
            int pay = Math.Min(amount, Debts.Available(payer));
            if (pay <= 0) return 0;
            if (!Bank.Transfer(payer, to, pay, "Pensão dos filhos", text)) return 0;
            Moods.Give(to, Mood.SupportReceived);
            return pay;
        }

        private static void PaidMoods(SimDescription payer, SimDescription to)
        {
            Moods.Take(payer, Mood.SupportDue);
            Moods.Give(payer, Mood.SupportPaid);
            Moods.Give(to, Mood.SupportReceived);
        }

        // ---------------- pagar (botao) ----------------

        /// <summary>Quanto este Sim deve agora (semana vencida + atraso).</summary>
        public static int DueOf(SimDescription payer)
        {
            int t = 0;
            if (payer == null) return 0;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
                if (r.PayerId == payer.SimDescriptionId) t += r.Owed + r.Overdue;
            return t;
        }

        /// <summary>Paga tudo o que os Sims de uma casa (ou so um Sim) devem de pensao. Devolve o texto do aviso.</summary>
        public static string Pay(Household h, SimDescription onlyPayer) { return Pay(h, onlyPayer, null); }

        /// <summary>only: paga so essa pensao (linha escolhida na janela).</summary>
        public static string Pay(Household h, SimDescription onlyPayer, ChildSupportRecord only)
        {
            int paid = 0, missing = 0;
            string text = "";
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                SimDescription payer = SimDescription.Find(r.PayerId), child = SimDescription.Find(r.ChildId);
                if (payer == null || child == null || payer.Household != h) continue;
                if (onlyPayer != null && payer.SimDescriptionId != onlyPayer.SimDescriptionId) continue;
                if (only != null && r != only) continue;
                int due = r.Owed + r.Overdue;
                if (due <= 0) continue;
                SimDescription to = Receiver(child);
                if (to != null && Bank.Transfer(payer, to, due, "Pensão dos filhos", Tr.F("{0} -> {1} (filho: {2})", payer.FullName, to.FullName, child.FirstName)))
                {
                    paid += due;
                    r.Owed = 0; r.Overdue = 0; r.ArrestPending = false;
                    r.LastPaid = due; r.LastPaidDay = Bank.Today;
                    PaidMoods(payer, to);
                    text += (text.Length > 0 ? "\n" : "") + Tr.F("{0} pagou a pensão de {1} ({2}).", payer.FirstName, child.FirstName, Bank.Money(due));
                }
                else
                {
                    missing += due;
                    text += (text.Length > 0 ? "\n" : "") + Tr.F("{0} está sem dinheiro para a pensão de {1} ({2}).", payer.FirstName, child.FirstName, Bank.Money(due));
                }
            }
            if (paid == 0 && missing == 0) return Tr.T("Nenhuma pensão a pagar agora.");
            return text;
        }

        // ---------------- ações de teste (Core/DebugCheats.cs) ----------------

        private static List<ChildSupportRecord> DebugRecords(Household h)
        {
            List<ChildSupportRecord> l = new List<ChildSupportRecord>();
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if (r.Status != Agreed && r.Status != Court) continue;
                SimDescription p = SimDescription.Find(r.PayerId);
                if (p != null && p.Household == h) l.Add(r);
            }
            return l;
        }

        public static int DebugDueNow(Household h, int today)
        {
            List<ChildSupportRecord> l = DebugRecords(h);
            foreach (ChildSupportRecord r in l) { r.NextDay = today; Process(r, today); }
            return l.Count;
        }

        public static int DebugArrestNow(Household h, bool walk)
        {
            List<ChildSupportRecord> l = DebugRecords(h);
            foreach (ChildSupportRecord r in l)
            {
                if (r.Overdue <= 0) r.Overdue = r.Owed > 0 ? r.Owed : WeeklyOf(r);
                r.Owed = 0;
                r.ArrestPending = true;
                r.ArrestQueued = false;
                ChildSupportArrestSituation.sFailedFor.Remove(r.PayerId);
                sPoliceTries.Remove(r.PayerId);
                if (walk) sPoliceTries[r.PayerId] = 3;
                sDebugAnyHour = true;
            }
            return l.Count;
        }

        // ---------------- prisao (a cada hora) ----------------

        /// <summary>Quem nao pagou no prazo vai preso: o Sim vai a delegacia e fica preso (GoToJail do jogo, 2 h).
        /// Tenta de hora em hora ate o Sim estar no mapa e fora de trabalho/escola. Sem delegacia: so o desconto.</summary>
        /// <summary>A prisao do jogo (SimArrestSituation) esta em andamento para este Sim.</summary>
        private static bool PoliceBusy(Sim sim)
        {
            if (sim == null) return false;
            foreach (SimArrestSituation s in Sims3.Gameplay.Autonomy.Situation.GetSituations<SimArrestSituation>())
                if (s.SimToArrest == sim && !s.SituationExited) return true;
            return false;
        }

        public static void Hourly()
        {
            if (!Store.Settings.Enabled || !Store.Settings.ChildSupportEnabled) return;
            try { Visits(); } catch (Exception ex) { Log.Write("Visita da pensão: " + ex.Message); }
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if (!r.ArrestPending) continue;
                SimDescription payer = SimDescription.Find(r.PayerId), child = SimDescription.Find(r.ChildId);
                if (payer == null || child == null) { r.ArrestPending = false; continue; }
                IPoliceStation[] stations = Sims3.Gameplay.Queries.GetObjects<IPoliceStation>();
                if (stations.Length == 0)
                {
                    r.ArrestPending = false;
                    SayBoth(r, Tr.F("{0} não pagou a pensão de {1}. A cidade não tem delegacia: a justiça vai descontar {2} assim que houver dinheiro.",
                        payer.FirstName, child.FirstName, Bank.Money(r.Overdue)));
                    continue;
                }
                Sim sim = payer.CreatedSim;
                if (r.ArrestQueued)
                {
                    // A policia (do jogo, no predio, ou do mod, no lote) esta buscando / levando o Sim: espera.
                    if (PoliceBusy(sim) || ChildSupportArrestSituation.Busy(sim)) continue;
                    // Ja mandado a delegacia: confirma quando ele estiver la dentro; se a ida falhou, tenta de novo.
                    InteractionDefinition jailDef = stations[0].GetGoToJailDefinition();
                    bool going = sim != null && !sim.HasBeenDestroyed && sim.InteractionQueue != null && sim.InteractionQueue.HasInteractionOfType(jailDef);
                    if (going && sim.Posture is InRabbitHolePosture)
                    {
                        r.ArrestQueued = false;
                        r.ArrestPending = false;
                        ChildSupportArrestSituation.sFailedFor.Remove(payer.SimDescriptionId);
                        sPoliceTries.Remove(payer.SimDescriptionId);
                        Moods.Take(payer, Mood.SupportDue);
                        Moods.Give(payer, Mood.Arrested);
                        SayBoth(r, r.Overdue > 0
                            ? Tr.F("{0} foi preso por não pagar a pensão de {1}. A dívida de {2} será descontada sozinha assim que houver dinheiro.",
                                payer.FullName, child.FirstName, Bank.Money(r.Overdue))
                            : Tr.F("{0} foi preso por não pagar a pensão de {1} no prazo.", payer.FullName, child.FirstName));
                    }
                    else if (!going) r.ArrestQueued = false;
                    continue;
                }
                if (sim == null || sim.HasBeenDestroyed) continue;
                // A policia so vem de dia (8h as 20h): de madrugada o Sim esta dormindo e a busca falhava.
                float hour = SimClock.HoursPassedOfDay;
                if (!sDebugAnyHour && (hour < PoliceFrom || hour >= PoliceUntil)) continue;
                try
                {
                    // Uso a prisão do próprio jogo (SimArrestSituation, a da carreira de crime): quando o Sim está dentro de um prédio
                    // (trabalho, escola, loja...), o carro de polícia vem, o policial entra e leva o Sim preso.
                    InRabbitHolePosture rp = sim.Posture as InRabbitHolePosture;
                    if (rp != null)
                    {
                        RabbitHole rh = rp.CurrentRabbitHole;
                        if (rh == null || rh is IPoliceStation || rh.LotCurrent == null) continue;
                        SimArrestSituation.Create(rh.LotCurrent, sim, rh);
                        r.ArrestQueued = true;
                        if (Active(payer)) Ui.Notify(Tr.F("A polícia foi buscar {0} por não pagar a pensão de {1}.", payer.FirstName, child.FirstName), Note.Alimony);
                        continue;
                    }
                    if (sim.LotCurrent == null) continue;
                    IPoliceStation station = stations[sRnd.Next(stations.Length)];
                    // Fora de um predio: o carro de policia vai ate o lote e leva o Sim (ChildSupportArrestSituation).
                    // Se a ultima busca falhou (sem policial livre, rota...), ele vai sozinho a delegacia.
                    ulong pid = payer.SimDescriptionId;
                    // Busca que falhou no caminho (sFailedFor) conta como tentativa; ate 3 tentativas, uma por hora.
                    int tries;
                    sPoliceTries.TryGetValue(pid, out tries);
                    if (ChildSupportArrestSituation.sFailedFor.Remove(pid)) tries++;
                    if (tries < 3 && !(sim.Posture is Sims3.Gameplay.Objects.Vehicles.SittingInVehicle))
                    {
                        if (ChildSupportArrestSituation.Start(sim, station) != null)
                        {
                            sPoliceTries[pid] = tries;
                            r.ArrestQueued = true;
                            if (Active(payer)) Ui.Notify(Tr.F("A polícia foi buscar {0} por não pagar a pensão de {1}.", payer.FirstName, child.FirstName), Note.Alimony);
                            continue;
                        }
                        tries++;
                        sPoliceTries[pid] = tries;
                        if (tries < 3)
                        {
                            if (Active(payer)) Ui.Notify(Tr.F("A polícia não conseguiu vir buscar {0} agora. Tenta de novo daqui a 1 hora.", payer.FirstName), Note.Alimony);
                            continue;
                        }
                    }
                    sPoliceTries.Remove(pid);
                    InteractionInstance jail = station.GetGoToJailDefinition().CreateInstance(station, sim,
                        new InteractionPriority(InteractionPriorityLevel.High), false, false);
                    sim.AddExitReason(ExitReason.CanceledByScript);
                    if (sim.InteractionQueue.AddNext(jail)) r.ArrestQueued = true;
                }
                catch (Exception ex) { Log.Write("Prisão da pensão: " + ex.Message); }
            }
            sDebugAnyHour = false;
        }

        // ---------------- pedido feito pelo jogador ----------------

        /// <summary>Filhos da casa de "me" que "payer" (pai ou mae de outra casa) ainda nao foi pedido a pagar.</summary>
        public static List<SimDescription> KidsToAsk(SimDescription me, SimDescription payer)
        {
            List<SimDescription> l = new List<SimDescription>();
            if (!Store.Settings.ChildSupportEnabled || me == null || payer == null || me == payer) return l;
            if (!me.YoungAdultOrAbove || !Active(me) || payer.Household == me.Household || !ValidHousehold(payer.Household)) return l;
            foreach (SimDescription child in me.Household.AllSimDescriptions)
            {
                if (child == null || child.IsDead || !child.IsHuman || !child.TeenOrBelow) continue;
                ChildSupportRecord old = Find(child.SimDescriptionId, payer.SimDescriptionId);
                if (old != null && old.Status != Pending) continue;   // pendente (de versao antiga) ainda pode ser pedida
                foreach (SimDescription p in Allowances.Parents(child))
                    if (p == payer) { l.Add(child); break; }
            }
            return l;
        }

        /// <summary>
        /// Por que "me" nao pode pedir pensao a "payer" agora (para o botao cinza), ou null se ele nem e pai/mae
        /// de um filho da casa (ai a opcao nao aparece).
        /// </summary>
        public static string WhyNot(SimDescription me, SimDescription payer)
        {
            if (!Store.Settings.ChildSupportEnabled || me == null || payer == null || me.Household == null || payer.Household == me.Household) return null;
            foreach (SimDescription child in me.Household.AllSimDescriptions)
            {
                if (child == null || child.IsDead || !child.IsHuman || !child.TeenOrBelow) continue;
                bool parent = false;
                foreach (SimDescription p in Allowances.Parents(child)) if (p == payer) { parent = true; break; }
                if (!parent) continue;
                if (!me.YoungAdultOrAbove) return Tr.T("Só um adulto da casa pode pedir pensão.");
                ChildSupportRecord r = Find(child.SimDescriptionId, payer.SimDescriptionId);
                if (r == null || r.Status == Pending) continue;
                if (r.Status == Refused)
                    return Tr.F("{0} já recusou a pensão de {1}. Entre com a ação na prefeitura (das 9h às 18h).", payer.FirstName, child.FirstName);
                return Tr.F("A pensão de {0} já está combinada ({1} por semana).", child.FirstName, Bank.Money(WeeklyOf(r)));
            }
            return null;
        }

        /// <summary>Pais e maes de outras casas a quem "me" pode pedir pensao (para a lista do telefone).</summary>
        public static List<SimDescription> PayersToAsk(SimDescription me)
        {
            List<SimDescription> l = new List<SimDescription>();
            if (!Store.Settings.ChildSupportEnabled || me == null || !me.YoungAdultOrAbove || !Active(me)) return l;
            foreach (SimDescription child in me.Household.AllSimDescriptions)
            {
                if (child == null || child.IsDead || !child.IsHuman || !child.TeenOrBelow) continue;
                foreach (SimDescription p in Allowances.Parents(child))
                    if (!l.Contains(p) && KidsToAsk(me, p).Count > 0) l.Add(p);
            }
            return l;
        }

        /// <summary>
        /// O Sim jogado pede pensao a "payer" (conversando ou por telefone). O mod decide na hora, pela
        /// personalidade e pelo dinheiro de quem paga, se aceita; recusada, pode ir a justica na prefeitura.
        /// </summary>
        public static string Ask(SimDescription me, SimDescription payer, int today)
        {
            List<SimDescription> kids = KidsToAsk(me, payer);
            if (kids.Count == 0) return Tr.T("Não há pensão para pedir a este Sim.");
            bool yes = Active(payer) || sRnd.Next(100) < AcceptChance(payer);
            if (!yes) Moods.Give(me, Mood.SupportRefused);
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (SimDescription child in kids)
            {
                ChildSupportRecord r = Find(child.SimDescriptionId, payer.SimDescriptionId);   // pendente antiga: reaproveita
                if (r == null)
                {
                    r = new ChildSupportRecord();
                    r.Id = Store.NewId();
                    r.ChildId = child.SimDescriptionId;
                    r.PayerId = payer.SimDescriptionId;
                    Store.Data.ChildSupports.Add(r);
                }
                r.Amount = AmountFor(payer);
                r.AskedDay = today;
                r.Status = yes ? Agreed : Refused;
                r.NextDay = today;
                if (b.Length > 0) b.Append("\n");
                b.Append(yes
                    ? Tr.F("{0} aceitou pagar pensão para {1}: {2} por semana.", payer.FullName, child.FirstName, Bank.Money(WeeklyOf(r)))
                    : Tr.F("{0} se recusou a pagar pensão para {1}. {2} pode entrar com ação na prefeitura: BankruptSim › Entrar com ação de pensão (das 9h às 18h).",
                        payer.FullName, child.FirstName, me.FirstName));
            }
            return b.ToString();
        }

        // ---------------- justica ----------------

        /// <summary>Casos que este Sim (quem cuida do filho) pode levar a justica: pensoes recusadas.</summary>
        /// <summary>O filho recebe pensao (combinada ou da justica): nesse caso nao entra no beneficio "Pensao pai/mae solo".</summary>
        public static bool Receives(SimDescription child)
        {
            if (child == null || !Store.Settings.ChildSupportEnabled) return false;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
                if (r.ChildId == child.SimDescriptionId && (r.Status == Agreed || r.Status == Court)) return true;
            return false;
        }

        /// <summary>Depois da guarda decidida: quem ganhou não deve mais pensão deste filho e quem perdeu passa a dever, pela justiça.</summary>
        public static void AfterCustody(SimDescription child, SimDescription winner, SimDescription loser)
        {
            ChildSupportRecord old = Find(child.SimDescriptionId, winner.SimDescriptionId);
            if (old != null) Store.Data.ChildSupports.Remove(old);
            if (!Store.Settings.ChildSupportEnabled || loser == null || loser.IsDead || !ValidHousehold(loser.Household) || loser.Household == winner.Household) return;
            ChildSupportRecord r = Find(child.SimDescriptionId, loser.SimDescriptionId);
            if (r == null)
            {
                r = new ChildSupportRecord();
                r.Id = Store.NewId();
                r.ChildId = child.SimDescriptionId;
                r.PayerId = loser.SimDescriptionId;
                r.AskedDay = Bank.Today;
                Store.Data.ChildSupports.Add(r);
            }
            if (r.Status != Agreed && r.Status != Court) r.NextDay = Bank.Today + 1;
            r.Status = Court;
            r.Amount = AmountFor(loser);
            SayBoth(r, Tr.F("{0} agora paga {1} por semana de pensão para {2}, por decisão da justiça.", loser.FullName, Bank.Money(WeeklyOf(r)), child.FirstName));
        }

        // ---------------- recurso na prefeitura (baixar ou aumentar o valor) ----------------

        public const int AppealWaitDays = 7;

        /// <summary>Pensoes ativas (combinada ou da justica) em que esse Sim e quem paga ou quem cuida do filho, sem recurso
        /// nos ultimos 7 dias. Os dois lados podem pedir para baixar ou aumentar.</summary>
        public static List<ChildSupportRecord> AppealCases(SimDescription me)
        {
            List<ChildSupportRecord> l = new List<ChildSupportRecord>();
            if (me == null || !me.YoungAdultOrAbove) return l;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if (r.Status != Agreed && r.Status != Court) continue;
                if (Bank.Today - r.AppealDay < AppealWaitDays) continue;
                SimDescription child = SimDescription.Find(r.ChildId);
                if (child == null) continue;
                if (r.PayerId == me.SimDescriptionId || (HomeOf(child) != null && HomeOf(child) == me.Household)) l.Add(r);
            }
            return l;
        }

        /// <summary>
        /// O juiz refaz a conta do valor (salario e dinheiro atuais de quem paga, de 100 a 1000). Pedido para baixar: aceito se
        /// a conta nova for menor; para aumentar: aceito se for maior. Vale para todos os filhos daquele pai naquela familia.
        /// </summary>
        public static string Appeal(SimDescription me, bool lower)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            List<ChildSupportRecord> cases = AppealCases(me);
            List<string> done = new List<string>();
            foreach (ChildSupportRecord r in cases)
            {
                SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
                if (child == null || payer == null) continue;
                string key = r.PayerId + ":" + (HomeOf(child) != null ? HomeOf(child).HouseholdId : 0);
                if (done.Contains(key)) continue;
                done.Add(key);
                List<ChildSupportRecord> group = new List<ChildSupportRecord>();
                foreach (ChildSupportRecord x in cases)
                {
                    SimDescription c = SimDescription.Find(x.ChildId);
                    if (x.PayerId == r.PayerId && c != null && HomeOf(c) == HomeOf(child)) group.Add(x);
                }
                group.Sort(delegate (ChildSupportRecord a, ChildSupportRecord c2) { return a.Id.CompareTo(c2.Id); });
                int cur = group[0].Amount, now = AmountFor(payer);
                bool ok = lower ? now < cur : now > cur;
                foreach (ChildSupportRecord x in group) { x.AppealDay = Bank.Today; if (ok) x.Amount = now; }
                if (b.Length > 0) b.Append("\n");
                Moods.Give(me, ok ? Mood.AppealWon : Mood.AppealLost);
                if (ok)
                    b.Append(Tr.F("A justiça aceitou o recurso de {0}: a pensão que {1} paga por {2} passou de {3} para {4} por semana.",
                        me.FirstName, payer.FirstName, child.FirstName, Bank.Money(cur), Bank.Money(now)));
                else
                    b.Append(Tr.F("A justiça negou o recurso de {0}: pelo salário e pelo dinheiro de {1}, a pensão de {2} continua {3} por semana.",
                        me.FirstName, payer.FirstName, child.FirstName, Bank.Money(cur)));
            }
            return b.ToString();
        }

        // ---------------- visita do pai/mae que paga ----------------

        private const int VisitRestDays = 3;
        private static int sVisitDay = -1;

        /// <summary>
        /// O jogo tambem manda Sims visitarem por conta propria. Para quem paga a pensao, essas visitas somariam com as minhas e
        /// passariam da chance escolhida: cancelo enquanto ele esta a caminho. Convite do jogador e casal continuam normais.
        /// </summary>
        public static void StopGameVisits()
        {
            EconomySettings st = Store.Settings;
            Household ah = Household.ActiveHousehold;
            if (!st.Enabled || !st.ChildSupportEnabled || ah == null || ah.LotHome == null) return;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if (r.Status != Agreed && r.Status != Court) continue;
                SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
                if (child == null || payer == null || HomeOf(child) != ah || Active(payer)) continue;
                if (payer.Partner != null && payer.Partner.Household == ah) continue;
                Sim sim = payer.CreatedSim;
                if (sim == null || sim.HasBeenDestroyed || sim.InteractionQueue == null || sim.LotCurrent == ah.LotHome) continue;
                foreach (InteractionInstance i in new List<InteractionInstance>(sim.InteractionQueue.InteractionList))
                    if (i.GetType() == typeof(Sims3.Gameplay.Core.VisitLot) && i.Autonomous && i.Target == ah.LotHome) sim.InteractionQueue.CancelInteraction(i, false);
            }
        }

        /// <summary>Ja passaram os dias de folga desde a ultima visita. Com a chance em 100%, vem todo dia.</summary>
        private static bool Rested(ulong payerId, int pct)
        {
            if (pct >= 100) return true;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
                if (r.PayerId == payerId && Bank.Today - r.VisitDay < VisitRestDays) return false;
            return true;
        }

        /// <summary>
        /// Todo dia as 16h (depois da escola), com a chance da opcao e uns dias de folga entre uma visita e outra, o pai/mae de outra familia que paga a pensao vem
        /// visitar o filho na casa da familia jogada (VisitLot do jogo, como os encontros de criancas do PlayDateManager).
        /// </summary>
        public static void Visits()
        {
            EconomySettings st = Store.Settings;
            if (!st.Enabled || !st.ChildSupportEnabled || st.ChildSupportVisitPct <= 0) return;
            Household ah = Household.ActiveHousehold;
            if (ah == null || ah.LotHome == null) return;
            if ((int)SimClock.HoursPassedOfDay != 16 || sVisitDay == Bank.Today) return;
            sVisitDay = Bank.Today;
            if (VisitSituation.IsTooLateToVisit()) return;
            List<ulong> seen = new List<ulong>();
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if ((r.Status != Agreed && r.Status != Court) || r.ArrestPending || seen.Contains(r.PayerId)) continue;
                SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
                if (child == null || HomeOf(child) != ah || ChildStay.IsAway(child) || payer == null || payer.IsDead || Active(payer)) continue;
                if (!payer.YoungAdultOrAbove || payer.Household == null || payer.LotHome == null) continue;
                seen.Add(r.PayerId);
                if (!Rested(r.PayerId, st.ChildSupportVisitPct) || sRnd.Next(100) >= st.ChildSupportVisitPct) continue;
                try
                {
                    // so vem de folga e com o filho em casa; ocupado = outro dia (antes entrava na fila e chegava de noite)
                    Sim kid = child.CreatedSim;
                    if (!ChildStay.Free(payer) || kid == null || kid.LotCurrent != ah.LotHome) continue;
                    Sim sim = payer.CreatedSim;
                    if (sim != null && (sim.HasBeenDestroyed || sim.Posture is InRabbitHolePosture || sim.LotCurrent == ah.LotHome)) continue;
                    if (sim == null) sim = payer.Instantiate(payer.LotHome);
                    if (sim == null) continue;
                    // Quem ja foi recebido antes (ex.: veio buscar o filho) entraria direto: esquece isso, para tocar a campainha de novo.
                    // O jogo guarda isso por FAMILIA: com outro morador da casa dele ja la dentro, a visita fica para outro dia.
                    bool inside = false;
                    foreach (Sim o in payer.Household.Sims) if (o != null && o.LotCurrent == ah.LotHome) inside = true;
                    if (inside) continue;
                    if (HouseKey.Has(payer, ah))
                    {
                        // tem a chave: vem direto, sem ir tocar a campainha
                        InteractionInstance go = Sims3.Gameplay.Core.GoToLot.Singleton.CreateInstance(ah.LotHome, sim,
                            new InteractionPriority(InteractionPriorityLevel.UserDirected), false, false);
                        if (go != null && sim.InteractionQueue.Add(go)) Coming(sim, child, ah.LotHome, go);
                        continue;
                    }
                    sim.RemoveSimGreetedOnLot(ah.LotHome);
                    SupportVisit.EnsureFrontDoor(ah.LotHome);
                    Sims3.Gameplay.Core.VisitLot visit = Sims3.Gameplay.Core.VisitLot.Singleton.CreateInstance(ah.LotHome, sim,
                        new InteractionPriority(InteractionPriorityLevel.UserDirected), false, false) as Sims3.Gameplay.Core.VisitLot;
                    if (visit == null) continue;
                    // Com alguem da casa do lado de fora, o jogo pula a campainha e vai conversar com ele. Como na creche
                    // (DaycareTransportSituation), vai sempre ate a porta e toca.
                    visit.IgnoreOutdoorHosts = true;
                    if (sim.InteractionQueue.Add(visit)) Coming(sim, child, ah.LotHome, visit);
                }
                catch (Exception ex) { Log.Write("Visita da pensão: " + ex.Message); }
            }
        }

        private static void Coming(Sim guest, SimDescription child, Sims3.Gameplay.Core.Lot lot, InteractionInstance go)
        {
            SupportVisit.Begin(guest, child, lot, go);
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
                if (r.PayerId == guest.SimDescription.SimDescriptionId) r.VisitDay = Bank.Today;
            Moods.Give(child, Mood.VisitComing);
            Ui.Notify(Tr.F("{0} está vindo visitar {1}.", guest.SimDescription.FirstName, child.FirstName), Note.Alimony);
        }

        public static List<ChildSupportRecord> CourtCases(SimDescription me)
        {
            List<ChildSupportRecord> l = new List<ChildSupportRecord>();
            if (me == null || !me.YoungAdultOrAbove) return l;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                if (r.Status != Refused) continue;
                SimDescription child = SimDescription.Find(r.ChildId);
                if (child == null || HomeOf(child) != me.Household) continue;
                l.Add(r);
            }
            return l;
        }

        /// <summary>Resultado da acao na prefeitura: cada pensao recusada vira obrigatoria, com valor revisto.</summary>
        public static string Judge(SimDescription me, int today)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (ChildSupportRecord r in CourtCases(me))
            {
                SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
                if (child == null || payer == null) continue;
                r.Status = Court;
                Moods.Give(me, Mood.CourtWon);
                Moods.Give(payer, Mood.CourtLost);
                r.Amount = AmountFor(payer);
                r.NextDay = today + 1;
                if (b.Length > 0) b.Append("\n");
                b.Append(Tr.F("A justiça decidiu: {0} é obrigado a pagar {1} por semana de pensão para {2}, até {2} virar jovem adulto.",
                    payer.FullName, Bank.Money(WeeklyOf(r)), child.FirstName));
            }
            return b.ToString();
        }

        // ---------------- listas para as janelas ----------------

        public static List<ChildSupportRecord> Of(SimDescription me)
        {
            List<ChildSupportRecord> l = new List<ChildSupportRecord>();
            if (me == null) return l;
            foreach (ChildSupportRecord r in Store.Data.ChildSupports)
            {
                SimDescription child = SimDescription.Find(r.ChildId);
                if (r.PayerId == me.SimDescriptionId || r.ChildId == me.SimDescriptionId
                    || (child != null && me.YoungAdultOrAbove && HomeOf(child) == me.Household)) l.Add(r);
            }
            return l;
        }

        public static string Line(ChildSupportRecord r)
        {
            SimDescription child = SimDescription.Find(r.ChildId), payer = SimDescription.Find(r.PayerId);
            string s = Tr.F("{0} → {1}: {2} por semana ({3})", payer != null ? payer.FullName : "?", child != null ? child.FirstName : "?",
                Bank.Money(WeeklyOf(r)), StatusText(r));
            if (r.Owed + r.Overdue > 0) s += Tr.F(" · deve {0}", Bank.Money(r.Owed + r.Overdue));
            return s;
        }

        public static string Report(SimDescription me)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (ChildSupportRecord r in Of(me))
            {
                if (b.Length > 0) b.Append("\n");
                b.Append(Line(r));
            }
            if (CourtCases(me).Count > 0)
                b.Append("\n\n").Append(Tr.T("Pensão recusada: vá à prefeitura (das 9h às 18h), BankruptSim › Entrar com ação de pensão."));
            return b.Length > 0 ? b.ToString() : Tr.T("Nenhuma pensão dos filhos.");
        }
    }
}
