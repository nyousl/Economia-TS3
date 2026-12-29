using System.Collections.Generic;
using Sims3.SimIFace;

// O jogo so salva campos [PersistableStatic] de assemblies marcados assim (PersistStatic.GameplayInitialize).
[assembly: PersistableStatic]

namespace Economia.Core
{
    /// <summary>Conta individual de um Sim. O saldo e uma parcela do fundo total da familia no jogo.</summary>
    [Persistable]
    public class SimAccount
    {
        public ulong SimId;
        public ulong HouseholdId;
        public int Balance;
        public int Savings;     // cofrinho: tambem e dinheiro do Sim dentro do total do jogo
        public bool Founder;
        public ulong PiggyPlace;   // guarda-roupa onde o cofrinho está escondido (ObjectId); 0 = nenhum

        public SimAccount() { }
    }

    [Persistable]
    public class BillRecord
    {
        public int Id;
        public ulong HouseholdId;
        public string Kind = "";
        public int Amount;        // valor original
        public int Penalty;       // multa + juros acumulados
        public int IssuedDay;
        public int DueDay;
        public bool Paid;
        public int PaidDay;
        public bool ToVault;      // impostos vao para o cofre; consumo (agua/luz) nao, por padrao
        public bool FineApplied;
        public bool Reminded;     // aviso de vencimento ja mostrado
        public bool ToRepo;       // virou divida ativa e foi entregue ao Repoman
        public ulong MailBillId;  // papel de conta do jogo (Bill) no correio com esta conta; 0 = nenhum (Core/MailBills.cs)

        public BillRecord() { }

        public int Total { get { return Amount + Penalty; } }
    }

    /// <summary>Divida entre dois Sims (cobranca ou emprestimo), paga em ate 3 parcelas diarias, sem juros.</summary>
    [Persistable]
    public class DebtRecord
    {
        public int Id;
        public ulong CreditorId;
        public ulong DebtorId;
        public int Original;
        public int Remaining;
        public int Installment;
        public int InstallmentsLeft;
        public int NextDueDay;
        public int StartDay;
        public int LastNoticeDay = -1;
        public bool Done;

        public DebtRecord() { }
    }

    /// <summary>Cuidador escolhido por um dependente (crianca sem pais na casa ou adulto com traco Infantil).</summary>
    [Persistable]
    public class GuardianRecord
    {
        public ulong DependentId;
        public ulong GuardianId;

        public GuardianRecord() { }
    }

    [Persistable]
    public class LoanRecord
    {
        public int Id;
        public ulong SimId;
        public ulong HouseholdId;
        public string Kind = "";
        public int Principal;
        public int TotalDue;          // principal + juros
        public int Remaining;
        public int Installment;
        public int InstallmentsLeft;
        public int InstallmentsTotal;
        public int NextDueDay;
        public int LateCount;
        public int StartDay;

        public LoanRecord() { }
    }

    [Persistable]
    public class Txn
    {
        public int Day;
        public ulong HouseholdId;
        public ulong SimId;
        public string Kind = "";
        public int Amount;            // positivo = entrada, negativo = saida
        public string Text = "";

        public Txn() { }
    }

    /// <summary>Contrato de mesada: pai/mae paga ao filho (crianca, adolescente ou Sim com traco Infantil).</summary>
    [Persistable]
    public class AllowanceRecord
    {
        public int Id;
        public ulong ChildId;
        public ulong ParentId;
        public int Amount;
        public bool Active;
        public bool PaysChores;       // pai/mae paga tarefas feitas (so depois de pedido e aceito)
        public int ChorePay;          // valor por tarefa escolhido pelo pai/mae
        public int StartDay;
        public int NextDay;
        public int LastRequestDay = -999;
        public int Missed;            // dias seguidos sem fazer as tarefas
        public int MissedThisCycle;
        public int ChoresDone;        // tarefas feitas no ciclo (para pagar no fim)

        public AllowanceRecord() { }
    }

    /// <summary>Tarefas feitas por um Sim em um dia (mascara de bits).</summary>
    [Persistable]
    public class ChoreDay
    {
        public ulong SimId;
        public int Day;
        public int Mask;

        public ChoreDay() { }
    }

    /// <summary>Conta conjunta: dinheiro de dois Sims da mesma casa (parte do total do jogo, como o saldo individual).</summary>
    [Persistable]
    public class JointAccount
    {
        public int Id;
        public ulong HouseholdId;
        public ulong MemberA;
        public ulong MemberB;
        public int Balance;
        public int SalaryPct;     // % da parte individual de cada salario que vai para a conta conjunta

        public JointAccount() { }
    }

    [Persistable]
    public class CoupleRecord
    {
        public ulong SimId;
        public ulong SpouseId;

        public CoupleRecord() { }
    }

    [Persistable]
    public class AlimonyRecord
    {
        public int Id;
        public ulong PayerId;
        public ulong ReceiverId;
        public int Amount;
        public int WeeksLeft;
        public int NextDay;

        public AlimonyRecord() { }
    }

    /// <summary>Pensao dos filhos: um pai/mae que nao mora com o filho (crianca/adolescente) paga a quem cuida dele.
    /// Status: 0 = aguardando resposta, 1 = paga (combinada, ou obrigatoria se quem paga e da familia jogada), 2 = recusada,
    /// 3 = da justica. Owed = semana vencida; Overdue = atraso que a justica desconta sozinha; DueDay = prazo do botao.</summary>
    [Persistable]
    public class ChildSupportRecord
    {
        public int Id;
        public ulong ChildId;
        public ulong PayerId;
        public int Status;
        public int Amount;
        public int NextDay;
        public int Owed;
        public int AskedDay;
        public int Overdue;
        public int DueDay;
        public bool ArrestPending;
        public bool ArrestQueued;   // a ida a delegacia ja foi mandada; o aviso so sai quando ele estiver preso
        public int LastPaid;         // ultimo pagamento feito (valor e dia), para as janelas; 0 = nunca pagou
        public int LastPaidDay;
        public int AppealDay = -999; // ultimo recurso na prefeitura (espera 7 dias para recorrer de novo)
        public int VisitDay = -999;  // ultima visita de quem paga (dou uns dias de folga antes da proxima)

        public ChildSupportRecord() { }
    }

    /// <summary>Guardo aqui o filho que passa uns dias fora. Kind 0 = casa dos avós (sai de táxi, aprende habilidades, inventário
    /// em Items); 1 = casa do outro pai/mãe (muda de família por uns dias). State 0 = indo, 1 = lá, 2 = voltando.</summary>
    [Persistable]
    public class ChildStayRecord
    {
        public int Id;
        public ulong ChildId;
        public ulong HomeHouseholdId;
        public ulong HostSimId;
        public int Kind;
        public int State;
        public int StartDay;
        public int ReturnDay;
        public int StateDay;
        public float StateHour;
        public string Learned = "";
        public int LastLearnDay = -1;
        public bool Dispatched;          // pai/mae (ou o Sim da casa) ja saiu para buscar/trazer
        public int DispatchDay = -1;
        public float DispatchHour;
        public List<Sims3.Gameplay.InventoryItem> Items;
        public ulong CustodyLoserId;     // guarda definitiva: quem perdeu na justiça (0 = só passa uns dias)

        public ChildStayRecord() { }
    }

    /// <summary>Dia da última audiência de guarda de cada filho.</summary>
    [Persistable]
    public class CustodyRecord
    {
        public ulong ChildId;
        public int Day;

        public CustodyRecord() { }
    }

    /// <summary>Chave da casa: o Sim entra na casa dessa família sem tocar a campainha.</summary>
    [Persistable]
    public class HouseKeyRecord
    {
        public ulong SimId;
        public ulong HouseholdId;

        public HouseKeyRecord() { }
    }

    /// <summary>Ultimo dia em que um NPC recebeu salario (do jogo ou do mod), para nao pagar duas vezes.</summary>
    [Persistable]
    public class NpcPayRecord
    {
        public ulong SimId;
        public int Day;

        public NpcPayRecord() { }
    }

    /// <summary>Datas de processamento por familia (cada familia tem seu proprio ciclo).</summary>
    [Persistable]
    public class HouseholdState
    {
        public ulong HouseholdId;
        public int LastBillDay = -1;
        public int LastBenefitDay = -1;
        public int LastWealthTaxDay = -1;
        public int LastSummaryDay = -1;
        public int LastDonationDay = -1;
        public bool NannyPaused;   // só para saves antigos: a babá recorrente já não fica em pausa

        public HouseholdState() { }
    }

    /// <summary>Todos os dados do mod que vao no save.</summary>
    [Persistable]
    public class EconomyData
    {
        public int Version = 1;
        public List<SimAccount> Accounts = new List<SimAccount>();
        public List<BillRecord> Bills = new List<BillRecord>();
        public List<LoanRecord> Loans = new List<LoanRecord>();
        public List<DebtRecord> Debts = new List<DebtRecord>();
        public List<GuardianRecord> Guardians = new List<GuardianRecord>();
        public List<Txn> Transactions = new List<Txn>();
        public List<Txn> Totals = new List<Txn>();   // soma por dia e tipo (28 dias), so da familia jogada: resumos do Fundador e transporte 7 dias
        public List<HouseholdState> States = new List<HouseholdState>();
        public List<AllowanceRecord> Allowances = new List<AllowanceRecord>();
        public List<ChoreDay> ChoreDays = new List<ChoreDay>();
        public List<CoupleRecord> Couples = new List<CoupleRecord>();
        public List<JointAccount> Joints = new List<JointAccount>();
        public List<AlimonyRecord> Alimonies = new List<AlimonyRecord>();
        public List<ChildSupportRecord> ChildSupports = new List<ChildSupportRecord>();
        public List<NpcPayRecord> NpcPays = new List<NpcPayRecord>();
        public List<ChildStayRecord> ChildStays = new List<ChildStayRecord>();
        public List<CustodyRecord> Custodies = new List<CustodyRecord>();
        public List<HouseKeyRecord> HouseKeys = new List<HouseKeyRecord>();
        public int LastSavingsDay = -1;
        public bool LoansElsewhere;     // outro mod estava cuidando dos empréstimos
        public EconomySettings Settings = new EconomySettings();
        public int VaultBalance;
        public int NextId = 1;
        public int LastDailyDay = -1;
        public int LastAutoChoresDay = -1;

        public EconomyData() { }
    }

    public static class Store
    {
        [PersistableStatic]
        public static EconomyData sData;

        public static EconomyData Data
        {
            get
            {
                if (sData == null) sData = new EconomyData();
                if (sData.Settings == null) sData.Settings = new EconomySettings();
                if (sData.Settings.Rev < 5) Migrate(sData.Settings);
                if (sData.Accounts == null) sData.Accounts = new List<SimAccount>();
                if (sData.Bills == null) sData.Bills = new List<BillRecord>();
                if (sData.Guardians == null) sData.Guardians = new List<GuardianRecord>();
                if (sData.Debts == null) sData.Debts = new List<DebtRecord>();
                if (sData.Loans == null) sData.Loans = new List<LoanRecord>();
                if (sData.Transactions == null) sData.Transactions = new List<Txn>();
                if (sData.Totals == null) sData.Totals = new List<Txn>();
                if (sData.States == null) sData.States = new List<HouseholdState>();
                if (sData.Allowances == null) sData.Allowances = new List<AllowanceRecord>();
                if (sData.ChoreDays == null) sData.ChoreDays = new List<ChoreDay>();
                if (sData.Couples == null) sData.Couples = new List<CoupleRecord>();
                if (sData.Joints == null) sData.Joints = new List<JointAccount>();
                if (sData.Alimonies == null) sData.Alimonies = new List<AlimonyRecord>();
                if (sData.ChildSupports == null) sData.ChildSupports = new List<ChildSupportRecord>();
                if (sData.NpcPays == null) sData.NpcPays = new List<NpcPayRecord>();
                if (sData.ChildStays == null) sData.ChildStays = new List<ChildStayRecord>();
                if (sData.Custodies == null) sData.Custodies = new List<CustodyRecord>();
                if (sData.HouseKeys == null) sData.HouseKeys = new List<HouseKeyRecord>();
                if (sData.Settings.Rev < 6) { FixNames(sData); sData.Settings.Rev = 6; }
                if (sData.Settings.Rev < 7)
                {
                    sData.Settings.ChildSupportEnabled = true;
                    sData.Settings.Rev = 7;
                }
                if (sData.Settings.Rev < 8) { sData.Settings.NpcSalaryEnabled = true; sData.Settings.Rev = 8; }
                // Incluo as outras famílias por padrão (contas pagas sozinhas, impostos para o cofre).
                if (sData.Settings.Rev < 9) { sData.Settings.IncludeInactiveHouseholds = true; sData.Settings.Rev = 9; }
                if (sData.Settings.Rev < 10) { sData.Settings.Rev = 10; }
                if (sData.Settings.Rev < 11) { sData.Settings.NotifySummary = false; sData.Settings.Rev = 11; }
                if (sData.Settings.Rev < 12) { sData.Settings.StatementDays = 7; sData.Settings.Rev = 12; }
                // Mantenho automático o que já era automático antes de existir a aba Automático.
                if (sData.Settings.Rev < 13)
                {
                    sData.Settings.AutoPayLoans = true; sData.Settings.AutoPayAllowance = true;
                    sData.Settings.AutoPayDebts = true; sData.Settings.AutoPayAlimony = true;
                    sData.Settings.Rev = 13;
                }
                // Cobro a pensão por pai: o 1º filho cheio, os outros só o acréscimo.
                if (sData.Settings.Rev < 14) { sData.Settings.ChildSupportExtraPerChild = 50; sData.Settings.ChildSupportCap = 1500; sData.Settings.Rev = 14; }
                if (sData.Settings.Rev < 15) { sData.Settings.ChildSupportVisitPct = 20; sData.Settings.Rev = 15; }
                if (sData.Settings.Rev < 16) { sData.Settings.PizzaPrice = 75; sData.Settings.MaidPrice = 180; sData.Settings.ButlerPrice = 4500; sData.Settings.Rev = 16; }
                // A mesada inteira vai para o cofrinho.
                if (sData.Settings.Rev < 17) { sData.Settings.AllowanceSavePct = 100; sData.Settings.Rev = 17; }
                return sData;
            }
        }

        /// <summary>Rev 6: contas e movimentações gravadas por versões antigas sem acento ("Agua", "Gas encanado") ganham acento.</summary>
        private static void FixNames(EconomyData d)
        {
            foreach (BillRecord b in d.Bills) if (b != null) b.Kind = TxnLine.Name(b.Kind);
            foreach (Txn t in d.Transactions) if (t != null) t.Kind = TxnLine.Name(t.Kind);
        }

        /// <summary>Saves antigos: preenche as contas novas (telefone, internet, TV...) e sobe o IPVA padrao antigo (120) para 250.</summary>
        private static void Migrate(EconomySettings s)
        {
            bool old = s.Rev < 1;
            if (s.Rev < 3) { s.DebtMaxInstallments = 3; s.DebtRefusePct = 8; }
            if (s.Rev < 4) { s.AllowanceGiveUpLiking = 15; s.AllowanceCutLiking = 10; }
            if (s.Rev < 5)
            {
                s.TransportEnabled = true;
                s.TransportTaxiOn = true; s.TransportTaxiPrice = 20;
                s.TransportSubwayOn = true; s.TransportSubwayPrice = 15;
                s.TransportHoverTaxiOn = true; s.TransportHoverTaxiPrice = 20;
                s.TransportHoverTrainOn = true; s.TransportHoverTrainPrice = 15;
                s.TransportChildPct = 50; s.TransportTeenPct = 70; s.TransportElderPct = 50;
                s.NotifyTransport = true;
            }
            s.Rev = 5;
            if (s.GasPrice == 0) { s.GasEnabled = true; s.GasPrice = 90; }
            if (!old) return;
            if (s.IpvaPerVehicle == 120 || s.IpvaPerVehicle == 0) s.IpvaPerVehicle = 250;
            if (s.PhonePerSim == 0 && s.InternetPrice == 0 && s.LandlinePrice == 0 && s.TvPrice == 0)
            {
                s.PhoneEnabled = true; s.PhonePerSim = 25;
                s.InternetEnabled = true; s.InternetPrice = 150;
                s.LandlineEnabled = true; s.LandlinePrice = 150;
                s.TvEnabled = true; s.TvPrice = 200;
                s.WealthScaleEnabled = true; s.WealthScaleStep = 10000; s.WealthScalePct = 5; s.WealthScaleMax = 100;
            }
        }

        public static HouseholdState State(ulong householdId)
        {
            foreach (HouseholdState s in Data.States)
            {
                if (s.HouseholdId == householdId) return s;
            }
            HouseholdState n = new HouseholdState();
            n.HouseholdId = householdId;
            Data.States.Add(n);
            return n;
        }

        public static EconomySettings Settings { get { return Data.Settings; } }

        /// <summary>Ao sair do mundo, esquece os dados (o proximo save carregado traz os seus).</summary>
        public static void Reset() { sData = null; }

        public static int NewId() { return Data.NextId++; }
    }
}
