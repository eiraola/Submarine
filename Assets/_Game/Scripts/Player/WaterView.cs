using Submarine.Piloting;
using Submarine.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Player
{
    /// <summary>
    /// Aspecto del agua en este equipo: niebla, fondo y luz, según la capa o la base en la que están los ojos.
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

        [Header("Primera capa")]
        [Tooltip("Metros a los que acaba la niebla. Si sube, tienen que subir las distancias de dibujo de peces, botín y vestido, y las de aparición de los peces.")]
        [SerializeField, Min(1f)] float firstVisibility = 60f;
        [SerializeField] Color firstColor = new Color(0.025f, 0.145f, 0.14f);
        [SerializeField] Color firstAmbient = new Color(0.38f, 0.58f, 0.53f);

        [Tooltip("Peso del posprocesado. En la segunda capa, entero.")]
        [SerializeField, Range(0f, 1f)] float firstVolumeWeight = 0.7f;

        [Header("Segunda capa")]
        [SerializeField, Min(1f)] float secondVisibility = 40f;
        [SerializeField] Color secondColor = new Color32(0x0A, 0x4A, 0x40, 0xFF);
        [SerializeField] Color secondAmbient = new Color(0.38f, 0.58f, 0.42f);

        [Tooltip("Metros antes y después del límite entre capas en los que se mezclan.")]
        [SerializeField, Min(0.1f)] float layerBlend = 5f;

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
        public void Show(Camera camera, bool isAboard)
        {
            viewer = camera;
            ShareHullBox(isAboard);

            var eyes = WorldOrigin.ToFoso(viewer.transform.position);
            var eyesDepth = Water.Height - eyes.y;
            SetUnder(isAboard ? vessel.Depth > 0f : eyesDepth > 0f);
            if (!isUnder)
            {
                Visibility = float.PositiveInfinity;
                return;
            }

            // En cada fotograma: por la puerta de una base se cruza sin salir del agua.
            var isInside = WorldInteriors.IsInside(eyes);
            sun.intensity = isInside ? 0f : sunIntensity * sunShare;
            if (isInside)
            {
                ShowWater(insideColor, insideVisibility, 0f, insideAmbient, insideAmbient, insideAmbient, 1f);
                return;
            }

            var share = SecondLayerShare(-eyes.y, vessel.Settings.SecondLayerDepth, layerBlend);
            var ambient = Color.Lerp(firstAmbient, secondAmbient, share);
            ShowWater(Color.Lerp(firstColor, secondColor, share), Mathf.Lerp(firstVisibility, secondVisibility, share),
                isAboard ? fogStartAboard : 0f, ambient, Color.Lerp(ambient, abyssAmbient, 0.35f), abyssAmbient,
                Mathf.Lerp(firstVolumeWeight, 1f, share));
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

        /// <summary>De 0, en la primera capa, a 1, en la segunda. Profundidades en metros.</summary>
        /// <param name="blend">Metros a cada lado del límite en los que se mezclan.</param>
        public static float SecondLayerShare(float depth, float limit, float blend)
        {
            return Mathf.InverseLerp(limit - blend, limit + blend, depth);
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
}
