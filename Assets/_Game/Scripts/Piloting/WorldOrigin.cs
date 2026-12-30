using System;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// La raíz de todo el mar. En este equipo, y sin que viaje por la red, cambia de altura en cada túnel para que la cámara
    /// quede cerca del origen de Unity: lejos de él, la imagen tiembla.
    /// Red, guardado y reglas usan coordenadas del Foso; física, cámara y dibujo, las de Unity.
    /// </summary>
    // Antes de Vessel: su MovePosition usa ya la altura nueva, y el casco no pierde la interpolación.
    [DefaultExecutionOrder(-20)]
    public sealed class WorldOrigin : MonoBehaviour
    {
        // Metros a cada lado del límite en los que se queda como está, para que no cambie sin parar.
        const float Margin = 3f;

        // Lo lee SeaFloor.shader, que pinta la roca según su posición en el Foso.
        static readonly int SeaHeight = Shader.PropertyToID("_SeaHeight");

        static float height;

        [SerializeField] VesselSettings settings;

        int layer;

        /// <summary>El mar acaba de subir estos metros en este equipo. Lo que no cuelga de él se mueve igual.</summary>
        public static event Action<float> Moved;

        /// <summary>De coordenadas del Foso a las de Unity. La cabina no cambia.</summary>
        public static Vector3 ToUnity(Vector3 foso) => Vessel.IsInCabin(foso) ? foso : foso + Vector3.up * height;

        /// <summary>De coordenadas de Unity a las del Foso. Solo para puntos del mar.</summary>
        public static Vector3 ToFoso(Vector3 unity) => unity + Vector3.down * height;

        void Awake() => MoveTo(0f);

        // El mar se va con su escena, pero la altura es estática.
        void OnDestroy() => MoveTo(0f);

        // Cada paso de física: la profundidad de la cámara cambia sin avisar, también de golpe al mirar por otro o en un portal.
        void FixedUpdate()
        {
            var viewer = Camera.main;
            if (viewer == null)
            {
                return;
            }

            var next = settings.OriginLayerAt(-ToFoso(viewer.transform.position).y, layer, Margin);
            if (next != layer)
            {
                layer = next;
                var before = height;
                MoveTo(settings.OriginHeightOf(layer, Margin));

                // Con ella: Crew no la coloca hasta LateUpdate, y otro paso en el mismo fotograma la leería en otra capa.
                viewer.transform.position += Vector3.up * (height - before);
            }
        }

        void MoveTo(float newHeight)
        {
            var rise = newHeight - height;
            height = newHeight;
            transform.position = Vector3.up * height;
            Shader.SetGlobalFloat(SeaHeight, height);
            Moved?.Invoke(rise);
            Physics.SyncTransforms();
        }
    }
}
