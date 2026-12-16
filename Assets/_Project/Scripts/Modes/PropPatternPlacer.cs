using UnityEngine;

namespace Game.Modes
{
    public enum PropPattern { Line, Circle, Grid }

    /// Coloca copias de cualquier prefab decorativo (columnas, antorchas, etc.)
    /// en línea, círculo o grilla. Sin lógica de juego.
    public class PropPatternPlacer : MonoBehaviour
    {
        [SerializeField] private GameObject propPrefab;
        [SerializeField] private PropPattern pattern = PropPattern.Circle;
        [SerializeField] private int count = 8;
        [SerializeField] private float spacing = 2f;
        [SerializeField] private float radius = 5f;
        [SerializeField] private int gridColumns = 4;
        [SerializeField] private bool faceCenter = true; // orienta cada copia mirando al centro

        private const string ContainerName = "Props_Generated";

        [ContextMenu("Generate Props")]
        public void Generate()
        {
            if (propPrefab == null) { Debug.LogWarning("Falta el prefab.", this); return; }

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            for (int i = 0; i < count; i++)
            {
                Vector3 localPos = GetLocalPosition(i);
                var instance = GeneratorUtils.InstantiatePrefab(propPrefab, container);
                instance.transform.localPosition = localPos;

                if (faceCenter && pattern == PropPattern.Circle)
                {
                    Vector3 dirToCenter = -localPos.normalized;
                    instance.transform.localRotation = Quaternion.LookRotation(dirToCenter);
                }
            }
        }

        private Vector3 GetLocalPosition(int index)
        {
            switch (pattern)
            {
                case PropPattern.Circle:
                    float angle = (360f / count) * index * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                case PropPattern.Grid:
                    int col = index % gridColumns;
                    int row = index / gridColumns;
                    return new Vector3(col * spacing, 0f, row * spacing);
                default:
                    return new Vector3(index * spacing, 0f, 0f);
            }
        }

        [ContextMenu("Clear Props")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }
    }
}