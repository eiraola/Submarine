using Unity.Netcode;

namespace Submarine.Piloting
{
    /// <summary>Mandos del piloto. Solo cuenta el signo de cada uno: cero es sin tecla, y sin piloto todos son cero.</summary>
    public struct VesselControls : INetworkSerializeByMemcpy
    {
        /// <summary>Positivo, adelante.</summary>
        public float Forward;

        /// <summary>Positivo, a la derecha.</summary>
        public float Turn;

        /// <summary>Positivo, hacia arriba.</summary>
        public float Vertical;
    }
}
