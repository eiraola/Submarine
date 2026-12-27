using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Tiburones por zona desde una profundidad.</summary>
    [Serializable]
    public struct SharkTier
    {
        [SerializeField, Min(0f)] float fromDepth;

        [Tooltip("Tiburones por zona, como mucho.")]
        [SerializeField, Min(0)] int max;

        [Tooltip("Segundos desde que falta alguno hasta que aparece otro.")]
        [SerializeField, Min(0f)] float wait;

        public SharkTier(float fromDepth, int max, float wait)
        {
            this.fromDepth = fromDepth;
            this.max = max;
            this.wait = wait;
        }

        public float FromDepth => fromDepth;
        public int Max => max;
        public float Wait => wait;
    }

    /// <summary>Los peces de una capa del Foso. Profundidades en metros.</summary>
    [Serializable]
    public sealed class FaunaLayer
    {
        [Tooltip("Un jugador pertenece a esta capa desde aquí hacia abajo.")]
        [SerializeField, Min(0f)] float startDepth;

        [Header("Según lo lejos que se ve")]
        [Tooltip("Metros alrededor de cada jugador en los que se cuentan los peces. Más lejos de todos, desaparecen.")]
        [SerializeField, Min(0f)] float zoneRadius;

        [Tooltip("Metros. Ningún pez aparece más cerca de un vivo de esta capa, ni su grupo desaparece.")]
        [SerializeField, Min(0f)] float minSpawnDistance;

        [Tooltip("Metros. Lo más lejos que aparece el centro de un grupo del jugador de la zona.")]
        [SerializeField, Min(0f)] float maxSpawnDistance;

        [Header("Agua en la que puede haber peces")]
        [SerializeField, Min(0f)] float minDepth;
        [SerializeField, Min(0f)] float maxDepth;

        [Tooltip("Grupos de atunes por zona. X: profundidad, de menor a mayor. Y: grupos. Entre puntos, en línea recta.")]
        [SerializeField] Vector2[] shoalPoints;

        [Tooltip("De menor a mayor profundidad.")]
        [SerializeField] SharkTier[] sharkTiers;

        public FaunaLayer(float startDepth, float zoneRadius, float minSpawnDistance, float maxSpawnDistance,
            float minDepth, float maxDepth, Vector2[] shoalPoints, SharkTier[] sharkTiers)
        {
            this.startDepth = startDepth;
            this.zoneRadius = zoneRadius;
            this.minSpawnDistance = minSpawnDistance;
            this.maxSpawnDistance = maxSpawnDistance;
            this.minDepth = minDepth;
            this.maxDepth = maxDepth;
            this.shoalPoints = shoalPoints;
            this.sharkTiers = sharkTiers;
        }

        public float StartDepth => startDepth;
        public float ZoneRadius => zoneRadius;
        public float MinSpawnDistance => minSpawnDistance;
        public float MaxSpawnDistance => maxSpawnDistance;
        public float MinDepth => minDepth;
        public float MaxDepth => maxDepth;
        public IReadOnlyList<Vector2> ShoalPoints => shoalPoints;
        public IReadOnlyList<SharkTier> SharkTiers => sharkTiers;
    }
}
