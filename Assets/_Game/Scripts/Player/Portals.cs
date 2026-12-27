using Submarine.Loot;
using Submarine.Piloting;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Portales en los sitios del mapa: cuáles hay en esta inmersión y qué toca su esfera. Los reparte el anfitrión, con <see cref="PortalRules"/>.
    /// </summary>
    public sealed class Portals : NetworkBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] LootField loot;
        [SerializeField] WorldMap map;
        [SerializeField] DiverSettings settings;

        [Tooltip("Hasta ocho, desactivados en la escena, tantos como da el mapa. La escala es el diámetro de la esfera, en metros.")]
        [SerializeField] Transform[] sites;

        [Tooltip("Metros. Con un objeto suelto más cerca del centro, ese sitio no se usa.")]
        [SerializeField, Min(0f)] float lootClearance = 15f;

        // Un bit por sitio.
        readonly NetworkVariable<byte> active = new NetworkVariable<byte>();
        readonly System.Random random = new System.Random();

        void Awake() => map.Changed += MoveSites;

        public override void OnDestroy()
        {
            map.Changed -= MoveSites;
            base.OnDestroy();
        }

        // Los de una capa y después los de la siguiente.
        void MoveSites()
        {
            var site = 0;
            foreach (var layer in map.Plan.Layers)
            {
                foreach (var portal in layer.Portals)
                {
                    sites[site++].position = new Vector3(portal.X, (float)portal.Height, portal.Z);
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            active.OnValueChanged += OnActiveChanged;
            Show(active.Value);
        }

        public override void OnNetworkDespawn()
        {
            active.OnValueChanged -= OnActiveChanged;
            Show(0);
        }

        void OnActiveChanged(byte previous, byte current) => Show(current);

        void Show(int visible)
        {
            for (var i = 0; i < sites.Length; i++)
            {
                // Al cerrar el juego puede haberse destruido antes.
                if (sites[i] != null)
                {
                    sites[i].gameObject.SetActive(Contains(visible, i));
                }
            }
        }

        static bool Contains(int mask, int site) => (mask & (1 << site)) != 0;

        /// <summary>Solo en el anfitrión y con el botín ya en su sitio. No repite los de la vez anterior.</summary>
        public void Distribute()
        {
            var blocked = 0;
            var firstLayer = 0;
            for (var i = 0; i < sites.Length; i++)
            {
                var center = sites[i].position;
                if (HasLootNear(center))
                {
                    blocked |= 1 << i;
                }

                if (-center.y < vessel.Settings.SecondLayerDepth)
                {
                    firstLayer |= 1 << i;
                }
            }

            active.Value = PortalRules.Choose(sites.Length, active.Value, blocked, firstLayer, random);
        }

        bool HasLootNear(Vector3 center)
        {
            for (var i = 0; i < loot.Count; i++)
            {
                if (Vector3.Distance(loot[i].Position, center) < lootClearance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Segundos que dura el cruce para quien va a bordo.</summary>
        public float CrossTime => settings.CrossTime;

        /// <summary>El submarino, con el centro del casco aquí, cruza.</summary>
        public bool IsInside(Vector3 point)
        {
            for (var i = 0; i < sites.Length; i++)
            {
                if (Contains(active.Value, i) && PortalRules.IsInside(sites[i].position, RadiusOf(sites[i]), point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Un jugador con el centro de su cápsula aquí toca una esfera.</summary>
        public bool IsTouching(Vector3 point)
        {
            for (var i = 0; i < sites.Length; i++)
            {
                if (Contains(active.Value, i) && PortalRules.IsTouching(sites[i].position, RadiusOf(sites[i]), point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <param name="point">Centro de la cápsula del jugador.</param>
        /// <param name="wasRepelled">Si ya lo estaba empujando.</param>
        /// <param name="push">Velocidad que se suma a la del nado, en m/s.</param>
        public bool TryRepel(Vector3 point, bool wasRepelled, out Vector3 push)
        {
            for (var i = 0; i < sites.Length; i++)
            {
                if (Contains(active.Value, i) && PortalRules.TryRepel(sites[i].position, RadiusOf(sites[i]),
                    settings.PortalPushDistance, point, wasRepelled, out var direction))
                {
                    push = direction * settings.PortalPushSpeed;
                    return true;
                }
            }

            push = Vector3.zero;
            return false;
        }

        static float RadiusOf(Transform site) => site.lossyScale.x / 2f;
    }
}
