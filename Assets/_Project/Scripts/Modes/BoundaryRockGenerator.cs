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

        // Contorno cerrado en coordenadas de mundo (ya con el margen aplicado). Si está, reemplaza al rectángulo del Ground.
        private Vector3[] loop;

        /// Configuración para salas de cualquier forma: las rocas siguen el contorno dado (en mundo).
        public void ConfigureLoop(Vector3[] worldLoop, GameObject[] rocks, Transform[] exits, float exitGapWidth)
        {
            loop = worldLoop;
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
            bool hasLoop = loop != null && loop.Length >= 3;
            if ((!hasLoop && groundRenderer == null) || rockPrefabs == null || rockPrefabs.Length == 0)
            {
                Debug.LogWarning("BoundaryRockGenerator: falta el Ground o los prefabs de roca.", this);
                return;
            }

            Clear();

            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            if (hasLoop)
            {
                PlaceAlongLoop(container);
                return;
            }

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
                PlaceRock(container, Vector3.Lerp(from, to, t));
            }
        }

        /// Recorre el contorno cerrado por longitud y pone una roca cada 'spacing' metros
        /// (parejo aunque los tramos sean de distinto largo, y sin duplicar en los vértices).
        private void PlaceAlongLoop(Transform container)
        {
            float total = 0f;
            for (int i = 0; i < loop.Length; i++) total += Vector3.Distance(loop[i], loop[(i + 1) % loop.Length]);
            int count = Mathf.Max(3, Mathf.RoundToInt(total / spacing));
            float step = total / count;

            int segment = 0;
            float segmentStart = 0f;
            for (int k = 0; k < count; k++)
            {
                float distance = k * step;
                float segmentLength = Vector3.Distance(loop[segment], loop[(segment + 1) % loop.Length]);
                while (distance > segmentStart + segmentLength && segment < loop.Length - 1)
                {
                    segmentStart += segmentLength;
                    segment++;
                    segmentLength = Vector3.Distance(loop[segment], loop[(segment + 1) % loop.Length]);
                }
                float t = segmentLength > 1e-4f ? (distance - segmentStart) / segmentLength : 0f;
                PlaceRock(container, Vector3.Lerp(loop[segment], loop[(segment + 1) % loop.Length], t));
            }
        }

        private void PlaceRock(Transform container, Vector3 pos)
        {
            if (IsInsideAnyExit(pos)) return;       // hueco garantizado para la puerta
            if (rng.Value < gapChance) return;      // hueco aleatorio opcional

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