using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Piloting;
using Submarine.World.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.World.Tests
{
    /// <summary>Mallas y colisión de un mapa, en una escena aparte con su propia física.</summary>
    [TestFixture(1)]
    [TestFixture(2)]
    [TestFixture(3)]
    public sealed class WorldTerrainTests
    {
        const float Limit = 293f;

        // No cae siempre en los vértices. Las uniones entre nodos se miran aparte.
        const float RayStep = 3.1f;

        // El borde es un polígono de 64 lados: entre dos vértices se mete 3 cm.
        const float RimTolerance = 0.1f;
        const float Tolerance = 0.01f;

        // Lo que se levanta el casco sobre el suelo al seguir un camino.
        const float HullClearance = 3f;
        const float TurnEvery = 20f;

        // Por encima de todas las montañas.
        const float OverMountains = -50f;

        // Metros sobre el suelo de un cañón, por encima de sus mesetas.
        const float OverCanyon = 150f;

        readonly int seed;

        Scene scene;
        PhysicsScene physics;
        WorldSettings settings;
        WorldPlan plan;
        WorldTerrain terrain;
        Vector3 hullSize;
        int obstacles;
        int shownLayer;

        public WorldTerrainTests(int seed)
        {
            this.seed = seed;
        }

        [OneTimeSetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            physics = scene.GetPhysicsScene();
            settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            hullSize = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset").HullSize;
            plan = WorldPlanner.Create(seed, settings);
            terrain = MapPreview.CreateTerrain(seed, scene);
            obstacles = LayerMask.GetMask("World");
            Physics.SyncTransforms();
        }

        void Show(int layer)
        {
            if (shownLayer != layer)
            {
                terrain.Load(layer);
                shownLayer = layer;
                Physics.SyncTransforms();
            }
        }

        // Avanza como Vessel. Si el casco va a solapar la roca sin que el primer barrido la vea, no puede perderse el golpe.
        [Test]
        public void TheHullNeverMissesAWall([Values(0f, 45f, 90f, 180f, 270f)] float heading, [Values(1f, -1f)] float sign)
        {
            Show(0);
            const float start = 278f;
            const float step = 0.27f;
            const float margin = 0.05f;
            var size = hullSize;
            var rotation = Quaternion.Euler(0f, heading, 0f);
            var direction = rotation * Vector3.forward * sign;
            int count = 0, missed = 0;
            for (var wall = 0; wall < 4; wall++)
            {
                var outward = Quaternion.Euler(0f, 90f * wall, 0f) * Vector3.forward;
                if (Vector3.Dot(direction, outward) < 0.5f)
                {
                    continue;
                }

                for (var along = -200f; along <= 200f; along += 10f)
                {
                    for (var height = -40f; height > -480f; height -= 40f)
                    {
                        var position = outward * start + Vector3.Cross(Vector3.up, outward) * along + Vector3.up * height;
                        if (position.y < terrain.Heights.Height(0, position.x, position.z) || Overlaps(position))
                        {
                            continue;
                        }

                        for (var i = 0; i < 100; i++, position += direction * step)
                        {
                            var isSeen = physics.BoxCast(position, size / 2f, direction, out _, rotation, step + margin, obstacles);
                            if (!isSeen && !Overlaps(position + direction * step))
                            {
                                continue;
                            }

                            count++;
                            if (!isSeen && !Vessel.TryFindOverlap(physics, position, size, heading, direction, step, obstacles, out _))
                            {
                                missed++;
                            }

                            break;
                        }
                    }
                }
            }

            Assert.Greater(count, 100, "Sitios");
            Assert.AreEqual(0, missed, $"Golpes perdidos de {count}");

            bool Overlaps(Vector3 center) => physics.OverlapBox(center, size / 2f, new Collider[1], rotation, obstacles) > 0;
        }

        // Por los dos lados de cada brecha y con cualquier rumbo: donde aparece cabe el casco que se ve, y no vuelve a cruzar.
        [Test]
        public void TheHullFitsWhereItAppears([Values(0, 1, 2)] int upper, [Values] bool isDown,
            [Values(0f, 30f, 60f, 90f, 120f, 150f)] float heading)
        {
            var from = isDown ? upper : upper + 1;
            var to = isDown ? upper + 1 : upper;
            Show(to);
            var limits = settings.Layers[from];
            var height = isDown ? limits.Floor - settings.CrossingDepth : limits.Top + settings.CrossingDepth;
            foreach (var breach in plan.Layers[upper].FloorBreaches)
            {
                var hull = new Vector3(breach.X + 5f, height, breach.Z);
                Assert.IsTrue(WorldMap.TryFindCrossing(plan, settings, from, hull, out var layer, out var exit));
                Assert.AreEqual(to, layer);
                Assert.AreEqual(new Vector2(breach.X, breach.Z), new Vector2(exit.x, exit.z));
                Assert.AreEqual(0, physics.OverlapBox(exit, settings.PassageSize / 2f, new Collider[1], Quaternion.Euler(0f, heading, 0f), obstacles));
                Assert.IsFalse(WorldMap.TryFindCrossing(plan, settings, layer, exit, out _, out _));
            }
        }

        // Una depresión es casi tan honda como lo que hay que entrar en un pozo.
        [Test]
        public void OnlyTheShaftsLeadToTheOtherTrench()
        {
            var depth = settings.Layers[0].Floor - settings.CrossingDepth;
            var breach = plan.Layers[0].FloorBreaches[0];
            var hollow = plan.Hollows[0];
            Assert.IsFalse(WorldMap.TryFindCrossing(plan, settings, 0, new Vector3(hollow.X, depth - 1f, hollow.Z), out _, out _));
            Assert.IsFalse(WorldMap.TryFindCrossing(plan, settings, 0, new Vector3(breach.X, depth + 0.1f, breach.Z), out _, out _));

            // Bajo una brecha del techo no hay otra en el suelo, y del fondo de la última no se pasa.
            Assert.IsFalse(WorldMap.TryFindCrossing(plan, settings, 1, new Vector3(breach.X, settings.Layers[1].Floor - 50f, breach.Z), out _, out _));
            var last = plan.Layers.Length - 1;
            var arrival = plan.Layers[last].CeilingBreaches[0];
            Assert.IsFalse(WorldMap.TryFindCrossing(plan, settings, last, new Vector3(arrival.X, settings.Layers[last].Floor - 50f, arrival.Z), out _, out _));
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            foreach (var part in terrain.GetComponentsInChildren<MeshFilter>(true))
            {
                Object.DestroyImmediate(part.sharedMesh);
            }

            EditorSceneManager.ClosePreviewScene(scene);
        }

        // Ninguno llega a la otra cara de la roca.
        [TestCase(0, false, 450f)]
        [TestCase(1, false, OverCanyon)]
        [TestCase(2, false, OverCanyon)]
        [TestCase(3, false, OverCanyon)]
        [TestCase(1, true, 80f)]
        [TestCase(2, true, 80f)]
        [TestCase(3, true, 80f)]
        public void OnlyTheBreachesAreOpen(int layer, bool isCeiling, float distance)
        {
            Show(layer);
            var limits = settings.Layers[layer];
            var height = isCeiling ? limits.Top - distance : limits.Floor + distance;
            var direction = isCeiling ? 1f : -1f;
            var length = distance + (isCeiling ? 5f : 17f);
            var breaches = isCeiling ? plan.Layers[layer].CeilingBreaches : plan.Layers[layer].FloorBreaches;
            foreach (var point in ListPoints())
            {
                var toRim = DistanceToRim(point, breaches);
                if (Mathf.Abs(toRim) > RimTolerance)
                {
                    var hits = physics.Raycast(new Vector3(point.x, height, point.y), Vector3.up * direction, length, obstacles);
                    Assert.AreEqual(toRim > 0f, hits, $"En {point}");
                }
            }
        }

        [Test]
        public void TheHeightIsTheOneOfTheCollider([Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            foreach (var point in ListPoints())
            {
                if (DistanceToRim(point, plan.Layers[layer].FloorBreaches) < RimTolerance)
                {
                    continue;
                }

                var start = new Vector3(point.x, layer == 0 ? OverMountains : settings.Layers[layer].Floor + OverCanyon, point.y);
                Assert.IsTrue(physics.Raycast(start, Vector3.down, out var hit, 520f, obstacles), $"Grieta en {point}");
                Assert.AreEqual(terrain.Heights.Height(layer, point.x, point.y), hit.point.y, Tolerance, $"En {point}");
            }
        }

        [Test]
        public void TheBorderIsClosedFromTheBottomToTheTop([Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (var side in sides)
            {
                var along = Vector3.Cross(Vector3.up, side);
                for (var offset = -Limit; offset <= Limit; offset += RayStep)
                {
                    for (var height = settings.Layers[layer].Floor - 5f; height < settings.Layers[layer].Top + 5f; height += 2f * RayStep)
                    {
                        // Desde muy cerca: así no se cruza el suelo que sube.
                        var start = side * 293.9f + along * offset + Vector3.up * height;
                        Assert.IsTrue(physics.Raycast(start, side, out var hit, 6.2f, obstacles), $"Grieta en {start}");
                        Assert.LessOrEqual(Vector3.Dot(hit.point, side), settings.HalfSize + Tolerance);
                    }
                }
            }
        }

        [Test]
        public void TwoNodesHaveTheSameNormalsWhereTheyMeet([Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            var normals = new Dictionary<Vector3, Vector3>();
            var shared = 0;
            foreach (var part in terrain.GetComponentsInChildren<MeshFilter>())
            {
                // Los pozos no: su arista con el suelo es viva.
                if (!part.name.StartsWith("Floor "))
                {
                    continue;
                }

                var vertices = part.sharedMesh.vertices;
                var partNormals = part.sharedMesh.normals;
                for (var i = 0; i < vertices.Length; i++)
                {
                    if (!normals.TryAdd(vertices[i], partNormals[i]))
                    {
                        Assert.AreEqual(normals[vertices[i]], partNormals[i], $"En {vertices[i]}");
                        shared++;
                    }
                }
            }

            // Cinco uniones de 301 puntos en cada dirección. En sus 25 cruces se juntan cuatro nodos: uno más.
            Assert.AreEqual(2 * 5 * 301 + 25, shared);
        }

        // El de choque, por todos los tramos. El visible es más largo que los más estrechos.
        [Test]
        public void TheHullFollowsEveryPathAndTurnsInIt([Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            foreach (var path in plan.Layers[layer].Paths)
            {
                var sinceTurn = TurnEvery;
                for (var i = 1; i < path.Points.Length; i++)
                {
                    var from = GetHullCenter(layer, path.Points[i - 1]);
                    var to = GetHullCenter(layer, path.Points[i]);
                    var move = to - from;
                    var heading = Quaternion.LookRotation(new Vector3(move.x, 0f, move.z));
                    Assert.IsFalse(Overlaps(from, hullSize, heading), $"Encajado en {from}");
                    Assert.IsFalse(physics.BoxCast(from, hullSize / 2f, move.normalized, out var hit, heading,
                        move.magnitude, obstacles), $"Choca en {hit.point}");

                    sinceTurn += move.magnitude;
                    if (sinceTurn >= TurnEvery)
                    {
                        sinceTurn = 0f;
                        for (var angle = 0f; angle < 180f; angle += 10f)
                        {
                            Assert.IsFalse(Overlaps(from, hullSize, Quaternion.Euler(0f, angle, 0f)), $"No gira en {from}");
                        }
                    }
                }
            }
        }

        // Donde el camino tiene todo su ancho cabe el casco que se ve, con cualquier rumbo.
        [Test]
        public void TheVisibleHullTurnsWhereThePathIsWide([Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            var count = 0;
            foreach (var path in plan.Layers[layer].Paths)
            {
                foreach (var point in path.Points)
                {
                    if (path.IsShortcut || point.HalfWidth < path.HalfWidth)
                    {
                        continue;
                    }

                    count++;
                    var center = GetCenter(layer, point, settings.PassageSize.y);
                    for (var angle = 0f; angle < 180f; angle += 30f)
                    {
                        Assert.IsFalse(Overlaps(center, settings.PassageSize, Quaternion.Euler(0f, angle, 0f)), $"No gira en {center}");
                    }
                }
            }

            Assert.Greater(count, 0);
        }

        [Test]
        public void TheHullEntersTheWholeShaftOfTheBreaches([Values(0f, 45f, 90f)] float heading)
        {
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                Show(layer);
                AssertShafts(plan.Layers[layer].FloorBreaches, settings.Layers[layer].Floor + 20f, Vector3.down);
                AssertShafts(plan.Layers[layer].CeilingBreaches, settings.Layers[layer].Top - 20f, Vector3.up);
            }

            // Hasta la tapa del pozo, ni antes ni más allá.
            void AssertShafts(List<WorldSite> breaches, float start, Vector3 direction)
            {
                foreach (var breach in breaches)
                {
                    Assert.IsTrue(CastHull(new Vector3(breach.X, start, breach.Z), direction, heading, out var hit), "Sin tapa");
                    Assert.AreEqual(20f + settings.ShaftDepth - settings.PassageSize.y / 2f, hit.distance, 0.5f);
                }
            }
        }

        [Test]
        public void TheHullStopsInTheHollows([Values(0f, 45f, 90f)] float heading)
        {
            Show(0);
            foreach (var hollow in plan.Hollows)
            {
                Assert.IsTrue(CastHull(new Vector3(hollow.X, -480f, hollow.Z), Vector3.down, heading, out var hit));
                var bottom = -480f - hit.distance - settings.PassageSize.y / 2f;
                Assert.That(bottom, Is.InRange(settings.HollowHeight, settings.Layers[0].Floor - Tolerance));
            }
        }

        // Las piezas se reutilizan: no puede quedar nada de la otra fosa.
        [Test]
        public void AfterChangingTrenchOnlyTheLoadedOneCollides()
        {
            var hollow = new Vector3(plan.Hollows[0].X, 0f, plan.Hollows[0].Z);
            foreach (var layer in new[] { 0, 1, 3, 0, 2, 1 })
            {
                Show(layer);
                var limits = settings.Layers[layer];

                // Desde arriba del todo se cruza todo su alto: solo está su suelo. Y sobre él, solo su techo.
                Assert.IsTrue(physics.Raycast(hollow + Vector3.up * (limits.Top - 1f), Vector3.down, out var hit, 2100f, obstacles), "Sin suelo");
                Assert.AreEqual(terrain.Heights.Height(layer, hollow.x, hollow.z), hit.point.y, Tolerance, $"Suelo de la {layer + 1}");
                Assert.AreEqual(layer > 0, physics.Raycast(hit.point + Vector3.up, Vector3.up, out hit, 2100f, obstacles), $"Techo de la {layer + 1}");
                Assert.IsTrue(layer == 0 || Mathf.Abs(hit.point.y - limits.Top) < Tolerance, $"Techo de la {layer + 1}");
            }
        }

        // Todo el mapa, y las uniones entre nodos.
        static IEnumerable<Vector2> ListPoints()
        {
            for (var x = -Limit; x <= Limit; x += RayStep)
            {
                for (var z = -Limit; z <= Limit; z += RayStep)
                {
                    yield return new Vector2(x, z);
                }

                for (var seam = -200f; seam <= 200f; seam += WorldMeshes.NodeSize)
                {
                    yield return new Vector2(x, seam);
                    yield return new Vector2(seam, x);
                }
            }
        }

        Vector3 GetHullCenter(int layer, WorldPoint point) => GetCenter(layer, point, hullSize.y);

        Vector3 GetCenter(int layer, WorldPoint point, float height)
        {
            float x = (float)point.X, z = (float)point.Z;
            return new Vector3(x, terrain.Heights.Height(layer, x, z) + height / 2f + HullClearance, z);
        }

        bool Overlaps(Vector3 center, Vector3 size, Quaternion heading)
        {
            return physics.OverlapBox(center, size / 2f, new Collider[1], heading, obstacles) > 0;
        }

        bool CastHull(Vector3 start, Vector3 direction, float heading, out RaycastHit hit)
        {
            return physics.BoxCast(start, settings.PassageSize / 2f, direction, out hit, Quaternion.Euler(0f, heading, 0f),
                100f, obstacles);
        }

        // Negativa dentro de una brecha.
        static float DistanceToRim(Vector2 point, List<WorldSite> breaches)
        {
            var nearest = float.PositiveInfinity;
            foreach (var breach in breaches)
            {
                nearest = Mathf.Min(nearest, (float)(breach.DistanceTo(point.x, point.y) - breach.Width / 2.0));
            }

            return nearest;
        }
    }
}
