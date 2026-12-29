using System;
using Submarine.Loot;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// La tienda del muelle: dinero común, venta de las ruedas del baúl y todas las compras, también las del traje. Decide el anfitrión,
    /// que resuelve cada petición entera en una llamada: dos a la vez no se mezclan.
    /// </summary>
    public sealed class Store : NetworkBehaviour
    {
        [SerializeField] Crew crew;
        [SerializeField] LootSettings settings;
        [SerializeField] DiverSettings diver;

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

        // Qué se vende

        /// <summary>Falso para un valor que no existe, que solo llega desde un cliente manipulado.</summary>
        public static bool IsOnSale(Upgrade upgrade) => upgrade <= Upgrade.HarpoonSpeed;

        /// <summary>El nivel actual, desde 1. En una estación, 1 si está comprada y 0 si no.</summary>
        /// <param name="customer">De quién es el traje.</param>
        public int LevelOf(Upgrade upgrade, PlayerAvatar customer)
        {
            switch (upgrade)
            {
                case Upgrade.Depth: return crew.Vessel.DepthLevel;
                case Upgrade.Speed: return crew.Vessel.SpeedLevel;
                case Upgrade.SuitStation:
                case Upgrade.Kitchen:
                case Upgrade.Periscope: return crew.Vessel.HasStation(StationOf(upgrade)) ? 1 : 0;
                default: return customer.Suit.Levels.LevelOf(upgrade);
            }
        }

        /// <summary>Lo que cuesta pasar a este nivel desde el anterior. Null si no existe.</summary>
        public int? PriceOf(Upgrade upgrade, int level)
        {
            var vessel = crew.Vessel.Settings;
            switch (upgrade)
            {
                case Upgrade.Depth: return level <= vessel.DepthLevels.Count ? vessel.DepthLevels[level - 1].Price : null;
                case Upgrade.Speed: return level <= vessel.SpeedLevels.Count ? vessel.SpeedLevels[level - 1].Price : null;
                case Upgrade.SuitStation:
                case Upgrade.Kitchen:
                case Upgrade.Periscope: return level == 1 ? vessel.StationPrices[(int)StationOf(upgrade)] : null;
                default: return level <= SuitLevels.MaxLevel ? diver.SuitPrices[level - 2] : null;
            }
        }

        void Apply(Upgrade upgrade, int level, PlayerAvatar customer)
        {
            switch (upgrade)
            {
                case Upgrade.Depth:
                    crew.Vessel.SetDepthLevel(level);
                    break;
                case Upgrade.Speed:
                    crew.Vessel.SetSpeedLevel(level);
                    break;
                case Upgrade.SuitStation:
                case Upgrade.Kitchen:
                case Upgrade.Periscope:
                    crew.Vessel.AddStation(StationOf(upgrade));
                    break;
                default:
                    customer.Suit.Set(upgrade, level);
                    break;
            }
        }

        static Station StationOf(Upgrade upgrade) => (Station)(upgrade - Upgrade.SuitStation);

        // Peticiones

        /// <summary>Vende todas las ruedas del baúl.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SellRpc(RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            Answer(clientId, Sell(clientId));
        }

        /// <param name="level">El que vio el jugador: así dos compras a la vez no se cobran dos veces.</param>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BuyRpc(Upgrade upgrade, int level, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            Answer(clientId, Buy(clientId, upgrade, level));
        }

        StoreAnswer Sell(ulong clientId)
        {
            if (!TryFindCustomer(clientId, isForSuit: false, out var customer))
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

        StoreAnswer Buy(ulong clientId, Upgrade upgrade, int level)
        {
            if (!IsOnSale(upgrade) || !TryFindCustomer(clientId, SuitLevels.IsLine(upgrade), out var customer))
            {
                return StoreAnswer.Closed;
            }

            var current = LevelOf(upgrade, customer);
            if (level <= current)
            {
                return StoreAnswer.AlreadyBought;
            }

            // Igual: la interfaz solo ofrece el siguiente.
            if (level != current + 1 || !(PriceOf(upgrade, level) is int price))
            {
                return StoreAnswer.Closed;
            }

            if (money.Value < price)
            {
                return StoreAnswer.NoMoney;
            }

            money.Value -= price;
            Apply(upgrade, level, customer);
            FinishTrade(new CrewNotice
            {
                Kind = CrewNoticeKind.Bought,
                PlayerName = customer.PlayerName,
                Amount = price,
                Upgrade = upgrade,
                Level = level
            });
            return StoreAnswer.Done;
        }

        // La copia de la cabina está muy lejos del muelle: desde a bordo no se llega al mostrador, ni desde el muelle a los trajes.
        bool TryFindCustomer(ulong clientId, bool isForSuit, out PlayerAvatar customer)
        {
            customer = crew.FindAvatar(clientId);
            return customer != null
                && customer.IsAlive
                && !crew.Dive.IsDiveActive
                && (!isForSuit || crew.Vessel.HasStation(Station.Suits))
                && customer.Inventory.IsWithinReach(isForSuit ? crew.Vessel.PointOf(Station.Suits) : Position);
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
