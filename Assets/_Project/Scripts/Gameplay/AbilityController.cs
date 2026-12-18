using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Cómo se ejecuta una habilidad. Sin red (o en el host con su propio personaje) siempre es Full.
    public enum AbilityExecution
    {
        /// Todo: efectos propios, golpes y proyectiles con daño.
        Full,
        /// Cliente dueño del personaje, sin esperar al servidor: solo lo que mueve al personaje (dash)
        /// y el proyectil visual. El daño lo decide el servidor.
        Predicted,
        /// Servidor ejecutando la habilidad de un cliente: golpes, daño y efectos propios que no mueven
        /// (buffs). El movimiento ya lo hizo el cliente dueño.
        ServerForRemote,
        /// Solo el proyectil visual, para los demás jugadores que miran.
        Cosmetic,
    }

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

        /// Se usó una habilidad con autoridad (Full o ServerForRemote): slot, origen, dirección.
        /// La red lo usa para mostrar el proyectil a los demás jugadores.
        public event Action<int, Vector3, Vector3> Used;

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

        public bool TryUse(int slot, Vector3 aimDirection) =>
            TryUse(slot, aimDirection, AbilityExecution.Full, transform.position);

        /// origin: desde dónde sale (en red, la posición que vio el dueño al apretar).
        /// cooldownTolerance: margen para el servidor, porque los pedidos llegan con algo de variación de tiempo.
        public bool TryUse(int slot, Vector3 aimDirection, AbilityExecution mode, Vector3 origin,
                           float cooldownTolerance = 0f)
        {
            if (slot < 0 || slot >= abilities.Count) return false;
            var def = abilities[slot];
            if (def == null) return false;

            aimDirection.y = 0f;
            if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = transform.forward;
            aimDirection.Normalize();

            var ctx = new AbilityContext
            {
                Caster = gameObject,
                Stats = stats,
                Team = team,
                Origin = origin,
                Direction = aimDirection
            };

            if (mode == AbilityExecution.Cosmetic)
            {
                if (def.targeting == TargetingMode.Projectile) SpawnProjectile(def, ctx, cosmetic: true);
                return true;
            }

            if (health != null && health.IsDead) return false;
            if (forces != null && forces.IsStunned) return false;
            if (Time.time < nextReadyTime[slot] - cooldownTolerance) return false;
            nextReadyTime[slot] = Time.time + def.cooldown;

            foreach (var effect in def.selfEffects)
            {
                if (effect == null) continue;
                bool apply = mode == AbilityExecution.Full
                          || (mode == AbilityExecution.Predicted && effect.MovesCaster)
                          || (mode == AbilityExecution.ServerForRemote && !effect.MovesCaster);
                if (apply) effect.Apply(ctx, gameObject);
            }

            bool cosmetic = mode == AbilityExecution.Predicted;
            switch (def.targeting)
            {
                case TargetingMode.MeleeArc:
                    if (!cosmetic) DoMeleeArc(def, ctx);
                    break;
                case TargetingMode.Projectile:
                    SpawnProjectile(def, ctx, cosmetic);
                    break;
            }

            if (!cosmetic) Used?.Invoke(slot, origin, aimDirection);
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

        private void SpawnProjectile(AbilityDefinition def, AbilityContext ctx, bool cosmetic)
        {
            if (def.projectilePrefab == null) return;
            Vector3 spawnPos = ctx.Origin + ctx.Direction * 0.6f + Vector3.up * 0.5f;
            var proj = Instantiate(def.projectilePrefab, spawnPos, Quaternion.identity);
            proj.Init(def, ctx, cosmetic);
        }
    }
}
