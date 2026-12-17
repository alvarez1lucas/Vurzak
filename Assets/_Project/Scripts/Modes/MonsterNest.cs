using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Game.Core;
using Game.Gameplay;

namespace Game.Modes
{
    /// Nido de monstruos (estilo Gauntlet): una vez activado, larga enemigos cada cierto tiempo
    /// hasta que lo rompen. Se considera resuelto cuando está roto y no quedan vivos los enemigos que soltó.
    /// Tiene equipo Monsters: los jugadores le pegan con cualquier habilidad y los enemigos lo ignoran.
    [RequireComponent(typeof(Health))]
    public class MonsterNest : RoomEncounter
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private DifficultyConfig difficulty;
        [SerializeField] private float spawnInterval = 3f;
        [Tooltip("Enemigos vivos máximos de este nido con 1 jugador (suma extraEnemiesPerPlayer por jugador extra).")]
        [SerializeField] private int maxAlive = 4;
        [Tooltip("Enemigos que suelta de golpe al activarse.")]
        [SerializeField] private int burstOnBegin = 2;
        [SerializeField] private float spawnRadius = 2.5f;
        [SerializeField] private float alertRange = 0f;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private Health health;
        private NavMeshObstacle obstacle;
        private bool started;
        private bool broken;
        private bool notified;
        private float nextSpawn;
        private int playerCount = 1;

        public override bool HasStarted => started;
        public override bool IsCleared => started && broken && AliveCount == 0;

        private int AliveCount
        {
            get
            {
                spawned.RemoveAll(e => e == null);
                return spawned.Count;
            }
        }

        /// Configuración desde código (LevelGenerator).
        public void Configure(GameObject prefab, DifficultyConfig config, float interval, int alive, float detectRange)
        {
            enemyPrefab = prefab;
            difficulty = config;
            spawnInterval = interval;
            maxAlive = alive;
            alertRange = detectRange;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            TryGetComponent(out obstacle);
            health.Died += OnBroken;
        }

        public override void Begin()
        {
            if (started || enemyPrefab == null) return;
            started = true;
            if (broken) return; // lo rompieron antes de entrar (ej. un proyectil desde el pasillo)

            playerCount = DifficultyScaler.CountAlivePlayers();
            float healthMult = difficulty != null ? difficulty.GetHealthMultiplier(playerCount) : 1f;
            EnemySpawner.ApplyScaling(gameObject, healthMult, 1f, this);

            for (int i = 0; i < burstOnBegin; i++) TrySpawn();
            nextSpawn = Time.time + spawnInterval;
        }

        private int MaxAliveScaled =>
            maxAlive + Mathf.Max(0, playerCount - 1) * (difficulty != null ? difficulty.extraEnemiesPerPlayer : 1);

        private void Update()
        {
            if (!started) return;

            if (!broken && Time.time >= nextSpawn)
            {
                nextSpawn = Time.time + spawnInterval;
                if (AliveCount < MaxAliveScaled) TrySpawn();
            }

            if (broken && !notified && AliveCount == 0)
            {
                notified = true;
                NotifyCleared();
                Destroy(gameObject);
            }
        }

        private void TrySpawn()
        {
            Vector2 offset = Random.insideUnitCircle.normalized * spawnRadius;
            Vector3 candidate = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (!NavMesh.SamplePosition(candidate, out var hit, spawnRadius, NavMesh.AllAreas)) return;

            spawned.Add(EnemySpawner.SpawnScaled(enemyPrefab, hit.position, difficulty, playerCount, alertRange, this));
        }

        // Roto: deja de soltar enemigos y desaparece, pero el componente sigue vivo
        // hasta que mueran los que ya soltó (para que la sala sepa cuándo está limpia).
        private void OnBroken(DamageInfo info)
        {
            broken = true;
            if (obstacle != null) obstacle.enabled = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var canvas in GetComponentsInChildren<Canvas>()) canvas.enabled = false;
        }
    }
}
