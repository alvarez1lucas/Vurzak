using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Al tocar este muro, rebota al objetivo hacia un punto (el centro de la sala) a gran velocidad.
    [RequireComponent(typeof(Collider))]
    public class MagneticRepulsorWall : MonoBehaviour
    {
        [SerializeField] private Transform bounceTarget;
        [SerializeField] private float bounceForce = 20f;
        [SerializeField] private float bounceDuration = 0.25f;
        [SerializeField] private float cooldownPerTarget = 0.5f;

        private readonly Dictionary<GameObject, float> nextBounce = new Dictionary<GameObject, float>();

        private void OnTriggerEnter(Collider other)
        {
            var receiver = other.GetComponentInParent<IExternalForceReceiver>();
            if (receiver == null) return;

            GameObject key = other.transform.root.gameObject;
            if (nextBounce.TryGetValue(key, out float next) && Time.time < next) return;
            nextBounce[key] = Time.time + cooldownPerTarget;

            Vector3 target = bounceTarget != null ? bounceTarget.position : transform.position;
            Vector3 dir = target - other.transform.position;
            dir.y = 0f;
            dir.Normalize();

            receiver.ApplyExternalForce(dir * bounceForce, bounceDuration);
        }
    }
}