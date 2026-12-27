using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Submarine.World.Editor
{
    /// <summary>Genera el mapa de una semilla en una escena vacía, sin guardarla, para mirarlo sin jugar.</summary>
    public sealed class MapPreview : EditorWindow
    {
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string DressingPath = "Assets/_Game/Settings/DressingSettings.asset";
        const string MaterialPath = "Assets/_Game/Materials/SeaFloor.mat";
        const string DressingMaterialPath = "Assets/_Game/Materials/Scenery.mat";

        // Parecidos a los de WaterView.
        const float FirstVisibility = 60f;
        const float SecondVisibility = 40f;
        const float UnderwaterSun = 0.15f;
        static readonly Color AbyssAmbient = new Color(0.3f, 0.14f, 0.4f);

        [SerializeField] int seed = 1;
        [SerializeField] bool isUnderwater;
        [SerializeField] bool isSecondLayer;
        Dressing dressing;

        [MenuItem("Submarine/Mapa/Ver semilla")]
        static void Open() => GetWindow<MapPreview>("Mapa");

        void OnGUI()
        {
            seed = EditorGUILayout.IntField("Semilla", seed);
            if (GUILayout.Button("Generar") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                dressing = Create(seed).GetComponent<Dressing>();
                SetWater(isUnderwater, isSecondLayer);
            }

            EditorGUI.BeginChangeCheck();
            isUnderwater = EditorGUILayout.Toggle("Niebla y luz del juego", isUnderwater);
            isSecondLayer = EditorGUILayout.Toggle("De la segunda capa", isSecondLayer);
            if (EditorGUI.EndChangeCheck())
            {
                SetWater(isUnderwater, isSecondLayer);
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
        public static WorldTerrain Create(int seed)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var terrain = CreateTerrain(seed, default);
            AddDressing(terrain, seed);
            AddPlaces(terrain, seed);
            return terrain;
        }

        /// <param name="scene">Donde se crea. Por defecto, la abierta.</param>
        public static WorldTerrain CreateTerrain(int seed, Scene scene)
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
            return terrain;
        }

        /// <summary>El vestido, en el mismo objeto que el terreno.</summary>
        public static Dressing AddDressing(WorldTerrain terrain, int seed)
        {
            var dressing = terrain.gameObject.AddComponent<Dressing>();
            var settings = LoadSettings();
            var serialized = new SerializedObject(dressing);
            serialized.FindProperty("world").objectReferenceValue = settings;
            serialized.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DressingSettings>(DressingPath);
            serialized.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(DressingMaterialPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            dressing.Generate(WorldPlanner.Create(seed, settings), terrain);
            return dressing;
        }

        public static void AddPlaces(WorldTerrain terrain, int seed)
        {
            var plan = WorldPlanner.Create(seed, LoadSettings());
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                var target = plan.Layers[layer];
                for (var i = 0; i < target.Places.Count; i++)
                {
                    Place.Create(target.Settings.Places[i].Prefab, target.Places[i], terrain.GetLayerRoot(layer));
                }
            }
        }

        /// <summary>La que tiene que salir en la partida con esa semilla.</summary>
        public static int GetCheck(int seed)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var terrain = CreateTerrain(seed, scene);
                var interiors = Interior.CreateMaps(WorldPlanner.Create(seed, LoadSettings()));
                return WorldMap.ComputeCheck(LoadSettings(), terrain.Heights, AddDressing(terrain, seed), interiors);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static WorldSettings LoadSettings() => AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath);

        /// <summary>Con la niebla y la luz del juego, o sin niebla y de día.</summary>
        public static void SetWater(bool isUnderwater, bool isSecondLayer)
        {
            var ambient = !isUnderwater ? Color.gray
                : isSecondLayer ? new Color(0.38f, 0.58f, 0.42f) : new Color(0.38f, 0.58f, 0.53f);
            RenderSettings.fog = isUnderwater;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = isSecondLayer ? (Color)new Color32(0x0A, 0x4A, 0x40, 0xFF) : new Color(0.025f, 0.145f, 0.14f);
            RenderSettings.fogStartDistance = 0f;
            RenderSettings.fogEndDistance = isSecondLayer ? SecondVisibility : FirstVisibility;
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
