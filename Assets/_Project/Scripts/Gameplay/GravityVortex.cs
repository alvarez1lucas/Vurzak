using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Succiona hacia su centro a todo lo que esté dentro del radio (jugadores y enemigos).
    public class GravityVortex : MonoBehaviour
    {
        [SerializeField] private float radius = 8f;
        [SerializeField] private float pullForce = 6f;
        [SerializeField] private float tickInterval = 0.1f;

        private float nextTick;

        private void Update()
        {
            if (Time.time < nextTick) return;
            nextTick = Time.time + tickInterval;

            var hits = Physics.OverlapSphere(transform.position, radius);
            foreach (var col in hits)
            {
                var receiver = col.GetComponentInParent<IExternalForceReceiver>();
                if (receiver == null) continue;

                Vector3 toCenter = transform.position - col.transform.position;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude < 0.1f) continue;

                receiver.ApplyExternalForce(toCenter.normalized * pullForce, tickInterval + 0.05f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0f, 1f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}