using UnityEngine;

namespace Game.Core
{
    /// Cualquier personaje que pueda ser empujado o inmovilizado desde afuera
    /// (vórtices, paredes repulsoras, knockback, dash, freeze).
    public interface IExternalForceReceiver
    {
        /// Mueve al personaje a esa velocidad durante 'duration', reemplazando su propio movimiento.
        /// Respeta paredes y obstáculos.
        void ApplyExternalForce(Vector3 velocity, float duration);

        /// Inmoviliza: no se mueve por su cuenta ni usa habilidades. Los empujes lo siguen afectando,
        /// y un empuje no corta el aturdimiento (son timers separados).
        void Stun(float duration);

        bool IsForced { get; }
        bool IsStunned { get; }
    }
}
