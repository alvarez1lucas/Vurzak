using System;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly GameObject Source;
        public DamageInfo(float amount, GameObject source) { Amount = amount; Source = source; }
    }

    [RequireComponent(typeof(StatBlock))]
    public class Health : MonoBehaviour
    {
        private StatBlock stats;

        public float Current { get; private set; }
        public float Max => stats.Get(StatType.MaxHealth);
        public bool IsDead { get; private set; }

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        private float lastMax;

        private void Awake()
        {
            stats = GetComponent<StatBlock>();
            Current = Max;
            lastMax = Max;
            stats.StatChanged += OnStatChanged;
        }

        private void OnDestroy()
        {
            if (stats != null) stats.StatChanged -= OnStatChanged;
        }

        // Si sube la vida máxima (item, buff), la actual sube lo mismo. Si baja, se recorta.
        private void OnStatChanged(StatType stat)
        {
            if (stat != StatType.MaxHealth) return;
            float max = Max;
            if (!IsDead && max > lastMax) Current += max - lastMax;
            Current = Mathf.Min(Current, max);
            lastMax = max;
        }

        public void TakeDamage(float amount, GameObject source = null)
        {
            if (IsDead || amount <= 0f) return;

            float armor = stats.Get(StatType.Armor);
            float final = Mathf.Max(1f, amount * 100f / (100f + armor));
            Current = Mathf.Max(0f, Current - final);

            var info = new DamageInfo(final, source);
            Damaged?.Invoke(info);

            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke(info);
            }
        }

        public event Action Revived;

        public void Revive(float amount)
        {
            IsDead = false;
            Current = Mathf.Clamp(amount, 0f, Max);
            Revived?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(Max, Current + amount);
        }
    }
}