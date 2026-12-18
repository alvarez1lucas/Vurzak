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
        public float cellSize = 62f;
        public Vector2 roomSizeRange = new Vector2(40f, 56f);
        [Tooltip("Probabilidad de unir dos salas vecinas que el árbol no unió (genera caminos alternativos).")]
        [Range(0f, 1f)] public float loopChance = 0.15f;
        public float edgeInset = 1f;

        [Header("Formas de sala")]
        [Tooltip("Formas posibles; repetir una la hace más probable. Vacío = todas rectangulares.")]
        public RoomShape[] roomShapes =
            { RoomShape.Organic, RoomShape.Organic, RoomShape.Circle, RoomShape.Octagon, RoomShape.Rectangle };
        [Tooltip("Probabilidad de que una sala redonda sea un círculo parejo en vez de un óvalo.")]
        [Range(0f, 1f)] public float roundRoomChance = 0.5f;

        [Header("Decoración")]
        [Tooltip("Metros cuadrados de sala por cada escombro suelto (más bajo = más denso). " +
                 "Las estructuras (columnas, ruinas, anillos) van aparte, por plantilla.")]
        public float decorAreaPerProp = 550f;
        [Tooltip("Pocos a propósito: el interés de la sala lo dan las estructuras y, más adelante, las mecánicas de mapa.")]
        public int maxDecorPerRoom = 4;

        [Header("Pasillos")]
        public float corridorWidth = 4f;
        public float corridorRockSpacing = 1.6f;

        [Header("Puertas")]
        public float doorHeight = 3f;

        [Header("Enemigos")]
        public GameObject enemyPrefab;
        public DifficultyConfig difficulty;
        public Vector2Int spawnPointsPerRoom = new Vector2Int(6, 10);
        [Tooltip("Multiplica la oleada base del DifficultyConfig. La sala final usa el doble.")]
        public float waveSizeMultiplier = 2f;

        [Header("Nidos de monstruos (estilo Gauntlet)")]
        [Tooltip("Probabilidad de que una sala (no inicial ni final) tenga nidos en vez de una oleada.")]
        [Range(0f, 1f)] public float nestRoomChance = 0.5f;
        public Vector2Int nestsPerRoom = new Vector2Int(2, 3);
        [Tooltip("Nidos extra en la sala final, además de su oleada.")]
        public int finalRoomNests = 2;
        public float nestHealth = 150f;
        public float nestSpawnInterval = 3f;
        public int nestMaxAlive = 4;
        [Tooltip("Distancia mínima entre nidos de una misma sala.")]
        public float nestMinSpacing = 10f;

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
