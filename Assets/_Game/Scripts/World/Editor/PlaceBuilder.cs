using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Submarine.World.Editor
{
    /// <summary>Lo común a los prefabs de lugares: cómo se guardan y se apuntan en WorldSettings, y sus piezas sencillas. Las bases las crea <see cref="BaseBuilder"/> y los naufragios, <see cref="WreckBuilder"/>.</summary>
    static class PlaceBuilder
    {
        const string PrefabFolder = "Assets/_Game/Prefabs/Places";
        const string MaterialFolder = "Assets/_Game/Materials/";
        internal const string HullPath = PrefabFolder + "/ModuleHull.asset";
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string SolidLayer = "World";
        const string BarrierLayer = "FishBarrier";
        internal const string DoorName = "Entry";

        internal static SerializedObject LoadSettings()
        {
            return new SerializedObject(AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath));
        }

        internal static Transform AddGroup(Transform parent, string name, Vector3 position, float heading)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, heading, 0f));
            return group;
        }

        internal static void AddBarrier(Transform parent, Vector3 center, Vector3 size)
        {
            var barrier = AddGroup(parent, BarrierLayer, center, 0f).gameObject;
            barrier.layer = LayerMask.NameToLayer(BarrierLayer);
            var volume = barrier.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.size = size;
        }

        /// <summary>Construye el lugar en una escena aparte y lo guarda.</summary>
        internal static Place Save(string prefabName, Action<Place, PhysicsScene> build)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var place = new GameObject(prefabName).AddComponent<Place>();
                SceneManager.MoveGameObjectToScene(place.gameObject, scene);
                build(place, scene.GetPhysicsScene());
                return PrefabUtility.SaveAsPrefabAsset(place.gameObject, $"{PrefabFolder}/{prefabName}.prefab").GetComponent<Place>();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // El mismo tipo de lugar puede salir en las dos capas.
        internal static List<SerializedProperty> FindTypes(SerializedObject settings, string placeName)
        {
            var types = new List<SerializedProperty>();
            var layers = settings.FindProperty("layers");
            for (var layer = 0; layer < layers.arraySize; layer++)
            {
                var places = layers.GetArrayElementAtIndex(layer).FindPropertyRelative("places");
                for (var i = 0; i < places.arraySize; i++)
                {
                    var place = places.GetArrayElementAtIndex(i);
                    if (place.FindPropertyRelative("name").stringValue == placeName)
                    {
                        types.Add(place);
                    }
                }
            }

            return types;
        }

        /// <summary>Mallas y materiales sencillos de los interiores y las luces de las bases, y cómo se añade una pieza.</summary>
        internal sealed class Parts
        {
            public readonly Mesh Hull8 = CreateHull();
            public readonly Mesh Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            public readonly Mesh Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            public readonly Material Hull = CreateLit("BaseHull", new Color(0.62f, 0.66f, 0.66f), Color.black);
            public readonly Material Frame = CreateLit("BaseFrame", new Color(0.16f, 0.19f, 0.21f), Color.black);
            public readonly Material Accent = CreateLit("BaseAccent", new Color(0.75f, 0.33f, 0.08f), Color.black);
            public readonly Material Glass = CreateLit("BaseGlass", new Color(0.1f, 0.12f, 0.12f), new Color(0.95f, 0.75f, 0.4f) * 1.3f);
            public readonly Material Lamp = CreateLamp();

            /// <summary>Con el casco de ocho lados, macizo.</summary>
            public void AddHull(Transform parent, string name, Material material, Vector3 position, Vector3 size, Vector3 angles)
            {
                var part = AddDecoration(parent, name, Hull8, material, position, size);
                part.localRotation = Quaternion.Euler(angles);
                part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                var solid = part.gameObject.AddComponent<MeshCollider>();
                solid.convex = true;
                solid.sharedMesh = Hull8;
            }

            /// <summary>Sin colisión.</summary>
            public Transform AddDecoration(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 size)
            {
                var part = AddGroup(parent, name, position, 0f);
                part.localScale = size;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var view = part.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterial = material;
                view.shadowCastingMode = ShadowCastingMode.Off;
                return part;
            }

            public void AddText(Transform parent, string content, Vector3 position)
            {
                // Se lee desde fuera: un texto se ve por su lado de atrás.
                var text = AddGroup(parent, "Text", position, 180f).gameObject.AddComponent<TextMesh>();
                text.text = content;
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 64;
                text.characterSize = 0.06f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = new Color32(0xFA, 0xF0, 0xF8, 0xFF);
                text.GetComponent<MeshRenderer>().sharedMaterial = Load("SignText");
            }

            public Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}{name}.mat");

            public static Material CreateLit(string name, Color color, Color emission)
            {
                var material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", 0.3f);
                if (emission != Color.black)
                {
                    material.SetColor("_EmissionColor", emission);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                }

                EditorUtility.SetDirty(material);
                return material;
            }

            // El mismo brillo sin niebla de las balizas, blanco y fijo.
            static Material CreateLamp()
            {
                var material = LoadOrCreate("BaseLamp", "Submarine/BeaconUnlit");
                material.SetColor("_Color", new Color(1.2f, 1.25f, 1.3f));
                material.SetFloat("_Range", 70f);
                material.SetFloat("_BlinkPeriod", 0f);
                EditorUtility.SetDirty(material);
                return material;
            }

            static Material LoadOrCreate(string name, string shader)
            {
                var path = $"{MaterialFolder}{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find(shader));
                    AssetDatabase.CreateAsset(material, path);
                }

                return material;
            }

            // Un tubo de ocho lados y 1 m, con los extremos más estrechos. Cada cara, con sus vértices: aristas marcadas.
            static Mesh CreateHull()
            {
                const int sides = 8;
                const float flat = 0.2071f;
                const float endWidth = 0.84f;
                const float endLength = 0.07f;
                var outline = new[]
                {
                    new Vector3(flat, 0.5f), new Vector3(0.5f, flat), new Vector3(0.5f, -flat), new Vector3(flat, -0.5f),
                    new Vector3(-flat, -0.5f), new Vector3(-0.5f, -flat), new Vector3(-0.5f, flat), new Vector3(-flat, 0.5f)
                };
                var rings = new[] { (-0.5f, endWidth), (endLength - 0.5f, 1f), (0.5f - endLength, 1f), (0.5f, endWidth) };
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (var side = 0; side < sides; side++)
                {
                    var next = (side + 1) % sides;
                    for (var ring = 0; ring < rings.Length - 1; ring++)
                    {
                        AddFace(OnRing(side, ring), OnRing(next, ring), OnRing(next, ring + 1), OnRing(side, ring + 1));
                    }

                    var last = rings.Length - 1;
                    AddFace(Vector3.forward * -0.5f, OnRing(next, 0), OnRing(side, 0));
                    AddFace(Vector3.forward * 0.5f, OnRing(side, last), OnRing(next, last));
                }

                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HullPath);
                if (mesh == null)
                {
                    mesh = new Mesh();
                    AssetDatabase.CreateAsset(mesh, HullPath);
                }

                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                return mesh;

                Vector3 OnRing(int side, int ring) => outline[side] * rings[ring].Item2 + Vector3.forward * rings[ring].Item1;

                void AddFace(params Vector3[] corners)
                {
                    for (var i = 2; i < corners.Length; i++)
                    {
                        triangles.Add(vertices.Count);
                        triangles.Add(vertices.Count + i);
                        triangles.Add(vertices.Count + i - 1);
                    }

                    vertices.AddRange(corners);
                }
            }
        }
    }
}
