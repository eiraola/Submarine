using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Baliza que marca por dónde se entró en la fosa cargada, menos en la primera. La suelta y la borra el anfitrión: una por fosa
    /// e inmersión, la primera vez que se llega.
    /// </summary>
    public sealed class ReturnBeacon : NetworkBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] DiveController dive;
        [SerializeField] WorldMap map;

        [Tooltip("La luz. Fuera del submarino, para que no se mueva con él. Su escala X es el tamaño, en metros.")]
        [SerializeField] Renderer view;

        readonly NetworkVariable<BeaconDrop> drop = new NetworkVariable<BeaconDrop>();

        // Solo en el anfitrión. Por fosa, las de esta inmersión.
        readonly Dictionary<int, Vector3> dropped = new Dictionary<int, Vector3>();

        public bool IsDropped => drop.Value.IsDropped;

        /// <summary>Solo vale si <see cref="IsDropped"/>.</summary>
        public Vector3 Position => drop.Value.Position;

        /// <summary>Si se ve la luz en este equipo. Dentro del casco no se dibuja.</summary>
        public bool IsDrawn => view.enabled;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                dive.DiveEnded += Clear;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                dive.DiveEnded -= Clear;
            }
        }

        // Anfitrión

        void FixedUpdate()
        {
            if (IsSpawned && IsServer && !IsDropped && dive.IsDiveActive && map.Layer > 0)
            {
                if (!dropped.TryGetValue(map.Layer, out var position))
                {
                    position = vessel.HostPosition;
                    dropped.Add(map.Layer, position);
                }

                drop.Value = new BeaconDrop { IsDropped = true, Position = position };
            }
        }

        /// <summary>Solo en el anfitrión, al cambiar de fosa. La de la nueva sale sola.</summary>
        public void Hide() => drop.Value = default;

        /// <summary>Solo en el anfitrión. Se acaban las de todas las fosas.</summary>
        public void Clear()
        {
            dropped.Clear();
            Hide();
        }

        // Dibujo. Cada fotograma: el casco se mueve y la luz no puede asomar dentro de la cabina.
        void LateUpdate()
        {
            var isVisible = IsDropped && !IsNearHull(vessel.ToLocal(Position), vessel.Settings.HullSize,
                view.transform.localScale.x);
            if (isVisible)
            {
                view.transform.position = Position;
            }

            view.enabled = isVisible;
        }

        /// <summary>Su centro está dentro de la caja del casco ampliada con el tamaño de la baliza.</summary>
        /// <param name="localPosition">En el espacio del casco.</param>
        public static bool IsNearHull(Vector3 localPosition, Vector3 hullSize, float beaconSize)
        {
            var limits = hullSize / 2f + Vector3.one * beaconSize;
            return Mathf.Abs(localPosition.x) <= limits.x
                && Mathf.Abs(localPosition.y) <= limits.y
                && Mathf.Abs(localPosition.z) <= limits.z;
        }
    }
}
