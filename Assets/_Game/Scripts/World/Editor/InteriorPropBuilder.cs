using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Crea los muebles provisionales de las salas. Solo los que faltan: los que ya hay pueden ser modelos definitivos.
    /// El origen es el centro de la celda, y lo que va en una pared, en −Z; en una esquina, en −X y −Z.
    /// </summary>
    public static class InteriorPropBuilder
    {
        const string MaterialFolder = "Assets/_Game/Materials";

        // Alturas desde el suelo, como en la tabla de las zonas.
        const float FloorY = -Interior.InnerSize / 2f;
        const float WallZ = -Interior.InnerSize / 2f;
        const float CeilingHeight = Interior.InnerSize;

        // El centro de lo que va en el techo o en una esquina.
        const float SideOffset = 1.95f;
        const float CornerOffset = 1.99f;

        // Un cilindro nace tumbado en Z.
        static readonly Quaternion Upright = Quaternion.Euler(90f, 0f, 0f);
        static readonly Quaternion Sideways = Quaternion.Euler(0f, 90f, 0f);

        static readonly string[] ToneRows = { "InteriorFloor", "InteriorWall", "InteriorCeiling", "PropLamp" };

        [MenuItem("Submarine/Escenario/Crear muebles de interior que falten")]
        static void Run()
        {
            var white = LoadOrCreate("PropWhite", new Color(0.9f, 0.92f, 0.92f), Color.black);
            var blue = LoadOrCreate("PropBlue", new Color(0.05f, 0.2f, 0.85f), Color.black);
            var grey = LoadOrCreate("PropGrey", new Color(0.55f, 0.57f, 0.6f), Color.black);
            var bone = LoadOrCreate("PropBone", new Color(0.85f, 0.76f, 0.55f), Color.black);
            var violet = LoadOrCreate("PropViolet", new Color(0.62f, 0.16f, 0.75f), Color.black);
            var glow = LoadOrCreate("PropVioletGlow", new Color(0.4f, 0.12f, 0.7f), new Color(0.75f, 0.2f, 1.5f));
            var brown = LoadOrCreate("PropBrown", new Color(0.42f, 0.22f, 0.09f), Color.black);
            var rust = LoadOrCreate("PropRust", new Color(0.8f, 0.3f, 0.06f), Color.black);
            var lamp = LoadOrCreate("PropLamp", new Color(0.9f, 0.95f, 1f), new Color(1.1f, 1.2f, 1.3f));
            CreateTones();

            CreateEntrance(white);
            CreateDormitory(blue, grey);
            CreateCanteen(bone);
            CreateLaboratory(violet, glow);
            CreateStore(brown);
            CreateMachines(rust);
            Create("PropLamp", lamp, false, Box(0f, 4.65f, -SideOffset, 1.2f, 0.1f, 0.25f));
            CreateMarks(white);
            AssetDatabase.SaveAssets();
        }

        static void CreateEntrance(Material white)
        {
            // Hacia el fondo: en la otra mitad aparece quien entra.
            Create("PropEntranceCenter", white, true,
                Box(-0.35f, 0.15f, 0.77f, 0.9f, 0.3f, 0.6f), Box(-0.35f, 0.15f, 0.44f, 0.3f, 0.06f, 0.06f),
                Box(-0.3f, 0.43f, 0.82f, 0.75f, 0.24f, 0.5f), Box(-0.3f, 0.43f, 0.54f, 0.3f, 0.06f, 0.06f),
                Box(0.55f, 0.35f, 0.75f, 0.28f, 0.7f, 0.68f), Box(0.55f, 0.74f, 0.75f, 0.06f, 0.08f, 0.3f));
            Create("PropEntranceSide", white, true, Suit(-CornerOffset).Concat(Suit(CornerOffset)).ToArray());
        }

        // De 1,9 a 3,3, y colgado del techo: piernas, cuerpo y casco.
        static InteriorBuilder.Shape[] Suit(float x) => new[]
        {
            Tube(x - 0.13f, 2.15f, -CornerOffset, 0.2f, 0.5f, Upright), Tube(x + 0.13f, 2.15f, -CornerOffset, 0.2f, 0.5f, Upright),
            Tube(x, 2.65f, -CornerOffset, 0.5f, 0.6f, Upright), Tube(x, 3.12f, -CornerOffset, 0.36f, 0.36f, Upright),
            Cord(x, 3.3f, -CornerOffset)
        };

        static void CreateDormitory(Material blue, Material grey)
        {
            Create("PropDormitoryCeiling", blue, true,
                Box(0f, 4.1f, -SideOffset, 2f, 0.1f, 0.6f), Cord(-0.95f, 4.1f, -SideOffset), Cord(0.95f, 4.1f, -SideOffset),
                Box(0f, 4.1f, SideOffset, 2f, 0.1f, 0.6f), Cord(-0.95f, 4.1f, SideOffset), Cord(0.95f, 4.1f, SideOffset));
            Create("PropDormitoryCenter", grey, true, Box(0f, 0.25f, 0f, 0.9f, 0.5f, 0.5f));
            Create("PropDormitorySide", blue, true,
                Box(0f, 2f, WallZ + 0.35f, 2f, 0.2f, 0.7f), Box(-0.75f, 2.15f, WallZ + 0.35f, 0.4f, 0.12f, 0.5f));
        }

        static void CreateCanteen(Material bone)
        {
            Create("PropCanteenCeiling", bone, true,
                Tube(-0.7f, 4.45f, -SideOffset, 0.45f, 0.5f, Upright), Tube(0.6f, 4.45f, SideOffset, 0.45f, 0.5f, Upright));
            Create("PropCanteenCenter", bone, true,
                Tube(0f, 0.69f, 0f, 1.6f, 0.12f, Upright), Tube(0f, 0.32f, 0f, 0.35f, 0.64f, Upright));
            Create("PropCanteenSide", bone, true, Box(-2f, 2.5f, -2f, 0.7f, 1.2f, 0.7f));
        }

        static void CreateLaboratory(Material violet, Material glow)
        {
            Create("PropLaboratoryCeiling", glow, false, Tube(0f, 4.6f, -SideOffset, 0.15f, 3f, Sideways));
            Create("PropLaboratoryCenter", violet, true,
                Box(0f, 0.75f, 0f, 2f, 0.1f, 0.9f), Box(-0.9f, 0.35f, 0f, 0.12f, 0.7f, 0.8f), Box(0.9f, 0.35f, 0f, 0.12f, 0.7f, 0.8f));

            // Hasta el techo, para que no parezca flotar.
            Create("PropLaboratorySide", violet, true, Tube(-2f, CeilingHeight - 0.95f, -2f, 0.7f, 1.9f, Upright));
        }

        static void CreateStore(Material brown)
        {
            Create("PropStoreCeiling", brown, true,
                Box(-0.8f, 4.35f, -SideOffset, 0.7f, 0.7f, 0.7f), Box(0.5f, 4.35f, SideOffset, 0.7f, 0.7f, 0.7f));
            Create("PropStoreCenter", brown, true, Box(0f, 0.4f, 0f, 1.4f, 0.8f, 1.4f));
            Create("PropStoreSide", brown, true, Box(0f, 2f, WallZ + 0.3f, 2f, 0.1f, 0.6f),
                Box(-0.6f, 2.25f, WallZ + 0.3f, 0.5f, 0.4f, 0.4f), Box(0.45f, 2.2f, WallZ + 0.3f, 0.7f, 0.3f, 0.4f));
        }

        static void CreateMachines(Material rust)
        {
            // Acaban dentro de la pared, y siguen en la celda de al lado. Una brida tapa cada junta.
            const float joint = 2.3f;
            Create("PropMachinesCeiling", rust, true,
                Tube(0f, 4.3f, -SideOffset, 0.5f, Interior.CellSize, Sideways), Tube(0f, 4.3f, SideOffset, 0.5f, Interior.CellSize, Sideways),
                Tube(-joint, 4.3f, -SideOffset, 0.6f, 0.4f, Sideways), Tube(joint, 4.3f, -SideOffset, 0.6f, 0.4f, Sideways),
                Tube(-joint, 4.3f, SideOffset, 0.6f, 0.4f, Sideways), Tube(joint, 4.3f, SideOffset, 0.6f, 0.4f, Sideways));
            Create("PropMachinesCenter", rust, true, Tube(0f, 0.4f, 0f, 1.2f, 0.8f, Upright));
            Create("PropMachinesSide", rust, true,
                Tube(-CornerOffset, (1.9f + CeilingHeight) / 2f, -CornerOffset, 0.4f, CeilingHeight - 1.9f, Upright));
        }

        // Cinco días: cuatro rayas y la que las tacha.
        static void CreateMarks(Material white)
        {
            const float depth = 0.02f;
            const float z = WallZ + depth / 2f;
            var strokes = new InteriorBuilder.Shape[5];
            for (var i = 0; i < 4; i++)
            {
                strokes[i] = Box(-SideOffset + (i - 1.5f) * 0.14f, 1.45f, z, 0.05f, 0.5f, depth);
            }

            strokes[4] = Box(-SideOffset, 1.45f, z, 0.62f, 0.05f, depth);
            strokes[4].Rotation = Quaternion.Euler(0f, 0f, 25f);
            Create("PropMarks", white, false, strokes);
        }

        /// <summary>Le da los muebles y los tonos a un componente de una escena.</summary>
        public static void Connect(SerializedObject interiors)
        {
            var furniture = interiors.FindProperty("furniture");
            var kinds = Enum.GetNames(typeof(RoomKind));
            furniture.arraySize = kinds.Length;
            for (var i = 0; i < kinds.Length; i++)
            {
                var row = furniture.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("ceiling").objectReferenceValue = LoadPrefab($"Prop{kinds[i]}Ceiling");
                row.FindPropertyRelative("center").objectReferenceValue = LoadPrefab($"Prop{kinds[i]}Center");
                row.FindPropertyRelative("side").objectReferenceValue = LoadPrefab($"Prop{kinds[i]}Side");
            }

            interiors.FindProperty("lamp").objectReferenceValue = LoadPrefab("PropLamp");
            interiors.FindProperty("marks").objectReferenceValue = LoadPrefab("PropMarks");

            var tones = interiors.FindProperty("tones");
            tones.arraySize = ToneRows.Length;
            for (var i = 0; i < ToneRows.Length; i++)
            {
                var row = tones.GetArrayElementAtIndex(i);
                var isLamp = ToneRows[i] == "PropLamp";
                row.FindPropertyRelative("near").objectReferenceValue = LoadMaterial(ToneRows[i]);
                row.FindPropertyRelative("middle").objectReferenceValue = LoadMaterial(isLamp ? "PropLampOff" : ToneRows[i] + "Middle");

                // Al fondo no hay lámparas.
                row.FindPropertyRelative("far").objectReferenceValue = LoadMaterial(isLamp ? "PropLampOff" : ToneRows[i] + "Far");
            }
        }

        static void CreateTones()
        {
            LoadOrCreate("PropLampOff", new Color(0.4f, 0.42f, 0.44f), Color.black);
            foreach (var name in ToneRows)
            {
                if (name != "PropLamp")
                {
                    var color = LoadMaterial(name).GetColor("_BaseColor");
                    LoadOrCreate(name + "Middle", color * new Color(0.8f, 0.8f, 0.8f), Color.black);
                    LoadOrCreate(name + "Far", color * new Color(0.6f, 0.65f, 0.75f), Color.black);
                }
            }
        }

        static void Create(string name, Material material, bool isSolid, params InteriorBuilder.Shape[] shapes)
        {
            if (LoadPrefab(name) == null)
            {
                InteriorBuilder.CreatePiece(name, material, shapes, isSolid);
            }
        }

        // Con la altura desde el suelo.
        static InteriorBuilder.Shape Box(float x, float height, float z, float width, float tall, float depth) => new InteriorBuilder.Shape
        {
            Mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"),
            Position = new Vector3(x, FloorY + height, z),
            Size = new Vector3(width, tall, depth),
            Rotation = Quaternion.identity
        };

        static InteriorBuilder.Shape Tube(float x, float height, float z, float diameter, float length, Quaternion rotation) =>
            new InteriorBuilder.Shape
            {
                Mesh = AssetDatabase.LoadAssetAtPath<Mesh>(PlaceBuilder.HullPath),
                Position = new Vector3(x, FloorY + height, z),
                Size = new Vector3(diameter, diameter, length),
                Rotation = rotation
            };

        // De una hamaca al techo.
        static InteriorBuilder.Shape Cord(float x, float height, float z) =>
            Box(x, (height + CeilingHeight) / 2f, z, 0.05f, CeilingHeight - height, 0.05f);

        static GameObject LoadPrefab(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{InteriorBuilder.PrefabFolder}/{name}.prefab");

        static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        static Material LoadOrCreate(string name, Color color, Color emission)
        {
            var material = LoadMaterial(name);
            return material != null ? material : PlaceBuilder.Parts.CreateLit(name, color, emission);
        }
    }
}
