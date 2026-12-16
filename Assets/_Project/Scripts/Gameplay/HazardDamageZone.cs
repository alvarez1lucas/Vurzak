using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Mientras un objetivo hostil permanece dentro, aplica efectos cada cierto intervalo.
    /// Sirve para láseres (daño continuo) y pisos de fuego (daño mientras estás parado encima).
    [RequireComponent(typeof(Collider))]
    public class HazardDamageZone : MonoBehaviour
    {
        [SerializeField] private List<AbilityEffect> effects = new List<AbilityEffect>();
        [SerializeField] private float tickInterval = 0.5f;
        [SerializeField] private TeamId hazardTeam = TeamId.Neutral; // Neutral = hostil a todos (jugadores y monstruos)

        private readonly Dictionary<GameObject, float> nextTickPerTarget = new Dictionary<GameObject, float>();

        public bool IsActive { get; set; } = true;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerStay(Collider other)
        {
            if (!IsActive) return;

            var target = other.GetComponentInParent<TeamMember>();
            if (target == null) return;
            if (hazardTeam != TeamId.Neutral && (target.Team == TeamId.Neutral || target.Team == hazardTeam)) return;

            if (nextTickPerTarget.TryGetValue(target.gameObject, out float next) && Time.time < next) return;
            nextTickPerTarget[target.gameObject] = Time.time + tickInterval;

            var ctx = new AbilityContext
            {
                Caster = gameObject,
                Stats = null,
                Team = null,
                Origin = transform.position,
                Direction = Vector3.forward
            };

            foreach (var effect in effects)
                if (effect != null) effect.Apply(ctx, target.gameObject);
        }

        private void OnTriggerExit(Collider other)
        {
            var target = other.GetComponentInParent<TeamMember>();
            if (target != null) nextTickPerTarget.Remove(target.gameObject);
        }
    }
}