using Unity.Netcode;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Un asiento de la cabina: quién lo ocupa. Lo reparte el anfitrión.</summary>
    public sealed class Seat : NetworkBehaviour
    {
        /// <summary>Valor de <see cref="OccupantId"/> con el asiento libre. El 0 es el anfitrión.</summary>
        public const ulong Nobody = ulong.MaxValue;

        [SerializeField] Vessel vessel;
        [SerializeField] Transform place;
        [SerializeField] Transform exit;

        readonly NetworkVariable<ulong> occupantId = new NetworkVariable<ulong>(Nobody);

        public ulong OccupantId => occupantId.Value;

        /// <summary>En la copia de la cabina.</summary>
        public Vector3 Position { get; private set; }

        /// <summary>En la copia de la cabina.</summary>
        public Vector3 ExitPosition { get; private set; }

        void Awake()
        {
            Position = vessel.ToCabin(place.position);
            ExitPosition = vessel.ToCabin(exit.position);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.OnConnectionEvent += OnConnectionEvent;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.OnConnectionEvent -= OnConnectionEvent;
            }
        }

        void OnConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            if (data.EventType == ConnectionEvent.ClientDisconnected)
            {
                Release(data.ClientId);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRpc(RpcParams rpcParams = default)
        {
            // Una persona, un asiento.
            var clientId = rpcParams.Receive.SenderClientId;
            if (OccupantId != Nobody
                || vessel.FindSeat(clientId) != null
                || !NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                || client.PlayerObject == null)
            {
                return;
            }

            // El asiento está en la copia de la cabina: cerca de él, seguro que va a bordo.
            var distance = Vector3.Distance(client.PlayerObject.transform.position, Position);
            if (distance <= vessel.Settings.InteractRange + vessel.Settings.LatencyMargin)
            {
                occupantId.Value = clientId;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void LeaveRpc(RpcParams rpcParams = default) => Release(rpcParams.Receive.SenderClientId);

        /// <summary>Solo en el anfitrión. Lo deja libre si lo ocupa este jugador.</summary>
        public void Release(ulong clientId)
        {
            if (OccupantId == clientId)
            {
                Clear();
            }
        }

        /// <summary>Solo en el anfitrión.</summary>
        public void Clear() => occupantId.Value = Nobody;
    }
}
