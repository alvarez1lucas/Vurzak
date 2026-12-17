using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    public enum ShapePattern
    {
        Line, Circle, Oval, Ring, Triangle, Rectangle, Arc, Cross, Zigzag, Spiral
    }

    /// Coloca copias de un prefab (rocas, columnas, trampas) en distintas formas geométricas.
    /// Un solo componente sirve para bordear, decorar o armar obstáculos de cualquier layout.
    public class ObstaclePatternGenerator : MonoBehaviour
    {
        [Header("Prefab")]
        [SerializeField] private GameObject[] prefabs;

        [Header("Forma")]
        [SerializeField] private ShapePattern pattern = ShapePattern.Circle;
        [SerializeField] private int count = 12;
        [SerializeField] private float spacing = 2f;      // Line, Zigzag, Cross
        [SerializeField] private float radius = 5f;        // Circle, Ring, Arc, Spiral
        [SerializeField] private float radiusZ = 3f;       // Oval (radio en Z, "radius" hace de X)
        [SerializeField] private float arcDegrees = 180f;  // Arc
        [SerializeField] private float zigzagAmplitude = 2f; // Zigzag
        [SerializeField] private float spiralTurns = 2f;   // Spiral

        [Header("Entradas (para Ring y Oval)")]
        [Tooltip("Cantidad de aberturas distribuidas parejo en el anillo. 0 = anillo cerrado.")]
        [SerializeField] private int entranceCount = 4;
        [SerializeField] private float entranceWidthDegrees = 20f;

        [Header("Variación visual")]
        [SerializeField] private Vector2 scaleRange = new Vector2(0.9f, 1.3f);
        [SerializeField] private bool randomizeYRotation = true;
        [SerializeField] private bool faceOutward = false; // orienta mirando hacia afuera del centro

        private const string ContainerName = "Obstacles_Generated";

        private SeededRandom rng;

        /// Configuración desde código (LevelGenerator).
        public void Configure(GameObject[] items, ShapePattern shape, int amount, float shapeRadius,
                              int entrances, float entranceWidth)
        {
            prefabs = items;
            pattern = shape;
            count = amount;
            radius = shapeRadius;
            spacing = shapeRadius / Mathf.Max(1, amount / 4);
            entranceCount = entrances;
            entranceWidthDegrees = entranceWidth;
            radiusZ = shapeRadius;
        }

        /// Igual que Configure, más el radio en Z (Oval), los grados del arco (Arc) y la orientación.
        public void Configure(GameObject[] items, ShapePattern shape, int amount, float shapeRadius, float shapeRadiusZ,
                              float arcAngle, int entrances, float entranceWidth, bool outward)
        {
            Configure(items, shape, amount, shapeRadius, entrances, entranceWidth);
            radiusZ = shapeRadiusZ;
            arcDegrees = arcAngle;
            faceOutward = outward;
        }

        private bool IsHollow => pattern == ShapePattern.Ring || pattern == ShapePattern.Oval;

        [ContextMenu("Generate")]
        public void Generate() => Generate(new SeededRandom(SeededRandom.NewSeed()));

        /// Con el azar del nivel (LevelGenerator): mismo nivel, misma figura.
        public void Generate(SeededRandom random)
        {
            rng = random;
            if (prefabs == null || prefabs.Length == 0)
            {
                Debug.LogWarning("ObstaclePatternGenerator: falta asignar al menos un prefab.", this);
                return;
            }

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            for (int i = 0; i < count; i++)
            {
                if (IsHollow && IsInEntranceGap(i)) continue;

                Vector3 localPos = GetLocalPosition(i);
                PlaceInstance(container, localPos);
            }
        }

        private Vector3 GetLocalPosition(int i)
        {
            float t = count <= 1 ? 0f : (float)i / count;

            switch (pattern)
            {
                case ShapePattern.Circle:
                case ShapePattern.Ring:
                {
                    float angle = t * 360f * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                }
                case ShapePattern.Oval:
                {
                    float angle = t * 360f * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radiusZ);
                }
                case ShapePattern.Arc:
                {
                    float startAngle = -arcDegrees * 0.5f;
                    float angle = (startAngle + arcDegrees * t) * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                }
                case ShapePattern.Triangle:
                    return PointOnPolygon(i, 3);
                case ShapePattern.Rectangle:
                    return PointOnPolygon(i, 4);
                case ShapePattern.Cross:
                {
                    int arm = i % 4;
                    int stepInArm = i / 4;
                    float dist = (stepInArm + 1) * spacing;
                    return arm switch
                    {
                        0 => new Vector3(dist, 0f, 0f),
                        1 => new Vector3(-dist, 0f, 0f),
                        2 => new Vector3(0f, 0f, dist),
                        _ => new Vector3(0f, 0f, -dist),
                    };
                }
                case ShapePattern.Zigzag:
                {
                    float x = i * spacing;
                    float z = (i % 2 == 0 ? 1f : -1f) * zigzagAmplitude;
                    return new Vector3(x, 0f, z);
                }
                case ShapePattern.Spiral:
                {
                    float angle = t * 360f * spiralTurns * Mathf.Deg2Rad;
                    float r = radius * t;
                    return new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                }
                default: // Line
                    return new Vector3(i * spacing, 0f, 0f);
            }
        }

        // Reparte "count" puntos a lo largo del perímetro de un polígono regular de N lados
        // (3 = triángulo, 4 = rectángulo/cuadrado), usando "radius" como distancia al centro de cada vértice.
        private Vector3 PointOnPolygon(int i, int sides)
        {
            float pointsPerSide = (float)count / sides;
            int side = Mathf.Min(sides - 1, Mathf.FloorToInt(i / pointsPerSide));
            float tInSide = (i - side * pointsPerSide) / pointsPerSide;

            float angleA = (360f / sides) * side * Mathf.Deg2Rad;
            float angleB = (360f / sides) * (side + 1) * Mathf.Deg2Rad;
            Vector3 a = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA)) * radius;
            Vector3 b = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB)) * radius;
            return Vector3.Lerp(a, b, tInSide);
        }

        private bool IsInEntranceGap(int i)
        {
            if (entranceCount <= 0) return false;
            float angleDeg = ((float)i / count) * 360f;
            float gapStep = 360f / entranceCount;

            for (int e = 0; e < entranceCount; e++)
            {
                float center = e * gapStep;
                float diff = Mathf.Abs(Mathf.DeltaAngle(angleDeg, center));
                if (diff <= entranceWidthDegrees * 0.5f) return true;
            }
            return false;
        }

        private void PlaceInstance(Transform container, Vector3 localPos)
        {
            var prefab = rng.Pick(prefabs);
            var instance = GeneratorUtils.InstantiatePrefab(prefab, container);

            float scale = rng.Range(scaleRange.x, scaleRange.y);
            instance.transform.localScale = prefab.transform.localScale * scale;

            float heightOffset = GetHalfHeight(instance);
            instance.transform.localPosition = localPos + Vector3.up * heightOffset;

            if (faceOutward)
            {
                Vector3 outward = new Vector3(localPos.x, 0f, localPos.z).normalized;
                if (outward.sqrMagnitude > 0.001f)
                    instance.transform.localRotation = Quaternion.LookRotation(outward);
            }
            else if (randomizeYRotation)
            {
                instance.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
            }
        }

        private float GetHalfHeight(GameObject obj)
        {
            var renderer = obj.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.extents.y : 0f;
        }

        [ContextMenu("Clear")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < Mathf.Min(count, 200); i++)
            {
                if (IsHollow && IsInEntranceGap(i)) continue;
                Vector3 p = transform.TransformPoint(GetLocalPosition(i));
                Gizmos.DrawWireSphere(p, 0.3f);
            }
        }
    }
}