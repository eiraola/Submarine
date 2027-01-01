using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Viste las estaciones, las averías, las herramientas y el arpón con sus modelos, en la escena abierta y en sus prefabs.
    /// Los objetos con función no se mueven: solo cambia lo que se ve. Se puede repetir.
    /// </summary>
    static class SubmarineEquipmentBuilder
    {
        const string SetPath = "Assets/_Game/Models/SubmarineEquipment/FBX/Conjunto_";
        const string MeshFolder = "Assets/_Game/Models/SubmarineEquipment/Combined";
        const string GunPath = "Assets/_Game/Models/HarpoonGun/FBX/";
        const string GunMeshFolder = "Assets/_Game/Models/HarpoonGun/Combined";
        const string PrefabFolder = "Assets/_Game/Prefabs/";

        const string EnergySet = "01_Panel_Energia";
        const string KitchenSet = "02_Cocina";
        const string MedicalSet = "03_Equipo_Medico";
        const string ToolSet = "04_Herramientas";
        const string RadarSet = "05_Radar";
        const string FaultSet = "06_Averias";
        const string TrunkSet = "07_Baul";

        // Metros: de la cola a la punta.
        const float HarpoonLength = 0.67f;

        // Lo que se pega cada avería a su pared: el sitio de las de los lados está unos centímetros por delante.
        static (string Name, float Back)[] Faults => new[] { ("Fault1", 0.05f), ("Fault2", 0.05f), ("Fault3", 0f) };

        // La grieta: su giro, en grados, y su largo.
        const float CrackAngle = 72f;
        const float CrackLength = 0.48f;
        const float JetSpacing = 0.14f;

        static Vector3 FlameScale => new Vector3(2f, 2.4f, 1.3f);

        [MenuItem("Submarine/Submarino/Montar equipo")]
        static void Build()
        {
            var vessel = GameObject.Find("Vessel").transform;
            var interior = vessel.Find("Interior");
            BuildEnergyPanel(interior.Find("EnergyFrame"));
            BuildRadar(vessel.Find("RadarScreen/Frame"));
            BuildDefibrillator(interior.Find("Defibrillator"));
            BuildFurniture(interior.Find("Rooms"));
            BuildToolRack(interior.Find("ToolRack"));
            BuildTools(vessel.Find("Repairs"));
            foreach (var (name, back) in Faults)
            {
                BuildFault(vessel.Find("Repairs/" + name), back);
            }

            EditPrefab("Vessel/Kitchen", BuildKitchen);
            EditPrefab("HarpoonGun", BuildGun);
            EditPrefab("Harpoon", BuildHarpoon);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(vessel.gameObject.scene);
        }

        // Sin el frente ni la consola del conjunto: la pantalla de verdad llena el hueco.
        static void BuildEnergyPanel(Transform frame)
        {
            ClearLook(frame);
            frame.localPosition = new Vector3(1.38f, 0.234f, -15.125f);

            // Algo más estrecho, para no asomar al hueco de la puerta: solo tapa margen de la pantalla.
            frame.localScale = new Vector3(0.977f, 1f, 1f);
            AddModel(frame, "EnergyPanel", FromSet(EnergySet, Matrix4x4.identity, "SM_Energia_Armario"));
        }

        static void BuildRadar(Transform frame)
        {
            ClearLook(frame);
            frame.localPosition = Vector3.zero;
            frame.localScale = Vector3.one;

            // El hueco del marco no está en su centro.
            var place = Matrix4x4.Translate(new Vector3(0.06f, -1.26f, 0.045f));
            AddModel(frame, "RadarFrame", FromSet(RadarSet, place, "SM_Radar_Marco", "SM_Radar_Manometro", "SM_Radar_Mando",
                "SM_Radar_Mando_Laton", "SM_Radar_Pulsador", "SM_Radar_Conmutador", "SM_Radar_Tirador", "SM_Radar_Asa_Acero",
                "SM_Radar_Asa_Laton"));
        }

        static void BuildDefibrillator(Transform device)
        {
            Remove(device, "Case", "Screen", "PaddleFront", "PaddleBack");
            var place = Place(new Vector3(0.09f, 0f, 0f), 90f) * Matrix4x4.Translate(new Vector3(1.45f, -1.15f, 0f));
            AddModel(device, "Defibrillator", FromSet(MedicalSet, place,
                "SM_Desfibrilador_Caja", "SM_Desfibrilador_Puerta", "SM_Desfibrilador_Pala"));
        }

        // La camilla y el baúl no tienen función propia: van con su caja de colisión, como los demás muebles.
        static void BuildFurniture(Transform rooms)
        {
            Remove(rooms, "Equipment");
            var root = SubmarineInteriorBuilder.CreateChild("Equipment", rooms);

            var floor = Matrix4x4.Translate(new Vector3(0f, -0.9f, 0f));
            var bed = FromSet(MedicalSet, floor * Place(new Vector3(1.45f, 0f, -8.17f), 270f),
                "SM_Camilla_Estructura", "SM_Camilla_Colchon", "SM_Camilla_Almohada", "SM_Camilla_Correa");
            var drip = Place(new Vector3(1.85f, 0f, -7.75f), 90f) * Matrix4x4.Translate(new Vector3(-0.15f, 0f, -0.52f));
            Append(bed, FromSet(MedicalSet, floor * drip, "SM_Gotero_Soporte", "SM_Gotero_Bolsa"));
            AddModel(root, "Stretcher", bed);
            SubmarineInteriorBuilder.AddBox("StretcherSolid", root, new Vector3(1.45f, 0.31f, -8.17f), new Vector3(0.7f, 0.62f, 1.9f));

            var trunk = floor * Place(new Vector3(1.6f, 0f, -5.7f), 90f);
            var chest = FromSet(TrunkSet, trunk, "SM_Baul_Cuerpo");

            // En el conjunto está abierta.
            Append(chest, Loose(TrunkSet, "SM_Baul_Tapa", trunk * Matrix4x4.Translate(new Vector3(0f, 0.421f, 0.276f))));
            AddModel(root, "Trunk", chest);
            SubmarineInteriorBuilder.AddBox("TrunkSolid", root, new Vector3(1.6f, 0.3f, -5.7f), new Vector3(0.57f, 0.6f, 1.06f));
        }

        static void BuildToolRack(Transform rack)
        {
            Remove(rack, "Board");
            var place = Matrix4x4.Translate(new Vector3(0f, -1.25f, 0f));
            var parts = FromSet(ToolSet, place, "SM_Panel_Herramientas");
            var wrench = new Vector3(-0.225f, 0.04f, -0.046f);
            Append(parts, Loose(ToolSet, "SM_Llave_Pequena", Matrix4x4.Translate(wrench)));
            Append(parts, Loose(ToolSet, "SM_Gancho_Panel", Matrix4x4.Translate(wrench + new Vector3(0f, 0.088f, 0.024f))));
            AddModel(rack, "ToolRack", parts);

            // En el listón de abajo, que sobresale.
            for (var i = 1; i <= 3; i++)
            {
                var label = rack.Find("Name" + i);
                label.localPosition = new Vector3(label.localPosition.x, -0.258f, -0.108f);
            }
        }

        // La mano va en el origen y las boquillas, hacia -X.
        static void BuildTools(Transform repairs)
        {
            var extinguisher = repairs.Find("Extinguisher");
            Remove(extinguisher, "Body", "Neck", "Lever", "Nozzle");
            AddModel(extinguisher, "Extinguisher",
                Loose(ToolSet, "SM_Extintor", Matrix4x4.Translate(new Vector3(0f, -0.2f, 0f))));
            extinguisher.Find("Use").localPosition = new Vector3(-0.1f, -0.1f, 0f);

            var hammer = repairs.Find("Hammer");
            Remove(hammer, "Handle", "Head");
            AddModel(hammer, "Hammer", Loose(ToolSet, "SM_Martillo", Place(new Vector3(0f, -0.15f, 0f), 90f)));

            var welder = repairs.Find("Welder");
            Remove(welder, "Body", "Grip", "Tip");
            AddModel(welder, "Welder", Loose(ToolSet, "SM_Soldador", Place(new Vector3(0.05f, 0f, 0f), 180f)));
            welder.Find("Use").localPosition = new Vector3(-0.24f, -0.065f, 0f);
        }

        // El fuego crece en Y, la abolladura se aplana en Z y el cordón tapa la grieta en X: así se ve el progreso.
        static void BuildFault(Transform fault, float back)
        {
            for (var i = 1; i <= 3; i++)
            {
                var flame = fault.Find("Fire/Flame" + i);
                Remove(flame, "Rhomb");
                flame.localScale = FlameScale;
                AddModel(flame, "FaultFlame", Loose(KitchenSet, "FX_Llama_Quemador", Matrix4x4.identity));
            }

            var plate = Loose(FaultSet, "SM_Averia_Placa", Matrix4x4.identity);
            var dent = fault.Find("Dent");
            Remove(dent, "Bulge", "Fold1", "Fold2", "Fold3", "Fold4");
            dent.localPosition = new Vector3(0f, 0f, back);
            var bulge = Loose(FaultSet, "SM_Averia_Abolladura", Matrix4x4.Translate(new Vector3(-0.01f, -0.02f, -0.03f)));
            Append(bulge, plate);
            AddModel(dent, "FaultDent", bulge);

            var leak = fault.Find("Leak");
            leak.localPosition = new Vector3(0f, 0f, back);
            var gap = Loose(FaultSet, "SM_Averia_Grieta", Matrix4x4.Translate(new Vector3(0f, -0.015f, -0.03f)));
            Append(gap, plate);
            AddModel(leak, "FaultLeak", gap);

            var crack = leak.Find("Crack");
            Remove(crack, "Gap");
            crack.SetLocalPositionAndRotation(new Vector3(0f, 0f, -0.045f), Quaternion.Euler(0f, 0f, CrackAngle));
            var bead = crack.Find("Bead");
            bead.localPosition = new Vector3(-CrackLength / 2f, 0f, 0f);
            var cord = bead.Find("Cord");
            cord.localPosition = new Vector3(CrackLength / 2f, 0f, -0.015f);
            cord.localScale = new Vector3(CrackLength, 0.07f, 0.04f);
            for (var i = 0; i < 3; i++)
            {
                leak.Find("Jet" + (i + 1)).localPosition =
                    crack.localPosition + crack.localRotation * new Vector3((i - 1) * JetSpacing, 0f, 0f);
            }
        }

        static void BuildKitchen(Transform kitchen)
        {
            Remove(kitchen, "Top", "Board", "HobA", "HobB", "Pot", "Cutting", "Door1", "Door2", "Door3");

            // Se queda con su caja de colisión.
            ClearLook(kitchen.Find("Counter"));
            AddModel(kitchen, "Kitchen", FromSet(KitchenSet, Place(new Vector3(-0.4f, 0f, 0f), 270f)));
        }

        static void BuildGun(Transform gun)
        {
            Remove(gun, "Barrel", "Body", "Grip", "Muzzle");
            var place = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));
            var body = new Dictionary<Material, List<CombineInstance>>();
            var loaded = new Dictionary<Material, List<CombineInstance>>();
            foreach (var view in LoadRenderers(GunPath + "SM_LanzaArpones_Completo.fbx"))
            {
                Add(view.name == "SM_Arpon_Basico" ? loaded : body, view, place * view.transform.localToWorldMatrix);
            }

            AddModel(gun, "HarpoonGun", body, GunMeshFolder);
            AddModel(gun, "LoadedHarpoon", loaded, GunMeshFolder);
        }

        static void BuildHarpoon(Transform harpoon)
        {
            Remove(harpoon, "Shaft", "Head", "Fins");
            var parts = new Dictionary<Material, List<CombineInstance>>();
            foreach (var view in LoadRenderers(GunPath + "SM_Arpon_Basico.fbx"))
            {
                Add(parts, view, Place(new Vector3(0f, 0f, -HarpoonLength), 180f));
            }

            AddModel(harpoon, "FlyingHarpoon", parts, GunMeshFolder);
        }

        /// <summary>Las piezas de un conjunto, donde están en él. Sin nombres, todas menos los efectos.</summary>
        static Dictionary<Material, List<CombineInstance>> FromSet(string set, Matrix4x4 place, params string[] names)
        {
            var parts = new Dictionary<Material, List<CombineInstance>>();
            foreach (var view in LoadRenderers($"{SetPath}{set}.fbx"))
            {
                var name = PieceName(view);
                if (names.Length == 0 ? !name.StartsWith("FX_") : ArrayUtility.Contains(names, name))
                {
                    Add(parts, view, place * view.transform.localToWorldMatrix);
                }
            }

            return parts;
        }

        /// <summary>Una pieza de un conjunto, con su origen donde se diga.</summary>
        static Dictionary<Material, List<CombineInstance>> Loose(string set, string name, Matrix4x4 place)
        {
            var parts = new Dictionary<Material, List<CombineInstance>>();
            var views = LoadRenderers($"{SetPath}{set}.fbx");
            Add(parts, System.Array.Find(views, view => PieceName(view) == name), place);
            return parts;
        }

        static MeshRenderer[] LoadRenderers(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>();

        // En los conjuntos, los nombres llevan detrás _Conj o su número.
        static string PieceName(MeshRenderer view) => Regex.Replace(view.name, @"_(Conj|\d\d)$", "");

        static void Add(Dictionary<Material, List<CombineInstance>> parts, MeshRenderer view, Matrix4x4 place)
        {
            var mesh = view.GetComponent<MeshFilter>().sharedMesh;
            var materials = view.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
            {
                if (!parts.TryGetValue(materials[i], out var instances))
                {
                    parts.Add(materials[i], instances = new List<CombineInstance>());
                }

                instances.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = place });
            }
        }

        static void Append(Dictionary<Material, List<CombineInstance>> parts, Dictionary<Material, List<CombineInstance>> others)
        {
            foreach (var (material, instances) in others)
            {
                if (parts.TryGetValue(material, out var existing))
                {
                    existing.AddRange(instances);
                }
                else
                {
                    parts.Add(material, instances);
                }
            }
        }

        static void AddModel(Transform parent, string name, Dictionary<Material, List<CombineInstance>> parts,
            string folder = MeshFolder)
        {
            // Si ya está, se conserva: PlayerAvatar tiene una referencia al arpón cargado.
            var previous = parent.Find(name);
            var model = SubmarineInteriorBuilder.AddCombined(folder, name, parts, parent, previous);
            model.layer = parent.gameObject.layer;
            model.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Matrix4x4 Place(Vector3 position, float yaw) =>
            Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one);

        static void Remove(Transform parent, params string[] names)
        {
            foreach (var name in names)
            {
                var child = parent.Find(name);
                if (child != null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        // Quita la malla provisional y deja el objeto.
        static void ClearLook(Transform target)
        {
            Object.DestroyImmediate(target.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(target.GetComponent<MeshFilter>());
        }

        static void EditPrefab(string name, System.Action<Transform> edit)
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope($"{PrefabFolder}{name}.prefab");
            edit(scope.prefabContentsRoot.transform);
        }
    }
}
