using UnityEngine;
using Game.Core;


namespace Game.Gameplay
{
    [CreateAssetMenu(menuName = "Game/Effects/Dash")]
    public class DashEffect : AbilityEffect
    {
        [SerializeField] private float speed = 18f;
        [SerializeField] private float duration = 0.15f;

        public override bool MovesCaster => true;

        public override void Apply(AbilityContext ctx, GameObject target)
        {
            var receiver = target.GetComponent<IExternalForceReceiver>();
            receiver?.ApplyExternalForce(ctx.Direction * speed, duration);
        }
    }
}