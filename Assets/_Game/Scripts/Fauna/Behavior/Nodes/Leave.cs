using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Se aleja del nadador más cercano o, si no hay, del submarino. No termina: desaparece al estar lejos de todos.</summary>
    [Serializable]
    public sealed class Leave : FishAction
    {
        [Tooltip("Cómo se ve mientras se va.")]
        [SerializeField] FishState state = FishState.Swim;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 4f;

        [Tooltip("Metros que recorre antes de volver a mirar hacia dónde alejarse.")]
        [SerializeField, Min(1f)] float legDistance = 12f;

        public override void Begin(FishContext fish) => Flee(fish);

        public override FishStatus Tick(FishContext fish)
        {
            if (fish.LegEnded)
            {
                Flee(fish);
            }

            return FishStatus.Running;
        }

        void Flee(FishContext fish)
        {
            fish.Swim(state, fish.Position - fish.World.FindNearestPrey(fish.Position), legDistance, speed);
        }
    }
}
