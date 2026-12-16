using UnityEngine;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Health))]
    public class HitFlash : MonoBehaviour
    {
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField] private float duration = 0.08f;

        private Renderer rend;
        private Color original;
        private float until;
        private bool flashing;

        private void Awake()
        {
            rend = GetComponentInChildren<Renderer>();
            if (rend != null) original = rend.material.color; // crea una instancia propia del material
            GetComponent<Health>().Damaged += OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (rend == null) return;
            until = Time.time + duration;
            flashing = true;
            rend.material.color = flashColor;
        }

        private void Update()
        {
            if (!flashing || Time.time < until) return;
            flashing = false;
            rend.material.color = original;
        }
    }
}