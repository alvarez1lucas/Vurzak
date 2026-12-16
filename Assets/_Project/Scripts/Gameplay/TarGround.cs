using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Reduce la velocidad de movimiento de quien esté parado encima. No afecta habilidades.
    [RequireComponent(typeof(Collider))]
    public class TarGround : MonoBehaviour
    {
        [Range(0f, 0.95f)] [SerializeField] private float slowPercent = 0.7f;

        // Collider dentro -> su StatBlock. Un personaje con varios colliders se ralentiza una sola vez.
        private readonly Dictionary<Collider, StatBlock> inside = new Dictionary<Collider, StatBlock>();
        private readonly List<Collider> stale = new List<Collider>();

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var stats = other.GetComponentInParent<StatBlock>();
            if (stats == null || inside.ContainsKey(other)) return;

            if (!inside.ContainsValue(stats))
                stats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierType.PercentAdd, -slowPercent, this));
            inside[other] = stats;
        }

        private void OnTriggerExit(Collider other) => Release(other);

        // Desactivar un collider (muerte, respawn) no dispara OnTriggerExit: se limpia a mano.
        private void FixedUpdate()
        {
            if (inside.Count == 0) return;
            stale.Clear();
            foreach (var pair in inside)
                if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy)
                    stale.Add(pair.Key);
            foreach (var col in stale) Release(col);
        }

        private void OnDisable()
        {
            foreach (var stats in inside.Values)
                if (stats != null) stats.RemoveModifiersFromSource(this);
            inside.Clear();
        }

        private void Release(Collider col)
        {
            if (!inside.TryGetValue(col, out var stats)) return;
            inside.Remove(col);
            if (stats != null && !inside.ContainsValue(stats))
                stats.RemoveModifiersFromSource(this);
        }
    }
}
