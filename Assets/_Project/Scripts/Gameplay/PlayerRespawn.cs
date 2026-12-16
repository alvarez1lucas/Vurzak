using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Health), typeof(Rigidbody))]
    public class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private Transform respawnPoint;
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private Text statusText;

        private Health health;
        private Rigidbody body;
        private Collider col;
        private LocalPlayerController controller;
        private Renderer rend;
        private Color originalColor;
        private float respawnAt;

        private void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<Rigidbody>();
            col = GetComponent<Collider>();
            controller = GetComponent<LocalPlayerController>();
            rend = GetComponentInChildren<Renderer>();
            if (rend != null) originalColor = rend.material.color;

            health.Died += OnDied;
        }

        /// Lo usa LevelGenerator para que el jugador reaparezca en la sala inicial del nivel generado.
        public void SetRespawnPoint(Transform point) => respawnPoint = point;

        private void OnDied(DamageInfo info)
        {
            respawnAt = Time.time + respawnDelay;

            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            if (col != null) col.enabled = false;
            if (controller != null) controller.enabled = false;
            if (rend != null)
            {
                Color c = originalColor; c.a = 0.3f;
                rend.material.color = c;
            }
            if (statusText != null) statusText.gameObject.SetActive(true);

            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            while (Time.time < respawnAt)
            {
                if (statusText != null)
                {
                    float remaining = Mathf.Max(0f, respawnAt - Time.time);
                    statusText.text = $"Has muerto\nReapareciendo en {remaining:F1}s";
                }
                yield return null;
            }
            Respawn();
        }

        private void Respawn()
        {
            // Solo X/Z: la altura del jugador es fija (FreezePositionY) y el punto puede estar a ras del piso.
            if (respawnPoint != null)
                transform.position = new Vector3(respawnPoint.position.x, transform.position.y, respawnPoint.position.z);
            health.Revive(health.Max);

            body.isKinematic = false;
            if (col != null) col.enabled = true;
            if (controller != null) controller.enabled = true;
            if (rend != null) rend.material.color = originalColor;
            if (statusText != null) statusText.gameObject.SetActive(false);
        }
    }
}