using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Submarine.World.Editor
{
    /// <summary>Genera una fosa del mapa de una semilla en una escena vacía, sin guardarla, para mirarla sin jugar.</summary>
    public sealed class MapPreview : EditorWindow
    {
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string DressingPath = "Assets/_Game/Settings/DressingSettings.asset";
        const string MaterialPath = "Assets/_Game/Materials/SeaFloor.mat";
        const string DressingMaterialPath = "Assets/_Game/Materials/Scenery.mat";

        // Parecidos a los de WaterView.
        static readonly float[] Visibilities = { 60f, 40f, 35f, 30f };
        static readonly Color[] Colors =
        {
            new Color(0.025f, 0.145f, 0.14f), new Color32(0x0A, 0x4A, 0x40, 0xFF), new Color(0.06f, 0.03f, 0.12f), new Color(0.01f, 0.01f, 0.015f)
        };
        const float UnderwaterSun = 0.15f;
        static readonly Color AbyssAmbient = new Color(0.3f, 0.14f, 0.4f);

        [SerializeField] int seed = 1;
        [SerializeField] int layer;
        [SerializeField] bool isUnderwater;
        Dressing dressing;

        [MenuItem("Submarine/Mapa/Ver semilla")]
        static void Open() => GetWindow<MapPreview>("Mapa");

        void OnGUI()
        {
            seed = EditorGUILayout.IntField("Semilla", seed);
            layer = EditorGUILayout.IntSlider("Fosa", layer + 1, 1, LoadSettings().Layers.Count) - 1;
            if (GUILayout.Button("Generar") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                dressing = Create(seed, layer).GetComponent<Dressing>();
                SetWater(isUnderwater, layer);
            }

            EditorGUI.BeginChangeCheck();
            isUnderwater = EditorGUILayout.Toggle("Niebla y luz del juego", isUnderwater);
            if (EditorGUI.EndChangeCheck())
            {
                SetWater(isUnderwater, layer);
            }
        }

        // Sin jugar no hay cámara que siga: las piezas pequeñas salen alrededor de la vista de escena.
        void OnInspectorUpdate()
        {
            if (dressing != null && SceneView.lastActiveSceneView != null)
            {
                dressing.Refresh(SceneView.lastActiveSceneView.camera.transform.position);
            }
        }

        /// <summary>Terreno, vestido y lugares. Sustituye la escena abierta.</summary>
        public static WorldTerrain Create(int seed, int layer = 0)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var terrain = CreateTerrain(seed, default, layer);
            AddDressing(terrain, seed, layer);
            AddPlaces(terrain, seed, layer);
            return terrain;
        }

        /// <param name="scene">Donde se crea. Por defecto, la abierta.</param>
        public static WorldTerrain CreateTerrain(int seed, Scene scene, int layer = 0)
        {
            var terrain = new GameObject("Terrain").AddComponent<WorldTerrain>();
            if (scene.IsValid())
            {
                SceneManager.MoveGameObjectToScene(terrain.gameObject, scene);
            }

            var settings = LoadSettings();
            var serialized = new SerializedObject(terrain);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            terrain.Generate(WorldPlanner.Create(seed, settings));
            terrain.Load(layer);
            return terrain;
        }

        /// <summary>El vestido, en el mismo objeto que el terreno.</summary>
        public static Dressing AddDressing(WorldTerrain terrain, int seed, int layer = 0)
        {
            var dressing = terrain.gameObject.AddComponent<Dressing>();
            var settings = LoadSettings();
            var serialized = new SerializedObject(dressing);
            serialized.FindProperty("world").objectReferenceValue = settings;
            serialized.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DressingSettings>(DressingPath);
            serialized.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(DressingMaterialPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            dressing.Generate(WorldPlanner.Create(seed, settings), terrain.Heights);
            dressing.Load(layer);
            return dressing;
        }

        public static void AddPlaces(WorldTerrain terrain, int seed, int layer = 0)
        {
            var target = WorldPlanner.Create(seed, LoadSettings()).Layers[layer];
            for (var i = 0; i < target.Places.Count; i++)
            {
                Place.Create(target.PrefabOf(i), target.Places[i], terrain.transform);
            }
        }

        /// <summary>La que tiene que salir en la partida con esa semilla.</summary>
        public static int GetCheck(int seed)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var terrain = CreateTerrain(seed, scene);
                var plan = WorldPlanner.Create(seed, LoadSettings());
                return WorldMap.ComputeCheck(plan, terrain.Heights, AddDressing(terrain, seed), Interior.CreateMaps(plan));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static WorldSettings LoadSettings() => AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath);

        /// <summary>Con la niebla y la luz del juego, o sin niebla y de día.</summary>
        public static void SetWater(bool isUnderwater, int layer)
        {
            var ambient = !isUnderwater ? Color.gray
                : layer > 0 ? new Color(0.38f, 0.58f, 0.42f) : new Color(0.38f, 0.58f, 0.53f);
            RenderSettings.fog = isUnderwater;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Colors[layer];
            RenderSettings.fogStartDistance = 0f;
            RenderSettings.fogEndDistance = Visibilities[layer];
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = isUnderwater ? Color.Lerp(ambient, AbyssAmbient, 0.35f) : ambient;
            RenderSettings.ambientGroundColor = isUnderwater ? AbyssAmbient : ambient;
            foreach (var sun in FindObjectsByType<Light>())
            {
                sun.intensity = isUnderwater ? UnderwaterSun : 1f;
            }
        }
    }
}
