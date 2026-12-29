using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Ajusta la importación de las piezas del interior y crea sus materiales. Se repite solo si cambia alguna pieza.
    /// </summary>
    static class SubmarineInteriorImporter
    {
        public const string OpaquePath = "Assets/_Game/Materials/SubmarineInterior.mat";
        public const string GlassPath = "Assets/_Game/Materials/SubmarineInteriorGlass.mat";
        public const string DomeGlassPath = "Assets/_Game/Materials/SubmarineDomeGlass.mat";

        const string ModelFolder = "Assets/_Game/Models/SubmarineInterior/FBX";
        const string TextureFolder = "Assets/_Game/Models/SubmarineInterior/Texturas";

        // Nombres dentro de los FBX.
        const string OpaqueName = "M_Submarino";
        const string GlassName = "M_Submarino_Vidrio";

        const float Emission = 1.5f;
        const float GlassAlpha = 0.32f;

        // Con la del paquete, el piloto lo vería todo tras un velo.
        const float DomeAlpha = 0.1f;

        [MenuItem("Submarine/Submarino/Importar piezas del interior")]
        static void Run()
        {
            var opaque = CreateMaterial(OpaquePath, 0.25f);
            var glass = CreateGlass(GlassPath, GlassAlpha);
            var dome = CreateGlass(DomeGlassPath, DomeAlpha);

            // Los de la lámpara, en cada cara, taparían la vista del piloto.
            dome.SetFloat("_SpecularHighlights", 0f);
            dome.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            foreach (var path in Directory.GetFiles(ModelFolder, "*.fbx"))
            {
                Import(path, opaque, glass);
            }

            AssetDatabase.SaveAssets();
        }

        static void Import(string path, Material opaque, Material glass)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importTangents = ModelImporterTangents.None;

            // El montador las combina.
            importer.isReadable = true;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), OpaqueName), opaque);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), GlassName), glass);
            importer.SaveAndReimport();
        }

        static Material CreateGlass(string path, float alpha)
        {
            var material = CreateMaterial(path, 0.8f);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        static Material CreateMaterial(string path, float smoothness)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(TextureFolder + "/T_Submarino_BaseColor.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture>(TextureFolder + "/T_Submarino_Emission.png"));
            material.SetColor("_EmissionColor", Color.white * Emission);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            material.EnableKeyword("_EMISSION");

            // Con otro valor, Unity apaga el brillo al importar.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
