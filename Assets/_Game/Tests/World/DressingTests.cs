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
    /// <summary>Dónde cae cada pieza del vestido, y el casco entre los sólidos.</summary>
    public sealed class DressingTests
    {
        // Las del diseño, en metros.
        const double PathMargin = 3.0;
        const double PortalClearing = 25.0;
        const double PlaceClearing = 25.0;
        const double Tolerance = 0.01;

        // Lo que se levanta el casco sobre el suelo al seguir un camino.
        const float HullClearance = 3f;

        // Del principio de un ramal, y de su borde, a su señal.
        const float BranchMouth = 125f;
        const float SignMargin = 11f;

        // En las laderas de las montañas casi no se apoya nada.
        static readonly float[] ExpectedPerNode = { 46f, 90f, 90f, 90f };

        WorldSettings world;
        DressingSettings settings;
        Vector3 hullSize;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            world = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            settings = AssetDatabase.LoadAssetAtPath<DressingSettings>("Assets/_Game/Settings/DressingSettings.asset");
            hullSize = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset").HullSize;
        }

        [Test]
        public void EveryModelIsMeasured()
        {
            Assert.AreEqual(40, settings.Models.Count);
            foreach (var model in settings.Models)
            {
                Assert.IsNotNull(model.Mesh);
                Assert.Greater(model.Height, 0f, model.Mesh.name);
                Assert.GreaterOrEqual(model.Radius, model.FootRadius, model.Mesh.name);
                Assert.Greater(model.FootRadius, 0f, model.Mesh.name);
                Assert.AreEqual(model.Shape == DressingShape.Mesh, model.Mesh.isReadable, model.Mesh.name);
            }

            foreach (var layer in settings.Layers)
            {
                var rows = new[]
                {
                    layer.Flat, layer.Slope, layer.NearBreach, layer.NearBase, layer.Rare, layer.PathLights, layer.ToBreach,
                    layer.ToBase
                };
                foreach (var row in rows)
                {
                    Assert.IsNotEmpty(row.Groups);
                    foreach (var group in row.Groups)
                    {
                        Assert.IsNotEmpty(group.Models);
                        Assert.Greater(group.Scales.x, 0f);
                        Assert.GreaterOrEqual(group.Scales.y, group.Scales.x);
                        Assert.That(group.Models, Is.All.InRange(1, settings.Models.Count));
                    }
                }
            }
        }

        [Test]
        public void TheSameSeedGivesTheSamePieces([Values(0, 1, 2, 3)] int layer)
        {
            var first = Create(WorldPlanner.Create(1, world), layer);
            var second = Create(WorldPlanner.Create(1, world), layer);
            for (var node = 0; node < first.Length; node++)
            {
                CollectionAssert.AreEqual(first[node], second[node]);
            }
        }

        [Test]
        public void ThePiecesLeaveTheirZonesFreeAndHaveTheirDensity([Values(0, 1, 2, 3)] int layer)
        {
            const int seedCount = 50;
            var total = 0;
            for (var seed = 1; seed <= seedCount; seed++)
            {
                var (plan, heights) = TestMaps.Get(seed);
                foreach (var node in Create(plan, heights, layer))
                {
                    foreach (var piece in node)
                    {
                        AssertIsInItsPlace(plan, layer, piece);
                        total++;
                    }
                }
            }

            var perNode = (float)total / seedCount / 36f;
            TestContext.WriteLine($"Piezas por nodo: {perNode:F0}");
            Assert.That(perNode, Is.EqualTo(ExpectedPerNode[layer]).Within(15).Percent);
        }

        [Test]
        public void EveryBranchSaysWhereItGoes([Values(0, 1, 2, 3)] int layer)
        {
            for (var seed = 1; seed <= 20; seed++)
            {
                var (plan, heights) = TestMaps.Get(seed);
                var nodes = Create(plan, heights, layer);
                foreach (var path in plan.Layers[layer].Paths)
                {
                    if (path.IsShortcut && !settings.Layers[layer].HasShortcutSigns)
                    {
                        continue;
                    }

                    var isToBase = plan.Layers[layer].Places.Contains(path.Destination);
                    var row = isToBase ? settings.Layers[layer].ToBase : settings.Layers[layer].ToBreach;
                    Assert.IsTrue(HasSign(nodes, path, row.Groups[0].Models[0] - 1), $"Semilla {seed}, a ({path.Destination.X}, {path.Destination.Z})");
                }
            }
        }

        // El recorrido de WorldTerrainTests, con los sólidos y los lugares puestos.
        [Test]
        public void TheHullFollowsEveryPathBetweenTheSolids([Values(1, 2, 3)] int seed, [Values(0, 1, 2, 3)] int layer)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var terrain = MapPreview.CreateTerrain(seed, scene, layer);
            try
            {
                MapPreview.AddDressing(terrain, seed, layer);
                MapPreview.AddPlaces(terrain, seed, layer);
                Physics.SyncTransforms();
                var plan = WorldPlanner.Create(seed, world);
                foreach (var path in plan.Layers[layer].Paths)
                {
                    AssertHullFollows(scene.GetPhysicsScene(), terrain, plan, layer, path);
                }
            }
            finally
            {
                Close(scene, terrain);
            }
        }

        [Test]
        public void SmallPiecesAreDrawnOnlyNearAndAreReused()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var terrain = MapPreview.CreateTerrain(1, scene);
            try
            {
                var dressing = MapPreview.AddDressing(terrain, 1);
                var path = WorldPlanner.Create(1, world).Layers[0].Paths[0];
                var point = path.Points[path.Points.Length / 2];
                var near = new Vector3((float)point.X, (float)point.Height + 5f, (float)point.Z);
                var other = new Vector3(-150f, -480f, 150f);
                RefreshUntilSettled(dressing, near);
                Assert.Greater(CountDrawn(terrain, near), 50);
                RefreshUntilSettled(dressing, other);
                var viewCount = dressing.transform.GetComponentsInChildren<DressingView>().Length;
                for (var i = 0; i < 10; i++)
                {
                    RefreshUntilSettled(dressing, near);
                    RefreshUntilSettled(dressing, other);
                }

                Assert.LessOrEqual(dressing.transform.GetComponentsInChildren<DressingView>().Length, viewCount + 60);
                CountDrawn(terrain, other);
            }
            finally
            {
                Close(scene, terrain);
            }
        }

        static void Close(Scene scene, WorldTerrain terrain)
        {
            foreach (var part in terrain.GetComponentsInChildren<MeshFilter>(true))
            {
                // Las del terreno son de este mapa. Las demás, del proyecto.
                if (!AssetDatabase.Contains(part.sharedMesh))
                {
                    Object.DestroyImmediate(part.sharedMesh);
                }
            }

            EditorSceneManager.ClosePreviewScene(scene);
        }

        List<DressingPiece>[] Create(WorldPlan plan, int layer) => Create(plan, new WorldHeights(plan, world), layer);

        List<DressingPiece>[] Create(WorldPlan plan, WorldHeights heights, int layer)
        {
            return DressingPlanner.Create(plan, world, settings, heights, layer);
        }

        void AssertIsInItsPlace(WorldPlan plan, int layer, DressingPiece piece)
        {
            var model = settings.Models[piece.Model];
            var radius = model.Radius * piece.Scale - Tolerance;
            var x = piece.Position.x;
            var z = piece.Position.z;
            foreach (var place in plan.Layers[layer].Places)
            {
                Check(place, PlaceClearing, "lugar");
            }

            if (!model.IsSolid)
            {
                return;
            }

            foreach (var flat in plan.Layers[layer].Flats)
            {
                Check(flat, flat.FlatRadius, "llano");
            }

            foreach (var portal in plan.Layers[layer].Portals)
            {
                Check(portal, PortalClearing, "portal");
            }

            foreach (var path in plan.Layers[layer].Paths)
            {
                foreach (var point in path.Points)
                {
                    var distance = Vector2.Distance(new Vector2(x, z), new Vector2((float)point.X, (float)point.Z));
                    if (distance < point.HalfWidth + PathMargin + radius)
                    {
                        Assert.Fail($"Semilla {plan.Seed}, capa {layer + 1}: {model.Mesh.name} en un camino, en ({x}, {z})");
                    }
                }
            }

            void Check(WorldSite site, double clearing, string zone)
            {
                if (site.DistanceTo(x, z) < clearing + radius)
                {
                    Assert.Fail($"Semilla {plan.Seed}, capa {layer + 1}: {model.Mesh.name} en un {zone}, en ({x}, {z})");
                }
            }
        }

        static bool HasSign(List<DressingPiece>[] nodes, WorldPath path, int model)
        {
            var start = new Vector2((float)path.Points[0].X, (float)path.Points[0].Z);
            foreach (var node in nodes)
            {
                foreach (var piece in node)
                {
                    var position = new Vector2(piece.Position.x, piece.Position.z);
                    if (piece.Model != model || Vector2.Distance(position, start) > BranchMouth)
                    {
                        continue;
                    }

                    foreach (var point in path.Points)
                    {
                        if (Vector2.Distance(position, new Vector2((float)point.X, (float)point.Z)) < point.HalfWidth + SignMargin)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        void AssertHullFollows(PhysicsScene physics, WorldTerrain terrain, WorldPlan plan, int layer, WorldPath path)
        {
            // El camino acaba en el centro de su lugar: se para en su llano, antes de la base.
            for (var i = 1; i < path.Points.Length; i++)
            {
                if (IsInPlace(plan.Layers[layer], path.Points[i]))
                {
                    continue;
                }

                var from = GetHullCenter(terrain, layer, path.Points[i - 1]);
                var to = GetHullCenter(terrain, layer, path.Points[i]);
                var move = to - from;
                var heading = Quaternion.LookRotation(new Vector3(move.x, 0f, move.z));
                for (var angle = 0f; HasRoomToTurn(path.Points[i]) && angle < 180f; angle += 30f)
                {
                    var hits = physics.OverlapBox(to, hullSize / 2f, new Collider[1], Quaternion.Euler(0f, angle, 0f),
                        LayerMask.GetMask("World"));
                    Assert.AreEqual(0, hits, $"No gira en {to}");
                }

                Assert.IsFalse(physics.BoxCast(from, hullSize / 2f, move.normalized, out var hit, heading, move.magnitude,
                    LayerMask.GetMask("World")), $"Choca en {hit.point}");
            }
        }

        // En lo más estrecho de la segunda capa, entre sólidos, solo pasa: la vuelta se da antes o después.
        bool HasRoomToTurn(WorldPoint point)
        {
            var diagonal = new Vector2(hullSize.x, hullSize.z).magnitude;
            return point.HalfWidth + PathMargin > diagonal / 2.0;
        }

        bool IsInPlace(WorldLayerPlan layer, WorldPoint point)
        {
            var reach = world.PassageDiagonal / 2.0;
            return layer.Places.Exists(place => place.DistanceTo(point.X, point.Z) < place.FlatRadius + reach);
        }

        Vector3 GetHullCenter(WorldTerrain terrain, int layer, WorldPoint point)
        {
            float x = (float)point.X, z = (float)point.Z;
            return new Vector3(x, terrain.Heights.Height(layer, x, z) + hullSize.y / 2f + HullClearance, z);
        }

        // Un cubo de 1 m, con el casco girado 90 grados: dentro de las salas, también hacia popa, o al costado, fuera.
        [TestCase(0f, 0f, true)]
        [TestCase(-16f, 0f, true)]
        [TestCase(-16f, 3.5f, false)]
        [TestCase(0f, 60f, false)]
        public void HidesPiecesInsideTheRooms(float alongHull, float aside, bool isHidden)
        {
            var hull = Matrix4x4.TRS(new Vector3(100f, -200f, 50f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            var rooms = new Bounds(new Vector3(0f, 0f, -10f), new Vector3(5f, 4f, 30f));
            var view = DressingView.Create(null, null);
            try
            {
                var place = hull.MultiplyPoint3x4(new Vector3(aside, 0f, alongHull));
                view.Show(Resources.GetBuiltinResource<Mesh>("Cube.fbx"), new DressingPiece(0, 1f, place, Vector3.up, Vector3.forward));

                view.HideIfTouches(rooms, hull.inverse);
                Assert.AreEqual(isHidden, view.GetComponent<MeshRenderer>().forceRenderingOff);

                view.Unhide();
                Assert.IsFalse(view.GetComponent<MeshRenderer>().forceRenderingOff);
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
            }
        }

        static void RefreshUntilSettled(Dressing dressing, Vector3 eye)
        {
            for (var frame = 0; frame < 100; frame++)
            {
                dressing.Refresh(eye);
            }
        }

        // Las que se guardan y se sacan son las que cuelgan del vestido. Las altas, de su capa.
        int CountDrawn(WorldTerrain terrain, Vector3 eye)
        {
            var count = 0;
            foreach (var view in terrain.GetComponentsInChildren<DressingView>())
            {
                // Las altas se ven siempre.
                var height = view.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * view.transform.lossyScale.y;
                if (view.GetComponent<MeshRenderer>().enabled && height <= settings.AlwaysShownHeight)
                {
                    Assert.LessOrEqual(Vector3.Distance(view.transform.position, eye), settings.HideDistance);
                    count++;
                }
            }

            return count;
        }
    }
}
