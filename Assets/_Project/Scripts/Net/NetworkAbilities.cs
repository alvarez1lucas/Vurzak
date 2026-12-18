using Unity.Netcode;
using UnityEngine;
using Game.Gameplay;

namespace Game.Net
{
    /// Muestra en los clientes las habilidades que se ejecutaron en el servidor (proyectiles visuales).
    /// El daño ya lo resolvió el servidor; acá solo va lo que se ve.
    /// El dueño de un jugador no lo recibe: él ya lo mostró al apretar (predicción).
    [RequireComponent(typeof(AbilityController))]
    public class NetworkAbilities : NetworkBehaviour
    {
        private AbilityController abilities;

        private void Awake() => abilities = GetComponent<AbilityController>();

        public override void OnNetworkSpawn()
        {
            if (IsServer) abilities.Used += OnServerUsed;
        }

        public override void OnNetworkDespawn() => abilities.Used -= OnServerUsed;

        private void OnServerUsed(int slot, Vector3 origin, Vector3 direction) =>
            CosmeticRpc((byte)slot, origin, direction);

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void CosmeticRpc(byte slot, Vector3 origin, Vector3 direction)
        {
            if (IsOwner) return; // el dueño ya lo mostró al apretar
            abilities.TryUse(slot, direction, AbilityExecution.Cosmetic, origin);
        }
    }
}
