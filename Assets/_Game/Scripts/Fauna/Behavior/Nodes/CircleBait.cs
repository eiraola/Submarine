using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Va a su cebo y da vueltas a su alrededor hasta que se acaba. No rodea lo que haya en medio: se acerca lo que puede.
    /// Entonces falla, para que cuente como interrumpido y no como descansado.
    /// </summary>
    [Serializable]
    public sealed class CircleBait : FishAction
    {
        const int Lanes = 3;

        [Tooltip("Cómo se ve mientras da vueltas.")]
        [SerializeField] FishState state = FishState.Swim;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 4f;

        [Tooltip("Metros del cebo al círculo.")]
        [SerializeField, Min(0.1f)] float distance = 5f;

        [Tooltip("Metros de más para algunos, según su número: así dos no nadan uno dentro de otro.")]
        [SerializeField, Min(0f)] float spacing = 1.5f;

        [Tooltip("Metros del hueco por el que pasa.")]
        [SerializeField, Min(0.1f)] float radius = 1f;

        [Header("Tramos")]
        [Tooltip("Metros, como mucho.")]
        [SerializeField, Min(1f)] float legDistance = 8f;

        [Tooltip("Grados del círculo que avanza en cada uno.")]
        [SerializeField, Range(1f, 90f)] float legAngle = 45f;

        public override void Begin(FishContext fish)
        {
            if (fish.World.TryFindBait(fish.Bait, out var bait))
            {
                Turn(fish, bait);
            }
        }

        public override FishStatus Tick(FishContext fish)
        {
            if (!fish.World.TryFindBait(fish.Bait, out var bait))
            {
                return FishStatus.Failed;
            }

            if (fish.LegEnded)
            {
                Turn(fish, bait);
            }

            return FishStatus.Running;
        }

        void Turn(FishContext fish, Vector3 bait)
        {
            var outward = Vector3.ProjectOnPlane(fish.Position - bait, Vector3.up);

            // Justo encima o debajo, cualquier lado vale.
            var side = outward == Vector3.zero ? Vector3.forward : outward.normalized;
            var point = bait + Quaternion.Euler(0f, legAngle, 0f) * side * (distance + fish.Entry.Id % Lanes * spacing);
            var way = fish.ClampToWater(point, radius) - fish.Position;
            fish.Swim(state, way, Mathf.Min(way.magnitude, legDistance), speed, radius);
        }
    }
}
