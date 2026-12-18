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
        /// true si el efecto mueve a quien lanza la habilidad (dash, salto).
        /// En red esos efectos los aplica la máquina dueña del personaje (respuesta inmediata);
        /// el resto (daño, buffs) los aplica el servidor.
        public virtual bool MovesCaster => false;

        public abstract void Apply(AbilityContext ctx, GameObject target);
    }
}
