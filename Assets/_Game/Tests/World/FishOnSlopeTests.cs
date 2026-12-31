using System;
using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Fauna;
using Submarine.Piloting;
using Submarine.World.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Submarine.World.Tests
{
    /// <summary>Un pez que ya toca el terreno sale de él. En la escena abierta: FishPaths usa la física de todos.</summary>
    public sealed class FishOnSlopeTests
    {
        const int Seed = 1;
        const float RayLength = 300f;

        // Por encima de todas las montañas, hasta el fondo.
        const float OverMountains = -50f;
        const float LongRay = 460f;
        const float LegDistance = 12f;
        const float Tolerance = 0.01f;

        // Parte del radio a la que está su centro de la superficie: metido en ella a medias.
        const float Overlap = 0.5f;

        WorldTerrain terrain;
        FaunaSettings settings;
        FishPaths paths;
        FaunaLayer fauna;
        int shownLayer;
        float radius;
        int solids;

        [OneTimeSetUp]
        public void SetUp()
        {
            terrain = MapPreview.CreateTerrain(Seed, default);
            settings = AssetDatabase.LoadAssetAtPath<FaunaSettings>("Assets/_Game/Settings/FaunaSettings.asset");
            radius = AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/TunaBehavior.asset").Radius;
            solids = LayerMask.GetMask("World");
            paths = new FishPaths(solids, solids);
        }

        // La mayoría mira la primera fosa.
        [SetUp]
        public void ShowFirst() => Show(0);

        [TearDown]
        public void RestoreSea() => SeaLevel.Height = 0f;

        void Show(int layer)
        {
            var world = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            SeaLevel.Height = world.GetSurface(layer);
            fauna = settings.Layers[layer];
            if (shownLayer != layer)
            {
                terrain.Load(layer);
                shownLayer = layer;
            }

            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            foreach (var part in terrain.GetComponentsInChildren<MeshFilter>(true))
            {
                Object.DestroyImmediate(part.sharedMesh);
            }

            Object.DestroyImmediate(terrain.gameObject);
        }

        // Si solo se separa un palmo, el siguiente tramo vuelve a rozarlo.
        [Test]
        public void SwimsAwayFromAFlatFloorForTheWholeLeg()
        {
            // Bajo una base: lo único sin baches.
            var site = WorldPlanner.Create(Seed, AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset")).Layers[0].Places[0];
            var from = new Vector3(site.X, (float)site.Height + radius * Overlap, site.Z);
            var end = paths.FindLeg(from, Vector3.forward, LegDistance, radius, fauna.MinDepth, fauna.MaxDepth);
            Assert.Less(Vector3.Distance(from + Vector3.up * LegDistance, end), Tolerance);
        }

        [Test]
        public void LeavesASlope() => AssertLeaves(Grid(OverMountains, Vector3.down), hit => IsTilted(hit, 15f, 30f) && hit.point.y > -492f, LongRay);

        [Test]
        public void LeavesAMountain() => AssertLeaves(Grid(OverMountains, Vector3.down), hit => IsTilted(hit, 60f, 85f) && hit.point.y > -450f, LongRay);

        [Test]
        public void LeavesACanyonWall()
        {
            Show(1);
            AssertLeaves(Grid(-400f, Vector3.down), hit => IsTilted(hit, 50f, 70f));
        }

        [Test]
        public void LeavesTheCeiling()
        {
            Show(1);
            AssertLeaves(Grid(400f, Vector3.up), hit => hit.point.y < 501f && hit.normal.y < -0.9f);
        }

        [Test]
        public void LeavesTheBorder([Values(0f, 90f, 180f, 270f)] float heading, [Values(0, 1, 2, 3)] int layer)
        {
            Show(layer);
            var rotation = Quaternion.Euler(0f, heading, 0f);
            var rays = new List<Ray>();
            for (var along = -240f; along <= 240f; along += 30f)
            {
                rays.Add(new Ray(rotation * new Vector3(along, layer == 0 ? -100f : 30f, 270f), rotation * Vector3.forward));
            }

            AssertLeaves(rays, _ => true);
        }

        // Lo libre más cercano está al otro lado de la superficie de enfrente, que es roca.
        [Test]
        public void StaysPutBetweenTwoFacingSurfacesCloserThanItsSize()
        {
            var floor = new Vector3(2000f, -100f, 0f);
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-5f, 0f, -5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, 5f), new Vector3(5f, 0f, -5f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var lower = CreateSurface(mesh, floor, Quaternion.identity);
            var upper = CreateSurface(mesh, floor + Vector3.up * (radius * 1.5f), Quaternion.Euler(180f, 0f, 0f));
            try
            {
                Physics.SyncTransforms();
                var from = floor + Vector3.up * (radius * Overlap);
                    var end = paths.FindLeg(from, Vector3.forward, LegDistance, radius, fauna.MinDepth, fauna.MaxDepth);
                Assert.Less(Vector3.Distance(from, end), Tolerance, $"Acaba en {end}");
            }
            finally
            {
                Object.DestroyImmediate(lower);
                Object.DestroyImmediate(upper);
                Object.DestroyImmediate(mesh);
            }
        }

        static GameObject CreateSurface(Mesh mesh, Vector3 position, Quaternion rotation)
        {
            var surface = new GameObject("Surface", typeof(MeshCollider)) { layer = LayerMask.NameToLayer("World") };
            surface.transform.SetPositionAndRotation(position, rotation);
            surface.GetComponent<MeshCollider>().sharedMesh = mesh;
            return surface;
        }

        static List<Ray> Grid(float height, Vector3 direction)
        {
            var rays = new List<Ray>();
            for (var x = -250f; x <= 250f; x += 9.7f)
            {
                for (var z = -250f; z <= 250f; z += 9.7f)
                {
                    rays.Add(new Ray(new Vector3(x, height, z), direction));
                }
            }

            return rays;
        }

        static bool IsTilted(RaycastHit hit, float min, float max)
        {
            var angle = Vector3.Angle(hit.normal, Vector3.up);
            return angle >= min && angle <= max;
        }

        // Aunque quisiera seguir hacia la roca.
        void AssertLeaves(List<Ray> rays, Predicate<RaycastHit> isWanted, float rayLength = RayLength)
        {
            int count = 0, stuck = 0;
            foreach (var ray in rays)
            {
                if (!Physics.Raycast(ray, out var hit, rayLength, solids) || !isWanted(hit))
                {
                    continue;
                }

                count++;
                var from = hit.point + hit.normal * (radius * Overlap);
                    var end = paths.FindLeg(from, -hit.normal, LegDistance, radius, fauna.MinDepth, fauna.MaxDepth);
                var isFree = paths.IsFree(end, radius - Tolerance);

                // En un rincón puede salir hacia el otro lado.
                Assert.IsTrue(isFree || Vector3.Dot(end - from, hit.normal) > 0f, $"No se aparta en {hit.point}");
                if (!isFree)
                {
                    // En una grieta más estrecha que él, sube todo el tramo.
                    Assert.AreEqual(LegDistance, end.y - from.y, Tolerance, $"Sigue tocando en {hit.point}, hasta {end}");
                    stuck++;
                }

                Assert.IsFalse(Physics.Linecast(from, end, solids), $"Atraviesa la roca en {hit.point}");
            }

            Assert.Greater(count, 10, "Sitios");
            Assert.Less(stuck, count / 20f, "Grietas");
        }
    }
}
