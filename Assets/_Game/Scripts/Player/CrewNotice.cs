using Unity.Collections;
using Unity.Netcode;

namespace Submarine.Player
{
    public enum CrewNoticeKind : byte
    {
        Sold,
        Bought,

        /// <summary>Ruedas de un ausente, guardadas en el baúl.</summary>
        CogsInTrunk,

        /// <summary>Ruedas de un ausente, sueltas en el agua.</summary>
        CogsInWater,
        SaveFailed,
        Died,

        /// <summary>El plazo de un cuerpo se ha agotado.</summary>
        BodyLost,

        /// <summary>Alguien ha reanimado a otro.</summary>
        Revived,

        /// <summary>Una avería nueva, o la misma agravada. Solo para quien está a bordo.</summary>
        Fault,

        /// <summary>El mapa de la partida guardada ya no es el mismo. Solo en el anfitrión.</summary>
        MapChanged,

        /// <summary>La presión ha golpeado el casco. Para todos, también en el agua.</summary>
        Pressure
    }

    /// <summary>Aviso para toda la tripulación. Cada tipo usa solo los campos que necesita.</summary>
    public struct CrewNotice : INetworkSerializeByMemcpy
    {
        public CrewNoticeKind Kind;
        public FixedString64Bytes PlayerName;

        /// <summary>El reanimado.</summary>
        public FixedString64Bytes OtherName;
        public int Cogs;

        /// <summary>Dinero cobrado o pagado, o energía que quita la avería.</summary>
        public int Amount;

        /// <summary>Lo comprado, y su nivel.</summary>
        public Upgrade Upgrade;
        public int Level;

        /// <summary>De 1 a 3.</summary>
        public int FaultLevel;

        /// <summary>Vida que ha perdido el casco.</summary>
        public float HullLoss;

        /// <summary>Metros a los que ha muerto.</summary>
        public float Depth;
    }
}
