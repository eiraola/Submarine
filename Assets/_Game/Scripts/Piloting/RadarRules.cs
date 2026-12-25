using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// Reglas del radar. Las profundidades van en metros y positivas hacia abajo.
    /// «offset» es el punto en el espacio del casco: X a estribor e Y a proa.
    /// </summary>
    public static class RadarRules
    {
        // Metros. Tamaño mínimo de un contacto mediano y de uno grande.
        const float MediumWidth = 10f;
        const float LargeWidth = 40f;

        /// <returns>Falso si no es un número finito.</returns>
        public static bool TryNormalizeDirection(float direction, out float normalized)
        {
            var isValid = float.IsFinite(direction);
            normalized = isValid ? Mathf.Repeat(direction, 360f) : 0f;
            return isValid;
        }

        /// <summary>El indicador de altura, positivo si el contacto está por encima. Las mitades se alejan del cero.</summary>
        public static int HeightValue(float vesselDepth, float contactDepth, RadarSettings settings)
        {
            // Mathf.Round llevaría las mitades al par.
            var difference = vesselDepth - contactDepth;
            var units = Mathf.FloorToInt(Mathf.Abs(difference) / settings.MetersPerUnit + 0.5f);
            return difference < 0f ? -units : units;
        }

        public static bool IsInVerticalRange(float vesselDepth, float contactDepth, RadarSettings settings)
        {
            return Mathf.Abs(vesselDepth - contactDepth) <= settings.VerticalRange;
        }

        /// <summary>Alcance horizontal y vertical, sin mirar la dirección ni la energía: lo que cumple un contacto para dibujarse.</summary>
        public static bool IsInRange(Vector2 offset, float vesselDepth, float contactDepth, RadarSettings settings)
        {
            return offset.magnitude <= settings.Range && IsInVerticalRange(vesselDepth, contactDepth, settings);
        }

        /// <summary>Hacia dónde está el punto. Grados respecto a la proa, positivos a la derecha.</summary>
        public static float Bearing(Vector2 offset) => Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;

        /// <param name="direction">Grados respecto a la proa, positivos a la derecha.</param>
        /// <param name="power">De 0 a 1. Reduce el alcance horizontal y la apertura.</param>
        public static bool IsDetected(Vector2 offset, float vesselDepth, float contactDepth, float direction,
            float power, RadarSettings settings)
        {
            if (offset.magnitude > settings.Range * power || !IsInVerticalRange(vesselDepth, contactDepth, settings))
            {
                return false;
            }

            return offset.magnitude < settings.CenterRadius
                || Mathf.Abs(Mathf.DeltaAngle(direction, Bearing(offset))) <= settings.BeamAngle * power / 2f;
        }

        /// <summary>Las brechas pertenecen a las dos capas.</summary>
        /// <param name="limit">Profundidad a la que empieza la segunda.</param>
        public static bool IsSameLayer(RadarShape shape, float vesselDepth, float contactDepth, float limit)
        {
            return shape == RadarShape.Ring || contactDepth < limit == vesselDepth < limit;
        }

        public static RadarSize SizeOf(float width)
        {
            return width < MediumWidth ? RadarSize.Small
                : width < LargeWidth ? RadarSize.Medium
                : RadarSize.Large;
        }

        /// <summary>De 1 a 0. En 0 ya ha caducado.</summary>
        /// <param name="age">Segundos desde que se detectó.</param>
        public static float Opacity(double age, RadarSettings settings)
        {
            return Mathf.Clamp01((float)(settings.ContactLife - age) / settings.ContactFade);
        }

        /// <summary>El límite no cuenta como dentro.</summary>
        public static bool IsBeaconInRange(float vesselDepth, float beaconDepth, RadarSettings settings)
        {
            return Mathf.Abs(vesselDepth - beaconDepth) < settings.BeaconVerticalRange;
        }
    }
}
