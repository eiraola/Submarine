using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Valores editables del radar. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Radar Settings", fileName = "RadarSettings")]
    public sealed class RadarSettings : ScriptableObject
    {
        [Header("Alcance")]
        [Tooltip("Metros, en horizontal.")]
        [SerializeField, Min(0f)] float range = 250f;

        [Tooltip("Metros por encima y por debajo del centro del casco.")]
        [SerializeField, Min(1f)] float verticalRange = 300f;

        [Tooltip("Grados, de lado a lado.")]
        [SerializeField, Range(0f, 360f)] float beamAngle = 60f;

        [Tooltip("Metros, en horizontal. Más cerca se detecta con cualquier dirección.")]
        [SerializeField, Min(0f)] float centerRadius = 10f;

        [Header("Barrido")]
        [Tooltip("Grados por segundo.")]
        [SerializeField, Min(0f)] float turnSpeed = 45f;

        [Tooltip("Segundos.")]
        [SerializeField, Min(0f)] float sweepTime = 1f;

        [Tooltip("Segundos, desde que acaba el barrido.")]
        [SerializeField, Min(0f)] float rechargeTime = 4f;

        [Header("Contactos")]
        [Tooltip("Segundos.")]
        [SerializeField, Min(0f)] float contactLife = 30f;

        [Tooltip("Segundos. Lo último de su vida, mientras se atenúa.")]
        [SerializeField, Min(0.01f)] float contactFade = 5f;

        [Header("Baliza")]
        [Tooltip("Metros, en vertical. A esta distancia ya no se ve.")]
        [SerializeField, Min(0f)] float beaconVerticalRange = 100f;

        public float Range => range;
        public float VerticalRange => verticalRange;
        public float BeamAngle => beamAngle;
        public float CenterRadius => centerRadius;
        public float TurnSpeed => turnSpeed;
        public float SweepTime => sweepTime;
        public float RechargeTime => rechargeTime;
        public float ContactLife => contactLife;
        public float ContactFade => contactFade;
        // El indicador va siempre de -5 a +5.
        public float MetersPerUnit => verticalRange / 5f;
        public float BeaconVerticalRange => beaconVerticalRange;
    }
}
