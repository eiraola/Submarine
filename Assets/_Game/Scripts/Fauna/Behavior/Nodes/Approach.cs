using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Se coloca a la distancia de ataque de su objetivo, viéndolo. Si está demasiado cerca, primero se separa.
    /// Falla si lo pierde.
    /// </summary>
    [Serializable]
    public sealed class Approach : FishAction
    {
        [Tooltip("Cómo se ve mientras se acerca.")]
        [SerializeField] FishState state = FishState.Swim;

        [Tooltip("Metros por segundo.")]
        [SerializeField, Min(0.1f)] float speed = 4f;

        [Tooltip("Metros desde el morro. A esta distancia termina.")]
        [SerializeField, Min(0f)] float attackDistance = 12f;

        [Tooltip("Metros desde el morro. Más cerca, se separa hasta la de ataque.")]
        [SerializeField, Min(0f)] float minDistance = 9f;

        [Tooltip("Metros del hueco por el que pasa.")]
        [SerializeField, Min(0.1f)] float radius = 1f;

        [Tooltip("Metros. Más lejos, lo deja.")]
        [SerializeField, Min(0f)] float loseDistance = 40f;

        [Tooltip("Segundos sin verlo, o sin conseguir separarse, hasta que lo deja.")]
        [SerializeField, Min(0f)] float loseTime = 5f;

        [Header("Tramos")]
        [Tooltip("Metros.")]
        [SerializeField, Min(1f)] float legDistance = 8f;

        [Tooltip("Grados que tiene que cambiar el rumbo para corregirlo.")]
        [SerializeField, Min(0f)] float turnAngle = 5f;

        [Tooltip("Segundos antes de acabar un tramo en los que publica el siguiente.")]
        [SerializeField, Min(0f)] float renewTime = 0.4f;

        [NonSerialized] double seenTime, backingTime;
        [NonSerialized] Vector3 lastSeen, course;
        [NonSerialized] bool isBacking;

        public override void Begin(FishContext fish)
        {
            seenTime = fish.Now;
            course = Vector3.zero;
            isBacking = false;
            fish.World.TryFindSwimmer(fish.Target, out lastSeen);
        }

        public override FishStatus Tick(FishContext fish)
        {
            if (!fish.World.TryFindSwimmer(fish.Target, out var target)
                || Vector3.Distance(fish.Position, target) > loseDistance)
            {
                return FishStatus.Failed;
            }

            var canSee = fish.CanSee(target);
            if (canSee)
            {
                seenTime = fish.Now;
                lastSeen = target;
            }

            var separation = fish.DistanceFromNose(target);
            if (canSee && separation < minDistance && !isBacking)
            {
                isBacking = true;
                backingTime = fish.Now;
            }

            if (fish.Now - seenTime >= loseTime || (isBacking && fish.Now - backingTime >= loseTime))
            {
                return FishStatus.Failed;
            }

            if (isBacking ? separation >= attackDistance : separation <= attackDistance)
            {
                if (canSee)
                {
                    return FishStatus.Done;
                }

                isBacking = false;
            }

            Move(fish);
            return FishStatus.Running;
        }

        // Cada tramo se envía a todos: solo publica otro si el rumbo ha cambiado o se acaba.
        void Move(FishContext fish)
        {
            var way = isBacking ? fish.Position - lastSeen : lastSeen - fish.Position;
            if (course != Vector3.zero && Vector3.Angle(course, way) <= turnAngle && fish.Entry.EndTime - fish.Now >= renewTime)
            {
                return;
            }

            // El rumbo pedido, no el del tramo: si está cortado, es otro.
            course = way;
            fish.Swim(state, way, isBacking ? legDistance : Mathf.Min(way.magnitude, legDistance), speed, radius);
        }
    }
}
