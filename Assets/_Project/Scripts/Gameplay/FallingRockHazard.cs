using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    /// Hace caer una roca sobre un punto marcado, con un aviso previo en el piso,
    /// y daña en área al impactar. Pensado para spawnear en loop desde un punto fijo.
    public class FallingRockHazard : MonoBehaviour
    {
        [SerializeField] private GameObject rockVisual;      // el mesh que cae
        [SerializeField] private GameObject telegraphVisual; // marca en el piso, antes de caer
        [SerializeField] private float telegraphDuration = 1f;
        [SerializeField] private float fallDuration = 0.3f;
        [SerializeField] private float startHeight = 10f;
        [SerializeField] private float impactRadius = 2f;
        [SerializeField] private DamageEffect impactDamage;

        public void TriggerFall()
        {
            StartCoroutine(FallRoutine());
        }

        private IEnumerator FallRoutine()
        {
            Vector3 groundPos = transform.position;

            if (telegraphVisual != null) telegraphVisual.SetActive(true);
            yield return new WaitForSeconds(telegraphDuration);
            if (telegraphVisual != null) telegraphVisual.SetActive(false);

            if (rockVisual != null)
            {
                rockVisual.SetActive(true);
                Vector3 start = groundPos + Vector3.up * startHeight;
                rockVisual.transform.position = start;

                float elapsed = 0f;
                while (elapsed < fallDuration)
                {
                    elapsed += Time.deltaTime;
                    rockVisual.transform.position = Vector3.Lerp(start, groundPos, elapsed / fallDuration);
                    yield return null;
                }
                rockVisual.transform.position = groundPos;
            }

            ApplyImpactDamage(groundPos);

            yield return new WaitForSeconds(0.3f);
            if (rockVisual != null) rockVisual.SetActive(false);
        }

        private void ApplyImpactDamage(Vector3 center)
        {
            if (impactDamage == null) return;

            var hits = Physics.OverlapSphere(center, impactRadius);
            var ctx = new AbilityContext { Caster = gameObject, Stats = null, Team = null, Origin = center, Direction = Vector3.forward };

            var alreadyHit = new HashSet<GameObject>();

            foreach (var col in hits)
            {
                var target = col.GetComponentInParent<TeamMember>();
                if (target != null && alreadyHit.Add(target.gameObject)) impactDamage.Apply(ctx, target.gameObject);
            }
        }
    }
}