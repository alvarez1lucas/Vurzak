using System;
using Unity.Netcode;
using UnityEngine;
using Game.Modes;

namespace Game.Net
{
    /// Estado compartido del nivel. Por red viaja casi nada:
    /// - La semilla: cada máquina genera el mismo mapa localmente (generación determinista).
    /// - El estado de cada sala (esperando / trabada / limpia): las puertas de los clientes lo siguen.
    /// Enemigos y nidos son objetos de red propios; la geometría nunca viaja.
    /// Los clientes que entran tarde reciben todo al conectarse.
    public class LevelNetState : NetworkBehaviour
    {
        private readonly NetworkVariable<int> seed = new NetworkVariable<int>();
        private NetworkList<byte> rooms;

        private LevelGenerator level;

        public static LevelNetState Current { get; private set; }
        /// Apareció el estado del nivel (en los clientes: ya se conoce la semilla).
        public static event Action<LevelNetState> Spawned;

        public int Seed => seed.Value;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() // "Reload Domain" está apagado: los estáticos sobreviven entre Plays
        {
            Current = null;
            Spawned = null;
        }

        private void Awake() => rooms = new NetworkList<byte>();

        /// Servidor, antes de Spawn: semilla del nivel ya generado.
        public void SetSeed(int value) => seed.Value = value;

        public override void OnNetworkSpawn()
        {
            Current = this;
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
            if (rooms != null) rooms.OnListChanged -= OnRoomsChanged;
            if (level == null) return;
            foreach (var room in level.DungeonRooms)
                if (room != null) room.StateChanged -= OnServerRoomChanged;
        }

        /// Conecta las salas del nivel ya generado. Servidor: publica sus cambios. Cliente: los aplica.
        public void Bind(LevelGenerator generatedLevel)
        {
            level = generatedLevel;
            var list = level.DungeonRooms;

            if (IsServer)
            {
                rooms.Clear();
                foreach (var room in list)
                {
                    rooms.Add((byte)room.State);
                    room.StateChanged += OnServerRoomChanged;
                }
                return;
            }

            foreach (var room in list) room.SetRemote();
            for (int i = 0; i < rooms.Count && i < list.Count; i++)
                list[i].ApplyRemoteState((RoomState)rooms[i]); // entró tarde: salas ya trabadas o limpias
            rooms.OnListChanged += OnRoomsChanged;

            if (rooms.Count != 0 && rooms.Count != list.Count)
                Debug.LogError($"[Red] El nivel del cliente tiene {list.Count} salas y el del servidor {rooms.Count}: " +
                               "la generación no es igual en las dos máquinas.");
        }

        private void OnServerRoomChanged(DungeonRoom room, RoomState state)
        {
            if (room.Index >= 0 && room.Index < rooms.Count) rooms[room.Index] = (byte)state;
        }

        private void OnRoomsChanged(NetworkListEvent<byte> change)
        {
            if (level == null) return;
            var list = level.DungeonRooms;
            if (change.Type == NetworkListEvent<byte>.EventType.Full)
            {
                for (int i = 0; i < rooms.Count && i < list.Count; i++) list[i].ApplyRemoteState((RoomState)rooms[i]);
                return;
            }
            if (change.Type == NetworkListEvent<byte>.EventType.Value || change.Type == NetworkListEvent<byte>.EventType.Add)
            {
                if (change.Index >= 0 && change.Index < list.Count)
                    list[change.Index].ApplyRemoteState((RoomState)change.Value);
            }
        }
    }
}
