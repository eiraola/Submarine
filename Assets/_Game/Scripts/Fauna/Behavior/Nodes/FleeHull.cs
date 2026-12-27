using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Se aparta del camino del casco, hacia su lado, hasta que pasa un tiempo y está lejos. Nunca falla.</summary>
    [Serializable]
    public sealed class FleeHull : FishAction
    {
        [Tooltip("Cómo se ve mientras se aparta.")]
        [SerializeField] FishState state = FishState.Rush;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 8f;

        [Tooltip("Segundos que se aparta como mínimo.")]
        [SerializeField, Min(0f)] float minTime = 3f;

        [Tooltip("Metros hasta el casco. No para hasta estar más lejos.")]
        [SerializeField, Min(0f)] float calmDistance = 20f;

        [Tooltip("Metros que recorre antes de volver a mirar hacia dónde apartarse.")]
        [SerializeField, Min(1f)] float legDistance = 12f;

        [NonSerialized] double startTime;

        public override void Begin(FishContext fish)
        {
            startTime = fish.Now;
            Flee(fish);
        }

        public override FishStatus Tick(FishContext fish)
        {
            if (fish.Now - startTime >= minTime && fish.DistanceTo(fish.World.ClosestHullPoint(fish.Position)) > calmDistance)
            {
                return FishStatus.Done;
            }

            if (fish.LegEnded)
            {
                Flee(fish);
            }

            return FishStatus.Running;
        }

        void Flee(FishContext fish)
        {
            fish.Swim(state, FaunaRules.DirectionOffPath(fish.Position - fish.World.Hull, fish.World.HullVelocity), legDistance, speed);
        }
    }
}
