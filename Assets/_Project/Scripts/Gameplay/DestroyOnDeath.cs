using UnityEngine;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Health))]
    public class DestroyOnDeath : MonoBehaviour
    {
        [SerializeField] private float delay = 0.1f;

        private void Awake()
        {
            GetComponent<Health>().Died += _ => Destroy(gameObject, delay);
        }
    }
}