using UnityEngine;

namespace Game.Gameplay
{
    /// Zona de vacío: mata instantáneamente a quien la toca caminando,
    /// salvo que esté "saltando" (ver LeapZone), que la ignora mientras dura el leap.
    [RequireComponent(typeof(Collider))]
    public class PitVoid : MonoBehaviour
    {
        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var leap = other.GetComponentInParent<LeapState>();
            if (leap != null && leap.IsLeaping) return; // está cruzando por el aire, no cae

            var health = other.GetComponentInParent<Health>();
            if (health != null && !health.IsDead)
                health.TakeDamage(health.Max * 999f); // daño garantizado, ignora armadura por ser tan alto
        }
    }
}