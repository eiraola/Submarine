using Submarine.Piloting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Player
{
    /// <summary>
    /// Aspecto del agua en este equipo: niebla, fondo y luz, según la profundidad de los ojos.
    /// Cambia los ajustes de la escena activa, que es la del menú, y los deja como estaban al salir.
    /// </summary>
    public sealed class WaterView : MonoBehaviour
    {
        [SerializeField] Vessel vessel;

        [Tooltip("Lo que solo se ve desde fuera del agua: su plano y el texto del cartel, que no lleva niebla.")]
        [SerializeField] Renderer[] surfaceOnly;
        [SerializeField] Light sun;

        [Header("Distancias, en metros")]
        [SerializeField] float visibility = 40f;

        [Tooltip("Donde empieza la niebla a bordo. Más que el largo de la cabina, para que se vea limpia.")]
        [SerializeField] float fogStartAboard = 12f;
        [SerializeField] float farClip = 200f;

        [Tooltip("Desde aquí hacia abajo ya no oscurece más.")]
        [SerializeField] float darkestDepth = 250f;

        [Header("Junto a la superficie y en lo más oscuro")]
        [SerializeField] Color shallowColor = new Color32(0x0E, 0x4A, 0x5A, 0xFF);
        [SerializeField] Color deepColor = new Color32(0x04, 0x14, 0x1F, 0xFF);
        [SerializeField] Color shallowAmbient = new Color(0.35f, 0.5f, 0.55f);
        [SerializeField] Color deepAmbient = new Color(0.32f, 0.44f, 0.52f);

        [Header("Segunda capa")]
        [SerializeField] Color secondColor = new Color32(0x0A, 0x4A, 0x40, 0xFF);
        [SerializeField] Color secondAmbient = new Color(0.3f, 0.5f, 0.44f);

        [Tooltip("Metros antes y después del límite entre capas en los que se mezclan.")]
        [SerializeField, Min(0.1f)] float layerBlend = 5f;

        [Header("Luz bajo el agua")]
        [Tooltip("Parte de la intensidad del sol.")]
        [SerializeField, Range(0f, 1f)] float sunShare = 0.15f;
        [SerializeField, Range(0f, 1f)] float reflections = 0.2f;

        // Los leen BreachBeam.shader y Portal.shader para no dibujar dentro del casco.
        static readonly int HullWorldToLocal = Shader.PropertyToID("_HullWorldToLocal");
        static readonly int HullHalfSize = Shader.PropertyToID("_HullHalfSize");

        // Lo que había al sumergirse.
        Camera viewer;
        CameraClearFlags clearFlags;
        AmbientMode ambientMode;
        Color ambientLight;
        float surfaceFarClip, sunIntensity, reflectionIntensity;
        bool isUnder;

        /// <summary>Metros a los que deja de verse algo.</summary>
        public float Visibility => isUnder ? visibility : float.PositiveInfinity;

        void OnDisable() => SetUnder(false);

        /// <summary>Con la cámara ya en su sitio.</summary>
        public void Show(Camera camera, bool isAboard)
        {
            viewer = camera;
            Shader.SetGlobalMatrix(HullWorldToLocal, vessel.transform.worldToLocalMatrix);
            Shader.SetGlobalVector(HullHalfSize, vessel.Settings.HullSize / 2f);

            var eyesDepth = Water.Height - viewer.transform.position.y;
            SetUnder(isAboard ? vessel.Depth > 0f : eyesDepth > 0f);
            if (!isUnder)
            {
                return;
            }

            // Continuo: subiendo se nota que el agua se aclara.
            var darkness = Mathf.Clamp01(eyesDepth / darkestDepth);
            var share = SecondLayerShare(-viewer.transform.position.y, vessel.Settings.SecondLayerDepth, layerBlend);
            var color = Color.Lerp(Color.Lerp(shallowColor, deepColor, darkness), secondColor, share);
            RenderSettings.fogColor = color;
            RenderSettings.fogStartDistance = isAboard ? fogStartAboard : 0f;
            RenderSettings.ambientLight = Color.Lerp(Color.Lerp(shallowAmbient, deepAmbient, darkness), secondAmbient, share);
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
            RenderSettings.fog = under;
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
            ambientLight = RenderSettings.ambientLight;
            reflectionIntensity = RenderSettings.reflectionIntensity;
            sunIntensity = sun.intensity;

            viewer.clearFlags = CameraClearFlags.SolidColor;
            viewer.farClipPlane = farClip;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogEndDistance = visibility;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.reflectionIntensity = reflections;
            sun.intensity = sunIntensity * sunShare;

            // A bordo, el plano cruzaría la cabina.
            ShowSurface(false);
        }

        void Restore()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambientLight;
            RenderSettings.reflectionIntensity = reflectionIntensity;

            // Al descargar la escena pueden haberse destruido antes.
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
