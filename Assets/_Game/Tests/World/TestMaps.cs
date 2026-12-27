using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace Submarine.World.Tests
{
    /// <summary>
    /// Mapas con los ajustes del juego, compartidos por las pruebas de una pasada: generar cada uno tarda más de un segundo.
    /// Solo para mirarlos. Lo que compruebe que se generan igual tiene que crear los suyos.
    /// </summary>
    [SetUpFixture]
    public sealed class TestMaps
    {
        // Las que repiten varias pruebas. Más, en la de 300, llenarían la memoria.
        const int SharedSeeds = 50;

        static readonly Dictionary<int, (WorldPlan Plan, WorldHeights Heights)> maps =
            new Dictionary<int, (WorldPlan, WorldHeights)>();

        public static (WorldPlan Plan, WorldHeights Heights) Get(int seed)
        {
            if (!maps.TryGetValue(seed, out var map))
            {
                var settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
                var plan = WorldPlanner.Create(seed, settings);
                map = (plan, new WorldHeights(plan, settings));
                if (seed <= SharedSeeds)
                {
                    maps.Add(seed, map);
                }
            }

            return map;
        }

        [OneTimeSetUp]
        [OneTimeTearDown]
        public void Clear() => maps.Clear();
    }
}
