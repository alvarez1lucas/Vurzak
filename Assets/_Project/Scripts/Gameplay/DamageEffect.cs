using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [CreateAssetMenu(menuName = "Game/Effects/Damage")]
    public class DamageEffect : AbilityEffect
    {
        [SerializeField] private float baseDamage = 5f;
        [SerializeField] private float attackPowerScaling = 1f;

        public override void Apply(AbilityContext ctx, GameObject target)
        {
            var health = target.GetComponent<Health>();
            if (health == null) return;
            float power = ctx.Stats != null ? ctx.Stats.Get(StatType.AttackPower) : 0f;
            health.TakeDamage(baseDamage + attackPowerScaling * power, ctx.Caster);
        }
    }
}