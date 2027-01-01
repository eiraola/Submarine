using System.IO;
using UnityEditor;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Ajusta la importación de las estaciones y del lanzaarpones, como las piezas del interior, y crea sus materiales.
    /// </summary>
    static class SubmarineEquipmentImporter
    {
        const string EquipmentFolder = "Assets/_Game/Models/SubmarineEquipment";
        const string GunFolder = "Assets/_Game/Models/HarpoonGun";
        const string MaterialFolder = "Assets/_Game/Materials/";
        const float Smoothness = 0.25f;

        [MenuItem("Submarine/Submarino/Importar equipo")]
        static void Run()
        {
            var textures = EquipmentFolder + "/Texturas/T_EquipoSubmarino";
            var opaque = SubmarineInteriorImporter.CreateMaterial(MaterialFolder + "SubmarineEquipment.mat", textures, Smoothness);
            var glass = SubmarineInteriorImporter.CreateGlass(
                MaterialFolder + "SubmarineEquipmentGlass.mat", textures, SubmarineInteriorImporter.GlassAlpha);
            foreach (var path in Directory.GetFiles(EquipmentFolder + "/FBX", "*.fbx"))
            {
                SubmarineInteriorImporter.Import(path, ("M_EquipoSubmarino", opaque), ("M_EquipoSubmarino_Vidrio", glass));
            }

            var gun = SubmarineInteriorImporter.CreateMaterial(
                MaterialFolder + "HarpoonGun.mat", GunFolder + "/Texturas/T_LanzaArpones", Smoothness);
            foreach (var path in Directory.GetFiles(GunFolder + "/FBX", "*.fbx"))
            {
                SubmarineInteriorImporter.Import(path, ("M_LanzaArpones", gun));
            }

            AssetDatabase.SaveAssets();
        }
    }
}
