using Submarine.Piloting;

namespace Submarine.Player
{
    /// <summary>
    /// Reglas de la inmersión y del embarque. Distancias y profundidades en metros; la superficie es la profundidad 0.
    /// </summary>
    public static class DiveRules
    {
        /// <param name="hatchToDock">Distancia horizontal de la escotilla al borde del muelle.</param>
        public static bool CanDock(float depth, float hatchToDock, VesselSettings settings)
        {
            return depth <= 0f && hatchToDock <= settings.DockRange;
        }

        /// <param name="playerToDockEdge">Distancia del jugador al punto del borde más cercano a la escotilla.</param>
        public static bool CanBoard(bool canDock, float playerToDockEdge, VesselSettings settings)
        {
            return canDock && playerToDockEdge <= settings.DockRange;
        }

        public static bool ShouldStart(bool diveActive, float depth, VesselSettings settings)
        {
            return !diveActive && depth >= settings.DiveStartDepth;
        }

        /// <summary>Al empezar, pasa a bordo quien esté fuera y cerca de la superficie, o por encima de ella.</summary>
        public static bool ShouldBringAboard(bool isAboard, float playerDepth, VesselSettings settings)
        {
            return !isAboard && playerDepth <= settings.DiveStartDepth;
        }

        public static bool ShouldEnd(bool diveActive, bool canDock)
        {
            return diveActive && canDock;
        }

        /// <summary>Submarino vacío al que nadie puede subir, sin nadie en el agua: toda la tripulación vuelve a la cabina.</summary>
        public static bool ShouldGatherCrew(int playersAboardOrInWater, bool canDock)
        {
            return playersAboardOrInWater == 0 && !canDock;
        }
    }
}
