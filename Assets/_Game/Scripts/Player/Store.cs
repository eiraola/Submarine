using System;
using Submarine.Loot;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// La tienda del muelle: dinero común, venta de las ruedas del baúl y mejora de velocidad. Decide el anfitrión,
    /// que resuelve cada petición entera en una llamada: dos a la vez no se mezclan.
    /// </summary>
    public sealed class Store : NetworkBehaviour
    {
        [SerializeField] Crew crew;
        [SerializeField] LootSettings settings;

        [Tooltip("Punto del mostrador al que se apunta.")]
        [SerializeField] Transform counter;

        readonly NetworkVariable<int> money = new NetworkVariable<int>();

        public int Money => money.Value;
        public Vector3 Position => counter.position;

        /// <summary>Solo en el anfitrión, tras vender o comprar.</summary>
        public event Action Traded;

        /// <summary>Solo para quien lo pidió. Toda petición recibe respuesta.</summary>
        public event Action<StoreAnswer> Answered;

        /// <summary>Solo en el anfitrión.</summary>
        public void SetMoney(int amount) => money.Value = amount;

        /// <summary>Vende todas las ruedas del baúl.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SellRpc(RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            Answer(clientId, Sell(clientId));
        }

        /// <param name="level">El que vio el jugador: así dos compras a la vez no se cobran dos veces.</param>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BuySpeedRpc(int level, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            Answer(clientId, BuySpeed(clientId, level));
        }

        StoreAnswer Sell(ulong clientId)
        {
            if (!TryFindCustomer(clientId, out var customer))
            {
                return StoreAnswer.Closed;
            }

            var cogs = crew.Trunk.Cogs;
            if (cogs == 0)
            {
                return StoreAnswer.TrunkEmpty;
            }

            var amount = cogs * settings.Items[LootSettings.Cog].Value;
            crew.Trunk.SetCogs(0);
            money.Value += amount;
            FinishTrade(new CrewNotice
            {
                Kind = CrewNoticeKind.Sold,
                PlayerName = customer.PlayerName,
                Cogs = cogs,
                Amount = amount
            });
            return StoreAnswer.Done;
        }

        StoreAnswer BuySpeed(ulong clientId, int level)
        {
            if (!TryFindCustomer(clientId, out var customer))
            {
                return StoreAnswer.Closed;
            }

            var vessel = crew.Vessel;
            if (level <= vessel.SpeedLevel)
            {
                return StoreAnswer.AlreadyBought;
            }

            // La interfaz ya impide estos casos: solo llegan desde un cliente manipulado.
            var levels = vessel.Settings.SpeedLevels;
            if (level != vessel.SpeedLevel + 1 || level > levels.Count || money.Value < levels[level - 1].Price)
            {
                return StoreAnswer.Closed;
            }

            var price = levels[level - 1].Price;
            money.Value -= price;
            vessel.SetSpeedLevel(level);
            FinishTrade(new CrewNotice
            {
                Kind = CrewNoticeKind.Bought,
                PlayerName = customer.PlayerName,
                Amount = price,
                SpeedLevel = level
            });
            return StoreAnswer.Done;
        }

        // Quien va a bordo está en la copia de la cabina, muy lejos del mostrador: nunca llega.
        bool TryFindCustomer(ulong clientId, out PlayerAvatar customer)
        {
            customer = crew.FindAvatar(clientId);
            return customer != null
                && customer.IsAlive
                && !crew.Dive.IsDiveActive
                && customer.Inventory.IsWithinReach(Position);
        }

        void FinishTrade(CrewNotice notice)
        {
            crew.Notices.Announce(notice);
            Traded?.Invoke();
        }

        void Answer(ulong clientId, StoreAnswer answer)
        {
            AnswerRpc(answer, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void AnswerRpc(StoreAnswer answer, RpcParams rpcParams) => Answered?.Invoke(answer);
    }
}
