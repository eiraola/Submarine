using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Valores editables del submarino. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Vessel Settings", fileName = "VesselSettings")]
    public sealed class VesselSettings : ScriptableObject
    {
        public const float KmhPerMetersPerSecond = 3.6f;

        [Header("Avance y retroceso")]
        [Tooltip("El primero es el nivel 1, con el que se empieza.")]
        [SerializeField] SpeedLevel[] speedLevels =
        {
            new SpeedLevel(50f, 2f, 0),
            new SpeedLevel(70f, 2.8f, 1000)
        };

        [Tooltip("km/h. Al soltar la tecla por debajo de este valor, se para.")]
        [SerializeField, Min(0f)] float stopSpeedKmh = 2f;

        [Header("Giro")]
        [Tooltip("Grados por segundo.")]
        [SerializeField, Min(0f)] float maxTurnSpeed = 20f;

        [Tooltip("Grados por segundo al cuadrado, al acelerar y al frenar.")]
        [SerializeField, Min(0f)] float turnAcceleration = 10f;

        [Tooltip("Grados por segundo. Al soltar la tecla por debajo de este valor, deja de girar.")]
        [SerializeField, Min(0f)] float stopTurnSpeed = 3f;

        [Header("Vertical")]
        [Tooltip("m/s, igual al subir y al bajar.")]
        [SerializeField, Min(0f)] float maxVerticalSpeed = 10f;

        [Tooltip("m/s², al acelerar y al frenar.")]
        [SerializeField, Min(0f)] float verticalAcceleration = 3.3f;

        [Header("Casco")]
        [Tooltip("Metros: ancho, alto y largo.")]
        [SerializeField] Vector3 hullSize = new Vector3(4f, 4f, 12f);

        [Header("Inmersión")]
        [Tooltip("Metros. La inmersión empieza a esta profundidad y reúne a quien esté a ella o más arriba.")]
        [SerializeField, Min(0f)] float diveStartDepth = 10f;

        [Tooltip("Metros. Distancia máxima al borde del muelle, para la escotilla y para quien embarca.")]
        [SerializeField, Min(0f)] float dockRange = 3f;

        [Tooltip("Metros en horizontal, del centro del casco a su sitio de atraque, para colocarlo con una tecla.")]
        [SerializeField, Min(0f)] float dockAssistRange = 15f;

        [Tooltip("Metros. Profundidad máxima para colocarlo con esa tecla.")]
        [SerializeField, Min(0f)] float dockAssistDepth = 2f;

        [Tooltip("Segundos sin responder a los mandos tras colocarse.")]
        [SerializeField, Min(0f)] float dockControlsLock = 1f;

        [Tooltip("Metros. Salida inferior de las brechas: de aquí hacia abajo es la segunda capa.")]
        [SerializeField, Min(0f)] float secondLayerDepth = 520f;

        [Header("A bordo")]
        [Tooltip("Metros. Distancia máxima al asiento y a la escotilla para usarlos.")]
        [SerializeField, Min(0f)] float interactRange = 2f;

        [Tooltip("Metros que el anfitrión añade a los límites del jugador, porque ve su posición con retraso.")]
        [SerializeField, Min(0f)] float latencyMargin = 0.5f;

        [Header("Energía")]
        [Tooltip("Unidades a repartir entre todos los sistemas.")]
        [SerializeField, Min(0)] int maxEnergy = 15;

        [Tooltip("En el orden de EnergySystem. El movimiento necesita una demanda por nivel de velocidad.")]
        [SerializeField] EnergySystemData[] energySystems =
        {
            new EnergySystemData("Movimiento", new[] { 8, 10 }, 6),
            new EnergySystemData("Radar", new[] { 8 }, 6),
            new EnergySystemData("Escudos", new[] { 4 }, 3)
        };

        /// <summary>La posición 0 es el nivel 1.</summary>
        public IReadOnlyList<SpeedLevel> SpeedLevels => speedLevels;

        /// <summary>m/s.</summary>
        public float StopSpeed => stopSpeedKmh / KmhPerMetersPerSecond;
        public float MaxTurnSpeed => maxTurnSpeed;
        public float TurnAcceleration => turnAcceleration;
        public float StopTurnSpeed => stopTurnSpeed;
        public float MaxVerticalSpeed => maxVerticalSpeed;
        public float VerticalAcceleration => verticalAcceleration;
        public Vector3 HullSize => hullSize;
        public float DiveStartDepth => diveStartDepth;
        public float DockRange => dockRange;
        public float DockAssistRange => dockAssistRange;
        public float DockAssistDepth => dockAssistDepth;
        public float DockControlsLock => dockControlsLock;
        public float SecondLayerDepth => secondLayerDepth;
        public float InteractRange => interactRange;
        public float LatencyMargin => latencyMargin;
        public int MaxEnergy => maxEnergy;

        /// <summary>En el orden de <see cref="EnergySystem"/>.</summary>
        public IReadOnlyList<EnergySystemData> EnergySystems => energySystems;

        /// <summary>Unidades para el 100 %, que son también su tope. Solo la del movimiento cambia con el nivel.</summary>
        /// <param name="speedLevel">Desde 1.</param>
        public int DemandOf(EnergySystem system, int speedLevel)
        {
            var level = system == EnergySystem.Movement ? speedLevel : 1;
            return energySystems[(int)system].Demands[level - 1];
        }

        /// <summary>El reparto de una partida nueva.</summary>
        public EnergyAllocation CreateStartEnergy()
        {
            var units = new int[energySystems.Length];
            for (var i = 0; i < units.Length; i++)
            {
                units[i] = energySystems[i].Start;
            }

            return new EnergyAllocation(units);
        }

        /// <summary>Falso también si no hay reparto. Todo a cero es válido.</summary>
        public bool IsEnergyValid(IReadOnlyList<int> units, int speedLevel)
        {
            if (units == null || units.Count != energySystems.Length)
            {
                return false;
            }

            var total = 0;
            for (var i = 0; i < units.Count; i++)
            {
                if (units[i] < 0 || units[i] > DemandOf((EnergySystem)i, speedLevel))
                {
                    return false;
                }

                total += units[i];
            }

            return total <= maxEnergy;
        }
    }
}
