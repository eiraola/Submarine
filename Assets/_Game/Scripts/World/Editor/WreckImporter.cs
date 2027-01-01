using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Ajusta la importación de los pecios y crea sus materiales: uno opaco y otro de vidrio por pecio. Se repite solo si cambia alguno.
    /// </summary>
    static class WreckImporter
    {
        const string Folder = "Assets/_Game/Models/Wrecks/";
        const string MaterialPath = "Assets/_Game/Materials/Wreck";

        // Las de su montículo de arena, teñidas para que el material del terreno no las pinte de camino.
        const string SandPath = Folder + "Sand/Wreck";

        // Su arena lleva el material del terreno, que se pinta según la posición en el mapa: continúa el suelo sin costura.
        const string SandMaterialPath = "Assets/_Game/Materials/SeaFloor.mat";
        const int TextureSize = 2048;
        const float Smoothness = 0.25f;
        const float GlassSmoothness = 0.8f;

        // En el orden de las variantes.
        static readonly string[] Names = { "01_Partido", "02_Volcado", "03_Aplastado", "04_CupulaRota", "05_Enterrado" };

        internal static int Count => Names.Length;

        internal static GameObject LoadModel(int variant) => AssetDatabase.LoadAssetAtPath<GameObject>(GetModelPath(variant));

        static string GetModelPath(int variant) => $"{Folder}FBX/SM_SubDestruido_{Names[variant]}.fbx";

        internal static Mesh LoadSand(int variant) => AssetDatabase.LoadAssetAtPath<Mesh>(GetSandPath(variant));

        static string GetSandPath(int variant) => $"{SandPath}{variant + 1:00}.asset";

        [MenuItem("Submarine/Escenario/Importar naufragios")]
        static void Run()
        {
            var sand = AssetDatabase.LoadAssetAtPath<Material>(SandMaterialPath);
            for (var i = 0; i < Names.Length; i++)
            {
                var number = Names[i].Substring(0, 2);
                var texture = ImportTexture($"{Folder}Texturas/T_SubDestruido_{number}_BaseColor.png");
                var opaque = CreateMaterial(MaterialPath + number, texture, Smoothness);
                var glass = CreateMaterial($"{MaterialPath}{number}Glass", texture, GlassSmoothness);

                // El alfa de la textura trae las grietas y la suciedad.
                BaseKitImporter.MakeTransparent(glass, 1f);
                glass.SetShaderPassEnabled("ShadowCaster", false);
                BaseKitImporter.Import(GetModelPath(i), ($"M_SubDestruido_{number}", opaque), ($"M_SubDestruido_{number}_Vidrio", glass), ("M_Arena", sand));
                SaveSand(i);

                // Solo se dibujan y chocan: sin copia en la memoria del procesador.
                var importer = (ModelImporter)AssetImporter.GetAtPath(GetModelPath(i));
                importer.isReadable = false;
                importer.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
        }

        static void SaveSand(int variant)
        {
            var source = WreckBuilder.FindPiece(LoadModel(variant), WreckBuilder.SandName).sharedMesh;
            var mesh = LoadSand(variant);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, GetSandPath(variant));
            }

            mesh.Clear();
            mesh.vertices = source.vertices;
            mesh.normals = source.normals;
            mesh.triangles = source.triangles;

            // Sin colores, Unity da blanco, que en el terreno es un camino.
            mesh.colors32 = new Color32[mesh.vertexCount];
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        static Texture ImportTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = TextureSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        static Material CreateMaterial(string path, Texture texture, float smoothness)
        {
            path += ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
