using Submarine.Online;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Player
{
    /// <summary>Carga y descarga el muelle con la partida. En el anfitrión, crea el avatar de cada jugador.</summary>
    public sealed class SurfaceRoom : MonoBehaviour
    {
        const string SurfaceScene = "Surface";
        const string SpawnPointsObject = "SpawnPoints";
        const float SpawnClearance = 1f;

        [SerializeField] NetworkManager networkManager;
        [SerializeField] ConnectionGate gate;
        [SerializeField] PlayerAvatar avatarPrefab;

        Transform spawnPoints;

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
                spawnPoints = GameObject.Find(SpawnPointsObject).transform;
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
            var point = ChooseSpawnPoint(clientId);
            var avatar = Instantiate(avatarPrefab, point.position, point.rotation);
            gate.TryGetName(clientId, out var playerName);
            avatar.InitialName = playerName;
            avatar.NetworkObject.SpawnAsPlayerObject(clientId);
        }

        Transform ChooseSpawnPoint(ulong clientId)
        {
            foreach (Transform point in spawnPoints)
            {
                if (!IsOccupied(point.position))
                {
                    return point;
                }
            }

            return spawnPoints.GetChild((int)(clientId % (ulong)spawnPoints.childCount));
        }

        bool IsOccupied(Vector3 position)
        {
            foreach (var client in networkManager.ConnectedClientsList)
            {
                if (client.PlayerObject != null
                    && Vector3.Distance(client.PlayerObject.transform.position, position) < SpawnClearance)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
