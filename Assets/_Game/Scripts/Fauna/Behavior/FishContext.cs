using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Lo que un nodo ve y puede hacer. Uno por pez o grupo. Los nodos no se conocen entre sí: se pasan los datos por aquí.
    /// </summary>
    public sealed class FishContext
    {
        // Segundos. Sin sitio para moverse, espera esto antes de volver a buscarlo.
        const float MinLegTime = 0.5f;

        readonly FishBehavior species;

        FishEntry entry;
        FaunaLayer layer;

        // Metros. El hueco por el que ha pasado en el último tramo.
        float legRadius;
        bool hasTurnedBack;
        bool isCut;

        public FishContext(FishBehavior species, FaunaWorld world)
        {
            this.species = species;
            World = world;
        }

        /// <summary>Pasa a ser de otro pez, sin recordar nada del anterior.</summary>
        public void Reset(FishEntry entry, FaunaLayer layer)
        {
            this.entry = entry;
            this.layer = layer;
            legRadius = species.Radius;
            hasTurnedBack = false;
            isCut = false;
            Facing = Vector3.forward;
            Decision = 0;
            Charges = 0;
            Bait = 0;
            StartledBy = Seat.Nobody;
            EndBranch(false);
        }

        public void BeginDecision() => Decision++;

        /// <param name="isDone">Ha hecho todas sus acciones. Si no, la ha abandonado.</param>
        public void EndBranch(bool isDone)
        {
            Threat = Seat.Nobody;
            Target = Seat.Nobody;
            HasJustRested = isDone;
        }

        public FaunaWorld World { get; }

        /// <summary>El último tramo publicado.</summary>
        public FishEntry Entry => entry;
        public double Now => World.Now;

        /// <summary>Del centro del grupo.</summary>
        public Vector3 Position => entry.PositionAt(Now);

        /// <summary>El rumbo de su tramo, de longitud 1. Cero si no se mueve.</summary>
        public Vector3 Course => (entry.To - entry.From).normalized;

        /// <summary>Hacia dónde mira, de longitud 1. Parado, a su objetivo.</summary>
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public bool LegEnded => isCut || Now >= entry.EndTime;

        /// <summary>El jugador que lo ha asustado. <see cref="Seat.Nobody"/> si ninguno. Se borra al acabar la rama.</summary>
        public ulong Threat { get; set; } = Seat.Nobody;

        /// <summary>
        /// El jugador al que persigue: ningún otro lo elige. <see cref="Seat.Nobody"/> si ninguno. Se borra al acabar la rama.
        /// </summary>
        public ulong Target { get; set; } = Seat.Nobody;

        /// <summary>Quien acaba de asustarlo, hasta que una condición lo usa. <see cref="Seat.Nobody"/> si nadie.</summary>
        public ulong StartledBy { get; set; } = Seat.Nobody;

        /// <summary>El cebo al que va. Puede haberse acabado.</summary>
        public ushort Bait { get; set; }

        /// <summary>Embestidas que lleva, aunque cambie de objetivo.</summary>
        public int Charges { get; set; }

        /// <summary>La rama anterior ha terminado bien, con su descanso. Solo en la primera decisión después.</summary>
        public bool HasJustRested { get; set; }

        /// <summary>Cuántas decisiones ha tomado. Una condición sabe así si la han dejado de mirar.</summary>
        public int Decision { get; private set; }

        /// <summary>Metros desde su morro, si lo encara. Negativo si lo tiene encima.</summary>
        public float DistanceFromNose(Vector3 point) => Vector3.Distance(Position, point) - species.Nose;

        /// <summary>Nada tapa el punto y está en aguas a las que puede ir.</summary>
        public bool CanSee(Vector3 point) => World.Paths.IsClear(Position, point, species.MinDepthIn(layer), layer.MaxDepth);

        /// <summary>El mismo punto, subido o bajado hasta aguas a las que puede ir.</summary>
        /// <param name="radius">Metros. Hueco por el que pasa.</param>
        public Vector3 ClampToWater(Vector3 point, float radius)
        {
            point.y = Mathf.Clamp(point.y, SeaLevel.HeightAt(layer.MaxDepth) + radius,
                SeaLevel.HeightAt(species.MinDepthIn(layer)) - radius);
            return point;
        }

        /// <summary>Metros desde el pez del grupo que esté más cerca.</summary>
        public float DistanceTo(Vector3 point)
        {
            var center = Position;
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < species.GroupSize; i++)
            {
                if (entry.IsGone(i))
                {
                    continue;
                }

                var fish = center + FaunaRules.FormationOffset(entry.Id, i, Now, species);
                nearest = Mathf.Min(nearest, Vector3.Distance(fish, point));
            }

            return nearest;
        }

        /// <summary>El casco toca a alguno del grupo.</summary>
        public bool IsTouchedByHull()
        {
            var center = Position;
            for (var i = 0; i < species.GroupSize; i++)
            {
                if (!entry.IsGone(i) && World.IsHullTouching(center + FaunaRules.FormationOffset(entry.Id, i, Now, species), Facing, species.Nose))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Quita del grupo a uno.</summary>
        public void Remove(int fish) => entry.Gone |= (byte)(1 << fish);

        /// <summary>Da el tramo por terminado donde está. El nodo en curso publica otro, como si hubiera llegado.</summary>
        public void CutLeg()
        {
            entry.To = Position;
            entry.Duration = (float)(Now - entry.StartTime);

            // Aparte: con el redondeo podría faltarle una pizca.
            isCut = true;
        }

        /// <summary>Publica un tramo desde donde está, por el hueco que necesita la especie.</summary>
        /// <inheritdoc cref="Swim(FishState, Vector3, float, float, float)"/>
        public void Swim(FishState state, Vector3 direction, float distance, float speed)
        {
            Swim(state, direction, distance, speed, species.Radius);
        }

        /// <summary>Publica un tramo desde donde está. Si el rumbo está cortado, toma el libre más parecido.</summary>
        /// <param name="state">Cómo se ve mientras lo recorre.</param>
        /// <param name="direction">Si es cero, uno al azar.</param>
        /// <param name="distance">Metros. Puede quedarse en menos.</param>
        /// <param name="speed">Metros por segundo.</param>
        /// <param name="radius">Metros. Hueco por el que pasa.</param>
        public void Swim(FishState state, Vector3 direction, float distance, float speed, float radius)
        {
            var from = Position;

            // Tras un tramo más estrecho puede estar pegado a algo que ahora no vería. Vuelve por donde ha venido,
            // y si ni así tiene sitio, sigue por el hueco estrecho.
            var isTight = radius > legRadius && !World.Paths.IsFree(from, radius);
            if (isTight && !hasTurnedBack)
            {
                hasTurnedBack = true;
                Publish(state, from, World.Paths.FindWayBack(from, entry.From, radius), speed);
                return;
            }

            hasTurnedBack = isTight;
            if (!isTight)
            {
                legRadius = radius;
            }

            var course = direction == Vector3.zero ? Random.onUnitSphere : direction.normalized;
            Publish(state, from, World.Paths.FindLeg(from, course, distance, legRadius, species.MinDepthIn(layer), layer.MaxDepth), speed);
        }

        /// <summary>Publica un tramo sin rodeos: si el rumbo está cortado, acaba con el morro en lo que lo corta.</summary>
        /// <param name="direction">No puede ser cero.</param>
        /// <inheritdoc cref="Swim(FishState, Vector3, float, float, float)"/>
        public void SwimStraight(FishState state, Vector3 direction, float distance, float speed, float radius)
        {
            var from = Position;
            legRadius = radius;
            hasTurnedBack = false;
            var end = World.Paths.FindStraightLeg(from, direction.normalized, species.Nose, distance, radius, species.MinDepthIn(layer), layer.MaxDepth);
            Publish(state, from, end, speed);
        }

        /// <summary>Publica que se queda quieto. Con objetivo, encarado a él.</summary>
        public void Hold(FishState state, float seconds)
        {
            var from = Position;
            Publish(state, from, from, 1f);
            entry.Duration = seconds;
            if (World.TryFindSwimmer(Target, out var target) && target != from)
            {
                Facing = (target - from).normalized;
            }
        }

        void Publish(FishState state, Vector3 from, Vector3 to, float speed)
        {
            entry.From = from;
            entry.To = to;
            entry.StartTime = Now;
            entry.Duration = Mathf.Max(Vector3.Distance(from, to) / speed, MinLegTime);
            entry.State = state;
            entry.TargetId = Target;
            entry.Charge = (byte)Charges;
            isCut = false;
            if (to != from)
            {
                Facing = Course;
            }
        }
    }
}
