using System;
using Submarine.Piloting;
using Unity.Netcode;

namespace Submarine.Player
{
    /// <summary>Quién lleva una herramienta y si la está usando.</summary>
    public struct ToolState : INetworkSerializeByMemcpy, IEquatable<ToolState>
    {
        public static readonly ToolState Free = new ToolState { HolderId = Seat.Nobody };

        /// <summary><see cref="Seat.Nobody"/> si está en su hueco.</summary>
        public ulong HolderId;

        /// <summary>Una reparación avanza ahora mismo con ella.</summary>
        public bool IsUsing;

        // Todos los campos: Netcode no envía un cambio si el valor nuevo es igual.
        public bool Equals(ToolState other) => HolderId == other.HolderId && IsUsing == other.IsUsing;
    }
}
