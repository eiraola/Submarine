using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Submarine.Piloting.Editor.SubmarineInteriorPlan;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Monta en la escena abierta lo que no se mueve del interior, según <see cref="SubmarineInteriorPlan"/>: una malla
    /// por sala, sus colisiones y sus carteles. Se puede repetir: solo rehace lo suyo.
    /// </summary>
    static class SubmarineInteriorBuilder
    {
        const string RoomsPath = "Vessel/Interior/Rooms";
        const string RootName = "Kit";
        const string ModelPath = "Assets/_Game/Models/SubmarineInterior/FBX/SM_";
        const string MeshFolder = "Assets/_Game/Models/SubmarineInterior/Combined";
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";
        const string SignPath = "Assets/_Game/Prefabs/Vessel/RoomSign.prefab";
        const string DomeName = "Cupula_Observacion";

        // Capa de luz de a bordo: no le llegan las del casco por fuera.
        const uint AboardLights = 2;

        // Tapan lo de las otras salas al apuntar.
        const string WallLayer = "World";

        const float FloorY = -0.9f;

        // Metros: el hueco de la puerta, el ancho y el grueso del mamparo, y su cartel.
        const float DoorHalfWidth = 0.5f;
        const float DoorHeight = 2.08f;
        const float WallHalfWidth = 2.4f;
        const float WallHeight = 3.7f;
        const float WallThickness = 0.2f;
        const float SignHeight = 2.33f;
        const float SignDistance = 0.12f;

        // Lo que pueden solaparse dos muebles sin avisar.
        const float OverlapMargin = 0.03f;

        [MenuItem("Submarine/Submarino/Montar interior")]
        static void Build()
        {
            var rooms = GameObject.Find(RoomsPath).transform;
            var previous = rooms.Find(RootName);
            if (previous != null)
            {
                Object.DestroyImmediate(previous.gameObject);
            }

            var root = CreateChild(RootName, rooms);
            var solids = CreateChild("Solids", root);
            BuildPieces(root, solids);
            foreach (var block in Blocks)
            {
                AddBox(block.Name, solids, new Vector3(block.X, block.H, block.Z),
                    new Vector3(block.Width, block.Height, block.Length), block.Yaw);
            }

            foreach (var door in Doors)
            {
                BuildDoor(door, root, solids);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(rooms.gameObject.scene);
        }

        static void BuildPieces(Transform root, Transform solids)
        {
            var settings = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath);
            var domeGlass = AssetDatabase.LoadAssetAtPath<Material>(SubmarineInteriorImporter.DomeGlassPath);
            var parts = new Dictionary<Room, Dictionary<Material, List<CombineInstance>>>();
            var boxes = new List<(string Name, Bounds Bounds)>();
            foreach (var piece in CreatePieces())
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath + piece.Name + ".fbx");
                var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
                var materials = model.GetComponentInChildren<MeshRenderer>().sharedMaterials;

                // Importadas, miran a -Z: de ahí la media vuelta.
                var rotation = Quaternion.Euler(0f, piece.Yaw, 0f) * Quaternion.Euler(piece.Pitch, 180f, 0f);
                var place = Matrix4x4.TRS(new Vector3(piece.X, FloorY + piece.H, piece.Z), rotation, Vector3.one * piece.Scale);
                var room = settings.RoomAt(piece.Z);
                if (!parts.TryGetValue(room, out var byMaterial))
                {
                    parts.Add(room, byMaterial = new Dictionary<Material, List<CombineInstance>>());
                }

                for (var i = 0; i < materials.Length; i++)
                {
                    var isDomeGlass = piece.Name == DomeName && materials[i].renderQueue == (int)RenderQueue.Transparent;
                    var material = isDomeGlass ? domeGlass : materials[i];
                    if (!byMaterial.TryGetValue(material, out var instances))
                    {
                        byMaterial.Add(material, instances = new List<CombineInstance>());
                    }

                    instances.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = place });
                }

                if (piece.IsSolid)
                {
                    var bounds = GeometryUtility.CalculateBounds(new[] { mesh.bounds.min, mesh.bounds.max }, place);
                    WarnOverlaps(piece.Name, bounds, boxes);
                    boxes.Add((piece.Name, bounds));
                    AddBox(piece.Name, solids, bounds.center - Vector3.up * FloorY, bounds.size);
                }
            }

            foreach (var (room, byMaterial) in parts)
            {
                AddCombined(MeshFolder, room.ToString(), byMaterial, root);
            }
        }

        static void WarnOverlaps(string name, Bounds bounds, List<(string Name, Bounds Bounds)> others)
        {
            bounds.Expand(-2f * OverlapMargin);
            foreach (var other in others)
            {
                if (bounds.Intersects(other.Bounds))
                {
                    Debug.LogWarning($"{name} se solapa con {other.Name} en Z {bounds.center.z:F2}.");
                }
            }
        }

        /// <summary>Un hijo con todas las piezas en una malla, guardada en la carpeta con su mismo nombre.</summary>
        /// <param name="existing">El de otra vez, si se aprovecha.</param>
        internal static GameObject AddCombined(
            string folder, string name, Dictionary<Material, List<CombineInstance>> byMaterial, Transform root,
            Transform existing = null)
        {
            var submeshes = new List<CombineInstance>();
            foreach (var instances in byMaterial.Values)
            {
                var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                part.CombineMeshes(instances.ToArray());
                submeshes.Add(new CombineInstance { mesh = part });
            }

            var mesh = LoadMesh(folder, name);
            mesh.CombineMeshes(submeshes.ToArray(), mergeSubMeshes: false, useMatrices: false);

            // Solo se dibuja: sin copia en la memoria del procesador.
            var fields = new SerializedObject(mesh);
            fields.FindProperty("m_IsReadable").boolValue = false;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mesh);
            foreach (var submesh in submeshes)
            {
                Object.DestroyImmediate(submesh.mesh);
            }

            var room = (existing != null ? existing : CreateChild(name, root)).gameObject;
            var filter = room.TryGetComponent<MeshFilter>(out var oldFilter) ? oldFilter : room.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var view = room.TryGetComponent<MeshRenderer>(out var oldView) ? oldView : room.AddComponent<MeshRenderer>();
            view.sharedMaterials = new List<Material>(byMaterial.Keys).ToArray();
            view.renderingLayerMask = AboardLights;
            view.lightProbeUsage = LightProbeUsage.Off;
            return room;
        }

        // Rellena la malla que ya exista, para conservar su GUID.
        static Mesh LoadMesh(string folder, string name)
        {
            var path = $"{folder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                Directory.CreateDirectory(folder);
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            return mesh;
        }

        static void BuildDoor(Door door, Transform root, Transform solids)
        {
            var side = (DoorHalfWidth + WallHalfWidth) / 2f;
            var jamb = new Vector3(WallHalfWidth - DoorHalfWidth, WallHeight, WallThickness);
            var lintel = new Vector3(2f * DoorHalfWidth, WallHeight - DoorHeight, WallThickness);
            var layer = LayerMask.NameToLayer(WallLayer);
            AddBox("Jamb", solids, new Vector3(-side, WallHeight / 2f, door.Z), jamb).layer = layer;
            AddBox("Jamb", solids, new Vector3(side, WallHeight / 2f, door.Z), jamb).layer = layer;
            AddBox("Lintel", solids, new Vector3(0f, (WallHeight + DoorHeight) / 2f, door.Z), lintel).layer = layer;

            AddSign(door.ToBow, door.Z - SignDistance, 0f, root);
            AddSign(door.ToStern, door.Z + SignDistance, 180f, root);
        }

        static void AddSign(string text, float z, float yaw, Transform root)
        {
            var sign = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SignPath), root);
            sign.transform.SetLocalPositionAndRotation(new Vector3(0f, FloorY + SignHeight, z), Quaternion.Euler(0f, yaw, 0f));
            sign.GetComponentInChildren<TextMesh>().text = text;
        }

        /// <param name="center">Con la altura desde el suelo.</param>
        internal static GameObject AddBox(string name, Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
        {
            var solid = CreateChild(name, parent);
            solid.SetLocalPositionAndRotation(center + Vector3.up * FloorY, Quaternion.Euler(0f, yaw, 0f));
            solid.gameObject.AddComponent<BoxCollider>().size = size;
            return solid.gameObject;
        }

        internal static Transform CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
