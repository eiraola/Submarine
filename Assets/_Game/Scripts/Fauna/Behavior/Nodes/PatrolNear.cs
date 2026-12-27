using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Submarine.Fauna
{
    /// <summary>Va de un punto a otro cerca del nadador más cercano, o de la puerta de una base con alguien dentro. Si no hay, del submarino. No termina.</summary>
    [Serializable]
    public sealed class PatrolNear : FishAction
    {
        [Tooltip("Cómo se ve mientras patrulla.")]
        [SerializeField] FishState state = FishState.Swim;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 1.5f;

        [Tooltip("Metros. Lo más lejos que quedan los puntos.")]
        [SerializeField, Min(1f)] float distance = 35f;

        [Tooltip("Segundos. Pasados, elige otro aunque no haya llegado.")]
        [SerializeField, Min(1f)] float legTime = 10f;

        public override void Begin(FishContext fish) => Turn(fish);

        public override FishStatus Tick(FishContext fish)
        {
            if (fish.LegEnded)
            {
                Turn(fish);
            }

            return FishStatus.Running;
        }

        void Turn(FishContext fish)
        {
            var point = fish.World.FindNearestPrey(fish.Position) + Random.insideUnitSphere * distance;
            var way = point - fish.Position;
            fish.Swim(state, way, Mathf.Min(way.magnitude, speed * legTime), speed);
        }
    }
}
