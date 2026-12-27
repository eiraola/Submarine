using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Salida al agua junto a un terreno de una sola cara.</summary>
    public sealed class PassagesTests
    {
        // Lejos de la escena abierta. Con el casco girado 90°, su estribor mira a -Z.
        static readonly Vector3 Hull = new Vector3(5000f, -300f, 5000f);
        static readonly Quaternion Heading = Quaternion.Euler(0f, 90f, 0f);

        // Entre el costado, a 2 m, y la cápsula de quien sale, que empieza a 2,3.
        const float ClosedWall = 2.2f;
        const float Tolerance = 0.01f;

        GameObject root;
        SerializedObject fields;
        Passages passages;
        Mesh mesh;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Hull") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.SetPositionAndRotation(Hull, Heading);

            var vessel = root.AddComponent<Vessel>();
            Set(new SerializedObject(vessel), "settings",
                AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset"));

            // Con un sitio, sin portal activo.
            var portals = root.AddComponent<Portals>();
            var portalFields = new SerializedObject(portals);
            portalFields.FindProperty("sites").arraySize = 1;
            portalFields.ApplyModifiedPropertiesWithoutUndo();
            var crew = root.AddComponent<Crew>();
            Set(new SerializedObject(crew), "portals", portals);

            passages = root.AddComponent<Passages>();
            fields = new SerializedObject(passages);
            Set(fields, "vessel", vessel);
            Set(fields, "crew", crew);
            Set(fields, "hatchOutside", root.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(mesh);
        }

        static void Set(SerializedObject target, string field, Object value)
        {
            target.FindProperty(field).objectReferenceValue = value;
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void LeavesNextToTheDoorInOpenWater()
        {
            AddWall(ClosedWall + 5f, -20f);
            AssertLeavesAt(0f);
        }

        [Test]
        public void NobodyLeavesInsideTheRock()
        {
            AddWall(ClosedWall, -20f);
            Assert.IsFalse(passages.TryFindWaterSpot(out _));

            // Sin mirar desde el casco, dentro de la roca parece libre.
            fields.FindProperty("obstacles").intValue = 0;
            fields.ApplyModifiedPropertiesWithoutUndo();
            AssertLeavesAt(0f);
        }

        [Test]
        public void LeavesWhereTheRockEnds()
        {
            // Deja libre desde 0,5 m por detrás de la puerta.
            AddWall(ClosedWall, -0.5f);
            AssertLeavesAt(-1f);
        }

        [Test]
        public void TheSceneLooksForTheWorldLayer()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Game/Scenes/Surface.unity");
            try
            {
                Passages found = null;
                foreach (var candidate in scene.GetRootGameObjects())
                {
                    found = found != null ? found : candidate.GetComponentInChildren<Passages>(true);
                }

                Assert.AreEqual(LayerMask.GetMask("World"), new SerializedObject(found).FindProperty("obstacles").intValue);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        void AssertLeavesAt(float along)
        {
            Assert.IsTrue(passages.TryFindWaterSpot(out var spot));
            Assert.Less(Vector3.Distance(root.transform.TransformPoint(2.6f, -0.9f, along), spot), Tolerance);
        }

        // En el espacio del casco: a estribor, de cara a él, desde este punto hasta 20 m por delante.
        void AddWall(float side, float back)
        {
            mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(side, -20f, back), new Vector3(side, -20f, 20f),
                    new Vector3(side, 20f, 20f), new Vector3(side, 20f, back)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var wall = new GameObject("Wall") { layer = LayerMask.NameToLayer("World"), hideFlags = HideFlags.HideAndDontSave };
            wall.transform.SetParent(root.transform, false);
            wall.AddComponent<MeshCollider>().sharedMesh = mesh;
            Physics.SyncTransforms();
        }
    }
}
