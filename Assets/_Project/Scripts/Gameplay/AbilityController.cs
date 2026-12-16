using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [RequireComponent(typeof(StatBlock), typeof(TeamMember))]
    public class AbilityController : MonoBehaviour
    {
        [SerializeField] private List<AbilityDefinition> abilities = new List<AbilityDefinition>();

        private static readonly HashSet<GameObject> hitBuffer = new HashSet<GameObject>();

        private float[] nextReadyTime;
        private StatBlock stats;
        private TeamMember team;
        private Health health;
        private IExternalForceReceiver forces; // opcional: si está aturdido no puede usar habilidades

        public int SlotCount => abilities.Count;

        private void Awake()
        {
            stats = GetComponent<StatBlock>();
            team = GetComponent<TeamMember>();
            TryGetComponent(out health);
            forces = GetComponent<IExternalForceReceiver>();
            nextReadyTime = new float[abilities.Count];
        }

        public float CooldownRemaining(int slot)
        {
            if (slot < 0 || slot >= nextReadyTime.Length) return 0f;
            return Mathf.Max(0f, nextReadyTime[slot] - Time.time);
        }

        public bool TryUse(int slot, Vector3 aimDirection)
        {
            if (slot < 0 || slot >= abilities.Count) return false;
            if (health != null && health.IsDead) return false;
            if (forces != null && forces.IsStunned) return false;

            var def = abilities[slot];
            if (def == null || Time.time < nextReadyTime[slot]) return false;

            aimDirection.y = 0f;
            if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = transform.forward;
            aimDirection.Normalize();
            nextReadyTime[slot] = Time.time + def.cooldown;

            var ctx = new AbilityContext
            {
                Caster = gameObject,
                Stats = stats,
                Team = team,
                Origin = transform.position,
                Direction = aimDirection
            };

            foreach (var effect in def.selfEffects)
                if (effect != null) effect.Apply(ctx, gameObject);

            switch (def.targeting)
            {
                case TargetingMode.MeleeArc: DoMeleeArc(def, ctx); break;
                case TargetingMode.Projectile: SpawnProjectile(def, ctx); break;
            }
            return true;
        }

        private void DoMeleeArc(AbilityDefinition def, AbilityContext ctx)
        {
            hitBuffer.Clear();
            var hits = Physics.OverlapSphere(ctx.Origin, def.range);
            foreach (var col in hits)
            {
                GameObject target;
                var other = col.GetComponentInParent<TeamMember>();
                if (other != null)
                {
                    if (!TeamMember.AreHostile(team, other)) continue;
                    target = other.gameObject;
                }
                else
                {
                    // Sin equipo pero con vida = objeto rompible: cualquiera le puede pegar.
                    var destructible = col.GetComponentInParent<Health>();
                    if (destructible == null) continue;
                    target = destructible.gameObject;
                }
                if (!hitBuffer.Add(target)) continue;

                Vector3 to = target.transform.position - ctx.Origin;
                to.y = 0f;
                if (Vector3.Angle(ctx.Direction, to) > def.arcAngle * 0.5f) continue;

                def.ApplyHitEffects(ctx, target);
            }
        }

        private void SpawnProjectile(AbilityDefinition def, AbilityContext ctx)
        {
            if (def.projectilePrefab == null) return;
            Vector3 spawnPos = ctx.Origin + ctx.Direction * 0.6f + Vector3.up * 0.5f;
            var proj = Instantiate(def.projectilePrefab, spawnPos, Quaternion.identity);
            proj.Init(def, ctx);
        }
    }
}