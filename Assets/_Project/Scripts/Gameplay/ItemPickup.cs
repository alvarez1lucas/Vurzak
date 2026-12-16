using UnityEngine;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public class ItemPickup : MonoBehaviour
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField] private float rotateSpeed = 90f;
        [SerializeField] private float bobHeight = 0.2f;
        [SerializeField] private float bobSpeed = 2f;

        private Vector3 basePosition;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void Start()
        {
            basePosition = transform.position;
            ApplyRarityColor();
        }

        private void ApplyRarityColor()
        {
            if (item == null) return;
            var rend = GetComponentInChildren<Renderer>();
            if (rend != null) rend.material.color = item.GetRarityColor();
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime);
            float y = basePosition.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.position = new Vector3(basePosition.x, y, basePosition.z);
        }

        private void OnTriggerEnter(Collider other)
        {
            var inventory = other.GetComponentInParent<Inventory>();
            if (inventory == null || item == null) return;

            inventory.Equip(item);
            Destroy(gameObject);
        }
    }
}