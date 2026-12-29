using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Ajusta la importación de las piezas del exterior de las bases y crea sus materiales. Se repite solo si cambia alguna.
    /// </summary>
    static class BaseKitImporter
    {
        const string ModelFolder = "Assets/_Game/Models/SubmarineBases/FBX";
        const string TexturePath = "Assets/_Game/Models/SubmarineBases/Texturas/T_BasesSubmarinas_";
        const string MaterialPath = "Assets/_Game/Materials/SubmarineBase";

        // La que hace LightWindows.
        const string EmissionName = "EmissionLit.png";

        const string NoisePath = "Assets/_Game/Textures/WearNoise.png";

        internal const string OpaqueShader = "Submarine/BaseWear";
        internal const string GlassShader = "Universal Render Pipeline/Lit";

        // Nombres dentro de los FBX.
        const string OpaqueName = "M_BasesSubmarinas";
        const string GlassName = "M_BasesSubmarinas_Vidrio";

        const float Emission = 3f;
        const float GlassAlpha = 0.35f;

        // Las ventanas del paquete casi no brillan, y en el fondo no se verían. Sus dos cuadros, en partes de la textura
        // desde abajo a la izquierda, y el color de una sala encendida.
        static readonly Rect Windows = new Rect(0f, 0.375f, 0.25f, 0.125f);
        static readonly Color WindowLight = new Color(1f, 0.8f, 0.45f);
        const float WindowGain = 5f;

        [MenuItem("Submarine/Escenario/Importar piezas de bases")]
        static void Run()
        {
            LightWindows();
            var opaque = CreateMaterial(MaterialPath, OpaqueShader, TexturePath, EmissionName, Emission, 0.25f);
            var glass = CreateMaterial(MaterialPath + "Glass", GlassShader, TexturePath, EmissionName, Emission, 0.8f);
            MakeTransparent(glass, GlassAlpha);
            foreach (var path in Directory.GetFiles(ModelFolder, "*.fbx"))
            {
                Import(path, (OpaqueName, opaque), (GlassName, glass));
            }

            AssetDatabase.SaveAssets();
        }

        static void LightWindows()
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(TexturePath + "Emission.png"));
            var area = new RectInt((int)(Windows.x * texture.width), (int)(Windows.y * texture.height),
                (int)(Windows.width * texture.width), (int)(Windows.height * texture.height));
            var pixels = texture.GetPixels(area.x, area.y, area.width, area.height);
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = WindowLight * Mathf.Min(pixels[i].maxColorComponent * WindowGain, 1f);
                pixels[i].a = 1f;
            }

            texture.SetPixels(area.x, area.y, area.width, area.height, pixels);
            File.WriteAllBytes(TexturePath + EmissionName, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(TexturePath + EmissionName);
        }

        /// <param name="materials">Nombre dentro del FBX y material del proyecto.</param>
        internal static void Import(string path, params (string Name, Material Material)[] materials)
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
            foreach (var (name, material) in materials)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            }

            importer.SaveAndReimport();
        }

        internal static void MakeTransparent(Material material, float alpha)
        {
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Si ya existe, conserva lo que no fija aquí: entre otros, el óxido y las algas.</summary>
        /// <param name="path">Sin extensión.</param>
        /// <param name="textures">El principio de la ruta de las dos texturas.</param>
        internal static Material CreateMaterial(string path, string shaderName, string textures, string emissionName, float emission,
            float smoothness)
        {
            path += ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(textures + "BaseColor.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture>(textures + emissionName));
            material.SetColor("_EmissionColor", Color.white * emission);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            if (shaderName == OpaqueShader)
            {
                material.SetTexture("_NoiseMap", AssetDatabase.LoadAssetAtPath<Texture>(NoisePath));
            }

            material.EnableKeyword("_EMISSION");

            // Con otro valor, Unity apaga el brillo al importar.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
