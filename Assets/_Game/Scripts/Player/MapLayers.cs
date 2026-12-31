using System.Collections.Generic;
using Submarine.World;
using Unity.Profiling;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Enciende en este equipo solo las salas de las bases que tiene cerca algún jugador vivo.
    /// </summary>
    // Después de Crew, que coloca la cámara.
    [DefaultExecutionOrder(10)]
    public sealed class MapLayers : MonoBehaviour
    {
        static readonly ProfilerMarker Marker = new ProfilerMarker("World.Rooms");

        [SerializeField] WorldMap map;
        [SerializeField] Crew crew;

        // Los que están dentro de una base.
        readonly List<Vector3> insiders = new List<Vector3>();

        // Cada fotograma: un portal o un cambio de espectador saltan de sitio, y la sala tiene que estar antes de dibujarla.
        void LateUpdate()
        {
            if (map.Plan == null)
            {
                return;
            }

            using var _ = Marker.Auto();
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
    }
}
