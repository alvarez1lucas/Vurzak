using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Game.Net
{
    /// Arma la red por código (sin configurar nada en el Inspector) y decide si esta máquina es host o cliente.
    ///
    /// Cómo se elige:
    /// - Línea de comandos: "-host" o "-client [ip]" (para builds).
    /// - Multiplayer Play Mode: el editor principal es host y los jugadores virtuales se unen solos.
    /// - Si no, host (jugar solo = host sin nadie más; mismo código que online).
    ///
    /// Modelo: host autoritativo (el host es servidor y jugador). Más adelante el mismo código sirve con
    /// Unity Relay (jugar por internet sin abrir puertos) o con un servidor dedicado que decida el loot.
    public class NetSession : MonoBehaviour
    {
        public enum Mode { Host, Client }

        public const string LevelStateResource = "Net/LevelNetState";
        public const string NestResource = "Net/Nest";

        private NetworkManager manager;
        private UnityTransport transport;
        private string status = "";
        private Mode mode;
        private string address;

        public NetworkManager Manager => manager;

        /// Decide el modo según la línea de comandos y Multiplayer Play Mode.
        public static Mode ResolveMode(string defaultAddress, out string joinAddress)
        {
            joinAddress = defaultAddress;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-host") return Mode.Host;
                if (args[i] == "-client")
                {
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) joinAddress = args[i + 1];
                    return Mode.Client;
                }
                // Multiplayer Play Mode lanza los jugadores virtuales con "-name Player2", "Player3"...
                if (args[i] == "-name" && i + 1 < args.Length && args[i + 1].StartsWith("Player") && args[i + 1] != "Player1")
                    return Mode.Client;
            }
            return Mode.Host;
        }

        /// Crea el NetworkManager y registra los prefabs de red. Hay que llamarlo antes de StartHost/StartClient.
        public void Create(GameObject playerPrefab, IEnumerable<GameObject> networkPrefabs)
        {
            var go = new GameObject("NetworkManager");
            transport = go.AddComponent<UnityTransport>();
            manager = go.AddComponent<NetworkManager>();
            if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig();

            var config = manager.NetworkConfig;
            config.NetworkTransport = transport;
            config.PlayerPrefab = playerPrefab;
            // La escena la carga cada máquina por su cuenta y el nivel se genera desde la semilla:
            // no hace falta (y molestaría) que Netcode sincronice escenas.
            config.EnableSceneManagement = false;
            config.ConnectionApproval = false;

            var registered = new HashSet<GameObject> { playerPrefab }; // el del jugador se registra solo
            foreach (var prefab in networkPrefabs)
            {
                if (prefab == null || !registered.Add(prefab)) continue;
                if (prefab.GetComponent<NetworkObject>() == null)
                {
                    Debug.LogError($"[Red] '{prefab.name}' no tiene NetworkObject. Usá el menú Vurzak > Configurar red.", prefab);
                    continue;
                }
                manager.AddNetworkPrefab(prefab);
            }

            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        public bool StartHost(ushort port)
        {
            mode = Mode.Host;
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0"); // escucha en todas las interfaces (LAN)
            bool ok = manager.StartHost();
            status = ok ? $"Host en el puerto {port}" : "No se pudo iniciar el host (¿puerto ocupado?)";
            if (!ok) Debug.LogError($"[Red] {status}");
            return ok;
        }

        public bool StartClient(string joinAddress, ushort port)
        {
            mode = Mode.Client;
            address = joinAddress;
            transport.SetConnectionData(joinAddress, port);
            bool ok = manager.StartClient();
            status = ok ? $"Conectando a {joinAddress}:{port}..." : "No se pudo iniciar el cliente";
            if (!ok) Debug.LogError($"[Red] {status}");
            return ok;
        }

        /// Servidor: publica el estado del nivel (semilla) para que los clientes generen el mismo mapa.
        public LevelNetState SpawnLevelState(int seed)
        {
            var prefab = Resources.Load<GameObject>(LevelStateResource);
            if (prefab == null)
            {
                Debug.LogError($"[Red] Falta Resources/{LevelStateResource}. Usá el menú Vurzak > Configurar red.");
                return null;
            }
            var instance = Instantiate(prefab);
            instance.name = "LevelNetState";
            var state = instance.GetComponent<LevelNetState>();
            state.SetSeed(seed);
            instance.GetComponent<NetworkObject>().Spawn();
            return state;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (mode == Mode.Client && clientId == manager.LocalClientId) status = $"Conectado a {address}";
            Debug.Log($"[Red] Jugador {clientId} conectado. Jugadores: {PlayerCount}");
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (mode == Mode.Client && (clientId == manager.LocalClientId || clientId == NetworkManager.ServerClientId))
                status = "Desconectado del host";
            Debug.Log($"[Red] Jugador {clientId} desconectado.");
        }

        private int PlayerCount => manager != null && manager.IsServer ? manager.ConnectedClientsIds.Count : 0;

        private void OnGUI()
        {
            if (manager == null) return;
            string text = mode == Mode.Host && manager.IsServer
                ? $"{status} · jugadores: {PlayerCount}"
                : status;
            GUI.Label(new Rect(10, 10, 600, 22), text);
        }

        private void OnDestroy()
        {
            if (manager == null) return;
            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            if (manager.IsListening) manager.Shutdown();
            Destroy(manager.gameObject);
        }
    }
}
