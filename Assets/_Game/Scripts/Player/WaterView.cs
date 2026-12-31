using System;
using Submarine.Piloting;
using Submarine.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Player
{
    /// <summary>
    /// Aspecto del agua en este equipo: niebla, fondo y luz, según la fosa cargada o la base en la que están los ojos.
    /// Cambia los ajustes de la escena activa, que es la del menú, y los deja como estaban al salir.
    /// </summary>
    public sealed class WaterView : MonoBehaviour
    {
        [SerializeField] Vessel vessel;

        [Tooltip("Lo que solo se ve desde fuera del agua: su plano y el texto del cartel, que no lleva niebla.")]
        [SerializeField] Renderer[] surfaceOnly;
        [SerializeField] Light sun;

        [Header("Distancias, en metros")]
        [Tooltip("Donde empieza la niebla a bordo. Más que el largo de la cabina, para que se vea limpia.")]
        [SerializeField] float fogStartAboard = 12f;
        [SerializeField] float farClip = 200f;

        [Tooltip("De arriba abajo, una por fosa.")]
        [SerializeField] TrenchWater[] trenches;

        [Header("Interiores")]
        [Tooltip("Las salas se encienden a 24 m: tiene que verse menos.")]
        [SerializeField, Min(1f)] float insideVisibility = 20f;
        [SerializeField] Color insideColor = new Color(0.02f, 0.07f, 0.075f);

        [Tooltip("Igual en todas las direcciones: dentro no llega ni el sol ni la luz del fondo.")]
        [SerializeField] Color insideAmbient = new Color(0.5f, 0.68f, 0.68f);

        [Header("Luz bajo el agua")]
        [Tooltip("Luz ambiente desde abajo: lo que mira al fondo se tiñe de este color.")]
        [SerializeField] Color abyssAmbient = new Color(0.3f, 0.14f, 0.4f);

        [Tooltip("Posprocesado bajo el agua.")]
        [SerializeField] Volume deepVolume;

        [Tooltip("Parte de la intensidad del sol.")]
        [SerializeField, Range(0f, 1f)] float sunShare = 0.15f;
        [SerializeField, Range(0f, 1f)] float reflections = 0.2f;

        // Los leen BreachBeam.shader, Portal.shader y SeaFloor.shader para no dibujar dentro del casco. La matriz lleva al centro de la caja.
        static readonly int HullWorldToLocal = Shader.PropertyToID("_HullWorldToLocal");
        static readonly int HullHalfSize = Shader.PropertyToID("_HullHalfSize");

        // Lo que había al sumergirse.
        Camera viewer;
        CameraClearFlags clearFlags;
        AmbientMode ambientMode;
        Color ambientSky, ambientEquator, ambientGround, fogColor;
        FogMode fogMode;
        bool hadFog;
        float fogStart, fogEnd;
        float surfaceFarClip, sunIntensity, reflectionIntensity;
        bool isUnder;

        /// <summary>Metros a los que deja de verse algo desde la cámara.</summary>
        public float Visibility { get; private set; } = float.PositiveInfinity;

        void OnDisable() => SetUnder(false);

        /// <summary>Con la cámara ya en su sitio.</summary>
        /// <param name="isAboard">Ve la cabina. Por el periscopio, como si nadara.</param>
        /// <param name="layer">La fosa cargada, desde 0.</param>
        public void Show(Camera camera, bool isAboard, int layer)
        {
            viewer = camera;
            ShareHullBox(isAboard);

            var eyesDepth = Water.Height - viewer.transform.position.y;
            SetUnder(isAboard ? vessel.Depth > 0f : eyesDepth > 0f);
            if (!isUnder)
            {
                Visibility = float.PositiveInfinity;
                return;
            }

            // En cada fotograma: por la puerta de una base se cruza sin salir del agua.
            var isInside = WorldInteriors.IsInside(viewer.transform.position);
            sun.intensity = isInside ? 0f : sunIntensity * sunShare;
            if (isInside)
            {
                ShowWater(insideColor, insideVisibility, 0f, insideAmbient, insideAmbient, insideAmbient, 1f);
                return;
            }

            var water = trenches[layer];
            ShowWater(water.Color, water.Visibility, isAboard ? fogStartAboard : 0f, water.Ambient,
                Color.Lerp(water.Ambient, abyssAmbient, 0.35f), abyssAmbient, water.VolumeWeight);
        }

        // A bordo, también las salas de popa, que salen de la caja de choque.
        void ShareHullBox(bool isAboard)
        {
            var box = new Bounds(Vector3.zero, vessel.Settings.HullSize);
            if (isAboard)
            {
                box.Encapsulate(vessel.Settings.Interior);
            }

            Shader.SetGlobalMatrix(HullWorldToLocal, Matrix4x4.Translate(-box.center) * vessel.transform.worldToLocalMatrix);
            Shader.SetGlobalVector(HullHalfSize, box.extents);
        }

        void ShowWater(Color color, float visibility, float fogStart, Color sky, Color equator, Color ground, float volumeWeight)
        {
            Visibility = visibility;
            RenderSettings.fogColor = color;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = visibility;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            deepVolume.weight = volumeWeight;
            viewer.backgroundColor = color;
        }

        void SetUnder(bool under)
        {
            if (under == isUnder)
            {
                return;
            }

            isUnder = under;
            if (under)
            {
                Submerge();
            }
            else
            {
                Restore();
            }
        }

        void Submerge()
        {
            clearFlags = viewer.clearFlags;
            surfaceFarClip = viewer.farClipPlane;
            ambientMode = RenderSettings.ambientMode;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            hadFog = RenderSettings.fog;
            fogColor = RenderSettings.fogColor;
            fogMode = RenderSettings.fogMode;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
            reflectionIntensity = RenderSettings.reflectionIntensity;
            sunIntensity = sun.intensity;

            viewer.clearFlags = CameraClearFlags.SolidColor;
            viewer.farClipPlane = farClip;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.reflectionIntensity = reflections;

            // A bordo, el plano cruzaría la cabina.
            ShowSurface(false);
        }

        void Restore()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = hadFog;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.reflectionIntensity = reflectionIntensity;

            // Al descargar la escena pueden haberse destruido antes.
            if (deepVolume != null)
            {
                deepVolume.weight = 0f;
            }

            if (viewer != null)
            {
                viewer.clearFlags = clearFlags;
                viewer.farClipPlane = surfaceFarClip;
            }

            if (sun != null)
            {
                sun.intensity = sunIntensity;
            }

            ShowSurface(true);
        }

        void ShowSurface(bool isVisible)
        {
            foreach (var part in surfaceOnly)
            {
                if (part != null)
                {
                    part.enabled = isVisible;
                }
            }
        }
    }

    /// <summary>El agua de una fosa.</summary>
    [Serializable]
    public struct TrenchWater
    {
        [Tooltip("Metros a los que acaba la niebla. Si sube, tienen que subir las distancias de dibujo de peces, botín y vestido, y las de aparición de los peces.")]
        [SerializeField, Min(1f)] float visibility;
        [SerializeField] Color color;
        [SerializeField] Color ambient;

        [Tooltip("Peso del posprocesado.")]
        [SerializeField, Range(0f, 1f)] float volumeWeight;

        public float Visibility => visibility;
        public Color Color => color;
        public Color Ambient => ambient;
        public float VolumeWeight => volumeWeight;
    }
}
