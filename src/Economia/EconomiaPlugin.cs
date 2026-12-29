using System;
using Economia.Core;
using MonoPatcherLib;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia
{
    /// <summary>
    /// Inicializacao do mod. Duas vias de entrada levam a Bootstrap.Start (idempotente):
    ///   1) [Plugin] do Mono Patcher (Activator.CreateInstance na inicializacao do Mono Patcher);
    ///   2) EconomiaStartup: classe [Tunable] que o proprio jogo toca ao ler o XML de tuning (padrao NRaas).
    /// Nenhum metodo do jogo e substituido (nao ha [ReplaceMethod]); tudo e feito por eventos publicos.
    /// </summary>
    [Plugin]
    public class EconomiaPlugin
    {
        public const string Versao = "1.49.5";

        public EconomiaPlugin()
        {
            Bootstrap.Start("Mono Patcher");
        }
    }

    public static class Bootstrap
    {
        private static bool sStarted;
        private static bool sCommandsRegistered;
        private static string sVia = "?";

        public static void Start(string via)
        {
            if (sStarted) return;
            sStarted = true;
            sVia = via;
            try
            {
                World.OnStartupAppEventHandler += OnStartup;
                World.OnWorldLoadFinishedEventHandler += OnWorldLoaded;
                World.OnWorldQuitEventHandler += OnWorldQuit;
                RegisterCommands();
            }
            catch (Exception ex)
            {
                Log.Write("Bootstrap.Start: " + ex);
            }
        }

        private static void OnStartup(object sender, EventArgs e)
        {
            RegisterCommands();
        }

        private static void RegisterCommands()
        {
            if (sCommandsRegistered) return;
            try
            {
                if (!CommandSystem.Exists()) return;
                CommandSystem.RegisterCommand("economia", "Economia: mostra a versao e os saldos da família ativa", Cmd_Status);
                sCommandsRegistered = true;
            }
            catch (Exception ex)
            {
                Log.Write("RegisterCommands: " + ex.Message);
            }
        }

        private static void OnWorldLoaded(object sender, EventArgs e)
        {
            string problems = "";
            try { PausedDialog.Reset(); } catch (Exception ex) { Log.Write("Pausa: " + ex.Message); }
            try { RegisterCommands(); } catch (Exception ex) { problems += Tr.F("\nComandos: {0}", ex.Message); }
            try { Bank.Attach(); } catch (Exception ex) { problems += Tr.F("\nBanco: {0}", ex.Message); }
            try { Menu.Inject(); } catch (Exception ex) { problems += Tr.F("\nMenus: {0}", ex.Message); }
            try { Scheduler.Start(); } catch (Exception ex) { problems += Tr.F("\nRelógio: {0}", ex.Message); }
            Curfew.Apply();
            ServicePrices.Sync();
            ChildStay.Start();
            try { HudMoney.Start(); } catch (Exception ex) { problems += Tr.F("\nTela: {0}", ex.Message); }
            try { GameBills.Sync(); } catch (Exception ex) { problems += Tr.F("\nContas do jogo: {0}", ex.Message); }
            try { Transport.Attach(); } catch (Exception ex) { problems += Tr.F("\nTransporte: {0}", ex.Message); }
            try { Chores.Attach();
                Moods.Attach(); } catch (Exception ex) { problems += Tr.F("\nTarefas: {0}", ex.Message); }
            try
            {
                foreach (Sims3.Gameplay.CAS.Household h in Bank.TrackedHouseholds()) Bank.Normalize(h);
            }
            catch (Exception ex) { problems += Tr.F("\nSaldos: {0}", ex.Message); }

            if (problems.Length > 0)
            {
                Ui.ShowLater(Tr.F("BankruptSim {0}", EconomiaPlugin.Versao), Tr.F("O mod carregou com problemas:{0}", problems), 5f);
            }
            else
            {
                AlarmManager.Global.AddAlarm(5f, TimeUnit.Seconds, delegate
                {
                    Ui.Notify(Tr.F("BankruptSim {0} ativa. Clique na caixa de correio, computador, celular ou no próprio Sim: BankruptSim.", EconomiaPlugin.Versao));
                }, "Economia aviso", AlarmType.NeverPersisted, null);
            }
        }

        private static void OnWorldQuit(object sender, EventArgs e)
        {
            try { Scheduler.Stop(); } catch { }
            try { GameBills.Restore(); } catch { }
            try { ServicePrices.Restore(); } catch { }
            try { HudMoney.Stop(); } catch { }
            try { Chores.Detach(); } catch { }
            try { Transport.Detach(); } catch { }
            try { Menu.Shutdown(); } catch { }
            try { Bank.Detach(); } catch { }
            Store.Reset();
        }

        private static int Cmd_Status(object[] parameters)
        {
            try
            {
                Sims3.Gameplay.CAS.Household h = Sims3.Gameplay.CAS.Household.ActiveHousehold;
                string text = Tr.F("BankruptSim {0} (via {1}, Mono Patcher {2})", EconomiaPlugin.Versao, sVia, MonoPatcher.Version);
                if (h != null) text += Tr.F("\n\n{0}", Statement.Balances(h));
                string shown = text;
                Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate { Ui.Show(Tr.T("BankruptSim"), shown); }));   // console: so via tarefa do simulador
            }
            catch (Exception ex)
            {
                Ui.Notify(Tr.F("economia: {0}", ex.Message));
            }
            return 1;
        }
    }
}
