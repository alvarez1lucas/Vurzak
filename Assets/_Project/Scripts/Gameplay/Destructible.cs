using UnityEngine;

namespace Game.Gameplay
{
    /// Objeto sin IA que se puede romper (barril, vegetación, caja).
    /// Usa el mismo Health de siempre, sin TeamMember: cualquiera le puede pegar.
    [RequireComponent(typeof(Health))]
    public class Destructible : MonoBehaviour
    {
        [SerializeField] private GameObject destroyedVfx; // opcional: prefab de partículas/escombros
        [SerializeField] private float destroyDelay = 0.05f;

        private void Awake()
        {
            GetComponent<Health>().Died += OnDied;
        }

        private void OnDied(DamageInfo info)
        {
            if (destroyedVfx != null)
                Instantiate(destroyedVfx, transform.position, Quaternion.identity);
            Destroy(gameObject, destroyDelay);
        }
    }
}