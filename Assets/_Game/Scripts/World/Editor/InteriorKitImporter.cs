using System.IO;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Ajusta la importación de las piezas del interior de las bases y crea sus materiales: tres opacos, de la salida al
    /// fondo, y uno de vidrio. Se repite solo si cambia alguna.
    /// </summary>
    static class InteriorKitImporter
    {
        public const string ModelFolder = "Assets/_Game/Models/BaseInterior/FBX";
        const string TexturePath = "Assets/_Game/Models/BaseInterior/Texturas/T_InterioresBases_";
        const string MaterialPath = "Assets/_Game/Materials/BaseInterior";
        const float GlassAlpha = 0.2f;

        [MenuItem("Submarine/Escenario/Importar piezas de interior")]
        static void Run()
        {
            var near = CreateMaterial("", BaseKitImporter.OpaqueShader, Color.white, 1.5f, 0.25f);
            CreateMaterial("Middle", BaseKitImporter.OpaqueShader, new Color(0.8f, 0.8f, 0.8f), 0.6f, 0.25f);
            CreateMaterial("Far", BaseKitImporter.OpaqueShader, new Color(0.6f, 0.65f, 0.75f), 0.15f, 0.25f);
            var glass = CreateMaterial("Glass", BaseKitImporter.GlassShader, Color.white, 1f, 0.8f);
            BaseKitImporter.MakeTransparent(glass, GlassAlpha);
            foreach (var path in Directory.GetFiles(ModelFolder, "*.fbx"))
            {
                BaseKitImporter.Import(path, ("M_InterioresBases", near), ("M_InterioresBases_Vidrio", glass));
            }

            AssetDatabase.SaveAssets();
        }

        static Material CreateMaterial(string suffix, string shader, Color color, float emission, float smoothness)
        {
            var material = BaseKitImporter.CreateMaterial(MaterialPath + suffix, shader, TexturePath, "Emission.png", emission, smoothness);
            material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
