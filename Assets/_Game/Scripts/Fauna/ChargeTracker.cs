using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Si el morro que embiste ha adelantado al jugador de este equipo, y a qué distancia. Una medida por embestida, igual con cualquier FPS.
    /// </summary>
    public sealed class ChargeTracker
    {
        // Metros. Contra una pared, el morro se para justo antes que el centro de quien está pegado a ella.
        const float EndTolerance = 0.5f;

        double legStart = double.NegativeInfinity;
        bool isDone;

        // Los del fotograma anterior. Metros que le faltaban al morro para llegar a su altura.
        float lastAhead;
        Vector3 lastBody;

        /// <summary>Cada fotograma mientras embiste, y también antes de cambiar de tramo: si no, se perdería el final.</summary>
        /// <param name="now">Reloj de red.</param>
        /// <param name="nose">Metros del centro del pez a su morro.</param>
        /// <param name="body">El centro del jugador.</param>
        /// <param name="distance">Metros del jugador a la línea del morro cuando este pasa.</param>
        /// <returns>Cierto una sola vez, al pasar.</returns>
        public bool TryPass(FishEntry leg, double now, float nose, Vector3 body, out float distance)
        {
            distance = 0f;
            var course = (leg.To - leg.From).normalized;
            if (leg.StartTime != legStart)
            {
                legStart = leg.StartTime;
                lastBody = body;
                lastAhead = Vector3.Dot(body - leg.From, course) - nose;

                // Ya estaba detrás del morro.
                isDone = lastAhead <= 0f;
            }

            if (isDone)
            {
                return false;
            }

            var ahead = Vector3.Dot(body - leg.PositionAt(now), course) - nose;
            isDone = ahead <= 0f || now >= leg.EndTime;
            if (ahead > (isDone ? EndTolerance : 0f))
            {
                lastBody = body;
                lastAhead = ahead;
                return false;
            }

            // Dónde estaba al pasar, entre los dos fotogramas.
            var crossing = Vector3.Lerp(lastBody, body, Mathf.InverseLerp(lastAhead, ahead, 0f));
            distance = Vector3.ProjectOnPlane(crossing - leg.From, course).magnitude;
            return true;
        }
    }
}
