using UnityEngine;

namespace Game.Modes
{
    /// Números de escalado de dificultad. Ajustables sin tocar código.
    [CreateAssetMenu(menuName = "Game/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        [Header("Cantidad de enemigos")]
        [Tooltip("Enemigos base, pensado para 1 jugador")]
        public int baseEnemyCount = 3;
        [Tooltip("Enemigos extra por cada jugador además del primero")]
        public int extraEnemiesPerPlayer = 2;

        [Header("Stats de los enemigos (porcentaje extra por jugador extra)")]
        [Range(0f, 2f)] public float healthBonusPerExtraPlayer = 0.35f;
        [Range(0f, 2f)] public float damageBonusPerExtraPlayer = 0.20f;

        public int GetEnemyCount(int playerCount)
        {
            int extra = Mathf.Max(0, playerCount - 1);
            return baseEnemyCount + extra * extraEnemiesPerPlayer;
        }

        public float GetHealthMultiplier(int playerCount)
        {
            int extra = Mathf.Max(0, playerCount - 1);
            return 1f + extra * healthBonusPerExtraPlayer;
        }

        public float GetDamageMultiplier(int playerCount)
        {
            int extra = Mathf.Max(0, playerCount - 1);
            return 1f + extra * damageBonusPerExtraPlayer;
        }
    }
}