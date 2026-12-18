using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Gameplay;

namespace Game.Modes
{
    /// Oleada: genera enemigos escalados por cantidad de jugadores y avisa cuando mueren todos.
    public class EnemySpawner : RoomEncounter
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private DifficultyConfig difficulty;
        [SerializeField] private bool spawnOnStart = true;
        [Tooltip("Multiplica la cantidad de enemigos que da el DifficultyConfig (salas grandes = oleadas grandes).")]
        [SerializeField] private float waveSizeMultiplier = 1f;
        [Tooltip("Rango de detección mínimo de los enemigos que aparecen. 0 = el del prefab.")]
        [SerializeField] private float alertRange = 0f;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private bool hasSpawned;
        private bool notified;

        public event Action OnAllEnemiesDefeated;

        public int AliveCount
        {
            get
            {
                spawned.RemoveAll(e => e == null);
                return spawned.Count;
            }
        }

        public override bool HasStarted => hasSpawned;
        public override bool IsCleared => hasSpawned && AliveCount == 0;
        public override void Begin() => SpawnWave();

        /// Configuración desde código (LevelGenerator).
        public void Configure(GameObject prefab, Transform[] points, DifficultyConfig config, bool spawnAtStart,
                              float sizeMultiplier = 1f, float detectRange = 0f)
        {
            enemyPrefab = prefab;
            spawnPoints = points;
            difficulty = config;
            spawnOnStart = spawnAtStart;
            waveSizeMultiplier = sizeMultiplier;
            alertRange = detectRange;
        }

        private void Start()
        {
            if (spawnOnStart) SpawnWave();
        }

        private void Update()
        {
            if (!hasSpawned || notified) return;
            if (AliveCount == 0)
            {
                notified = true;
                OnAllEnemiesDefeated?.Invoke();
                NotifyCleared();
            }
        }

        [ContextMenu("Spawn Wave")]
        public void SpawnWave()
        {
            if (enemyPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning("EnemySpawner: falta el prefab o los puntos de spawn.", this);
                return;
            }

            spawned.Clear();
            hasSpawned = true;
            notified = false;

            int playerCount = DifficultyScaler.CountAlivePlayers();
            int baseCount = difficulty != null ? difficulty.GetEnemyCount(playerCount) : spawnPoints.Length;
            int enemyCount = Mathf.Max(1, Mathf.RoundToInt(baseCount * waveSizeMultiplier));

            for (int i = 0; i < enemyCount; i++)
            {
                Transform point = spawnPoints[i % spawnPoints.Length];
                spawned.Add(SpawnScaled(enemyPrefab, point.position, difficulty, playerCount, alertRange, this));
            }

            Debug.Log($"[EnemySpawner] Jugadores: {playerCount} -> {enemyCount} enemigos");
        }

        /// Crea un enemigo con vida y daño escalados por jugadores. Lo usan las oleadas y los nidos.
        public static GameObject SpawnScaled(GameObject prefab, Vector3 position, DifficultyConfig difficulty,
                                             int playerCount, float alertRange, object source)
        {
            var enemy = Instantiate(prefab, position, Quaternion.identity);
            float healthMult = difficulty != null ? difficulty.GetHealthMultiplier(playerCount) : 1f;
            float damageMult = difficulty != null ? difficulty.GetDamageMultiplier(playerCount) : 1f;
            ApplyScaling(enemy, healthMult, damageMult, source);

            if (alertRange > 0f && enemy.TryGetComponent(out EnemyNavAI ai)) ai.Alert(alertRange);

            // En red: el servidor lo publica y aparece en todos los clientes (ya escalado).
            var net = Unity.Netcode.NetworkManager.Singleton;
            if (net != null && net.IsListening && net.IsServer && enemy.TryGetComponent(out Unity.Netcode.NetworkObject netObject))
                netObject.Spawn(destroyWithScene: true);
            return enemy;
        }

        /// Suma los bonus de dificultad como modificadores y deja la vida llena.
        public static void ApplyScaling(GameObject target, float healthMult, float damageMult, object source)
        {
            if (!target.TryGetComponent(out StatBlock stats)) return;

            if (healthMult > 1f)
                stats.AddModifier(new StatModifier(StatType.MaxHealth, ModifierType.PercentAdd, healthMult - 1f, source));
            if (damageMult > 1f)
                stats.AddModifier(new StatModifier(StatType.AttackPower, ModifierType.PercentAdd, damageMult - 1f, source));

            if (target.TryGetComponent(out Health health)) health.Heal(health.Max);
        }
    }
}
