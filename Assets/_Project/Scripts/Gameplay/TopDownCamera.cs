using UnityEngine;

namespace Game.Gameplay
{
    /// Cámara cenital que sigue a un objetivo con suavizado y ángulo fijo.
    /// Shake() sirve para la sensación de impacto (golpes, explosiones).
    public class TopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0f, 10f, -10f);
        [SerializeField] private float pitch = 45f;
        [Tooltip("Segundos aproximados que tarda en alcanzar al objetivo. 0 = sin suavizado.")]
        [SerializeField] private float smoothTime = 0.15f;

        private Vector3 basePosition; // posición sin sacudida
        private Vector3 velocity;
        private float shakeAmplitude;
        private float shakeDuration;
        private float shakeTimeLeft;

        public static TopDownCamera Current { get; private set; }

        public Transform Target
        {
            get => target;
            set { target = value; SnapToTarget(); }
        }

        private void OnEnable() => Current = this;
        private void OnDisable() { if (Current == this) Current = null; }

        public void Configure(Vector3 cameraOffset, float cameraPitch, float smoothing)
        {
            offset = cameraOffset;
            pitch = cameraPitch;
            smoothTime = smoothing;
            SnapToTarget();
        }

        /// Sacude la cámara. Si ya hay una sacudida más fuerte en curso, se respeta esa.
        public void Shake(float amplitude, float duration)
        {
            if (duration <= 0f || amplitude < CurrentShakeStrength()) return;
            shakeAmplitude = amplitude;
            shakeDuration = duration;
            shakeTimeLeft = duration;
        }

        private float CurrentShakeStrength() =>
            shakeTimeLeft > 0f ? shakeAmplitude * (shakeTimeLeft / shakeDuration) : 0f;

        private void SnapToTarget()
        {
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            basePosition = target != null ? target.position + offset : transform.position;
            transform.position = basePosition;
            velocity = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 desired = target.position + offset;
            basePosition = smoothTime > 0f
                ? Vector3.SmoothDamp(basePosition, desired, ref velocity, smoothTime)
                : desired;

            Vector3 shake = Vector3.zero;
            float strength = CurrentShakeStrength();
            if (strength > 0f)
            {
                shakeTimeLeft -= Time.deltaTime;
                Vector2 r = Random.insideUnitCircle * strength;
                shake = transform.right * r.x + transform.up * r.y;
            }

            transform.position = basePosition + shake;
        }
    }
}
