using Unity.Netcode;
using UnityEngine;
using Game.Gameplay;

namespace Game.Net
{
    /// Replica la vida (Health) del servidor a los clientes.
    /// Servidor: copia actual / máxima / muerto a variables de red y avisa cada golpe (para el destello).
    /// Cliente: deja su Health como copia remota y le aplica lo que llega.
    [RequireComponent(typeof(Health))]
    public class NetworkHealth : NetworkBehaviour
    {
        private readonly NetworkVariable<float> current = new NetworkVariable<float>();
        private readonly NetworkVariable<float> max = new NetworkVariable<float>();
        private readonly NetworkVariable<bool> dead = new NetworkVariable<bool>();

        private Health health;

        private void Awake() => health = GetComponent<Health>();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Push();
                health.Damaged += OnServerDamaged;
                return;
            }

            health.SetRemote(current.Value, max.Value, dead.Value);
            current.OnValueChanged += OnRemoteChanged;
            max.OnValueChanged += OnRemoteChanged;
            dead.OnValueChanged += OnRemoteDeadChanged;
        }

        public override void OnNetworkDespawn()
        {
            health.Damaged -= OnServerDamaged;
            current.OnValueChanged -= OnRemoteChanged;
            max.OnValueChanged -= OnRemoteChanged;
            dead.OnValueChanged -= OnRemoteDeadChanged;
        }

        // Las variables de red solo se envían si cambian, así que copiar todo cada frame es barato
        // y cubre curaciones, items y escalado por dificultad sin eventos extra.
        private void LateUpdate()
        {
            if (IsSpawned && IsServer) Push();
        }

        private void Push()
        {
            current.Value = health.Current;
            max.Value = health.Max;
            dead.Value = health.IsDead;
        }

        private void OnServerDamaged(DamageInfo info)
        {
            Push();
            HitRpc(info.Amount);
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void HitRpc(float amount) => health.ApplyRemoteHit(amount);

        private void OnRemoteChanged(float previous, float value) =>
            health.ApplyRemoteState(current.Value, max.Value, dead.Value);

        private void OnRemoteDeadChanged(bool previous, bool value) =>
            health.ApplyRemoteState(current.Value, max.Value, value);
    }
}
