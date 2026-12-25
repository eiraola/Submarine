using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Online
{
    /// <summary>En el anfitrión, decide quién entra y recuerda la identidad de cada conexión.</summary>
    public sealed class ConnectionGate : MonoBehaviour
    {
        [SerializeField] NetworkManager networkManager;
        [SerializeField] OnlineSettings settings;

        readonly Dictionary<ulong, PlayerIdentity> players = new Dictionary<ulong, PlayerIdentity>();

        public bool TryGetPlayer(ulong clientId, out PlayerIdentity player) => players.TryGetValue(clientId, out player);

        void OnEnable()
        {
            networkManager.ConnectionApprovalCallback = Approve;
            networkManager.OnServerStopped += OnServerStopped;
        }

        void OnDisable()
        {
            if (networkManager == null)
            {
                return;
            }

            networkManager.ConnectionApprovalCallback = null;
            networkManager.OnServerStopped -= OnServerStopped;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;

            if (!PlayerIdentity.TryReadPayload(request.Payload, out var player))
            {
                response.Approved = false;
                return;
            }

            // Antes que la sala llena: quien vuelve tras un corte aún ocupa su plaza.
            if (IsConnected(player.Id))
            {
                response.Approved = false;
                response.Reason = OnlineErrorMapper.AlreadyConnectedReason;
                return;
            }

            if (networkManager.ConnectedClientsIds.Count >= settings.MaxPlayers)
            {
                response.Approved = false;
                response.Reason = OnlineErrorMapper.FullReason;
                return;
            }

            players[request.ClientNetworkId] = player;
            response.Approved = true;
        }

        // No basta con buscar en todas las identidades: también están las de quienes se fueron.
        bool IsConnected(string playerId)
        {
            foreach (var clientId in networkManager.ConnectedClientsIds)
            {
                if (players.TryGetValue(clientId, out var player) && player.Id == playerId)
                {
                    return true;
                }
            }

            return false;
        }

        void OnServerStopped(bool wasHost) => players.Clear();
    }
}
