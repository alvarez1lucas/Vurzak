using System;
using UnityEngine;
using UnityEngine.UI;
using Game.Core;

namespace Game.Modes
{
    /// Une uno o más spawners con una o más puertas.
    /// Cuando todos los spawners de la sala quedan vacíos, abre las puertas.
    public class DungeonRoom : MonoBehaviour
    {
        [SerializeField] private EnemySpawner[] spawners;
        [SerializeField] private RoomDoor[] doors;
        [SerializeField] private Text statusText;
        [Tooltip("Las puertas arrancan abiertas. Al entrar un jugador al trigger de la sala, " +
                 "se cierran y aparecen los enemigos. Los spawners deben tener Spawn On Start apagado.")]
        [SerializeField] private bool lockOnEnter = false;

        public event Action Cleared;
        public bool IsCleared { get; private set; }

        private bool activated;

        /// Configuración desde código (LevelGenerator).
        public void Configure(EnemySpawner[] roomSpawners, RoomDoor[] roomDoors, bool lockWhenEntered)
        {
            spawners = roomSpawners;
            doors = roomDoors;
            lockOnEnter = lockWhenEntered;
        }

        private void Start()
        {
            foreach (var door in doors)
            {
                if (door == null) continue;
                if (lockOnEnter) door.SetOpenImmediate(true);
                else door.Close();
            }

            foreach (var spawner in spawners)
                if (spawner != null) spawner.OnAllEnemiesDefeated += CheckCleared;

            if (statusText != null) statusText.gameObject.SetActive(false);
        }

        private void CheckCleared()
        {
            if (IsCleared) return;

            foreach (var spawner in spawners)
            {
                if (spawner == null) continue;
                if (lockOnEnter && !spawner.HasSpawned) continue; // spawner mal configurado: no traba la sala
                if (!spawner.IsCleared) return; // falta otro spawner de la sala
            }

            IsCleared = true;

            foreach (var door in doors)
                if (door != null) door.Open();

            if (statusText != null)
            {
                statusText.gameObject.SetActive(true);
                statusText.text = "Sala despejada";
            }

            Cleared?.Invoke();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!lockOnEnter || activated || IsCleared) return;
            var member = other.GetComponentInParent<TeamMember>();
            if (member == null || member.Team != TeamId.Players) return;

            activated = true;
            bool anySpawned = false;
            foreach (var spawner in spawners)
            {
                if (spawner == null) continue;
                spawner.SpawnWave();
                anySpawned |= spawner.HasSpawned;
            }

            if (!anySpawned) { CheckCleared(); return; }

            foreach (var door in doors)
                if (door != null) door.Close();
        }
    }
}