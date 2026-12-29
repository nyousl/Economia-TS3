using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Controllers;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Economia.Core;

namespace Economia
{
    /// <summary>Ajudas para interacoes do mod com outro Sim.</summary>
    public static class Social
    {
        /// <summary>
        /// O painel de relacionamentos abre o menu de um Sim com GameObjectHit(Object) sem objeto (mId = 0:
        /// RelationshipsPanel -> SimDescription.OnPickFromPanel). Um clique no Sim no mundo traz o id do Sim.
        /// Usado para tirar do painel as interacoes do mod com outro Sim (elas sao feitas pessoalmente).
        /// </summary>
        public static bool FromPanel(ref InteractionInstanceParameters p)
        {
            if (!(p.Target is Sim)) return false;
            GameObjectHit hit = p.Hit;
            return hit.mType == GameObjectHitType.Object && hit.mId == ObjectGuid.InvalidObjectGuid.Value;
        }

        /// <summary>
        /// O Sim pega o telefone clicado (ou o celular do inventario) e liga para "who" (a ligacao "Conversar" do proprio jogo, a mesma do painel de
        /// relacionamentos). Quando a ligacao termina, roda "after". Sem celular no inventario, roda "after" na hora.
        /// Se o jogador cancelar a ligacao antes de ela comecar, nada acontece.
        /// </summary>
        public static void CallThen(Sim s, IPhone clicked, SimDescription who, Allowances.Step after)
        {
            IPhone phone = clicked;
            if (phone == null) { try { phone = s.Inventory.Find<IPhone>(); } catch (Exception) { } }
            if (phone == null || who == null) { after(); return; }
            try
            {
                InteractionDefinition def = phone.GetCallChatFromRelationPanelDefinition(who);
                InteractionInstance inst = def.CreateInstance(phone, s, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
                if (inst == null || !s.InteractionQueue.Add(inst)) { after(); return; }
                Watch(s, inst, after, false, 0);
            }
            catch (Exception ex)
            {
                Log.Write("Ligação: " + ex.Message);
                after();
            }
        }

        // A cada 2 minutos do jogo: espera a ligacao comecar (Phone.Call na fila) e depois terminar.
        private static void Watch(Sim s, InteractionInstance start, Allowances.Step after, bool calling, int tries)
        {
            AlarmManager.Global.AddAlarm(2f, TimeUnit.Minutes, delegate
            {
                try
                {
                    if (s == null || s.HasBeenDestroyed || s.InteractionQueue == null) return;
                    bool inCall = s.InteractionQueue.HasInteractionOfType(typeof(Phone.Call));
                    if (calling)
                    {
                        if (inCall) Watch(s, start, after, true, 0);
                        else after();
                        return;
                    }
                    if (inCall) { Watch(s, start, after, true, 0); return; }
                    bool waiting = s.InteractionQueue.HasInteractionOfType(start.InteractionDefinition);
                    if (waiting && tries < 120) { Watch(s, start, after, false, tries + 1); return; }
                    // a ligacao nao comecou e o pedido saiu da fila: o jogador cancelou (ou nao deu para ligar)
                }
                catch (Exception ex) { Log.Write("Ligação: " + ex.Message); }
            }, "Economia ligação", AlarmType.NeverPersisted, null);
        }
    }
}
