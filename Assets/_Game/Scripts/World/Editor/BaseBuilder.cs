using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Monta los exteriores de <see cref="BasePlans"/>: una malla por base, colisiones sencillas, dos focos y la puerta.
    /// Los apunta en WorldSettings y se puede repetir.
    /// </summary>
    static class BaseBuilder
    {
        const string ModelPath = "Assets/_Game/Models/SubmarineBases/FBX/SM_";
        const string MeshFolder = "Assets/_Game/Models/SubmarineBases/Combined";
        const string SolidLayer = "World";

        // Una barandilla de 11 cm dejaría sin sitio a quien sale a un lado de la puerta.
        const string RailName = "Barandilla";
        const float RailWidth = 0.05f;

        // Las que chocan con su caja o con ocho lados. Las grandes las pone BaseKit y las demás no chocan.
        static readonly string[] BoxNames =
        {
            RailName, "Bandeja", "Caja_", "Contenedor", "Cuadro", "Ducto_Recto", "Grua_Base", "Grua_Mastil", "Ind_Talud", "Jaula", "Muelle",
            "Plataforma", "Soporte", "Tanque_Horizontal", "Tubo_0", "Tubo_1", "Tubo_3", "Tubo_Codo", "Unidad_Clima"
        };

        static readonly string[] RoundNames = { "Chimenea", "Noray", "Tanque_", "Torre_" };

        [MenuItem("Submarine/Escenario/Crear bases")]
        static void Run()
        {
            Directory.CreateDirectory(MeshFolder);
            var parts = new PlaceBuilder.Parts();
            var settings = PlaceBuilder.LoadSettings();
            Create("BaseSmall", "Base pequeña", BasePlans.CreateSmallA(), BasePlans.CreateSmallB());
            Create("BaseMedium", "Base mediana", BasePlans.CreateMediumA(), BasePlans.CreateMediumB());
            Create("BaseLarge", "Base grande", BasePlans.CreateLargeA(), BasePlans.CreateLargeB());
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            void Create(string prefabName, string placeName, params BaseKit[] kits)
            {
                var types = PlaceBuilder.FindTypes(settings, placeName);
                for (var i = 0; i < kits.Length; i++)
                {
                    var kit = kits[i];
                    var name = prefabName + (char)('A' + i);
                    var prefab = PlaceBuilder.Save(name, (place, _) =>
                    {
                        Build(parts, kit, name, place.transform);
                        SetDoor(place, types[0].FindPropertyRelative("loot").arraySize);
                    });
                    foreach (var type in types)
                    {
                        var prefabs = type.FindPropertyRelative("prefabs");
                        prefabs.arraySize = kits.Length;
                        prefabs.GetArrayElementAtIndex(i).objectReferenceValue = prefab;
                    }
                }
            }
        }

        // Con interior, el botín está dentro.
        static void SetDoor(Place place, int itemCount)
        {
            var serialized = new SerializedObject(place);
            serialized.FindProperty("door").objectReferenceValue = place.transform.Find(PlaceBuilder.DoorName);
            serialized.FindProperty("loot").arraySize = itemCount;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Build(PlaceBuilder.Parts parts, BaseKit kit, string name, Transform root)
        {
            var solids = PlaceBuilder.AddGroup(root, "Solids", Vector3.zero, 0f);
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (var piece in kit.Pieces)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelPath}{piece.Name}.fbx");
                var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
                var materials = model.GetComponentInChildren<MeshRenderer>().sharedMaterials;
                var rotation = ToPlace(piece.Turn) * Quaternion.Euler(0f, 0f, piece.IsUpright ? 90f : 0f);
                var position = ToPlace(kit, piece.Position);
                for (var i = 0; i < materials.Length; i++)
                {
                    if (!byMaterial.TryGetValue(materials[i], out var instances))
                    {
                        byMaterial.Add(materials[i], instances = new List<CombineInstance>());
                    }

                    instances.Add(new CombineInstance
                    {
                        mesh = mesh, subMeshIndex = i, transform = Matrix4x4.TRS(position, rotation, Vector3.one)
                    });
                }

                AddPieceSolid(parts, solids, piece.Name, mesh.bounds, position, rotation);
            }

            AddView(name, byMaterial, root);
            foreach (var solid in kit.Solids)
            {
                var rotation = ToPlace(solid.Turn) * Quaternion.Euler(0f, 0f, solid.Tilt);
                var size = new Vector3(solid.Size.x, solid.Size.z, solid.Size.y);
                AddSolid(parts, solids, "Solid", ToPlace(kit, solid.Center), rotation, size, solid.IsRound, solid.IsLying);
            }

            foreach (var barrier in kit.Barriers)
            {
                PlaceBuilder.AddBarrier(root, ToPlace(kit, barrier.center), new Vector3(barrier.size.x, barrier.size.z, barrier.size.y));
            }

            kit.Lamps.ForEach(lamp => AddLamp(parts, root, ToPlace(kit, lamp.Position), -lamp.Turn));
            AddDoor(parts, root, ToPlace(kit, kit.Door));
        }

        // El frente del paquete, -Y, es el del lugar, +Z. Importadas, las piezas miran a -Z.
        static Vector3 ToPlace(BaseKit kit, Vector3 point)
        {
            point -= kit.Center;
            return new Vector3(-point.x, point.z, -point.y);
        }

        static Quaternion ToPlace(float turn) => Quaternion.Euler(0f, 180f - turn, 0f);

        static void AddPieceSolid(PlaceBuilder.Parts parts, Transform root, string name, Bounds bounds, Vector3 position, Quaternion rotation)
        {
            var isBox = Array.Exists(BoxNames, name.StartsWith);
            if (!isBox && !Array.Exists(RoundNames, name.StartsWith))
            {
                return;
            }

            if (name.StartsWith(RailName))
            {
                bounds.SetMinMax(bounds.min, new Vector3(bounds.max.x, bounds.max.y, RailWidth));
            }

            AddSolid(parts, root, name, position + rotation * bounds.center, rotation, bounds.size, !isBox, false);
        }

        /// <param name="size">Con el alto en Y.</param>
        static void AddSolid(PlaceBuilder.Parts parts, Transform root, string name, Vector3 center, Quaternion rotation, Vector3 size,
            bool isRound, bool isLying)
        {
            var solid = PlaceBuilder.AddGroup(root, name, center, 0f);
            solid.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
            if (!isRound)
            {
                solid.localRotation = rotation;
                solid.gameObject.AddComponent<BoxCollider>().size = size;
                return;
            }

            // El casco tiene su eje en Z.
            solid.localRotation = rotation * (isLying ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(-90f, 0f, 0f));
            solid.localScale = isLying ? new Vector3(size.z, size.y, size.x) : new Vector3(size.x, size.z, size.y);
            var hull = solid.gameObject.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = parts.Hull8;
        }

        static void AddView(string name, Dictionary<Material, List<CombineInstance>> byMaterial, Transform root)
        {
            var submeshes = new List<CombineInstance>();
            foreach (var instances in byMaterial.Values)
            {
                var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                part.CombineMeshes(instances.ToArray());
                submeshes.Add(new CombineInstance { mesh = part });
            }

            var view = PlaceBuilder.AddGroup(root, "View", Vector3.zero, 0f).gameObject;
            view.AddComponent<MeshFilter>().sharedMesh = SaveMesh(name, submeshes.ToArray());
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new List<Material>(byMaterial.Keys).ToArray();
            renderer.lightProbeUsage = LightProbeUsage.Off;
            submeshes.ForEach(submesh => Object.DestroyImmediate(submesh.mesh));
        }

        // Rellena la malla que ya exista, para conservar su GUID.
        static Mesh SaveMesh(string name, CombineInstance[] submeshes)
        {
            var path = $"{MeshFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(submeshes, mergeSubMeshes: false, useMatrices: false);
            mesh.Optimize();

            // Solo se dibuja: sin copia en la memoria del procesador, que serían unos 20 MB entre todas.
            var fields = new SerializedObject(mesh);
            fields.FindProperty("m_IsReadable").boolValue = false;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // Los postes y los focos son piezas. Aquí, su brillo sin niebla, que se ve de lejos, y la luz.
        static void AddLamp(PlaceBuilder.Parts parts, Transform root, Vector3 position, float heading)
        {
            var lamp = PlaceBuilder.AddGroup(root, "Lamp", position, heading);
            parts.AddDecoration(lamp, "Glow", parts.Quad, parts.Lamp, Vector3.forward * 0.65f, Vector3.one * 2.5f);
            var light = PlaceBuilder.AddGroup(lamp, "Light", Vector3.forward * 0.7f, 0f).gameObject.AddComponent<Light>();
            light.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            light.type = LightType.Spot;
            light.spotAngle = 95f;
            light.innerSpotAngle = 50f;
            light.range = 26f;
            light.intensity = 90f;
            light.shadows = LightShadows.None;

            // Todas las capas de luz del juego: también a los jugadores y al casco.
            light.GetUniversalAdditionalLightData().renderingLayers = 7;
        }

        static void AddDoor(PlaceBuilder.Parts parts, Transform root, Vector3 door)
        {
            PlaceBuilder.AddGroup(root, PlaceBuilder.DoorName, door, 0f);

            // El cartel, encima del marco y metido en la pared.
            var sign = door + new Vector3(0f, 1.36f, -0.25f);
            parts.AddDecoration(root, "Sign", parts.Cube, parts.Load("Sign"), sign, new Vector3(1.9f, 0.5f, 0.7f));
            parts.AddText(root, "Entrada", sign + Vector3.forward * 0.37f);
        }
    }
}
