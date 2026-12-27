using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// Modelos que visten el fondo y dónde sale cada uno. Solo lectura durante la partida.
    /// Las medidas de los modelos las rellena el menú «Submarine/Escenario/Medir modelos».
    /// </summary>
    [CreateAssetMenu(menuName = "Submarine/Dressing Settings", fileName = "DressingSettings")]
    public sealed class DressingSettings : ScriptableObject
    {
        [Header("Manchas")]
        [Tooltip("Piezas de cada una, como mínimo y como máximo.")]
        [SerializeField] Vector2Int patchSize = new Vector2Int(5, 9);

        [Tooltip("Lo cerca que pueden estar dos piezas, en partes de la suma de sus radios.")]
        [SerializeField, Range(0f, 1f)] float spacing = 0.7f;

        [Tooltip("Rarezas por nodo.")]
        [SerializeField, Range(0f, 1f)] float rareShare = 0.25f;

        [Header("Situaciones")]
        [Tooltip("Metros del borde de una brecha o base en los que salen sus piezas.")]
        [SerializeField, Min(0f)] float landmarkReach = 60f;

        [Tooltip("Metros que sube el suelo por metro desde los que cuenta como pendiente.")]
        [SerializeField, Min(0f)] float slope = 0.3f;

        [Tooltip("Lo mismo, desde los que cuenta como pared.")]
        [SerializeField, Min(0f)] float wallSlope = 0.8f;

        [Tooltip("Metros de una pared en los que se está a su pie.")]
        [SerializeField, Min(0f)] float wallReach = 10f;

        [Header("Zonas libres, en metros")]
        [Tooltip("De un camino a un sólido.")]
        [SerializeField, Min(0f)] float pathMargin = 3f;

        [Tooltip("Del centro de un portal a un sólido: su radio y 15 más.")]
        [SerializeField, Min(0f)] float portalClearing = 25f;

        [Tooltip("Del centro de un lugar a cualquier pieza.")]
        [SerializeField, Min(0f)] float placeClearing = 25f;

        [Tooltip("Del borde de una brecha a cualquier pieza.")]
        [SerializeField, Min(0f)] float breachClearing = 7f;

        [Header("Apoyo en el suelo")]
        [Tooltip("Parte de su alto que se puede hundir para no flotar. Si hace falta más, no se pone.")]
        [SerializeField, Range(0f, 1f)] float maxSink = 0.4f;

        [Header("Caminos")]
        [Tooltip("Entre dos luces del mismo lado.")]
        [SerializeField, Min(1f)] float lightSpacing = 30f;

        [Tooltip("Del borde del camino a sus luces.")]
        [SerializeField, Min(0f)] float lightMargin = 1.5f;

        [Header("Dibujo, en metros")]
        [Tooltip("Las más altas se dibujan siempre.")]
        [SerializeField, Min(0f)] float alwaysShownHeight = 6f;
        [SerializeField, Min(0f)] float showDistance = 97f;

        [Tooltip("Algo más, para que no aparezcan y desaparezcan en el límite.")]
        [SerializeField, Min(0f)] float hideDistance = 105f;

        [Tooltip("Piezas que se sacan, y que se guardan, en un fotograma.")]
        [SerializeField, Min(1)] int movesPerFrame = 8;

        [Header("Tablas")]
        [Tooltip("En el orden de su número en el paquete.")]
        [SerializeField] DressingModel[] models;

        [Tooltip("De arriba abajo.")]
        [SerializeField] DressingLayerSettings[] layers;

        public Vector2Int PatchSize => patchSize;
        public float Spacing => spacing;
        public float RareShare => rareShare;
        public float LandmarkReach => landmarkReach;
        public float Slope => slope;
        public float WallSlope => wallSlope;
        public float WallReach => wallReach;
        public float PathMargin => pathMargin;
        public float PortalClearing => portalClearing;
        public float PlaceClearing => placeClearing;
        public float BreachClearing => breachClearing;
        public float MaxSink => maxSink;
        public float LightSpacing => lightSpacing;
        public float LightMargin => lightMargin;
        public float AlwaysShownHeight => alwaysShownHeight;
        public float ShowDistance => showDistance;
        public float HideDistance => hideDistance;
        public int MovesPerFrame => movesPerFrame;
        public IReadOnlyList<DressingModel> Models => models;
        public IReadOnlyList<DressingLayerSettings> Layers => layers;
    }

    public enum DressingShape { None, Box, Mesh }

    [Serializable]
    public sealed class DressingModel
    {
        [SerializeField] Mesh mesh;

        [Tooltip("Con qué se choca.")]
        [SerializeField] DressingShape shape;

        [Tooltip("Lo más que se inclina con el suelo, en metros por metro. 0,466 son 25 grados.")]
        [SerializeField, Min(0f)] float maxTilt;

        [Tooltip("Lo más que se aparta de su centro, también inclinado.")]
        [SerializeField, Min(0f)] float radius;

        [Tooltip("Lo que se apoya en el suelo.")]
        [SerializeField, Min(0f)] float footRadius;
        [SerializeField, Min(0f)] float height;

        [Tooltip("Su caja, sin las faldas bajas.")]
        [SerializeField] Bounds box;

        public Mesh Mesh => mesh;
        public DressingShape Shape => shape;
        public bool IsSolid => shape != DressingShape.None;
        public float MaxTilt => maxTilt;
        public float Radius => radius;
        public float FootRadius => footRadius;
        public float Height => height;
        public Bounds Box => box;
    }

    [Serializable]
    public sealed class DressingLayerSettings
    {
        [Tooltip("Manchas que se intentan por nodo. Las que caen en zona libre se pierden.")]
        [SerializeField, Min(0)] int patchesPerNode;
        [SerializeField] bool hasShortcutSigns;
        [SerializeField] DressingRow flat;

        [Tooltip("Pendiente o pie de una pared.")]
        [SerializeField] DressingRow slope;
        [SerializeField] DressingRow nearBreach;
        [SerializeField] DressingRow nearBase;
        [SerializeField] DressingRow rare;
        [SerializeField] DressingRow pathLights;

        [Tooltip("En la boca de un ramal, según lo primero que se encuentra por él.")]
        [SerializeField] DressingRow toBreach;
        [SerializeField] DressingRow toBase;

        public int PatchesPerNode => patchesPerNode;
        public bool HasShortcutSigns => hasShortcutSigns;
        public DressingRow Flat => flat;
        public DressingRow Slope => slope;
        public DressingRow NearBreach => nearBreach;
        public DressingRow NearBase => nearBase;
        public DressingRow Rare => rare;
        public DressingRow PathLights => pathLights;
        public DressingRow ToBreach => toBreach;
        public DressingRow ToBase => toBase;
    }

    /// <summary>Lo que sale en una situación.</summary>
    [Serializable]
    public sealed class DressingRow
    {
        [Tooltip("Radio de cada mancha, en metros.")]
        [SerializeField, Min(0f)] float patchRadius;
        [SerializeField] DressingGroup[] groups;

        public float PatchRadius => patchRadius;
        public IReadOnlyList<DressingGroup> Groups => groups;
    }

    [Serializable]
    public sealed class DressingGroup
    {
        [Tooltip("Sus números en el paquete, desde 1. Uno repetido sale más.")]
        [SerializeField] int[] models;

        [Tooltip("Mínima y máxima.")]
        [SerializeField] Vector2 scales;

        public IReadOnlyList<int> Models => models;
        public Vector2 Scales => scales;
    }
}
