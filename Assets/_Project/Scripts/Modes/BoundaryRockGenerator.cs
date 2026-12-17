using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    /// Genera rocas/obstáculos en el perímetro de un Ground, dejando huecos
    /// exactos donde el diseñador coloque un "Exit Marker" (para puertas).
    public class BoundaryRockGenerator : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private Renderer groundRenderer;
        [SerializeField] private GameObject[] rockPrefabs;

        [Header("Distribución")]
        [SerializeField] private float spacing = 1.5f;
        [SerializeField] private float edgeInset = 1f;
        [SerializeField] private float jitter = 0.3f;
        [Range(0f, 1f)] [SerializeField] private float gapChance = 0f;

        [Header("Salidas (puertas)")]
        [Tooltip("Transforms ubicados a mano donde debe quedar un hueco para la puerta/salida.")]
        [SerializeField] private Transform[] exitMarkers;
        [SerializeField] private float exitWidth = 4f;

        [Header("Variación visual")]
        [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.4f);
        [SerializeField] private bool randomizeYRotation = true;

        private const string ContainerName = "BoundaryRocks_Generated";

        private SeededRandom rng;

        /// Configuración desde código (LevelGenerator). Los demás valores quedan como en el Inspector.
        public void Configure(Renderer ground, GameObject[] rocks, Transform[] exits, float exitGapWidth)
        {
            groundRenderer = ground;
            rockPrefabs = rocks;
            exitMarkers = exits;
            exitWidth = exitGapWidth;
        }

        [ContextMenu("Generate Boundary Rocks")]
        public void Generate() => Generate(new SeededRandom(SeededRandom.NewSeed()));

        /// Con el azar del nivel (LevelGenerator): mismo nivel, mismas rocas.
        public void Generate(SeededRandom random)
        {
            rng = random;
            if (groundRenderer == null || rockPrefabs == null || rockPrefabs.Length == 0)
            {
                Debug.LogWarning("BoundaryRockGenerator: falta el Ground o los prefabs de roca.", this);
                return;
            }

            Clear();

            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            Bounds b = groundRenderer.bounds;
            float minX = b.min.x + edgeInset;
            float maxX = b.max.x - edgeInset;
            float minZ = b.min.z + edgeInset;
            float maxZ = b.max.z - edgeInset;
            float groundY = b.max.y;

            PlaceAlongEdge(container, new Vector3(minX, groundY, minZ), new Vector3(maxX, groundY, minZ));
            PlaceAlongEdge(container, new Vector3(minX, groundY, maxZ), new Vector3(maxX, groundY, maxZ));
            PlaceAlongEdge(container, new Vector3(minX, groundY, minZ), new Vector3(minX, groundY, maxZ));
            PlaceAlongEdge(container, new Vector3(maxX, groundY, minZ), new Vector3(maxX, groundY, maxZ));
        }

        private void PlaceAlongEdge(Transform container, Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / spacing));

            for (int i = 0; i <= count; i++)
            {
                float t = count == 0 ? 0f : (float)i / count;
                Vector3 pos = Vector3.Lerp(from, to, t);

                if (IsInsideAnyExit(pos)) continue;       // hueco garantizado para la puerta
                if (rng.Value < gapChance) continue;    // hueco aleatorio opcional

                pos += new Vector3(rng.Range(-jitter, jitter), 0f, rng.Range(-jitter, jitter));

                var prefab = rng.Pick(rockPrefabs);
                var rock = GeneratorUtils.InstantiatePrefab(prefab, container);
                rock.transform.position = pos;
                rock.transform.rotation = randomizeYRotation
                    ? Quaternion.Euler(0f, rng.Range(0f, 360f), 0f)
                    : Quaternion.identity;

                float scale = rng.Range(scaleRange.x, scaleRange.y);
                rock.transform.localScale = prefab.transform.localScale * scale;
            }
        }

        private bool IsInsideAnyExit(Vector3 pos)
        {
            if (exitMarkers == null) return false;
            foreach (var marker in exitMarkers)
            {
                if (marker == null) continue;
                Vector3 flatPos = new Vector3(pos.x, 0f, pos.z);
                Vector3 flatMarker = new Vector3(marker.position.x, 0f, marker.position.z);
                if (Vector3.Distance(flatPos, flatMarker) <= exitWidth * 0.5f) return true;
            }
            return false;
        }

        [ContextMenu("Clear Generated Rocks")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            if (exitMarkers == null) return;
            Gizmos.color = Color.yellow;
            foreach (var marker in exitMarkers)
            {
                if (marker == null) continue;
                Gizmos.DrawWireSphere(marker.position, exitWidth * 0.5f);
            }
        }
    }
}