using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Crea las piezas provisionales de los interiores. El origen de cada una es el centro de la celda;
    /// las paredes, la salida y el marco están en −Z.
    /// </summary>
    public static class InteriorBuilder
    {
        internal const string PrefabFolder = "Assets/_Game/Prefabs/Interiors";
        const string SolidLayer = "World";
        const float Inner = Interior.InnerSize / 2f;
        const float FrameHole = Interior.HoleSize + 2f * FrameGap;
        const float PanelSize = Interior.CellSize + Overlap;

        // Lo que se pisan dos piezas seguidas, para que no se vean puntos de luz en las juntas.
        const float Overlap = 0.02f;

        // Lo que sobresale el marco verde de la pared, su ancho y lo que se aparta del hueco.
        // Fino y apartado: desde la otra sala no se ve, y allí no es el camino de salida.
        const float FrameDepth = 0.03f;
        const float FrameWidth = 0.22f;
        const float FrameGap = 0.1f;

        // La puerta de salida, como la de fuera.
        static readonly Vector3 DoorSize = new Vector3(1.7f, 2.2f, 0.25f);

        // Un panel en −Z, llevado al suelo o al techo.
        static readonly Quaternion ToFloor = Quaternion.Euler(-90f, 0f, 0f);
        static readonly Quaternion ToCeiling = Quaternion.Euler(90f, 0f, 0f);

        // El campo de WorldInteriors en el que va cada una.
        static readonly string[] Fields =
        {
            "floor", "floorHole", "ceiling", "ceilingHole", "wall", "wallHole", "exit", "exitFrame"
        };

        [MenuItem("Submarine/Escenario/Crear piezas de interior")]
        static void Run()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "Interiors");
            }

            var parts = new PlaceBuilder.Parts();
            var floor = PlaceBuilder.Parts.CreateLit("InteriorFloor", new Color(0.2f, 0.17f, 0.14f), Color.black);
            var wall = PlaceBuilder.Parts.CreateLit("InteriorWall", new Color(0.55f, 0.6f, 0.6f), Color.black);
            var ceiling = PlaceBuilder.Parts.CreateLit("InteriorCeiling", new Color(0.3f, 0.35f, 0.38f), Color.black);

            // El verde de la puerta del submarino.
            var green = PlaceBuilder.Parts.CreateLit("InteriorExit", new Color(0.05f, 0.4f, 0.15f), new Color(0.12f, 1.2f, 0.42f));

            var plain = new[] { new Bounds(Vector3.zero, new Vector3(PanelSize, PanelSize, Interior.WallThickness)) };
            var hole = ListRing(Interior.HoleSize, PanelSize, Interior.WallThickness);
            var onWall = Vector3.back * (Inner + Interior.WallThickness / 2f);
            CreatePiece("Floor", floor, plain, onWall, ToFloor, true);
            CreatePiece("FloorHole", floor, hole, onWall, ToFloor, true);
            CreatePiece("Ceiling", ceiling, plain, onWall, ToCeiling, true);
            CreatePiece("CeilingHole", ceiling, hole, onWall, ToCeiling, true);
            CreatePiece("Wall", wall, plain, onWall, Quaternion.identity, true);
            CreatePiece("WallHole", wall, hole, onWall, Quaternion.identity, true);
            CreatePiece("Exit", wall, plain, onWall, Quaternion.identity, true, root => AddExitDoor(parts, green, root));
            CreatePiece("ExitFrame", green, ListRing(FrameHole, FrameHole + 2f * FrameWidth, FrameDepth),
                Vector3.back * (Inner - FrameDepth / 2f), Quaternion.identity, false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Le da las piezas a un componente de una escena.</summary>
        public static void Connect(WorldInteriors interiors)
        {
            var serialized = new SerializedObject(interiors);
            foreach (var field in Fields)
            {
                var path = $"{PrefabFolder}/{char.ToUpperInvariant(field[0])}{field.Substring(1)}.prefab";
                serialized.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            InteriorPropBuilder.Connect(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddExitDoor(PlaceBuilder.Parts parts, Material green, Transform root)
        {
            var door = new Vector3(0f, Interior.DoorHeight - Inner, -Inner);
            parts.AddDecoration(root, "Door", parts.Hull8, green, door, DoorSize);
            var sign = door + Vector3.up * (DoorSize.y / 2f + 0.55f);
            parts.AddDecoration(root, "Sign", parts.Cube, parts.Load("Sign"), sign, new Vector3(2.4f, 0.65f, 0.12f));
            parts.AddText(root, "Salida", sign + Vector3.forward * 0.08f);
        }

        // Cuatro cajas alrededor de un hueco cuadrado.
        static Bounds[] ListRing(float inner, float outer, float depth)
        {
            var width = (outer - inner) / 2f;
            var middle = (outer + inner) / 4f;
            return new[]
            {
                new Bounds(Vector3.up * middle, new Vector3(outer, width, depth)),
                new Bounds(Vector3.down * middle, new Vector3(outer, width, depth)),
                new Bounds(Vector3.right * middle, new Vector3(width, inner + Overlap, depth)),
                new Bounds(Vector3.left * middle, new Vector3(width, inner + Overlap, depth))
            };
        }

        /// <param name="boxes">En el plano XY. Después se llevan a su sitio y se giran alrededor del centro de la celda.</param>
        static void CreatePiece(string name, Material material, Bounds[] boxes, Vector3 position, Quaternion rotation,
            bool isSolid, Action<Transform> addParts = null)
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            CreatePiece(name, material, Array.ConvertAll(boxes, box => new Shape
            {
                Mesh = cube,
                Position = rotation * (box.center + position),
                Size = GetTurnedSize(box.size, rotation),
                Rotation = Quaternion.identity
            }), isSolid, addParts);
        }

        /// <summary>Un prefab con todas las formas en una malla y, si es sólido, una caja por forma.</summary>
        internal static void CreatePiece(string name, Material material, Shape[] shapes, bool isSolid, Action<Transform> addParts = null)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var piece = new GameObject(name) { layer = LayerMask.NameToLayer(SolidLayer) };
                SceneManager.MoveGameObjectToScene(piece, scene);
                piece.AddComponent<MeshFilter>().sharedMesh = CreateMesh(name, shapes);
                piece.AddComponent<MeshRenderer>().sharedMaterial = material;
                foreach (var shape in isSolid ? shapes : Array.Empty<Shape>())
                {
                    var solid = piece.AddComponent<BoxCollider>();
                    solid.center = shape.Position;
                    solid.size = GetTurnedSize(shape.Size, shape.Rotation);
                }

                addParts?.Invoke(piece.transform);
                foreach (var view in piece.GetComponentsInChildren<MeshRenderer>())
                {
                    view.shadowCastingMode = ShadowCastingMode.Off;
                    view.receiveShadows = false;
                    view.lightProbeUsage = LightProbeUsage.Off;
                    view.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }

                PrefabUtility.SaveAsPrefabAsset(piece, $"{PrefabFolder}/{name}.prefab");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Con giros de cuartos de vuelta: sigue siendo una caja sin girar.
        static Vector3 GetTurnedSize(Vector3 size, Quaternion rotation)
        {
            var turned = rotation * size;
            return new Vector3(Mathf.Abs(turned.x), Mathf.Abs(turned.y), Mathf.Abs(turned.z));
        }

        static Mesh CreateMesh(string name, Shape[] shapes)
        {
            var path = $"{PrefabFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }

            mesh.Clear();
            mesh.CombineMeshes(Array.ConvertAll(shapes, shape => new CombineInstance
            {
                mesh = shape.Mesh,
                transform = Matrix4x4.TRS(shape.Position, shape.Rotation, shape.Size)
            }));
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Una malla de 1 m llevada a su sitio, desde el centro de la celda.</summary>
        internal struct Shape
        {
            public Mesh Mesh;
            public Vector3 Position;
            public Vector3 Size;
            public Quaternion Rotation;
        }
    }
}
