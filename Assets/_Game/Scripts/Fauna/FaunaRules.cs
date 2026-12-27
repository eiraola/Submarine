using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Cálculos de la fauna, sin estado ni física.</summary>
    public static class FaunaRules
    {
        // Grados entre un grupo y el siguiente, para que no queden todos colocados igual.
        const float GroupTurn = 137.5f;

        // Parte de la separación que sube o baja cada pez, como mucho.
        const float HeightShare = 0.3f;

        // Grados que se abre el rumbo cada dos intentos, uno a cada lado.
        const float CourseStep = 30f;

        // m/s. Más despacio, el casco no lleva un camino del que apartarse.
        const float StillHullSpeed = 0.5f;

        // Metros a un lado de su camino. Con menos, está justo delante y los dos lados valen igual.
        const float MinSideOffset = 0.1f;

        // Metros. Medio grosor de un pez, el mismo hueco por el que embiste.
        const float BodyRadius = 0.3f;

        // Metros sobre los pies de un jugador.
        const float BodyCenterHeight = 0.9f;

        public static Vector3 BodyCenter(Vector3 feet) => feet + Vector3.up * BodyCenterHeight;

        /// <summary>Si un jugador puede recibir un golpe, según el anfitrión.</summary>
        /// <param name="isArriving">Le está llegando un traslado.</param>
        /// <param name="isProtected">Acaba de recibir otro.</param>
        public static bool CanBeHit(bool isAlive, bool isAboard, bool isInWater, bool isArriving, bool isProtected)
        {
            return isAlive && !isAboard && isInWater && !isArriving && !isProtected;
        }

        /// <summary>Metros de un jugador a la línea que recorre el morro.</summary>
        /// <param name="nose">Metros del centro del pez a su morro.</param>
        public static float DistanceToCharge(FishEntry leg, float nose, Vector3 body)
        {
            var course = (leg.To - leg.From).normalized;
            var length = Vector3.Distance(leg.From, leg.To) + nose;
            var nearest = leg.From + course * Mathf.Clamp(Vector3.Dot(body - leg.From, course), 0f, length);
            return Vector3.Distance(body, nearest);
        }

        /// <summary>Grupos de atunes a esta profundidad. Las mitades, hacia arriba.</summary>
        /// <param name="points">X: profundidad, de menor a mayor. Y: grupos.</param>
        public static int CountAt(IReadOnlyList<Vector2> points, float depth)
        {
            var count = points[0].y;
            for (var i = 1; i < points.Count; i++)
            {
                if (depth > points[i - 1].x)
                {
                    count = Mathf.Lerp(points[i - 1].y, points[i].y,
                        Mathf.InverseLerp(points[i - 1].x, points[i].x, depth));
                }
            }

            return Mathf.FloorToInt(count + 0.5f);
        }

        /// <summary>El tramo de tiburones a esta profundidad.</summary>
        /// <param name="tiers">De menor a mayor profundidad.</param>
        public static SharkTier TierAt(IReadOnlyList<SharkTier> tiers, float depth)
        {
            var index = tiers.Count - 1;
            while (index > 0 && depth < tiers[index].FromDepth)
            {
                index--;
            }

            return tiers[index];
        }

        /// <summary>
        /// Dónde va un pez respecto al centro de su grupo: en corro, a distintas alturas y con un vaivén lento. Igual en todos los equipos.
        /// </summary>
        /// <param name="index">Desde 0.</param>
        /// <param name="time">Reloj de red.</param>
        public static Vector3 FormationOffset(ushort id, int index, double time, FishBehavior species)
        {
            if (species.GroupSize == 1)
            {
                return Vector3.zero;
            }

            var step = 360f / species.GroupSize;
            var ring = species.Spacing / (2f * Mathf.Sin(step / 2f * Mathf.Deg2Rad));
            var height = Mathf.Sin(2f * step * index * Mathf.Deg2Rad) * species.Spacing * HeightShare;
            var offset = Quaternion.Euler(0f, id * GroupTurn + step * index, 0f) * new Vector3(0f, height, ring);

            // El resto va antes de pasar a float: con el reloj avanzado perdería precisión.
            var turn = (float)(time % species.SwayTime / species.SwayTime) * 360f + step * index;
            return offset + Quaternion.Euler(turn, 0f, 0f) * Vector3.up * species.SwayDistance;
        }

        /// <summary>Si un grupo a esta distancia de la cámara necesita sus peces. Los que ya tiene los conserva un poco más lejos.</summary>
        /// <param name="distance">Metros hasta su centro.</param>
        public static bool NeedsViews(bool hasViews, float distance, FaunaSettings settings, FishBehavior species)
        {
            return distance <= settings.DrawDistance + species.Radius + (hasViews ? settings.DrawMargin : 0f);
        }

        /// <summary>
        /// Si un pez puede verse. La niebla no mide la distancia, sino la profundidad de cámara: en las esquinas se ve más lejos.
        /// </summary>
        /// <param name="offset">Metros, de la cámara al pez.</param>
        /// <param name="forward">Hacia dónde mira la cámara, de longitud 1.</param>
        public static bool IsVisible(Vector3 offset, Vector3 forward, FaunaSettings settings, FishBehavior species)
        {
            var depth = Vector3.Dot(offset, forward);
            return depth >= -species.Nose && depth <= settings.DrawDepth
                && offset.sqrMagnitude <= settings.DrawDistance * settings.DrawDistance;
        }

        /// <summary>Hacia dónde se aparta un pez del casco: a su lado del camino o, si está quieto, en línea recta.</summary>
        /// <param name="offset">Del centro del casco al pez.</param>
        /// <param name="velocity">Del casco, en m/s.</param>
        /// <returns>De longitud 1. Cero si están en el mismo punto y el casco no se mueve.</returns>
        public static Vector3 DirectionOffPath(Vector3 offset, Vector3 velocity)
        {
            if (velocity.magnitude < StillHullSpeed)
            {
                return offset.normalized;
            }

            var side = Vector3.ProjectOnPlane(offset, velocity);
            if (side.magnitude < MinSideOffset)
            {
                side = Vector3.Cross(Vector3.up, velocity);
            }

            // Subiendo o bajando a plomo tampoco hay un lado.
            return side.magnitude < MinSideOffset ? Vector3.right : side.normalized;
        }

        /// <summary>La mitad de la caja que ocupa un pez, para apartarlo del casco.</summary>
        /// <param name="facing">En los ejes del casco, de longitud 1.</param>
        /// <param name="nose">Metros del centro al morro, y a la cola.</param>
        public static Vector3 HalfSizeOf(Vector3 facing, float nose)
        {
            return new Vector3(Mathf.Abs(facing.x), Mathf.Abs(facing.y), Mathf.Abs(facing.z)) * nose + Vector3.one * BodyRadius;
        }

        /// <summary>El rumbo de cada intento: primero el pedido y después cada vez más abiertos, a un lado y al otro.</summary>
        /// <param name="attempt">0, el pedido. Con 12 da la vuelta entera.</param>
        public static Vector3 CourseOf(Vector3 direction, int attempt)
        {
            // Sobre su propio eje: también abre un rumbo vertical.
            var angle = (attempt + 1) / 2 * CourseStep * (attempt % 2 == 0 ? 1f : -1f);
            return Quaternion.LookRotation(direction) * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        }

        /// <summary>Metros que se pueden recorrer en este rumbo sin salirse de estas alturas.</summary>
        /// <param name="course">De longitud 1.</param>
        public static float LimitByHeight(float height, Vector3 course, float distance, float lowest, float highest)
        {
            if (course.y == 0f)
            {
                return distance;
            }

            var room = course.y > 0f ? highest - height : height - lowest;
            return Mathf.Clamp(room / Mathf.Abs(course.y), 0f, distance);
        }
    }
}
