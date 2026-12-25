using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Marca un punto del mundo que el radar detecta.</summary>
    public sealed class RadarTarget : MonoBehaviour
    {
        [SerializeField] RadarShape shape;

        [Tooltip("Metros. La medida horizontal mayor: decide el tamaño en la pantalla.")]
        [SerializeField, Min(0f)] float width;

        public RadarShape Shape => shape;
        public float Width => width;
    }
}
