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

    /// Vida de cualquier cosa que se pueda dañar.
    ///
    /// En red, la vida la decide solo el servidor. En los clientes la vida es una copia "remota":
    /// TakeDamage/Heal/Revive no hacen nada y el estado llega por ApplyRemote* (lo llama NetworkHealth),
    /// que dispara los mismos eventos (Damaged, Died, Revived) para que los efectos visuales funcionen igual.
    [RequireComponent(typeof(StatBlock))]
    public class Health : MonoBehaviour
    {
        private StatBlock stats;
        private float remoteMax;

        public float Current { get; private set; }
        public float Max => IsRemote ? remoteMax : stats.Get(StatType.MaxHealth);
        public bool IsDead { get; private set; }
        /// true en los clientes: la vida es una copia de la del servidor.
        public bool IsRemote { get; private set; }

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;
        public event Action Revived;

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
            if (stat != StatType.MaxHealth || IsRemote) return;
            float max = Max;
            if (!IsDead && max > lastMax) Current += max - lastMax;
            Current = Mathf.Min(Current, max);
            lastMax = max;
        }

        public void TakeDamage(float amount, GameObject source = null)
        {
            if (IsRemote || IsDead || amount <= 0f) return;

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

        public void Revive(float amount)
        {
            if (IsRemote) return;
            IsDead = false;
            Current = Mathf.Clamp(amount, 0f, Max);
            Revived?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsRemote || IsDead || amount <= 0f) return;
            Current = Mathf.Min(Max, Current + amount);
        }

        // ---------- Copia remota (clientes en red) ----------

        /// Pasa a ser copia de la vida del servidor. Lo llama NetworkHealth al aparecer en un cliente.
        public void SetRemote(float current, float max, bool dead)
        {
            IsRemote = true;
            remoteMax = max;
            Current = current;
            IsDead = dead;
        }

        /// Estado nuevo llegado del servidor. Dispara Died / Revived si cambió.
        public void ApplyRemoteState(float current, float max, bool dead)
        {
            if (!IsRemote) return;
            remoteMax = max;
            Current = current;
            if (dead == IsDead) return;

            IsDead = dead;
            if (dead) Died?.Invoke(new DamageInfo(0f, null));
            else Revived?.Invoke();
        }

        /// Un golpe que el servidor ya aplicó: solo para efectos (destello, números de daño).
        public void ApplyRemoteHit(float amount)
        {
            if (IsRemote) Damaged?.Invoke(new DamageInfo(amount, null));
        }
    }
}
