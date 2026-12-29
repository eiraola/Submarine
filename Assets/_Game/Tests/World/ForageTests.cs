using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Submarine.Loot;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Tests
{
    /// <summary>Dónde crecen las algas y las conchas, con los ajustes del juego.</summary>
    public sealed class ForageTests
    {
        const int Seeds = 20;

        static readonly LootEntry[] NoLoot = { };

        WorldSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
        }

        [Test]
        public void EachLayerHasItsShare()
        {
            for (var seed = 1; seed <= Seeds; seed++)
            {
                var (plan, _) = TestMaps.Get(seed);
                var points = Create(seed, NoLoot);
                for (var layer = 0; layer < plan.Layers.Length; layer++)
                {
                    var count = plan.Layers[layer].Places.Count * settings.ForagePerPlace + settings.ForagePerLayer;
                    foreach (var item in new[] { LootSettings.Seaweed, LootSettings.Shell })
                    {
                        Assert.AreEqual(count, points.Count(point => point.Stack.Item == item && LayerOf(seed, point) == layer),
                            $"Semilla {seed}, capa {layer}, objeto {item}");
                    }
                }
            }
        }

        [Test]
        public void TheyStandOnGentleGroundFarFromPortals()
        {
            for (var seed = 1; seed <= Seeds; seed++)
            {
                var (plan, heights) = TestMaps.Get(seed);
                foreach (var point in Create(seed, NoLoot))
                {
                    var layer = LayerOf(seed, point);
                    float x = point.Position.x, z = point.Position.z;
                    Assert.AreEqual(heights.Height(layer, x, z) + Place.GetLootHeight(point.Stack.Item), point.Position.y, 0.01f);
                    Assert.Less(heights.Slope(layer, x, z), settings.ForageSlope);
                    Assert.IsTrue(plan.Layers[layer].Portals.All(portal => portal.DistanceTo(x, z) >= 15.0), $"Semilla {seed}");
                    Assert.IsTrue(plan.Breaches.All(breach => breach.DistanceTo(x, z) > breach.Width / 2.0), $"Semilla {seed}");
                }
            }
        }

        [Test]
        public void TheyKeepApartFromTheLootAndEachOther()
        {
            // Donde saldrían sin botín: tienen que buscarse otro sitio.
            var loot = Create(1, NoLoot);
            var all = loot.Concat(Create(1, loot)).ToList();
            for (var i = 0; i < all.Count; i++)
            {
                for (var j = i + 1; j < all.Count; j++)
                {
                    Assert.Greater(Vector3.Distance(all[i].Position, all[j].Position), settings.ForageSpacing);
                }
            }
        }

        [Test]
        public void TheSameSeedGivesTheSamePoints()
        {
            CollectionAssert.AreEqual(Create(1, NoLoot).Select(point => point.Position), Create(1, NoLoot).Select(point => point.Position));
            CollectionAssert.AreNotEqual(Create(1, NoLoot).Select(point => point.Position), Create(2, NoLoot).Select(point => point.Position));
        }

        [Test]
        public void NothingGrowsInsideASolid()
        {
            var (plan, heights) = TestMaps.Get(1);
            Assert.IsEmpty(ForagePlanner.Create(plan, settings, heights, NoLoot, ground => false));
        }

        List<LootEntry> Create(int seed, IReadOnlyList<LootEntry> loot)
        {
            var (plan, heights) = TestMaps.Get(seed);
            return ForagePlanner.Create(plan, settings, heights, loot, ground => true);
        }

        // La del suelo más cercano.
        static int LayerOf(int seed, LootEntry point)
        {
            var (plan, heights) = TestMaps.Get(seed);
            return Enumerable.Range(0, plan.Layers.Length).OrderBy(layer =>
                Mathf.Abs(heights.Height(layer, point.Position.x, point.Position.z) - point.Position.y)).First();
        }
    }
}
