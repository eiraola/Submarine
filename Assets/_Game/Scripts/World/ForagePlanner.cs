using System;
using System.Collections.Generic;
using Submarine.Loot;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// Dónde crecen las algas y las conchas de una fosa: junto a cada lugar y sueltas. Siempre los mismos puntos para la misma semilla.
    /// Los reparte el anfitrión como botín: no cuentan en la comprobación del mapa.
    /// </summary>
    public sealed class ForagePlanner
    {
        const int Task = 202;

        // Sitios que se prueban para cada una antes de dejarla fuera.
        const int MaxAttempts = 500;

        // Metros alrededor en los que el suelo tampoco es una cuesta: junto a un corte, quedaría medio en el aire.
        const float FootRadius = 0.4f;

        static readonly int[] Items = { LootSettings.Seaweed, LootSettings.Shell };

        readonly WorldPlan plan;
        readonly WorldSettings settings;
        readonly WorldHeights heights;
        readonly int layer;
        readonly Func<Vector3, bool> isFree;
        readonly WorldRandom random;
        readonly List<Vector3> taken = new List<Vector3>();
        readonly List<LootEntry> points = new List<LootEntry>();

        ForagePlanner(WorldPlan plan, WorldSettings settings, WorldHeights heights, int layer, Func<Vector3, bool> isFree)
        {
            this.plan = plan;
            this.settings = settings;
            this.heights = heights;
            this.layer = layer;
            this.isFree = isFree;
            random = new WorldRandom(WorldRandom.Hash(plan.NoiseSeed, Task, layer));
        }

        /// <param name="layer">La fosa cargada: las demás no tienen colisión.</param>
        /// <param name="loot">El botín del mapa: se deja sitio alrededor del de esa fosa.</param>
        /// <param name="isFree">Si no hay nada sólido en ese punto del suelo.</param>
        /// <returns>Uno por objeto, sin identificador.</returns>
        public static List<LootEntry> Create(WorldPlan plan, WorldSettings settings, WorldHeights heights, int layer,
            IReadOnlyList<LootEntry> loot, Func<Vector3, bool> isFree)
        {
            var planner = new ForagePlanner(plan, settings, heights, layer, isFree);
            foreach (var entry in loot)
            {
                if (entry.Layer == layer)
                {
                    planner.taken.Add(entry.Position);
                }
            }

            planner.FillLayer();
            return planner.points;
        }

        void FillLayer()
        {
            foreach (var place in plan.Layers[layer].Places)
            {
                Fill(settings.ForagePerPlace, () => PickNear(place));
            }

            Fill(settings.ForagePerLayer, PickAnywhere);
        }

        void Fill(int count, Func<Vector2> pick)
        {
            foreach (var item in Items)
            {
                for (var i = 0; i < count; i++)
                {
                    TryAdd(item, pick);
                }
            }
        }

        void TryAdd(int item, Func<Vector2> pick)
        {
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var spot = pick();
                if (!IsAllowed(spot))
                {
                    continue;
                }

                var ground = new Vector3(spot.x, heights.Height(layer, spot.x, spot.y), spot.y);
                var position = ground + Vector3.up * Place.GetLootHeight(item);
                if (IsApart(position) && isFree(ground))
                {
                    taken.Add(position);
                    points.Add(new LootEntry { Stack = new ItemStack(item, 1), Position = position, Layer = (byte)layer });
                    return;
                }
            }
        }

        // Repartido por igual en el círculo.
        Vector2 PickNear(WorldSite place)
        {
            var distance = settings.ForageReach * Math.Sqrt(random.Unit());
            var angle = 2.0 * Math.PI * random.Unit();
            return new Vector2((float)(place.X + distance * Math.Cos(angle)), (float)(place.Z + distance * Math.Sin(angle)));
        }

        Vector2 PickAnywhere()
        {
            var reach = settings.HalfSize - settings.BorderMargin;
            return new Vector2(PickSide(), PickSide());

            float PickSide() => (float)((random.Unit() * 2.0 - 1.0) * reach);
        }

        bool IsAllowed(Vector2 spot)
        {
            foreach (var portal in plan.Layers[layer].Portals)
            {
                if (portal.DistanceTo(spot.x, spot.y) < settings.ForageToPortal)
                {
                    return false;
                }
            }

            return IsOutside(plan.Layers[layer].CeilingBreaches, spot) && IsOutside(plan.Layers[layer].FloorBreaches, spot)
                && IsOutside(plan.Layers[layer].Places, spot)
                && IsFlat(spot) && IsFlat(spot + Vector2.right * FootRadius) && IsFlat(spot + Vector2.left * FootRadius)
                && IsFlat(spot + Vector2.up * FootRadius) && IsFlat(spot + Vector2.down * FootRadius);
        }

        // De lo construido. Una base puede ser hueca: dentro no se tocaría nada.
        bool IsOutside(List<WorldSite> sites, Vector2 spot)
        {
            foreach (var site in sites)
            {
                if (site.DistanceTo(spot.x, spot.y) < site.BuiltRadius + settings.ForageSpacing)
                {
                    return false;
                }
            }

            return true;
        }

        bool IsFlat(Vector2 spot) => heights.Slope(layer, spot.x, spot.y) < settings.ForageSlope;

        bool IsApart(Vector3 position)
        {
            foreach (var other in taken)
            {
                if (Vector3.Distance(other, position) <= settings.ForageSpacing)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
