using System;
using UnityEngine;
using UnityEngine.UI;
using Game.Core;

namespace Game.Modes
{
    public enum RoomState : byte { Idle = 0, Locked = 1, Cleared = 2 }

    /// Une uno o más encuentros (oleadas, nidos...) con una o más puertas.
    /// Cuando todos los encuentros de la sala están resueltos, abre las puertas.
    ///
    /// En red la sala la maneja el servidor; en los clientes es "remota": no reacciona al trigger
    /// y sus puertas siguen el estado que llega por red (LevelNetState).
    public class DungeonRoom : MonoBehaviour
    {
        [SerializeField] private RoomEncounter[] encounters;
        [SerializeField] private RoomDoor[] doors;
        [SerializeField] private Text statusText;
        [Tooltip("Las puertas arrancan abiertas. Al entrar un jugador al trigger de la sala, " +
                 "se cierran y se activan los encuentros. Los EnemySpawner deben tener Spawn On Start apagado.")]
        [SerializeField] private bool lockOnEnter = false;

        public event Action Cleared;
        /// Cambió el estado (servidor): la red lo usa para replicarlo.
        public event Action<DungeonRoom, RoomState> StateChanged;

        public bool IsCleared => State == RoomState.Cleared;
        public RoomState State { get; private set; }
        /// Posición en la lista de salas del nivel (igual en todas las máquinas: generación determinista).
        public int Index { get; set; } = -1;
        public bool IsRemote { get; private set; }

        private bool started;

        /// Configuración desde código (LevelGenerator).
        public void Configure(RoomEncounter[] roomEncounters, RoomDoor[] roomDoors, bool lockWhenEntered)
        {
            encounters = roomEncounters ?? Array.Empty<RoomEncounter>();
            doors = roomDoors;
            lockOnEnter = lockWhenEntered;
        }

        /// Copia de un cliente: sin lógica propia, solo refleja el estado del servidor.
        public void SetRemote() => IsRemote = true;

        private void Start()
        {
            started = true;
            ApplyDoors(immediate: true);

            if (!IsRemote)
                foreach (var encounter in encounters)
                    if (encounter != null) encounter.Cleared += CheckCleared;

            if (statusText != null) statusText.gameObject.SetActive(false);
        }

        /// Estado llegado por red (clientes). Antes de Start solo se guarda; Start lo aplica sin animación.
        public void ApplyRemoteState(RoomState state)
        {
            if (!IsRemote || state == State) return;
            State = state;
            if (started) ApplyDoors(immediate: false);
            if (state == RoomState.Cleared) Cleared?.Invoke();
        }

        private void ApplyDoors(bool immediate)
        {
            // Idle con lockOnEnter = puertas abiertas esperando; Locked = cerradas; Cleared = abiertas.
            bool open = State == RoomState.Cleared || (State == RoomState.Idle && lockOnEnter);
            foreach (var door in doors)
            {
                if (door == null) continue;
                if (immediate) door.SetOpenImmediate(open);
                else if (open) door.Open();
                else door.Close();
            }
        }

        private void SetState(RoomState state)
        {
            State = state;
            ApplyDoors(immediate: false);
            StateChanged?.Invoke(this, state);
        }

        private void CheckCleared()
        {
            if (IsCleared || IsRemote) return;

            foreach (var encounter in encounters)
            {
                if (encounter == null) continue; // destruido (ej. nido ya resuelto)
                if (lockOnEnter && !encounter.HasStarted) continue; // mal configurado: no traba la sala
                if (!encounter.IsCleared) return; // falta otro encuentro de la sala
            }

            SetState(RoomState.Cleared);

            if (statusText != null)
            {
                statusText.gameObject.SetActive(true);
                statusText.text = "Sala despejada";
            }

            Cleared?.Invoke();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsRemote || !lockOnEnter || State != RoomState.Idle) return;
            var member = other.GetComponentInParent<TeamMember>();
            if (member == null || member.Team != TeamId.Players) return;

            bool anyStarted = false;
            foreach (var encounter in encounters)
            {
                if (encounter == null) continue;
                encounter.Begin();
                anyStarted |= encounter.HasStarted;
            }

            if (!anyStarted) { CheckCleared(); return; }
            SetState(RoomState.Locked);
        }
    }
}
