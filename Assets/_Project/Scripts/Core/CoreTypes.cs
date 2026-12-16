namespace Game.Core
{
    public enum StatType { MaxHealth, MoveSpeed, AttackPower, Armor }
    public enum ModifierType { Flat, PercentAdd }

    // Neutral nunca es hostil con nadie (NPCs, objetos rompibles).
    // Para PvP: TeamA contra TeamB, sin tocar el combate.
    public enum TeamId { Neutral, Players, Monsters, TeamA, TeamB }

    [System.Serializable]
    public struct BaseStat
    {
        public StatType type;
        public float value;
    }

    public readonly struct StatModifier
    {
        public readonly StatType Stat;
        public readonly ModifierType Type;
        public readonly float Value;
        public readonly object Source; // quién lo puso (item, talento, buff)

        public StatModifier(StatType stat, ModifierType type, float value, object source)
        {
            Stat = stat; Type = type; Value = value; Source = source;
        }
    }
    
}