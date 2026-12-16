using UnityEngine;

namespace Game.Gameplay
{
    /// Empuja en una dirección constante a quien esté parado encima (cinta transportadora).
    [RequireComponent(typeof(Collider))]
    public class ConveyorZone : MonoBehaviour
    {
        [SerializeField] private Vector3 pushDirection = Vector3.forward; // en espacio local
        [SerializeField] private float pushSpeed = 4f;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerStay(Collider other)
        {
            if (!other.TryGetComponent(out Rigidbody body)) return;
            Vector3 worldDir = transform.TransformDirection(pushDirection.normalized);
            body.MovePosition(body.position + worldDir * pushSpeed * Time.deltaTime);
        }
    }
}