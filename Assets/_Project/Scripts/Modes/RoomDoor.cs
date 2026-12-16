using System.Collections;
using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    /// <summary>
    /// Puerta que bloquea el paso y se desliza al abrirse.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RoomDoor : MonoBehaviour
    {
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 3f, 0f);
        [SerializeField] private float moveDuration = 0.6f;

        private Collider col;
        private Vector3 closedPosition;
        private Vector3 openPosition;
        private Coroutine moveRoutine;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            col = GetComponent<Collider>();
            closedPosition = transform.position;
            openPosition = closedPosition + openOffset;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            col.enabled = false;
            Restart(openPosition);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            col.enabled = true;
            Restart(closedPosition);
        }

        /// Abre o cierra sin animación (estado inicial de la sala).
        public void SetOpenImmediate(bool open)
        {
            if (moveRoutine != null) StopCoroutine(moveRoutine);
            moveRoutine = null;
            IsOpen = open;
            col.enabled = !open;
            transform.position = open ? openPosition : closedPosition;
        }

        private void Restart(Vector3 target)
        {
            if (moveRoutine != null) StopCoroutine(moveRoutine);
            moveRoutine = StartCoroutine(MoveTo(target));
        }

        private IEnumerator MoveTo(Vector3 target)
        {
            Vector3 start = transform.position;
            float elapsed = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(start, target, elapsed / moveDuration);
                yield return null;
            }
            transform.position = target;
        }

        private void OnTriggerEnter(Collider other)
        {
            // Aquí puedes agregar lógica si lo requieres
        }
    }
}