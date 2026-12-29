using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.ActorSystems.Children;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Moving;
using Sims3.Gameplay.Skills;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Economia.Core
{
    /// <summary>
    /// Aqui eu cuido do filho que passa uns dias fora de casa.
    ///  - Casa dos avós (criança e adolescente): um táxi vem buscar e tiro o Sim do mundo, mas ele continua na família, como no
    ///    internato do próprio jogo: guardo o inventário com DestroyInventoryAndStoreInList e trago de volta com
    ///    InstantiateOffScreen e GoHome. Todo dia ele aprende ou melhora uma habilidade lá (SkillManager.AddElement /
    ///    ForceSkillLevelUp).
    ///  - Casa do outro pai/mãe (do recém-nascido ao adolescente): o pai/mãe vem buscar e passo o filho para a família dele
    ///    (Household.AddSim). Bebê e criança pequena vão no cesto (CarryChild.cs); os maiores vão sozinhos. No fim do prazo
    ///    eles voltam; antes disso, alguém da casa pode ir buscar.
    /// </summary>
    public static class ChildStay
    {
        public const int Grandparents = 0, OtherParent = 1;
        public const int Going = 0, Away = 1;
        public const int MinDays = 3, MaxDays = 6;
        private static readonly Random sRnd = new Random();
        private static readonly SkillNames[] Learnable = { SkillNames.Cooking, SkillNames.Gardening, SkillNames.Fishing, SkillNames.Handiness,
            SkillNames.Painting, SkillNames.Guitar, SkillNames.Logic, SkillNames.Athletic, SkillNames.Charisma, SkillNames.Writing };

        // ---------------- consultas ----------------

        public static ChildStayRecord Of(SimDescription child)
        {
            if (child == null) return null;
            foreach (ChildStayRecord r in Store.Data.ChildStays) if (r.ChildId == child.SimDescriptionId) return r;
            return null;
        }

        /// <summary>O filho esta (ou vai) para fora: o resto do mod nao deve mexer nele (pensao, saldo).</summary>
        public static bool IsAway(SimDescription child) { return Of(child) != null; }

        /// <summary>Familia de onde o filho saiu (para o saldo individual nao mudar de familia).</summary>
        public static ulong HomeOf(SimDescription child)
        {
            ChildStayRecord r = Of(child);
            return r != null && r.Kind == OtherParent ? r.HomeHouseholdId : 0;
        }

        private static Household FindHousehold(ulong id) { return Bank.FindHousehold(id); }

        private static bool OtherAdultStays(Household h, SimDescription child)
        {
            foreach (SimDescription sd in h.SimDescriptions)
                if (sd != child && !sd.IsDead && sd.YoungAdultOrAbove && sd.CreatedSim != null && !IsAway(sd)) return true;
            return false;
        }

        /// <summary>Pai/mae do filho que mora em outra familia da cidade, com casa.</summary>
        public static List<SimDescription> OtherParents(SimDescription child)
        {
            List<SimDescription> l = new List<SimDescription>();
            if (child == null || child.Household == null) return l;
            foreach (SimDescription p in Allowances.Parents(child))
                if (p != null && !p.IsDead && p.YoungAdultOrAbove && p.Household != null && p.Household != child.Household
                    && p.LotHome != null && !p.Household.IsSpecialHousehold) l.Add(p);
            return l;
        }

        /// <summary>Motivo para nao poder ir (texto) ou null se pode.</summary>
        public static string CannotGo(Sim kid, int days, int kind, SimDescription host)
        {
            SimDescription sd = kid != null ? kid.SimDescription : null;
            if (sd == null || kid.HasBeenDestroyed || kid.Household == null || kid.Household.LotHome == null) return Tr.T("Esse Sim não pode sair agora.");
            if (IsAway(sd)) return Tr.F("{0} já está fora de casa.", sd.FirstName);
            if (kind == OtherParent && !sd.TeenOrBelow) return Tr.T("Só filhos até adolescente.");
            if (!OtherAdultStays(kid.Household, sd)) return Tr.T("Precisa ficar um adulto em casa.");
            if (kid.LotCurrent != kid.LotHome) return Tr.F("{0} precisa estar em casa.", sd.FirstName);
            try { if (AgingManager.NumDaysBeforeAging(sd) <= days + 1) return Tr.F("{0} faz aniversário nesses dias. Espere passar.", sd.FirstName); }
            catch (Exception) { }
            if (kind == OtherParent)
            {
                if (host == null || host.Household == null || host.LotHome == null) return Tr.T("Esse pai/mãe não tem casa na cidade.");
                if (!host.Household.CanAddSimDescriptionToHousehold(sd)) return Tr.F("A casa de {0} está cheia.", host.FirstName);
                Sim hs = host.CreatedSim;
                if (hs != null && hs.Posture is InRabbitHolePosture) return Tr.F("{0} está fora (trabalho ou outro prédio). Tente mais tarde.", host.FirstName);
            }
            return null;
        }

        // ---------------- casa dos avos ----------------

        // Não mando mais ninguém para lá; o que ficou aqui traz de volta quem já estava na casa dos avós em um save.

        /// <summary>O filho foi embora (no taxi ou, sem taxi, na hora): guarda o inventario e tira o Sim do mundo.</summary>
        public static void Gone(ChildStayRecord r, Sim kid)
        {
            if (r == null || r.State != Going) return;
            try
            {
                if (kid != null && !kid.HasBeenDestroyed)
                {
                    SelectSomeoneElse(kid);
                    r.Items = kid.Inventory != null ? kid.Inventory.DestroyInventoryAndStoreInList() : null;
                    kid.Destroy();
                }
                r.State = Away;
                r.StateDay = Bank.Today;
                HomeParents(r, false);
            }
            catch (Exception ex) { Log.Write("Avós (saída): " + ex.Message); }
        }

        public static ChildStayRecord ById(int id)
        {
            foreach (ChildStayRecord r in Store.Data.ChildStays) if (r.Id == id) return r;
            return null;
        }

        /// <summary>Pais que moram na casa de onde o filho saiu: saudade quando ele sai; alegria (e fim da saudade) na volta.</summary>
        private static void HomeParents(ChildStayRecord r, bool back)
        {
            SimDescription kid = SimDescription.Find(r.ChildId);
            if (kid == null) return;
            foreach (SimDescription p in Allowances.Parents(kid))
            {
                if (p.Household.HouseholdId != r.HomeHouseholdId) continue;
                if (back) Moods.Take(p, Mood.MissingChild);
                Moods.Give(p, back ? Mood.ChildBack : Mood.MissingChild);
            }
        }

        private static void Learn(ChildStayRecord r, SimDescription sd, bool force)
        {
            try
            {
                CASAGSAvailabilityFlags age = sd.GetCASAGSAvailabilityFlags();
                int cap = sd.Child ? 5 : 7;
                List<Skill> improve = new List<Skill>();
                List<SkillNames> fresh = new List<SkillNames>();
                foreach (SkillNames n in Learnable)
                {
                    Skill st = SkillManager.GetStaticSkill(n);
                    if (st == null || (st.AvailableAgeSpecies & age) == 0) continue;
                    if (sd.SkillManager.HasElement(n))
                    {
                        Skill s = sd.SkillManager.GetSkill<Skill>(n);
                        if (s != null && s.SkillLevel < Math.Min(cap, s.MaxSkillLevel)) improve.Add(s);
                    }
                    else fresh.Add(n);
                }
                // um pouco mais de chance de aprender algo novo; sempre aprende alguma coisa no dia
                if (fresh.Count > 0 && (improve.Count == 0 || sRnd.Next(100) < 50))
                {
                    SkillNames n = fresh[sRnd.Next(fresh.Count)];
                    if (sd.SkillManager.AddElement(n) != null)
                    {
                        Skill s = sd.SkillManager.GetSkill<Skill>(n);
                        if (s != null) { s.ForceSkillLevelUp(1); Note(r, s.Name, 1); }
                    }
                    return;
                }
                if (improve.Count > 0)
                {
                    Skill s = improve[sRnd.Next(improve.Count)];
                    int lv = s.SkillLevel + 1;
                    s.ForceSkillLevelUp(lv);
                    Note(r, s.Name, lv);
                }
            }
            catch (Exception ex) { Log.Write("Avós (habilidade): " + ex.Message); }
        }

        private static void Note(ChildStayRecord r, string skill, int level)
        {
            string line = Tr.F("{0} (nível {1})", skill, level);
            r.Learned = string.IsNullOrEmpty(r.Learned) ? line : r.Learned + ", " + line;
        }

        private static void BackFromGrandparents(ChildStayRecord r, SimDescription sd, Household home)
        {
            try
            {
                Sim sim = sd.CreatedSim;
                if (sim == null)
                {
                    Lot far = LotManager.GetFarthestLot(home.LotHome);
                    sim = sd.InstantiateOffScreen(far);
                }
                if (sim != null && r.Items != null && sim.Inventory != null)
                {
                    sim.Inventory.DestroyItems();
                    sim.Inventory.RestoreInventoryFromList(r.Items);
                }
                r.Items = null;
                Moods.Give(sim, Mood.GrandparentsTrip);
                HomeParents(r, true);
                if (sim != null && sim.LotCurrent != home.LotHome) Sim.MakeSimGoHome(sim, false);
                string learned = string.IsNullOrEmpty(r.Learned) ? Tr.T("nada desta vez") : r.Learned;
                if (home == Household.ActiveHousehold)
                    Ui.Notify(Tr.F("{0} voltou da casa dos avós. Aprendeu: {1}.", sd.FirstName, learned));
            }
            catch (Exception ex) { Log.Write("Avós (volta): " + ex.Message); }
            Store.Data.ChildStays.Remove(r);
        }

        // ---------------- casa do outro pai/mae ----------------
        // Só deixo o pai/mãe sair quando está de folga, como os pais da creche do jogo. Ele vem pelo caminho normal do jogo, a pé
        // ou de carro, e leva ou traz o bebê no cesto (FetchChild.cs e CarryChild.cs). Criança e adolescente vão e voltam sozinhos
        // (MakeSimGoHome).

        public static void SendToOtherParent(Sim kid, SimDescription host, int days)
        {
            string no = CannotGo(kid, days, OtherParent, host);
            if (no != null) { Ui.Notify(no); return; }
            ChildStayRecord r = NewRecord(kid, OtherParent, host.SimDescriptionId, days);
            if (Free(host)) Ui.Notify(Tr.F("{0} está vindo buscar {1} para passar {2} dias na casa dele(a).", host.FirstName, kid.SimDescription.FirstName, days));
            else Ui.Notify(Tr.F("{0} está ocupado(a) agora e vem buscar {1} quando estiver de folga.", host.FirstName, kid.SimDescription.FirstName));
            Watch();
        }

        /// <summary>Pai/mae livre para buscar ou trazer: fora do trabalho (e sem turno nas proximas 2 h), fora de predio, 7h-21h.</summary>
        public static bool Free(SimDescription a)
        {
            if (a == null || a.IsDead) return false;
            float h = SimClock.HoursPassedOfDay;
            if (h < 7f || h >= 21f) return false;
            try
            {
                Sims3.Gameplay.Careers.Occupation o = a.Occupation;
                if (o != null)
                {
                    if (o.IsAtWork || o.ShouldBeAtWork()) return false;
                    float until = o.HoursUntilWork;
                    if (until > 0f && until < 2f) return false;
                }
            }
            catch (Exception) { }
            Sim s = a.CreatedSim;
            if (s != null && (s.Posture is InRabbitHolePosture || s.IsSleeping)) return false;
            return true;
        }

        /// <summary>Já saiu para buscar ou trazer um filho.</summary>
        public static bool OnTheWay(SimDescription host)
        {
            foreach (ChildStayRecord r in Store.Data.ChildStays)
                if (r.HostSimId == host.SimDescriptionId && r.Dispatched) return true;
            return false;
        }

        private static InteractionPriority Prio { get { return new InteractionPriority(InteractionPriorityLevel.High); } }

        /// <summary>Ida: o pai/mae aparece perto da casa e vai buscar.</summary>
        private static void DispatchPickup(ChildStayRecord r, SimDescription sd, SimDescription host, Household home)
        {
            Dispatched(r, host);
            int id = r.Id;
            // Ele sai de onde está (ou de casa) e vem pelo caminho do jogo, de carro ou a pé; FetchChild leva o bebê no cesto.
            Sim hs = host.CreatedSim;
            Sim kid = sd.CreatedSim;
            if (hs == null && host.LotHome != null) hs = host.Instantiate(host.LotHome);
            if (hs == null || kid == null || hs.IsSelectable) { PickUp(id, null); return; }
            hs.InteractionQueue.CancelAllInteractions();
            InteractionInstance go = new FetchChildInteraction.Definition(id, false).CreateInstance(kid, hs, Prio, false, false);
            if (go == null || !hs.InteractionQueue.Add(go)) PickUp(id, null);
        }

        /// <summary>Troca de familia na ida. Com o bebe no colo (carrier), o pai/mae vai para casa com ele.</summary>
        internal static void PickUp(int id, Sim carrier)
        {
            if (SwapGoing(id)) AfterGoing(id, carrier);
        }

        /// <summary>
        /// Passo o filho para outra família e tiro de todas as outras. Household.Add não tira da antiga (só AddSim tira, e ele
        /// precisa do Sim no mundo). Filho em duas famílias faz o jogo juntar as duas quando carrega o save.
        /// </summary>
        private static void ToFamily(SimDescription sd, Household dest)
        {
            Sim kid = sd.CreatedSim;
            Household now = sd.Household;
            if (now != null && now != dest) { if (kid != null) now.RemoveSim(kid); else now.Remove(sd); }
            foreach (Household h in new List<Household>(Household.sHouseholdList))
                if (h != null && h != dest && !h.IsSpecialHousehold && h.Contains(sd)) h.RemoveSimKeepHousehold(sd);
            if (dest.Contains(sd))
            {
                // já estava na lista: só acerto a família dele, como a limpeza do próprio jogo faz
                if (sd.Household != dest)
                {
                    sd.OnHouseholdChanged(dest, true);
                    if (kid != null && kid.IsSelectable) kid.OnBecameSelectable();
                }
            }
            else if (kid != null) dest.AddSim(kid);
            else dest.Add(sd);
        }

        /// <summary>
        /// Procuro filhos que estão em duas famílias comuns ao mesmo tempo e deixo só na família certa (a que o próprio Sim aponta),
        /// antes que o jogo junte as duas.
        /// </summary>
        private static void FixDuplicates()
        {
            if (GameStates.IsTravelling || GameStates.IsOnVacation || GameplayMovingModel.MovingCurrentlyInProgress) return;
            List<Household> all = new List<Household>(Household.sHouseholdList);
            foreach (Household h in all)
            {
                if (h == null || h.IsSpecialHousehold) continue;
                foreach (SimDescription sd in new List<SimDescription>(h.AllSimDescriptions))
                {
                    if (sd == null || !sd.IsHuman || !sd.TeenOrBelow) continue;
                    Household right = sd.Household;
                    if (right == null || right == h || right.IsSpecialHousehold || !right.Contains(sd)) continue;
                    h.RemoveSimKeepHousehold(sd);
                    sd.OnHouseholdChanged(right, true);   // tirar da errada apaga a família do Sim
                    Log.Write("Filho em duas famílias: " + sd.FullName);
                }
            }
        }

        /// <summary>No colo de alguém que não é da casa: espero ele largar para levar o filho de volta.</summary>
        private static bool HeldByOther(Sim kid, Household home)
        {
            Sim holder = kid != null ? kid.Parent as Sim : null;
            return holder != null && holder.Household != home;
        }

        /// <summary>
        /// Na ida, passo o filho para a família do pai/mãe ANTES de ele pegar o bebê. Se o bebê ainda for da outra família, o jogo
        /// faz o pai/mãe devolver ele ao berço antes de sair do lote.
        /// </summary>
        internal static bool SwapGoing(int id)
        {
            ChildStayRecord r = ById(id);
            if (r == null || r.State != Going) return false;
            SimDescription sd = SimDescription.Find(r.ChildId), host = SimDescription.Find(r.HostSimId);
            if (sd == null || host == null || host.Household == null || sd.IsDead) { Store.Data.ChildStays.Remove(r); return false; }
            try
            {
                Sim kid = sd.CreatedSim;
                if (kid != null) SelectSomeoneElse(kid);
                ToFamily(sd, host.Household);
                r.State = Away;
                r.Dispatched = false;
                r.StateDay = Bank.Today;
                r.StateHour = SimClock.HoursPassedOfDay;
                if (r.CustodyLoserId != 0)
                {
                    // guarda definitiva: a casa dele agora é esta; o Watch só confere se ele chegou e apaga o registro
                    HomeParents(r, false);
                    r.HomeHouseholdId = host.Household.HouseholdId;
                    Ui.Notify(Tr.F("{0} foi morar com {1}.", sd.FirstName, host.FirstName));
                    ChildSupport.AfterCustody(sd, host, SimDescription.Find(r.CustodyLoserId));
                    return true;
                }
                Moods.Give(sd, Mood.AtOtherHouse);
                Moods.Give(host, Mood.HostJoy);
                HomeParents(r, false);
                Ui.Notify(Tr.F("{0} foi com {1} e volta em {2} dias.", sd.FirstName, host.FirstName, Math.Max(1, r.ReturnDay - Bank.Today)));
                return true;
            }
            catch (Exception ex) { Log.Write("Casa do pai (troca): " + ex.Message); return false; }
        }

        /// <summary>Depois da troca: com o bebe no colo vai para casa; sem ele, o bebe chega la direto.</summary>
        internal static void AfterGoing(int id, Sim carrier)
        {
            ChildStayRecord r = ById(id);
            if (r == null || r.State != Away) return;
            SimDescription sd = SimDescription.Find(r.ChildId), host = SimDescription.Find(r.HostSimId);
            if (sd == null || host == null) return;
            try
            {
                Sim kid = sd.CreatedSim;
                Sim hs = host.CreatedSim;
                bool carried = kid != null && carrier != null && carrier.CarryingChildPosture != null;
                if (carried) SendHome(carrier);
                else
                {
                    if (kid != null && sd.ToddlerOrBelow && host.LotHome != null && kid.LotCurrent != host.LotHome) { kid.Destroy(); sd.Instantiate(host.LotHome); CarryChildInteraction.PutInside(sd, host.LotHome); }
                    else if (kid != null) Sim.MakeSimGoHome(kid, false, Prio);
                    if (hs != null && hs.LotCurrent != hs.LotHome) SendHome(hs);
                }
            }
            catch (Exception ex) { Log.Write("Casa do pai (saída): " + ex.Message); }
        }

        /// <summary>Volta no prazo: o pai/mae pega o bebe no colo na casa dele, aparece perto da sua casa e deixa la dentro.</summary>
        private static void DispatchReturn(ChildStayRecord r, SimDescription sd, SimDescription host, Household home)
        {
            Dispatched(r, host);
            Sim kid = sd.CreatedSim;
            if (!sd.ToddlerOrBelow) { BackFromOtherParent(r, sd, home, null); return; }
            // Bebê e criança pequena voltam no cesto (CarryChildInteraction.Deliver): devolvo à família assim que ele pisa no lote,
            // e alguém da casa pega no colo, como na adoção.
            Sim hs = host.CreatedSim;
            if (hs == null && host.LotHome != null) hs = host.Instantiate(host.LotHome);
            if (kid == null && host.LotHome != null) kid = sd.Instantiate(host.LotHome);
            if (hs == null || kid == null || hs.IsSelectable) { BackFromOtherParent(r, sd, home, null); return; }
            hs.InteractionQueue.CancelAllInteractions();
            InteractionInstance deliver = CarryChildInteraction.Create(hs, r.Id, CarryChildInteraction.Deliver, sd);
            if (deliver == null || !hs.InteractionQueue.Add(deliver)) BackFromOtherParent(r, sd, home, null);
        }

        internal static void Back(int id, Sim fetcher)
        {
            ChildStayRecord r = ById(id);
            if (r == null || r.State != Away) return;
            SimDescription sd = SimDescription.Find(r.ChildId);
            Household home = FindHousehold(r.HomeHouseholdId);
            if (sd == null || home == null) { Store.Data.ChildStays.Remove(r); return; }
            BackFromOtherParent(r, sd, home, fetcher);
        }

        /// <summary>Volta para casa: o filho entra de novo na familia de origem.</summary>
        private static void BackFromOtherParent(ChildStayRecord r, SimDescription sd, Household home, Sim fetcher)
        {
            BackFromOtherParent(r, sd, home, fetcher, false);
        }

        /// <summary>"Buscar": o filho volta para a familia ANTES do Sim da casa pegar no colo (mesmo motivo do SwapGoing).</summary>
        internal static bool SwapBackOnly(int id)
        {
            ChildStayRecord r = ById(id);
            if (r == null || r.State != Away) return false;
            SimDescription sd = SimDescription.Find(r.ChildId);
            Household home = FindHousehold(r.HomeHouseholdId);
            if (sd == null || home == null) { Store.Data.ChildStays.Remove(r); return false; }
            BackFromOtherParent(r, sd, home, null, true);
            return true;
        }

        private static void BackFromOtherParent(ChildStayRecord r, SimDescription sd, Household home, Sim fetcher, bool swapOnly)
        {
            try
            {
                SimDescription host = SimDescription.Find(r.HostSimId);
                Sim kid = sd.CreatedSim;
                ToFamily(sd, home);
                Store.Data.ChildStays.Remove(r);
                kid = sd.CreatedSim;
                Moods.Take(sd, Mood.AtOtherHouse);
                if (r.CustodyLoserId == 0) Moods.Give(sd, Mood.BackHome);
                else if (home == Household.ActiveHousehold) Ui.Notify(Tr.F("{0} agora mora com vocês.", sd.FirstName));
                Moods.Take(host, Mood.HostJoy);
                HomeParents(r, true);
                if (swapOnly)
                {
                    if (home == Household.ActiveHousehold && r.CustodyLoserId == 0) Ui.Notify(Tr.F("{0} voltou para casa.", sd.FirstName));
                    return;
                }
                bool carried = kid != null && kid.Parent is Sim;
                if (fetcher != null && carried && kid.Parent == fetcher)
                {
                    if (!fetcher.InteractionQueue.HasInteractionOfType(GoHome.Singleton))
                        Sim.MakeSimGoHome(fetcher, false, new InteractionPriority(InteractionPriorityLevel.UserDirected));   // bebe no colo de quem foi buscar
                }
                else if (kid == null)
                {
                    sd.Instantiate(home.LotHome);
                    if (sd.ToddlerOrBelow) CarryChildInteraction.PutInside(sd, home.LotHome);
                }
                else if (sd.ToddlerOrBelow)
                {
                    // ja foi deixado em casa (PutDownChild); se nao, chega em casa direto
                    if (kid.LotCurrent != home.LotHome && !carried) { kid.Destroy(); sd.Instantiate(home.LotHome); CarryChildInteraction.PutInside(sd, home.LotHome); }
                }
                else if (kid.LotCurrent != home.LotHome) Sim.MakeSimGoHome(kid, false, Prio);
                if (home == Household.ActiveHousehold && r.CustodyLoserId == 0)
                    Ui.Notify(host != null && fetcher == null
                        ? Tr.F("{0} trouxe {1} de volta para casa.", host.FirstName, sd.FirstName)
                        : Tr.F("{0} voltou para casa.", sd.FirstName));
            }
            catch (Exception ex) { Log.Write("Casa do pai (volta): " + ex.Message); }
        }

        /// <summary>Filhos da familia deste Sim que estao na casa do outro pai/mae (para ir buscar).</summary>
        public static List<ChildStayRecord> AtOtherParent(Household home)
        {
            List<ChildStayRecord> l = new List<ChildStayRecord>();
            if (home == null) return l;
            foreach (ChildStayRecord r in Store.Data.ChildStays)
                if (r.Kind == OtherParent && r.State == Away && r.HomeHouseholdId == home.HouseholdId) l.Add(r);
            return l;
        }

        /// <summary>O Sim da casa vai ate a casa do outro pai/mae buscar o filho (dirigindo/andando, como o jogador manda).</summary>
        public static void Fetch(Sim actor, ChildStayRecord r)
        {
            SimDescription sd = SimDescription.Find(r.ChildId), host = SimDescription.Find(r.HostSimId);
            if (sd == null || host == null || host.LotHome == null) { Ui.Notify(Tr.T("Não foi possível ir buscar agora.")); return; }
            Sim kid = sd.CreatedSim;
            if (kid == null) kid = sd.Instantiate(host.LotHome);
            Dispatched(r, actor.SimDescription);
            InteractionInstance go = kid == null ? null : new FetchChildInteraction.Definition(r.Id, true).CreateInstance(kid, actor,
                new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
            if (go == null || !actor.InteractionQueue.Add(go)) { r.Dispatched = false; Ui.Notify(Tr.T("Não foi possível ir buscar agora.")); }
        }

        private static void Dispatched(ChildStayRecord r, SimDescription who)
        {
            r.Dispatched = true;
            r.DispatchDay = Bank.Today;
            r.DispatchHour = SimClock.HoursPassedOfDay;
        }

        private static float SinceDispatch(ChildStayRecord r)
        {
            return (Bank.Today - r.DispatchDay) * 24f + SimClock.HoursPassedOfDay - r.DispatchHour;
        }

        // relogio de 15 minutos: so roda enquanto ha filho indo/voltando da casa do outro pai/mae
        private static AlarmHandle sWatch = AlarmHandle.kInvalidHandle;

        public static void Start()
        {
            SupportVisit.Reset();
            HomeHelp.Reset();
            ParentsBack.Reset();
            try { HouseKey.Start(); } catch (Exception ex) { Log.Write("Chave da casa: " + ex.Message); }
            try { FixDuplicates(); } catch (Exception ex) { Log.Write("Filho em duas famílias: " + ex.Message); }
            try
            {
                if (sWatch != AlarmHandle.kInvalidHandle) AlarmManager.Global.RemoveAlarm(sWatch);
                sWatch = AlarmManager.Global.AddAlarmRepeating(15f, TimeUnit.Minutes, Watch, 15f, TimeUnit.Minutes, "Economia filho fora", AlarmType.NeverPersisted, null);
            }
            catch (Exception ex) { Log.Write("Filho fora (relógio): " + ex.Message); }
        }

        // pais/maes que tem que ir embora da sua casa (depois de buscar ou trazer o filho), com a hora em que foram mandados
        private static readonly Dictionary<ulong, float> sLeavers = new Dictionary<ulong, float>();

        private static float Now() { return Bank.Today * 24f + SimClock.HoursPassedOfDay; }

        /// <summary>
        /// Mando o pai/mãe para casa e fico de olho (WatchLeavers): se em 30 minutos do jogo ele ainda estiver no lote sem estar
        /// indo embora, cancelo o que ele estiver fazendo e mando de novo.
        /// </summary>
        internal static void SendHome(Sim s) { SendHome(s, true); }

        /// <summary>Foi chamado de volta: paro de mandar para casa.</summary>
        internal static void StopLeaving(Sim s) { sLeavers.Remove(s.SimDescription.SimDescriptionId); }

        /// <summary>So vigia (sem mandar para casa agora): usado quando o mod mesmo ja esta levando o Sim embora.</summary>
        internal static void WatchLeaving(Sim s)
        {
            if (s == null || s.IsSelectable) return;
            ulong id = s.SimDescription.SimDescriptionId;
            if (!sLeavers.ContainsKey(id)) sLeavers[id] = Now();
        }

        internal static void SendHome(Sim s, bool cancelFirst)
        {
            if (s == null || s.HasBeenDestroyed || s.LotHome == null || s.IsSelectable) return;
            try
            {
                if (!s.InteractionQueue.HasInteractionOfType(GoHome.Singleton))
                {
                    if (cancelFirst) s.InteractionQueue.CancelAllInteractions();
                    Sim.MakeSimGoHome(s, false, Prio);
                }
            }
            catch (Exception ex) { Log.Write("Pai/mãe para casa: " + ex.Message); }
            ulong id = s.SimDescription.SimDescriptionId;
            if (!sLeavers.ContainsKey(id)) sLeavers[id] = Now();
        }

        private static void WatchLeavers()
        {
            foreach (ulong id in new List<ulong>(sLeavers.Keys))
            {
                try
                {
                    SimDescription a = SimDescription.Find(id);
                    Sim s = a != null ? a.CreatedSim : null;
                    if (s == null || s.HasBeenDestroyed || s.LotHome == null || s.LotCurrent == s.LotHome) { sLeavers.Remove(id); continue; }
                    float since = Now() - sLeavers[id];
                    // Não uso teletransporte. Com o cesto na mão ele já está indo (CarryChildInteraction); sem nada na mão e sem estar indo
                    // para casa, mando ir de novo, andando ou de carro.
                    if (since >= 6f) { sLeavers.Remove(id); continue; }
                    if (s.GetObjectInRightHand() is BabyBasket) continue;
                    bool going = s.InteractionQueue.HasInteractionOfType(GoHome.Singleton);
                    if (since >= 0.5f && !going)
                    {
                        s.InteractionQueue.CancelAllInteractions();
                        Sim.MakeSimGoHome(s, false, Prio);
                    }
                }
                catch (Exception ex) { Log.Write("Pai/mãe para casa (olho): " + ex.Message); sLeavers.Remove(id); }
            }
        }

        /// <summary>
        /// Guarda decidida: o filho muda de casa para sempre. Se ele mora comigo, o outro vem buscar; se mora com o outro, ele traz.
        /// Uso a mesma viagem dos dias fora, com a marca de quem perdeu.
        /// </summary>
        public static void Custody(SimDescription kid, SimDescription winner, SimDescription loser, SimDescription host)
        {
            ChildStayRecord r = new ChildStayRecord();
            r.Id = Store.NewId();
            r.ChildId = kid.SimDescriptionId;
            r.HostSimId = host.SimDescriptionId;
            r.Kind = OtherParent;
            r.CustodyLoserId = loser.SimDescriptionId;
            bool going = winner == host;
            r.HomeHouseholdId = going ? kid.Household.HouseholdId : winner.Household.HouseholdId;
            r.State = going ? Going : Away;
            r.StartDay = r.ReturnDay = r.StateDay = Bank.Today;
            r.StateHour = SimClock.HoursPassedOfDay;
            Store.Data.ChildStays.Add(r);
            Later(Watch);
        }

        /// <summary>O filho já é da família nova: espero chegar na casa e apago o registro. Bebê esquecido no lote antigo vai direto.</summary>
        private static void SettleCustody(ChildStayRecord r, SimDescription sd, Household home)
        {
            Sim kid = sd.CreatedSim;
            if (kid != null && home.LotHome != null && kid.LotCurrent != home.LotHome)
            {
                float hours = (Bank.Today - r.StateDay) * 24f + SimClock.HoursPassedOfDay - r.StateHour;
                if (hours < 4f) return;
                if (sd.ToddlerOrBelow)
                {
                    if (kid.Parent != null && hours < 12f) return;   // no colo ou no cesto: ainda está a caminho
                    kid.Destroy();
                    sd.Instantiate(home.LotHome);
                    CarryChildInteraction.PutInside(sd, home.LotHome);
                }
            }
            Store.Data.ChildStays.Remove(r);
        }

        /// <summary>Ida e volta da casa do outro pai/mae: espera ele estar de folga, manda, e destrava se demorar 3 h.</summary>
        public static void Watch()
        {
            if (Household.ActiveHousehold != null) SupportVisit.EnsureFrontDoor(Household.ActiveHousehold.LotHome);   // campainha tambem nas visitas do jogo
            try { WatchLeavers(); } catch (Exception) { }
            try { CarryChildInteraction.WatchTransit(); } catch (Exception) { }
            try { FixDuplicates(); } catch (Exception ex) { Log.Write("Filho em duas famílias: " + ex.Message); }
            try
            {
                if (Store.Data.ChildStays.Count == 0 || GameStates.IsTravelling || GameStates.IsOnVacation) return;
                int today = Bank.Today;
                float hour = SimClock.HoursPassedOfDay;
                foreach (ChildStayRecord r in new List<ChildStayRecord>(Store.Data.ChildStays))
                {
                    if (r.Kind != OtherParent) continue;
                    SimDescription sd = SimDescription.Find(r.ChildId), host = SimDescription.Find(r.HostSimId);
                    Household home = FindHousehold(r.HomeHouseholdId);
                    if (sd == null || sd.IsDead || home == null) { Store.Data.ChildStays.Remove(r); continue; }
                    if (r.CustodyLoserId != 0)
                    {
                        if (!sd.TeenOrBelow) { Store.Data.ChildStays.Remove(r); continue; }
                        if (r.State == Away && sd.Household == home) { SettleCustody(r, sd, home); continue; }
                    }
                    if (host == null || host.IsDead || host.Household == null || host.LotHome == null)
                    {
                        if (r.State == Away) BackFromOtherParent(r, sd, home, null); else Store.Data.ChildStays.Remove(r);
                        continue;
                    }
                    Sim kid = sd.CreatedSim;
                    if (r.State == Going)
                    {
                        if (r.Dispatched) { if (SinceDispatch(r) >= 3f) PickUp(r.Id, null); continue; }
                        if (r.CustodyLoserId != 0 && today > r.StartDay + 1) { PickUp(r.Id, null); continue; }
                        if (today > r.StartDay + 1) { Ui.Notify(Tr.F("{0} não conseguiu vir buscar {1}.", host.FirstName, sd.FirstName)); Store.Data.ChildStays.Remove(r); continue; }
                        if (Free(host) && kid != null && kid.LotCurrent == home.LotHome && !(kid.Posture is InRabbitHolePosture))
                            DispatchPickup(r, sd, host, home);
                        continue;
                    }
                    // na casa do outro pai/mae
                    Sim hs = host.CreatedSim;
                    if (hs != null && kid != null && hs.LotCurrent == home.LotHome && !r.Dispatched
                        && (today - r.StateDay) * 24f + hour - r.StateHour >= 2f)
                    {
                        // ficou na casa depois da troca: vai embora (bebe que ficou chega na casa dele)
                        hs.InteractionQueue.CancelAllInteractions();
                        if (sd.ToddlerOrBelow && kid.Parent != hs && kid.LotCurrent == home.LotHome) { kid.Destroy(); sd.Instantiate(host.LotHome); CarryChildInteraction.PutInside(sd, host.LotHome); }
                        SendHome(hs);
                        r.StateDay = today; r.StateHour = hour;   // de novo so daqui a 2 h
                    }
                    if (r.Dispatched) { if (SinceDispatch(r) >= 3f && !HeldByOther(kid, home)) Back(r.Id, null); continue; }
                    if (today < r.ReturnDay) continue;
                    bool late = today > r.ReturnDay + 1;
                    if (late) { if (!HeldByOther(kid, home)) Back(r.Id, null); continue; }
                    if (Free(host) && (kid == null || !(kid.Posture is InRabbitHolePosture))) DispatchReturn(r, sd, host, home);
                }
            }
            catch (Exception ex) { Log.Write("Filho fora (relógio): " + ex.Message); }
        }

        // ---------------- relogio ----------------

        private static int sLearnHourDay = -1;

        /// <summary>De hora em hora (Scheduler): saidas que travaram, aprendizado diario (9h) e voltas.</summary>
        public static void Hourly()
        {
            if (Store.Data.ChildStays.Count == 0) return;
            if (GameStates.IsTravelling || GameStates.IsOnVacation) return;
            int today = Bank.Today;
            float hour = SimClock.HoursPassedOfDay;
            bool nine = hour >= 9f && sLearnHourDay != today;
            if (nine) sLearnHourDay = today;
            foreach (ChildStayRecord r in new List<ChildStayRecord>(Store.Data.ChildStays))
            {
                try
                {
                    SimDescription sd = SimDescription.Find(r.ChildId);
                    Household home = FindHousehold(r.HomeHouseholdId);
                    if (sd == null || sd.IsDead || home == null) { Store.Data.ChildStays.Remove(r); continue; }
                    if (r.Kind == Grandparents)
                    {
                        if (r.State == Going)
                        {
                            // o taxi nao veio em 3 horas: vai assim mesmo
                            if (!GrandparentsTaxiSituation.Busy(r.Id) && (today > r.StartDay || hour - r.StateHour >= 3f)) Gone(r, sd.CreatedSim);
                            continue;
                        }
                        if (sd.CreatedSim != null)
                        {
                            // o jogo trouxe o Sim de volta ao carregar o save: a viagem acaba aqui
                            BackFromGrandparents(r, sd, home);
                            continue;
                        }
                        if (nine && r.LastLearnDay != today) { r.LastLearnDay = today; Learn(r, sd, false); }
                        if (today >= r.ReturnDay && hour >= 9f) BackFromGrandparents(r, sd, home);
                        continue;
                    }
                    // casa do outro pai/mae: ChildStay.Watch (a cada 15 minutos)
                }
                catch (Exception ex) { Log.Write("Filho fora: " + ex.Message); }
            }
        }

        // ---------------- ajudantes ----------------

        private static ChildStayRecord NewRecord(Sim kid, int kind, ulong host, int days)
        {
            ChildStayRecord r = new ChildStayRecord();
            r.Id = Store.NewId();
            r.ChildId = kid.SimDescription.SimDescriptionId;
            r.HomeHouseholdId = kid.Household.HouseholdId;
            r.HostSimId = host;
            r.Kind = kind;
            r.State = Going;
            r.StartDay = Bank.Today;
            r.ReturnDay = Bank.Today + Math.Max(MinDays, Math.Min(MaxDays, days));
            r.StateDay = Bank.Today;
            r.StateHour = SimClock.HoursPassedOfDay;
            Store.Data.ChildStays.Add(r);
            return r;
        }

        /// <summary>Se o filho e o Sim selecionado, passa a selecao para outro da casa antes de ele sair.</summary>
        private static void SelectSomeoneElse(Sim kid)
        {
            try
            {
                if (kid == null || PlumbBob.SelectedActor != kid || kid.Household == null) return;
                foreach (Sim s in kid.Household.Sims)
                    if (s != kid && s.SimDescription.YoungAdultOrAbove && s.IsSelectable) { PlumbBob.SelectActor(s); return; }
                foreach (Sim s in kid.Household.Sims)
                    if (s != kid && s.IsSelectable) { PlumbBob.SelectActor(s); return; }
            }
            catch (Exception) { }
        }

        internal delegate void Work();

        /// <summary>Roda fora do callback da interacao, como os comandos do jogo (OneShotFunctionTask).</summary>
        internal static void Later(Work w)
        {
            try { Simulator.AddObject(new OneShotFunctionTask(delegate { try { w(); } catch (Exception ex) { Log.Write("Filho fora: " + ex.Message); } })); }
            catch (Exception) { w(); }
        }
    }
}
