using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Baliza que marca por dónde se entró en la segunda capa, una por inmersión. La suelta y la borra el anfitrión.
    /// </summary>
    public sealed class ReturnBeacon : NetworkBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] DiveController dive;

        [Tooltip("La luz. Fuera del submarino, para que no se mueva con él. Su escala X es el tamaño, en metros.")]
        [SerializeField] Renderer view;

        readonly NetworkVariable<BeaconDrop> drop = new NetworkVariable<BeaconDrop>();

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
            if (!IsSpawned || !IsServer || IsDropped || !dive.IsDiveActive)
            {
                return;
            }

            // A la altura exacta del límite: con la del casco, el alcance en el radar cambiaría en cada inmersión.
            var limit = vessel.Settings.SecondLayerDepth;
            if (vessel.Depth >= limit)
            {
                var hull = vessel.transform.position;
                drop.Value = new BeaconDrop { IsDropped = true, Position = new Vector3(hull.x, -limit, hull.z) };
            }
        }

        /// <summary>Solo en el anfitrión.</summary>
        public void Clear() => drop.Value = default;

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
