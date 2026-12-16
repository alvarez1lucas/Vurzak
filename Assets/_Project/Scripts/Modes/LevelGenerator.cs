using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using Game.Gameplay;

namespace Game.Modes
{
    /// Arma un nivel completo: salas en una grilla unidas por pasillos rectos.
    /// Reutiliza los demás generadores: BoundaryRockGenerator (paredes con huecos para las puertas),
    /// SplinePathGenerator (pasillos), Scatter/ObstaclePatternGenerator (decoración),
    /// EnemySpawner + DungeonRoom + RoomDoor (la sala se cierra al entrar y se abre al limpiarla).
    /// Uso: clic derecho en el componente > "Generate Level". No rotar ni escalar este objeto.
    [RequireComponent(typeof(NavMeshSurface))]
    public class LevelGenerator : MonoBehaviour
    {
        [Header("Distribución")]
        [SerializeField] private int roomCount = 8;
        [SerializeField] private Vector2Int gridSize = new Vector2Int(4, 3);
        [Tooltip("Distancia entre centros de salas vecinas. Debe superar el tamaño máximo de sala + 4.")]
        [SerializeField] private float cellSize = 34f;
        [SerializeField] private Vector2 roomSizeRange = new Vector2(16f, 24f);
        [Tooltip("Probabilidad de unir dos salas vecinas que el árbol no unió (genera caminos alternativos).")]
        [Range(0f, 1f)] [SerializeField] private float loopChance = 0.15f;
        [Tooltip("0 = aleatorio cada vez. Copiá 'Last Seed' acá para repetir un nivel que te gustó.")]
        [SerializeField] private int seed = 0;
        [SerializeField] private int lastSeed;

        [Header("Salas")]
        [SerializeField] private Material floorMaterial;
        [SerializeField] private GameObject[] wallRockPrefabs;
        [Tooltip("Rocas, columnas, ruinas para el interior. Si está vacío usa las rocas de pared.")]
        [SerializeField] private GameObject[] decorPrefabs;
        [SerializeField] private float edgeInset = 1f;

        [Header("Pasillos")]
        [SerializeField] private float corridorWidth = 4f;
        [Tooltip("Opcional (ej. PathSegment). Si está vacío se usa un cubo con el material del piso.")]
        [SerializeField] private GameObject corridorFloorPrefab;
        [SerializeField] private float corridorRockSpacing = 1.6f;

        [Header("Puertas")]
        [SerializeField] private Material doorMaterial;
        [SerializeField] private float doorHeight = 3f;

        [Header("Enemigos")]
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private DifficultyConfig difficulty;
        [SerializeField] private Vector2Int spawnPointsPerRoom = new Vector2Int(3, 5);

        [Header("Jugador (opcional)")]
        [Tooltip("Si se asigna, se mueve al centro de la sala inicial.")]
        [SerializeField] private Transform player;

        private const string ContainerName = "Level_Generated";
        private const string PlayerSpawnName = "PlayerSpawn";
        private const float FloorThickness = 0.2f;
        private const float CenterShapeScale = 0.4f; // radio de la figura central / medio lado interior

        private static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        private class Room
        {
            public Vector2Int Cell;
            public Vector3 Center;
            public float HalfX, HalfZ;
            public Transform Root;
            public readonly List<Transform> Exits = new List<Transform>();
            public readonly List<RoomDoor> Doors = new List<RoomDoor>();
        }

        private void Start()
        {
            // El NavMesh horneado en el editor sin guardar no sobrevive al recargar la escena:
            // si falta, se hornea al arrancar (antes de que aparezca cualquier enemigo).
            var surface = GetComponent<NavMeshSurface>();
            if (surface.navMeshData == null && transform.Find(ContainerName) != null)
                surface.BuildNavMesh();

            var spawn = transform.Find(ContainerName + "/" + PlayerSpawnName);
            if (spawn != null) AssignRespawnPoint(spawn);
        }

        [ContextMenu("Generate Level")]
        public void Generate()
        {
            if (wallRockPrefabs == null || wallRockPrefabs.Length == 0)
            {
                Debug.LogWarning("LevelGenerator: falta asignar al menos un prefab de roca para las paredes.", this);
                return;
            }
            if (cellSize < roomSizeRange.y + 4f)
            {
                Debug.LogWarning($"LevelGenerator: cellSize ({cellSize}) debe ser al menos el tamaño máximo de sala + 4 " +
                                 $"({roomSizeRange.y + 4f}) para que entren los pasillos.", this);
                return;
            }

            lastSeed = seed != 0 ? seed : Random.Range(1, int.MaxValue);
            Random.InitState(lastSeed);

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            var rooms = PlaceRooms(out var links);
            int finalIndex = FindFarthestRoom(rooms.Count, links);

            for (int i = 0; i < rooms.Count; i++)
                CreateRoomShell(container, rooms[i], i, i == 0 ? "Start" : i == finalIndex ? "Final" : null);

            var corridors = new GameObject("Corridors").transform;
            corridors.SetParent(container, false);
            foreach (var link in links)
                CreateCorridor(corridors, rooms[link.x], rooms[link.y]);

            // Con las salidas ya conocidas se pueden levantar las paredes y poblar cada sala.
            for (int i = 0; i < rooms.Count; i++)
                FinishRoom(rooms[i], isStart: i == 0, isFinal: i == finalIndex);

            PlacePlayerSpawn(container, rooms[0]);
            ConfigureNavMesh();
            GeneratorUtils.MarkSceneDirty(gameObject);

            Debug.Log($"[LevelGenerator] {rooms.Count} salas, {links.Count} pasillos (seed {lastSeed}). " +
                      "Sala final: " + rooms[finalIndex].Root.name, this);
        }

        // ---------- Distribución ----------

        private List<Room> PlaceRooms(out List<Vector2Int> links)
        {
            int target = Mathf.Clamp(roomCount, 1, gridSize.x * gridSize.y);
            var rooms = new List<Room>();
            var byCell = new Dictionary<Vector2Int, int>();
            links = new List<Vector2Int>();

            var startCell = new Vector2Int(Random.Range(0, gridSize.x), Random.Range(0, gridSize.y));
            AddRoom(rooms, byCell, startCell);

            // Crecimiento aleatorio: cada sala nueva sale de una ya existente, así todo queda conectado.
            int attempts = 0;
            while (rooms.Count < target && attempts++ < 2000)
            {
                var from = rooms[Random.Range(0, rooms.Count)].Cell;
                var cell = from + Directions[Random.Range(0, Directions.Length)];
                if (!InsideGrid(cell) || byCell.ContainsKey(cell)) continue;

                AddRoom(rooms, byCell, cell);
                links.Add(new Vector2Int(byCell[from], byCell[cell]));
            }

            // Algunos atajos extra entre vecinos para que no sea siempre un árbol.
            var linked = new HashSet<Vector2Int>();
            foreach (var l in links) { linked.Add(l); linked.Add(new Vector2Int(l.y, l.x)); }
            foreach (var room in rooms)
            {
                foreach (var dir in new[] { Vector2Int.right, Vector2Int.up })
                {
                    if (!byCell.TryGetValue(room.Cell + dir, out int other)) continue;
                    var pair = new Vector2Int(byCell[room.Cell], other);
                    if (linked.Contains(pair) || Random.value >= loopChance) continue;
                    links.Add(pair);
                    linked.Add(pair); linked.Add(new Vector2Int(pair.y, pair.x));
                }
            }
            return rooms;
        }

        private void AddRoom(List<Room> rooms, Dictionary<Vector2Int, int> byCell, Vector2Int cell)
        {
            float width = Mathf.Round(Random.Range(roomSizeRange.x, roomSizeRange.y));
            float depth = Mathf.Round(Random.Range(roomSizeRange.x, roomSizeRange.y));
            byCell[cell] = rooms.Count;
            rooms.Add(new Room
            {
                Cell = cell,
                Center = transform.position + new Vector3(cell.x * cellSize, 0f, cell.y * cellSize),
                HalfX = width * 0.5f,
                HalfZ = depth * 0.5f,
            });
        }

        private bool InsideGrid(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < gridSize.x && c.y < gridSize.y;

        /// La sala final es la más lejana (en pasillos) de la inicial.
        private static int FindFarthestRoom(int count, List<Vector2Int> links)
        {
            var dist = new int[count];
            for (int i = 0; i < count; i++) dist[i] = -1;
            dist[0] = 0;
            var queue = new Queue<int>();
            queue.Enqueue(0);
            int farthest = 0;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                if (dist[current] > dist[farthest]) farthest = current;
                foreach (var l in links)
                {
                    int next = l.x == current ? l.y : l.y == current ? l.x : -1;
                    if (next < 0 || dist[next] >= 0) continue;
                    dist[next] = dist[current] + 1;
                    queue.Enqueue(next);
                }
            }
            return farthest;
        }

        // ---------- Salas ----------

        private void CreateRoomShell(Transform container, Room room, int index, string tag)
        {
            string name = $"Room_{index:00}" + (tag != null ? "_" + tag : "");
            room.Root = new GameObject(name).transform;
            room.Root.SetParent(container, false);
            room.Root.position = room.Center;

            var floor = CreateBlock("Floor", room.Root, room.Center + Vector3.down * (FloorThickness * 0.5f),
                                    Quaternion.identity, new Vector3(room.HalfX * 2f, FloorThickness, room.HalfZ * 2f),
                                    floorMaterial);
            SetGroundLayer(floor);
        }

        private void FinishRoom(Room room, bool isStart, bool isFinal)
        {
            float exitWidth = corridorWidth + 2f;

            var walls = room.Root.gameObject.AddComponent<BoundaryRockGenerator>();
            walls.Configure(room.Root.Find("Floor").GetComponent<Renderer>(), wallRockPrefabs,
                            room.Exits.ToArray(), exitWidth);
            walls.Generate();

            var spawnPoints = isStart ? new List<Transform>() : CreateSpawnPoints(room, isFinal);
            Decorate(room, spawnPoints, isStart);

            if (isStart || enemyPrefab == null) return; // la sala inicial no tiene enemigos ni puertas que se traben

            var spawnerGO = new GameObject("Spawner");
            spawnerGO.transform.SetParent(room.Root, false);
            var spawners = new List<EnemySpawner> { AddSpawner(spawnerGO, spawnPoints) };
            if (isFinal) spawners.Add(AddSpawner(spawnerGO, spawnPoints)); // la sala final trae una oleada doble

            // El trigger va en un hijo aparte para poder excluirlo del NavMesh sin excluir el piso.
            var logic = new GameObject("RoomLogic");
            logic.transform.SetParent(room.Root, false);
            var trigger = logic.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            // Más chico que la sala: el jugador tiene que estar bien adentro antes de que se cierren las puertas.
            float margin = edgeInset + 2.5f;
            trigger.size = new Vector3(room.HalfX * 2f - margin * 2f, 4f, room.HalfZ * 2f - margin * 2f);
            trigger.center = Vector3.up * 2f;
            IgnoreInNavMesh(logic);

            var dungeonRoom = logic.AddComponent<DungeonRoom>();
            dungeonRoom.Configure(spawners.ToArray(), room.Doors.ToArray(), lockWhenEntered: true);
        }

        private EnemySpawner AddSpawner(GameObject host, List<Transform> points)
        {
            var spawner = host.AddComponent<EnemySpawner>();
            spawner.Configure(enemyPrefab, points.ToArray(), difficulty, spawnAtStart: false);
            return spawner;
        }

        private List<Transform> CreateSpawnPoints(Room room, bool isFinal)
        {
            var parent = new GameObject("SpawnPoints").transform;
            parent.SetParent(room.Root, false);

            int count = Random.Range(spawnPointsPerRoom.x, spawnPointsPerRoom.y + 1) + (isFinal ? 2 : 0);
            float hx = room.HalfX - edgeInset - 2f;
            float hz = room.HalfZ - edgeInset - 2f;
            var points = new List<Transform>();

            for (int attempt = 0; points.Count < count && attempt < count * 30; attempt++)
            {
                var pos = room.Center + new Vector3(Random.Range(-hx, hx), 0f, Random.Range(-hz, hz));
                if (IsNear(pos, room.Exits, 5f) || IsNear(pos, points, 2.5f)) continue;
                if (FlatDistance(pos, room.Center) < CenterClearRadius(room)) continue; // el centro es para la decoración

                var point = new GameObject($"SP_{points.Count}").transform;
                point.SetParent(parent, false);
                point.position = pos;
                points.Add(point);
            }
            return points;
        }

        private void Decorate(Room room, List<Transform> keepClear, bool isStart)
        {
            var prefabs = decorPrefabs != null && decorPrefabs.Length > 0 ? decorPrefabs : wallRockPrefabs;
            var clear = new List<Transform>(room.Exits);
            clear.AddRange(keepClear);

            var decor = new GameObject("Decor");
            decor.transform.SetParent(room.Root, false);
            decor.transform.position = room.Center;

            float innerX = (room.HalfX - edgeInset - 2f) * 2f;
            float innerZ = (room.HalfZ - edgeInset - 2f) * 2f;
            float minHalf = Mathf.Min(innerX, innerZ) * 0.5f;

            // Sala inicial y ~mitad de las demás: escombros dispersos. El resto: una forma en el centro.
            if (isStart || Random.value < 0.5f)
            {
                if (isStart) clear.Add(room.Root); // el centro (spawn del jugador) libre
                var scatter = decor.AddComponent<ScatterPatternGenerator>();
                int count = Mathf.Clamp(Mathf.RoundToInt(innerX * innerZ / (isStart ? 90f : 45f)), 2, 10);
                scatter.Configure(prefabs, new Vector2(innerX, innerZ), count, 4f, clear.ToArray(), 3.5f);
                scatter.Generate();
            }
            else
            {
                var shapes = new[] { ShapePattern.Ring, ShapePattern.Circle, ShapePattern.Cross, ShapePattern.Arc };
                var shape = shapes[Random.Range(0, shapes.Length)];
                var pattern = decor.AddComponent<ObstaclePatternGenerator>();
                pattern.Configure(prefabs, shape, shape == ShapePattern.Ring ? 14 : 8,
                                  minHalf * CenterShapeScale, entrances: 4, entranceWidth: 45f);
                pattern.Generate();
            }
        }

        // ---------- Pasillos y puertas ----------

        private void CreateCorridor(Transform parent, Room a, Room b)
        {
            Vector3 dir = (b.Center - a.Center).normalized; // siempre sobre X o Z: salas vecinas en la grilla
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            float halfA = alongX ? a.HalfX : a.HalfZ;
            float halfB = alongX ? b.HalfX : b.HalfZ;

            Vector3 doorA = a.Center + dir * halfA;
            Vector3 doorB = b.Center - dir * halfB;

            AddExit(a, a.Center + dir * (halfA - edgeInset), dir);
            AddExit(b, b.Center - dir * (halfB - edgeInset), -dir);

            var corridor = new GameObject($"Corridor_{a.Root.name}_{b.Root.name}").transform;
            corridor.SetParent(parent, false);

            // El piso del pasillo queda 1 cm debajo del de las salas para que no parpadee donde se pisan.
            float prefabHeight = corridorFloorPrefab != null ? corridorFloorPrefab.transform.localScale.y : FloorThickness;
            Vector3 sink = Vector3.down * (prefabHeight * 0.5f + 0.01f);

            var wpA = new GameObject("WP_A").transform;
            wpA.SetParent(corridor, false);
            wpA.position = doorA + sink;
            var wpB = new GameObject("WP_B").transform;
            wpB.SetParent(corridor, false);
            wpB.position = doorB + sink;

            var path = corridor.gameObject.AddComponent<SplinePathGenerator>();
            path.Configure(new[] { wpA, wpB }, corridorWidth, corridorFloorPrefab, wallRockPrefabs, corridorRockSpacing);
            path.Generate();

            if (corridorFloorPrefab == null)
            {
                float length = Vector3.Distance(doorA, doorB);
                CreateBlock("Floor", corridor, (doorA + doorB) * 0.5f + sink, Quaternion.LookRotation(dir),
                            new Vector3(corridorWidth, FloorThickness, length), floorMaterial);
            }
            SetGroundLayer(corridor.gameObject, includeChildren: true, skipName: "Edges");
        }

        private void AddExit(Room room, Vector3 position, Vector3 outward)
        {
            var exits = GetOrCreateChild(room.Root, "Exits");
            var marker = new GameObject($"Exit_{room.Exits.Count}").transform;
            marker.SetParent(exits, false);
            marker.position = position;
            room.Exits.Add(marker);

            var doors = GetOrCreateChild(room.Root, "Doors");
            var door = CreateBlock($"Door_{room.Doors.Count}", doors, position + Vector3.up * (doorHeight * 0.5f),
                                   Quaternion.LookRotation(outward),
                                   new Vector3(corridorWidth + 2f, doorHeight, 0.6f), doorMaterial);
            IgnoreInNavMesh(door); // horneado con la puerta "abierta"; abierta o cerrada la bloquea su collider
            room.Doors.Add(door.AddComponent<RoomDoor>());
        }

        // ---------- Jugador y NavMesh ----------

        private void PlacePlayerSpawn(Transform container, Room start)
        {
            var spawn = new GameObject(PlayerSpawnName).transform;
            spawn.SetParent(container, false);
            spawn.position = start.Center;

            if (player != null)
                player.position = new Vector3(start.Center.x, player.position.y, start.Center.z);

            // En edición se asigna en Start al dar Play; si se regenera en Play, se asigna ya.
            if (Application.isPlaying) AssignRespawnPoint(spawn);
        }

        /// El respawn apunta a la sala inicial del nivel generado (no a un punto viejo de la escena).
        private void AssignRespawnPoint(Transform spawn)
        {
            PlayerRespawn respawn = null;
            if (player != null) player.TryGetComponent(out respawn);
            if (respawn == null) respawn = FindAnyObjectByType<PlayerRespawn>();
            if (respawn != null) respawn.SetRespawnPoint(spawn);
        }

        private void ConfigureNavMesh()
        {
            var surface = GetComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.navMeshData = null; // el viejo ya no coincide; se rehornea al dar Play (o con "Bake")
        }

        // ---------- Helpers ----------

        private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Quaternion rotation,
                                              Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static void IgnoreInNavMesh(GameObject go) => go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

        // Capa "Ground" para que el apuntado con mouse (PlayerInputReader.groundMask) pegue en pisos y pasillos.
        private static void SetGroundLayer(GameObject go, bool includeChildren = false, string skipName = null)
        {
            int layer = LayerMask.NameToLayer("Ground");
            if (layer < 0) return;
            go.layer = layer;
            if (!includeChildren) return;
            foreach (Transform child in go.transform)
                if (child.name != skipName) SetGroundLayer(child.gameObject, true, skipName);
        }

        private static Transform GetOrCreateChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private float CenterClearRadius(Room room)
        {
            float minHalf = Mathf.Min(room.HalfX, room.HalfZ) - edgeInset - 2f;
            return minHalf * CenterShapeScale + 2f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private static bool IsNear(Vector3 pos, List<Transform> others, float distance)
        {
            foreach (var t in others)
                if (t != null && FlatDistance(pos, t.position) < distance) return true;
            return false;
        }

        [ContextMenu("Clear Level")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
            GeneratorUtils.MarkSceneDirty(gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.5f);
            for (int x = 0; x < gridSize.x; x++)
                for (int y = 0; y < gridSize.y; y++)
                {
                    Vector3 c = transform.position + new Vector3(x * cellSize, 0f, y * cellSize);
                    Gizmos.DrawWireCube(c, new Vector3(roomSizeRange.y, 0.1f, roomSizeRange.y));
                }
        }
    }
}
