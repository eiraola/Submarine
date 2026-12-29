using Submarine.Loot;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Con lo que aparece un jugador, y lo que se guarda de quien se desconecta. Solo en el anfitrión.</summary>
    public sealed class PlayerState
    {
        public string Name;
        public LifeState Life;

        /// <summary>Los pies. En la copia de la cabina si va a bordo.</summary>
        public Vector3 Position;
        public Quaternion Rotation;

        /// <summary>En segundos.</summary>
        public float Oxygen;
        public Inventory Items;
        public SuitLevels Suit;

        /// <summary>Viene de la partida guardada y no se ha conectado desde que se continuó: no se le espera.</summary>
        public bool IsFromDisk;

        public bool IsAlive => Life == LifeState.Alive;
        public bool IsAboard => Vessel.IsInCabin(Position);
    }
}
