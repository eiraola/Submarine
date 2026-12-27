using System.IO;
using Submarine.Loot;
using Submarine.Online;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Player
{
    /// <summary>Carga y descarga el muelle con la partida. En el anfitrión, crea el avatar de cada jugador.</summary>
    public sealed class SurfaceRoom : MonoBehaviour
    {
        const string SurfaceScene = "Surface";

        [SerializeField] NetworkManager networkManager;
        [SerializeField] ConnectionGate gate;
        [SerializeField] PlayerAvatar avatarPrefab;

        [Header("Para comprobar la partida guardada")]
        [SerializeField] LootSettings lootSettings;
        [SerializeField] VesselSettings vesselSettings;

        MatchController match;
        SaveFile save;

        /// <summary>La partida guardada en este equipo. Se crea al pedirla: el menú puede ir antes que Awake.</summary>
        public SaveFile Save
        {
            get => save ??= new SaveFile(Path.Combine(Application.persistentDataPath, SaveName));
            set => save = value;
        }

        /// <summary>Con qué empieza la partida que se cree. Null si es nueva.</summary>
        public SaveData ToContinue { get; set; }

        // El editor y la build comparten carpeta: probar en el editor no toca la partida real.
        static string SaveName => Application.isEditor ? "partida-editor.json" : "partida.json";

        /// <returns>Falso si no hay nada guardado o no se puede continuar con ello.</returns>
        public bool TryReadSave(out SaveData data) => Save.TryRead(out data) && data.IsValid(lootSettings, vesselSettings);

        void OnEnable()
        {
            networkManager.OnServerStarted += OnServerStarted;
            networkManager.OnConnectionEvent += OnConnectionEvent;
            networkManager.OnClientStopped += OnClientStopped;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (networkManager == null)
            {
                return;
            }

            networkManager.OnServerStarted -= OnServerStarted;
            networkManager.OnConnectionEvent -= OnConnectionEvent;
            networkManager.OnClientStopped -= OnClientStopped;
        }

        // Netcode crea otro SceneManager en cada partida: el modo se fija siempre.
        void OnServerStarted()
        {
            networkManager.SceneManager.SetClientSynchronizationMode(LoadSceneMode.Additive);
            var status = networkManager.SceneManager.LoadScene(SurfaceScene, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"No se pudo cargar {SurfaceScene}: {status}");
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SurfaceScene)
            {
                return;
            }

            // La partida terminó mientras cargaba.
            if (!networkManager.IsListening)
            {
                SceneManager.UnloadSceneAsync(scene);
                return;
            }

            if (networkManager.IsServer)
            {
                match = FindAnyObjectByType<MatchController>();

                // Antes que el avatar: el anfitrión aparece ya con su estado guardado.
                match.Load(Save, ToContinue);
                SpawnAvatar(networkManager.LocalClientId);
            }
        }

        // El aviso del propio anfitrión llega antes de cargar el muelle: su avatar se crea en OnSceneLoaded.
        void OnConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            if (manager.IsServer
                && data.EventType == ConnectionEvent.ClientConnected
                && data.ClientId != NetworkManager.ServerClientId)
            {
                SpawnAvatar(data.ClientId);
            }
        }

        void OnClientStopped(bool wasHost)
        {
            var surface = SceneManager.GetSceneByName(SurfaceScene);
            if (surface.isLoaded)
            {
                SceneManager.UnloadSceneAsync(surface);
            }
        }

        void SpawnAvatar(ulong clientId)
        {
            // Puede aparecer lejos de todos, donde se fue: necesita ya su suelo.
            match.Map.Terrain.ShowAllLayers();
            gate.TryGetPlayer(clientId, out var identity);
            var state = match.TakeStart(clientId, identity.Id);
            var avatar = Instantiate(avatarPrefab, state.Position, state.Rotation);
            avatar.Identity = identity;
            avatar.InitialState = state;
            avatar.NetworkObject.SpawnAsPlayerObject(clientId);
        }
    }
}
