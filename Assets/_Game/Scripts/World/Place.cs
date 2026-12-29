using System;
using System.Collections.Generic;
using Submarine.Loot;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>Un naufragio, base o chatarra, con los sitios en los que puede haber botín.</summary>
    public sealed class Place : MonoBehaviour
    {
        [Tooltip("Uno por objeto, en el orden de LootSettings. Con más puntos que su máximo: la semilla elige cuáles.")]
        [SerializeField] LootPoints[] loot;

        [Tooltip("El centro de la puerta de una base con interior, con el frente hacia fuera. Vacío en lo demás.")]
        [SerializeField] Transform door;

        public Transform Door => door;
        public int ItemCount => loot.Length;

        public IReadOnlyList<Transform> GetPoints(int item) => loot[item].Points;

        /// <summary>Altura del centro de cada objeto sobre el suelo, en el orden de LootSettings.</summary>
        public static float GetLootHeight(int item)
        {
            switch (item)
            {
                case LootSettings.Cog:
                case LootSettings.Treasure: return 0.35f;
                case 1: return 0.4f;
                case LootSettings.Seaweed:
                case LootSettings.Shell: return 0.3f;
                default: return 0.5f;
            }
        }

        /// <summary>En su sitio del mapa.</summary>
        public static Place Create(Place prefab, WorldSite site, Transform parent)
        {
            var place = Instantiate(prefab, parent);
            place.MoveTo(site);
            return place;
        }

        /// <summary>Mirando hacia donde dice el plano.</summary>
        public void MoveTo(WorldSite site)
        {
            var direction = new Vector3((float)site.DirectionX, 0f, (float)site.DirectionZ);
            transform.SetPositionAndRotation(new Vector3(site.X, (float)site.Height, site.Z), Quaternion.LookRotation(direction));
        }

        [Serializable]
        sealed class LootPoints
        {
            [SerializeField] Transform[] points;

            public IReadOnlyList<Transform> Points => points;
        }
    }
}
