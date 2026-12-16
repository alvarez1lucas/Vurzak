using System.Collections;
using UnityEngine;

namespace Game.Gameplay
{
    /// Sube/baja una cuchilla en sincronía con un TimedPulse del mismo objeto.
    /// Combinar con HazardDamageZone en el collider de la cuchilla para el daño.
    [RequireComponent(typeof(TimedPulse))]
    public class GuillotineBlade : MonoBehaviour
    {
        [SerializeField] private Transform blade;
        [SerializeField] private float raisedHeight = 3f;
        [SerializeField] private float moveDuration = 0.12f; // caída rápida y seca

        private Vector3 loweredPos;
        private Vector3 raisedPos;

        private void Awake()
        {
            loweredPos = blade.localPosition;
            raisedPos = loweredPos + Vector3.up * raisedHeight;
            blade.localPosition = raisedPos;
            GetComponent<TimedPulse>().StateChanged += OnStateChanged;
        }

        private void OnStateChanged(bool isOn) // true = "On" del TimedPulse = cuchilla abajo, golpeando
        {
            StopAllCoroutines();
            StartCoroutine(MoveTo(isOn ? loweredPos : raisedPos));
        }

        private IEnumerator MoveTo(Vector3 target)
        {
            Vector3 start = blade.localPosition;
            float elapsed = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                blade.localPosition = Vector3.Lerp(start, target, elapsed / moveDuration);
                yield return null;
            }
            blade.localPosition = target;
        }
    }
}