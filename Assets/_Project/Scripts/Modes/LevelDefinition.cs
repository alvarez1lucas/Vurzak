using UnityEngine;

namespace Game.Modes
{
    /// Un nivel es un dato: con la misma definición y la misma semilla se genera siempre el mismo mapa.
    /// - Nivel fijo (lanzamiento): semilla distinta de 0 guardada acá.
    /// - Desafío semanal (a futuro): esta misma definición con otra semilla.
    [CreateAssetMenu(menuName = "Game/Level Definition")]
    public class LevelDefinition : ScriptableObject
    {
        public string displayName = "Nivel 1";
        [Tooltip("Semilla del mapa. 0 = un mapa distinto cada vez (útil para probar).")]
        public int seed = 1001;
        public LevelTheme theme;

        [Header("Distribución")]
        public int roomCount = 8;
        public Vector2Int gridSize = new Vector2Int(4, 3);
        [Tooltip("Distancia entre centros de salas vecinas. Debe superar el tamaño máximo de sala + 4.")]
        public float cellSize = 34f;
        public Vector2 roomSizeRange = new Vector2(16f, 24f);
        [Tooltip("Probabilidad de unir dos salas vecinas que el árbol no unió (genera caminos alternativos).")]
        [Range(0f, 1f)] public float loopChance = 0.15f;
        public float edgeInset = 1f;

        [Header("Pasillos")]
        public float corridorWidth = 4f;
        public float corridorRockSpacing = 1.6f;

        [Header("Puertas")]
        public float doorHeight = 3f;

        [Header("Enemigos")]
        public GameObject enemyPrefab;
        public DifficultyConfig difficulty;
        public Vector2Int spawnPointsPerRoom = new Vector2Int(3, 5);

        /// Devuelve un texto con el problema, o null si la definición es válida.
        public string Validate()
        {
            if (theme == null) return "falta el tema (LevelTheme).";
            if (theme.wallRockPrefabs == null || theme.wallRockPrefabs.Length == 0)
                return $"el tema '{theme.name}' no tiene prefabs de roca para las paredes.";
            if (cellSize < roomSizeRange.y + 4f)
                return $"cellSize ({cellSize}) debe ser al menos el tamaño máximo de sala + 4 ({roomSizeRange.y + 4f}).";
            return null;
        }
    }
}
