using System;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Se aleja de la amenaza, o de su objetivo si no la hay, hasta que pasa un tiempo y está lejos. Si la pierde, se aleja de donde la vio por última vez. Nunca falla.
    /// </summary>
    [Serializable]
    public sealed class SwimAway : FishAction
    {
        // Segundos que espera, parado, antes de volver a mirar.
        const float StopTime = 0.5f;

        [Tooltip("Cómo se ve mientras se aleja.")]
        [SerializeField] FishState state = FishState.Rush;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 8f;

        [Tooltip("Segundos que se aleja como mínimo.")]
        [SerializeField, Min(0f)] float minTime = 3f;

        [Tooltip("Metros. No para hasta estar más lejos.")]
        [SerializeField, Min(0f)] float calmDistance = 12f;

        [Tooltip("Metros que recorre antes de volver a mirar hacia dónde alejarse.")]
        [SerializeField, Min(1f)] float legDistance = 12f;

        [Tooltip("Metros. Se para al estar así de lejos y sigue si se le acerca. 0, no se para.")]
        [SerializeField, Min(0f)] float stopDistance;

        double startTime;
        ulong threat;
        Vector3 lastSeen;

        public override void Begin(FishContext fish)
        {
            startTime = fish.Now;
            threat = fish.Threat == Seat.Nobody ? fish.Target : fish.Threat;

            // Sin amenaza conocida, sigue hacia delante.
            lastSeen = fish.Position - fish.Course;
            Look(fish);
            Flee(fish);
        }

        public override FishStatus Tick(FishContext fish)
        {
            Look(fish);
            if (fish.Now - startTime >= minTime && fish.DistanceTo(lastSeen) > calmDistance)
            {
                return FishStatus.Done;
            }

            if (fish.LegEnded)
            {
                Flee(fish);
            }

            return FishStatus.Running;
        }

        void Look(FishContext fish)
        {
            if (fish.World.TryFindSwimmer(threat, out var position))
            {
                lastSeen = position;
            }
        }

        void Flee(FishContext fish)
        {
            var left = stopDistance == 0f ? legDistance : stopDistance - fish.DistanceTo(lastSeen);
            if (left <= 0f)
            {
                fish.Hold(state, StopTime);
                return;
            }

            fish.Swim(state, fish.Position - lastSeen, Mathf.Min(left, legDistance), speed);
        }
    }
}
