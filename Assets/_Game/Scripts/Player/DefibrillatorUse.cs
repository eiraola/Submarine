using Submarine.Piloting;
using Unity.Netcode;

namespace Submarine.Player
{
    /// <summary>Quién usa el desfibrilador, con qué cuerpo y desde cuándo.</summary>
    public struct DefibrillatorUse : INetworkSerializeByMemcpy
    {
        public static readonly DefibrillatorUse Free = new DefibrillatorUse { UserId = Seat.Nobody };

        /// <summary><see cref="Seat.Nobody"/> si está libre. Lo demás solo vale si no lo está.</summary>
        public ulong UserId;
        public ushort BodyId;

        /// <summary>Reloj de red.</summary>
        public double StartTime;
    }
}
