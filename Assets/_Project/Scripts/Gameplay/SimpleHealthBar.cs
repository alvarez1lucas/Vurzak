using UnityEngine;
using UnityEngine.UI;

namespace Game.Gameplay
{
    [RequireComponent(typeof(Health))]
    public class SimpleHealthBar : MonoBehaviour
    {
        [SerializeField] private Vector3 offset = new Vector3(0f, 2f, 0f);
        [SerializeField] private float width = 1f;
        [SerializeField] private float height = 0.15f;

        private Health health;
        private RectTransform fill;
        private Transform canvasTransform;
        private Camera cam;

        private void Start()
        {
            health = GetComponent<Health>();
            cam = Camera.main;

            // Se crea ya con RectTransform: agregar un Canvas reemplaza el Transform común por uno nuevo,
            // y una referencia guardada antes quedaría apuntando a un objeto destruido.
            var canvasGO = new GameObject("HealthBarCanvas", typeof(RectTransform));
            canvasGO.transform.SetParent(transform, false);
            canvasGO.transform.localPosition = offset;

            var canvas = canvasGO.AddComponent<Canvas>();
            canvasTransform = canvasGO.transform;
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGO.AddComponent<CanvasScaler>();

            var rect = canvasGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(100f, 14f);
            canvasGO.transform.localScale = new Vector3(width / 100f, height / 14f * 10f, 1f) * 0.1f;

            CreateBar(canvasGO.transform, new Color(0f, 0f, 0f, 0.7f), false);
            fill = CreateBar(canvasGO.transform, new Color(0.85f, 0.15f, 0.15f), true);
        }

        private RectTransform CreateBar(Transform parent, Color color, bool isFill)
        {
            var go = new GameObject(isFill ? "Fill" : "Background");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(100f, 14f);
            rect.anchorMin = isFill ? new Vector2(0f, 0f) : Vector2.zero;
            rect.anchorMax = isFill ? new Vector2(1f, 1f) : Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            return rect;
        }

        private void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam != null) canvasTransform.rotation = cam.transform.rotation;

            float pct = health.Max > 0f ? Mathf.Clamp01(health.Current / health.Max) : 0f;
            fill.localScale = new Vector3(pct, 1f, 1f);
        }
    }
}