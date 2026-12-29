using System;
using System.Collections.Generic;
using Economia.Core;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.SimIFace;
using Sims3.UI;

namespace Economia
{
    /// <summary>Uma entrada do menu "Servicos Financeiros".</summary>
    public class FinanceAction
    {
        public delegate string NameFunc(Sim actor);
        public delegate void RunFunc(Sim actor);
        public delegate bool TestFunc(Sim actor);

        public string[] Path;
        public string Label;
        public NameFunc Name;
        public RunFunc Run;
        public TestFunc Visible;
        public NameFunc Value;        // texto da coluna "Valor" na lista
        public bool OnSim;
        public bool EvenIfDisabled;   // aparece mesmo com o mod desligado (configuracoes)
        public bool Direct;           // no computador abre direto (sem o Sim sentar): configuracoes e consultas rapidas
        public bool AtMailbox;        // caixa de correio: o Sim vai ate a caixa e faz a animacao de pagar (MailFinanceInteraction)
    }

    /// <summary>
    /// Interacao imediata generica (padrao NRaas): cada FinanceAction vira uma InteractionDefinition propria,
    /// com caminho de submenu (GetPath) e nome dinamico (GetInteractionName mostra saldos e valores).
    /// </summary>
    public sealed class FinanceInteraction : ImmediateInteraction<Sim, GameObject>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, GameObject, FinanceInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public FinanceAction Action;

            public Definition() { }

            public Definition(FinanceAction action) { Action = action; }

            public override string[] GetPath(bool isFemale)
            {
                if (Action == null || Action.Path == null || Action.Path.Length == 0) return base.GetPath(isFemale);
                return Tr.T(Action.Path);
            }

            protected override string GetInteractionName(Sim actor, GameObject target, InteractionObjectPair iop)
            {
                if (Action == null) return Ui.Title;
                try
                {
                    if (Action.Name != null) return Action.Name(actor);
                    if (Action.Value != null)
                    {
                        string val = Action.Value(actor);
                        if (!string.IsNullOrEmpty(val)) return Tr.T(Action.Label) + ": " + val;
                    }
                }
                catch (Exception) { }
                return Tr.T(Action.Label);
            }

            protected override bool Test(Sim actor, GameObject target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || Action == null || actor == null) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                if (target is Sim && target != actor) return false;
                if (!Store.Settings.Enabled && !Action.EvenIfDisabled) return false;
                try
                {
                    return Action.Visible == null || Action.Visible(actor);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || d.Action == null || Actor == null) return false;
            try
            {
                d.Action.Run(Actor);
            }
            catch (Exception ex)
            {
                Ui.Notify(Tr.F("Economia: erro em '{0}': {1}", d.Action.Label, ex.Message));
            }
            return true;
        }
    }

    /// <summary>
    /// Acao do menu "BankruptSim" no computador: o Sim senta, usa o computador (animacao de digitar, como "Pesquisar na internet")
    /// e a janela da acao aparece enquanto ele usa; ao terminar o computador desliga e o Sim levanta.
    /// </summary>
    public sealed class ComputerFinanceInteraction : Computer.ComputerInteraction
    {
        public sealed class Definition : InteractionDefinition<Sim, Computer, ComputerFinanceInteraction>
        {
            public FinanceAction Action;

            public Definition() { }

            public Definition(FinanceAction action) { Action = action; }

            public override string[] GetPath(bool isFemale)
            {
                if (Action == null || Action.Path == null || Action.Path.Length == 0) return base.GetPath(isFemale);
                return Tr.T(Action.Path);
            }

            protected override string GetInteractionName(Sim actor, Computer target, InteractionObjectPair iop)
            {
                if (Action == null) return Menu.Tab;
                try
                {
                    if (Action.Name != null) return Action.Name(actor);
                    if (Action.Value != null)
                    {
                        string val = Action.Value(actor);
                        if (!string.IsNullOrEmpty(val)) return Tr.T(Action.Label) + ": " + val;
                    }
                }
                catch (Exception) { }
                return Tr.T(Action.Label);
            }

            protected override bool Test(Sim actor, Computer target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || Action == null || actor == null) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                if (!Store.Settings.Enabled && !Action.EvenIfDisabled) return false;
                try
                {
                    if (Action.Visible != null && !Action.Visible(actor)) return false;
                    return target.IsComputerUsable(actor, true, false, isAutonomous);
                }
                catch (Exception) { return false; }
            }
        }

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || d.Action == null || Actor == null) return false;
            StandardEntry();
            if (!Target.StartComputing(this, (Sims3.SimIFace.Enums.SurfaceHeight)2, true))
            {
                StandardExit();
                return false;
            }
            AnimateSim("GenericTyping");
            try
            {
                d.Action.Run(Actor);
            }
            catch (Exception ex)
            {
                Ui.Notify(Tr.F("Economia: erro em '{0}': {1}", d.Action.Label, ex.Message));
            }
            Target.StopComputing(this, Computer.StopComputingAction.TurnOff, false);
            StandardExit();
            return true;
        }
    }

    /// <summary>
    /// Interacao social "Pedir algo": o filho clica no pai/mae e pede mesada ou pagamento por tarefas.
    /// Nada e ativado sem o pai/mae aceitar (ver Allowances.Ask).
    /// </summary>
    public sealed class AskInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, AskInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public bool Chores;
            public bool Fight;

            public Definition() { }

            public Definition(bool chores) { Chores = chores; }

            public Definition(bool chores, bool fight) { Chores = chores; Fight = fight; }

            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { Fight ? "Pedir algo" : "Mesada" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Fight ? "Lutar contra" : Chores ? "Pedir dinheiro por tarefas feitas" : "Pedir mesada");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled || actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                if (Fight) return actor.SimDescription.ChildOrAbove && target.SimDescription.ChildOrAbove;
                try { return Allowances.CanAsk(actor.SimDescription, target.SimDescription, Chores); }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition AllowanceDef = new Definition(false);
        public static readonly Definition ChoresDef = new Definition(true);
        public static readonly Definition FightDef = new Definition(false, true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            try
            {
                if (d.Fight) Allowances.Fight(Actor.SimDescription, Target.SimDescription);
                else Allowances.Ask(Actor.SimDescription, Target.SimDescription, d.Chores);
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro no pedido: {0}", ex.Message)); }
            return true;
        }
    }
    /// <summary>
    /// "Mesada > Cancelar mesada", nos dois sentidos:
    /// o filho clica no pai/mae e abre mao da mesada (conversa, relacao sobe);
    /// o pai/mae clica no filho e corta a mesada (bronca do jogo, como Repreender, relacao desce).
    /// </summary>
    public sealed class AllowanceCancelInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, AllowanceCancelInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public bool Chores;

            public Definition() { }

            public Definition(bool chores) { Chores = chores; }

            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Mesada" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T(Chores ? "Cancelar dinheiro por tarefas feitas" : "Cancelar mesada");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled || !Store.Settings.AllowanceEnabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try
                {
                    return Allowances.Cancellable(actor.SimDescription, target.SimDescription, Chores) != null
                        || Allowances.Cancellable(target.SimDescription, actor.SimDescription, Chores) != null;
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition(false);
        public static readonly Definition ChoresSingleton = new Definition(true);

        protected override bool Run()
        {
            Definition d = InteractionDefinition as Definition;
            if (d == null || Actor == null || Target == null) return false;
            bool ch = d.Chores;
            try
            {
                if (Allowances.Cancellable(Actor.SimDescription, Target.SimDescription, ch) != null)
                {
                    string q = ch ? Tr.F("Abrir mão do dinheiro por tarefas feitas? {0} vai gostar da atitude.", Target.SimDescription.FirstName)
                                  : Tr.F("Abrir mão da mesada? {0} vai gostar da atitude.", Target.SimDescription.FirstName);
                    if (Ui.Confirm(q, Tr.T("Sim"), Tr.T("Não"))) Allowances.GiveUp(Actor.SimDescription, Target.SimDescription, ch);
                }
                else if (Allowances.Cancellable(Target.SimDescription, Actor.SimDescription, ch) != null)
                {
                    string q = ch ? Tr.F("Cortar o dinheiro por tarefas feitas de {0}? Vem com bronca e a relação piora.", Target.SimDescription.FirstName)
                                  : Tr.F("Cortar a mesada de {0}? Vem com bronca e a relação piora.", Target.SimDescription.FirstName);
                    if (Ui.Confirm(q, Tr.T("Cortar"), Tr.T("Voltar"))) Allowances.Cut(Actor, Target, ch);
                }
            }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na mesada: {0}", ex.Message)); }
            return true;
        }
    }
    /// <summary>"Mesada > Dar mesada": o pai/mae clica no filho; conversam e a mesada comeca no valor sugerido.</summary>
    public sealed class AllowanceGiveInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, AllowanceGiveInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Mesada" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                return Tr.T("Dar mesada");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null || actor == target) return false;
                if (!Store.Settings.Enabled || actor.Household == null || actor.Household != Household.ActiveHousehold) return false;
                try { return Allowances.CanGive(actor.SimDescription, target.SimDescription); }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool Run()
        {
            if (Actor == null || Target == null) return false;
            try { Allowances.Give(Actor.SimDescription, Target.SimDescription); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro na mesada: {0}", ex.Message)); }
            return true;
        }
    }

    /// <summary>Clicar no proprio Sim (crianca/adolescente) ou, sendo pai/mae, no filho: "Mesada › Tarefas que faltam (N)".</summary>
    public sealed class ChoresLeftInteraction : ImmediateInteraction<Sim, Sim>
    {
        public sealed class Definition : ImmediateInteractionDefinition<Sim, Sim, ChoresLeftInteraction>
        {

            // Nao aparece no menu do painel de relacionamentos (o jogo e o NRaas montam esse menu com um clique sem Sim):
            // as interacoes do BankruptSim com outro Sim sao feitas pessoalmente.
            public override InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (Social.FromPanel(ref parameters)) return InteractionTestResult.Def_TestFailed;
                return base.Test(ref parameters, ref greyedOutTooltipCallback);
            }
            public override string[] GetPath(bool isFemale)
            {
                return Tr.T(new string[] { "Mesada" });
            }

            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair iop)
            {
                int n = 0;
                try { n = Chores.PendingCount(target.SimDescription); } catch (Exception) { }
                return n > 0 ? Tr.F("Tarefas que faltam ({0})", n) : Tr.T("Tarefas de hoje (todas feitas)");
            }

            protected override bool Test(Sim actor, Sim target, bool isAutonomous, ref GreyedOutTooltipCallback greyedOutTooltipCallback)
            {
                if (isAutonomous || actor == null || target == null) return false;
                if (!Store.Settings.Enabled || !Store.Settings.AllowanceEnabled) return false;
                if (actor.Household == null || actor.Household != Household.ActiveHousehold || target.Household != actor.Household) return false;
                try
                {
                    SimDescription sd = target.SimDescription;
                    if (!Allowances.Eligible(sd) || Chores.Required(sd) == 0) return false;
                    return actor == target || Allowances.Parents(sd).Contains(actor.SimDescription);
                }
                catch (Exception) { return false; }
            }
        }

        public static readonly Definition Singleton = new Definition();

        protected override bool Run()
        {
            if (Target == null) return false;
            try { Ui.Show(Tr.F("Tarefas de {0}", Target.SimDescription.FirstName), Chores.PendingText(Target.SimDescription)); }
            catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro nas tarefas: {0}", ex.Message)); }
            return true;
        }
    }

    /// <summary>PaymentInteractions + FinancialUI: monta os menus e os coloca em caixas de correio, computadores, celulares e Sims.</summary>
    public static class Menu
    {
        private static readonly string R = "BankruptSim";
        public const string Tab = "BankruptSim";
        private static List<FinanceAction> sActions;
        private static FinanceInteraction.Definition sRoot;
        private static readonly Dictionary<GameObject, bool> sDone = new Dictionary<GameObject, bool>();
        private static readonly List<EventListener> sListeners = new List<EventListener>();

        private static string[] P(params string[] sub)
        {
            return sub;
        }

        private static FinanceAction A(string[] path, string label, FinanceAction.RunFunc run)
        {
            FinanceAction a = new FinanceAction();
            a.Path = path;
            a.Label = label;
            a.Run = run;
            return a;
        }

        internal static SimDescription Me(Sim s) { return s.SimDescription; }

        private static List<FinanceAction> Build()
        {
            List<FinanceAction> l = new List<FinanceAction>();
            FinanceAction a;

            // --- saldo / extrato ---
            a = A(P(), "Saldo", delegate (Sim s) { Ui.Scroll(Tr.T("Saldos"), Statement.Balances(s.Household)); });
            a.Value = delegate (Sim s) { Bank.Normalize(s.Household); return Bank.Money(Bank.Shown(Me(s))) + " (família " + Bank.Money(Bank.FamilyPool(s.Household)) + ")"; };
            a.OnSim = true; l.Add(a);

            a = A(P("Extrato"), "Últimas movimentações", delegate (Sim s) { Ui.Scroll(Tr.T("Extrato"), Statement.History(s.Household, 80)); });
            a.OnSim = true; l.Add(a);
            // Resumos: so para o Sim Fundador (Banco > Cofre do governo > Tornar este Sim Fundador).
            a = A(P("Extrato"), "Resumo semanal", delegate (Sim s) { Ui.Scroll(Tr.T("Resumo semanal"), Statement.Summary(s.Household, 7)); });
            a.Visible = delegate (Sim s) { return Taxes.IsFounder(s.SimDescription); };
            a.OnSim = true; l.Add(a);
            a = A(P("Extrato"), "Resumo mensal", delegate (Sim s) { Ui.Scroll(Tr.T("Resumo mensal"), Statement.Summary(s.Household, 28)); });
            a.Visible = delegate (Sim s) { return Taxes.IsFounder(s.SimDescription); };
            a.OnSim = true; l.Add(a);

            // --- transferencias ---
            a = A(P("Transferencias"), "Do meu saldo para a família...", delegate (Sim s)
            {
                int max = Bank.Personal(Me(s)), v;
                if (max <= 0) { Ui.Notify(Tr.T("Saldo individual vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Transferir para a família"), Tr.F("Seu saldo: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferToFamily(Me(s), v))));
            });
            a.Visible = delegate (Sim s) { return !BillsApi.HandTaken(s.Household); };
            a.OnSim = true; l.Add(a);

            a = A(P("Transferencias"), "Da família para o meu saldo...", delegate (Sim s)
            {
                Bank.Normalize(s.Household);
                int max = Bank.FamilyPool(s.Household), v;
                if (max <= 0) { Ui.Notify(Tr.T("Fundo da família vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Pegar do fundo da família"), Tr.F("Fundo da família: {0}", Bank.Money(max)), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Transferido: {0}", Bank.Money(Bank.TransferFromFamily(Me(s), v))));
            });
            a.Visible = delegate (Sim s) { return !BillsApi.HandTaken(s.Household); };
            a.OnSim = true; l.Add(a);

            // --- contas ---
            a = A(P("Contas"), "Pagar todas", delegate (Sim s)
            {
                int total = Bills.OpenTotal(s.Household);
                if (total <= 0) { Ui.Notify(Tr.T("Nenhuma conta em aberto.")); return; }
                if (!Ui.Confirm(Tr.F("Pagar {0} em contas?\n\n{1}", Bank.Money(total), Statement.OpenBills(s.Household)), Tr.T("Pagar"), Tr.T("Cancelar"))) return;
                int paid;
                int n = Bills.PayAll(s.Household, Me(s), out paid);
                int left = Bills.OpenTotal(s.Household);
                Ui.Notify(Tr.F("{0} conta(s) paga(s): {1}{2}", n, Bank.Money(paid), (left > 0 ? Tr.F(". Faltou dinheiro para {0}.", Bank.Money(left)) : ".")));
            });
            a.Value = delegate (Sim s) { return Bank.Money(Bills.OpenTotal(s.Household)); };
            a.OnSim = true; l.Add(a);
            a = A(P("Contas"), "Ver contas em aberto", delegate (Sim s) { BillsDialog.Show(s); });
            a.Visible = delegate (Sim s) { return !BillsApi.Taken; };
            l.Add(a);
            a = A(P("Contas"), "Histórico de contas", delegate (Sim s) { Ui.Scroll(Tr.T("Histórico de contas"), Statement.BillHistory(s.Household)); });
            a.Visible = delegate (Sim s) { return !BillsApi.Taken; };
            l.Add(a);

            // --- banco ---
            l.Add(LoanAction(Loans.Personal, "Empréstimo pessoal..."));
            l.Add(LoanAction(Loans.Vehicle, "Financiamento de veículo..."));
            l.Add(LoanAction(Loans.Home, "Financiamento imobiliario..."));
            a = A(P(Tab), "Meus empréstimos", delegate (Sim s) { Ui.Scroll(Tr.T("Empréstimos"), Statement.LoansText(s.Household)); });
            a.Visible = delegate (Sim s) { return !BillsApi.Taken; };
            a.OnSim = true; l.Add(a);
            a = A(P(Tab), "Pagar a próxima parcela agora", delegate (Sim s)
            {
                List<LoanRecord> act = Loans.Active(Me(s));
                if (act.Count == 0) { Ui.Notify(Tr.T("Nenhum empréstimo ativo.")); return; }
                int ok = 0;
                foreach (LoanRecord r in act) if (Loans.PayInstallment(r, Me(s))) ok++;
                Ui.Notify(Tr.F("{0} de {1} parcela(s) paga(s).", ok, act.Count));
            });
            a.Visible = delegate (Sim s) { return Loans.Active(Me(s)).Count > 0; };
            l.Add(a);
            a = A(P(Tab), "Quitar meus empréstimos", delegate (Sim s)
            {
                List<LoanRecord> act = Loans.Active(Me(s));
                int sum = 0;
                foreach (LoanRecord r in act) sum += Loans.Payoff(r);
                if (!Ui.Confirm(Tr.F("Quitar {0} empréstimo(s) por {1} (juros futuros descontados)?", act.Count, Bank.Money(sum)), Tr.T("Quitar"), Tr.T("Cancelar"))) return;
                int ok = 0;
                foreach (LoanRecord r in act) if (Loans.PayOff(r, Me(s))) ok++;
                Ui.Notify(Tr.F("{0} empréstimo(s) quitado(s).{1}", ok, (ok < act.Count ? Tr.T(" Faltou dinheiro para o resto.") : "")));
            });
            a.Visible = delegate (Sim s) { return Loans.Active(Me(s)).Count > 0; };
            l.Add(a);

            // --- cofre do governo ---
            a = A(P("Cofre do governo"), "Saldo do cofre", delegate (Sim s)
            {
                Ui.Show(Tr.T("Cofre do governo"), Tr.F("Saldo: {0}\n\nRecebe impostos (renda, patrimônio, IPTU, IPVA) e paga os benefícios sociais.\nSomente um Fundador pode sacar, para obras públicas.", Bank.Money(Store.Data.VaultBalance)));
            });
            a.Value = delegate (Sim s) { return Bank.Money(Store.Data.VaultBalance); };
            l.Add(a);
            a = A(P("Cofre do governo"), "Sacar para obra pública...", delegate (Sim s)
            {
                int v;
                int max = Store.Data.VaultBalance;
                if (max <= 0) { Ui.Notify(Tr.T("O cofre está vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Obra pública"), Tr.F("Cofre: {0}. Quanto sacar?", Bank.Money(max)), max, 1, max, out v)) return;
                string err = Taxes.FounderWithdraw(Me(s), v);
                Ui.Notify(err ?? Tr.F("Sacado {0} para obra pública. O valor está no saldo de {1}.", Bank.Money(v), Me(s).FirstName));
            });
            a.Visible = delegate (Sim s) { return Taxes.IsFounder(Me(s)); };
            l.Add(a);
            a = A(P("Cofre do governo"), "Fundador", delegate (Sim s)
            {
                bool now = !Taxes.IsFounder(Me(s));
                Taxes.SetFounder(Me(s), now);
                Ui.Notify(now ? Tr.F("{0} agora é Fundador.", Me(s).FullName) : Tr.F("{0} deixou de ser Fundador.", Me(s).FullName));
            });
            a.Name = delegate (Sim s) { return Tr.T(Taxes.IsFounder(Me(s)) ? "Remover título de Fundador" : "Tornar este Sim Fundador"); };
            l.Add(a);

            AddFamily(l);

            // --- configuracoes ---
            foreach (SettingDef d in SettingDef.All)
            {
                SettingDef def = d;
                a = A(P("Configurações", def.Category), def.Label, delegate (Sim s)
                {
                    EconomySettings st = Store.Settings;
                    if (def.IsBool)
                    {
                        def.SetB(st, !def.GetB(st));
                        Ui.Notify(Tr.T(def.Label) + ": " + def.ValueText(st));
                        return;
                    }
                    int v;
                    string hint = def.Suffix == "x10" ? Tr.T(" (em décimos de ponto: 15 = 1,5%)") : def.Suffix == "dia" ? " (0 = " + SettingDef.Day(0) + " ... 6 = " + SettingDef.Day(6) + ", 7 = " + SettingDef.Day(7) + ")" : "";
                    if (!Ui.AskInt(Tr.T(def.Category), Tr.T(def.Label) + hint + "\n" + Tr.F("Atual: {0}", def.ValueText(st)), def.GetI(st), def.Min, def.Max, out v)) return;
                    def.SetI(st, v);
                    Ui.Notify(Tr.T(def.Label) + ": " + def.ValueText(st));
                });
                a.Value = delegate (Sim s) { return def.ValueText(Store.Settings); };
                a.EvenIfDisabled = true;
                l.Add(a);
            }
            a = A(P("Configurações"), "Abrir janela de configurações", delegate (Sim s) { SettingsDialog.Show(); });
            a.EvenIfDisabled = true;
            l.Add(a);
            a = A(P("Configurações"), "Testar janela nova (tabela do jogo)", delegate (Sim s) { TestWindow.Show(s); });
            a.EvenIfDisabled = true;
            l.Add(a);
            a = A(P("Configurações"), "Restaurar padrões", delegate (Sim s)
            {
                if (!Ui.Confirm(Tr.T("Voltar todas as configurações ao padrão? (saldos, contas e empréstimos não mudam)"), Tr.T("Restaurar"), Tr.T("Cancelar"))) return;
                Store.Data.Settings = new EconomySettings();
                Curfew.Apply();
                Ui.Notify(Tr.T("Configurações restauradas."));
            });
            a.EvenIfDisabled = true; l.Add(a);
            a = A(P("Configurações"), "Devolver todos os saldos individuais à família", delegate (Sim s)
            {
                if (!Ui.Confirm(Tr.T("Zerar os saldos individuais desta família? O dinheiro continua no fundo da família."), Tr.T("Zerar"), Tr.T("Cancelar"))) return;
                foreach (SimAccount acc in Store.Data.Accounts)
                {
                    if (acc.HouseholdId == s.Household.HouseholdId) acc.Balance = 0;
                }
                Ui.Notify(Tr.T("Saldos individuais devolvidos ao fundo da família."));
            });
            a.EvenIfDisabled = true; l.Add(a);
            a = A(P("Configurações"), "Sobre", delegate (Sim s)
            {
                Ui.Show(Tr.F("BankruptSim {0}", EconomiaPlugin.Versao), Tr.F("Banco individual, contas, impostos, benefícios e empréstimos.\nNenhum método do jogo é substituído; o mod só observa o dinheiro da família e organiza quem é dono de cada parte.\n\nMono Patcher {0}", MonoPatcherLib.MonoPatcher.Version));
            });
            a.EvenIfDisabled = true; l.Add(a);

            return l;
        }

        private static bool ManagesAllowances(Sim s)
        {
            return Allowances.ByParent(s.SimDescription.SimDescriptionId).Count > 0;
        }

        private static void AddFamily(List<FinanceAction> l)
        {
            FinanceAction a;
            string[] fam = P("Mesada e tarefas");

            a = A(fam, "Minha mesada", delegate (Sim s) { Ui.Scroll(Tr.T("Minha mesada"), Chores.TodayText(s.SimDescription)); });
            a.Value = delegate (Sim s)
            {
                AllowanceRecord r = Allowances.Find(s.SimDescription.SimDescriptionId);
                return r != null && r.Active ? (r.Amount > 0 ? Bank.Money(r.Amount) : "só tarefas") : "";
            };
            a.Visible = delegate (Sim s) { return Store.Settings.AllowanceEnabled && Allowances.Eligible(s.SimDescription); };
            l.Add(a);

            a = A(fam, "Gerenciar mesadas que eu pago", delegate (Sim s) { ManageAllowances(s); });
            a.Visible = ManagesAllowances;
            l.Add(a);

            string[] pig = P("Cofrinho");
            a = A(pig, "Ver cofrinho", delegate (Sim s)
            {
                SimAccount acc = Bank.Account(s.SimDescription, false);
                Ui.Show(Tr.T("Cofrinho"), Tr.F("Guardado: {0}\nRende {1},{2}% por semana (pago pelo cofre do governo).", Bank.Money(acc != null ? acc.Savings : 0), (Store.Settings.SavingsInterestx10 / 10), (Store.Settings.SavingsInterestx10 % 10)));
            });
            a.Value = delegate (Sim s) { SimAccount acc = Bank.Account(s.SimDescription, false); return Bank.Money(acc != null ? acc.Savings : 0); };
            a.Visible = delegate (Sim s) { return !BillsApi.SavingsTaken && (!s.SimDescription.ChildOrBelow || s.SimDescription.Child); };
            l.Add(a);
            a = A(pig, "Guardar no cofrinho...", delegate (Sim s)
            {
                int max = Bank.Spendable(s.SimDescription), v;
                if (max <= 0) { Ui.Notify(Tr.T("Saldo vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Guardar"), Bank.SpendableText(s.SimDescription, max), max, 1, max, out v)) return;
                Ui.Notify(Tr.F("Guardado: {0}", Bank.Money(Bank.ToSavings(s.SimDescription, v))));
            });
            a.Visible = delegate (Sim s) { return !BillsApi.SavingsTaken && (!s.SimDescription.ChildOrBelow || s.SimDescription.Child); };
            l.Add(a);
            a = A(pig, "Tirar do cofrinho...", delegate (Sim s)
            {
                SimAccount acc = Bank.Account(s.SimDescription, true);
                int v;
                if (acc.Savings <= 0) { Ui.Notify(Tr.T("Cofrinho vazio.")); return; }
                if (!Ui.AskInt(Tr.T("Tirar"), Tr.F("Guardado: {0}", Bank.Money(acc.Savings)), acc.Savings, 1, acc.Savings, out v)) return;
                Bank.FromSavings(s.SimDescription, v);
                Ui.Notify(Tr.F("Retirado: {0}", Bank.Money(v)));
            });
            a.Visible = delegate (Sim s) { return !BillsApi.SavingsTaken && (!s.SimDescription.ChildOrBelow || s.SimDescription.Child); };
            l.Add(a);

            string[] don = P("Doações");
            a = A(don, "Doar a outra família...", delegate (Sim s)
            {
                List<Household> hs = new List<Household>();
                List<string> names = new List<string>();
                foreach (Household h in Household.sHouseholdList)
                {
                    if (h == null || h == s.Household || h.IsServiceNpcHousehold || h.IsTouristHousehold || h.IsAlienHousehold || h.IsPreviousTravelerHousehold || h.LotHome == null) continue;
                    hs.Add(h); names.Add(h.Name);
                }
                if (hs.Count == 0) { Ui.Notify(Tr.T("Nenhuma outra família encontrada.")); return; }
                int i = Ui.Pick(Tr.T("Doar para qual família?"), names, null, Tr.T("Doar"), Tr.T("Cancelar"));
                if (i < 0) return;
                int max = s.Household.FamilyFunds, v;
                if (!Ui.AskInt(Tr.F("Doar para {0}", hs[i].Name), Tr.F("Quanto doar? (disponível {0})", Bank.Money(max)), Math.Min(500, max), 1, Math.Max(1, max), out v)) return;
                string err = Donations.Give(s.SimDescription, hs[i], v);
                Ui.Notify(err ?? Tr.F("Doado {0} para a família {1}.", Bank.Money(v), hs[i].Name));
            });
            a.Visible = delegate (Sim s) { return s.SimDescription.YoungAdultOrAbove; };
            l.Add(a);

            string[] kids = P("Pensão dos filhos");
            a = A(kids, "Pagar pensão", delegate (Sim s) { Ui.Notify(ChildSupport.Pay(s.Household, s.SimDescription)); });
            a.Name = delegate (Sim s) { return Tr.F("Pagar pensão ({0})", Bank.Money(ChildSupport.DueOf(s.SimDescription))); };
            a.Visible = delegate (Sim s) { return Store.Settings.ChildSupportEnabled && ChildSupport.DueOf(s.SimDescription) > 0; };
            l.Add(a);
            a = A(kids, "Ver pensões dos filhos", delegate (Sim s) { Ui.Show(Tr.T("Pensão dos filhos"), ChildSupport.Report(s.SimDescription)); });
            a.Visible = delegate (Sim s) { return Store.Settings.ChildSupportEnabled && ChildSupport.Of(s.SimDescription).Count > 0; };
            l.Add(a);

            string[] div = P("Pensão alimentícia");
            a = A(div, "Ver pensões", delegate (Sim s)
            {
                System.Text.StringBuilder b = new System.Text.StringBuilder();
                foreach (AlimonyRecord r in Store.Data.Alimonies)
                {
                    if (r.PayerId != s.SimDescription.SimDescriptionId && r.ReceiverId != s.SimDescription.SimDescriptionId) continue;
                    SimDescription p = SimDescription.Find(r.PayerId), q = SimDescription.Find(r.ReceiverId);
                    b.Append(p != null ? p.FullName : "?").Append(Tr.T(" paga ")).Append(Bank.Money(r.Amount)).Append(Tr.T(" a ")).Append(q != null ? q.FullName : "?")
                     .Append(Tr.T(" - faltam ")).Append(r.WeeksLeft).Append(Tr.T(" semana(s)\n"));
                }
                Ui.Show(Tr.T("Pensão alimentícia"), b.Length > 0 ? b.ToString() : Tr.T("Nenhuma pensão."));
            });
            a.Visible = delegate (Sim s)
            {
                foreach (AlimonyRecord r in Store.Data.Alimonies)
                    if (r.PayerId == s.SimDescription.SimDescriptionId || r.ReceiverId == s.SimDescription.SimDescriptionId) return true;
                return false;
            };
            l.Add(a);
        }

        private static void ManageAllowances(Sim s)
        {
            List<AllowanceRecord> recs = Allowances.ByParent(s.SimDescription.SimDescriptionId);
            if (recs.Count == 0) { Ui.Notify(Tr.T("Você não paga mesada a ninguém.")); return; }
            List<string> names = new List<string>();
            List<string> vals = new List<string>();
            foreach (AllowanceRecord r in recs)
            {
                SimDescription c = SimDescription.Find(r.ChildId);
                names.Add(c != null ? c.FullName : "?");
                string v = r.Amount > 0 ? Bank.Money(r.Amount) : "";
                if (r.PaysChores) v += (v.Length > 0 ? " + " : "") + Bank.Money(r.ChorePay) + "/tarefa";
                vals.Add(v);
            }
            int i = Ui.Pick(Tr.T("Mesadas que eu pago"), names, vals, Tr.T("Escolher"), Tr.T("Voltar"));
            if (i < 0) return;
            AllowanceRecord rec = recs[i];
            List<string> acts = new List<string>();
            List<int> ids = new List<int>();
            if (rec.Amount > 0) { acts.Add("Mudar o valor da mesada"); ids.Add(0); acts.Add("Parar a mesada"); ids.Add(1); }
            if (rec.PaysChores) { acts.Add("Mudar o valor por tarefa"); ids.Add(2); acts.Add("Parar de pagar as tarefas"); ids.Add(3); }
            int k = Ui.Pick(names[i], acts, null, Tr.T("OK"), Tr.T("Voltar"));
            if (k < 0) return;
            int max = Math.Max(1, Store.Settings.AllowanceMax), val;
            switch (ids[k])
            {
                case 0:
                    if (Ui.AskInt(Tr.T("Mesada"), Tr.F("Novo valor (máximo {0})", Bank.Money(max)), rec.Amount, 1, max, out val)) { rec.Amount = val; Ui.Notify(Tr.F("Mesada agora e {0}.", Bank.Money(val))); }
                    break;
                case 2:
                    if (Ui.AskInt(Tr.T("Tarefas"), Tr.F("Novo valor por tarefa (máximo {0})", Bank.Money(max)), rec.ChorePay, 1, max, out val)) { rec.ChorePay = val; Ui.Notify(Tr.F("Cada tarefa agora vale {0}.", Bank.Money(val))); }
                    break;
                case 1:
                    if (Ui.Confirm(Tr.F("Parar a mesada de {0}?", names[i]), Tr.T("Parar"), Tr.T("Cancelar"))) { rec.Amount = 0; Ui.Notify(Tr.T("Mesada encerrada.")); }
                    break;
                case 3:
                    if (Ui.Confirm(Tr.F("Parar de pagar as tarefas de {0}?", names[i]), Tr.T("Parar"), Tr.T("Cancelar"))) { rec.PaysChores = false; Ui.Notify(Tr.T("Tarefas não serão mais pagas.")); }
                    break;
            }
            if (rec.Amount <= 0 && !rec.PaysChores) rec.Active = false;
        }
        private static FinanceAction LoanAction(string kind, string label)
        {
            FinanceAction a = A(P(Tab), label, delegate (Sim s)
            {
                int limit, rate, n, v;
                Loans.Terms(kind, out limit, out rate, out n);
                if (!Ui.AskInt(label.TrimEnd('.'), Tr.F("Limite: {0}. {1}\nQuanto pedir?", Bank.Money(limit), Loans.Simulate(kind, limit)),
                    Math.Min(limit, 1000), 1, Math.Max(1, limit), out v)) return;
                if (!Ui.Confirm(Tr.F("{0} de {1}:\n{2}\n\nContratar?", kind, Bank.Money(v), Loans.Simulate(kind, v)), Tr.T("Contratar"), Tr.T("Cancelar"))) return;
                string err = Loans.Take(s.SimDescription, kind, v);
                Ui.Notify(err ?? Tr.F("Empréstimo aprovado: {0} no saldo de {1}.", Bank.Money(v), s.SimDescription.FirstName));
            });
            a.Visible = delegate (Sim s) { return Loans.Enabled && s.SimDescription.YoungAdultOrAbove; };
            a.OnSim = true;
            return a;
        }

        // ---------------- injecao ----------------

        private static bool IsTerminal(GameObject o)
        {
            return o is Mailbox || o is Computer || o is Phone;
        }

        // ---------------- menu direto (menu normal do objeto) ----------------

        private static List<FinanceInteraction.Definition> sBankDefs;       // celular
        private static List<ComputerFinanceInteraction.Definition> sPcDefs;  // computador (Sim usa o computador)
        private static List<FinanceInteraction.Definition> sPcDirectDefs;    // computador: configuracoes e consultas, abrem direto
        private static List<FinanceInteraction.Definition> sMailDefs;
        private static List<MailFinanceInteraction.Definition> sMailWalkDefs;

        internal static void PayAllBills(Sim s)
        {
            int total = Bills.OpenTotal(s.Household);
            if (total <= 0) { Ui.Notify(Tr.T("Nenhuma conta em aberto.")); return; }
            if (!Ui.Confirm(Tr.F("Pagar {0} em contas e impostos?\n\n{1}", Bank.Money(total), Statement.OpenBills(s.Household)), Tr.T("Pagar"), Tr.T("Cancelar"))) return;
            int paid;
            int n = Bills.PayAll(s.Household, s.SimDescription, out paid);
            int left = Bills.OpenTotal(s.Household);
            Ui.Notify(Tr.F("{0} conta(s) paga(s): {1}{2}", n, Bank.Money(paid), (left > 0 ? Tr.F(". Faltou dinheiro para {0}.", Bank.Money(left)) : ".")));
        }

        private static List<BillRecord> SortedOpen(Household h)
        {
            List<BillRecord> l = Bills.Open(h);
            l.Sort(delegate (BillRecord x, BillRecord y) { return x.DueDay.CompareTo(y.DueDay); });
            return l;
        }

        private static string BillLine(BillRecord b)
        {
            int d = b.DueDay - Bank.Today;
            string when = d > 0 ? Tr.F("vence em {0} dia(s)", d) : d == 0 ? Tr.T("vence hoje") : Tr.F("atrasada {0} dia(s)", (-d));
            return b.Kind + ": " + Bank.Money(b.Total) + ", " + when;
        }

        private static FinanceAction InBank(FinanceAction x)
        {
            if (x.Path != null && x.Path.Length > 0 && x.Path[0] == Tab) return x;
            FinanceAction c = new FinanceAction();
            c.Label = x.Label; c.Name = x.Name; c.Run = x.Run; c.Visible = x.Visible; c.Value = x.Value;
            c.OnSim = x.OnSim; c.EvenIfDisabled = x.EvenIfDisabled; c.Direct = x.Direct;
            int n = x.Path == null ? 0 : x.Path.Length;
            c.Path = new string[n + 1];
            c.Path[0] = Tab;
            for (int i = 0; i < n; i++) c.Path[i + 1] = x.Path[i];
            return c;
        }

        private static void BuildDirect()
        {
            List<FinanceAction> bank = new List<FinanceAction>();
            List<FinanceAction> mail = new List<FinanceAction>();
            FinanceAction a;
            string[] B = new string[] { Tab };
            string[] C = new string[] { "Contas e impostos" };

            // --- Banco (computador e celular): tudo numa janela so (UI/BankDialog.cs); a lista antiga fica como reserva ---
            a = A(B, "Abrir o banco", delegate (Sim s) { if (!BankPages.Show(s) && !BankDialog.Show(s)) OpenList(s, new string[] { Tab }); });
            a.Name = delegate (Sim s) { Bank.Normalize(s.Household); return Tr.F("Abrir o banco (saldo {0})", Bank.Money(Bank.Shown(Me(s)))); };
            bank.Add(a);
            a = A(B, "Central financeira (extrato, contas, dívidas)", delegate (Sim s)
            {
                if (!CentralPages.Show(s) && !CentralDialog.Show(s)) Ui.Scroll(Tr.T("Saldos"), Statement.Balances(s.Household));
            });
            bank.Add(a);
            a = A(B, "Configurações...", delegate (Sim s) { if (!SettingsDialog.Show()) OpenList(s, new string[0]); });
            a.EvenIfDisabled = true; a.Direct = true;
            bank.Add(a);

            // --- Contas e impostos (caixa de correio) ---
            a = A(C, "Pagar todas as contas e impostos", PayAllBills);
            a.AtMailbox = true;
            a.Name = delegate (Sim s) { return Tr.F("Pagar todas as contas e impostos ({0})", Bank.Money(Bills.OpenTotal(s.Household))); };
            a.Visible = delegate (Sim s) { return Bills.OpenTotal(s.Household) > 0; };
            mail.Add(a);
            a = A(C, "Ver contas em aberto", delegate (Sim s) { BillsDialog.Show(s); });
            a.Name = delegate (Sim s)
            {
                int n = Bills.Open(s.Household).Count;
                return n > 0 ? Tr.F("Ver contas em aberto ({0})", n) : Tr.T("Ver contas em aberto");
            };
            a.Visible = delegate (Sim s) { return !BillsApi.Taken; };    // com outro mod cuidando das contas, só esta opção some do correio
            mail.Add(a);
            a = A(C, "Central financeira (saldo, extrato, contas, dívidas)", delegate (Sim s)
            {
                if (!CentralPages.Show(s) && !CentralDialog.Show(s)) Ui.Scroll(Tr.T("Saldos"), Taxes.IsFounder(s.SimDescription)
                    ? Tr.F("{0}\n\n{1}\n\n{2}", Statement.Balances(s.Household), Statement.Summary(s.Household, 7), Debts.Report(Me(s)))
                    : Tr.F("{0}\n\n{1}", Statement.Balances(s.Household), Debts.Report(Me(s))));
            });
            mail.Add(a);
            a = A(C, "Pagar com a conta conjunta", delegate (Sim s)
            {
                JointAccount j = Joints.Of(Me(s));
                if (j == null) { Ui.Notify(Tr.T("Você não tem conta conjunta.")); return; }
                int paid;
                int n = Joints.PayBills(s.Household, j, out paid);
                Ui.Notify(n > 0 ? Tr.F("{0} conta(s) paga(s) pela conta conjunta: {1}", n, Bank.Money(paid)) : Tr.T("Nenhuma conta paga (conta conjunta vazia ou sem contas)."));
            });
            a.Visible = delegate (Sim s) { return Joints.Of(Me(s)) != null && Bills.OpenTotal(s.Household) > 0; };
            a.AtMailbox = true;
            mail.Add(a);
            a = A(C, "Ver dívidas entre Sims", delegate (Sim s) { Ui.Scroll(Tr.T("Dívidas entre Sims"), Debts.HouseholdReport(s.Household)); });
            a.Visible = delegate (Sim s) { return Debts.HouseholdHasDebts(s.Household); };
            mail.Add(a);

            // Deixei mesada, cofrinho, doações, pensão, cofre e as opções de Configurações nas abas do Banco e da janela de
            // Configurações, fora do menu BankruptSim. Se uma janela não abrir, a lista antiga (OpenList) ainda tem tudo.
            if (sActions == null) sActions = Build();
            FinanceAction tasks = A(new string[] { "Mesada e tarefas" }, "Tarefas de hoje", delegate (Sim s) { Ui.Scroll(Tr.T("Tarefas de hoje"), Chores.TodayText(Me(s))); });
            tasks.Visible = delegate (Sim s) { return Store.Settings.AllowanceEnabled && Allowances.Eligible(Me(s)); };
            tasks.Direct = true;

            // Tarefas de casa: agora na janela de Configurações (categoria Tarefas); o laço fica, sem ir para o menu.
            foreach (SettingDef sd in SettingDef.All)
            {
                if (!sd.Label.StartsWith("Tarefa:")) continue;
                SettingDef def2 = sd;
                FinanceAction t = A(new string[] { "Mesada e tarefas", "Tarefas da casa" }, def2.Label, delegate (Sim s)
                {
                    def2.SetB(Store.Settings, !def2.GetB(Store.Settings));
                    Ui.Notify(Tr.T(def2.Label) + ": " + def2.ValueText(Store.Settings));
                });
                t.Value = delegate (Sim s) { return def2.ValueText(Store.Settings); };
                t.EvenIfDisabled = true; t.Direct = true;
            }

            // --- Correio: uma opcao por conta, com valor e prazo ---
            for (int slot = 0; slot < 6; slot++)
            {
                int idx = slot;
                FinanceAction one = A(new string[] { "Contas e impostos", "Pagar uma conta" }, "Conta " + (idx + 1), delegate (Sim s)
                {
                    List<BillRecord> open = SortedOpen(s.Household);
                    if (idx >= open.Count) { Ui.Notify(Tr.T("Essa conta já foi paga.")); return; }
                    BillRecord b = open[idx];
                    if (!Ui.Confirm(Tr.F("Pagar {0}?", BillLine(b)), Tr.T("Pagar"), Tr.T("Cancelar"))) return;
                    Ui.Notify(Bills.Pay(b, Me(s)) ? Tr.F("Conta {0} paga: {1}", b.Kind, Bank.Money(b.Total)) : Tr.F("Dinheiro insuficiente para {0} ({1}).", b.Kind, Bank.Money(b.Total)));
                });
                one.Name = delegate (Sim s)
                {
                    List<BillRecord> open = SortedOpen(s.Household);
                    return idx < open.Count ? BillLine(open[idx]) : Tr.F("Conta {0}", idx + 1);
                };
                one.Visible = delegate (Sim s) { return idx < SortedOpen(s.Household).Count; };
                one.AtMailbox = true;
                mail.Add(one);
            }
            // So quem deve a pensao (o pai/mae) ve e paga: os outros moradores da casa nao tem nada com isso.
            FinanceAction kid = A(new string[] { "Contas e impostos" }, "Pagar pensão dos filhos", delegate (Sim s) { Ui.Notify(ChildSupport.Pay(s.Household, s.SimDescription)); });
            kid.Name = delegate (Sim s) { return Tr.F("Pagar pensão dos filhos ({0})", Bank.Money(ChildSupport.DueOf(s.SimDescription))); };
            kid.Visible = delegate (Sim s) { return Store.Settings.ChildSupportEnabled && ChildSupport.DueOf(s.SimDescription) > 0; };
            kid.AtMailbox = true;
            mail.Add(kid);
            FinanceAction inst = A(new string[] { "Contas e impostos" }, "Pagar parcela de empréstimo", delegate (Sim s)
            {
                List<LoanRecord> act = Loans.ActiveFor(s.Household);
                int ok = 0;
                foreach (LoanRecord r in act) if (Loans.PayInstallment(r, Me(s))) ok++;
                Ui.Notify(Tr.F("{0} de {1} parcela(s) paga(s).", ok, act.Count));
            });
            inst.Name = delegate (Sim s)
            {
                int sum = 0;
                foreach (LoanRecord r in Loans.ActiveFor(s.Household)) sum += Math.Min(r.Installment, r.Remaining);
                return Tr.F("Pagar parcelas de empréstimo ({0})", Bank.Money(sum));
            };
            inst.Visible = delegate (Sim s) { return Loans.ActiveFor(s.Household).Count > 0; };
            inst.AtMailbox = true;

            // Pagamentos manuais (aba Automatico desligada): so aparecem para quem deve, com algo vencido.
            FinanceAction alw = A(new string[] { "Contas e impostos" }, "Pagar mesada", delegate (Sim s) { Allowances.PayDue(Me(s)); });
            alw.Name = delegate (Sim s) { return Tr.F("Pagar mesada ({0})", Bank.Money(Allowances.DueTotal(Me(s)))); };
            alw.Visible = delegate (Sim s) { return !Store.Settings.AutoPayAllowance && Allowances.DueBy(Me(s)).Count > 0; };
            alw.AtMailbox = true;
            mail.Add(alw);
            FinanceAction dbt = A(new string[] { "Contas e impostos" }, "Pagar dívidas", delegate (Sim s) { string m = Debts.PayDue(Me(s)); if (m.Length > 0) Ui.Notify(m); });
            dbt.Name = delegate (Sim s) { return Tr.F("Pagar dívidas ({0})", Bank.Money(Debts.DueTotal(Me(s)))); };
            dbt.Visible = delegate (Sim s) { return !Store.Settings.AutoPayDebts && Debts.DueBy(Me(s)).Count > 0; };
            dbt.AtMailbox = true;
            mail.Add(dbt);
            FinanceAction alm = A(new string[] { "Contas e impostos" }, "Pagar pensão alimentícia", delegate (Sim s) { Divorces.PayAlimonyDue(Me(s)); });
            alm.Name = delegate (Sim s)
            {
                int t = 0;
                foreach (AlimonyRecord r in Divorces.AlimonyDueBy(Me(s))) t += r.Amount;
                return Tr.F("Pagar pensão alimentícia ({0})", Bank.Money(t));
            };
            alm.Visible = delegate (Sim s) { return !Store.Settings.AutoPayAlimony && Divorces.AlimonyDueBy(Me(s)).Count > 0; };
            alm.AtMailbox = true;
            mail.Add(alm);
            mail.Add(inst);

            // Testes: só aparece com "testingcheatsenabled true", como os DEBUG do proprio jogo na caixa de correio.
            string[] dbg = new string[] { "DEBUG Economia" };
            string[][] tests = new string[][] {
                new string[] { "contas", "DEBUG: contas chegam agora" },
                new string[] { "repoman", "DEBUG: contas atrasam e o Repoman vem" },
                new string[] { "pensao", "DEBUG: pensão do meu Sim vence agora" },
                new string[] { "prisao", "DEBUG: polícia vem prender (pensão atrasada)" },
                new string[] { "delegacia", "DEBUG: Sim vai sozinho à delegacia (pensão atrasada)" } };
            foreach (string[] tt in tests)
            {
                string code = tt[0];
                FinanceAction d = A(dbg, tt[1], delegate (Sim s) { DebugCheats.Do(code); });
                d.Visible = delegate (Sim s) { return Sims3.Gameplay.Core.Cheats.sTestingCheatsEnabled; };
                mail.Add(d);
            }

            // Computador e celular: tudo dentro de uma unica aba "Banco" (nada solto no menu do objeto).
            sBankDefs = new List<FinanceInteraction.Definition>();
            sPcDefs = new List<ComputerFinanceInteraction.Definition>();
            sPcDirectDefs = new List<FinanceInteraction.Definition>();
            foreach (FinanceAction x in bank)
            {
                FinanceAction y = InBank(x);
                sBankDefs.Add(new FinanceInteraction.Definition(y));
                if (y.Direct) sPcDirectDefs.Add(new FinanceInteraction.Definition(y));
                else sPcDefs.Add(new ComputerFinanceInteraction.Definition(y));
            }
            sMailDefs = new List<FinanceInteraction.Definition>();
            sMailWalkDefs = new List<MailFinanceInteraction.Definition>();
            foreach (FinanceAction x in mail)
            {
                // acoes de pagar: o Sim vai ate a caixa e faz a animacao de "Pagar contas" do jogo
                if (x.AtMailbox) sMailWalkDefs.Add(new MailFinanceInteraction.Definition(x));
                else sMailDefs.Add(new FinanceInteraction.Definition(x));
            }
        }
        private static FinanceInteraction.Definition Root()
        {
            if (sRoot == null)
            {
                FinanceAction a = A(new string[0], R + "...", delegate (Sim s) { OpenList(s, new string[0]); });
                a.Name = delegate (Sim s) { return R + "... (" + Bank.Money(Bank.Shown(Me(s))) + ")"; };
                a.EvenIfDisabled = true;
                sRoot = new FinanceInteraction.Definition(a);
            }
            return sRoot;
        }

        public static void AddTo(GameObject o)
        {
            if (o == null || sDone.ContainsKey(o)) return;
            if (o is Sim)
            {
                sDone[o] = true;
                o.AddInteraction(AskInteraction.AllowanceDef, true);
                o.AddInteraction(AskInteraction.ChoresDef, true);
                o.AddInteraction(AskInteraction.FightDef, true);
                o.AddInteraction(AllowanceCancelInteraction.Singleton, true);
                o.AddInteraction(AllowanceCancelInteraction.ChoresSingleton, true);
                o.AddInteraction(AllowanceGiveInteraction.Singleton, true);
                o.AddInteraction(ChoresLeftInteraction.Singleton, true);
                o.AddInteraction(DebtInteraction.ChargeDef, true);
                o.AddInteraction(DebtInteraction.LendDef, true);
                o.AddInteraction(DebtInteraction.BorrowDef, true);
                o.AddInteraction(DebtInteraction.ChildSupportDef, true);
                o.AddInteraction(HelpInteraction.RepairDef, true);
                o.AddInteraction(HelpInteraction.BegDef, true);
                o.AddInteraction(HouseKeyInteraction.GiveDef, true);
                o.AddInteraction(HouseKeyInteraction.BackDef, true);
                o.AddInteraction(EducationInteraction.ScoldDef, true);
                o.AddInteraction(EducationInteraction.CleanDef, true);
                o.AddInteraction(EducationInteraction.HomeworkDef, true);
                o.AddInteraction(EducationInteraction.TimeOutDef, true);
                o.AddInteraction(EducationInteraction.GroundDef, true);
                o.AddInteraction(EducationInteraction.BanDef, true);
                o.AddInteraction(GuardianInteraction.ChooseDef, true);
                o.AddInteraction(GuardianInteraction.RemoveDef, true);
                o.AddInteraction(MentorInteraction.Singleton, true);
                return;
            }
            if (o is Sims3.Gameplay.Objects.Beds.Bed) { sDone[o] = true; o.AddInteraction(PiggyBedInteraction.Singleton, true); return; }
            if (o is Sims3.Gameplay.Objects.ShelvesStorage.Dresser)
            {
                sDone[o] = true;
                o.AddInteraction(PiggyDresserInteraction.HideDef, true);
                o.AddInteraction(PiggyDresserInteraction.OpenDef, true);
                o.AddInteraction(PiggyDresserInteraction.PutDef, true);
                return;
            }
            if (!IsTerminal(o)) return;
            sDone[o] = true;
            if (sBankDefs == null) BuildDirect();
            if (o is Computer)
            {
                foreach (ComputerFinanceInteraction.Definition d in sPcDefs) o.AddInteraction(d, true);
                foreach (FinanceInteraction.Definition d in sPcDirectDefs) o.AddInteraction(d, true);
                return;
            }
            if (o is Mailbox) foreach (MailFinanceInteraction.Definition d in sMailWalkDefs) o.AddInteraction(d, true);
            foreach (FinanceInteraction.Definition d in (o is Mailbox ? sMailDefs : sBankDefs))
            {
                o.AddInteraction(d, true);
                if (o is Phone) o.AddInventoryInteraction(d);
            }
            if (o is Phone)
            {
                // "Ligar para Sim... > Pedir pensão dos filhos", junto das ligacoes do jogo
                o.AddInteraction(ChildSupportCallInteraction.Singleton, true);
                o.AddInventoryInteraction(ChildSupportCallInteraction.Singleton);
                o.AddInteraction(HelpCallInteraction.Singleton, true);
                o.AddInventoryInteraction(HelpCallInteraction.Singleton);
                o.AddInteraction(StayCallInteraction.Singleton, true);
                o.AddInventoryInteraction(StayCallInteraction.Singleton);
                o.AddInteraction(StayCallInteraction.FetchSingleton, true);
                o.AddInventoryInteraction(StayCallInteraction.FetchSingleton);
                o.AddInteraction(NannyCallInteraction.Singleton, true);
                o.AddInventoryInteraction(NannyCallInteraction.Singleton);
            }
        }

        // ---------------- lista estilo NRaas ----------------

        private class Row
        {
            public string Folder;        // != null: entra numa pasta
            public FinanceAction Action; // != null: executa
        }

        private static bool StartsWith(string[] path, string[] prefix)
        {
            if (path.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++) if (path[i] != prefix[i]) return false;
            return true;
        }

        private static bool Usable(FinanceAction a, Sim s)
        {
            if (!Store.Settings.Enabled && !a.EvenIfDisabled) return false;
            try { return a.Visible == null || a.Visible(s); } catch { return false; }
        }

        private static string Safe(FinanceAction.NameFunc f, Sim s, string fallback)
        {
            if (f == null) return fallback;
            try { return f(s); } catch { return fallback; }
        }

        /// <summary>
        /// Janela de lista (ObjectPickerDialog do jogo, a mesma base dos menus do NRaas): coluna Nome e coluna Valor.
        /// Escolher uma pasta abre a lista dela; escolher uma opcao executa e mostra a lista de novo com o valor atualizado.
        /// "Voltar" (ou fechar) sobe um nivel; na raiz, sai.
        /// </summary>
        public static void OpenList(Sim s, string[] folder)
        {
            if (sActions == null) sActions = Build();
            while (true)
            {
                List<Row> rows = new List<Row>();
                List<string> seen = new List<string>();
                foreach (FinanceAction a in sActions)
                {
                    if (!StartsWith(a.Path, folder) || !Usable(a, s)) continue;
                    if (a.Path.Length == folder.Length)
                    {
                        Row r = new Row(); r.Action = a; rows.Add(r);
                    }
                    else
                    {
                        string f = a.Path[folder.Length];
                        if (seen.Contains(f)) continue;
                        seen.Add(f);
                        Row r = new Row(); r.Folder = f; rows.Add(r);
                    }
                }
                if (rows.Count == 0) return;

                List<ObjectPicker.RowInfo> infos = new List<ObjectPicker.RowInfo>();
                foreach (Row r in rows)
                {
                    List<ObjectPicker.ColumnInfo> cols = new List<ObjectPicker.ColumnInfo>();
                    if (r.Folder != null)
                    {
                        cols.Add(new ObjectPicker.TextColumn(r.Folder + "  >"));
                        cols.Add(new ObjectPicker.TextColumn(FolderValue(s, folder, r.Folder)));
                    }
                    else
                    {
                        cols.Add(new ObjectPicker.TextColumn(Safe(r.Action.Name, s, r.Action.Label)));
                        cols.Add(new ObjectPicker.TextColumn(Safe(r.Action.Value, s, "")));
                    }
                    infos.Add(new ObjectPicker.RowInfo(r, cols));
                }
                List<ObjectPicker.TabInfo> tabs = new List<ObjectPicker.TabInfo>();
                tabs.Add(new ObjectPicker.TabInfo("shop_all_r2", R, infos));
                List<ObjectPicker.HeaderInfo> headers = new List<ObjectPicker.HeaderInfo>();
                headers.Add(new ObjectPicker.HeaderInfo("Ui/Caption/ObjectPicker:Name", "", 300));
                headers.Add(new ObjectPicker.HeaderInfo("Ui/Caption/ObjectPicker:Value", "", 200));

                string title = folder.Length == 0 ? R + " - " + s.SimDescription.FirstName : R + " > " + string.Join(" > ", folder);
                List<ObjectPicker.RowInfo> pick = ObjectPickerDialog.Show(true, ModalDialog.PauseMode.PauseSimulator, title, "OK",
                    folder.Length == 0 ? "Fechar" : "Voltar", tabs, headers, 1, false);
                if (pick == null || pick.Count == 0) return;
                Row chosen = pick[0].Item as Row;
                if (chosen == null) return;

                if (chosen.Folder != null)
                {
                    string[] sub = new string[folder.Length + 1];
                    Array.Copy(folder, sub, folder.Length);
                    sub[folder.Length] = chosen.Folder;
                    OpenList(s, sub);
                }
                else
                {
                    try { chosen.Action.Run(s); }
                    catch (Exception ex) { Ui.Notify(Tr.F("Economia: erro em '{0}': {1}", chosen.Action.Label, ex.Message)); }
                }
            }
        }

        private static string FolderValue(Sim s, string[] parent, string folder)
        {
            try
            {
                if (parent.Length != 0) return "";
                switch (folder)
                {
                    case "Contas": return Bank.Money(Bills.OpenTotal(s.Household)) + " em aberto";
                    case "BankruptSim":
                        int d = Loans.Debt(s.SimDescription);
                        return d > 0 ? "dívida " + Bank.Money(d) : "";
                    case "Cofre do governo": return Bank.Money(Store.Data.VaultBalance);
                }
            }
            catch { }
            return "";
        }

        public static void Inject()
        {
            sDone.Clear();
            foreach (Mailbox m in Sims3.Gameplay.Queries.GetObjects<Mailbox>()) AddTo(m);
            foreach (Computer c in Sims3.Gameplay.Queries.GetObjects<Computer>()) AddTo(c);
            foreach (Phone p in Sims3.Gameplay.Queries.GetObjects<Phone>()) AddTo(p);
            foreach (Sims3.Gameplay.Objects.RabbitHoles.CityHall c in Sims3.Gameplay.Queries.GetObjects<Sims3.Gameplay.Objects.RabbitHoles.CityHall>())
            {
                try
                {
                    c.AddInteraction(CourtInteraction.Singleton, true);
                    c.AddInteraction(AppealInteraction.Lower, true);
                    c.AddInteraction(AppealInteraction.Raise, true);
                    c.AddInteraction(CustodyInteraction.Singleton, true);
                }
                catch (Exception ex) { Log.Write("Prefeitura: " + ex.Message); }
            }
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                AddTo(s);
                if (s.Inventory == null) continue;
                foreach (Phone p in s.Inventory.FindAll<Phone>(false)) AddTo(p);
            }

            RemoveListeners();
            sListeners.Add(EventTracker.AddListener(EventTypeId.kBoughtObject, OnObjectEvent));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kInventoryObjectAdded, OnObjectEvent));
            sListeners.Add(EventTracker.AddListener(EventTypeId.kSimInstantiated, OnObjectEvent));
        }

        private static ListenerAction OnObjectEvent(Event e)
        {
            try { AddTo(e.TargetObject as GameObject); }
            catch (Exception ex) { Log.Write("OnObjectEvent: " + ex.Message); }
            return ListenerAction.Keep;
        }

        public static void RemoveListeners()
        {
            foreach (EventListener l in sListeners)
            {
                try { EventTracker.RemoveListener(l); } catch { }
            }
            sListeners.Clear();
        }

        public static void Shutdown()
        {
            RemoveListeners();
            sDone.Clear();
        }
    }
}
