using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Submarine.Fauna
{
    /// <summary>Pasea sin rumbo, con giros suaves. No termina.</summary>
    [Serializable]
    public sealed class Roam : FishAction
    {
        [Tooltip("Cómo se ve mientras pasea.")]
        [SerializeField] FishState state = FishState.Swim;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 1.5f;

        [Tooltip("Metros entre un giro y el siguiente, de menos a más.")]
        [SerializeField] Vector2 legDistance = new Vector2(6f, 12f);

        [Tooltip("Grados que gira a un lado, como mucho.")]
        [SerializeField, Range(0f, 180f)] float maxTurn = 40f;

        [Tooltip("Grados que sube o baja, como mucho.")]
        [SerializeField, Range(0f, 89f)] float maxSlope = 10f;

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
            var course = fish.Course;

            // Recién aparecido no lleva rumbo.
            var heading = course == Vector3.zero ? Random.Range(0f, 360f) : Mathf.Atan2(course.x, course.z) * Mathf.Rad2Deg;
            var turned = Quaternion.Euler(Random.Range(-maxSlope, maxSlope), heading + Random.Range(-maxTurn, maxTurn), 0f);
            fish.Swim(state, turned * Vector3.forward, Random.Range(legDistance.x, legDistance.y), speed);
        }
    }
}
