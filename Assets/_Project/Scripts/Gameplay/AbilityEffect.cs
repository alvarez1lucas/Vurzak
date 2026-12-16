using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    public struct AbilityContext
    {
        public GameObject Caster;
        public StatBlock Stats;
        public TeamMember Team;
        public Vector3 Origin;
        public Vector3 Direction;
    }

    public abstract class AbilityEffect : ScriptableObject
    {
        public abstract void Apply(AbilityContext ctx, GameObject target);
    }
}