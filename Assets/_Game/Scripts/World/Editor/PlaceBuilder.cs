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
    /// <summary>
    /// Crea los prefabs de los naufragios y los apunta en WorldSettings. Las bases las crea <see cref="BaseBuilder"/>.
    /// Los naufragios son copias del barco de la escena, que se abre sin guardarla.
    /// </summary>
    static class PlaceBuilder
    {
        const string PrefabFolder = "Assets/_Game/Prefabs/Places";
        const string MaterialFolder = "Assets/_Game/Materials/";
        internal const string HullPath = PrefabFolder + "/ModuleHull.asset";
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const string SolidLayer = "World";
        const string BarrierLayer = "FishBarrier";
        internal const string DoorName = "Entry";

        // Puntos de más, para que la semilla tenga entre qué elegir, y lo que se apartan del centro y de los sólidos.
        const float SpareShare = 1.4f;
        const float MaxLootDistance = 22f;
        const float LootMargin = 1.5f;
        const int LootCandidates = 160;

        [MenuItem("Submarine/Escenario/Crear naufragios")]
        static void Run()
        {
            var parts = new Parts();
            var settings = LoadSettings();
            var source = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var ship = Array.Find(source.GetRootGameObjects(), item => item.name == "Sea").transform.Find("Wreck");
                Create("WreckMedium", "Naufragio mediano", settings,
                    root => CopyShip(ship, root, float.NegativeInfinity, new Vector3(0f, -1.7f, 0f), new Vector3(9f, 0f, 4f)));
                Create("WreckSmall", "Naufragio pequeño", settings, root => BuildHalfShip(parts, ship, root));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(source);
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        internal static SerializedObject LoadSettings()
        {
            return new SerializedObject(AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath));
        }

        // Naufragios

        // Solo la proa, partida por la mitad: por la rotura asoman las cuadernas, y al lado hay trozos sueltos.
        static void BuildHalfShip(Parts parts, Transform ship, Transform root)
        {
            var hull = CopyShip(ship, root, 0f, new Vector3(0f, -1.1f, 0f), new Vector3(-10f, 0f, 5f));
            var material = hull.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            const float cut = -7.5f;
            const float ribSpacing = 1.7f;
            var ribHeights = new[] { 6.4f, 5f, 3.2f };
            for (var i = 0; i < ribHeights.Length; i++)
            {
                var x = cut - ribSpacing * (i + 1);
                parts.AddBox(hull, "Rib", material, new Vector3(x, ribHeights[i] / 2f, 3.75f), new Vector3(0.35f, ribHeights[i], 0.4f));
                parts.AddBox(hull, "Rib", material, new Vector3(x, ribHeights[i] * 0.35f, -3.75f),
                    new Vector3(0.35f, ribHeights[i] * 0.7f, 0.4f));
                parts.AddBox(hull, "Rib", material, new Vector3(x, 0.25f, 0f), new Vector3(0.35f, 0.5f, 8f));
            }

            // Una viga larga que las une, y otra atravesada en la entrada.
            parts.AddBox(hull, "Beam", material, new Vector3(cut - 2f, 4.4f, 3.75f), new Vector3(4.6f, 0.3f, 0.3f));
            parts.AddBox(hull, "Beam", material, new Vector3(cut + 0.4f, 3.2f, 0.3f), new Vector3(0.35f, 0.35f, 8.4f))
                .localRotation = Quaternion.Euler(24f, 0f, 0f);
            AddPlate(new Vector3(-15f, 0.2f, 3.5f), new Vector3(3.2f, 0.4f, 2.4f), new Vector3(6f, 35f, 9f));
            AddPlate(new Vector3(-9.5f, 0.5f, -5.6f), new Vector3(2.6f, 0.4f, 3f), new Vector3(38f, -20f, 12f));
            AddPlate(new Vector3(-14.5f, 0.1f, -1.5f), new Vector3(1.6f, 0.4f, 2.6f), new Vector3(-8f, 70f, 5f));

            void AddPlate(Vector3 position, Vector3 size, Vector3 tilt)
            {
                parts.AddBox(root, "Plate", material, position, size).localRotation = Quaternion.Euler(tilt);
            }
        }

        /// <param name="cut">Solo se copia lo que queda a la derecha, y se centra.</param>
        static Transform CopyShip(Transform ship, Transform root, float cut, Vector3 position, Vector3 tilt)
        {
            var hull = AddGroup(root, "Ship", position, 0f);
            hull.localRotation = Quaternion.Euler(tilt);

            // La mitad de lo que ocupa cortado: del corte a la proa hay 15 m.
            var shift = float.IsNegativeInfinity(cut) ? 0f : -7.5f;
            foreach (Transform part in ship)
            {
                if (part.name.StartsWith("Beacon") || part.name == "LootPoints")
                {
                    continue;
                }

                // Son cajas sin girar: se recortan por su ancho. El de la zona de peces está en su colisión.
                var barrier = part.name == BarrierLayer ? part.GetComponent<BoxCollider>() : null;
                var width = barrier == null ? part.localScale.x : barrier.size.x;
                var right = part.localPosition.x + width / 2f;
                var left = Mathf.Max(part.localPosition.x - width / 2f, cut);
                if (right <= left)
                {
                    continue;
                }

                var copy = Object.Instantiate(part.gameObject);
                copy.name = part.name;
                copy.transform.SetParent(hull, false);
                copy.transform.localPosition = new Vector3((left + right) / 2f + shift, part.localPosition.y, part.localPosition.z);
                if (barrier == null)
                {
                    copy.transform.localScale = new Vector3(right - left, part.localScale.y, part.localScale.z);
                }
                else
                {
                    copy.GetComponent<BoxCollider>().size = new Vector3(right - left, barrier.size.y, barrier.size.z);
                }
            }

            return hull;
        }

        // Común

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

        /// <summary>Construye el lugar en una escena aparte, le busca puntos de botín y lo guarda.</summary>
        /// <param name="variant">Su puesto en la lista de prefabs del tipo.</param>
        internal static void Create(string prefabName, string placeName, SerializedObject settings, Action<Transform> build, int variant = 0)
        {
            var types = FindTypes(settings, placeName);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(prefabName, typeof(Place));
                SceneManager.MoveGameObjectToScene(root, scene);
                build(root.transform);
                Physics.SyncTransforms();
                if (types[0].FindPropertyRelative("interior.cubesPerFloor").intValue > 0)
                {
                    SetDoor(root.GetComponent<Place>(), types[0].FindPropertyRelative("loot").arraySize);
                }
                else
                {
                    AddLootPoints(root.GetComponent<Place>(), types[0], scene.GetPhysicsScene());
                }

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{prefabName}.prefab").GetComponent<Place>();
                foreach (var type in types)
                {
                    var prefabs = type.FindPropertyRelative("prefabs");
                    prefabs.arraySize = Mathf.Max(prefabs.arraySize, variant + 1);
                    prefabs.GetArrayElementAtIndex(variant).objectReferenceValue = prefab;
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Con interior, el botín está dentro.
        static void SetDoor(Place place, int itemCount)
        {
            var serialized = new SerializedObject(place);
            serialized.FindProperty("door").objectReferenceValue = place.transform.Find(DoorName);
            serialized.FindProperty("loot").arraySize = itemCount;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // El mismo tipo de lugar puede salir en las dos capas.
        static List<SerializedProperty> FindTypes(SerializedObject settings, string placeName)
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

        // En el suelo y repartidos por todo el lugar, con los sólidos a más de un nadador.
        static void AddLootPoints(Place place, SerializedProperty type, PhysicsScene physics)
        {
            var reach = Mathf.Min(MaxLootDistance, type.FindPropertyRelative("flatRadius").floatValue - LootMargin,
                type.FindPropertyRelative("width").floatValue / 2f + 6f);
            var free = new List<Vector3>();
            const float goldenAngle = 137.508f;
            for (var i = 0; i < LootCandidates; i++)
            {
                var distance = reach * Mathf.Sqrt((i + 0.5f) / LootCandidates);
                var point = Quaternion.Euler(0f, i * goldenAngle, 0f) * Vector3.forward * distance;
                if (physics.OverlapCapsule(point, point + Vector3.up * 1.6f, 0.7f, new Collider[1], Physics.AllLayers,
                    QueryTriggerInteraction.Ignore) == 0)
                {
                    free.Add(point);
                }
            }

            var amounts = type.FindPropertyRelative("loot");
            var serialized = new SerializedObject(place);
            var groups = serialized.FindProperty("loot");
            groups.arraySize = amounts.arraySize;
            var root = AddGroup(place.transform, "LootPoints", Vector3.zero, 0f);

            // Primero las bombonas: son menos y así también quedan repartidas.
            for (var item = amounts.arraySize - 1; item >= 0; item--)
            {
                var max = amounts.GetArrayElementAtIndex(item).vector2IntValue.y;
                var count = max == 0 ? 0 : Mathf.Max(Mathf.CeilToInt(max * SpareShare), max + 2);
                var points = groups.GetArrayElementAtIndex(item).FindPropertyRelative("points");
                points.arraySize = count;
                for (var i = 0; i < count; i++)
                {
                    var index = (int)((i + 0.5f) * free.Count / count);
                    var point = AddGroup(root, $"Item{item} Point{i + 1}", free[index] + Vector3.up * Place.GetLootHeight(item), 0f);
                    points.GetArrayElementAtIndex(i).objectReferenceValue = point;
                    free.RemoveAt(index);
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Mallas y materiales sencillos de los naufragios, los interiores y las luces de las bases, y cómo se añade una pieza.</summary>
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

            public Transform AddBox(Transform parent, string name, Material material, Vector3 position, Vector3 size)
            {
                var part = AddDecoration(parent, name, Cube, material, position, size);
                part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                part.gameObject.AddComponent<BoxCollider>();
                return part;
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
