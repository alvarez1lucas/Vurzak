using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    public enum ScatterArea { Rectangle, Circle }

    /// Distribuye copias de un prefab al azar dentro de un área, manteniendo
    /// una distancia mínima entre cada una para que no queden amontonadas.
    /// Útil para escombros, vegetación o ruinas desparramadas de forma natural.
    public class ScatterPatternGenerator : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject[] prefabs;

        [Header("Área")]
        [SerializeField] private ScatterArea areaShape = ScatterArea.Rectangle;
        [SerializeField] private Vector2 rectangleSize = new Vector2(20f, 20f); // X, Z
        [SerializeField] private float circleRadius = 10f;

        [Header("Distribución")]
        [SerializeField] private int targetCount = 15;
        [SerializeField] private float minDistanceBetweenItems = 3f;
        [SerializeField] private int maxAttemptsPerItem = 30; // evita loops infinitos si el área está muy llena

        [Header("Exclusión (opcional)")]
        [Tooltip("No coloca nada más cerca que esta distancia de estos puntos (ej. spawn points, centro de la sala).")]
        [SerializeField] private Transform[] keepClearOf;
        [SerializeField] private float keepClearRadius = 3f;

        [Header("Variación visual")]
        [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.5f);
        [SerializeField] private bool randomizeYRotation = true;

        private const string ContainerName = "Scatter_Generated";

        private SeededRandom rng;

        // Zonas ocupadas (estructuras de la sala): xyz = centro en el mundo, w = radio.
        private Vector4[] blockedAreas = System.Array.Empty<Vector4>();

        /// Evita colocar objetos dentro de estas zonas (ej. ruinas, anillos, columnas ya ubicadas).
        public void SetBlockedAreas(Vector4[] areas) => blockedAreas = areas ?? System.Array.Empty<Vector4>();

        // Filtro opcional de forma (salas redondas u orgánicas): recibe la posición en mundo.
        private System.Predicate<Vector3> allowedArea;

        /// Solo coloca objetos donde el filtro devuelve true (ej. dentro de la silueta de la sala).
        public void SetAllowedArea(System.Predicate<Vector3> filter) => allowedArea = filter;

        /// Configuración desde código (LevelGenerator): área rectangular centrada en este objeto.
        public void Configure(GameObject[] items, Vector2 size, int count, float minDistance,
                              Transform[] keepClear, float clearRadius)
        {
            prefabs = items;
            areaShape = ScatterArea.Rectangle;
            rectangleSize = size;
            targetCount = count;
            minDistanceBetweenItems = minDistance;
            keepClearOf = keepClear;
            keepClearRadius = clearRadius;
        }

        [ContextMenu("Generate Scatter")]
        public void Generate() => Generate(new SeededRandom(SeededRandom.NewSeed()));

        /// Con el azar del nivel (LevelGenerator): mismo nivel, misma distribución.
        public void Generate(SeededRandom random)
        {
            rng = random;
            if (prefabs == null || prefabs.Length == 0)
            {
                Debug.LogWarning("ScatterPatternGenerator: falta asignar al menos un prefab.", this);
                return;
            }

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            var placedPositions = new List<Vector3>();
            int placed = 0;
            int totalAttempts = 0;
            int maxTotalAttempts = targetCount * maxAttemptsPerItem;

            while (placed < targetCount && totalAttempts < maxTotalAttempts)
            {
                totalAttempts++;
                Vector3 candidate = GetRandomPointInArea();

                if (IsTooCloseToOthers(candidate, placedPositions)) continue;
                if (IsTooCloseToExclusionZones(candidate)) continue;

                PlaceInstance(container, candidate);
                placedPositions.Add(candidate);
                placed++;
            }

            // Quedar un poco corto es normal en salas chicas; solo se avisa si falta más de la mitad.
            if (placed < targetCount / 2)
            {
                Debug.LogWarning($"[ScatterPatternGenerator] Solo se pudieron colocar {placed}/{targetCount}. " +
                                  "El área es chica para esa densidad, o minDistanceBetweenItems es muy grande.", this);
            }
        }

        private Vector3 GetRandomPointInArea()
        {
            if (areaShape == ScatterArea.Circle)
            {
                Vector2 point = rng.InsideUnitCircle() * circleRadius;
                return new Vector3(point.x, 0f, point.y);
            }
            float x = rng.Range(-rectangleSize.x * 0.5f, rectangleSize.x * 0.5f);
            float z = rng.Range(-rectangleSize.y * 0.5f, rectangleSize.y * 0.5f);
            return new Vector3(x, 0f, z);
        }

        private bool IsTooCloseToOthers(Vector3 candidate, List<Vector3> placed)
        {
            foreach (var p in placed)
                if (Vector3.Distance(candidate, p) < minDistanceBetweenItems) return true;
            return false;
        }

        private bool IsTooCloseToExclusionZones(Vector3 candidateLocal)
        {
            Vector3 worldPos = transform.TransformPoint(candidateLocal);
            if (allowedArea != null && !allowedArea(worldPos)) return true;
            foreach (var area in blockedAreas)
            {
                Vector2 d = new Vector2(worldPos.x - area.x, worldPos.z - area.z);
                if (d.magnitude < area.w) return true;
            }

            if (keepClearOf == null) return false;
            foreach (var zone in keepClearOf)
            {
                if (zone == null) continue;
                if (Vector3.Distance(worldPos, zone.position) < keepClearRadius) return true;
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

            instance.transform.localRotation = randomizeYRotation
                ? Quaternion.Euler(0f, rng.Range(0f, 360f), 0f)
                : Quaternion.identity;
        }

        private float GetHalfHeight(GameObject obj)
        {
            var renderer = obj.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.extents.y : 0f;
        }

        [ContextMenu("Clear Scatter")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
            if (areaShape == ScatterArea.Circle)
            {
                DrawCircleGizmo(transform.position, circleRadius);
            }
            else
            {
                Vector3 size = new Vector3(rectangleSize.x, 0.1f, rectangleSize.y);
                Gizmos.DrawWireCube(transform.position, size);
            }

            if (keepClearOf == null) return;
            Gizmos.color = Color.red;
            foreach (var zone in keepClearOf)
                if (zone != null) Gizmos.DrawWireSphere(zone.position, keepClearRadius);
        }

        private void DrawCircleGizmo(Vector3 center, float radius)
        {
            const int segments = 32;
            Vector3 prev = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = (360f / segments) * i * Mathf.Deg2Rad;
                Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}