using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public class Projectile : MonoBehaviour
    {
        private AbilityDefinition definition;
        private AbilityContext context;
        private Rigidbody body;
        private Vector3 velocity;
        private bool hasHit;
        private bool cosmetic; // en red: copia visual, el daño lo hace el proyectil del servidor

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;

            if (!TryGetComponent(out Collider col))
                col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
        }

        public void Init(AbilityDefinition def, AbilityContext ctx, bool visualOnly = false)
        {
            definition = def;
            context = ctx;
            cosmetic = visualOnly;

            Vector3 dir = ctx.Direction;
            dir.y = 0f;
            transform.rotation = Quaternion.LookRotation(dir);
            // Un Rigidbody kinematic ignora linearVelocity: se mueve a mano en FixedUpdate.
            velocity = dir.normalized * def.projectileSpeed;

            Destroy(gameObject, def.projectileLifetime);
        }

        private void FixedUpdate()
        {
            if (!hasHit) body.MovePosition(body.position + velocity * Time.fixedDeltaTime);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasHit || definition == null || other.isTrigger) return;

            var target = other.GetComponentInParent<TeamMember>();
            if (target != null)
            {
                if (target.gameObject == context.Caster ||
                    !TeamMember.AreHostile(context.Team, target)) return;

                hasHit = true;
                if (!cosmetic) definition.ApplyHitEffects(context, target.gameObject);
            }
            else
            {
                hasHit = true; // chocó con una pared, obstáculo u objeto rompible (sin equipo)
                var destructible = other.GetComponentInParent<Health>();
                if (destructible != null && !cosmetic) definition.ApplyHitEffects(context, destructible.gameObject);
            }
            Destroy(gameObject);
        }
    }
}