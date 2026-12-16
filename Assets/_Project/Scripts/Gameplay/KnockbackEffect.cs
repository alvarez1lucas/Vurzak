using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [CreateAssetMenu(menuName = "Game/Effects/Knockback")]
    public class KnockbackEffect : AbilityEffect
    {
        [SerializeField] private float force = 8f;
        [SerializeField] private float duration = 0.12f;

        public override void Apply(AbilityContext ctx, GameObject target)
        {
            var receiver = target.GetComponent<IExternalForceReceiver>();
            if (receiver == null) return;
            Vector3 dir = target.transform.position - ctx.Origin;
            dir.y = 0f;
            dir.Normalize();
            receiver.ApplyExternalForce(dir * force, duration);
        }

        
    }
}   