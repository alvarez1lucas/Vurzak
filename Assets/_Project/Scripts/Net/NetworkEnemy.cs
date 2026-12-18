using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Game.Gameplay;

namespace Game.Net
{
    /// Enemigo en red: la IA, el pathfinding y los empujes corren solo en el servidor.
    /// En los clientes el enemigo es una copia que sigue la posición replicada (NetworkTransform).
    public class NetworkEnemy : NetworkBehaviour
    {
        public override void OnNetworkSpawn()
        {
            if (IsServer) return;
            if (TryGetComponent(out EnemyNavAI ai)) ai.enabled = false;
            if (TryGetComponent(out EnemyExternalForce forces)) forces.enabled = false;
            if (TryGetComponent(out NavMeshAgent agent)) agent.enabled = false;
        }
    }
}
