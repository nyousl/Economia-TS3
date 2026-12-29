using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Ações de teste na caixa de correio (pasta "DEBUG Economia", só com testingcheatsenabled true) para
    /// testar contas, Repoman, pensão e prisão sem esperar dias. Não chamo nada daqui pelo console, porque derruba o jogo.
    /// Deixei os textos só em português de propósito (não entram no STBL).
    /// </summary>
    public static class DebugCheats
    {
        /// <summary>Roda uma acao de teste (chamada pelo menu DEBUG da caixa de correio, dentro de uma interacao).</summary>
        public static void Do(string cmd)
        {
            Household h = Household.ActiveHousehold;
            if (h == null) return;
            int today = Bank.Today;
            string msg;
            try
            {
                switch (cmd)
                {
                    case "contas":
                        if (BillsApi.Taken) { msg = "As contas estão com outro mod: " + BillsApi.Owner; break; }
                        Bills.IssueAll(h, today);
                        msg = "Contas da semana emitidas agora.";
                        break;
                    case "repoman":
                        msg = Repoman(h, today);
                        break;
                    case "pensao":
                        msg = ChildSupport.DebugDueNow(h, today) + " pensão(ões) vencida(s) agora.";
                        break;
                    case "prisao":
                    case "delegacia":
                        int n = ChildSupport.DebugArrestNow(h, cmd == "delegacia");
                        msg = n + (cmd == "delegacia"
                            ? " pensão(ões) em atraso. Em 1 minuto do jogo o Sim vai sozinho à delegacia."
                            : " pensão(ões) em atraso. Em 1 minuto do jogo a polícia vai buscar o Sim (no lote onde ele está, ou dentro do prédio).");
                        if (n > 0)
                            AlarmManager.Global.AddAlarm(1f, TimeUnit.Minutes, delegate { try { ChildSupport.Hourly(); } catch (Exception ex) { Log.Write("teste prisão: " + ex.Message); } },
                                "Economia: teste prisão", AlarmType.NeverPersisted, null);
                        break;
                    default:
                        msg = "ação de teste desconhecida: " + cmd;
                        break;
                }
            }
            catch (Exception ex) { msg = "Erro: " + ex.Message; }
            try { Ui.Notify("BankruptSim (teste): " + msg); } catch (Exception) { }
        }

        private static string Repoman(Household h, int today)
        {
            int late = Math.Max(1, Store.Settings.RepoAfterLateDays);
            List<ulong> papers = new List<ulong>();
            int count = 0;
            foreach (BillRecord b in Bills.Open(h))
            {
                count++;
                b.DueDay = today - late;
                if (b.MailBillId == 0) continue;
                // papel do jogo no correio: faz o que o proprio Bill faz no 3o dia (divida + Repoman) e tira o papel
                b.IssuedDay = Math.Min(b.IssuedDay, today - 3);
                if (papers.Contains(b.MailBillId)) continue;
                papers.Add(b.MailBillId);
                Bill paper = GameObject.GetObject<Bill>(new ObjectGuid(b.MailBillId));
                if (paper == null) continue;
                h.DelinquentFunds += (int)paper.Amount;
                paper.DestroyBill(false);
            }
            if (count == 0) return "Não há contas em aberto. Use primeiro: DEBUG: contas chegam agora";
            if (papers.Count > 0 && h.LotHome != null && Sims3.Gameplay.Services.Repoman.Instance != null)
                Sims3.Gameplay.Services.Repoman.Instance.MakeServiceRequest(h.LotHome, true, ObjectGuid.InvalidObjectGuid);
            Bills.Late(h, today);
            return count + " conta(s) atrasada(s). O Repoman foi chamado.";
        }
    }
}
