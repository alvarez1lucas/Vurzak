using System;
using UnityEngine;

namespace Game.Modes
{
    /// Algo que pasa dentro de una sala y la mantiene trabada hasta resolverse:
    /// una oleada de enemigos (EnemySpawner), nidos a romper (MonsterNest) y, a futuro, trampas o jefes.
    /// DungeonRoom solo conoce esta base: agregar un tipo de encuentro nuevo no toca la sala.
    public abstract class RoomEncounter : MonoBehaviour
    {
        public event Action Cleared;

        /// Ya se activó (al entrar el jugador, o al arrancar si es independiente de una sala).
        public abstract bool HasStarted { get; }
        /// Se activó y ya está resuelto.
        public abstract bool IsCleared { get; }
        public abstract void Begin();

        protected void NotifyCleared() => Cleared?.Invoke();
    }
}
