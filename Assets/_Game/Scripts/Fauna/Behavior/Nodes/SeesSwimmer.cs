using System;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Ve a un nadador durante un tiempo seguido. Se queda como objetivo el más cercano que no persiga otro pez.
    /// Recién descansado le basta con tenerlo a la distancia y sin obstáculos. Va la última de su rama: reserva al objetivo.
    /// </summary>
    [Serializable]
    public sealed class SeesSwimmer : FishCondition
    {
        [Tooltip("Metros.")]
        [SerializeField, Min(0f)] float distance = 25f;

        [Tooltip("Grados en total, hacia delante.")]
        [SerializeField, Range(0f, 360f)] float angle = 120f;

        [Tooltip("Metros. A esta distancia lo nota también por detrás.")]
        [SerializeField, Min(0f)] float noticeDistance = 6f;

        [Tooltip("Segundos seguidos que tiene que verlo.")]
        [SerializeField, Min(0f)] float time = 0.5f;

        [NonSerialized] bool isSeeing;
        [NonSerialized] double seenSince;
        [NonSerialized] int lastDecision;

        public override void Reset()
        {
            isSeeing = false;
            lastDecision = 0;
        }

        public override bool IsMet(FishContext fish)
        {
            // Mientras hacía otra cosa no miraba: el tiempo de antes no vale.
            isSeeing &= fish.Decision <= lastDecision + 1;
            lastDecision = fish.Decision;

            var nearest = FindNearest(fish);
            if (nearest == Seat.Nobody)
            {
                isSeeing = false;
                return false;
            }

            if (!isSeeing)
            {
                isSeeing = true;
                seenSince = fish.Now;
            }

            if (!fish.HasJustRested && fish.Now - seenSince < time)
            {
                return false;
            }

            fish.Target = nearest;
            return true;
        }

        ulong FindNearest(FishContext fish)
        {
            var nearest = distance;
            var id = Seat.Nobody;
            foreach (var swimmer in fish.World.Swimmers)
            {
                var offset = swimmer.Position - fish.Position;
                var separation = offset.magnitude;
                var isNoticed = fish.HasJustRested || separation <= noticeDistance || Vector3.Angle(fish.Facing, offset) <= angle / 2f;

                // La línea, lo último: es lo más caro.
                if (separation <= nearest && isNoticed && !fish.World.IsHunted(swimmer.Id, fish.Entry.Id) && fish.CanSee(swimmer.Position))
                {
                    nearest = separation;
                    id = swimmer.Id;
                }
            }

            return id;
        }
    }
}
