using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Rigidbody), typeof(StatBlock))]
    
    public class CharacterMover3D : MonoBehaviour, IExternalForceReceiver
    {
        [SerializeField] private float rotationSpeed = 720f; // grados por segundo

        private Rigidbody body;
        private StatBlock stats;
        private Vector3 moveInput;
        private Vector3 forcedVelocity;
        private float forcedUntil;
        private float stunnedUntil;

        public bool IsForced => Time.time < forcedUntil;
        public bool IsStunned => Time.time < stunnedUntil;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            stats = GetComponent<StatBlock>();

            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezePositionY
                              | RigidbodyConstraints.FreezeRotationX
                              | RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        public void SetMoveInput(Vector3 input)
        {
            input.y = 0f;
            moveInput = Vector3.ClampMagnitude(input, 1f);
        }

        public void ForceMove(Vector3 velocity, float duration)
        {
            velocity.y = 0f;
            forcedVelocity = velocity;
            forcedUntil = Time.time + duration;
        }
        public void ApplyExternalForce(Vector3 velocity, float duration) => ForceMove(velocity, duration);

        // Si ya estaba aturdido por más tiempo, se respeta el más largo.
        public void Stun(float duration) => stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);

        /// Gira el modelo para mirar hacia una dirección (se llama desde el controller con la dirección de apuntado).
        public void FaceDirection(Vector3 direction)
        {
            if (IsStunned) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotationSpeed * Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (body.isKinematic) return; // muerto / respawneando: Unity no admite velocidad en kinematic
            Vector3 velocity = IsForced ? forcedVelocity
                             : IsStunned ? Vector3.zero
                             : moveInput * stats.Get(StatType.MoveSpeed);
            body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.z);

            if (!IsForced && !IsStunned && moveInput.sqrMagnitude > 0.01f)
                FaceDirection(moveInput);
        }
    }
}