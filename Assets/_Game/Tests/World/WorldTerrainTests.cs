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

        readonly int seed;

        Scene scene;
        PhysicsScene physics;
        WorldSettings settings;
        WorldPlan plan;
        WorldTerrain terrain;
        Vector3 hullSize;
        int obstacles;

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

        // Avanza como Vessel. Si el casco va a solapar la roca sin que el primer barrido la vea, no puede perderse el golpe.
        [Test]
        public void TheHullNeverMissesAWall([Values(0f, 45f, 90f, 180f, 270f)] float heading, [Values(1f, -1f)] float sign)
        {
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
        [TestCase(OverMountains, -1f, 467f, TestName = "El suelo de la primera capa no tiene grietas")]
        [TestCase(-600f, 1f, 85f, TestName = "El techo de la segunda capa no tiene grietas")]
        public void OnlyTheBreachesAreOpen(float height, float direction, float length)
        {
            foreach (var point in ListPoints())
            {
                var toRim = DistanceToRim(point);
                if (Mathf.Abs(toRim) > RimTolerance)
                {
                    var hits = physics.Raycast(new Vector3(point.x, height, point.y), Vector3.up * direction, length, obstacles);
                    Assert.AreEqual(toRim > 0f, hits, $"En {point}");
                }
            }
        }

        [Test]
        public void TheHeightIsTheOneOfTheCollider([Values(0, 1)] int layer)
        {
            foreach (var point in ListPoints())
            {
                if (layer == 0 && DistanceToRim(point) < RimTolerance)
                {
                    continue;
                }

                var start = new Vector3(point.x, layer == 0 ? OverMountains : -600f, point.y);
                Assert.IsTrue(physics.Raycast(start, Vector3.down, out var hit, 520f, obstacles), $"Grieta en {point}");
                Assert.AreEqual(terrain.Heights.Height(layer, point.x, point.y), hit.point.y, Tolerance, $"En {point}");
            }
        }

        [Test]
        public void TheBorderIsClosedFromTheBottomToTheSurface()
        {
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (var side in sides)
            {
                var along = Vector3.Cross(Vector3.up, side);
                for (var offset = -Limit; offset <= Limit; offset += RayStep)
                {
                    for (var height = -705f; height < 5f; height += 2f * RayStep)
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
        public void TwoNodesHaveTheSameNormalsWhereTheyMeet()
        {
            var normals = new Dictionary<Vector3, Vector3>();
            var shared = 0;
            foreach (var part in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if (!part.name.StartsWith("Floor"))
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

            // En dos capas, cinco uniones de 301 puntos en cada dirección. En sus 25 cruces se juntan cuatro nodos: uno más.
            Assert.AreEqual(2 * (2 * 5 * 301 + 25), shared);
        }

        // El de choque, por todos los tramos. El visible es más largo que los más estrechos.
        [Test]
        public void TheHullFollowsEveryPathAndTurnsInIt([Values(0, 1)] int layer)
        {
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
        public void TheVisibleHullTurnsWhereThePathIsWide([Values(0, 1)] int layer)
        {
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
        public void TheHullCrossesTheBreaches([Values(0f, 45f, 90f)] float heading)
        {
            foreach (var breach in plan.Breaches)
            {
                Assert.IsFalse(CastHull(new Vector3(breach.X, -480f, breach.Z), Vector3.down, heading, out _), "Al bajar");
                Assert.IsFalse(CastHull(new Vector3(breach.X, -580f, breach.Z), Vector3.up, heading, out _), "Al subir");
            }
        }

        [Test]
        public void TheHullStopsInTheHollows([Values(0f, 45f, 90f)] float heading)
        {
            foreach (var hollow in plan.Hollows)
            {
                Assert.IsTrue(CastHull(new Vector3(hollow.X, -480f, hollow.Z), Vector3.down, heading, out var hit));
                var bottom = -480f - hit.distance - settings.PassageSize.y / 2f;
                Assert.That(bottom, Is.InRange(settings.HollowHeight, settings.Layers[0].Floor - Tolerance));
            }
        }

        [Test]
        public void AHiddenLayerDoesNotCollide()
        {
            var start = new Vector3(plan.Hollows[0].X, -490f, plan.Hollows[0].Z);
            terrain.SetLayerActive(0, false);
            try
            {
                Assert.IsTrue(physics.Raycast(start - Vector3.up * 60f, Vector3.up, 100f, obstacles), "Sin techo");
                Assert.IsFalse(physics.Raycast(start, Vector3.down, 25f, obstacles), "El suelo sigue");
            }
            finally
            {
                terrain.SetLayerActive(0, true);
            }

            Assert.IsTrue(physics.Raycast(start, Vector3.down, 25f, obstacles), "El suelo no vuelve");
        }

        // Para soltar o colocar algo lejos de todos.
        [Test]
        public void ShowingAllTheLayersBringsBackTheirGround()
        {
            var starts = new Vector3[plan.Layers.Length];
            for (var i = 0; i < starts.Length; i++)
            {
                var point = plan.Layers[i].Paths[0].Points[0];
                starts[i] = new Vector3((float)point.X, (float)point.Height + 20f, (float)point.Z);
                terrain.SetLayerActive(i, false);
            }

            terrain.ShowAllLayers();
            foreach (var start in starts)
            {
                Assert.IsTrue(physics.Raycast(start, Vector3.down, 25f, obstacles), $"Sin suelo bajo {start}");
            }
        }

        [Test]
        public void ALayerIsHiddenLittleByLittle()
        {
            var root = terrain.GetLayerRoot(1);
            terrain.SetLayerActive(1, false, 0.0);
            Assert.IsFalse(terrain.IsLayerActive(1));
            Assert.AreEqual(root.childCount, CountActive(root), "Sin presupuesto no toca nada");

            terrain.SetLayerActive(1, false, 0.00001);
            var left = CountActive(root);
            Assert.That(left, Is.GreaterThan(0).And.LessThan(root.childCount), "Una parte");

            // A medio apagar, lo que falta se enciende igual.
            terrain.SetLayerActive(1, true);
            Assert.AreEqual(root.childCount, CountActive(root));
        }

        static int CountActive(Transform root)
        {
            var count = 0;
            foreach (Transform part in root)
            {
                count += part.gameObject.activeSelf ? 1 : 0;
            }

            return count;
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
        float DistanceToRim(Vector2 point)
        {
            var nearest = float.PositiveInfinity;
            foreach (var breach in plan.Breaches)
            {
                nearest = Mathf.Min(nearest, (float)(breach.DistanceTo(point.x, point.y) - breach.Width / 2.0));
            }

            return nearest;
        }
    }
}
