using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// Números del mapa. Solo lectura durante la partida. Cambiar cualquiera cambia los mapas y deja sin valor los guardados.
    /// Distancias en metros; alturas, las de Unity. Cada fosa tiene las suyas, porque solo hay una cargada.
    /// </summary>
    [CreateAssetMenu(menuName = "Submarine/World Settings", fileName = "WorldSettings")]
    public sealed class WorldSettings : ScriptableObject
    {
        [Header("Mapa")]
        [Tooltip("Del muelle a cada pared.")]
        [SerializeField, Min(1)] int halfSize = 300;

        [Tooltip("Separación de la rejilla en la que se colocan los lugares.")]
        [SerializeField, Min(1)] int gridStep = 10;

        [Tooltip("Hueco del casco en los pasos: ancho, alto y largo. No es la caja de choque.")]
        [SerializeField] Vector3 passageSize = new Vector3(8.5f, 9.8f, 23f);

        [Tooltip("Mapas que se prueban por semilla antes de darla por fallida.")]
        [SerializeField, Min(1)] int maxAttempts = 50;

        [Header("Colocación")]
        [Tooltip("De los lugares y los caminos al borde del mapa.")]
        [SerializeField, Min(0)] int borderMargin = 50;

        [Tooltip("Lo mínimo a lo que baja una separación si algo no cabe.")]
        [SerializeField, Min(0)] int minSeparation = 80;

        [Tooltip("Lo que baja cada vez.")]
        [SerializeField, Min(1)] int separationStep = 10;

        [Tooltip("De un naufragio, base o chatarra a otro, a una brecha y al naufragio inicial.")]
        [SerializeField, Min(0)] int eventSeparation = 120;

        [Tooltip("De brechas y lugares a la vertical del muelle.")]
        [SerializeField, Min(0)] int dockSeparation = 100;

        [Header("Muelle y naufragio inicial")]
        [Tooltip("Radio del claro que hay debajo del muelle.")]
        [SerializeField, Min(0f)] float dockClearing = 40f;

        [Tooltip("Centro del hueco del flotador. No mueve el barco ni initialWreck. El flotador se mueve al repetir «Submarine/Escenario/Crear flotador».")]
        [SerializeField] Vector2Int floatPosition = new Vector2Int(0, 120);

        [Tooltip("Lo que ocupa como mucho. Debajo no hay caminos.")]
        [SerializeField, Min(0f)] float floatRadius = 48f;

        [Tooltip("Lo más alto que llega el fondo debajo de él.")]
        [SerializeField] float floatGroundTop = -290f;

        [Tooltip("Punto que ve el radar.")]
        [SerializeField] Vector3 initialWreck = new Vector3(0f, -246.5f, 115f);
        [SerializeField, Min(0f)] float initialWreckWidth = 30f;

        [Tooltip("La semilla elige cuál sale. En la escena están todos, en este orden.")]
        [SerializeField] Place[] initialWreckPrefabs;

        [Header("Brechas")]
        [Tooltip("Lo más lejos que queda la primera de la primera capa de la vertical del muelle.")]
        [SerializeField, Min(0)] int firstBreachReach = 150;
        [SerializeField, Min(0)] int breachSeparation = 160;

        [Tooltip("Suelo llano alrededor del borde.")]
        [SerializeField, Min(0f)] float breachRing = 15f;

        [Tooltip("Radio del claro que hay debajo, en la capa siguiente.")]
        [SerializeField, Min(0f)] float breachClearing = 30f;

        [Tooltip("Metros del pozo cerrado que hay bajo cada una y, en la fosa siguiente, sobre su techo. Más de lo que se ve, para que no se distinga la tapa.")]
        [SerializeField, Min(1f)] float shaftDepth = 70f;

        [Tooltip("Metros que el centro del casco entra en el pozo para pasar a la otra fosa. No cambia los mapas.")]
        [SerializeField, Min(0f)] float crossingDepth = 10f;

        [Tooltip("Metros bajo el techo, o sobre el suelo, a los que el casco aparece en la otra. No cambia los mapas.")]
        [SerializeField, Min(0f)] float crossingExit = 12f;

        [Header("Depresiones")]
        [SerializeField, Min(0)] int hollowCount = 3;

        [Tooltip("Diámetro mínimo y máximo.")]
        [SerializeField] Vector2Int hollowDiameters = new Vector2Int(30, 50);
        [SerializeField, Min(0)] int hollowSeparation = 90;
        [SerializeField] float hollowHeight = -512f;

        [Header("Portales")]
        [SerializeField, Min(0)] int portalBorderMargin = 35;
        [SerializeField, Min(0)] int portalSeparation = 120;

        [Tooltip("A brechas y lugares.")]
        [SerializeField, Min(0)] int portalToSite = 55;

        [Tooltip("A la vertical del muelle.")]
        [SerializeField, Min(0)] int portalToDock = 90;

        [Tooltip("Al naufragio inicial, en la primera capa.")]
        [SerializeField, Min(0)] int portalToWreck = 150;

        [Header("Caminos")]
        [Tooltip("Radio de la curva más cerrada.")]
        [SerializeField, Min(0f)] float pathRadius = 60f;

        [Tooltip("Metros que sube por metro. 0,176 son 10 grados.")]
        [SerializeField, Min(0f)] float pathSlope = 0.176f;

        [Tooltip("Lo mismo, del terreno que une un llano con lo que le rodea. 0,47 son 25 grados.")]
        [SerializeField, Min(0f)] float joinSlope = 0.47f;

        [Tooltip("Separación máxima entre dos puntos de un camino.")]
        [SerializeField, Min(0.1f)] float pathStep = 4f;

        [Tooltip("Lo más estrecho que queda un camino en algunos tramos, en partes de su ancho. Con 1 no se estrecha.")]
        [SerializeField, Range(0.05f, 1f)] float narrowestShare = 0.25f;

        [Tooltip("Metros de cada cambio de ancho.")]
        [SerializeField, Min(1f)] float narrowLength = 60f;

        [Header("Relieve")]
        [Tooltip("Metros junto al borde del mapa en los que sube el suelo.")]
        [SerializeField, Min(1f)] float borderWidth = 40f;

        [Tooltip("Lo que se mete como mucho la pared del borde hacia el agua.")]
        [SerializeField, Min(0f)] float borderRoughness = 6f;

        [Tooltip("Metros en horizontal que ocupa la pared de un cañón.")]
        [SerializeField, Min(1f)] float canyonWallWidth = 30f;

        [Tooltip("Lo que se aparta como mucho esa pared de un camino o un claro, para que no salga recta. También aleja el pie de las montañas.")]
        [SerializeField, Min(0f)] float canyonWallRoughness = 10f;

        [Tooltip("Baches pequeños encima de todo lo demás, en todas las capas: también en caminos, llanos y paredes.")]
        [SerializeField] WorldNoiseSettings unevenness;

        [Header("Montañas de las capas abiertas")]
        [Tooltip("Se suman al relieve lejos de caminos y llanos. Con alto 0 no hay montañas.")]
        [SerializeField] WorldNoiseSettings mountains;

        [Tooltip("Metros junto a un camino sin montaña: ahí van sus señales y luces.")]
        [SerializeField, Min(0f)] float mountainShoulder = 14f;

        [Tooltip("Metros en los que una montaña pasa de 0 a su altura.")]
        [SerializeField, Min(1f)] float mountainFade = 60f;

        [Tooltip("Ninguna altura lo pasa.")]
        [SerializeField] float mountainCeiling = -100f;

        [Tooltip("Lo que puede subir el suelo de un naufragio por metro que se aleja de un camino o llano. 10 son unos 84 grados.")]
        [SerializeField, Min(0f)] float ledgeSlope = 10f;

        [Header("Algas y conchas. No cambian el mapa ni los guardados")]
        [Tooltip("De cada una, junto a cada lugar.")]
        [SerializeField, Min(0)] int foragePerPlace = 2;

        [Tooltip("Lo más lejos que quedan del centro de su lugar.")]
        [SerializeField, Min(0f)] float forageReach = 40f;

        [Tooltip("De cada una, sueltas por cada capa.")]
        [SerializeField, Min(0)] int foragePerLayer = 6;

        [Tooltip("Metros que sube el suelo por metro, como mucho. 0,268 son 15 grados.")]
        [SerializeField, Min(0f)] float forageSlope = 0.268f;

        [Tooltip("Entre sí, al botín y a lo construido.")]
        [SerializeField, Min(0f)] float forageSpacing = 1.5f;

        [Tooltip("En horizontal. No menos que el margen de los portales con el botín, o anularían el suyo.")]
        [SerializeField, Min(0f)] float forageToPortal = 15f;

        [Header("Capas, de arriba abajo")]
        [SerializeField] WorldLayerSettings[] layers;

        public int HalfSize => halfSize;
        public int GridStep => gridStep;
        public Vector3 PassageSize => passageSize;
        public int MaxAttempts => maxAttempts;
        public int BorderMargin => borderMargin;
        public int MinSeparation => minSeparation;
        public int SeparationStep => separationStep;
        public int EventSeparation => eventSeparation;
        public int DockSeparation => dockSeparation;
        public float DockClearing => dockClearing;
        public Vector2Int FloatPosition => floatPosition;
        public float FloatRadius => floatRadius;
        public float FloatGroundTop => floatGroundTop;
        public Vector3 InitialWreck => initialWreck;
        public float InitialWreckWidth => initialWreckWidth;
        public IReadOnlyList<Place> InitialWreckPrefabs => initialWreckPrefabs;
        public int FirstBreachReach => firstBreachReach;
        public int BreachSeparation => breachSeparation;
        public float BreachRing => breachRing;
        public float BreachClearing => breachClearing;
        public float ShaftDepth => shaftDepth;
        public int HollowCount => hollowCount;
        public Vector2Int HollowDiameters => hollowDiameters;
        public int HollowSeparation => hollowSeparation;
        public float HollowHeight => hollowHeight;
        public int PortalBorderMargin => portalBorderMargin;
        public int PortalSeparation => portalSeparation;
        public int PortalToSite => portalToSite;
        public int PortalToDock => portalToDock;
        public int PortalToWreck => portalToWreck;
        public float PathRadius => pathRadius;
        public float PathSlope => pathSlope;
        public float JoinSlope => joinSlope;
        public float PathStep => pathStep;
        public float NarrowestShare => narrowestShare;
        public float NarrowLength => narrowLength;
        public float BorderWidth => borderWidth;
        public float BorderRoughness => borderRoughness;
        public float CanyonWallWidth => canyonWallWidth;
        public float CanyonWallRoughness => canyonWallRoughness;
        public WorldNoiseSettings Unevenness => unevenness;
        public WorldNoiseSettings Mountains => mountains;
        public float MountainShoulder => mountainShoulder;
        public float MountainFade => mountainFade;
        public float MountainCeiling => mountainCeiling;
        public float LedgeSlope => ledgeSlope;
        public int ForagePerPlace => foragePerPlace;
        public float ForageReach => forageReach;
        public int ForagePerLayer => foragePerLayer;
        public float ForageSlope => forageSlope;
        public float ForageSpacing => forageSpacing;
        public float ForageToPortal => forageToPortal;
        public IReadOnlyList<WorldLayerSettings> Layers => layers;

        public float CrossingDepth => crossingDepth;
        public float CrossingExit => crossingExit;

        /// <summary>Altura de la superficie del mar en una fosa: su techo y, encima, el alto de las anteriores.</summary>
        public float GetSurface(int layer)
        {
            var surface = layers[layer].Top;
            for (var i = 0; i < layer; i++)
            {
                surface += layers[i].Top - layers[i].Floor;
            }

            return surface;
        }

        /// <summary>De un llano de un cañón al centro de su pared. Una celda de más, para que ningún triángulo de ella lo pise.</summary>
        public double CanyonMargin => canyonWallWidth / 2.0 + WorldHeights.CellSize;

        /// <summary>Lo que hace falta entre un llano del suelo y otro de una meseta para que quepa la pared.</summary>
        public double CanyonGap => 2.0 * CanyonMargin + canyonWallRoughness;

        /// <summary>Diagonal horizontal del hueco que necesita el casco. De ella salen los anchos de los caminos.</summary>
        public double PassageDiagonal =>
            Math.Sqrt((double)passageSize.x * passageSize.x + (double)passageSize.z * passageSize.z);
    }

    [Serializable]
    public sealed class WorldLayerSettings
    {
        [Tooltip("Altura del techo de roca. En la primera, la superficie.")]
        [SerializeField] float top;

        [Tooltip("Altura del fondo. El relieve crece hacia arriba.")]
        [SerializeField] float floor;

        [Tooltip("Metros de lado de cada pieza de la pared del borde. Todas tienen las mismas celdas: con piezas mayores hay menos detalle y menos memoria. Tiene que dividir al ancho del mapa.")]
        [SerializeField, Min(1)] int wallPiece = 100;

        [Tooltip("Diámetro de cada brecha de su suelo, en el orden en que se colocan. En la última capa, ninguna.")]
        [SerializeField] int[] breachDiameters;

        [Tooltip("El ruido ancho no hace cuestas: da suelo o meseta.")]
        [SerializeField] bool isCanyon;

        [Tooltip("En un cañón, valor del ruido ancho desde el que hay meseta. Cuanto más bajo, más mesetas.")]
        [SerializeField, Range(0f, 1f)] float plateauLevel = 0.5f;
        [SerializeField] WorldNoiseSettings broadNoise;
        [SerializeField] WorldNoiseSettings mediumNoise;
        [SerializeField] WorldNoiseSettings fineNoise;

        [Tooltip("Lo que sube el suelo junto al borde del mapa.")]
        [SerializeField, Min(0f)] float borderRise;

        [Header("Caminos")]
        [Tooltip("Ancho llano, en diagonales del casco.")]
        [SerializeField, Min(0f)] float pathWidth;
        [SerializeField, Min(0f)] float shortcutWidth;

        [Tooltip("Metros bajo el terreno de alrededor. En un cañón no se usa: van por el suelo.")]
        [SerializeField, Min(0f)] float pathDepth;

        [Tooltip("Lo más que baja un camino del fondo.")]
        [SerializeField, Min(0f)] float maxPathDepth;

        [Header("Lugares y portales")]
        [Tooltip("Del más aislado al menos.")]
        [SerializeField] WorldPlaceSettings[] places;
        [SerializeField, Min(0)] int portalCount;

        [Tooltip("Altura mínima y máxima.")]
        [SerializeField] Vector2Int portalHeights;

        public float Top => top;
        public float Floor => floor;
        public int WallPiece => wallPiece;
        public IReadOnlyList<int> BreachDiameters => breachDiameters;
        public bool IsCanyon => isCanyon;
        public float PlateauLevel => plateauLevel;
        public WorldNoiseSettings BroadNoise => broadNoise;
        public WorldNoiseSettings MediumNoise => mediumNoise;
        public WorldNoiseSettings FineNoise => fineNoise;
        public float BorderRise => borderRise;
        public float PathWidth => pathWidth;
        public float ShortcutWidth => shortcutWidth;
        public float PathDepth => pathDepth;
        public float MaxPathDepth => maxPathDepth;
        public IReadOnlyList<WorldPlaceSettings> Places => places;
        public int PortalCount => portalCount;
        public Vector2Int PortalHeights => portalHeights;
    }

    [Serializable]
    public sealed class WorldNoiseSettings
    {
        [Tooltip("Metros de cada ondulación.")]
        [SerializeField, Min(1f)] float width = 1f;

        [Tooltip("Metros entre lo más bajo y lo más alto.")]
        [SerializeField, Min(0f)] float height;

        public float Width => width;
        public float Height => height;
    }

    /// <summary>Un tipo de lugar: base, naufragio o chatarra.</summary>
    [Serializable]
    public sealed class WorldPlaceSettings
    {
        [SerializeField] string name;

        [Tooltip("Miran hacia delante y su suelo está en 0. Con varios, la semilla elige cuál sale.")]
        [SerializeField] Place[] prefabs;

        [Tooltip("Ancho en el radar.")]
        [SerializeField, Min(0f)] float width;

        [Tooltip("Radio del suelo llano: la plataforma de una base o el claro de lo demás.")]
        [SerializeField, Min(0f)] float flatRadius;

        [Tooltip("Radio de lo construido. Ahí el suelo es liso, para que nada flote ni se entierre.")]
        [SerializeField, Min(0f)] float builtRadius;

        [Tooltip("Lo más que queda por encima del fondo de su capa. No cuenta en los naufragios de una capa abierta: suben con la montaña.")]
        [SerializeField, Min(0f)] float maxRise;
        [SerializeField] bool hasPath;

        [Tooltip("Mínimo y máximo de cada objeto, en el orden de LootSettings.")]
        [SerializeField] Vector2Int[] loot;

        [Tooltip("Con interior, todo su botín está dentro.")]
        [SerializeField] InteriorSettings interior;

        public string Name => name;
        public IReadOnlyList<Place> Prefabs => prefabs;
        public float Width => width;
        public float FlatRadius => flatRadius;
        public float BuiltRadius => builtRadius;
        public float MaxRise => maxRise;
        public bool HasPath => hasPath;
        public IReadOnlyList<Vector2Int> Loot => loot;
        public InteriorSettings Interior => interior;
        public bool HasInterior => interior.CubesPerFloor > 0;
    }
}
