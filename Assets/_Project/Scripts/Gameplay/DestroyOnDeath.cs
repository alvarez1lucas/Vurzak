using UnityEngine;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Health))]
    public class DestroyOnDeath : MonoBehaviour
    {
        [SerializeField] private float delay = 0.1f;

        private void Awake()
        {
            var health = GetComponent<Health>();
            // En red solo destruye el servidor (y eso lo quita de todos los clientes).
            health.Died += _ => { if (!health.IsRemote) Destroy(gameObject, delay); };
        }
    }
}
