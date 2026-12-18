using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Game.Core;
using Game.Gameplay;

namespace Game.Modes
{
    /// Arma un nivel completo a partir de un LevelDefinition: salas en una grilla unidas por pasillos rectos.
    /// Reutiliza los demás generadores: BoundaryRockGenerator (paredes con huecos para las puertas),
    /// SplinePathGenerator (pasillos), Scatter/ObstaclePatternGenerator (decoración),
    /// EnemySpawner + DungeonRoom + RoomDoor (la sala se cierra al entrar y se abre al limpiarla).
    ///
    /// Todo el azar sale de un SeededRandom: misma definición + misma semilla = mismo mapa exacto.
    /// En juego lo usa GameBootstrap; en el editor: clic derecho en el componente > "Generate Level".
    /// No rotar ni escalar este objeto.
    [RequireComponent(typeof(NavMeshSurface))]
    public class LevelGenerator : MonoBehaviour
    {
        [SerializeField] private LevelDefinition definition;
        [Tooltip("Distinto de 0 reemplaza la semilla de la definición (para probar variantes).")]
        [SerializeField] private int seedOverride = 0;
        [Tooltip("Semilla del último mapa generado. Copiala a la definición para fijar un mapa que te gustó.")]
        [SerializeField] private int lastSeed;

        [Header("Jugador (opcional)")]
        [Tooltip("Si se asigna, se mueve al centro de la sala inicial.")]
        [SerializeField] private Transform player;

        private const string ContainerName = "Level_Generated";
        private const string PlayerSpawnName = "PlayerSpawn";
        private const float FloorThickness = 0.2f;

        private static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        // Estado de la generación en curso.
        private LevelDefinition def;
        private LevelTheme theme;
        private SeededRandom rng;
        private bool authority = true;
        private readonly List<DungeonRoom> dungeonRooms = new List<DungeonRoom>();

        /// Punto de aparición del jugador en el último nivel generado.
        public Transform PlayerSpawn => transform.Find(ContainerName + "/" + PlayerSpawnName);
        public int LastSeed => lastSeed;
        /// Salas con encuentros, en orden de generación (mismo orden en todas las máquinas).
        public IReadOnlyList<DungeonRoom> DungeonRooms => dungeonRooms;

        /// Nido como objeto de red (lo crea Vurzak > Configurar red). Sin red se arma uno local.
        private const string NetworkNestResource = "Net/Nest";

        private class Room
        {
            public Vector2Int Cell;
            public Vector3 Center;
            public float HalfX, HalfZ;
            public RoomOutline Outline;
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

            var spawn = PlayerSpawn;
            if (spawn != null) AssignRespawnPoint(spawn);
        }

        [ContextMenu("Generate Level")]
        public void Generate()
        {
            if (definition == null)
            {
                Debug.LogWarning("LevelGenerator: falta asignar un LevelDefinition.", this);
                return;
            }
            int seed = seedOverride != 0 ? seedOverride : definition.seed;
            Generate(definition, seed);
        }

        /// Genera el nivel. seed 0 = semilla aleatoria. Devuelve false si la definición es inválida.
        /// withAuthority = false (cliente en red): misma geometría y puertas, pero sin enemigos ni nidos
        /// (esos los crea el servidor y llegan por red). Las decisiones al azar se toman igual en los dos
        /// casos para que la secuencia de la semilla no se desfase y el mapa salga idéntico.
        public bool Generate(LevelDefinition levelDefinition, int seed, bool withAuthority = true)
        {
            authority = withAuthority;
            dungeonRooms.Clear();
            string problem = levelDefinition != null ? levelDefinition.Validate() : "falta el LevelDefinition.";
            if (problem != null)
            {
                Debug.LogWarning($"LevelGenerator: {problem}", this);
                return false;
            }

            definition = levelDefinition;
            def = levelDefinition;
            theme = levelDefinition.theme;
            lastSeed = seed != 0 ? seed : SeededRandom.NewSeed();
            rng = new SeededRandom(lastSeed);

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

            Debug.Log($"[LevelGenerator] '{def.displayName}': {rooms.Count} salas, {links.Count} pasillos " +
                      $"(seed {lastSeed}). Sala final: {rooms[finalIndex].Root.name}", this);
            return true;
        }

        // ---------- Distribución ----------

        private List<Room> PlaceRooms(out List<Vector2Int> links)
        {
            int target = Mathf.Clamp(def.roomCount, 1, def.gridSize.x * def.gridSize.y);
            var rooms = new List<Room>();
            var byCell = new Dictionary<Vector2Int, int>();
            links = new List<Vector2Int>();

            var startCell = new Vector2Int(rng.Range(0, def.gridSize.x), rng.Range(0, def.gridSize.y));
            AddRoom(rooms, byCell, startCell);

            // Crecimiento aleatorio: cada sala nueva sale de una ya existente, así todo queda conectado.
            int attempts = 0;
            while (rooms.Count < target && attempts++ < 2000)
            {
                var from = rooms[rng.Range(0, rooms.Count)].Cell;
                var cell = from + rng.Pick(Directions);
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
                    if (linked.Contains(pair) || rng.Value >= def.loopChance) continue;
                    links.Add(pair);
                    linked.Add(pair); linked.Add(new Vector2Int(pair.y, pair.x));
                }
            }
            return rooms;
        }

        private void AddRoom(List<Room> rooms, Dictionary<Vector2Int, int> byCell, Vector2Int cell)
        {
            float width = Mathf.Round(rng.Range(def.roomSizeRange.x, def.roomSizeRange.y));
            float depth = Mathf.Round(rng.Range(def.roomSizeRange.x, def.roomSizeRange.y));

            var shape = def.roomShapes != null && def.roomShapes.Length > 0 ? rng.Pick(def.roomShapes) : RoomShape.Rectangle;
            // Las redondas a veces son círculos parejos (arena) y a veces óvalos (sala alargada).
            if (shape != RoomShape.Rectangle && rng.Value < def.roundRoomChance)
                width = depth = Mathf.Max(width, depth);

            byCell[cell] = rooms.Count;
            rooms.Add(new Room
            {
                Cell = cell,
                Center = transform.position + new Vector3(cell.x * def.cellSize, 0f, cell.y * def.cellSize),
                HalfX = width * 0.5f,
                HalfZ = depth * 0.5f,
                Outline = new RoomOutline(shape, width * 0.5f, depth * 0.5f, rng),
            });
        }

        private bool InsideGrid(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < def.gridSize.x && c.y < def.gridSize.y;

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
            string name = $"Room_{index:00}_{room.Outline.Shape}" + (tag != null ? "_" + tag : "");
            room.Root = new GameObject(name).transform;
            room.Root.SetParent(container, false);
            room.Root.position = room.Center;

            GameObject floor;
            if (room.Outline.Shape == RoomShape.Rectangle)
            {
                floor = CreateBlock("Floor", room.Root, room.Center + Vector3.down * (FloorThickness * 0.5f),
                                    Quaternion.identity, new Vector3(room.HalfX * 2f, FloorThickness, room.HalfZ * 2f),
                                    theme.floorMaterial);
            }
            else
            {
                // Piso con la silueta exacta de la sala (malla plana generada).
                floor = new GameObject("Floor");
                floor.transform.SetParent(room.Root, false);
                var mesh = room.Outline.BuildFloorMesh();
                floor.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = floor.AddComponent<MeshRenderer>();
                if (theme.floorMaterial != null) renderer.sharedMaterial = theme.floorMaterial;
                floor.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            SetGroundLayer(floor);
        }

        private void FinishRoom(Room room, bool isStart, bool isFinal)
        {
            float exitWidth = def.corridorWidth + 2f;

            // Las rocas del borde siguen la silueta de la sala, a edgeInset del borde del piso.
            var loop = room.Outline.Perimeter(def.edgeInset, step: 1.5f);
            for (int i = 0; i < loop.Count; i++) loop[i] += room.Center;
            var walls = room.Root.gameObject.AddComponent<BoundaryRockGenerator>();
            walls.ConfigureLoop(loop.ToArray(), theme.wallRockPrefabs, room.Exits.ToArray(), exitWidth);
            walls.Generate(rng);

            // Primero las estructuras (columnas, ruinas, anillos): marcan lo ocupado.
            // Después los spawns y unos pocos escombros, esquivando todo eso.
            var layout = new RoomLayoutBuilder(room.Root, room.Center, room.Outline, WallInset, rng, theme);
            layout.Build(isStart);
            var footprints = new List<Vector4>(layout.Footprints);

            var spawnPoints = isStart ? new List<Transform>() : CreateSpawnPoints(room, isFinal, footprints);
            Decorate(room, spawnPoints, footprints, isStart);

            // En un cliente la lista queda vacía (los encuentros viven en el servidor), pero el conteo
            // dice igual si la sala tiene encuentros, para armar sus puertas y su lógica.
            var encounters = new List<RoomEncounter>();
            int encounterCount = isStart || def.enemyPrefab == null
                ? 0
                : CreateEncounters(room, spawnPoints, isFinal, encounters);

            // Sin encuentros (ej. la sala inicial) no hay DungeonRoom que abra las puertas: se quitan.
            if (encounterCount == 0)
            {
                foreach (var door in room.Doors) DestroyImmediate(door.gameObject);
                room.Doors.Clear();
                return;
            }

            // El trigger va en un hijo aparte para poder excluirlo del NavMesh sin excluir el piso.
            var logic = new GameObject("RoomLogic");
            logic.transform.SetParent(room.Root, false);
            var trigger = logic.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            // Más chico que la sala: el jugador tiene que estar bien adentro antes de que se cierren las puertas.
            float margin = def.edgeInset + 2.5f;
            trigger.size = new Vector3(room.HalfX * 2f - margin * 2f, 4f, room.HalfZ * 2f - margin * 2f);
            trigger.center = Vector3.up * 2f;
            IgnoreInNavMesh(logic);

            var dungeonRoom = logic.AddComponent<DungeonRoom>();
            dungeonRoom.Configure(encounters.ToArray(), room.Doors.ToArray(), lockWhenEntered: true);
            dungeonRoom.Index = dungeonRooms.Count;
            dungeonRooms.Add(dungeonRoom);
        }

        // ---------- Encuentros ----------

        /// Sala normal: oleada de enemigos sueltos o nidos a romper (al azar con la semilla).
        /// Sala final: oleada doble + nidos.
        /// Devuelve cuántos encuentros tiene la sala; con autoridad además los crea en 'encounters'.
        private int CreateEncounters(Room room, List<Transform> spawnPoints, bool isFinal, List<RoomEncounter> encounters)
        {
            // Primero todas las decisiones al azar, iguales con o sin autoridad (no desfasar la semilla).
            bool nestRoom = !isFinal && rng.Value < def.nestRoomChance;
            int nestCount = isFinal ? def.finalRoomNests
                          : nestRoom ? rng.Range(def.nestsPerRoom.x, def.nestsPerRoom.y + 1)
                          : 0;
            var nestPositions = PickNestPositions(spawnPoints, nestCount);
            int total = (nestRoom ? 0 : 1) + nestPositions.Count;
            if (!authority) return total;

            var root = new GameObject("Encounters");
            root.transform.SetParent(room.Root, false);

            // Los enemigos de una sala trabada van por el jugador aunque aparezcan en la otra punta.
            float alertRange = new Vector2(room.HalfX, room.HalfZ).magnitude * 2f;

            if (!nestRoom)
            {
                var wave = root.AddComponent<EnemySpawner>();
                float size = def.waveSizeMultiplier * (isFinal ? 2f : 1f);
                wave.Configure(def.enemyPrefab, spawnPoints.ToArray(), def.difficulty, spawnAtStart: false, size, alertRange);
                encounters.Add(wave);
            }

            foreach (var position in nestPositions)
                encounters.Add(CreateNest(root.transform, position, alertRange));

            return total;
        }

        /// Elige puntos de spawn separados entre sí (ya están fuera del centro y lejos de las puertas).
        private List<Vector3> PickNestPositions(List<Transform> spawnPoints, int count)
        {
            var chosen = new List<Vector3>();
            foreach (var point in spawnPoints)
            {
                if (chosen.Count >= count) break;
                bool tooClose = false;
                foreach (var other in chosen)
                    if (FlatDistance(point.position, other) < def.nestMinSpacing) { tooClose = true; break; }
                if (!tooClose) chosen.Add(point.position);
            }
            return chosen;
        }

        private MonsterNest CreateNest(Transform parent, Vector3 floorPosition, float alertRange)
        {
            const float radius = 0.8f, halfHeight = 1.2f;

            // En red el nido es un objeto de red que crea el servidor (los clientes lo reciben con su vida).
            // Va sin padre: un objeto de red no puede colgar de uno común.
            var networkPrefab = IsNetworkServer ? Resources.Load<GameObject>(NetworkNestResource) : null;
            if (networkPrefab != null)
            {
                var spawned = Instantiate(networkPrefab, floorPosition + Vector3.up * halfHeight, Quaternion.identity);
                spawned.name = $"Nest_{parent.parent.name}";
                if (theme.nestMaterial != null) spawned.GetComponent<Renderer>().sharedMaterial = theme.nestMaterial;
                spawned.GetComponent<StatBlock>().SetBase(StatType.MaxHealth, def.nestHealth); // Health sube con ella
                var networkNest = spawned.GetComponent<MonsterNest>();
                networkNest.Configure(def.enemyPrefab, def.difficulty, def.nestSpawnInterval, def.nestMaxAlive, alertRange);
                spawned.GetComponent<Unity.Netcode.NetworkObject>().Spawn(destroyWithScene: true);
                return networkNest;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Nest";
            go.transform.SetParent(parent, false);
            go.transform.position = floorPosition + Vector3.up * halfHeight;
            go.transform.localScale = new Vector3(radius * 2f, halfHeight, radius * 2f);
            if (theme.nestMaterial != null) go.GetComponent<Renderer>().sharedMaterial = theme.nestMaterial;

            // StatBlock antes que Health: Health lee la vida máxima al despertar.
            var stats = go.AddComponent<StatBlock>();
            stats.SetBase(StatType.MaxHealth, def.nestHealth);
            go.AddComponent<Health>();
            go.AddComponent<TeamMember>().Team = TeamId.Monsters;
            go.AddComponent<HitFlash>();
            go.AddComponent<SimpleHealthBar>();

            // Bloquea el paso mientras existe (carving) y lo libera al romperse; no se hornea en el NavMesh.
            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.carving = true;
            IgnoreInNavMesh(go);

            var nest = go.AddComponent<MonsterNest>();
            nest.Configure(def.enemyPrefab, def.difficulty, def.nestSpawnInterval, def.nestMaxAlive, alertRange);
            return nest;
        }

        private List<Transform> CreateSpawnPoints(Room room, bool isFinal, List<Vector4> footprints)
        {
            var parent = new GameObject("SpawnPoints").transform;
            parent.SetParent(room.Root, false);

            int count = rng.Range(def.spawnPointsPerRoom.x, def.spawnPointsPerRoom.y + 1) + (isFinal ? 2 : 0);
            float hx = InnerHalfX(room);
            float hz = InnerHalfZ(room);
            var points = new List<Transform>();

            for (int attempt = 0; points.Count < count && attempt < count * 40; attempt++)
            {
                var pos = room.Center + new Vector3(rng.Range(-hx, hx), 0f, rng.Range(-hz, hz));
                if (!room.Outline.Contains(pos - room.Center, WallInset + 1f)) continue; // fuera de la silueta
                if (IsNear(pos, room.Exits, 5f) || IsNear(pos, points, 2.5f)) continue;
                // Ni dentro ni pegado a una estructura (un nido ahí taparía el paso).
                if (IsInsideFootprint(pos, footprints, 1.5f)) continue;

                var point = new GameObject($"SP_{points.Count}").transform;
                point.SetParent(parent, false);
                point.position = pos;
                points.Add(point);
            }
            return points;
        }

        /// Pocos escombros sueltos, fuera de las estructuras, las puertas, los spawns y los ejes puerta-centro.
        private void Decorate(Room room, List<Transform> keepClear, List<Vector4> footprints, bool isStart)
        {
            float innerX = InnerHalfX(room) * 2f;
            float innerZ = InnerHalfZ(room) * 2f;
            float areaPerProp = def.decorAreaPerProp * (isStart ? 2f : 1f); // la inicial, más despejada
            int count = Mathf.Min(Mathf.RoundToInt(innerX * innerZ / areaPerProp), def.maxDecorPerRoom);
            if (count <= 0) return;

            var clear = new List<Transform>(room.Exits);
            clear.AddRange(keepClear);

            // Zonas bloqueadas: estructuras + una hilera de círculos sobre cada eje puerta-centro.
            var blocked = new List<Vector4>(footprints);
            blocked.Add(new Vector4(room.Center.x, room.Center.y, room.Center.z, 4f));
            foreach (var exit in room.Exits)
            {
                for (float t = 0.15f; t < 1f; t += 0.15f)
                {
                    Vector3 p = Vector3.Lerp(room.Center, exit.position, t);
                    blocked.Add(new Vector4(p.x, p.y, p.z, 3f));
                }
            }

            var decor = new GameObject("Decor");
            decor.transform.SetParent(room.Root, false);
            decor.transform.position = room.Center;

            var scatter = decor.AddComponent<ScatterPatternGenerator>();
            scatter.Configure(theme.DecorOrWalls, new Vector2(innerX, innerZ), count, 5f, clear.ToArray(), 3.5f);
            scatter.SetBlockedAreas(blocked.ToArray());
            var outline = room.Outline;
            Vector3 roomCenter = room.Center;
            scatter.SetAllowedArea(world => outline.Contains(world - roomCenter, WallInset + 1f));
            scatter.Generate(rng);
        }

        // ---------- Pasillos y puertas ----------

        private void CreateCorridor(Transform parent, Room a, Room b)
        {
            Vector3 dir = (b.Center - a.Center).normalized; // siempre sobre X o Z: salas vecinas en la grilla
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            float halfA = alongX ? a.HalfX : a.HalfZ;
            float halfB = alongX ? b.HalfX : b.HalfZ;

            // El pasillo entra medio metro en cada sala: en las salas curvas el borde del piso se aleja
            // a los costados de la puerta y así no queda ninguna rendija entre piso y pasillo.
            const float overlap = 0.5f;
            Vector3 doorA = a.Center + dir * (halfA - overlap);
            Vector3 doorB = b.Center - dir * (halfB - overlap);

            AddExit(a, a.Center + dir * (halfA - def.edgeInset), dir);
            AddExit(b, b.Center - dir * (halfB - def.edgeInset), -dir);

            var corridor = new GameObject($"Corridor_{a.Root.name}_{b.Root.name}").transform;
            corridor.SetParent(parent, false);

            // El piso del pasillo queda 1 cm debajo del de las salas para que no parpadee donde se pisan.
            var floorPrefab = theme.corridorFloorPrefab;
            float prefabHeight = floorPrefab != null ? floorPrefab.transform.localScale.y : FloorThickness;
            Vector3 sink = Vector3.down * (prefabHeight * 0.5f + 0.01f);

            var wpA = new GameObject("WP_A").transform;
            wpA.SetParent(corridor, false);
            wpA.position = doorA + sink;
            var wpB = new GameObject("WP_B").transform;
            wpB.SetParent(corridor, false);
            wpB.position = doorB + sink;

            var path = corridor.gameObject.AddComponent<SplinePathGenerator>();
            path.Configure(new[] { wpA, wpB }, def.corridorWidth, floorPrefab, theme.wallRockPrefabs, def.corridorRockSpacing);
            path.Generate(rng);

            if (floorPrefab == null)
            {
                float length = Vector3.Distance(doorA, doorB);
                CreateBlock("Floor", corridor, (doorA + doorB) * 0.5f + sink, Quaternion.LookRotation(dir),
                            new Vector3(def.corridorWidth, FloorThickness, length), theme.floorMaterial);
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
            var door = CreateBlock($"Door_{room.Doors.Count}", doors, position + Vector3.up * (def.doorHeight * 0.5f),
                                   Quaternion.LookRotation(outward),
                                   new Vector3(def.corridorWidth + 2f, def.doorHeight, 0.6f), theme.doorMaterial);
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

        private static bool IsNetworkServer
        {
            get
            {
                var net = Unity.Netcode.NetworkManager.Singleton;
                return net != null && net.IsListening && net.IsServer;
            }
        }

        /// Franja junto al borde que no se usa (rocas de la pared + un margen para caminar).
        private float WallInset => def.edgeInset + 2f;

        /// Medio lado utilizable de la sala sobre los ejes (sin la franja de las paredes).
        private float InnerHalfX(Room room) => room.HalfX - WallInset;
        private float InnerHalfZ(Room room) => room.HalfZ - WallInset;

        private static bool IsInsideFootprint(Vector3 pos, List<Vector4> footprints, float margin)
        {
            foreach (var f in footprints)
                if (FlatDistance(pos, new Vector3(f.x, f.y, f.z)) < f.w + margin) return true;
            return false;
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
            if (definition == null) return;
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.5f);
            for (int x = 0; x < definition.gridSize.x; x++)
                for (int y = 0; y < definition.gridSize.y; y++)
                {
                    Vector3 c = transform.position + new Vector3(x * definition.cellSize, 0f, y * definition.cellSize);
                    Gizmos.DrawWireCube(c, new Vector3(definition.roomSizeRange.y, 0.1f, definition.roomSizeRange.y));
                }
        }
    }
}
