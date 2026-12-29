using System.Collections.Generic;
using NUnit.Framework;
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

        [TestCase("Places/WreckSmall")]
        [TestCase("Places/WreckMedium")]
        [TestCase("Scrap")]
        public void TheLootHasFreePointsToSpare(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Place>($"Assets/_Game/Prefabs/{prefabName}.prefab");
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
        public void EveryPlaceOfTheMapHasItsPrefab()
        {
            foreach (var layer in LoadSettings().Layers)
            {
                foreach (var place in layer.Places)
                {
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
                    if (place.Prefabs[0] == prefab)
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
