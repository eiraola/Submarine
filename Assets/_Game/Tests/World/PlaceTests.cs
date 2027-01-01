using System.Collections.Generic;
using NUnit.Framework;
using Submarine.World.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.World.Tests
{
    /// <summary>Los puntos de botín de cada prefab de lugar.</summary>
    public sealed class PlaceTests
    {
        const float MaxDistance = 25f;
        const float MaxHeight = 0.6f;

        // Lo que ocupa un nadador que recoge.
        const float BodyRadius = 0.5f;
        const float BodyHeight = 1.8f;

        [Test]
        public void TheScrapHasFreePointsToSpare()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Place>("Assets/_Game/Prefabs/Scrap.prefab");
            var types = FindTypes(prefab);
            Assert.IsNotEmpty(types, "Ningún lugar del mapa lo usa");

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var place = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(place.gameObject, scene);
                Physics.SyncTransforms();
                foreach (var type in types)
                {
                    for (var item = 0; item < type.Loot.Count; item++)
                    {
                        AssertPoints(place.GetPoints(item), type, item, scene.GetPhysicsScene());
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Los mismos puntos valen para el naufragio inicial, que los usa todos, y para los demás, que eligen.
        [Test]
        public void TheLootOfAWreckCanBeReachedSwimming([NUnit.Framework.Range(0, 4)] int variant)
        {
            // Lo que mide el nadador, hasta dónde se mueve en la rejilla y a cuánto coge.
            const float radius = 0.3f;
            const float reach = 20f;
            const float top = 12f;
            const float maxAway = 0.4f;
            const float maxAbove = 0.9f;
            const float eyeHeight = 1.6f;
            var prefab = LoadSettings().InitialWreckPrefabs[variant];
            var counts = new[] { 15, 3, 1, 1 };
            Assert.AreEqual(counts.Length, prefab.ItemCount);
            foreach (var type in FindTypes(prefab))
            {
                for (var item = 0; item < counts.Length; item++)
                {
                    Assert.GreaterOrEqual(prefab.GetPoints(item).Count, type.Loot[item].y > 0 ? type.Loot[item].y + 1 : 0, type.Name);
                }
            }

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var place = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(place.gameObject, scene);
                var ground = new GameObject("Ground").AddComponent<BoxCollider>();
                SceneManager.MoveGameObjectToScene(ground.gameObject, scene);
                ground.size = new Vector3(100f, 1f, 100f);
                ground.center = Vector3.down * 0.5f;
                Physics.SyncTransforms();
                var physics = scene.GetPhysicsScene();
                var feet = new List<Vector3>(new SwimArea(physics, reach, top, radius, BodyHeight).Feet);
                for (var item = 0; item < counts.Length; item++)
                {
                    Assert.AreEqual(counts[item], place.GetPoints(item).Count, $"Objeto {item}");
                    foreach (var point in place.GetPoints(item))
                    {
                        var support = point.position + Vector3.down * Place.GetLootHeight(item);
                        Assert.IsTrue(physics.Raycast(support + Vector3.up * 0.1f, Vector3.down, 0.2f, Physics.AllLayers,
                            QueryTriggerInteraction.Ignore), $"{point.name} sin apoyo");
                        Assert.IsTrue(feet.Exists(from => new Vector2(from.x - support.x, from.z - support.z).magnitude < maxAway
                            && Mathf.Abs(from.y - support.y) < maxAbove
                            && !physics.Raycast(from + Vector3.up * eyeHeight, point.position - from - Vector3.up * eyeHeight,
                                Vector3.Distance(point.position, from + Vector3.up * eyeHeight), Physics.AllLayers, QueryTriggerInteraction.Ignore)),
                            $"{point.name}: no se llega a nado");
                    }
                }

                // Las dos primeras ruedas, a la vista en el suelo de alrededor.
                for (var i = 0; i < 2; i++)
                {
                    var above = place.GetPoints(0)[i].position + Vector3.up * top;
                    Assert.IsTrue(physics.Raycast(above, Vector3.down, out var hit, 2f * top, Physics.AllLayers, QueryTriggerInteraction.Ignore));
                    Assert.IsTrue(hit.collider == ground || hit.collider.name == "_Arena", $"Rueda {i + 1} sobre {hit.collider.name}");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Quien sale aparece en la repisa, a uno de estos lados, con la puerta detrás.
        [TestCase(0f)]
        [TestCase(0.9f)]
        [TestCase(-0.9f)]
        public void ABaseWithInteriorHasItsDoorFreeAndNoLootOutside(float side)
        {
            const float toDoor = 0.9f;
            var found = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var layer in LoadSettings().Layers)
                {
                    foreach (var type in layer.Places)
                    {
                        foreach (var prefab in type.Prefabs)
                        {
                            Assert.AreEqual(type.HasInterior, prefab.Door != null, prefab.name);
                            if (!type.HasInterior)
                            {
                                continue;
                            }

                            found++;
                            var place = Object.Instantiate(prefab);
                            SceneManager.MoveGameObjectToScene(place.gameObject, scene);
                            Physics.SyncTransforms();
                            for (var item = 0; item < type.Loot.Count; item++)
                            {
                                Assert.AreEqual(0, place.GetPoints(item).Count, prefab.name);
                            }

                            AssertStandsAt(place.Door.TransformPoint(side, -Interior.DoorHeight, toDoor), scene.GetPhysicsScene(), prefab.name);
                            Object.DestroyImmediate(place.gameObject);
                        }
                    }
                }

                Assert.AreEqual(10, found);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Cabe de pie, con el suelo justo debajo.
        static void AssertStandsAt(Vector3 feet, PhysicsScene physics, string message)
        {
            const float lift = 0.02f;
            var bottom = feet + Vector3.up * (BodyRadius + lift);
            Assert.AreEqual(0, physics.OverlapCapsule(bottom, bottom + Vector3.up * (BodyHeight - 2f * BodyRadius), BodyRadius,
                new Collider[1], Physics.AllLayers, QueryTriggerInteraction.Ignore), $"{message}: repisa ocupada");
            Assert.IsTrue(physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, 0.1f + lift), $"{message}: sin repisa");
        }

        // Fuera de lo construido el suelo tiene baches: algo quedaría en el aire.
        [Test]
        public void EverythingOnTheGroundIsInTheBuiltRadius()
        {
            foreach (var layer in LoadSettings().Layers)
            {
                foreach (var type in layer.Places)
                {
                    foreach (var prefab in type.Prefabs)
                    {
                        AssertGroundRadius(prefab, type.BuiltRadius);
                    }
                }
            }
        }

        static void AssertGroundRadius(Place prefab, float builtRadius)
        {
            foreach (var part in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var toPlace = prefab.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var farthest = 0f;
                foreach (var vertex in part.sharedMesh.vertices)
                {
                    var point = toPlace.MultiplyPoint3x4(vertex);
                    farthest = point.y < MaxHeight ? Mathf.Max(farthest, new Vector2(point.x, point.z).magnitude) : farthest;
                }

                Assert.LessOrEqual(farthest, builtRadius, $"{prefab.name}: {part.name}");
            }
        }

        [Test]
        public void EveryPlaceOfTheMapHasItsPrefabs()
        {
            var settings = LoadSettings();
            Assert.AreEqual(5, settings.InitialWreckPrefabs.Count);
            foreach (var layer in settings.Layers)
            {
                foreach (var place in layer.Places)
                {
                    if (place.Name.StartsWith("Naufragio"))
                    {
                        CollectionAssert.AreEqual(settings.InitialWreckPrefabs, place.Prefabs, place.Name);
                        continue;
                    }

                    Assert.AreEqual(place.HasInterior ? 2 : 1, place.Prefabs.Count, place.Name);
                    foreach (var prefab in place.Prefabs)
                    {
                        Assert.IsTrue(prefab != null, place.Name);
                    }
                }
            }
        }

        static void AssertPoints(IReadOnlyList<Transform> points, WorldPlaceSettings type, int item, PhysicsScene physics)
        {
            // Si siempre salen los mismos no hay nada que elegir.
            var amount = type.Loot[item];
            Assert.GreaterOrEqual(points.Count, amount.y > amount.x ? amount.y + 1 : amount.y, $"{type.Name}, objeto {item}");
            foreach (var point in points)
            {
                var position = point.position;
                var distance = new Vector2(position.x, position.z).magnitude;
                Assert.LessOrEqual(distance, Mathf.Min(MaxDistance, type.FlatRadius), $"{type.Name}: {point.name}");
                Assert.That(position.y, Is.InRange(0f, MaxHeight), $"{type.Name}: {point.name}");
                var ground = new Vector3(position.x, BodyRadius, position.z);
                var hits = physics.OverlapCapsule(ground, ground + Vector3.up * (BodyHeight - 2f * BodyRadius), BodyRadius,
                    new Collider[1], Physics.AllLayers, QueryTriggerInteraction.Ignore);
                Assert.AreEqual(0, hits, $"{type.Name}: {point.name} dentro de un sólido");
            }
        }

        static List<WorldPlaceSettings> FindTypes(Place prefab)
        {
            var types = new List<WorldPlaceSettings>();
            foreach (var layer in LoadSettings().Layers)
            {
                foreach (var place in layer.Places)
                {
                    if (new List<Place>(place.Prefabs).Contains(prefab))
                    {
                        types.Add(place);
                    }
                }
            }

            return types;
        }

        static WorldSettings LoadSettings()
        {
            return AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
        }
    }
}
