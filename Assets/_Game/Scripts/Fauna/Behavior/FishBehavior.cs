using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Una especie: su tamaño y lo que sabe hacer. Solo lectura durante la partida: cada pez decide con su propia copia.
    /// </summary>
    [CreateAssetMenu(menuName = "Submarine/Fish Behavior", fileName = "FishBehavior")]
    public sealed class FishBehavior : ScriptableObject
    {
        [Header("Grupo")]
        [Tooltip("1, un pez solo. 8 como mucho: la red lleva un bit por pez.")]
        [SerializeField, Range(1, 8)] int groupSize = 5;

        [Tooltip("Metros entre dos vecinos.")]
        [SerializeField, Min(0f)] float spacing = 2.4f;

        [Tooltip("Metros. Vaivén de cada pez alrededor de su sitio.")]
        [SerializeField, Min(0f)] float swayDistance = 0.2f;

        [Tooltip("Segundos que dura un vaivén.")]
        [SerializeField, Min(0.1f)] float swayTime = 6f;

        [Tooltip("Metros, del centro al extremo del más alejado. Es también el hueco que necesita para pasar.")]
        [SerializeField, Min(0f)] float radius = 3.7f;

        [Tooltip("Metros, del centro de un pez a su morro. También a su cola.")]
        [SerializeField, Min(0f)] float nose = 1.25f;

        [Tooltip("Metros. Más arriba no sube. Si el límite de su capa es más hondo, manda el de la capa.")]
        [SerializeField, Min(0f)] float minDepth = 10f;

        [Header("Golpe al embestir. Sin uso si no embiste")]
        [Tooltip("Metros del centro del jugador a la línea del morro. Más lejos, lo ha esquivado.")]
        [SerializeField, Min(0f)] float hitDistance;

        [Tooltip("Segundos de oxígeno que quita.")]
        [SerializeField, Min(0f)] float oxygenLoss;

        [Tooltip("Metros que empuja, en la dirección de la embestida.")]
        [SerializeField, Min(0f)] float knockDistance;

        [Tooltip("Segundos que dura el empujón.")]
        [SerializeField, Min(0.01f)] float knockTime = 0.5f;

        [Tooltip("Segundos en los que el golpeado no recibe otro golpe.")]
        [SerializeField, Min(0f)] float protectionTime;

        [Header("Ramas, de más a menos prioridad. La última, sin condiciones")]
        [SerializeField] FishBranch[] branches = { };

        public int GroupSize => groupSize;
        public float Spacing => spacing;
        public float SwayDistance => swayDistance;
        public float SwayTime => swayTime;
        public float Radius => radius;
        public float Nose => nose;
        public float HitDistance => hitDistance;
        public float OxygenLoss => oxygenLoss;
        public float KnockDistance => knockDistance;
        public float KnockTime => knockTime;
        public float ProtectionTime => protectionTime;
        public IReadOnlyList<FishBranch> Branches => branches;

        /// <summary>Lo más arriba que puede estar en esta capa, en metros de profundidad.</summary>
        public float MinDepthIn(FaunaLayer layer) => Mathf.Max(minDepth, layer.MinDepth);

#if UNITY_EDITOR
        void OnValidate()
        {
            var seen = new HashSet<object>();
            foreach (var branch in branches)
            {
                branch.SeparateNodes(seen);
            }
        }
#endif
    }
}
