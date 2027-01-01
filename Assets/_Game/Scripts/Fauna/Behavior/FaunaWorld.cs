using System.Collections.Generic;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Un jugador vivo en el agua.</summary>
    public readonly struct Swimmer
    {
        public readonly ulong Id;

        /// <summary>Del centro del cuerpo.</summary>
        public readonly Vector3 Position;

        public Swimmer(ulong id, Vector3 position)
        {
            Id = id;
            Position = position;
        }
    }

    /// <summary>Lo que todos los peces saben del mundo. Solo en el anfitrión, que lo pone al día antes de que decidan.</summary>
    public sealed class FaunaWorld
    {
        readonly IReadOnlyList<FishBrain> brains;

        /// <param name="brains">Los que hay en el agua. La lista puede cambiar después.</param>
        public FaunaWorld(FishPaths paths, IReadOnlyList<FishBrain> brains)
        {
            Paths = paths;
            this.brains = brains;
        }

        public FishPaths Paths { get; }

        /// <summary>Reloj de red.</summary>
        public double Now { get; set; }
        public List<Swimmer> Swimmers { get; } = new List<Swimmer>();

        /// <summary>Por fuera de la puerta de cada base con tesoro que tiene a alguien dentro. Atrae como un nadador, pero no se ataca.</summary>
        public List<Vector3> Doors { get; } = new List<Vector3>();

        /// <summary>Los cebos que aún duran.</summary>
        public List<BaitEntry> Baits { get; } = new List<BaitEntry>();

        /// <summary>Del centro del submarino.</summary>
        public Vector3 Hull { get; set; }
        public Quaternion HullRotation { get; set; } = Quaternion.identity;

        /// <summary>Metros: ancho, alto y largo.</summary>
        public Vector3 HullSize { get; set; }

        /// <summary>m/s.</summary>
        public Vector3 HullVelocity { get; set; }

        /// <summary>El punto del casco más cercano. El mismo, si está dentro.</summary>
        public Vector3 ClosestHullPoint(Vector3 point)
        {
            var hull = new Bounds(Vector3.zero, HullSize);
            return Hull + HullRotation * hull.ClosestPoint(Quaternion.Inverse(HullRotation) * (point - Hull));
        }

        /// <summary>El mismo punto o, si queda a menos de esos metros del casco, sacado hasta ellos.</summary>
        public Vector3 KeepOffHull(Vector3 point, float meters)
        {
            var outward = point - ClosestHullPoint(point);
            if (meters <= 0f || outward.magnitude >= meters)
            {
                return point;
            }

            // Dentro del casco no hay un lado: sale alejándose de su centro.
            if (outward == Vector3.zero)
            {
                var fromCenter = point == Hull ? Vector3.up : (point - Hull).normalized;
                point = Hull + fromCenter * HullSize.magnitude;
            }

            var closest = ClosestHullPoint(point);
            return closest + (point - closest).normalized * meters;
        }

        /// <summary>El casco toca a un pez, del morro a la cola.</summary>
        /// <param name="facing">De longitud 1.</param>
        /// <param name="nose">Metros del centro al morro, y a la cola.</param>
        public bool IsHullTouching(Vector3 fish, Vector3 facing, float nose)
        {
            var toHull = Quaternion.Inverse(HullRotation);
            var body = new Ray(toHull * (fish - facing * nose - Hull), toHull * facing);
            return new Bounds(Vector3.zero, HullSize).IntersectRay(body, out var distance) && distance <= 2f * nose;
        }

        /// <summary>Otro pez ya va a por él.</summary>
        /// <param name="fishId">El que pregunta, que no cuenta.</param>
        public bool IsHunted(ulong swimmerId, ushort fishId)
        {
            // Sin foreach: recorrer una interfaz reserva memoria.
            for (var i = 0; i < brains.Count; i++)
            {
                if (brains[i].Target == swimmerId && brains[i].Entry.Id != fishId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>El nadador o la puerta más cercanos. Si no hay ninguno, el submarino.</summary>
        public Vector3 FindNearestPrey(Vector3 position)
        {
            var nearest = Hull;
            var distance = float.PositiveInfinity;
            foreach (var swimmer in Swimmers)
            {
                var separation = Vector3.Distance(swimmer.Position, position);
                if (separation < distance)
                {
                    distance = separation;
                    nearest = swimmer.Position;
                }
            }

            foreach (var door in Doors)
            {
                var separation = Vector3.Distance(door, position);
                if (separation < distance)
                {
                    distance = separation;
                    nearest = door;
                }
            }

            return nearest;
        }

        /// <returns>Falso si se ha acabado.</returns>
        public bool TryFindBait(ushort id, out Vector3 position)
        {
            foreach (var bait in Baits)
            {
                if (bait.Id == id)
                {
                    position = bait.Position;
                    return true;
                }
            }

            position = default;
            return false;
        }

        /// <returns>Falso si ha muerto, ha salido del agua o se ha ido.</returns>
        public bool TryFindSwimmer(ulong id, out Vector3 position)
        {
            foreach (var swimmer in Swimmers)
            {
                if (swimmer.Id == id)
                {
                    position = swimmer.Position;
                    return true;
                }
            }

            position = default;
            return false;
        }
    }
}
