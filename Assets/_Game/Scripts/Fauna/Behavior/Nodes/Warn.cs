using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Avisa quieto y encarado a su objetivo. Falla si el objetivo muere, sale del agua o se va.</summary>
    [Serializable]
    public sealed class Warn : FishAction
    {
        [Tooltip("Cómo se ve mientras avisa.")]
        [SerializeField] FishState state = FishState.Warning;

        [Tooltip("Segundos.")]
        [SerializeField, Min(0f)] float time = 1.2f;

        [NonSerialized] double startTime;

        public override void Begin(FishContext fish)
        {
            startTime = fish.Now;
            fish.Hold(state, time);
        }

        public override FishStatus Tick(FishContext fish)
        {
            if (!fish.World.TryFindSwimmer(fish.Target, out _))
            {
                return FishStatus.Failed;
            }

            var left = time - (fish.Now - startTime);
            if (left <= 0d)
            {
                return FishStatus.Done;
            }

            // El casco ha cortado el tramo: publica otro con lo que falta.
            if (fish.LegEnded)
            {
                fish.Hold(state, (float)left);
            }

            return FishStatus.Running;
        }
    }
}
