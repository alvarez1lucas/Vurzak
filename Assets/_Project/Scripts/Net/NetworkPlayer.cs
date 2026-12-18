using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using Game.Gameplay;
using Game.Modes;

namespace Game.Net
{
    /// Jugador en red. Modelo:
    /// - Cada jugador mueve su propio personaje (respuesta inmediata) y la posición se replica a los demás.
    /// - Las habilidades se muestran al instante en la máquina del dueño (dash, proyectil visual)
    ///   y el servidor resuelve los golpes y el daño.
    /// - La vida es del servidor (NetworkHealth). Empujes y congelamientos que decide el servidor
    ///   se le reenvían al dueño, que es quien mueve el cuerpo.
    /// Un solo jugador = host sin clientes: mismo camino, sin casos especiales.
    [RequireComponent(typeof(CharacterMover3D), typeof(AbilityController))]
    public class NetworkPlayer : NetworkBehaviour
    {
        [Tooltip("Distancia al punto de aparición para que los jugadores no aparezcan uno encima del otro.")]
        [SerializeField] private float spawnSpread = 2.5f;
        [Tooltip("Margen de enfriamiento que acepta el servidor (los pedidos llegan con variación de tiempo).")]
        [SerializeField] private float cooldownTolerance = 0.15f;
        [Tooltip("Distancia máxima aceptada entre la posición que informa el cliente y la que ve el servidor.")]
        [SerializeField] private float maxOriginDrift = 3f;

        private CharacterMover3D mover;
        private AbilityController abilities;
        private LocalPlayerController controller;
        private PlayerInputReader input;
        private PlayerRespawn respawn;
        private NetworkTransform netTransform;

        /// El personaje de esta máquina (null si todavía no apareció).
        public static NetworkPlayer Local { get; private set; }

        private void Awake()
        {
            mover = GetComponent<CharacterMover3D>();
            abilities = GetComponent<AbilityController>();
            TryGetComponent(out controller);
            TryGetComponent(out input);
            TryGetComponent(out respawn);
            TryGetComponent(out netTransform);
        }

        public override void OnNetworkSpawn()
        {
            name = $"Player_{OwnerClientId}";

            // Hasta que el nivel esté armado nadie mueve el cuerpo (queda kinematic, sin caer ni empujar).
            mover.SetAuthority(false);
            if (controller != null) controller.enabled = IsOwner;
            if (input != null) input.enabled = IsOwner;

            if (IsOwner)
            {
                Local = this;
                if (controller != null && !IsServer) controller.AbilityRouter = UseAbility;
                if (respawn != null) respawn.TeleportOverride = Teleport;
            }
            else if (IsServer)
            {
                mover.RemoteForce = (velocity, duration) => ForceRpc(velocity, duration);
                mover.RemoteStun = duration => StunRpc(duration);
            }

            GameBootstrap.WhenLevelReady(OnLevelReady);
        }

        public override void OnNetworkDespawn()
        {
            GameBootstrap.LevelReady -= OnLevelReady;
            if (Local == this) Local = null;
        }

        private void OnLevelReady(LevelGenerator level)
        {
            var spawn = level.PlayerSpawn;
            if (respawn != null && spawn != null) respawn.SetRespawnPoint(spawn);
            if (!IsOwner) return;

            mover.SetAuthority(true);
            if (spawn != null)
            {
                // Cada jugador en un punto distinto alrededor de la aparición (el host en el centro).
                Vector3 offset = Vector3.zero;
                if (OwnerClientId > 0)
                {
                    float angle = OwnerClientId * 72f * Mathf.Deg2Rad;
                    offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnSpread;
                }
                Teleport(new Vector3(spawn.position.x + offset.x, StandingHeight(spawn.position.y), spawn.position.z + offset.z));
            }

            var cam = TopDownCamera.Current;
            if (cam != null) cam.Target = transform;
        }

        /// Altura para apoyar la cápsula sobre el piso (la Y queda fija: CharacterMover3D la congela).
        private float StandingHeight(float floorY)
        {
            float halfHeight = 1f;
            if (TryGetComponent(out CapsuleCollider capsule))
                halfHeight = capsule.height * 0.5f * transform.localScale.y - capsule.center.y;
            return floorY + halfHeight + 0.02f;
        }

        private void Teleport(Vector3 position)
        {
            if (TryGetComponent(out Rigidbody body))
            {
                body.position = position;
                body.linearVelocity = Vector3.zero;
            }
            if (netTransform != null && netTransform.IsSpawned)
                netTransform.Teleport(position, transform.rotation, transform.localScale);
            else
                transform.position = position;
        }

        // ---------- Habilidades ----------

        /// Cliente dueño (no host): muestra ya lo propio y le pide al servidor que resuelva el resto.
        private bool UseAbility(int slot, Vector3 aim)
        {
            if (!abilities.TryUse(slot, aim, AbilityExecution.Predicted, transform.position)) return false;
            UseAbilityRpc((byte)slot, aim, transform.position);
            return true;
        }

        [Rpc(SendTo.Server)]
        private void UseAbilityRpc(byte slot, Vector3 aim, Vector3 origin, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return; // solo el dueño usa sus habilidades
            // No se confía a ciegas en la posición informada: si está muy lejos de la que ve el servidor, se usa esta.
            Vector3 serverPosition = transform.position;
            if ((origin - serverPosition).sqrMagnitude > maxOriginDrift * maxOriginDrift) origin = serverPosition;
            abilities.TryUse(slot, aim, AbilityExecution.ServerForRemote, origin, cooldownTolerance);
        }

        // ---------- Fuerzas que decide el servidor ----------

        [Rpc(SendTo.Owner)]
        private void ForceRpc(Vector3 velocity, float duration) => mover.ForceMove(velocity, duration);

        [Rpc(SendTo.Owner)]
        private void StunRpc(float duration) => mover.Stun(duration);
    }
}
