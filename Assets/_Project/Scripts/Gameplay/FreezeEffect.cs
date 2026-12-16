using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Congela al objetivo: no se mueve ni usa habilidades (incluido el dash) mientras dure.
    [CreateAssetMenu(menuName = "Game/Effects/Freeze")]
    public class FreezeEffect : AbilityEffect
    {
        [SerializeField] private float duration = 1.5f;

        public override void Apply(AbilityContext ctx, GameObject target)
        {
            var receiver = target.GetComponent<IExternalForceReceiver>();
            receiver?.Stun(duration);
        }
    }
}
