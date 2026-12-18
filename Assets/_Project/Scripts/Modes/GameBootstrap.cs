using System;
using Unity.AI.Navigation;
using UnityEngine;
using Game.Gameplay;
using Game.Net;

namespace Game.Modes
{
    /// Punto de entrada de la escena de juego: al dar Play arma todo por código
    /// (luz, cámara, red, nivel y NavMesh). La escena solo contiene este objeto;
    /// la crea el menú "Vurzak > Crear escena de juego".
    ///
    /// Siempre corre en red, también jugando solo (host sin clientes): un único camino de código.
    /// - Host: genera el nivel con autoridad (enemigos, nidos, salas) y publica la semilla.
    /// - Cliente: espera la semilla y genera la misma geometría; lo dinámico llega por red.
    /// Los jugadores los crea Netcode (uno por conexión) y cada uno se ubica al estar listo el nivel.
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private LevelDefinition level;
        [SerializeField] private GameObject playerPrefab;
        [Tooltip("Distinto de 0 reemplaza la semilla del nivel (para probar otros mapas).")]
        [SerializeField] private int seedOverride;

        [Header("Cámara")]
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 10f, -10f);
        [SerializeField] private float cameraPitch = 45f;
        [SerializeField] private float cameraSmoothTime = 0.15f;

        [Header("Red")]
        [Tooltip("A dónde se conecta un cliente si no se indica otra cosa (\"-client <ip>\").")]
        [SerializeField] private string joinAddress = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        private NetSession session;

        public LevelGenerator Level { get; private set; }

        /// Nivel ya generado en esta máquina (null mientras tanto).
        public static LevelGenerator CurrentLevel { get; private set; }
        public static event Action<LevelGenerator> LevelReady;

        /// Ejecuta la acción cuando el nivel esté listo (ya mismo si ya lo está).
        public static void WhenLevelReady(Action<LevelGenerator> action)
        {
            if (CurrentLevel != null) action(CurrentLevel);
            else LevelReady += action;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() // "Reload Domain" está apagado: los estáticos sobreviven entre Plays
        {
            CurrentLevel = null;
            LevelReady = null;
        }

        // Start y no Awake: Netcode registra sus mensajes de red justo después de los Awake de la escena
        // (RuntimeInitializeOnLoad "AfterSceneLoad"); iniciar el host antes falla con "Allowed Count: 0".
        private void Start()
        {
            if (level == null || playerPrefab == null)
            {
                Debug.LogError("GameBootstrap: falta asignar el nivel o el prefab del jugador. " +
                               "Usá el menú Vurzak > Crear escena de juego.", this);
                return;
            }

            CreateLight();
            CreateCamera();

            session = gameObject.AddComponent<NetSession>();
            session.Create(playerPrefab, new[]
            {
                level.enemyPrefab,
                Resources.Load<GameObject>(NetSession.LevelStateResource),
                Resources.Load<GameObject>(NetSession.NestResource),
            });

            var mode = NetSession.ResolveMode(joinAddress, out string address);
            if (mode == NetSession.Mode.Host) StartAsHost();
            else StartAsClient(address);
        }

        private void StartAsHost()
        {
            if (!session.StartHost(port)) return;

            int seed = seedOverride != 0 ? seedOverride : level.seed;
            if (!BuildLevel(seed, authority: true)) return;

            var state = session.SpawnLevelState(Level.LastSeed);
            if (state != null) state.Bind(Level);
            NotifyLevelReady();
        }

        private void StartAsClient(string address)
        {
            LevelNetState.Spawned += OnLevelStateSpawned;
            session.StartClient(address, port);
        }

        private void OnLevelStateSpawned(LevelNetState state)
        {
            LevelNetState.Spawned -= OnLevelStateSpawned;
            if (Level != null) return;
            if (!BuildLevel(state.Seed, authority: false)) return;
            state.Bind(Level);
            NotifyLevelReady();
        }

        private void OnDestroy() => LevelNetState.Spawned -= OnLevelStateSpawned;

        private bool BuildLevel(int seed, bool authority)
        {
            var go = new GameObject("Level");
            var generator = go.AddComponent<LevelGenerator>(); // agrega el NavMeshSurface por RequireComponent
            if (!generator.Generate(level, seed, authority)) return false;

            go.GetComponent<NavMeshSurface>().BuildNavMesh();
            Level = generator;
            return true;
        }

        private void NotifyLevelReady()
        {
            CurrentLevel = Level;
            var handlers = LevelReady;
            LevelReady = null; // cada interesado se ejecuta una vez
            handlers?.Invoke(Level);
        }

        private static void CreateLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var go = new GameObject("Sun");
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
        }

        /// La cámara arranca sin objetivo: la toma el jugador propio cuando aparece (NetworkPlayer).
        private void CreateCamera()
        {
            var main = Camera.main;
            GameObject go = main != null ? main.gameObject : new GameObject("Main Camera");
            if (main == null)
            {
                go.tag = "MainCamera";
                go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            if (!go.TryGetComponent(out TopDownCamera follow)) follow = go.AddComponent<TopDownCamera>();
            follow.Configure(cameraOffset, cameraPitch, cameraSmoothTime);
        }
    }
}
