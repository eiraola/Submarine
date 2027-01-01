using System.Collections.Generic;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Por dónde puede pasar un pez y dónde puede aparecer. Solo en el anfitrión.</summary>
    public sealed class FishPaths
    {
        const int MaxTurns = 12;
        const int SpawnAttempts = 10;

        // Metros que quedan siempre hasta un sólido: SphereCast no ve aquello con lo que ya se solapa.
        const float ContactMargin = 0.05f;

        // Metros que avanza cada vez al buscar sitio.
        const float RoomStep = 0.25f;

        // En radios. Con seis direcciones, una superficie que toca el pez queda como mucho a 1,73.
        const float WayOutReach = 2f;

        static readonly Vector3[] Sides =
        {
            Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
        };

        readonly LayerMask solids, terrain;
        readonly Collider[] touched = new Collider[1];

        /// <param name="solids">Lo que un pez no puede atravesar, incluidas las zonas prohibidas.</param>
        /// <param name="terrain">Lo que separa dos aguas: sin zonas prohibidas.</param>
        public FishPaths(LayerMask solids, LayerMask terrain)
        {
            this.solids = solids;
            this.terrain = terrain;
        }

        /// <summary>El final de un tramo recto libre en ese rumbo. Si está cortado, en el más parecido que no lo esté o en el más largo.</summary>
        /// <param name="direction">No puede ser cero.</param>
        /// <param name="minDepth">Metros. Ni el tramo ni el radio salen de estas profundidades.</param>
        public Vector3 FindLeg(Vector3 from, Vector3 direction, float distance, float radius, float minDepth, float maxDepth)
        {
            // El casco o un portal nuevo se le han echado encima.
            if (Physics.OverlapSphereNonAlloc(from, radius, touched, solids, QueryTriggerInteraction.Collide) > 0)
            {
                direction = FindWayOut(from, touched[0], radius);
                if (touched[0] is MeshCollider)
                {
                    return LeaveMesh(from, direction, distance, radius, minDepth, maxDepth);
                }
            }

            var end = from;
            var longest = 0f;
            for (var attempt = 0; attempt <= MaxTurns && longest < distance; attempt++)
            {
                var course = FaunaRules.CourseOf(direction, attempt);
                var free = MeasureFree(from, course, distance, radius, minDepth, maxDepth);
                if (free > longest)
                {
                    longest = free;
                    end = from + course * free;
                }
            }

            return end;
        }

        /// <summary>El final de un tramo recto, sin probar otros rumbos. Lo primero que toca es el morro.</summary>
        /// <param name="course">De longitud 1.</param>
        /// <param name="nose">Metros desde el centro.</param>
        public Vector3 FindStraightLeg(Vector3 from, Vector3 course, float nose, float distance, float radius, float minDepth, float maxDepth)
        {
            // Desde el centro: si el morro ya toca algo, desde él no se vería.
            var free = MeasureFree(from, course, nose + distance, radius, minDepth, maxDepth);
            return from + course * Mathf.Max(0f, free - nose);
        }

        /// <summary>El primer punto con sitio al volver por donde ha venido. Si no hay ninguno, donde empezó.</summary>
        public Vector3 FindWayBack(Vector3 from, Vector3 start, float radius) => FindRoom(from, start, radius);

        // El primer punto con sitio entre los dos, sin contar el primero. Si no hay ninguno, el último.
        Vector3 FindRoom(Vector3 from, Vector3 to, float radius)
        {
            var length = Vector3.Distance(from, to);
            for (var distance = RoomStep; distance < length; distance += RoomStep)
            {
                var point = Vector3.MoveTowards(from, to, distance);
                if (IsFree(point, radius))
                {
                    return point;
                }
            }

            return to;
        }

        public bool IsFree(Vector3 point, float radius) => !Physics.CheckSphere(point, radius, solids, QueryTriggerInteraction.Collide);

        /// <summary>Nada corta la línea y los dos puntos están entre estas profundidades.</summary>
        public bool IsClear(Vector3 from, Vector3 to, float minDepth, float maxDepth)
        {
            return Mathf.Max(from.y, to.y) <= SeaLevel.HeightAt(minDepth) && Mathf.Min(from.y, to.y) >= SeaLevel.HeightAt(maxDepth)
                && !Physics.Linecast(from, to, solids, QueryTriggerInteraction.Collide);
        }

        float MeasureFree(Vector3 from, Vector3 course, float distance, float radius, float minDepth, float maxDepth)
        {
            var free = FaunaRules.LimitByHeight(from.y, course, distance,
                SeaLevel.HeightAt(maxDepth) + radius, SeaLevel.HeightAt(minDepth) - radius);
            return Physics.SphereCast(from, radius, course, out var hit, free + ContactMargin, solids, QueryTriggerInteraction.Collide)
                ? Mathf.Max(0f, hit.distance - ContactMargin)
                : free;
        }

        Vector3 FindWayOut(Vector3 from, Collider solid, float radius)
        {
            // ClosestPoint no admite las mallas del terreno.
            if (solid is MeshCollider)
            {
                return FindNearestNormal(from, WayOutReach * radius);
            }

            var outward = from - solid.ClosestPoint(from);
            return outward == Vector3.zero ? from - solid.bounds.center : outward;
        }

        // SphereCast no ve la malla que ya se toca, ni otra ladera suya: primero, hasta donde cabe, y desde ahí sí la ve.
        Vector3 LeaveMesh(Vector3 from, Vector3 outward, float distance, float radius, float minDepth, float maxDepth)
        {
            var room = FindRoom(from, from + outward * distance, radius);
            if (!IsFree(room, radius) || Physics.Linecast(from, room, solids))
            {
                // Una grieta más estrecha que él. Lo libre al otro lado de una malla es roca.
                room = FindRoom(from, from + Vector3.up * distance, radius);
                return Physics.Linecast(from, room, solids) ? from : room;
            }

            return room + outward * MeasureFree(room, outward, distance - Vector3.Distance(from, room), radius, minDepth, maxDepth);
        }

        // Hacia dónde mira la superficie más cercana. Si no se ve ninguna, el pez está dentro de la roca: hacia arriba.
        Vector3 FindNearestNormal(Vector3 from, float reach)
        {
            var normal = Vector3.up;
            foreach (var direction in Sides)
            {
                if (Physics.Raycast(from, direction, out var hit, reach, solids, QueryTriggerInteraction.Collide))
                {
                    reach = hit.distance;
                    normal = hit.normal;
                }
            }

            return normal;
        }

        /// <summary>Un sitio libre en la capa del jugador, a la distancia pedida de él y lejos de todos los vivos.</summary>
        /// <param name="anchor">El jugador, o el submarino si va a bordo.</param>
        /// <param name="velocity">Del submarino, en m/s: si avanza, el sitio queda por delante. Cero, en cualquier dirección.</param>
        public bool TryFindSpawn(Vector3 anchor, IReadOnlyList<Vector3> living, FaunaLayer layer, FishBehavior species,
            FaunaSettings settings, out Vector3 point, Vector3 velocity = default)
        {
            var radius = Mathf.Max(species.Radius, settings.SpawnClearance);

            // Hasta el pez más cercano, no hasta el centro: a menos se lo ve aparecer junto al borde de la pantalla.
            var minDistance = layer.MinSpawnDistance + species.Radius;
            for (var attempt = 0; attempt < SpawnAttempts; attempt++)
            {
                // La mitad de los intentos, por delante y el resto, en cualquier dirección: con roca, fondo o el límite de la capa
                // en el rumbo, el cono no da sitio y el submarino se quedaría sin peces.
                var ahead = attempt < SpawnAttempts / 2 ? velocity : Vector3.zero;
                var direction = FaunaRules.SpawnDirection(Random.onUnitSphere, ahead, settings.AheadSpeed, settings.AheadAngle,
                    new Vector2(Random.value, Random.value));
                point = anchor + direction * Random.Range(minDistance, layer.MaxSpawnDistance);

                // La línea sale del jugador porque la física no ve las caras traseras. Descarta el otro lado de la roca y fuera del mapa.
                var depth = SeaLevel.DepthOf(point);
                if (depth >= species.MinDepthIn(layer) + radius && depth <= layer.MaxDepth - radius
                    && !IsSeen(living, point, species.Radius, layer)
                    && IsFree(point, radius)
                    && !Physics.Linecast(anchor, point, terrain, QueryTriggerInteraction.Ignore))
                {
                    return true;
                }
            }

            point = default;
            return false;
        }

        /// <summary>Si algún vivo puede verlo, según lo lejos que se ve en la capa.</summary>
        /// <param name="radius">Metros del centro del grupo a su pez más alejado.</param>
        public static bool IsSeen(IReadOnlyList<Vector3> living, Vector3 center, float radius, FaunaLayer layer)
        {
            var distance = layer.MinSpawnDistance + radius;
            for (var i = 0; i < living.Count; i++)
            {
                if ((living[i] - center).sqrMagnitude <= distance * distance)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
