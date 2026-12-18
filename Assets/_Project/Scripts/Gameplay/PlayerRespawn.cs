using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gameplay
{
    /// Muerte y reaparición del jugador.
    ///
    /// En red: quien decide revivir es el servidor (dueño de la vida). Todas las máquinas muestran
    /// la muerte (transparencia, sin colisión), y la que mueve al personaje lo lleva al punto de respawn.
    [RequireComponent(typeof(Health), typeof(Rigidbody))]
    public class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private Transform respawnPoint;
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private Text statusText;

        private Health health;
        private Rigidbody body;
        private Collider col;
        private CharacterMover3D mover;
        private LocalPlayerController controller;
        private Renderer rend;
        private Color originalColor;
        private float respawnAt;
        private bool controllerWasEnabled;

        /// En red: cómo mover al personaje sin que los demás lo vean deslizarse (lo asigna NetworkPlayer).
        public Action<Vector3> TeleportOverride;

        private void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<Rigidbody>();
            col = GetComponent<Collider>();
            mover = GetComponent<CharacterMover3D>();
            controller = GetComponent<LocalPlayerController>();
            rend = GetComponentInChildren<Renderer>();
            if (rend != null) originalColor = rend.material.color;

            health.Died += OnDied;
            health.Revived += OnRevived;
        }

        /// Lo usa LevelGenerator / NetworkPlayer para reaparecer en la sala inicial del nivel generado.
        public void SetRespawnPoint(Transform point) => respawnPoint = point;

        private bool HasMovementAuthority => mover == null || mover.HasAuthority;

        private void OnDied(DamageInfo info)
        {
            respawnAt = Time.time + respawnDelay;

            if (HasMovementAuthority)
            {
                body.linearVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            if (col != null) col.enabled = false;
            controllerWasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            if (rend != null)
            {
                Color c = originalColor; c.a = 0.3f;
                rend.material.color = c;
            }
            if (statusText != null) statusText.gameObject.SetActive(true);

            StopAllCoroutines();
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
            // Solo la máquina que manda sobre la vida revive; en los clientes llega por red (OnRevived).
            if (!health.IsRemote) health.Revive(health.Max);
        }

        private void OnRevived()
        {
            if (HasMovementAuthority)
            {
                // Solo X/Z: la altura del jugador es fija (FreezePositionY) y el punto puede estar a ras del piso.
                if (respawnPoint != null)
                {
                    var target = new Vector3(respawnPoint.position.x, transform.position.y, respawnPoint.position.z);
                    if (TeleportOverride != null) TeleportOverride(target);
                    else transform.position = target;
                }
                body.isKinematic = false;
            }

            if (col != null) col.enabled = true;
            if (controller != null && controllerWasEnabled) controller.enabled = true;
            if (rend != null) rend.material.color = originalColor;
            if (statusText != null) statusText.gameObject.SetActive(false);
        }
    }
}
