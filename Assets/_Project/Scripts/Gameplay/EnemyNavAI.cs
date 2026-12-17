using UnityEngine;
using UnityEngine.AI;
using Game.Core;

namespace Game.Gameplay
{
    [RequireComponent(typeof(NavMeshAgent), typeof(AbilityController),
                      typeof(TeamMember))]
    [RequireComponent(typeof(Health))]
    public class EnemyNavAI : MonoBehaviour
    {
        [SerializeField] private float aggroRange = 10f;
        [SerializeField] private float attackRange = 1.5f;
        [SerializeField] private float retargetInterval = 0.25f;
        [SerializeField] private bool startAsleep = false;
        
        private NavMeshAgent agent;
        private AbilityController abilities;
        private TeamMember team;
        private Health health;
        private IExternalForceReceiver forces; // opcional (EnemyExternalForce)
        private StatBlock stats;               // la velocidad sale de MoveSpeed (items, brea, tipos de enemigo)
        private Transform target;
        private float nextRetarget;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            abilities = GetComponent<AbilityController>();
            team = GetComponent<TeamMember>();
            health = GetComponent<Health>();
            forces = GetComponent<IExternalForceReceiver>();
            if (TryGetComponent(out stats))
            {
                ApplyMoveSpeed();
                stats.StatChanged += OnStatChanged;
            }

            agent.updateRotation = true;
            agent.updateUpAxis = false; // mundo plano, sin inclinarse en rampas
            IsAwake = !startAsleep;
        }

        private void Update()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            bool held = forces != null && (forces.IsForced || forces.IsStunned); // empujado o congelado
            if (health.IsDead || !IsAwake || held) { agent.isStopped = true; return; }

            if (Time.time >= nextRetarget)
            {
                nextRetarget = Time.time + retargetInterval;
                target = FindTarget();
            }

            if (target == null) { agent.isStopped = true; return; }

            float dist = Vector3.Distance(transform.position, target.position);

            if (dist > attackRange * 0.8f)
            {
                agent.isStopped = false;
                agent.SetDestination(target.position);
            }
            else
            {
                agent.isStopped = true;
                Vector3 dir = target.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
            }

            if (dist <= attackRange)
            {
                Vector3 dir = target.position - transform.position;
                dir.y = 0f;
                abilities.TryUse(0, dir.normalized);
            }
        }

        private void OnDestroy()
        {
            if (stats != null) stats.StatChanged -= OnStatChanged;
        }

        private void OnStatChanged(StatType stat)
        {
            if (stat == StatType.MoveSpeed) ApplyMoveSpeed();
        }

        private void ApplyMoveSpeed() => agent.speed = stats.Get(StatType.MoveSpeed);

        private Transform FindTarget()
        {
            Transform best = null;
            float bestDist = aggroRange;
            foreach (var other in TeamMember.All)
            {
                if (!TeamMember.AreHostile(team, other)) continue;
                if (other.TryGetComponent(out Health h) && h.IsDead) continue;
                float d = Vector3.Distance(transform.position, other.transform.position);
                if (d < bestDist) { bestDist = d; best = other.transform; }
            }
            return best;
        }
        
        public bool IsAwake { get; private set; } = true;

        public void WakeUp() => IsAwake = true;

        /// Amplía el rango de detección (ej. enemigos de una sala que se trabó: tienen que ir por el jugador
        /// aunque aparezcan lejos). Nunca lo achica.
        public void Alert(float range)
        {
            aggroRange = Mathf.Max(aggroRange, range);
            IsAwake = true;
            nextRetarget = 0f; // busca objetivo ya
        }
    }
}