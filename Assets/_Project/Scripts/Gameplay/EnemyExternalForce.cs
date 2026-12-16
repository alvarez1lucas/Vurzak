using UnityEngine;
using UnityEngine.AI;
using Game.Core;

namespace Game.Gameplay
{
    /// Permite empujar o congelar a un enemigo con NavMeshAgent.
    /// El agente sigue prendido: el empuje se aplica con agent.Move (no sale del NavMesh)
    /// y además se frena contra paredes, rocas y puertas cerradas, que el NavMesh no ve.
    /// EnemyNavAI se queda quieto mientras IsForced o IsStunned.
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyExternalForce : MonoBehaviour, IExternalForceReceiver
    {
        [Tooltip("Distancia que se deja entre el enemigo y lo que lo frena.")]
        [SerializeField] private float skinWidth = 0.05f;
        [Tooltip("Altura desde los pies que no se chequea: bordes del piso y desniveles chicos no frenan el empuje.")]
        [SerializeField] private float stepClearance = 0.2f;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private NavMeshAgent agent;
        private Vector3 forcedVelocity;
        private float forcedUntil;
        private float stunnedUntil;

        public bool IsForced => Time.time < forcedUntil;
        public bool IsStunned => Time.time < stunnedUntil;

        private void Awake() => agent = GetComponent<NavMeshAgent>();

        public void ApplyExternalForce(Vector3 velocity, float duration)
        {
            velocity.y = 0f;
            forcedVelocity = velocity;
            forcedUntil = Time.time + duration;
            HaltAgent();
        }

        public void Stun(float duration)
        {
            stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);
            HaltAgent();
        }

        private void HaltAgent()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.velocity = Vector3.zero; // corta la inercia del pathfinding
        }

        private void Update()
        {
            if (!IsForced) return;

            Vector3 step = ClampByObstacles(forcedVelocity * Time.deltaTime);
            if (step.sqrMagnitude < 1e-8f) return;

            if (agent.enabled && agent.isOnNavMesh) agent.Move(step);
            else transform.position += step;
        }

        /// Recorta el paso para no meterse en un collider sólido (triggers ignorados).
        private Vector3 ClampByObstacles(Vector3 step)
        {
            float distance = step.magnitude;
            if (distance < 1e-5f) return Vector3.zero;
            Vector3 dir = step / distance;

            float radius = agent.radius * 0.9f;
            Vector3 feet = transform.position + Vector3.down * agent.baseOffset;
            Vector3 bottom = feet + Vector3.up * (radius + stepClearance);
            Vector3 top = feet + Vector3.up * Mathf.Max(agent.height - radius, radius + stepClearance);

            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, dir, hits, distance + skinWidth,
                                                    ~0, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                // distance 0 = ya estaba superpuesto al empezar: se ignora para poder salir.
                if (hit.distance <= 0f || hit.collider.transform.IsChildOf(transform)) continue;
                allowed = Mathf.Min(allowed, hit.distance - skinWidth);
            }
            return dir * Mathf.Max(0f, allowed);
        }
    }
}
