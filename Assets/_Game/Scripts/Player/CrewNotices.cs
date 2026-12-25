using System;
using Unity.Netcode;

namespace Submarine.Player
{
    /// <summary>Avisos con nombre para todos los conectados. Quien entra después no recibe los antiguos.</summary>
    public sealed class CrewNotices : NetworkBehaviour
    {
        public event Action<CrewNotice> Received;

        /// <summary>Solo en el anfitrión. A todos, incluido él.</summary>
        public void Announce(CrewNotice notice) => AnnounceRpc(notice);

        /// <summary>Solo en este equipo.</summary>
        public void ShowHere(CrewNotice notice) => Received?.Invoke(notice);

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void AnnounceRpc(CrewNotice notice) => ShowHere(notice);
    }
}
