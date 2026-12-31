using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Tests
{
    /// <summary>La rejilla de alturas, sin física: se puede mirar en muchas semillas.</summary>
    public sealed class WorldHeightsTests
    {
        const float Tolerance = 0.01f;

        // Lo que se levanta el casco sobre el suelo al seguir un camino.
        const float HullClearance = 3f;

        // Hasta aquí es llano el suelo de un naufragio subido a la montaña: donde cae su botín.
        const float WreckReach = 25f;

        // Del diseño: hueco de un portal, y lo que queda el suelo por debajo de él.
        const float PortalClearing = 25f;
        const float PortalDrop = 19f;

        // Lo que rodea caminos y llanos sube a 25 grados; con los baches encima, algo más.
        const float MaxJoinAngle = 32f;

        // El camino más empinado, con los baches encima.
        const float MaxPathAngle = 25f;

        WorldSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
        }

        [Test]
        public void TheSameSeedGivesTheSameHeights()
        {
            var plan = WorldPlanner.Create(1, settings);
            var check = new WorldHeights(plan, settings).Check;
            Assert.AreEqual(check, new WorldHeights(WorldPlanner.Create(1, settings), settings).Check);
            Assert.AreNotEqual(plan.Check, check);
            Assert.AreNotEqual(check, new WorldHeights(WorldPlanner.Create(2, settings), settings).Check);
        }

        // Con el editor en Debug, 300 pasan de los 3 minutos que da NUnit.
        [Timeout(900000)]
        [TestCase(50)]
        [TestCase(300, Explicit = true)]
        public void FlatsStayFlatWithoutStepsAndTheHullFitsInThePaths(int seedCount)
        {
            float steepestOpen = 0f, steepestCanyon = 0f, steepestPath = 0f, highestInPath = 0f;
            var blockedSeeds = 0;
            for (var seed = 1; seed <= seedCount; seed++)
            {
                var (plan, heights) = TestMaps.Get(seed);
                var highest = 0f;
                for (var layer = 0; layer < plan.Layers.Length; layer++)
                {
                    foreach (var flat in plan.Layers[layer].Flats)
                    {
                        // El flotador no allana el suelo que tiene debajo.
                        if (!flat.AllowsMountain || plan.Layers[layer].Places.Contains(flat))
                        {
                            AssertIsFlat(plan, heights, layer, flat);
                        }
                    }

                    var steepest = FindSteepest(plan, heights, layer);
                    steepestOpen = Mathf.Max(steepestOpen, layer == 0 ? steepest : 0f);
                    steepestCanyon = Mathf.Max(steepestCanyon, layer == 0 ? 0f : steepest);
                    foreach (var path in plan.Layers[layer].Paths)
                    {
                        MeasurePath(heights, layer, path, ref steepestPath, ref highest);
                    }
                }

                blockedSeeds += highest > HullClearance ? 1 : 0;
                highestInPath = Mathf.Max(highestInPath, highest);
            }

            TestContext.WriteLine($"Pendiente máxima: capa 1, {ToDegrees(steepestOpen):F1}; las demás, {ToDegrees(steepestCanyon):F1}; "
                + $"en los caminos, {ToDegrees(steepestPath):F1}. Bajo el casco sube {highestInPath:F2} m como mucho. "
                + $"Semillas en las que no pasa: {blockedSeeds}.");

            // Las laderas de las montañas.
            Assert.Less(ToDegrees(steepestOpen), 88f, "Escalón en la primera capa");
            Assert.Less(ToDegrees(steepestCanyon), 80f, "Escalón en un cañón");
            Assert.Less(ToDegrees(steepestPath), MaxPathAngle, "Escalón en un camino");
            Assert.AreEqual(0, blockedSeeds, "El casco no pasa por algún camino");
        }

        // Comparado con el mismo mapa sin ellas.
        [Test]
        [Timeout(900000)]
        public void TheMountainsLeavePathsFlatsPortalsAndTheFloatFree()
        {
            var flatland = CreateWithoutHeight("mountains");
            try
            {
                for (var seed = 1; seed <= 50; seed++)
                {
                    var (plan, heights) = TestMaps.Get(seed);
                    var without = new WorldHeights(WorldPlanner.Create(seed, flatland), flatland);
                    AssertMountains(plan, heights, without);
                }
            }
            finally
            {
                Object.DestroyImmediate(flatland);
            }
        }

        void AssertMountains(WorldPlan plan, WorldHeights heights, WorldHeights without)
        {
            var layer = plan.Layers[0];
            for (var column = 0; column < heights.Side; column++)
            {
                for (var row = 0; row < heights.Side; row++)
                {
                    float x = ToMeters(column), z = ToMeters(row);
                    var height = heights.At(0, column, row);
                    Check(height < settings.MountainCeiling, "pasa del tope");
                    Check(new Vector2(x - settings.FloatPosition.x, z - settings.FloatPosition.y).magnitude > settings.FloatRadius
                        || height <= settings.FloatGroundTop + settings.Unevenness.Height / 2f + Tolerance, "toca el flotador");
                    Check(layer.Portals.TrueForAll(portal => portal.DistanceTo(x, z) > PortalClearing
                        || height <= portal.Height - PortalDrop), "tapa un portal");
                    Check(Mathf.Abs(height - without.At(0, column, row)) < Tolerance
                        || !IsInPath(layer, x, z)
                        && !layer.Flats.Exists(flat => !flat.AllowsMountain && flat.DistanceTo(x, z) <= flat.FlatRadius),
                        "montaña en un camino o un llano");

                    void Check(bool isValid, string what)
                    {
                        if (!isValid)
                        {
                            Assert.Fail($"Semilla {plan.Seed}, ({x}, {z}) a {height}: {what}");
                        }
                    }
                }
            }
        }

        WorldSettings CreateWithoutHeight(string noise)
        {
            var copy = Object.Instantiate(settings);
            var serialized = new SerializedObject(copy);
            serialized.FindProperty(noise + ".height").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        // Sin montañas: vigila las uniones de caminos y llanos.
        [Test]
        public void EachLayerHasItsShape([Values(1, 2, 3)] int seed)
        {
            var flatland = CreateWithoutHeight("mountains");
            var plan = WorldPlanner.Create(seed, flatland);
            var heights = new WorldHeights(plan, flatland);
            Object.DestroyImmediate(flatland);
            var canyonFloor = settings.Layers[1].Floor;
            var lowest = 0f;
            int gentle = 0, joined = 0, total = 0, walls = 0, goodWalls = 0;
            for (var x = -299f; x < 300f; x += WorldHeights.CellSize)
            {
                for (var z = -299f; z < 300f; z += WorldHeights.CellSize)
                {
                    if (!IsInHollow(plan, x, z))
                    {
                        lowest = Mathf.Min(lowest, heights.Height(0, x, z));
                        var slope = ToDegrees(heights.Slope(0, x, z));
                        gentle += slope < 20f ? 1 : 0;
                        joined += slope < MaxJoinAngle ? 1 : 0;
                        total++;
                    }

                    // Media pared: ni el pie, ni la cima, ni el suelo que sube junto al borde del mapa.
                    var toBorder = settings.HalfSize - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                    if (toBorder > settings.BorderWidth && heights.Height(1, x, z) > canyonFloor + 15f && heights.Height(1, x, z) < canyonFloor + 40f)
                    {
                        var slope = ToDegrees(heights.Slope(1, x, z));
                        goodWalls += slope >= 50f && slope <= 70f ? 1 : 0;
                        walls++;
                    }
                }
            }

            TestContext.WriteLine($"Suave: {100f * gentle / total:F1} %. Paredes de 50 a 70 grados: {100f * goodWalls / walls:F1} %.");
            Assert.GreaterOrEqual(lowest, -504f - settings.Unevenness.Height / 2f - Tolerance);
            Assert.Greater((float)joined / total, 0.95f);
            Assert.Greater((float)goodWalls / walls, 0.75f);
        }

        // Un cañón solo lo parece si se ven sus paredes: la niebla cierra a 40 m.
        [Test]
        public void MostOfTheCanyonPathsHaveAWallInSight()
        {
            const int seedCount = 30;
            int points = 0, withOne = 0, withBoth = 0;
            for (var seed = 1; seed <= seedCount; seed++)
            {
                var (plan, heights) = TestMaps.Get(seed);
                foreach (var path in plan.Layers[1].Paths)
                {
                    for (var i = 1; i < path.Points.Length; i++)
                    {
                        var left = HasWall(heights, path, i, -1f);
                        var right = HasWall(heights, path, i, 1f);
                        withOne += left || right ? 1 : 0;
                        withBoth += left && right ? 1 : 0;
                        points++;
                    }
                }
            }

            TestContext.WriteLine($"Con pared a la vista: {100f * withOne / points:F0} %. A los dos lados: {100f * withBoth / points:F0} %.");
            Assert.Greater((float)withOne / points, 0.7f);
            Assert.Greater((float)withBoth / points, 0.3f);
        }

        // Desde el centro del casco, roca a su altura o más arriba en ese lado del camino.
        static bool HasWall(WorldHeights heights, WorldPath path, int index, float side)
        {
            const float sight = 32f;
            const float eyes = 8f;
            var point = path.Points[index];
            var before = path.Points[index - 1];
            var along = new Vector2((float)(point.X - before.X), (float)(point.Z - before.Z)).normalized;
            for (var distance = (float)point.HalfWidth; distance <= sight; distance++)
            {
                var x = (float)point.X + along.y * side * distance;
                var z = (float)point.Z - along.x * side * distance;
                if (heights.Height(1, x, z) > point.Height + eyes)
                {
                    return true;
                }
            }

            return false;
        }

        // Los baches van encima de todo, menos de lo construido. Comparado con el mismo mapa sin ellos.
        [Test]
        public void TheUnevennessReachesPathsFlatsAndWalls([Values(1, 2, 3)] int seed)
        {
            var smooth = CreateWithoutHeight("unevenness");
            try
            {
                var (plan, heights) = TestMaps.Get(seed);
                var without = new WorldHeights(plan, smooth);
                for (var layer = 0; layer < plan.Layers.Length; layer++)
                {
                    float inPaths = 0f, inFlats = 0f, inWalls = 0f;
                    for (var column = 0; column < heights.Side; column++)
                    {
                        for (var row = 0; row < heights.Side; row++)
                        {
                            float x = ToMeters(column), z = ToMeters(row);
                            var change = Mathf.Abs(heights.At(layer, column, row) - without.At(layer, column, row));
                            var target = plan.Layers[layer];
                            if (target.Flats.Exists(flat => flat.DistanceTo(x, z) < flat.BuiltRadius))
                            {
                                Assert.Less(change, Tolerance, $"Baches bajo lo construido en ({x}, {z})");
                            }
                            else if (IsInPath(target, x, z))
                            {
                                Assert.LessOrEqual(change, settings.Unevenness.Height / 2f + Tolerance, $"La pared pisa el camino en ({x}, {z})");
                                inPaths = Mathf.Max(inPaths, change);
                            }
                            else if (target.Flats.Exists(flat => flat.DistanceTo(x, z) <= flat.FlatRadius))
                            {
                                inFlats = Mathf.Max(inFlats, change);
                            }
                            else if (without.Slope(layer, x, z) > 1.2f)
                            {
                                inWalls = Mathf.Max(inWalls, change);
                            }
                        }
                    }

                    TestContext.WriteLine($"Capa {layer + 1}: caminos {inPaths:F2} m, llanos {inFlats:F2}, paredes {inWalls:F2}.");
                    Assert.Greater(inPaths, settings.Unevenness.Height / 5f, "Caminos lisos");
                    Assert.Greater(inFlats, settings.Unevenness.Height / 5f, "Llanos lisos");
                    Assert.IsTrue(layer == 0 || inWalls > 1f, "Paredes lisas");
                }
            }
            finally
            {
                Object.DestroyImmediate(smooth);
            }
        }

        // De cada punto de la rejilla que cae dentro. Una depresión solo es llana en su borde.
        void AssertIsFlat(WorldPlan plan, WorldHeights heights, int layer, WorldSite flat)
        {
            if (layer == 0 && plan.Hollows.Contains(flat))
            {
                Assert.AreEqual(settings.HollowHeight, heights.Height(layer, flat.X, flat.Z), settings.Unevenness.Height / 2f + Tolerance,
                    $"Semilla {plan.Seed}");
                return;
            }

            var reach = (int)(flat.AllowsMountain ? WreckReach : flat.FlatRadius);
            for (var x = -reach; x <= reach; x += WorldHeights.CellSize)
            {
                for (var z = -reach; z <= reach; z += WorldHeights.CellSize)
                {
                    int column = ToIndex(flat.X + x), row = ToIndex(flat.Z + z);
                    var distance = flat.DistanceTo(ToMeters(column), ToMeters(row));
                    var allowed = distance < flat.BuiltRadius ? 0f : settings.Unevenness.Height / 2f;
                    if (distance <= reach
                        && Mathf.Abs((float)flat.Height - heights.At(layer, column, row)) > allowed + Tolerance)
                    {
                        Assert.Fail($"Semilla {plan.Seed}, capa {layer + 1}: ({ToMeters(column)}, {ToMeters(row)}) no es llano");
                    }
                }
            }
        }

        float FindSteepest(WorldPlan plan, WorldHeights heights, int layer)
        {
            var steepest = 0f;
            for (var x = 1 - settings.HalfSize; x < settings.HalfSize; x += WorldHeights.CellSize)
            {
                for (var z = 1 - settings.HalfSize; z < settings.HalfSize; z += WorldHeights.CellSize)
                {
                    if (layer > 0 || !IsInHollow(plan, x, z))
                    {
                        steepest = Mathf.Max(steepest, heights.Slope(layer, x, z));
                    }
                }
            }

            return steepest;
        }

        // En todo lo ancho de cada punto: la cuesta, y lo que sube el suelo sobre el centro.
        void MeasurePath(WorldHeights heights, int layer, WorldPath path, ref float steepest, ref float highest)
        {
            foreach (var point in path.Points)
            {
                var radius = (float)point.HalfWidth;
                float x = (float)point.X, z = (float)point.Z;
                var center = heights.Height(layer, x, z);
                for (var dx = -radius; dx <= radius; dx += WorldHeights.CellSize)
                {
                    for (var dz = -radius; dz <= radius; dz += WorldHeights.CellSize)
                    {
                        if (dx * dx + dz * dz <= radius * radius)
                        {
                            steepest = Mathf.Max(steepest, heights.Slope(layer, x + dx, z + dz));
                            highest = Mathf.Max(highest, heights.Height(layer, x + dx, z + dz) - center);
                        }
                    }
                }
            }
        }

        static bool IsInPath(WorldLayerPlan layer, float x, float z)
        {
            return layer.Paths.Exists(path => System.Array.Exists(path.Points,
                point => (point.X - x) * (point.X - x) + (point.Z - z) * (point.Z - z) <= point.HalfWidth * point.HalfWidth));
        }

        static bool IsInHollow(WorldPlan plan, float x, float z)
        {
            return plan.Hollows.Exists(hollow => hollow.DistanceTo(x, z) < hollow.FlatRadius + 2f * WorldHeights.CellSize);
        }

        int ToIndex(int meters) => (meters + settings.HalfSize) / WorldHeights.CellSize;

        int ToMeters(int index) => index * WorldHeights.CellSize - settings.HalfSize;

        static float ToDegrees(float slope) => Mathf.Atan(slope) * Mathf.Rad2Deg;
    }
}
