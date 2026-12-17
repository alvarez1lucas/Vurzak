using Unity.AI.Navigation;
using UnityEngine;
using Game.Gameplay;

namespace Game.Modes
{
    /// Punto de entrada de la escena de juego: al dar Play arma todo por código
    /// (luz, nivel, NavMesh, jugador y cámara). La escena solo contiene este objeto;
    /// la crea el menú "Vurzak > Crear escena de juego".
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

        public GameObject Player { get; private set; }
        public LevelGenerator Level { get; private set; }

        private void Awake()
        {
            if (level == null || playerPrefab == null)
            {
                Debug.LogError("GameBootstrap: falta asignar el nivel o el prefab del jugador. " +
                               "Usá el menú Vurzak > Crear escena de juego.", this);
                return;
            }

            CreateLight();
            Level = CreateLevel();
            if (Level == null) return;

            Player = SpawnPlayer(Level.PlayerSpawn);
            CreateCamera(Player.transform);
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

        private LevelGenerator CreateLevel()
        {
            var go = new GameObject("Level");
            var generator = go.AddComponent<LevelGenerator>(); // agrega el NavMeshSurface por RequireComponent
            int seed = seedOverride != 0 ? seedOverride : level.seed;
            if (!generator.Generate(level, seed)) return null;

            go.GetComponent<NavMeshSurface>().BuildNavMesh();
            return generator;
        }

        private GameObject SpawnPlayer(Transform spawn)
        {
            // Apoya la cápsula sobre el piso (la altura queda fija: CharacterMover3D congela Y).
            float halfHeight = 1f;
            if (playerPrefab.TryGetComponent(out CapsuleCollider capsule))
                halfHeight = capsule.height * 0.5f * playerPrefab.transform.localScale.y - capsule.center.y;

            Vector3 position = spawn.position + Vector3.up * (halfHeight + 0.02f);
            var player = Instantiate(playerPrefab, position, Quaternion.identity);
            player.name = "Player";

            if (player.TryGetComponent(out PlayerRespawn respawn)) respawn.SetRespawnPoint(spawn);
            return player;
        }

        private void CreateCamera(Transform target)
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
            follow.Target = target;
            follow.Configure(cameraOffset, cameraPitch, cameraSmoothTime);
        }
    }
}
