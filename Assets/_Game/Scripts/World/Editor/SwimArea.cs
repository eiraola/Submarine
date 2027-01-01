using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Hasta dónde llega a nado quien viene de fuera de un lugar. Rellena una rejilla desde una esquina alta, donde solo hay agua.
    /// Las mallas de los pecios son huecas: un punto de dentro parece libre aunque no haya por dónde entrar.
    /// </summary>
    public sealed class SwimArea
    {
        // Metros. Menos que el radio del nadador: entre dos celdas no cabe una pared sin tocarla.
        const float Step = 0.25f;

        static readonly Vector3Int[] Sides =
        {
            Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        readonly HashSet<Vector3Int> reached = new HashSet<Vector3Int>();
        readonly PhysicsScene physics;
        readonly Collider[] touched = new Collider[1];
        readonly float radius, height;

        /// <param name="reach">Metros del centro a cada lado. Tiene que pasar de todo lo sólido.</param>
        /// <param name="top">Hasta qué altura se nada: por encima de todo.</param>
        /// <param name="radius">Del nadador, como su altura.</param>
        public SwimArea(PhysicsScene physics, float reach, float top, float radius, float height)
        {
            this.physics = physics;
            this.radius = radius;
            this.height = height;
            var limit = new Vector3Int(Mathf.CeilToInt(reach / Step), Mathf.CeilToInt(top / Step), Mathf.CeilToInt(reach / Step));
            var pending = new Queue<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            reached.Add(limit);
            pending.Enqueue(limit);
            while (pending.Count > 0)
            {
                var cell = pending.Dequeue();
                foreach (var side in Sides)
                {
                    var next = cell + side;
                    if (Mathf.Abs(next.x) > limit.x || Mathf.Abs(next.z) > limit.z || next.y < 0 || next.y > limit.y
                        || reached.Contains(next) || refused.Contains(next))
                    {
                        continue;
                    }

                    if (IsFree(ToFeet(next)))
                    {
                        reached.Add(next);
                        pending.Enqueue(next);
                    }
                    else
                    {
                        refused.Add(next);
                    }
                }
            }
        }

        /// <summary>Dónde puede tener los pies.</summary>
        public IEnumerable<Vector3> Feet
        {
            get
            {
                foreach (var cell in reached)
                {
                    yield return ToFeet(cell);
                }
            }
        }

        static Vector3 ToFeet(Vector3Int cell) => (Vector3)cell * Step;

        bool IsFree(Vector3 feet)
        {
            return physics.OverlapCapsule(feet + Vector3.up * radius, feet + Vector3.up * (height - radius), radius, touched,
                Physics.AllLayers, QueryTriggerInteraction.Ignore) == 0;
        }
    }
}
