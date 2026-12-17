using System;
using UnityEngine;
using UnityEngine.UI;
using Game.Core;

namespace Game.Modes
{
    /// Une uno o más encuentros (oleadas, nidos...) con una o más puertas.
    /// Cuando todos los encuentros de la sala están resueltos, abre las puertas.
    public class DungeonRoom : MonoBehaviour
    {
        [SerializeField] private RoomEncounter[] encounters;
        [SerializeField] private RoomDoor[] doors;
        [SerializeField] private Text statusText;
        [Tooltip("Las puertas arrancan abiertas. Al entrar un jugador al trigger de la sala, " +
                 "se cierran y se activan los encuentros. Los EnemySpawner deben tener Spawn On Start apagado.")]
        [SerializeField] private bool lockOnEnter = false;

        public event Action Cleared;
        public bool IsCleared { get; private set; }

        private bool activated;

        /// Configuración desde código (LevelGenerator).
        public void Configure(RoomEncounter[] roomEncounters, RoomDoor[] roomDoors, bool lockWhenEntered)
        {
            encounters = roomEncounters;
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

            foreach (var encounter in encounters)
                if (encounter != null) encounter.Cleared += CheckCleared;

            if (statusText != null) statusText.gameObject.SetActive(false);
        }

        private void CheckCleared()
        {
            if (IsCleared) return;

            foreach (var encounter in encounters)
            {
                if (encounter == null) continue; // destruido (ej. nido ya resuelto)
                if (lockOnEnter && !encounter.HasStarted) continue; // mal configurado: no traba la sala
                if (!encounter.IsCleared) return; // falta otro encuentro de la sala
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
            bool anyStarted = false;
            foreach (var encounter in encounters)
            {
                if (encounter == null) continue;
                encounter.Begin();
                anyStarted |= encounter.HasStarted;
            }

            if (!anyStarted) { CheckCleared(); return; }

            foreach (var door in doors)
                if (door != null) door.Close();
        }
    }
}
