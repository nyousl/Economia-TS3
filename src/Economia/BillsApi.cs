using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;
using Economia.Core;

namespace Economia
{
    /// <summary>
    /// Porta para outro mod assumir as 9 contas da semana (IPTU, Água, Energia, Telefone, Internet, Telefone fixo, TV, Gás e IPVA) e os empréstimos.
    /// Enquanto ele controla, é como se eu não tivesse nada disso: não gero, não mando para o correio, não cobro, não chamo o Repoman e não
    /// empresto. Ele usa o sistema dele e pode cobrar os empréstimos que já existiam.
    /// A conta semanal original do jogo também volta a ser só do jogo: não mexo nela.
    /// O cofrinho (TakeSavings) e o saldo de cada Sim (TakeHand) têm comandos próprios.
    /// Pensão, benefícios, mesada, dívidas entre Sims e transporte continuam comigo.
    /// Só uso tipos simples, para o outro mod chamar por reflexão, sem precisar da minha DLL. Nada disso vai para o save.
    /// Não mudo nomes nem parâmetros daqui: outros mods dependem deles.
    /// </summary>
    public static class BillsApi
    {
        public const int Version = 1;

        // mesma ordem de BillsDialog.Kinds
        private static readonly string[] Ids = { "PropertyTax", "Water", "Power", "Phone", "Internet", "Landline", "Tv", "Gas", "VehicleTax" };

        private const string IncomeTax = "IncomeTax", WealthTax = "WealthTax";

        private static string sOwner, sKey;
        private static int sCount;
        private static bool sSavings, sHand, sWealth;
        private static readonly Dictionary<ulong, int> sBalances = new Dictionary<ulong, int>();

        /// <summary>Nome do mod que controla as contas; nulo = eu mesmo.</summary>
        public static string Owner { get { return sOwner; } }

        /// <summary>
        /// Assume o controle e devolve a chave usada nos outros comandos. Nulo = já está com outro mod (veja Owner).
        /// O mesmo nome pode pedir de novo e recebe a mesma chave.
        /// A conta semanal original do jogo volta ao valor normal: se o outro mod não quiser essa conta, desliga depois de chamar este comando.
        /// </summary>
        public static string Take(string modName)
        {
            if (modName == null || modName.Trim().Length == 0) return null;
            modName = modName.Trim();
            if (modName.Length > 40) modName = modName.Substring(0, 40);
            if (sOwner != null && sOwner != modName) return null;
            bool fresh = sOwner == null;
            Household h = World();
            // antes de sair de cena, acerto o que já foi pago no correio
            if (fresh && h != null)
            {
                try { MailBills.Sync(h); }
                catch (Exception ex) { Log.Write("BillsApi.Take: " + ex.Message); }
            }
            if (fresh) sKey = "bankruptsim-" + (++sCount) + "-" + DateTime.Now.Ticks;     // o .NET do jogo não tem Guid.NewGuid
            sOwner = modName;
            if (h != null)
            {
                // um erro aqui não pode deixar o outro mod sem a chave; o correio é conferido de novo a cada hora
                try
                {
                    GameBills.Sync();
                    MailBills.Sync(h);      // agora tiro do correio o papel das minhas contas
                    if (fresh) Ui.Notify(Tr.F("As contas e os empréstimos agora são controlados por: {0}.", sOwner));
                }
                catch (Exception ex) { Log.Write("BillsApi.Take: " + ex.Message); }
            }
            return sKey;
        }

        /// <summary>Devolve o controle: volto a gerar as contas no próximo dia de contas.</summary>
        public static bool Release(string key)
        {
            if (!Ok(key)) return false;
            sSavings = false;
            sHand = false;
            sWealth = false;
            sBalances.Clear();
            sOwner = null;
            sKey = null;
            if (World() != null)
            {
                GameBills.Sync();
                Ui.Notify(Tr.T("As contas e os empréstimos voltaram para o BankruptSim."));
            }
            return true;
        }

        /// <summary>Não faz mais nada: com outro mod no controle a minha janela de contas some. Fica só para não quebrar quem já chama.</summary>
        public static bool SetEstimate(string key, ulong householdId, string bill, int amount) { return Ok(key); }

        /// <summary>Também não faz mais nada, pelo mesmo motivo.</summary>
        public static bool SetStatus(string key, ulong householdId, int openCount, int openTotal, int dueToday, int late, int fines, int daysToNext) { return Ok(key); }

        /// <summary>
        /// A família pagou uma conta no outro mod. Não tiro dinheiro de ninguém: ele já cobrou. PropertyTax (IPTU) e VehicleTax (IPVA)
        /// vão para o cofre do governo, o que o Fundador administra. As outras só vão se a opção de mandar consumo para o cofre estiver
        /// ligada. Devolve quanto entrou no cofre (0 = nada).
        /// </summary>
        public static int BillPaid(string key, string bill, int amount)
        {
            if (!Ok(key) || amount <= 0 || !Store.Settings.Enabled) return 0;
            if (bill == WealthTax)
            {
                // metade para o meu cofre, metade fica com o outro mod
                if (!sWealth) return 0;
                int half = amount / 2;
                Store.Data.VaultBalance += half;
                return half;
            }
            bool tax = bill == "PropertyTax" || bill == "VehicleTax" || bill == IncomeTax;
            if (!tax && Array.IndexOf(Ids, bill) < 0) return 0;
            if (!tax && !Store.Settings.UtilitiesToVault) return 0;
            Store.Data.VaultBalance += amount;
            return amount;
        }

        // ---------------- empréstimos que já existiam ----------------

        /// <summary>Números dos empréstimos em aberto de uma família. Vazio se ela não deve nada; nulo se a chave estiver errada.</summary>
        public static int[] GetLoans(string key, ulong householdId)
        {
            if (!Ok(key)) return null;
            List<int> ids = new List<int>();
            foreach (LoanRecord l in Store.Data.Loans)
                if (l.Remaining > 0 && l.HouseholdId == householdId) ids.Add(l.Id);
            return ids.ToArray();
        }

        /// <summary>
        /// Dado de um empréstimo: Principal, Remaining (falta pagar), Installment (parcela), InstallmentsLeft, InstallmentsTotal,
        /// DaysToDue (negativo = atrasada), LateCount ou Payoff (quitar hoje, sem os juros futuros). int.MinValue = não achei.
        /// </summary>
        public static int GetLoan(string key, int loanId, string field)
        {
            LoanRecord l = Loan(key, loanId);
            if (l == null) return int.MinValue;
            switch (field)
            {
                case "Principal": return l.Principal;
                case "Remaining": return l.Remaining;
                case "Installment": return l.InstallmentsLeft <= 1 ? l.Remaining : Math.Min(l.Installment, l.Remaining);
                case "InstallmentsLeft": return l.InstallmentsLeft;
                case "InstallmentsTotal": return l.InstallmentsTotal;
                case "DaysToDue": return l.NextDueDay - Bank.Today;
                case "LateCount": return l.LateCount;
                case "Payoff": return Loans.Payoff(l);
            }
            return int.MinValue;
        }

        /// <summary>SimDescriptionId de quem pegou o empréstimo; 0 = não achei.</summary>
        public static ulong GetLoanSim(string key, int loanId)
        {
            LoanRecord l = Loan(key, loanId);
            return l != null ? l.SimId : 0;
        }

        /// <summary>
        /// A família pagou no outro mod: abato da dívida e passo o vencimento para a próxima parcela. Não tiro dinheiro de ninguém.
        /// Com o valor de Payoff ou mais, fica quitado. Devolve quanto foi abatido (pode ser menos que o pedido, no fim).
        /// </summary>
        public static int PayLoan(string key, int loanId, int amount)
        {
            LoanRecord l = Loan(key, loanId);
            if (l == null || amount <= 0) return 0;
            return Loans.PaidElsewhere(l, amount, sOwner);
        }

        /// <summary>Multa ou juros do outro banco: soma na dívida e na próxima parcela. Devolve quanto falta pagar.</summary>
        public static int ChargeLoan(string key, int loanId, int amount)
        {
            LoanRecord l = Loan(key, loanId);
            if (l == null) return 0;
            if (amount > 0) { l.Remaining += amount; l.Installment += amount; l.LateCount++; }
            return l.Remaining;
        }

        private static LoanRecord Loan(string key, int id)
        {
            if (!Ok(key)) return null;
            foreach (LoanRecord l in Store.Data.Loans) if (l.Id == id && l.Remaining > 0) return l;
            return null;
        }

        // ---------------- dinheiro na mão do Sim e saldo da família ----------------
        // O jogo só tem um valor por família (Household.FamilyFunds). Eu anoto, dentro dele, quanto é de cada Sim.

        /// <summary>Dinheiro na mão de um Sim (SimDescriptionId), sem o cofrinho. -1 = Sim não achado ou mod desligado. Não precisa de chave.</summary>
        public static int GetHandMoney(ulong simId)
        {
            SimDescription sd = SimDescription.Find(simId);
            Household h = Home(sd);
            if (h == null || !Store.Settings.Enabled) return -1;
            Bank.Normalize(h);
            return Bank.Personal(sd);
        }

        /// <summary>
        /// Saldo da família (Household.HouseholdId): o que sobra do total do jogo, sem o que está na mão dos Sims, nos cofrinhos e nas
        /// contas conjuntas. -1 = família não achada ou mod desligado. Não precisa de chave.
        /// </summary>
        public static int GetFamilyMoney(ulong householdId)
        {
            Household h = Bank.FindHousehold(householdId);
            if (h == null || !Store.Settings.Enabled) return -1;
            Bank.Normalize(h);
            return Bank.FamilyPool(h);
        }

        /// <summary>Cobra só do dinheiro na mão do Sim. false = ele não tem tudo isso na mão, e nada foi cobrado. text aparece no extrato.</summary>
        public static bool ChargeHand(string key, ulong simId, int amount, string text)
        {
            if (!Ok(key) || amount <= 0 || GetHandMoney(simId) < amount) return false;
            SimDescription sd = SimDescription.Find(simId);
            return Bank.Withdraw(Home(sd), sd, amount, true, Kind(text), Line(text));
        }

        /// <summary>
        /// Cobra do Sim e completa com o saldo da família: primeiro o que ele tem na mão, depois o que faltar. false = os dois juntos não
        /// dão o valor, e nada foi cobrado. Nunca mexe na mão dos outros Sims nem nos cofrinhos.
        /// </summary>
        public static bool ChargeSim(string key, ulong simId, int amount, string text)
        {
            if (!Ok(key) || amount <= 0) return false;
            int hand = GetHandMoney(simId);
            if (hand < 0) return false;
            SimDescription sd = SimDescription.Find(simId);
            Household h = Home(sd);
            if ((long)hand + Bank.FamilyPool(h) < amount) return false;
            return Bank.Withdraw(h, sd, amount, true, Kind(text), Line(text));
        }

        /// <summary>Cobra só do saldo da família. false = não tem tudo isso no saldo, e nada foi cobrado.</summary>
        public static bool ChargeFamily(string key, ulong householdId, int amount, string text)
        {
            if (!Ok(key) || amount <= 0 || GetFamilyMoney(householdId) < amount) return false;
            return Bank.Withdraw(Bank.FindHousehold(householdId), null, amount, false, Kind(text), Line(text));
        }

        /// <summary>Dinheiro novo na mão do Sim. Devolve quanto entrou (o jogo tem um teto).</summary>
        public static int PayHand(string key, ulong simId, int amount, string text)
        {
            if (!Ok(key) || amount <= 0 || GetHandMoney(simId) < 0) return 0;
            SimDescription sd = SimDescription.Find(simId);
            return Pay(Home(sd), sd, amount, text);
        }

        /// <summary>Dinheiro novo no saldo da família. Devolve quanto entrou.</summary>
        public static int PayFamily(string key, ulong householdId, int amount, string text)
        {
            if (!Ok(key) || amount <= 0 || GetFamilyMoney(householdId) < 0) return 0;
            return Pay(Bank.FindHousehold(householdId), null, amount, text);
        }

        private static int Pay(Household h, SimDescription sd, int amount, string text)
        {
            int before = h.FamilyFunds;
            Bank.Deposit(h, sd, amount, sd != null ? amount : 0, Kind(text), Line(text));
            return h.FamilyFunds - before;
        }

        /// <summary>
        /// O outro mod já tirou o dinheiro do jeito dele (ModifyFamilyFunds): escrevo no meu extrato o que foi pago, no lugar da linha
        /// genérica "Gastos no jogo". what = nome de uma das 9 contas (Water, PropertyTax...) ou um texto livre. simId = quem pagou (0 = família).
        /// Não mexe em dinheiro. Quem usa ChargeSim, ChargeHand ou ChargeFamily não precisa disto.
        /// </summary>
        public static bool RecordPayment(string key, ulong householdId, ulong simId, string what, int amount)
        {
            if (!Ok(key) || amount <= 0 || !Store.Settings.Enabled) return false;
            Household h = Bank.FindHousehold(householdId);
            if (h == null) return false;
            Bank.TakeFromGameSpend(h, amount);
            Bank.AddTxn(householdId, simId, Kind(what), -amount, Line(what));
            return true;
        }

        /// <summary>Tipo da linha do extrato: "Conta Água" quando o texto é o nome de uma das 9 contas; senão "Outro mod".</summary>
        private static string Kind(string text)
        {
            if (text == IncomeTax) return "Imposto de renda";
            if (text == WealthTax) return "Imposto patrimônio";
            int i = Array.IndexOf(Ids, text);
            return i >= 0 ? "Conta " + BillsDialog.Kinds[i] : "Outro mod";
        }

        /// <summary>Detalhe da linha: o motivo e o nome do outro mod. Troco ":" e "(" porque o extrato corta o texto neles.</summary>
        private static string Line(string text)
        {
            string s = string.IsNullOrEmpty(text) || text == IncomeTax || text == WealthTax || Array.IndexOf(Ids, text) >= 0 ? sOwner : text + " · " + sOwner;
            return s.Replace(':', ' ').Replace('(', ' ');
        }

        /// <summary>Família que guarda o dinheiro do Sim. O filho que está uns dias fora continua com o dinheiro em casa.</summary>
        private static Household Home(SimDescription sd)
        {
            if (sd == null) return null;
            SimAccount a = Bank.Account(sd, false);
            Household h = a != null && ChildStay.HomeOf(sd) != 0 ? Bank.FindHousehold(a.HouseholdId) : null;
            return h ?? sd.Household;
        }

        // ---------------- saldo de cada Sim ----------------

        /// <summary>
        /// true = o banco do outro mod vira o saldo dos Sims da família jogada. Não divido nem cobro imposto de salário, venda e aposentadoria
        /// dela (o dinheiro fica inteiro na família, e quem assumiu separa e cobra), e as compras não saem mais da mão do Sim.
        /// As outras famílias continuam comigo. A mão deixa de existir: o que estava nela, e tudo que o Sim receber
        /// por mim, fica no fundo da família. false = volto a fazer tudo.
        /// </summary>
        public static bool TakeHand(string key, bool on)
        {
            if (!Ok(key)) return false;
            sHand = on;
            if (!on) sBalances.Clear();
            else Bank.Normalize(World());
            return true;
        }

        /// <summary>Saldo do Sim no banco do outro mod, para eu mostrar no canto da tela e no meu Banco. Só mostra: não mexe em dinheiro.</summary>
        public static bool SetBalance(string key, ulong simId, int amount)
        {
            if (!Ok(key) || !sHand || SimDescription.Find(simId) == null) return false;
            sBalances[simId] = amount;
            return true;
        }

        /// <summary>Porcentagem de imposto que o jogador escolheu: IncomeTax (salário e vendas) ou RetirementTax (aposentadoria). -1 = nome errado.</summary>
        public static int GetTaxRate(string tax)
        {
            int pct = tax == IncomeTax ? Store.Settings.IncomeTaxPct : tax == "RetirementTax" ? Store.Settings.BenefitTaxPct : -1;
            return Math.Min(100, pct);
        }

        // ---------------- imposto sobre patrimônio ----------------

        /// <summary>
        /// true = quem cobra o imposto sobre patrimônio é o outro mod, na cidade toda: eu paro. Do que ele me avisar por BillPaid com "WealthTax",
        /// metade entra no meu cofre. false = volto a cobrar, depois de um prazo inteiro.
        /// </summary>
        public static bool TakeWealthTax(string key, bool on)
        {
            if (!Ok(key)) return false;
            sWealth = on;
            return true;
        }

        // ---------------- cofrinho ----------------

        /// <summary>true = assume o cofrinho: ninguém guarda nem tira por aqui e eu não pago mais rendimento. O dinheiro guardado não se perde. false = devolve.</summary>
        public static bool TakeSavings(string key, bool on)
        {
            if (!Ok(key)) return false;
            sSavings = on;
            return true;
        }

        /// <summary>Quanto o Sim (SimDescriptionId) tem no cofrinho; -1 = não assumiu o cofrinho.</summary>
        public static int GetSavings(string key, ulong simId)
        {
            if (!Ok(key) || !sSavings) return -1;
            SimAccount a = Bank.Account(SimDescription.Find(simId), false);
            return a != null ? a.Savings : 0;
        }

        /// <summary>Positivo = guarda, do saldo do Sim para o cofrinho; negativo = tira. É dinheiro que ele já tem. Devolve quanto mudou de lugar.</summary>
        public static int MoveSavings(string key, ulong simId, int amount)
        {
            SimDescription sd = Saver(key, simId);
            if (sd == null || amount == 0 || amount == int.MinValue) return 0;
            return amount > 0 ? Bank.ToSavings(sd, amount) : -Bank.FromSavings(sd, -amount);
        }

        /// <summary>Rendimento pago pelo outro mod: dinheiro novo, direto no cofrinho. Devolve quanto entrou.</summary>
        public static int AddInterest(string key, ulong simId, int amount)
        {
            SimDescription sd = Saver(key, simId);
            return sd != null && amount > 0 ? Savings.Add(Home(sd), Bank.Account(sd, true), amount) : 0;
        }

        /// <summary>Sim que pode ter cofrinho: criança em diante, com família.</summary>
        private static SimDescription Saver(string key, ulong simId)
        {
            if (!Ok(key) || !sSavings) return null;
            SimDescription sd = SimDescription.Find(simId);
            if (sd == null || sd.Household == null || (sd.ChildOrBelow && !sd.Child)) return null;
            Bank.Normalize(Home(sd));
            return sd;
        }

        // ---------------- uso interno ----------------

        internal static bool Taken { get { return sOwner != null; } }

        /// <summary>O saldo dos Sims desta família está com o outro mod (só a família jogada).</summary>
        internal static bool HandTaken(Household h) { return sOwner != null && sHand && h != null && h == World(); }

        /// <summary>Saldo que o outro mod informou para o Sim. false = ele não informou.</summary>
        internal static bool Balance(SimDescription sd, out int amount)
        {
            amount = 0;
            return sd != null && HandTaken(sd.Household) && sBalances.TryGetValue(sd.SimDescriptionId, out amount);
        }

        internal static bool WealthTaken { get { return sOwner != null && sWealth; } }
        internal static bool SavingsTaken { get { return sOwner != null && sSavings; } }

        /// <summary>É uma das 9 contas e outro mod está no controle: a minha fica parada e escondida.</summary>
        internal static bool Paused(string kind) { return sOwner != null && Array.IndexOf(BillsDialog.Kinds, kind) >= 0; }

        private static bool Ok(string key) { return sOwner != null && key != null && key == sKey; }

        /// <summary>Família jogada, se o mundo já carregou.</summary>
        private static Household World()
        {
            try { return Household.ActiveHousehold; }
            catch (Exception) { return null; }
        }
    }
}
