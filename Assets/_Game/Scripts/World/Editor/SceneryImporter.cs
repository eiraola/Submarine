using System.IO;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Ajusta la importación de los modelos del escenario, crea su material y rellena sus medidas en DressingSettings.
    /// Se repite solo si cambia algún modelo.
    /// </summary>
    static class SceneryImporter
    {
        const string ModelFolder = "Assets/_Game/Models/Scenery/FBX";
        const string TextureFolder = "Assets/_Game/Models/Scenery/Texturas";
        const string MaterialPath = "Assets/_Game/Materials/Scenery.mat";
        const string SettingsPath = "Assets/_Game/Settings/DressingSettings.asset";

        // Los que pide el paquete.
        const float Emission = 1.48f;
        const float Smoothness = 0.285f;
        const float Metallic = 0.04f;

        // En metros por metro: 25 grados las rocas y los volcanes, y 8 los pilares y ruinas. Corales y plantas, nada,
        // menos el musgo, que se agarra a las paredes: 63.
        const int Moss = 29;
        const float MossTilt = 2f;
        const float RockTilt = 0.466f;
        const float UprightTilt = 0.14f;

        // Partes del alto: hasta la primera es el pie; desde la segunda se mide la caja.
        const float FootShare = 0.1f;
        const float BoxShare = 0.3f;

        [MenuItem("Submarine/Escenario/Medir modelos")]
        static void Run()
        {
            CreateMaterial();
            var paths = Directory.GetFiles(ModelFolder, "*.fbx");
            System.Array.Sort(paths);
            var settings = new SerializedObject(AssetDatabase.LoadAssetAtPath<DressingSettings>(SettingsPath));
            var models = settings.FindProperty("models");
            models.arraySize = paths.Length;
            for (var i = 0; i < paths.Length; i++)
            {
                Import(paths[i], IsArch(i + 1));
                Measure(models.GetArrayElementAtIndex(i), AssetDatabase.LoadAssetAtPath<Mesh>(paths[i]), GetShape(i + 1), GetTilt(i + 1));
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // Se pasa por debajo: una caja taparía el hueco.
        static bool IsArch(int number) => number == 19 || number == 39;

        // Rocas, ruinas, volcanes y chimeneas. Corales y plantas se atraviesan.
        static DressingShape GetShape(int number)
        {
            var isSolid = number >= 11 && number <= 20 || number >= 31;
            return !isSolid ? DressingShape.None : IsArch(number) ? DressingShape.Mesh : DressingShape.Box;
        }

        static float GetTilt(int number)
        {
            if (number == Moss)
            {
                return MossTilt;
            }

            var isUpright = number >= 17 && number <= 20 || number >= 37;
            return GetShape(number) == DressingShape.None ? 0f : isUpright ? UprightTilt : RockTilt;
        }

        static void Import(string path, bool isReadable)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.bakeAxisConversion = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importTangents = ModelImporterTangents.None;

            // Su colisión se prepara al generar el mapa.
            importer.isReadable = isReadable;
            importer.SaveAndReimport();
        }

        static void Measure(SerializedProperty model, Mesh mesh, DressingShape shape, float maxTilt)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(vertices);
            var height = mesh.bounds.max.y;
            var lean = maxTilt / Mathf.Sqrt(1f + maxTilt * maxTilt);
            float radius = 0f, footRadius = 0f;
            var box = new Bounds(Vector3.up * height, Vector3.zero);
            foreach (var vertex in vertices)
            {
                var fromCenter = new Vector2(vertex.x, vertex.z).magnitude;
                radius = Mathf.Max(radius, fromCenter + vertex.y * lean);
                footRadius = Mathf.Max(footRadius, vertex.y < height * FootShare ? fromCenter : 0f);
                if (vertex.y >= height * BoxShare)
                {
                    box.Encapsulate(vertex);
                    box.Encapsulate(new Vector3(vertex.x, 0f, vertex.z));
                }
            }

            model.FindPropertyRelative("mesh").objectReferenceValue = mesh;
            model.FindPropertyRelative("shape").enumValueIndex = (int)shape;
            model.FindPropertyRelative("maxTilt").floatValue = maxTilt;
            model.FindPropertyRelative("radius").floatValue = radius;
            model.FindPropertyRelative("footRadius").floatValue = footRadius;
            model.FindPropertyRelative("height").floatValue = height;
            model.FindPropertyRelative("box").boundsValue = box;
        }

        static void CreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(TextureFolder + "/Abisal_Color.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture>(TextureFolder + "/Abisal_Emision.png"));
            material.SetColor("_EmissionColor", Color.white * Emission);
            material.SetFloat("_Smoothness", Smoothness);
            material.SetFloat("_Metallic", Metallic);
            material.EnableKeyword("_EMISSION");

            // Con otro valor, Unity apaga el brillo al importar.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            EditorUtility.SetDirty(material);
        }
    }
}
