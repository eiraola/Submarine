using System;
using System.Collections.Generic;
using Submarine.Loot;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Portales en los sitios del mapa: cuáles hay en esta inmersión y qué toca su esfera. Los reparte el anfitrión, con <see cref="PortalRules"/>.
    /// Solo se ven y se tocan los de la fosa cargada.
    /// </summary>
    public sealed class Portals : NetworkBehaviour
    {
        [SerializeField] LootField loot;
        [SerializeField] WorldMap map;
        [SerializeField] DiverSettings settings;

        [Tooltip("Hasta ocho, desactivados en la escena, tantos como da el mapa. La escala es el diámetro de la esfera, en metros. Sus hijos son los modelos, uno por fosa.")]
        [SerializeField] Transform[] sites;

        [Tooltip("Metros. Con un objeto suelto más cerca del centro, ese sitio no se usa.")]
        [SerializeField, Min(0f)] float lootClearance = 15f;

        // Un bit por sitio, de todas las fosas.
        readonly NetworkVariable<byte> active = new NetworkVariable<byte>();
        readonly System.Random random = new System.Random();

        // La fosa de cada sitio. Los que no usa el mapa, ninguna.
        int[] layers;

        // Un bit por sitio que se ve en este equipo.
        int visible;

        void Awake()
        {
            layers = new int[sites.Length];
            map.Changed += OnMapChanged;
        }

        public override void OnDestroy()
        {
            map.Changed -= OnMapChanged;
            base.OnDestroy();
        }

        void OnMapChanged()
        {
            MoveSites();
            Show(IsSpawned ? active.Value : 0);
        }

        // Los de una fosa y después los de la siguiente.
        void MoveSites()
        {
            Array.Fill(layers, -1);
            var site = 0;
            for (var layer = 0; layer < map.Plan.Layers.Length; layer++)
            {
                foreach (var portal in map.Plan.Layers[layer].Portals)
                {
                    layers[site] = layer;
                    Place(sites[site++], portal, layer);
                }
            }
        }

        // Con el modelo de su fosa y de cara al centro del mapa: el frente de los modelos es -Z.
        static void Place(Transform site, WorldSite portal, int layer)
        {
            var outwards = Mathf.Atan2(portal.X, portal.Z) * Mathf.Rad2Deg;
            site.SetPositionAndRotation(new Vector3(portal.X, (float)portal.Height, portal.Z), Quaternion.Euler(0f, outwards, 0f));
            for (var i = 0; i < site.childCount; i++)
            {
                site.GetChild(i).gameObject.SetActive(i == layer);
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

        void Show(int mask)
        {
            visible = 0;
            for (var i = 0; i < sites.Length; i++)
            {
                if (layers[i] == map.Layer && Contains(mask, i))
                {
                    visible |= 1 << i;
                }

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
            var all = loot.ListAll();
            for (var i = 0; i < sites.Length; i++)
            {
                if (HasLootNear(all, sites[i].position, layers[i]))
                {
                    blocked |= 1 << i;
                }

                if (layers[i] == 0)
                {
                    firstLayer |= 1 << i;
                }
            }

            active.Value = PortalRules.Choose(sites.Length, active.Value, blocked, firstLayer, random);
        }

        bool HasLootNear(List<LootEntry> all, Vector3 center, int layer)
        {
            foreach (var entry in all)
            {
                if (entry.Layer == layer && Vector3.Distance(entry.Position, center) < lootClearance)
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
                if (Contains(visible, i) && PortalRules.IsInside(sites[i].position, RadiusOf(sites[i]), point))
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
                if (Contains(visible, i) && PortalRules.IsTouching(sites[i].position, RadiusOf(sites[i]), point))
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
                if (Contains(visible, i) && PortalRules.TryRepel(sites[i].position, RadiusOf(sites[i]),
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
