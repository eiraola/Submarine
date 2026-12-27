using System;
using System.Collections.Generic;
using Submarine.Player;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Dónde faltan peces y dónde sobran. Solo en el anfitrión. Cuenta por zonas: el agua alrededor de cada vivo que está en ella o a bordo.
    /// </summary>
    public sealed class FaunaPopulation
    {
        struct Zone
        {
            public ulong Player;
            public Vector3 Center;
            public FaunaLayer Layer;

            // De la especie que se está contando.
            public int Count;
        }

        // Primero quien tiene menos peces cerca.
        readonly Comparison<Zone> byCount = (a, b) => a.Count.CompareTo(b.Count);

        readonly FaunaSettings settings;
        readonly FishBehavior tuna, shark;
        readonly FishPaths paths;
        readonly Crew crew;
        readonly List<Zone> zones = new List<Zone>();
        readonly List<Vector3> living = new List<Vector3>();
        readonly SharkWaits waits = new SharkWaits();

        double nextShoalTime;

        public FaunaPopulation(FaunaSettings settings, FishBehavior tuna, FishBehavior shark, FishPaths paths, Crew crew)
        {
            this.settings = settings;
            this.tuna = tuna;
            this.shark = shark;
            this.paths = paths;
            this.crew = crew;
        }

        /// <summary>Mira dónde está cada uno. Antes de preguntar lo demás.</summary>
        public void Refresh()
        {
            zones.Clear();
            living.Clear();
            // Sin foreach: recorrer una interfaz reserva memoria.
            for (var i = 0; i < crew.Avatars.Count; i++)
            {
                var avatar = crew.Avatars[i];
                if (!avatar.IsAlive)
                {
                    continue;
                }

                // Quien está en una base cuenta como si estuviera en su puerta: dentro no hay peces, y al salir ya están los de fuera.
                var feet = avatar.IsInBase ? crew.Passages.FindOutside(avatar.HostPosition) : avatar.HostPosition;
                var center = avatar.IsAboard ? crew.Vessel.HostPosition : FaunaRules.BodyCenter(feet);
                living.Add(center);
                if (avatar.IsAboard || Water.IsInWater(feet))
                {
                    zones.Add(new Zone { Player = avatar.OwnerClientId, Center = center, Layer = settings.LayerAt(-center.y) });
                }
            }
        }

        /// <summary>Lejos de todas las zonas y donde ningún vivo lo ve, tampoco desde el muelle.</summary>
        public bool IsForgotten(Vector3 position)
        {
            foreach (var zone in zones)
            {
                if (IsInZone(zone, position))
                {
                    return false;
                }
            }

            return !FishPaths.IsSeen(living, position, 0f, settings);
        }

        /// <summary>Un grupo como mucho en cada intervalo, si falta alguno y hay sitio.</summary>
        public bool TryPlaceShoal(NetworkList<FishEntry> entries, double now, out Vector3 point)
        {
            point = default;
            if (now < nextShoalTime || CountAll(entries, FaunaField.Tuna) >= settings.MaxShoals)
            {
                return false;
            }

            CountZones(entries, FaunaField.Tuna, now);
            foreach (var zone in zones)
            {
                if (zone.Count >= FaunaRules.CountAt(zone.Layer.ShoalPoints, -zone.Center.y))
                {
                    continue;
                }

                nextShoalTime = now + settings.ShoalInterval;
                if (paths.TryFindSpawn(zone.Center, living, zone.Layer, tuna, settings, out point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Un tiburón como mucho, si a alguien le falta, ya ha esperado y hay sitio.</summary>
        public bool TryPlaceShark(NetworkList<FishEntry> entries, double now, out Vector3 point)
        {
            point = default;
            CountZones(entries, FaunaField.Shark, now);
            Zone? chosen = null;
            foreach (var zone in zones)
            {
                var tier = FaunaRules.TierAt(zone.Layer.SharkTiers, -zone.Center.y);
                if (zone.Count < tier.Max && waits.Count(zone.Player, tier.Wait, now))
                {
                    chosen ??= zone;
                }
            }

            waits.EndStep();
            if (!(chosen is Zone place) || CountAll(entries, FaunaField.Shark) >= settings.MaxSharks)
            {
                return false;
            }

            if (!paths.TryFindSpawn(place.Center, living, place.Layer, shark, settings, out point))
            {
                waits.Delay(place.Player, now + settings.ShoalInterval);
                return false;
            }

            foreach (var zone in zones)
            {
                if (IsInZone(zone, point))
                {
                    waits.Restart(zone.Player);
                }
            }

            return true;
        }

        /// <summary>Cuenta los de una especie en cada zona y pone primero las que menos tienen.</summary>
        void CountZones(NetworkList<FishEntry> entries, byte species, double now)
        {
            for (var i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                zone.Count = CountInZone(entries, species, zone, now);
                zones[i] = zone;
            }

            zones.Sort(byCount);
        }

        static int CountAll(NetworkList<FishEntry> entries, byte species)
        {
            var count = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Species == species)
                {
                    count++;
                }
            }

            return count;
        }

        // Los peces no cambian de capa: basta con la profundidad a la que están.
        int CountInZone(NetworkList<FishEntry> entries, byte species, Zone zone, double now)
        {
            var count = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var position = entry.PositionAt(now);
                if (entry.Species == species && settings.LayerAt(-position.y) == zone.Layer && IsInZone(zone, position))
                {
                    count++;
                }
            }

            return count;
        }

        static bool IsInZone(Zone zone, Vector3 position)
        {
            return (zone.Center - position).sqrMagnitude <= zone.Layer.ZoneRadius * zone.Layer.ZoneRadius;
        }
    }
}
