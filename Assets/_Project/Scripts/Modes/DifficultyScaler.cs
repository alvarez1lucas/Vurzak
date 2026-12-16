using Game.Core;

namespace Game.Modes
{
    /// Cuenta jugadores vivos. Hoy da 1 (single player);
    /// con red va a contar a todos los conectados sin cambiar esta clase.
    public static class DifficultyScaler
    {
        public static int CountAlivePlayers()
        {
            int count = 0;
            foreach (var member in TeamMember.All)
            {
                if (member.Team != TeamId.Players) continue;
                if (member.TryGetComponent(out Game.Gameplay.Health h) && h.IsDead) continue;
                count++;
            }
            return count > 0 ? count : 1; // nunca 0, para no generar dificultad negativa
        }
    }
}