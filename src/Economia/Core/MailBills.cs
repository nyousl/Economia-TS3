using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Economia.Core
{
    /// <summary>
    /// Contas do mod no correio, como no jogo normal: quando as contas sao emitidas, o mod cria o papel de conta do proprio
    /// jogo (Sims3.Gameplay.Core.Bill) com o total e o coloca no correio como "invisivel" (Mailbox.AddMail(bill, false),
    /// igual a Mailbox.CreateRegularBillForHousehold). O carteiro entrega; pagar no correio usa a interacao e a animacao do
    /// jogo; no 2o dia o jogo avisa e no 3o dia o proprio Bill chama o Repoman (DelinquentFunds + MakeServiceRequest).
    /// A cada hora este modulo confere o papel: sumiu antes de 3 dias = pago no correio; depois = foi para o Repoman.
    /// Pagou pelo menu/janela do mod: o valor do papel diminui ou ele some.
    /// </summary>
    public static class MailBills
    {
        public static bool On { get { return !Store.Settings.MailBillsOff; } }

        /// <summary>Cria o papel de conta com as contas recem-emitidas (so na familia jogada, que tem carteiro).</summary>
        public static void Deliver(Household h, List<BillRecord> fresh)
        {
            if (!On || fresh.Count == 0 || h != Household.ActiveHousehold || h.LotHome == null) return;
            try
            {
                Mailbox mb = Mailbox.GetMailboxOnLot(h.LotHome);
                if (mb == null) return;
                int sum = 0;
                foreach (BillRecord b in fresh) sum += b.Total;
                if (sum <= 0) return;
                Bill bill = GlobalFunctions.CreateObjectOutOfWorld("Bill") as Bill;
                if (bill == null) return;
                bill.Amount = (uint)sum;
                if (!mb.AddMail(bill, false)) { bill.Destroy(); return; }
                bill.OriginatingHousehold = h;
                foreach (BillRecord b in fresh) b.MailBillId = bill.ObjectId.Value;
            }
            catch (Exception ex) { Log.Write("MailBills.Deliver: " + ex.Message); }
        }

        private static Bill Find(ulong id)
        {
            try
            {
                Bill b = GameObject.GetObject<Bill>(new ObjectGuid(id));
                return b == null || b.HasBeenDestroyed ? null : b;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Confere os papeis de conta da familia jogada (a cada hora e depois de pagamentos pelo mod).</summary>
        public static void Sync(Household h)
        {
            if (h == null || h != Household.ActiveHousehold) return;
            Dictionary<ulong, List<BillRecord>> byBill = new Dictionary<ulong, List<BillRecord>>();
            foreach (BillRecord b in Store.Data.Bills)
            {
                if (b.MailBillId == 0 || b.HouseholdId != h.HouseholdId) continue;
                List<BillRecord> l;
                if (!byBill.TryGetValue(b.MailBillId, out l)) { l = new List<BillRecord>(); byBill[b.MailBillId] = l; }
                l.Add(b);
            }
            int today = Bank.Today;
            foreach (KeyValuePair<ulong, List<BillRecord>> kv in byBill)
            {
                try
                {
                    List<BillRecord> open = new List<BillRecord>();
                    foreach (BillRecord b in kv.Value) if (!b.Paid) open.Add(b);
                    Bill paper = Find(kv.Key);
                    if (paper != null)
                    {
                        int total = 0;
                        foreach (BillRecord b in open) if (!BillsApi.Paused(b.Kind)) total += b.Total;   // com outro mod no controle, tiro o papel
                        if (total <= 0) { paper.DestroyBill(false); foreach (BillRecord b in kv.Value) b.MailBillId = 0; }
                        else if (paper.Amount != (uint)total) paper.Amount = (uint)total;
                        continue;
                    }
                    foreach (BillRecord b in kv.Value) b.MailBillId = 0;
                    if (open.Count == 0) continue;
                    Resolve(h, open, today);
                }
                catch (Exception ex) { Log.Write("MailBills.Sync: " + ex.Message); }
            }
        }

        /// <summary>O papel sumiu: pago no correio (antes de 3 dias) ou levado ao Repoman pelo jogo (3o dia sem pagar).</summary>
        private static void Resolve(Household h, List<BillRecord> open, int today)
        {
            int total = 0, oldest = today;
            string kinds = "";
            foreach (BillRecord b in open)
            {
                total += b.Total;
                oldest = Math.Min(oldest, b.IssuedDay);
                kinds += (kinds.Length > 0 ? ", " : "") + b.Kind;
            }
            bool repo = today - oldest >= 3 && h.DelinquentFunds > 0;
            foreach (BillRecord b in open)
            {
                b.Paid = true;
                b.PaidDay = today;
                if (repo) b.ToRepo = true;
                else if (b.ToVault) Store.Data.VaultBalance += b.Total;
            }
            if (repo)
            {
                Bank.AddTxn(h.HouseholdId, 0, "Dívida ativa", 0, "Contas " + kinds + " (" + Bank.Money(total) + ") entregues ao Repoman");
                Moods.GiveAll(h, Mood.Repo);
                Ui.Notify(Tr.F("As contas não foram pagas no correio ({0}, {1}). O Repoman vem cobrar ou levar objetos da casa.", kinds, Bank.Money(total)), Note.Bills);
            }
            else
            {
                Bank.TakeFromGameSpend(h, total);
                Bank.AddTxn(h.HouseholdId, 0, "Contas pagas no correio", -total, Tr.F("{0} conta(s)", kinds.Split(',').Length));
                Ui.Notify(Tr.F("Contas pagas no correio: {0} ({1}).", kinds, Bank.Money(total)), Note.Bills);
            }
        }
    }
}
