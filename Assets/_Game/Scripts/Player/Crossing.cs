using System;
using Unity.Netcode;

namespace Submarine.Player
{
    /// <summary>En qué punto va un cruce entre fosas.</summary>
    public enum CrossingPhase : byte
    {
        None,

        /// <summary>La imagen se va fundiendo. Todavía es la fosa de antes.</summary>
        Leaving,

        /// <summary>Ya es la otra fosa. Se espera a que todos la tengan cargada.</summary>
        Arriving
    }

    /// <summary>El cruce en curso, o el último si no hay ninguno.</summary>
    public struct Crossing : INetworkSerializeByMemcpy, IEquatable<Crossing>
    {
        /// <summary>Cambia en cada cruce: un aviso de carga atrasado no vale para el siguiente.</summary>
        public byte Number;
        public CrossingPhase Phase;

        /// <summary>Por un portal, hacia el muelle. Si no, por una brecha.</summary>
        public bool IsPortal;

        public bool Equals(Crossing other) => Number == other.Number && Phase == other.Phase && IsPortal == other.IsPortal;
    }
}
