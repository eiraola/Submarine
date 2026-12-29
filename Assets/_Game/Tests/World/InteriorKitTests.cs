using NUnit.Framework;
using Submarine.World.Editor;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Tests
{
    /// <summary>Los prefabs de las salas, ya montados, contra lo que pide su plan.</summary>
    public sealed class InteriorKitTests
    {
        const int MaxSolids = 4;

        [Test]
        public void EveryPrefabFitsItsZoneSolidsAndBudget()
        {
            var kits = InteriorKitPlan.Create();
            Assert.That(kits.Count, Is.EqualTo(92));
            foreach (var kit in kits)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteriorKitBuilder.GetPath(kit));
                Assert.That(prefab, Is.Not.Null, kit.Name);
                CheckMeshes(kit, prefab);
                CheckSolids(kit, prefab);
            }
        }

        static void CheckMeshes(InteriorKit kit, GameObject prefab)
        {
            var triangles = 0;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                // El cartel de salida no es del paquete.
                if (filter.name == "Sign")
                {
                    continue;
                }

                var mesh = filter.sharedMesh;
                Assert.That(mesh.isReadable, Is.False, mesh.name);
                Assert.That(InteriorKitBuilder.IsInZone(kit, mesh.bounds), Is.True, $"{mesh.name}: {mesh.bounds}");
                triangles += (int)mesh.GetIndexCount(0) / 3;
            }

            Assert.That(triangles, Is.InRange(1, kit.MaxTriangles), kit.Name);
        }

        static void CheckSolids(InteriorKit kit, GameObject prefab)
        {
            var solids = prefab.GetComponentsInChildren<BoxCollider>();
            Assert.That(solids.Length, Is.AtMost(MaxSolids), kit.Name);
            foreach (var solid in solids)
            {
                Assert.That(solid.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("World")), kit.Name);
                for (var i = 0; i < 8; i++)
                {
                    var side = new Vector3((i & 1) - 0.5f, (i & 2) / 2 - 0.5f, (i & 4) / 4 - 0.5f);
                    var corner = solid.transform.TransformPoint(solid.center + Vector3.Scale(solid.size, side));
                    Assert.That(InteriorKitBuilder.IsInZone(kit, new Bounds(corner, Vector3.zero)), Is.True, $"{kit.Name}: {corner}");
                }
            }
        }
    }
}
