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

        [Tooltip("Z de popa (X) y de proa (Y) de cada sala, en metros y en el orden de Room. El tabique va entre una y la siguiente.")]
        [SerializeField] Vector2[] rooms =
        {
            new Vector2(-0.9f, 4.9f),
            new Vector2(-6.9f, -1.1f),
            new Vector2(-10.9f, -7.1f),
            new Vector2(-14.9f, -11.1f),
            new Vector2(-20.9f, -15.1f),
            new Vector2(-24.9f, -21.1f)
        };

        [Tooltip("Volumen de todas las salas con sus paredes, en el espacio del casco. Por popa sale de la caja de choque.")]
        [SerializeField] Bounds interior = new Bounds(new Vector3(0f, 0.75f, -9.55f), new Vector3(5.2f, 4.5f, 31.3f));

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

        [Tooltip("Metros, de arriba abajo: techo (X) y fondo (Y) de cada capa. Entre una y la siguiente hay un túnel.")]
        [SerializeField] Vector2[] layers =
        {
            new Vector2(0f, 500f),
            new Vector2(680f, 1680f),
            new Vector2(1860f, 3860f),
            new Vector2(4040f, 6040f)
        };

        [Tooltip("Metros por encima del techo de una capa a los que se pasa a ella, dentro del túnel: desde ahí no se ve ninguna de las dos.")]
        [SerializeField, Min(0f)] float layerChangeRise = 90f;

        [Header("A bordo")]
        [Tooltip("Metros. Distancia máxima al asiento y a la escotilla para usarlos.")]
        [SerializeField, Min(0f)] float interactRange = 2f;

        [Tooltip("Metros que el anfitrión añade a los límites del jugador, porque ve su posición con retraso.")]
        [SerializeField, Min(0f)] float latencyMargin = 0.5f;

        [Header("Profundidad y estaciones")]
        [Tooltip("El primero es el nivel 1, con el que se empieza.")]
        [SerializeField] DepthLevel[] depthLevels =
        {
            new DepthLevel(500f, 0),
            new DepthLevel(1000f, 1000)
        };

        [Tooltip("En el orden de Station.")]
        [SerializeField] int[] stationPrices = { 500, 500, 500 };

        [Header("Periscopio")]
        [Tooltip("Metros. Distancia máxima de los ojos al periscopio para usarlo.")]
        [SerializeField, Min(0f)] float periscopeRange = 2.5f;

        [Tooltip("Metros, en el espacio del casco y con la vista superior. La inferior, con la altura al revés. Dentro de la caja de choque: ahí nunca hay roca.")]
        [SerializeField] Vector3 periscopeEye = new Vector3(0f, 1.9f, 2.9f);

        [Tooltip("Grados que se inclina la vista hacia fuera del casco: arriba en la superior y abajo en la inferior.")]
        [SerializeField, Range(0f, 85f)] float periscopeOuterPitch = 80f;

        [Tooltip("Grados que se inclina hacia el casco.")]
        [SerializeField, Range(0f, 85f)] float periscopeInnerPitch = 20f;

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

        /// <summary>La posición 0 es el nivel 1.</summary>
        public IReadOnlyList<DepthLevel> DepthLevels => depthLevels;

        /// <summary>En el orden de <see cref="Station"/>.</summary>
        public IReadOnlyList<int> StationPrices => stationPrices;

        /// <summary>m/s.</summary>
        public float StopSpeed => stopSpeedKmh / KmhPerMetersPerSecond;
        public float MaxTurnSpeed => maxTurnSpeed;
        public float TurnAcceleration => turnAcceleration;
        public float StopTurnSpeed => stopTurnSpeed;
        public float MaxVerticalSpeed => maxVerticalSpeed;
        public float VerticalAcceleration => verticalAcceleration;
        public Vector3 HullSize => hullSize;
        public Bounds Interior => interior;
        public float DiveStartDepth => diveStartDepth;
        public float DockRange => dockRange;
        public float DockAssistRange => dockAssistRange;
        public float DockAssistDepth => dockAssistDepth;
        public float DockControlsLock => dockControlsLock;
        public float SecondLayerDepth => secondLayerDepth;
        public float InteractRange => interactRange;
        public float LatencyMargin => latencyMargin;
        public float PeriscopeRange => periscopeRange;
        public int MaxEnergy => maxEnergy;

        /// <summary>La capa de esta profundidad, desde 0. En un túnel se cambia cerca de la boca de abajo.</summary>
        public int LayerAt(float depth)
        {
            var layer = 0;
            while (layer < layers.Length - 1 && depth >= StartOf(layer + 1))
            {
                layer++;
            }

            return layer;
        }

        /// <summary>La capa en cuyo origen hay que estar. Cerca del límite, a menos de ese margen, sigue la actual.</summary>
        public int OriginLayerAt(float depth, int current, float margin) => Mathf.Clamp(current, LayerAt(depth - margin), LayerAt(depth + margin));

        /// <summary>Altura del mar que deja el centro de la capa en el origen de Unity. En la primera, 0: ahí está el muelle.</summary>
        /// <param name="margin">El de <see cref="OriginLayerAt"/>.</param>
        public float OriginHeightOf(int layer, float margin)
        {
            if (layer == 0)
            {
                return 0f;
            }

            var end = layer == layers.Length - 1 ? layers[layer].y : StartOf(layer + 1) + margin;
            return Mathf.Ceil((StartOf(layer) - margin + end) / 2f);
        }

        float StartOf(int layer) => layers[layer].x - layerChangeRise;

        /// <summary>En el orden de <see cref="EnergySystem"/>.</summary>
        public IReadOnlyList<EnergySystemData> EnergySystems => energySystems;

        /// <summary>La sala de esta Z del casco, que es también la de la copia de la cabina. El límite es el centro del tabique.</summary>
        public Room RoomAt(float z)
        {
            for (var i = 0; i < rooms.Length - 1; i++)
            {
                if (z > (rooms[i].x + rooms[i + 1].y) / 2f)
                {
                    return (Room)i;
                }
            }

            return (Room)(rooms.Length - 1);
        }

        /// <summary>Z de popa (X) y de proa (Y).</summary>
        public Vector2 RangeOf(Room room) => rooms[(int)room];

        /// <summary>Desde dónde se mira por el periscopio, en el espacio del casco.</summary>
        public Vector3 PeriscopeEye(bool isBelow)
        {
            return isBelow ? new Vector3(periscopeEye.x, -periscopeEye.y, periscopeEye.z) : periscopeEye;
        }

        /// <summary>Grados mínimos (X) y máximos (Y). Los positivos miran hacia abajo.</summary>
        public Vector2 PeriscopePitch(bool isBelow)
        {
            return isBelow ? new Vector2(-periscopeInnerPitch, periscopeOuterPitch) : new Vector2(-periscopeOuterPitch, periscopeInnerPitch);
        }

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
