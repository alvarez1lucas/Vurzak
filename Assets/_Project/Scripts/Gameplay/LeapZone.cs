using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Gameplay
{
    /// Zona en el borde de un hueco: al entrar con intención de salto, lleva al jugador
    /// hasta el punto de aterrizaje emparejado, ignorando el vacío durante el trayecto.
    [RequireComponent(typeof(Collider))]
    public class LeapZone : MonoBehaviour
    {
        [SerializeField] private Transform landingPoint;
        [SerializeField] private float leapDuration = 0.4f;
        [SerializeField] private float arcHeight = 1.5f; // solo visual, no es física real
        [SerializeField] private Key leapButton = Key.Space; // mismo botón que el dash

        private const float InputBuffer = 0.1f; // OnTriggerStay corre en el paso de física, no cada frame
        private float leapRequestedUntil;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void Update()
        {
            var keyboard = Keyboard.current;
            bool pressed = (keyboard != null && keyboard[leapButton].wasPressedThisFrame)
                           || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (pressed) leapRequestedUntil = Time.time + InputBuffer;
        }

        private void OnTriggerStay(Collider other)
        {
            if (landingPoint == null) return;
            if (Time.time > leapRequestedUntil) return;

            var mover = other.GetComponentInParent<CharacterMover3D>();
            var leapState = other.GetComponentInParent<LeapState>();
            if (mover == null || leapState == null || leapState.IsLeaping) return;

            leapRequestedUntil = 0f;
            mover.ForceMove(Vector3.zero, leapDuration); // que el input no arrastre al jugador durante el salto
            mover.StartCoroutine(DoLeap(mover.transform, leapState));
        }

        private IEnumerator DoLeap(Transform target, LeapState leapState)
        {
            leapState.IsLeaping = true;
            Vector3 start = target.position;
            Vector3 end = landingPoint.position;
            float elapsed = 0f;

            while (elapsed < leapDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / leapDuration;
                Vector3 pos = Vector3.Lerp(start, end, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * arcHeight; // arco visual, solo estético
                target.position = pos;
                yield return null;
            }

            target.position = end;
            leapState.IsLeaping = false;
        }
    }
}