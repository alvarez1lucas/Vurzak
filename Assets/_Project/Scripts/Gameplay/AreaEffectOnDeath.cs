using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Al morir, aplica una lista de efectos a todo lo que esté dentro de un radio.
    /// Sirve para el pilar de hielo que congela, o cualquier otra explosión al destruirse.
    [RequireComponent(typeof(Health))]
    public class AreaEffectOnDeath : MonoBehaviour
    {
        [SerializeField] private float radius = 4f;
        [SerializeField] private List<AbilityEffect> effects = new List<AbilityEffect>();
        [SerializeField] private GameObject vfxPrefab;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
        }

        private void OnDied(DamageInfo info)
        {
            if (vfxPrefab != null) Instantiate(vfxPrefab, transform.position, Quaternion.identity);
            if (health.IsRemote) return; // en red los efectos los aplica el servidor; acá solo el visual

            var ctx = new AbilityContext { Caster = gameObject, Origin = transform.position, Direction = Vector3.forward };
            var hits = Physics.OverlapSphere(transform.position, radius);
            var alreadyHit = new HashSet<GameObject> { gameObject };

            foreach (var col in hits)
            {
                var target = col.GetComponentInParent<TeamMember>();
                if (target == null || !alreadyHit.Add(target.gameObject)) continue;
                foreach (var effect in effects)
                    if (effect != null) effect.Apply(ctx, target.gameObject);
            }
        }
    }
}