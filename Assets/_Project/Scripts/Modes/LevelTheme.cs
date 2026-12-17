using UnityEngine;

namespace Game.Modes
{
    /// Estética de un nivel: materiales y prefabs. Varios niveles (y los semanales) pueden compartir un tema.
    [CreateAssetMenu(menuName = "Game/Level Theme")]
    public class LevelTheme : ScriptableObject
    {
        public string displayName = "Cavernas";

        [Header("Salas")]
        public Material floorMaterial;
        public GameObject[] wallRockPrefabs;
        [Tooltip("Rocas, columnas, ruinas para el interior. Si está vacío usa las rocas de pared.")]
        public GameObject[] decorPrefabs;

        [Header("Pasillos")]
        [Tooltip("Opcional (ej. PathSegment). Si está vacío se usa un cubo con el material del piso.")]
        public GameObject corridorFloorPrefab;

        [Header("Estructuras (columnas, ruinas)")]
        public Material structureMaterial;
        [Tooltip("Opcional: prefab de columna (pivote en la base). Si está vacío se usa un cilindro.")]
        public GameObject columnPrefab;

        [Header("Puertas")]
        public Material doorMaterial;

        [Header("Nidos de monstruos")]
        public Material nestMaterial;

        public GameObject[] DecorOrWalls => decorPrefabs != null && decorPrefabs.Length > 0 ? decorPrefabs : wallRockPrefabs;
    }
}
