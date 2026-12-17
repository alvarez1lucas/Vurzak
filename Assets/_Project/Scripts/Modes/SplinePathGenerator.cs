using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    /// Genera un camino (piso + rocas a los costados) siguiendo una serie de waypoints.
    /// Sirve para conectar dos Areas sin alinear geometría a mano.
    public class SplinePathGenerator : MonoBehaviour
    {
        [Header("Recorrido")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float pathWidth = 4f;
        [SerializeField] private GameObject groundSegmentPrefab; // un Cube/Plane chato, reusado y estirado

        [Header("Bordes")]
        [SerializeField] private GameObject[] edgePropPrefabs; // rocas, troncos, etc.
        [SerializeField] private float edgeSpacing = 2.5f;
        [SerializeField] private float edgeJitter = 0.4f;
        [SerializeField] private Vector2 edgeScaleRange = new Vector2(0.8f, 1.3f);

        private const string ContainerName = "Path_Generated";

        private SeededRandom rng;

        /// Configuración desde código (LevelGenerator). groundPrefab puede ser null (solo bordes).
        public void Configure(Transform[] points, float width, GameObject groundPrefab, GameObject[] edgeProps, float propSpacing)
        {
            waypoints = points;
            pathWidth = width;
            groundSegmentPrefab = groundPrefab;
            edgePropPrefabs = edgeProps;
            edgeSpacing = propSpacing;
        }

        [ContextMenu("Generate Path")]
        public void Generate() => Generate(new SeededRandom(SeededRandom.NewSeed()));

        /// Con el azar del nivel (LevelGenerator): mismo nivel, mismos bordes.
        public void Generate(SeededRandom random)
        {
            rng = random;
            if (waypoints == null || waypoints.Length < 2)
            {
                Debug.LogWarning("SplinePathGenerator: necesita al menos 2 waypoints.", this);
                return;
            }

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            var groundContainer = new GameObject("Ground").transform;
            groundContainer.SetParent(container, false);
            var edgeContainer = new GameObject("Edges").transform;
            edgeContainer.SetParent(container, false);

            for (int i = 0; i < waypoints.Length - 1; i++)
            {
                BuildSegment(groundContainer, edgeContainer, waypoints[i].position, waypoints[i + 1].position);
            }
        }

        private void BuildSegment(Transform groundContainer, Transform edgeContainer, Vector3 from, Vector3 to)
        {
            Vector3 mid = (from + to) * 0.5f;
            Vector3 dir = (to - from);
            float length = dir.magnitude;
            dir.Normalize();

            if (groundSegmentPrefab != null)
            {
                var ground = GeneratorUtils.InstantiatePrefab(groundSegmentPrefab, groundContainer);
                ground.transform.position = mid;
                ground.transform.rotation = Quaternion.LookRotation(dir);
                ground.transform.localScale = new Vector3(pathWidth, ground.transform.localScale.y, length);
            }

            if (edgePropPrefabs == null || edgePropPrefabs.Length == 0) return;

            int edgeCount = Mathf.Max(1, Mathf.RoundToInt(length / edgeSpacing));
            Vector3 perpendicular = Vector3.Cross(Vector3.up, dir);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= edgeCount; i++)
                {
                    float t = edgeCount == 0 ? 0f : (float)i / edgeCount;
                    Vector3 pos = Vector3.Lerp(from, to, t) + perpendicular * side * (pathWidth * 0.5f + 1f);
                    pos += new Vector3(rng.Range(-edgeJitter, edgeJitter), 0f, rng.Range(-edgeJitter, edgeJitter));

                    var prefab = rng.Pick(edgePropPrefabs);
                    var instance = GeneratorUtils.InstantiatePrefab(prefab, edgeContainer);

                    float scale = rng.Range(edgeScaleRange.x, edgeScaleRange.y);
                    instance.transform.localScale = prefab.transform.localScale * scale;

                    var renderer = instance.GetComponentInChildren<Renderer>();
                    float heightOffset = renderer != null ? renderer.bounds.extents.y : 0f;
                    instance.transform.position = pos + Vector3.up * heightOffset;
                    instance.transform.rotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
                }
            }
        }

        [ContextMenu("Clear Path")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            if (waypoints == null) return;
            Gizmos.color = Color.green;
            for (int i = 0; i < waypoints.Length - 1; i++)
            {
                if (waypoints[i] == null || waypoints[i + 1] == null) continue;
                Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
            }
        }
    }
}