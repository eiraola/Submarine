using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Online
{
    /// <summary>En el anfitrión, decide quién entra y recuerda el nombre de cada conexión.</summary>
    public sealed class ConnectionGate : MonoBehaviour
    {
        [SerializeField] NetworkManager networkManager;
        [SerializeField] OnlineSettings settings;

        readonly Dictionary<ulong, string> names = new Dictionary<ulong, string>();

        public bool TryGetName(ulong clientId, out string playerName) => names.TryGetValue(clientId, out playerName);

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

            if (networkManager.ConnectedClientsIds.Count >= settings.MaxPlayers)
            {
                response.Approved = false;
                response.Reason = OnlineErrorMapper.FullReason;
                return;
            }

            if (!PlayerName.TryReadPayload(request.Payload, out var playerName))
            {
                response.Approved = false;
                return;
            }

            names[request.ClientNetworkId] = playerName;
            response.Approved = true;
        }

        void OnServerStopped(bool wasHost) => names.Clear();
    }
}
