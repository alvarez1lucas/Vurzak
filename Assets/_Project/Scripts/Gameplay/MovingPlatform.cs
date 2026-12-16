using UnityEngine;

namespace Game.Gameplay
{
    /// Plataforma que viaja entre waypoints en loop, llevando consigo
    /// a quien esté parado encima (lo emparenta temporalmente).
    public class MovingPlatform : MonoBehaviour
    {
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float speed = 2f;
        [SerializeField] private float waitAtPoint = 0.5f;

        private int targetIndex;
        private float waitTimer;

        private void Update()
        {
            if (waypoints == null || waypoints.Length < 2) return;

            if (waitTimer > 0f)
            {
                waitTimer -= Time.deltaTime;
                return;
            }

            Transform target = waypoints[targetIndex];
            transform.position = Vector3.MoveTowards(transform.position, target.position, speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, target.position) < 0.05f)
            {
                targetIndex = (targetIndex + 1) % waypoints.Length;
                waitTimer = waitAtPoint;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.attachedRigidbody != null)
                other.attachedRigidbody.transform.SetParent(transform, true);
        }

        private void OnTriggerExit(Collider other)
        {
            var body = other.attachedRigidbody;
            if (body != null && body.transform.parent == transform)
                body.transform.SetParent(null, true);
        }
    }
}