using System.Collections.Generic;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Configuracoes (salvas no save). Todos os valores sao editaveis no jogo em
    /// Caixa de correio / Computador > Servicos Financeiros > Configuracoes.
    /// Percentuais em pontos inteiros (50 = 50%); taxas "x10" em decimos de ponto (5 = 0,5%).
    /// </summary>
    [Persistable]
    public class EconomySettings
    {
        // Geral
        public bool Enabled = true;
        public bool IncludeInactiveHouseholds = true;
        public int StatementDays = 7;            // o extrato guarda as movimentacoes destes ultimos dias
        public bool HudShowsPersonal = true;

        // Salario
        public bool SalarySplit = true;
        public int SalaryPersonalPct = 50;
        public int SalaryFixedPersonal = 0;       // >0: valor fixo ao Sim, resto a familia
        public int OtherIncomePersonalPct = 50;   // vendas, royalties, recompensas
        public int PensionPersonalPct = 100;      // aposentadoria paga pelo proprio jogo

        // Compras
        public bool PurchasesPersonalFirst = true;
        public bool BillsPersonalFirst = false;

        // Transporte (taxi, metro; hovertaxi e trem do futuro da EP11). Precos de adulto; criancas, adolescentes e idosos pagam a %.
        public bool TransportEnabled = true;
        public bool TransportTaxiOn = true;
        public int TransportTaxiPrice = 20;
        public bool TransportSubwayOn = true;
        public int TransportSubwayPrice = 15;
        public bool TransportHoverTaxiOn = true;
        public int TransportHoverTaxiPrice = 20;
        public bool TransportHoverTrainOn = true;
        public int TransportHoverTrainPrice = 15;
        public int TransportChildPct = 50;
        public int TransportTeenPct = 70;
        public int TransportElderPct = 50;
        public bool NotifyTransport = true;

        // Impostos
        public int IncomeTaxPct = 10;
        public int BusinessTaxPct = 15;          // imposto sobre o lucro recolhido de sociedade/propriedade (Imobiliaria)
        public bool WealthTaxEnabled = true;
        public int WealthTaxIntervalDays = 7;
        public int WealthBracket1 = 20000;   // ate aqui: 0%
        public int WealthBracket2 = 100000;
        public int WealthRate1x10 = 5;       // faixa 1-2: 0,5%
        public int WealthRate2x10 = 15;      // acima da faixa 2: 1,5%

        // Contas
        public bool BillsEnabled = true;
        public int BillIntervalDays = 7;
        public int BillWeekday = 1;              // dia em que as contas chegam: 0=domingo, 1=segunda ... 6=sabado; 7 = usar o intervalo em dias
        public int BillDueDays = 3;
        public int BillFinePct = 10;
        public int BillInterestPerDayx10 = 10;   // 1,0% ao dia
        public int AutoDebitAfterLateDays = 7;   // 0 = nunca
        public bool WaterEnabled = true;
        public int WaterBase = 40;
        public int WaterPerSim = 15;
        public bool PowerEnabled = true;
        public int PowerBase = 60;
        public int PowerPerSim = 20;
        public bool IptuEnabled = true;
        public int IptuRatex10 = 5;              // 0,5% do valor do imovel por cobranca
        public bool IpvaEnabled = true;
        public int IpvaPerVehicle = 250;         // por veiculo (conta quantos carros a familia tem)
        public bool PhoneEnabled = true;         // celular: por morador
        public int PhonePerSim = 25;
        public bool InternetEnabled = true;      // so cobra se houver computador no lote
        public int InternetPrice = 150;
        public bool LandlineEnabled = true;      // so cobra se houver telefone fixo no lote
        public int LandlinePrice = 150;
        public bool GasEnabled = true;           // gas encanado: so cobra se houver fogao ou churrasqueira no lote
        public int GasPrice = 90;
        public bool TvEnabled = true;            // so cobra se houver televisao no lote
        public int TvPrice = 200;
        public bool WealthScaleEnabled = true;   // contas de servico sobem conforme o dinheiro da familia
        public int WealthScaleStep = 10000;      // a cada tanto de fundos...
        public int WealthScalePct = 5;           // ...a conta sobe tantos %
        public int WealthScaleMax = 100;         // teto do aumento (%)
        public int Rev = 0;                      // versao das configuracoes (migracao de saves antigos)
        public bool UtilitiesToVault = false;
        public bool ReplaceGameBills = true;     // desliga a conta semanal do jogo (% do patrimonio): as contas do mod a substituem
        public bool BillReminders = true;        // aviso de conta vencendo
        public int BillReminderDays = 1;         // dias de antecedencia do aviso
        public bool MailBillsOff;                // false = contas chegam pelo carteiro como papel de conta do jogo
        public bool RepoEnabled = true;          // contas muito atrasadas chamam o Repoman do jogo
        public int RepoAfterLateDays = 10;       // dias de atraso para entregar ao Repoman
        public int MinimumBill = 10;

        // Beneficios
        public bool BenefitsEnabled = true;
        public int BenefitIntervalDays = 7;
        public bool BenefitsFromVault = true;
        public int BenefitTaxPct = 0;
        public int RetirementAmount = 300;
        public bool RetirementSkipGamePension = true;
        public int SingleParentPerChild = 150;
        public int UnemploymentAmount = 200;
        public int LowIncomeAmount = 250;
        public int LowIncomeThreshold = 3000;

        // Banco
        public bool LoansEnabled = true;
        public int LoanInstallmentDays = 7;
        public int LoanLateFeePct = 5;
        public int PersonalLoanLimit = 20000;
        public int PersonalLoanRatex10 = 30;      // 3,0% por parcela (juros simples)
        public int PersonalLoanInstallments = 10;
        public int VehicleLoanLimit = 50000;
        public int VehicleLoanRatex10 = 20;
        public int VehicleLoanInstallments = 20;
        public int HomeLoanLimit = 200000;
        public int HomeLoanRatex10 = 10;
        public int HomeLoanInstallments = 40;
        public int MaxActiveLoansPerSim = 3;

        // Mesada e tarefas
        public bool AllowanceEnabled = true;
        public int AllowanceGiveUpLiking = 15;   // filho abre mao da mesada: relacao sobe
        public int AllowanceCutLiking = 10;      // pai/mae corta a mesada com bronca: relacao desce
        public int AllowanceIntervalDays = 7;
        public int AllowanceDefault = 100;
        public int AllowanceMax = 500;
        public int AllowanceCooldownDays = 7;       // espera para pedir de novo depois de recusado
        public int RpsRounds = 5;                   // rodadas de cada partida de pedra, papel e tesoura (1 a 15)
        public bool EducationOff;                   // desliga o menu Educacao (repreender, limpar, licao, cuidador)
        public bool DebtsOff;                       // desliga cobrar/emprestar/pedir emprestado entre Sims
        public int DebtMaxInstallments = 3;         // maximo de parcelas diarias
        public int DebtRefusePct = 8;               // chance de um Sim nao controlado recusar/dar calote
        public int RpsChildWinPct = 30;             // chance do filho ganhar a disputa de pedra, papel e tesoura
        public int AllowanceSavePct = 100;          // parte da mesada que vai para o cofrinho
        public int SavingsInterestx10 = 20;         // rendimento semanal do cofrinho (pago pelo cofre do governo)
        public bool ChoreHomework = true;
        public bool ChoreDishes = true;
        public bool ChorePlants = true;
        public bool ChoreBed = true;
        public bool ChoreTrash = false;
        public int ChorePay = 50;                   // por tarefa, pago no fim do ciclo se o pai/mae aceitou pagar
        public int ChoreMissPenaltyPct = 25;        // desconto da mesada por dia sem fazer as tarefas
        public bool AutoChoresOff;               // false = crianças/adolescentes vão sozinhos fazer as tarefas que faltam
        public int AutoChoresHour;               // hora do dia (1-23) em que vão; 0 = 17h
        public int ChoreMaxMisses = 3;              // dias seguidos sem fazer: a mesada e cortada (0 = nunca)

        // Doacoes
        public bool DonationEnabled = true;
        public int DonationChancePct = 30;
        public int DonationIntervalDays = 28;
        public int DonationPerSim = 500;

        // Separacao
        public bool DivorceEnabled = true;
        public int SettlementPct = 20;              // % do saldo de quem paga que vai ao ex na separacao
        public int AlimonyAmount = 150;             // pensao alimenticia semanal
        public int AlimonyWeeks = 8;
        // Pensao dos filhos (pai/mae que nao mora com o filho; valores e decisoes sao do mod: Core/ChildSupport.cs)
        public bool ChildSupportEnabled = true;
        public int ChildSupportExtraPerChild = 50;   // cada filho a mais do mesmo pai soma so isto (Rev 14)
        public int ChildSupportCap = 1500;           // teto semanal da pensao por pai e familia (0 = sem teto)
        public int PizzaPrice = 75;                  // precos dos servicos do jogo (0 = o preco do jogo) (Rev 16)
        public int MaidPrice = 180;
        public int ButlerPrice = 4500;               // por semana
        public bool GameCurfew = false;              // toque de recolher do jogo (desligado por padrao)
        public int ChildSupportVisitPct = 20;        // chance por dia (16h) de o pai/mae que paga visitar os filhos (Rev 15)
        // Aba "Automático": cada pagamento do mod pode ser automatico ou feito pelo jogador (familia jogada;
        // as outras familias pagam sempre sozinhas). Desligado: vence, avisa, e o Sim paga na caixa de correio.
        public bool AutoPayChildSupport = false;     // pensao dos filhos
        public bool AutoPayBills = false;            // contas e impostos
        public bool AutoPayLoans = true;             // parcelas de emprestimo do banco (Rev 13)
        public bool AutoPayAllowance = true;         // mesada (Rev 13)
        public bool AutoPayDebts = true;             // dividas entre Sims (Rev 13)
        public bool AutoPayAlimony = true;           // pensao alimenticia da separacao (Rev 13)
        public bool NpcSalaryEnabled = true;        // NPCs com emprego recebem o salario do dia no fim do expediente
        public bool NotifyChores = true;            // avisos: tarefa de casa feita / decepcao do pai ou mae
        public bool NotifyAllowance = true;         // avisos: mesada paga, cortada, sem dinheiro
        public bool NotifyDonations = true;
        public bool NotifyAlimony = true;           // separacao e pensao
        public bool NotifyBills = true;             // contas emitidas, vencendo, Repoman
        public bool NotifyBenefits = true;
        public bool NotifyLoans = true;
        public bool NotifyTaxes = true;
        public bool NotifySummary = false;          // resumo semanal (so para casa com Fundador)
        public bool MoodletsEnabled = true;         // moodlets proprios do mod (salario, contas em dia, mesada, divida...)

        public EconomySettings() { }
    }

    /// <summary>Descricao de uma opcao para o menu (nao e salva; e montada no codigo).</summary>
    public class SettingDef
    {
        public string Category;
        public string Label;
        public bool IsBool;
        public int Min;
        public int Max;
        public string Suffix = "";
        public GetInt GetI;
        public SetInt SetI;
        public GetBool GetB;
        public SetBool SetB;

        public delegate int GetInt(EconomySettings s);
        public delegate void SetInt(EconomySettings s, int v);
        public delegate bool GetBool(EconomySettings s);
        public delegate void SetBool(EconomySettings s, bool v);

        public string ValueText(EconomySettings s)
        {
            if (IsBool) return Tr.T(GetB(s) ? "Sim" : "Não");
            int v = GetI(s);
            if (Suffix == "x10") return (v / 10) + "," + (v % 10) + "%";
            if (Suffix == "dia") return Day(v);
            return v + Suffix;
        }

        /// <summary>Dia das contas pelo nome (0 = domingo ... 6 = sabado; 7 = por intervalo de dias).</summary>
        public static string Day(int v)
        {
            switch (v)
            {
                case 0: return Tr.T("Domingo");
                case 1: return Tr.T("Segunda-feira");
                case 2: return Tr.T("Terça-feira");
                case 3: return Tr.T("Quarta-feira");
                case 4: return Tr.T("Quinta-feira");
                case 5: return Tr.T("Sexta-feira");
                case 6: return Tr.T("Sábado");
                default: return Tr.T("Por intervalo");
            }
        }

        public static List<SettingDef> All = Build();

        private static SettingDef I(string cat, string label, int min, int max, string suffix, GetInt g, SetInt st)
        {
            SettingDef d = new SettingDef();
            d.Category = cat; d.Label = label; d.Min = min; d.Max = max; d.Suffix = suffix; d.GetI = g; d.SetI = st;
            return d;
        }

        private static SettingDef B(string cat, string label, GetBool g, SetBool st)
        {
            SettingDef d = new SettingDef();
            d.Category = cat; d.Label = label; d.IsBool = true; d.GetB = g; d.SetB = st;
            return d;
        }

        private static List<SettingDef> Build()
        {
            const int M = 99999999;
            List<SettingDef> l = new List<SettingDef>();
            // Geral
            l.Add(B("Geral", "Mod ativo", s => s.Enabled, (s, v) => s.Enabled = v));
            l.Add(B("Geral", "Incluir famílias não jogadas", s => s.IncludeInactiveHouseholds, (s, v) => s.IncludeInactiveHouseholds = v));
            l.Add(B("Geral", "Dinheiro da tela mostra saldo do Sim", s => s.HudShowsPersonal, (s, v) => s.HudShowsPersonal = v));
            l.Add(B("Geral", "Compras no modo vivo: pagar primeiro com o saldo do Sim ativo", s => s.PurchasesPersonalFirst, (s, v) => s.PurchasesPersonalFirst = v));
            l.Add(I("Geral", "Extrato: guardar movimentações (dias)", 1, 60, "", s => s.StatementDays, (s, v) => s.StatementDays = v));
            l.Add(B("Geral", "Toque de recolher do jogo", s => s.GameCurfew, (s, v) => { s.GameCurfew = v; Curfew.Apply(); }));
            l.Add(I("Geral", "Preço da pizza (0 = preço do jogo)", 0, 100000, "", s => s.PizzaPrice, (s, v) => { s.PizzaPrice = v; ServicePrices.Sync(); }));
            l.Add(I("Geral", "Preço da faxineira, por visita (0 = preço do jogo)", 0, 100000, "", s => s.MaidPrice, (s, v) => { s.MaidPrice = v; ServicePrices.Sync(); }));
            l.Add(I("Geral", "Preço do mordomo, por semana (0 = preço do jogo)", 0, 100000, "", s => s.ButlerPrice, (s, v) => { s.ButlerPrice = v; ServicePrices.Sync(); }));

            // Automático
            l.Add(B("Automático", "Pagar contas e impostos", s => s.AutoPayBills, (s, v) => s.AutoPayBills = v));
            l.Add(B("Automático", "Pagar pensão dos filhos", s => s.AutoPayChildSupport, (s, v) => s.AutoPayChildSupport = v));
            l.Add(B("Automático", "Pagar parcelas de empréstimo", s => s.AutoPayLoans, (s, v) => s.AutoPayLoans = v));
            l.Add(B("Automático", "Pagar mesada", s => s.AutoPayAllowance, (s, v) => s.AutoPayAllowance = v));
            l.Add(B("Automático", "Pagar dívidas entre Sims", s => s.AutoPayDebts, (s, v) => s.AutoPayDebts = v));
            l.Add(B("Automático", "Pagar pensão alimentícia", s => s.AutoPayAlimony, (s, v) => s.AutoPayAlimony = v));

            // Contas
            l.Add(B("Contas", "Cobrar contas", s => s.BillsEnabled, (s, v) => s.BillsEnabled = v));
            l.Add(B("Contas", "Contas chegam pelo carteiro (pagar no correio, Repoman no 3º dia)", s => !s.MailBillsOff, (s, v) => s.MailBillsOff = !v));
            l.Add(I("Contas", "Dia em que as contas chegam", 0, 7, "dia", s => s.BillWeekday, (s, v) => s.BillWeekday = v));
            l.Add(I("Contas", "Intervalo entre contas (dias, se for por intervalo)", 1, 365, "", s => s.BillIntervalDays, (s, v) => s.BillIntervalDays = v));
            l.Add(I("Contas", "Prazo para pagar (dias)", 0, 60, "", s => s.BillDueDays, (s, v) => s.BillDueDays = v));
            l.Add(I("Contas", "Multa por atraso", 0, 100, "%", s => s.BillFinePct, (s, v) => s.BillFinePct = v));
            l.Add(I("Contas", "Juros por dia de atraso", 0, 1000, "x10", s => s.BillInterestPerDayx10, (s, v) => s.BillInterestPerDayx10 = v));
            l.Add(B("Contas", "Pagamento de contas: usar primeiro o saldo de quem paga", s => s.BillsPersonalFirst, (s, v) => s.BillsPersonalFirst = v));
            l.Add(B("Contas", "Substituir a conta semanal do jogo", s => s.ReplaceGameBills, (s, v) => s.ReplaceGameBills = v));
            l.Add(B("Contas", "Água e energia vão para o cofre", s => s.UtilitiesToVault, (s, v) => s.UtilitiesToVault = v));
            l.Add(B("Contas", "Contas fora do correio: chamar o Repoman", s => s.RepoEnabled, (s, v) => s.RepoEnabled = v));
            l.Add(I("Contas", "Contas fora do correio: Repoman após (dias de atraso)", 1, 365, "", s => s.RepoAfterLateDays, (s, v) => s.RepoAfterLateDays = v));
            l.Add(I("Contas", "Contas fora do correio: débito automático após (dias, 0=nunca)", 0, 365, "", s => s.AutoDebitAfterLateDays, (s, v) => s.AutoDebitAfterLateDays = v));

            // Valor das contas
            l.Add(I("Valor das contas", "Valor mínimo de conta", 0, M, "", s => s.MinimumBill, (s, v) => s.MinimumBill = v));
            l.Add(B("Valor das contas", "Água", s => s.WaterEnabled, (s, v) => s.WaterEnabled = v));
            l.Add(I("Valor das contas", "Água: taxa base", 0, M, "", s => s.WaterBase, (s, v) => s.WaterBase = v));
            l.Add(I("Valor das contas", "Água: por morador", 0, M, "", s => s.WaterPerSim, (s, v) => s.WaterPerSim = v));
            l.Add(B("Valor das contas", "Energia", s => s.PowerEnabled, (s, v) => s.PowerEnabled = v));
            l.Add(I("Valor das contas", "Energia: taxa base", 0, M, "", s => s.PowerBase, (s, v) => s.PowerBase = v));
            l.Add(I("Valor das contas", "Energia: por morador", 0, M, "", s => s.PowerPerSim, (s, v) => s.PowerPerSim = v));
            l.Add(B("Valor das contas", "IPTU", s => s.IptuEnabled, (s, v) => s.IptuEnabled = v));
            l.Add(I("Valor das contas", "IPTU: alíquota sobre o imóvel", 0, 1000, "x10", s => s.IptuRatex10, (s, v) => s.IptuRatex10 = v));
            l.Add(B("Valor das contas", "IPVA", s => s.IpvaEnabled, (s, v) => s.IpvaEnabled = v));
            l.Add(I("Valor das contas", "IPVA: por veículo", 0, M, "", s => s.IpvaPerVehicle, (s, v) => s.IpvaPerVehicle = v));
            l.Add(B("Valor das contas", "Telefone celular (por morador)", s => s.PhoneEnabled, (s, v) => s.PhoneEnabled = v));
            l.Add(I("Valor das contas", "Telefone celular: por morador", 0, M, "", s => s.PhonePerSim, (s, v) => s.PhonePerSim = v));
            l.Add(B("Valor das contas", "Internet (se houver computador)", s => s.InternetEnabled, (s, v) => s.InternetEnabled = v));
            l.Add(I("Valor das contas", "Internet: valor", 0, M, "", s => s.InternetPrice, (s, v) => s.InternetPrice = v));
            l.Add(B("Valor das contas", "Telefone fixo (se houver telefone na casa)", s => s.LandlineEnabled, (s, v) => s.LandlineEnabled = v));
            l.Add(I("Valor das contas", "Telefone fixo: valor", 0, M, "", s => s.LandlinePrice, (s, v) => s.LandlinePrice = v));
            l.Add(B("Valor das contas", "Gás encanado (se houver fogão ou churrasqueira)", s => s.GasEnabled, (s, v) => s.GasEnabled = v));
            l.Add(I("Valor das contas", "Gás encanado: valor", 0, M, "", s => s.GasPrice, (s, v) => s.GasPrice = v));
            l.Add(B("Valor das contas", "Assinatura de TV (se houver televisão)", s => s.TvEnabled, (s, v) => s.TvEnabled = v));
            l.Add(I("Valor das contas", "Assinatura de TV: valor", 0, M, "", s => s.TvPrice, (s, v) => s.TvPrice = v));
            l.Add(B("Valor das contas", "Contas sobem com o dinheiro da família", s => s.WealthScaleEnabled, (s, v) => s.WealthScaleEnabled = v));
            l.Add(I("Valor das contas", "Aumento: a cada (fundos)", 1, M, "", s => s.WealthScaleStep, (s, v) => s.WealthScaleStep = v));
            l.Add(I("Valor das contas", "Aumento: % por faixa", 0, 100, "%", s => s.WealthScalePct, (s, v) => s.WealthScalePct = v));
            l.Add(I("Valor das contas", "Aumento: teto", 0, 1000, "%", s => s.WealthScaleMax, (s, v) => s.WealthScaleMax = v));

            // Salário
            l.Add(B("Salário", "Dividir salário", s => s.SalarySplit, (s, v) => s.SalarySplit = v));
            l.Add(I("Salário", "Parte do Sim", 0, 100, "%", s => s.SalaryPersonalPct, (s, v) => s.SalaryPersonalPct = v));
            l.Add(I("Salário", "Valor fixo ao Sim (0 = usar %)", 0, M, "", s => s.SalaryFixedPersonal, (s, v) => s.SalaryFixedPersonal = v));
            l.Add(I("Salário", "Outras rendas: parte do Sim", 0, 100, "%", s => s.OtherIncomePersonalPct, (s, v) => s.OtherIncomePersonalPct = v));
            l.Add(B("Salário", "Outras famílias trabalham: salário e promoção (NPCs)", s => s.NpcSalaryEnabled, (s, v) => s.NpcSalaryEnabled = v));
            l.Add(I("Salário", "Aposentadoria do jogo: parte do Sim", 0, 100, "%", s => s.PensionPersonalPct, (s, v) => s.PensionPersonalPct = v));

            // Impostos
            l.Add(I("Impostos", "Imposto de renda", 0, 100, "%", s => s.IncomeTaxPct, (s, v) => s.IncomeTaxPct = v));
            l.Add(I("Impostos", "Imposto sobre lucro de sociedade/propriedade", 0, 100, "%", s => s.BusinessTaxPct, (s, v) => s.BusinessTaxPct = v));
            l.Add(B("Impostos", "Imposto sobre patrimônio", s => s.WealthTaxEnabled, (s, v) => s.WealthTaxEnabled = v));
            l.Add(I("Impostos", "Patrimônio: a cada (dias)", 1, 365, "", s => s.WealthTaxIntervalDays, (s, v) => s.WealthTaxIntervalDays = v));
            l.Add(I("Impostos", "Patrimônio: isento até", 0, M, "", s => s.WealthBracket1, (s, v) => s.WealthBracket1 = v));
            l.Add(I("Impostos", "Patrimônio: faixa 2 a partir de", 0, M, "", s => s.WealthBracket2, (s, v) => s.WealthBracket2 = v));
            l.Add(I("Impostos", "Patrimônio: alíquota faixa 1", 0, 1000, "x10", s => s.WealthRate1x10, (s, v) => s.WealthRate1x10 = v));
            l.Add(I("Impostos", "Patrimônio: alíquota faixa 2", 0, 1000, "x10", s => s.WealthRate2x10, (s, v) => s.WealthRate2x10 = v));

            // Benefícios
            l.Add(B("Benefícios", "Pagar benefícios", s => s.BenefitsEnabled, (s, v) => s.BenefitsEnabled = v));
            l.Add(I("Benefícios", "Pagar a cada (dias)", 1, 365, "", s => s.BenefitIntervalDays, (s, v) => s.BenefitIntervalDays = v));
            l.Add(B("Benefícios", "Pagar só com dinheiro do cofre", s => s.BenefitsFromVault, (s, v) => s.BenefitsFromVault = v));
            l.Add(I("Benefícios", "Imposto sobre benefícios", 0, 100, "%", s => s.BenefitTaxPct, (s, v) => s.BenefitTaxPct = v));
            l.Add(I("Benefícios", "Aposentadoria (idosos)", 0, M, "", s => s.RetirementAmount, (s, v) => s.RetirementAmount = v));
            l.Add(B("Benefícios", "Aposentadoria: pular quem já tem pensão do jogo", s => s.RetirementSkipGamePension, (s, v) => s.RetirementSkipGamePension = v));
            l.Add(I("Benefícios", "Pensão pai/mãe solo (por filho)", 0, M, "", s => s.SingleParentPerChild, (s, v) => s.SingleParentPerChild = v));
            l.Add(I("Benefícios", "Auxílio-desemprego", 0, M, "", s => s.UnemploymentAmount, (s, v) => s.UnemploymentAmount = v));
            l.Add(I("Benefícios", "Auxílio baixa renda", 0, M, "", s => s.LowIncomeAmount, (s, v) => s.LowIncomeAmount = v));
            l.Add(I("Benefícios", "Baixa renda: fundo total abaixo de", 0, M, "", s => s.LowIncomeThreshold, (s, v) => s.LowIncomeThreshold = v));

            // Banco
            l.Add(B("Banco", "Permitir empréstimos", s => s.LoansEnabled, (s, v) => s.LoansEnabled = v));
            l.Add(I("Banco", "Parcela a cada (dias)", 1, 365, "", s => s.LoanInstallmentDays, (s, v) => s.LoanInstallmentDays = v));
            l.Add(I("Banco", "Multa por parcela atrasada", 0, 100, "%", s => s.LoanLateFeePct, (s, v) => s.LoanLateFeePct = v));
            l.Add(I("Banco", "Máximo de empréstimos por Sim", 1, 20, "", s => s.MaxActiveLoansPerSim, (s, v) => s.MaxActiveLoansPerSim = v));
            l.Add(I("Banco", "Pessoal: limite", 0, M, "", s => s.PersonalLoanLimit, (s, v) => s.PersonalLoanLimit = v));
            l.Add(I("Banco", "Pessoal: juros por parcela", 0, 1000, "x10", s => s.PersonalLoanRatex10, (s, v) => s.PersonalLoanRatex10 = v));
            l.Add(I("Banco", "Pessoal: parcelas", 1, 120, "", s => s.PersonalLoanInstallments, (s, v) => s.PersonalLoanInstallments = v));
            l.Add(I("Banco", "Veículo: limite", 0, M, "", s => s.VehicleLoanLimit, (s, v) => s.VehicleLoanLimit = v));
            l.Add(I("Banco", "Veículo: juros por parcela", 0, 1000, "x10", s => s.VehicleLoanRatex10, (s, v) => s.VehicleLoanRatex10 = v));
            l.Add(I("Banco", "Veículo: parcelas", 1, 120, "", s => s.VehicleLoanInstallments, (s, v) => s.VehicleLoanInstallments = v));
            l.Add(I("Banco", "Imóvel: limite", 0, M, "", s => s.HomeLoanLimit, (s, v) => s.HomeLoanLimit = v));
            l.Add(I("Banco", "Imóvel: juros por parcela", 0, 1000, "x10", s => s.HomeLoanRatex10, (s, v) => s.HomeLoanRatex10 = v));
            l.Add(I("Banco", "Imóvel: parcelas", 1, 240, "", s => s.HomeLoanInstallments, (s, v) => s.HomeLoanInstallments = v));

            // Mesada
            l.Add(B("Mesada", "Mesada e tarefas ativas", s => s.AllowanceEnabled, (s, v) => s.AllowanceEnabled = v));
            l.Add(I("Mesada", "Pagar a cada (dias)", 1, 365, "", s => s.AllowanceIntervalDays, (s, v) => s.AllowanceIntervalDays = v));
            l.Add(I("Mesada", "Valor sugerido", 0, M, "", s => s.AllowanceDefault, (s, v) => s.AllowanceDefault = v));
            l.Add(I("Mesada", "Valor máximo", 1, M, "", s => s.AllowanceMax, (s, v) => s.AllowanceMax = v));
            l.Add(I("Mesada", "Parte que vai ao cofrinho", 0, 100, "%", s => s.AllowanceSavePct, (s, v) => s.AllowanceSavePct = v));
            l.Add(I("Mesada", "Rendimento semanal do cofrinho", 0, 1000, "x10", s => s.SavingsInterestx10, (s, v) => s.SavingsInterestx10 = v));
            l.Add(I("Mesada", "Espera para pedir de novo (dias)", 0, 365, "", s => s.AllowanceCooldownDays, (s, v) => s.AllowanceCooldownDays = v));
            l.Add(I("Mesada", "Pedra, papel e tesoura: rodadas por partida", 1, 15, "", s => s.RpsRounds, (s, v) => s.RpsRounds = v));
            l.Add(I("Mesada", "Chance do filho ganhar a disputa", 0, 100, "%", s => s.RpsChildWinPct, (s, v) => s.RpsChildWinPct = v));
            l.Add(I("Mesada", "Filho abre mão da mesada: relação sobe", 0, 100, "", s => s.AllowanceGiveUpLiking, (s, v) => s.AllowanceGiveUpLiking = v));
            l.Add(I("Mesada", "Pais cortam a mesada: relação desce", 0, 100, "", s => s.AllowanceCutLiking, (s, v) => s.AllowanceCutLiking = v));

            // Tarefas
            l.Add(B("Tarefas", "Tarefa: lição de casa", s => s.ChoreHomework, (s, v) => s.ChoreHomework = v));
            l.Add(B("Tarefas", "Tarefa: lavar louça", s => s.ChoreDishes, (s, v) => s.ChoreDishes = v));
            l.Add(B("Tarefas", "Tarefa: regar plantas", s => s.ChorePlants, (s, v) => s.ChorePlants = v));
            l.Add(B("Tarefas", "Tarefa: arrumar a cama", s => s.ChoreBed, (s, v) => s.ChoreBed = v));
            l.Add(B("Tarefas", "Tarefa: levar o lixo", s => s.ChoreTrash, (s, v) => s.ChoreTrash = v));
            l.Add(B("Tarefas", "Crianças e adolescentes fazem sozinhos as tarefas que faltam", s => !s.AutoChoresOff, (s, v) => s.AutoChoresOff = !v));
            l.Add(I("Tarefas", "Tarefas sozinhos: hora do dia (0 = 17h)", 0, 23, "h", s => s.AutoChoresHour, (s, v) => s.AutoChoresHour = v));
            l.Add(I("Tarefas", "Pagamento por tarefa", 0, M, "", s => s.ChorePay, (s, v) => s.ChorePay = v));
            l.Add(I("Tarefas", "Desconto por dia sem tarefas", 0, 100, "%", s => s.ChoreMissPenaltyPct, (s, v) => s.ChoreMissPenaltyPct = v));
            l.Add(I("Tarefas", "Dias seguidos para cortar a mesada (0=nunca)", 0, 60, "", s => s.ChoreMaxMisses, (s, v) => s.ChoreMaxMisses = v));

            // Família
            l.Add(B("Família", "Menu Educação (repreender, limpar, lição, cuidador)", s => !s.EducationOff, (s, v) => s.EducationOff = !v));
            l.Add(B("Família", "Dívidas entre Sims", s => !s.DebtsOff, (s, v) => s.DebtsOff = !v));
            l.Add(I("Família", "Dívidas: máximo de parcelas diárias", 1, 3, "", s => s.DebtMaxInstallments, (s, v) => s.DebtMaxInstallments = v));
            l.Add(I("Família", "Dívidas: chance de recusa ou calote de Sim não controlado", 0, 100, "%", s => s.DebtRefusePct, (s, v) => s.DebtRefusePct = v));
            l.Add(B("Família", "Doações ocasionais", s => s.DonationEnabled, (s, v) => s.DonationEnabled = v));
            l.Add(I("Família", "Doações: chance de receber", 0, 100, "%", s => s.DonationChancePct, (s, v) => s.DonationChancePct = v));
            l.Add(I("Família", "Doações: sorteio a cada (dias)", 1, 365, "", s => s.DonationIntervalDays, (s, v) => s.DonationIntervalDays = v));
            l.Add(I("Família", "Doações: valor por Sim da família", 0, M, "", s => s.DonationPerSim, (s, v) => s.DonationPerSim = v));

            // Separação e pensão
            l.Add(B("Separação e pensão", "Acerto na separação", s => s.DivorceEnabled, (s, v) => s.DivorceEnabled = v));
            l.Add(I("Separação e pensão", "Acerto: % do saldo de quem paga", 0, 100, "%", s => s.SettlementPct, (s, v) => s.SettlementPct = v));
            l.Add(I("Separação e pensão", "Pensão alimentícia semanal", 0, M, "", s => s.AlimonyAmount, (s, v) => s.AlimonyAmount = v));
            l.Add(I("Separação e pensão", "Pensão: semanas", 0, 520, "", s => s.AlimonyWeeks, (s, v) => s.AlimonyWeeks = v));
            l.Add(B("Separação e pensão", "Pensão dos filhos", s => s.ChildSupportEnabled, (s, v) => s.ChildSupportEnabled = v));
            l.Add(I("Separação e pensão", "Pensão: acréscimo por filho a mais", 0, M, "", s => s.ChildSupportExtraPerChild, (s, v) => s.ChildSupportExtraPerChild = v));
            l.Add(I("Separação e pensão", "Pensão: teto por pai (0 = sem teto)", 0, M, "", s => s.ChildSupportCap, (s, v) => s.ChildSupportCap = v));
            l.Add(I("Separação e pensão", "Pai/mãe que paga visita os filhos (chance por dia)", 0, 100, "%", s => s.ChildSupportVisitPct, (s, v) => s.ChildSupportVisitPct = v));

            // Transporte
            l.Add(B("Transporte", "Cobrar transporte", s => s.TransportEnabled, (s, v) => s.TransportEnabled = v));
            l.Add(B("Transporte", "Cobrar táxi", s => s.TransportTaxiOn, (s, v) => s.TransportTaxiOn = v));
            l.Add(I("Transporte", "Preço do táxi (adulto)", 0, 10000, "", s => s.TransportTaxiPrice, (s, v) => s.TransportTaxiPrice = v));
            l.Add(B("Transporte", "Cobrar metrô", s => s.TransportSubwayOn, (s, v) => s.TransportSubwayOn = v));
            l.Add(I("Transporte", "Preço do metrô (adulto)", 0, 10000, "", s => s.TransportSubwayPrice, (s, v) => s.TransportSubwayPrice = v));
            l.Add(B("Transporte", "Cobrar hovertáxi (futuro)", s => s.TransportHoverTaxiOn, (s, v) => s.TransportHoverTaxiOn = v));
            l.Add(I("Transporte", "Preço do hovertáxi (adulto)", 0, 10000, "", s => s.TransportHoverTaxiPrice, (s, v) => s.TransportHoverTaxiPrice = v));
            l.Add(B("Transporte", "Cobrar trem do futuro", s => s.TransportHoverTrainOn, (s, v) => s.TransportHoverTrainOn = v));
            l.Add(I("Transporte", "Preço do trem do futuro (adulto)", 0, 10000, "", s => s.TransportHoverTrainPrice, (s, v) => s.TransportHoverTrainPrice = v));
            l.Add(I("Transporte", "Criança paga (do preço)", 0, 100, "%", s => s.TransportChildPct, (s, v) => s.TransportChildPct = v));
            l.Add(I("Transporte", "Adolescente paga (do preço)", 0, 100, "%", s => s.TransportTeenPct, (s, v) => s.TransportTeenPct = v));
            l.Add(I("Transporte", "Idoso paga (do preço)", 0, 100, "%", s => s.TransportElderPct, (s, v) => s.TransportElderPct = v));

            // Avisos
            l.Add(B("Avisos", "Moodlets do mod (humores)", s => s.MoodletsEnabled, (s, v) => s.MoodletsEnabled = v));
            l.Add(B("Avisos", "Contas: chegaram, foram pagas, Repoman", s => s.NotifyBills, (s, v) => s.NotifyBills = v));
            l.Add(B("Avisos", "Contas: lembrete (vencendo ou atrasadas)", s => s.BillReminders, (s, v) => s.BillReminders = v));
            l.Add(I("Avisos", "Contas: lembrete com quantos dias de antecedência", 0, 14, "", s => s.BillReminderDays, (s, v) => s.BillReminderDays = v));
            l.Add(B("Avisos", "Tarefa feita / pai decepcionado", s => s.NotifyChores, (s, v) => s.NotifyChores = v));
            l.Add(B("Avisos", "Mesada (paga, cortada, sem dinheiro)", s => s.NotifyAllowance, (s, v) => s.NotifyAllowance = v));
            l.Add(B("Avisos", "Doações recebidas", s => s.NotifyDonations, (s, v) => s.NotifyDonations = v));
            l.Add(B("Avisos", "Separação e pensão alimentícia", s => s.NotifyAlimony, (s, v) => s.NotifyAlimony = v));
            l.Add(B("Avisos", "Benefícios recebidos", s => s.NotifyBenefits, (s, v) => s.NotifyBenefits = v));
            l.Add(B("Avisos", "Parcelas de empréstimo atrasadas", s => s.NotifyLoans, (s, v) => s.NotifyLoans = v));
            l.Add(B("Avisos", "Imposto sobre patrimônio", s => s.NotifyTaxes, (s, v) => s.NotifyTaxes = v));
            l.Add(B("Avisos", "Transporte pago", s => s.NotifyTransport, (s, v) => s.NotifyTransport = v));
            l.Add(B("Avisos", "Resumo semanal (só para o Fundador)", s => s.NotifySummary, (s, v) => s.NotifySummary = v));
            return l;
        }
    }
}
