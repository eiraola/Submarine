using System.Collections.Generic;
using System.IO;
using Submarine.Loot;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Ajusta la importación de los objetos del botín, crea sus materiales y monta sus prefabs. Los que faltan los añade al final
    /// de la tabla; el peso y el valor de los que ya están no los toca.
    /// </summary>
    static class LootImporter
    {
        const string Folder = "Assets/_Game/Models/Loot/";
        const string MeshFolder = Folder + "Meshes";
        const string TexturePath = Folder + "Texturas/T_ObjetosAbismo_";
        const string MaterialPath = "Assets/_Game/Materials/LootObjects";
        const string PrefabFolder = "Assets/_Game/Prefabs/Loot";
        const string CogPath = "Assets/_Game/Prefabs/Cog.prefab";
        const string SettingsPath = "Assets/_Game/Settings/LootSettings.asset";

        // Nombres dentro de los FBX.
        const string OpaqueName = "M_ObjetosAbismo";
        const string GlassName = "M_ObjetosAbismo_Vidrio";

        const float Emission = 1.5f;
        const float GlassAlpha = 0.32f;

        // El de LootHighlight, sobre la propia textura: se siguen viendo los detalles.
        static readonly Color Highlight = new Color(1f, 0.58f, 0.05f) * 2.5f;

        // El orden es el de la tabla, a partir de este índice: no se puede cambiar, lo usan los guardados.
        const int FirstItem = 14;

        static readonly (string Model, string Name, int Weight, int StackSize, int Value)[] Items =
        {
            ("Valvula", "Válvula", 1, 10, 100),
            ("Manometro", "Manómetro", 1, 10, 100),
            ("Sextante", "Sextante", 2, 5, 300),
            ("Brujula", "Brújula de latón", 2, 5, 300),
            ("CamaraSubmarina", "Cámara submarina", 2, 5, 300),
            ("Cofre", "Cofre", 2, 5, 800),
            ("Escafandra", "Escafandra antigua", 2, 5, 800),
            ("CajaNegra", "Caja negra", 2, 5, 800),
            ("NucleoEnergia", "Núcleo de energía", 2, 5, 2000),
            ("CriaturaTarro", "Criatura luminosa", 2, 5, 2000),
            ("IdoloPiedra", "Ídolo de piedra", 3, 3, 5000),
            ("MascaraRitual", "Máscara ritual", 3, 3, 5000),
            ("TablillaGrabada", "Tablilla grabada", 3, 3, 5000),
            ("CorazonFoso", "Corazón del foso", 3, 1, 12000)
        };

        [MenuItem("Submarine/Escenario/Importar objetos del botín")]
        static void Run()
        {
            var opaque = CreateMaterial(string.Empty, 0.35f);
            var glass = CreateMaterial("Glass", 0.8f);
            BaseKitImporter.MakeTransparent(glass, GlassAlpha);
            glass.SetShaderPassEnabled("ShadowCaster", false);
            var highlighted = CreateMaterial("Highlight", 0.35f);
            highlighted.SetTexture("_EmissionMap", highlighted.GetTexture("_BaseMap"));
            highlighted.SetColor("_EmissionColor", Highlight);

            foreach (var path in Directory.GetFiles(Folder + "FBX", "*.fbx"))
            {
                BaseKitImporter.Import(path, (OpaqueName, opaque), (GlassName, glass));
            }

            Directory.CreateDirectory(MeshFolder);
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();

            // Más pequeña que la altura a la que está su punto: se baja para que se apoye en el suelo.
            Build("RuedaDentada", CogPath, opaque, glass, highlighted, Place.GetLootHeight(LootSettings.Cog));

            var settings = new SerializedObject(AssetDatabase.LoadAssetAtPath<LootSettings>(SettingsPath));
            var table = settings.FindProperty("items");
            for (var i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                var view = Build(item.Model, $"{PrefabFolder}/{item.Model}.prefab", opaque, glass, highlighted, null);
                var index = FirstItem + i;
                var isNew = index >= table.arraySize;
                if (isNew)
                {
                    table.arraySize = index + 1;
                }

                var row = table.GetArrayElementAtIndex(index);
                row.FindPropertyRelative("view").objectReferenceValue = view;
                if (isNew)
                {
                    // Unity copia la fila anterior.
                    row.FindPropertyRelative("name").stringValue = item.Name;
                    row.FindPropertyRelative("weight").intValue = item.Weight;
                    row.FindPropertyRelative("stackSize").intValue = item.StackSize;
                    row.FindPropertyRelative("oxygenShare").floatValue = 0f;
                    row.FindPropertyRelative("effect").intValue = 0;
                    row.FindPropertyRelative("effectTime").floatValue = 0f;
                    row.FindPropertyRelative("value").intValue = item.Value;
                    row.FindPropertyRelative("cogs").intValue = 0;
                }
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static Material CreateMaterial(string suffix, float smoothness) => BaseKitImporter.CreateMaterial(MaterialPath + suffix,
            BaseKitImporter.GlassShader, TexturePath, "Emission.png", Emission, smoothness);

        /// <param name="height">La de su punto sobre el suelo, para apoyarlo en él. Sin ella, queda centrado en el punto.</param>
        static LootView Build(string model, string path, Material opaque, Material glass, Material highlighted, float? height)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}FBX/SM_{model}.fbx");
            var isNew = AssetDatabase.LoadAssetAtPath<GameObject>(path) == null;
            var root = isNew ? new GameObject(model) : PrefabUtility.LoadPrefabContents(path);
            while (root.transform.childCount > 0)
            {
                Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
            }

            var bounds = FindBounds(source);
            var pivot = bounds.center;
            if (height is float above)
            {
                pivot.y = bounds.min.y + above;
            }

            var body = AddCombined(root, source, model, "Body", opaque, glass, false, pivot);

            // El cristal no se resalta: taparía lo de dentro.
            AddCombined(root, source, model, "Glass", glass, glass, true, pivot);

            if (!root.TryGetComponent<LootView>(out var view))
            {
                view = root.AddComponent<LootView>();
            }

            var fields = new SerializedObject(view);
            var parts = fields.FindProperty("parts");
            parts.arraySize = 1;
            parts.GetArrayElementAtIndex(0).objectReferenceValue = body;
            fields.FindProperty("normal").objectReferenceValue = opaque;
            fields.FindProperty("highlighted").objectReferenceValue = highlighted;
            fields.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            if (isNew)
            {
                Object.DestroyImmediate(root);
            }
            else
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return AssetDatabase.LoadAssetAtPath<LootView>(path);
        }

        static Bounds FindBounds(GameObject source)
        {
            var renderers = source.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        /// <summary>Junta en una malla las piezas de cristal o las que no lo son. Si no hay ninguna, no añade nada.</summary>
        static Renderer AddCombined(GameObject root, GameObject source, string model, string name, Material material, Material glass,
            bool isGlass, Vector3 pivot)
        {
            var pieces = new List<CombineInstance>();
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                for (var i = 0; i < mesh.subMeshCount; i++)
                {
                    if (renderer.sharedMaterials[i] == glass == isGlass)
                    {
                        pieces.Add(new CombineInstance
                        {
                            mesh = mesh,
                            subMeshIndex = i,
                            transform = Matrix4x4.Translate(-pivot) * renderer.localToWorldMatrix
                        });
                    }
                }
            }

            if (pieces.Count == 0)
            {
                return null;
            }

            var path = $"{MeshFolder}/{model}{name}.asset";
            var combined = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (combined == null)
            {
                combined = new Mesh();
                AssetDatabase.CreateAsset(combined, path);
            }

            combined.Clear();
            combined.CombineMeshes(pieces.ToArray());
            EditorUtility.SetDirty(combined);

            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = combined;
            var result = child.AddComponent<MeshRenderer>();
            result.sharedMaterial = material;
            return result;
        }
    }
}
