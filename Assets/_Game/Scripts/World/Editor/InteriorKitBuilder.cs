using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Monta los prefabs de <see cref="InteriorKitPlan"/>: una malla por prefab y material, el vidrio en un hijo y
    /// colisiones de caja. Se puede repetir sin que cambien sus GUID.
    /// </summary>
    public static class InteriorKitBuilder
    {
        /// <summary>La puerta de recepción sin ensanchar.</summary>
        internal const string NarrowDoor = "Pared_Recepcion_Puerta_Estrecha";

        const string PrefabFolder = "Assets/_Game/Prefabs/Interiors/Kit";
        const string MeshFolder = "Assets/_Game/Models/BaseInterior/Combined";
        const string MaterialFolder = "Assets/_Game/Materials/";
        const string GlassName = "BaseInteriorGlass";
        const string SolidLayer = "World";

        // Lo que se puede salir un mueble de su zona: rodapiés, hojas y bordes.
        const float ZoneMargin = 0.06f;

        // Acabado de cada tipo de sala, en el orden de RoomKind, y suelo de cada acabado.
        static readonly int[] RoomFinishes = { 0, 1, 1, 2, 3, 3, 0 };
        static readonly string[] Floors = { "Madera", "Madera", "Laboratorio", "Hormigon" };

        [MenuItem("Submarine/Escenario/Crear salas de interior")]
        static void Run()
        {
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(MeshFolder);
            AssetDatabase.Refresh();
            PlaceBuilder.Parts.CreateLit(InteriorKitFurniture.MarksMaterial, new Color(0.9f, 0.92f, 0.92f), Color.black);

            // El verde de la puerta del submarino.
            PlaceBuilder.Parts.CreateLit(InteriorKitPlan.Green, new Color(0.05f, 0.4f, 0.15f), new Color(0.12f, 1.2f, 0.42f));
            var parts = new PlaceBuilder.Parts();
            var total = 0;
            var report = "";
            foreach (var kit in InteriorKitPlan.Create())
            {
                var triangles = Build(parts, kit);
                total += triangles;
                report += $"\n{kit.Name}: {triangles}";
            }

            AssetDatabase.SaveAssets();

            // Las que ya estaban se seguirían dibujando como antes hasta reiniciar el editor.
            AssetDatabase.ImportAsset(MeshFolder, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
            Debug.Log($"Salas de interior: {total} triángulos{report}");
        }

        public static string GetPath(InteriorKit kit) => $"{PrefabFolder}/{kit.Name}.prefab";

        public static bool IsInZone(InteriorKit kit, Bounds bounds)
        {
            var zone = kit.Zone;
            zone.Expand(2f * ZoneMargin);
            return zone.Contains(bounds.min) && zone.Contains(bounds.max);
        }

        /// <summary>Le da las salas a un componente de una escena.</summary>
        public static void Connect(WorldInteriors interiors)
        {
            var target = new SerializedObject(interiors);
            var finishes = target.FindProperty("finishes");
            finishes.arraySize = InteriorKitPlan.Finishes.Length;
            for (var i = 0; i < finishes.arraySize; i++)
            {
                var finish = finishes.GetArrayElementAtIndex(i);
                var name = InteriorKitPlan.Finishes[i];
                Set(finish, "wall", "Wall_" + name);
                Set(finish, "door", "WallDoor_" + name);
                Set(finish, "window", "WallWindow_" + name);
                Set(finish, "floor", "Floor_" + Floors[i]);
                Set(finish, "floorHole", "FloorHole_" + Floors[i]);
                Set(finish, "ceiling", name == "Hangar" ? "Ceiling_Hangar" : "Ceiling_Panel");
                Set(finish, "ceilingHole", "CeilingHole");
            }

            var rooms = target.FindProperty("rooms");
            rooms.arraySize = RoomFinishes.Length;
            for (var i = 0; i < rooms.arraySize; i++)
            {
                var room = rooms.GetArrayElementAtIndex(i);
                var kind = (RoomKind)i;
                room.FindPropertyRelative("finish").intValue = RoomFinishes[i];
                Set(room, "lamp", kind == RoomKind.Dormitory || kind == RoomKind.Canteen ? "Lamp_Colgante" : "Lamp_Techo");
                SetAll(room, "walls", $"{kind}_W");
                SetAll(room, "corners", $"{kind}_C");
                SetAll(room, "centers", $"{kind}_M");
                SetAll(room, "bigs", $"{kind}_B");
                Set(room, "dock", $"{kind}_D");
            }

            target.FindProperty("exit").objectReferenceValue = Load("ExitWall");
            target.FindProperty("exitFrameWall").objectReferenceValue = Load("ExitFrameWall");
            target.FindProperty("exitFrameFloor").objectReferenceValue = Load("ExitFrameFloor");
            target.FindProperty("exitFrameCeiling").objectReferenceValue = Load("ExitFrameCeiling");
            target.FindProperty("luggage").objectReferenceValue = Load("Luggage");
            target.FindProperty("treasure").objectReferenceValue = Load("TreasureCenter");
            var marks = target.FindProperty("marks");
            marks.arraySize = 2;
            marks.GetArrayElementAtIndex(0).objectReferenceValue = Load("Marks");
            marks.GetArrayElementAtIndex(InteriorDecor.DoubleMarks).objectReferenceValue = Load("MarksDouble");
            target.FindProperty("near").objectReferenceValue = LoadMaterial("BaseInterior");
            target.FindProperty("middle").objectReferenceValue = LoadMaterial("BaseInteriorMiddle");
            target.FindProperty("far").objectReferenceValue = LoadMaterial("BaseInteriorFar");
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        // Vacío si no hay ese prefab.
        static void Set(SerializedProperty row, string field, string name) =>
            row.FindPropertyRelative(field).objectReferenceValue = Load(name);

        // Del 0 al último que haya.
        static void SetAll(SerializedProperty row, string field, string name)
        {
            var list = row.FindPropertyRelative(field);
            list.arraySize = 0;
            for (var prefab = Load(name + 0); prefab != null; prefab = Load(name + list.arraySize))
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = prefab;
            }
        }

        static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");

        static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}{name}.mat");

        static int Build(PlaceBuilder.Parts parts, InteriorKit kit)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var copies = new List<Mesh>();
            try
            {
                var root = new GameObject(kit.Name);
                SceneManager.MoveGameObjectToScene(root, scene);
                var blocks = new SortedDictionary<int, Bounds>();
                var byMaterial = CollectMeshes(kit, copies, root.transform, blocks);
                var bounds = AddViews(kit.Name, byMaterial, root, out var triangles);
                foreach (var solid in kit.Solids.Concat(blocks.Values))
                {
                    var box = root.AddComponent<BoxCollider>();
                    box.center = solid.center;
                    box.size = solid.size;
                }

                if (kit.HasSign)
                {
                    AddSign(parts, root.transform);
                }

                foreach (var part in root.GetComponentsInChildren<Transform>())
                {
                    part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                }

                foreach (var view in root.GetComponentsInChildren<MeshRenderer>())
                {
                    view.shadowCastingMode = ShadowCastingMode.Off;
                    view.receiveShadows = false;
                    view.lightProbeUsage = LightProbeUsage.Off;
                    view.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }

                PrefabUtility.SaveAsPrefabAsset(root, GetPath(kit));
                if (triangles > kit.MaxTriangles || !IsInZone(kit, bounds))
                {
                    Debug.LogWarning($"{kit.Name}: {triangles} triángulos, de {bounds.min:F2} a {bounds.max:F2}");
                }

                return triangles;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                copies.ForEach(Object.DestroyImmediate);
            }
        }

        // De paso, junta los límites de las piezas que chocan.
        static Dictionary<Material, List<CombineInstance>> CollectMeshes(InteriorKit kit, List<Mesh> copies, Transform root,
            SortedDictionary<int, Bounds> blocks)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (var piece in kit.Pieces)
            {
                var name = piece.Name == NarrowDoor ? "Pared_Recepcion_Puerta" : piece.Name;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{InteriorKitImporter.ModelFolder}/SM_{name}.fbx");
                var mesh = model.GetComponent<MeshFilter>().sharedMesh;

                // La malla está tumbada y el modelo la levanta.
                var toPiece = Matrix4x4.Rotate(model.transform.localRotation);
                if (name.EndsWith("_Puerta"))
                {
                    copies.Add(mesh = CreateDoor(mesh, toPiece, piece.Name != NarrowDoor));
                    toPiece = Matrix4x4.identity;
                }

                var materials = model.GetComponent<MeshRenderer>().sharedMaterials;
                var place = GetPlace(piece);
                for (var i = 0; i < materials.Length; i++)
                {
                    if (kit.HasGlass || materials[i].name != GlassName)
                    {
                        Add(materials[i], new CombineInstance { mesh = mesh, subMeshIndex = i, transform = place * toPiece });
                    }
                }

                if (piece.Block != 0)
                {
                    AddBlock(kit, piece, GeometryUtility.CalculateBounds(mesh.vertices, toPiece), root, blocks);
                }
            }

            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var box in kit.Boxes)
            {
                var material = LoadMaterial(box.Material);
                Add(material, new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(box.Center, Quaternion.Euler(0f, 0f, box.Roll), box.Size) });
            }

            return byMaterial;

            void Add(Material material, CombineInstance instance)
            {
                if (!byMaterial.TryGetValue(material, out var instances))
                {
                    byMaterial.Add(material, instances = new List<CombineInstance>());
                }

                instances.Add(instance);
            }
        }

        // El frente del paquete, ya en Unity, mira a -Z.
        static Matrix4x4 GetPlace(InteriorKit.Piece piece)
        {
            var rotation = Quaternion.Euler(0f, 180f + piece.Yaw, 0f) * Quaternion.Euler(piece.Pitch, 0f, piece.Roll);
            return Matrix4x4.TRS(piece.Position, rotation, piece.Scale);
        }

        static void AddBlock(InteriorKit kit, InteriorKit.Piece piece, Bounds local, Transform root, SortedDictionary<int, Bounds> blocks)
        {
            var place = GetPlace(piece);
            if (!Mathf.Approximately(piece.Yaw % 90f, 0f))
            {
                // Girada, lleva su propia caja.
                var solid = PlaceBuilder.AddGroup(root, "Solid", place.MultiplyPoint3x4(local.center), 0f);
                solid.localRotation = place.rotation;
                solid.gameObject.AddComponent<BoxCollider>().size = Vector3.Scale(local.size, piece.Scale);
                return;
            }

            var corners = new Vector3[8];
            for (var i = 0; i < corners.Length; i++)
            {
                var side = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
                corners[i] = local.center + Vector3.Scale(local.extents, side);
            }

            var bounds = GeometryUtility.CalculateBounds(corners, place);
            if (blocks.TryGetValue(piece.Block, out var block))
            {
                bounds.Encapsulate(block);
            }

            blocks[piece.Block] = bounds;
        }

        // De 1,06 x 2,08 a 1,5 x 2,4: se aparta el marco sin deformarlo y se recorta el paño de alrededor.
        static Mesh CreateDoor(Mesh source, Matrix4x4 toPiece, bool isWide)
        {
            const float side = 0.22f;
            const float up = 0.32f;

            // Lo que avanza la textura por metro en el paño de delante, que está justo en el origen.
            const float texture = 0.0829f;
            var mesh = Object.Instantiate(source);
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var normals = mesh.normals;
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = toPiece.MultiplyPoint3x4(vertices[i]);
                var start = point;

                // El tornillo del centro del dintel no se aparta.
                if (isWide && Mathf.Abs(point.x) < 0.7f && Mathf.Abs(point.x) > 0.2f)
                {
                    point.x += Mathf.Sign(point.x) * side;
                }

                if (isWide && point.y > 1.7f && point.y < 2.3f)
                {
                    point.y += up;
                }

                if (Mathf.Abs(point.z) < 0.001f)
                {
                    // Así no se tuercen las juntas de las planchas.
                    uvs[i] += (Vector2)(point - start) * texture;
                }

                // Por detrás sobresale y se pisaría con el marco de la sala de al lado.
                point.z = Mathf.Min(point.z, InteriorKitPlan.WallDepth);
                vertices[i] = point;
                normals[i] = toPiece.MultiplyVector(normals[i]);
            }

            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Bounds AddViews(string name, Dictionary<Material, List<CombineInstance>> byMaterial, GameObject root, out int triangles)
        {
            var bounds = new Bounds();
            triangles = 0;

            // El vidrio, el último: el tono de la sala cambia el primero.
            foreach (var (material, instances) in byMaterial.OrderBy(pair => pair.Key.name == GlassName))
            {
                var isFirst = triangles == 0;
                var view = isFirst ? root : PlaceBuilder.AddGroup(root.transform, material.name, Vector3.zero, 0f).gameObject;
                var mesh = SaveMesh(isFirst ? name : $"{name}_{material.name}", instances.ToArray());
                view.AddComponent<MeshFilter>().sharedMesh = mesh;
                view.AddComponent<MeshRenderer>().sharedMaterial = material;
                if (isFirst)
                {
                    bounds = mesh.bounds;
                }

                bounds.Encapsulate(mesh.bounds);
                triangles += (int)mesh.GetIndexCount(0) / 3;
            }

            return bounds;
        }

        // Sobre la que ya exista, para conservar su GUID.
        static Mesh SaveMesh(string name, CombineInstance[] instances)
        {
            var isSmall = instances.Sum(instance => instance.mesh.vertexCount) <= ushort.MaxValue;
            var mesh = new Mesh { indexFormat = isSmall ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            mesh.CombineMeshes(instances);
            mesh.uv2 = null;
            mesh.tangents = null;
            mesh.colors = null;
            mesh.Optimize();
            mesh.name = name;

            var path = $"{MeshFolder}/{name}.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                saved = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, saved);
                Object.DestroyImmediate(mesh);
            }

            // Sin copia para la CPU: nadie la lee.
            var serialized = new SerializedObject(saved);
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return saved;
        }

        // Por delante de la viga.
        static void AddSign(PlaceBuilder.Parts parts, Transform root)
        {
            var sign = new Vector3(0f, 2.7f, -InteriorKitPlan.Inner + 0.24f);
            parts.AddDecoration(root, "Sign", parts.Cube, parts.Load("Sign"), sign, new Vector3(1.5f, 0.4f, 0.08f));
            parts.AddText(root, "Salida", sign + Vector3.forward * 0.05f);
        }
    }
}
