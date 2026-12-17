using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// Fuente única de stats. Items, talentos y buffs solo agregan modificadores.
    /// Valor final = (base + suma de flat) * (1 + suma de porcentajes)
    public class StatBlock : MonoBehaviour
    {
        [SerializeField] private List<BaseStat> baseStats = new List<BaseStat>();

        private readonly Dictionary<StatType, float> baseValues = new Dictionary<StatType, float>();
        private readonly List<StatModifier> modifiers = new List<StatModifier>();
        private bool initialized;

        public event Action<StatType> StatChanged;

        private void Reset()
        {
            baseStats = new List<BaseStat>
            {
                new BaseStat { type = StatType.MaxHealth,   value = 100f },
                new BaseStat { type = StatType.MoveSpeed,   value = 5f },
                new BaseStat { type = StatType.AttackPower, value = 10f },
                new BaseStat { type = StatType.Armor,       value = 0f },
            };
        }

        private void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            foreach (var b in baseStats) baseValues[b.type] = b.value;
        }

        public float Get(StatType stat)
        {
            EnsureInit();
            baseValues.TryGetValue(stat, out float baseValue);
            float flat = 0f, percent = 0f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                if (m.Stat != stat) continue;
                if (m.Type == ModifierType.Flat) flat += m.Value;
                else percent += m.Value;
            }
            return Mathf.Max(0f, (baseValue + flat) * (1f + percent));
        }

        public void SetBase(StatType stat, float value)
        {
            EnsureInit();
            baseValues[stat] = value;

            // También en la lista serializada, para que sobreviva si se configura en el editor (generadores).
            int index = baseStats.FindIndex(b => b.type == stat);
            var entry = new BaseStat { type = stat, value = value };
            if (index >= 0) baseStats[index] = entry;
            else baseStats.Add(entry);

            StatChanged?.Invoke(stat);
        }

        public void AddModifier(StatModifier modifier)
        {
            EnsureInit();
            modifiers.Add(modifier);
            StatChanged?.Invoke(modifier.Stat);
        }

        public void RemoveModifiersFromSource(object source)
        {
            EnsureInit();
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(modifiers[i].Source, source)) continue;
                var stat = modifiers[i].Stat;
                modifiers.RemoveAt(i);
                StatChanged?.Invoke(stat);
            }
        }
    }
}