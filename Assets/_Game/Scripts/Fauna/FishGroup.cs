using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Una fila de la red dibujada en este equipo. Un cliente va algo por detrás del anfitrión: el tramo siguiente suele llegar antes de su hora.
    /// </summary>
    public sealed class FishGroup
    {
        // Segundos en los que se disuelve el salto de un tramo que llega tarde.
        const float CorrectionTime = 0.2f;

        // Metros entre centros. Más lejos, el casco no llega a ningún pez del grupo.
        const float HullRange = 15f;

        readonly List<FishView> views = new List<FishView>();

        FishEntry current, pending;
        bool hasPending;
        Vector3 correction;
        double correctionStart;
        Quaternion rotation = Quaternion.identity;

        public FishGroup(FishEntry entry)
        {
            current = entry;
            rotation = CourseOf(entry);
        }

        /// <summary>El tramo que se está viendo.</summary>
        public FishEntry Current => current;

        /// <summary>Sus peces. Vacío si está lejos o hasta que les toca salir del pool.</summary>
        public List<FishView> Views => views;

        /// <summary>Si su embestida ha pasado junto al jugador de este equipo.</summary>
        public ChargeTracker Tracker { get; } = new ChargeTracker();

        /// <param name="entry">El último tramo recibido. Se puede repetir.</param>
        public void Receive(FishEntry entry, double now)
        {
            if (entry.Equals(hasPending ? pending : current))
            {
                return;
            }

            if (hasPending)
            {
                Begin(pending, now);
            }

            pending = entry;
            hasPending = true;
            Advance(now);
        }

        /// <summary>Empieza el tramo pendiente cuando llega su hora.</summary>
        public void Advance(double now)
        {
            if (hasPending && now >= pending.StartTime)
            {
                Begin(pending, now);
            }
        }

        void Begin(FishEntry entry, double now)
        {
            var before = CenterAt(now);
            var hasNewState = entry.State != current.State;
            current = entry;
            hasPending = false;
            correction = before - entry.PositionAt(now);
            correctionStart = now;
            if (hasNewState)
            {
                ShowState(now);
            }
        }

        /// <summary>Pone a sus peces la animación y el sonido de su estado, por donde vayan. Al cambiarlo o al salir del pool.</summary>
        public void ShowState(double now)
        {
            var elapsed = Mathf.Max(0f, (float)(now - current.StartTime));
            foreach (var view in views)
            {
                view.ShowState(current.State, elapsed);
            }
        }

        public Vector3 CenterAt(double now)
        {
            return current.PositionAt(now) + correction * (1f - Mathf.Clamp01((float)(now - correctionStart) / CorrectionTime));
        }

        /// <summary>Coloca sus peces, fuera del casco que ve este equipo. Los que no se pueden ver, o ya no están, se apagan.</summary>
        /// <param name="viewer">La cámara.</param>
        /// <param name="target">A quién encara. Null, al rumbo.</param>
        /// <param name="isViewAboard">No se dibujan los que se meten en las salas de popa, que salen de la caja de choque.</param>
        public void Draw(double now, float deltaTime, Vector3 viewer, Vector3 forward, Vector3? target, Vessel vessel, bool isViewAboard, FaunaSettings settings, FishBehavior species)
        {
            var center = CenterAt(now);
            var facing = target.HasValue && target.Value != center ? Quaternion.LookRotation(target.Value - center) : CourseOf(current);

            // Los tramos cambian de rumbo de golpe: el giro solo se suaviza en el dibujo.
            rotation = Quaternion.Slerp(rotation, facing, 1f - Mathf.Exp(-deltaTime / settings.TurnTime));
            var isHullNear = Vector3.Distance(center, vessel.transform.position) <= HullRange;
            var size = FaunaRules.HalfSizeOf(Quaternion.Inverse(vessel.transform.rotation) * rotation * Vector3.forward, species.Nose);
            var rooms = vessel.Settings.Interior;
            rooms.Expand(2f * size);
            var animationSpeed = AnimationSpeedOf(current.State, settings);
            for (var i = 0; i < views.Count; i++)
            {
                var position = center + FaunaRules.FormationOffset(current.Id, i, now, species);
                if (isHullNear)
                {
                    position += vessel.PushOutOfHull(position, size, Water.FloatingFeet);
                }

                var isInRooms = isViewAboard && rooms.Contains(vessel.ToLocal(position));
                views[i].SetVisible(!current.IsGone(i) && !isInRooms && FaunaRules.IsVisible(position - viewer, forward, settings, species));

                // También los que no se ven: se los oye, y lo que tarda su animación no depende de la cámara.
                views[i].transform.SetPositionAndRotation(position, rotation);
                views[i].SetAnimationSpeed(animationSpeed);
            }
        }

        /// <summary>El primero de los que se ven aquí al que toca un segmento.</summary>
        /// <param name="radius">Metros del segmento al eje del pez, de cola a morro.</param>
        /// <param name="distance">Metros desde el principio del segmento. Solo cuenta si es menos de lo que trae.</param>
        /// <returns>Su puesto en el grupo. -1 si ninguno.</returns>
        public int FindHit(Vector3 from, Vector3 to, float radius, FishBehavior species, ref float distance)
        {
            var hit = -1;
            var length = Vector3.Distance(from, to);
            for (var i = 0; i < views.Count; i++)
            {
                if (current.IsGone(i))
                {
                    continue;
                }

                var center = views[i].transform.position;
                var toNose = rotation * Vector3.forward * species.Nose;
                if (FaunaRules.SegmentDistance(from, to, center - toNose, center + toNose, out var along) <= radius && along * length < distance)
                {
                    distance = along * length;
                    hit = i;
                }
            }

            return hit;
        }

        // Al embestir, la normal: el morro se adelanta al principio y ya ha vuelto a su sitio cuando llega a su objetivo.
        static float AnimationSpeedOf(FishState state, FaunaSettings settings)
        {
            return state switch
            {
                FishState.Rush => settings.FleeAnimationSpeed,
                FishState.Warning => settings.WarningAnimationSpeed,
                _ => 1f
            };
        }

        // Si no se mueve, mira a donde ya miraba.
        Quaternion CourseOf(FishEntry entry)
        {
            var course = entry.To - entry.From;
            return course == Vector3.zero ? rotation : Quaternion.LookRotation(course);
        }
    }
}
