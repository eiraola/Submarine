using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.World;
using Unity.Profiling;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Apaga en este equipo las capas del mapa que nadie tiene cerca: ni la cámara, ni el casco, ni ningún jugador vivo.
    /// Dentro de las bases, lo mismo con las salas.
    /// </summary>
    // Después de Crew, que coloca la cámara.
    [DefaultExecutionOrder(10)]
    public sealed class MapLayers : MonoBehaviour
    {
        static readonly ProfilerMarker Marker = new ProfilerMarker("World.Layers");

        [SerializeField] WorldMap map;
        [SerializeField] Crew crew;

        [Tooltip("Metros en vertical hasta la capa a los que se enciende.")]
        [SerializeField, Min(0f)] float showDistance = 100f;

        [Tooltip("Metros a los que se apaga. Más que el anterior, para que no cambie en el límite.")]
        [SerializeField, Min(0f)] float hideDistance = 120f;

        [Tooltip("Bajando sin saltos, a esta distancia ya está encendida. Más cerca, se termina de una vez.")]
        [SerializeField, Min(0f)] float jumpDistance = 50f;

        [Tooltip("Milisegundos por fotograma que se gastan en encender o apagar poco a poco.")]
        [SerializeField, Min(0.1f)] float budget = 1f;

        // Los que están dentro de una base.
        readonly List<Vector3> insiders = new List<Vector3>();

        // Cada fotograma: un portal o un cambio de espectador saltan de capa, y tiene que estar antes de dibujarla.
        void LateUpdate()
        {
            if (map.Plan == null)
            {
                return;
            }

            using var _ = Marker.Auto();
            var terrain = map.Terrain;
            for (var i = 0; i < map.Plan.Layers.Length; i++)
            {
                var layer = map.Plan.Layers[i].Settings;
                var distance = FindDistance(layer.Top, layer.Floor);
                var isActive = distance < (terrain.IsLayerActive(i) ? hideDistance : showDistance);
                terrain.SetLayerActive(i, isActive, distance < jumpDistance ? double.PositiveInfinity : budget / 1000.0);
            }

            ListInsiders();
            map.Interiors.UpdateRooms(insiders);
        }

        // Los vivos: el anfitrión necesita las paredes de todos para validar. La cámara va con uno de ellos, salvo si no queda ninguno.
        void ListInsiders()
        {
            insiders.Clear();
            var isAnyoneAlive = false;
            for (var i = 0; i < crew.Avatars.Count; i++)
            {
                if (crew.Avatars[i].IsAlive)
                {
                    isAnyoneAlive = true;
                    AddInsider(crew.Avatars[i].transform.position);
                }
            }

            var viewer = Camera.main;
            if (!isAnyoneAlive && viewer != null)
            {
                AddInsider(viewer.transform.position);
            }
        }

        void AddInsider(Vector3 position)
        {
            if (WorldInteriors.IsInside(position))
            {
                insiders.Add(position);
            }
        }

        // Del más cercano.
        float FindDistance(float top, float floor)
        {
            var nearest = DistanceTo(crew.Vessel.transform.position.y, top, floor);
            var viewer = Camera.main;
            if (viewer != null)
            {
                nearest = Mathf.Min(nearest, DistanceTo(viewer.transform.position.y, top, floor));
            }

            for (var i = 0; i < crew.Avatars.Count; i++)
            {
                // Quien va a bordo está donde el casco.
                var position = crew.Avatars[i].transform.position;
                if (crew.Avatars[i].IsAlive && !Vessel.IsInCabin(position))
                {
                    nearest = Mathf.Min(nearest, DistanceTo(position.y, top, floor));
                }
            }

            return nearest;
        }

        /// <summary>Metros en vertical hasta una capa. 0 dentro de ella.</summary>
        public static float DistanceTo(float height, float top, float floor) => Mathf.Max(0f, Mathf.Max(height - top, floor - height));
    }
}
