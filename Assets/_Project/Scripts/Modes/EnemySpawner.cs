using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Gameplay;

namespace Game.Modes
{
    /// Genera enemigos escalados por cantidad de jugadores y avisa cuando mueren todos.
    public class EnemySpawner : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private DifficultyConfig difficulty;
        [SerializeField] private bool spawnOnStart = true;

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

        public bool HasSpawned => hasSpawned;
        public bool IsCleared => hasSpawned && AliveCount == 0;

        /// Configuración desde código (LevelGenerator).
        public void Configure(GameObject prefab, Transform[] points, DifficultyConfig config, bool spawnAtStart)
        {
            enemyPrefab = prefab;
            spawnPoints = points;
            difficulty = config;
            spawnOnStart = spawnAtStart;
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
            int enemyCount = difficulty != null ? difficulty.GetEnemyCount(playerCount) : spawnPoints.Length;
            float healthMult = difficulty != null ? difficulty.GetHealthMultiplier(playerCount) : 1f;
            float damageMult = difficulty != null ? difficulty.GetDamageMultiplier(playerCount) : 1f;

            for (int i = 0; i < enemyCount; i++)
            {
                Transform point = spawnPoints[i % spawnPoints.Length];
                var enemy = Instantiate(enemyPrefab, point.position, Quaternion.identity);
                ApplyScaling(enemy, healthMult, damageMult);
                spawned.Add(enemy);
            }

            Debug.Log($"[EnemySpawner] Jugadores: {playerCount} -> {enemyCount} enemigos " +
                      $"(x{healthMult:F2} vida, x{damageMult:F2} daño)");
        }

        private void ApplyScaling(GameObject enemy, float healthMult, float damageMult)
        {
            if (!enemy.TryGetComponent(out StatBlock stats)) return;

            if (healthMult > 1f)
            {
                stats.AddModifier(new StatModifier(
                    StatType.MaxHealth, ModifierType.PercentAdd, healthMult - 1f, this));
            }
            if (damageMult > 1f)
            {
                stats.AddModifier(new StatModifier(
                    StatType.AttackPower, ModifierType.PercentAdd, damageMult - 1f, this));
            }

            if (enemy.TryGetComponent(out Health health))
            {
                health.Heal(health.Max);
            }
        }
    }
}