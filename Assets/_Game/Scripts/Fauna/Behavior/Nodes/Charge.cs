using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Embiste en línea recta hacia donde está su objetivo al empezar y ya no corrige. Nunca falla.</summary>
    [Serializable]
    public sealed class Charge : FishAction
    {
        [Tooltip("Cómo se ve mientras embiste.")]
        [SerializeField] FishState state = FishState.Charge;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 9f;

        [Tooltip("Metros, como mucho.")]
        [SerializeField, Min(0f)] float distance = 24f;

        [Tooltip("Metros. El del jugador: con uno mayor, pegarse a una pared lo salvaría.")]
        [SerializeField, Min(0.05f)] float radius = 0.3f;

        public override bool CanBeCut => false;

        public override void Begin(FishContext fish)
        {
            fish.Charges++;
            var course = fish.World.TryFindSwimmer(fish.Target, out var target) ? target - fish.Position : fish.Facing;
            fish.SwimStraight(state, course, distance, speed, radius);
        }

        public override FishStatus Tick(FishContext fish) => fish.LegEnded ? FishStatus.Done : FishStatus.Running;
    }
}
