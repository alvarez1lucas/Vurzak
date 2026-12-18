using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    /// Arma el interior de una sala con estructuras ubicadas con sentido (casi siempre simétricas):
    /// columnas, anillos y óvalos huecos con entradas, arcos enfrentados y ruinas de construcciones.
    ///
    /// Reglas:
    /// - Los ejes que van de cada puerta al centro quedan libres (franja de AxisClearance a cada lado).
    /// - Todo lo que se construye queda en Footprints (xyz = centro, w = radio) para que los spawns,
    ///   los nidos y los escombros no caigan encima.
    /// - Todo el azar sale del SeededRandom del nivel: misma semilla, misma sala.
    /// - Respeta la silueta de la sala (RoomOutline): cada forma tiene sus plantillas compatibles
    ///   y ninguna pieza queda fuera del borde.
    public class RoomLayoutBuilder
    {
        public enum Template { Plaza, ColumnHall, Ruins, FacingArcs, Arena, StartPlaza }

        // Plantillas que tienen sentido en cada forma (ej. hileras de columnas en una sala redonda, no).
        private static readonly Template[] RectangleTemplates = { Template.Plaza, Template.ColumnHall, Template.Ruins, Template.FacingArcs };
        private static readonly Template[] OctagonTemplates = { Template.Plaza, Template.ColumnHall, Template.Arena, Template.FacingArcs };
        private static readonly Template[] RoundTemplates = { Template.Plaza, Template.Arena, Template.Ruins, Template.FacingArcs };

        private const float AxisClearance = 3f;  // media franja libre sobre los ejes puerta-centro
        private const float ColumnRadius = 0.6f;
        private const float ColumnHeight = 3.5f;
        private const float WallThickness = 0.7f;
        private const float RockSpacing = 1.7f;  // separación de rocas en anillos y arcos (paredes casi cerradas)
        private const float DoorwayWidth = 3f;   // aberturas: el doble del ancho de un personaje, de sobra

        private readonly Transform root;
        private readonly Vector3 center;
        private readonly RoomOutline outline;
        private readonly float inset;   // franja de las paredes que no se usa
        private readonly float hx, hz;  // medio interior utilizable sobre los ejes
        private readonly SeededRandom rng;
        private readonly LevelTheme theme;
        private readonly GameObject[] rockPrefabs;
        private readonly List<Vector4> footprints = new List<Vector4>();

        public IReadOnlyList<Vector4> Footprints => footprints;
        public Template Chosen { get; private set; }

        public RoomLayoutBuilder(Transform parent, Vector3 roomCenter, RoomOutline roomOutline, float wallInset,
                                 SeededRandom random, LevelTheme levelTheme)
        {
            root = new GameObject("Layout").transform;
            root.SetParent(parent, false);
            root.position = roomCenter;
            center = roomCenter;
            outline = roomOutline;
            inset = wallInset;
            hx = outline.HalfX - inset;
            hz = outline.HalfZ - inset;
            rng = random;
            theme = levelTheme;
            rockPrefabs = levelTheme.DecorOrWalls;
        }

        public void Build(bool isStart)
        {
            var pool = outline.Shape switch
            {
                RoomShape.Rectangle => RectangleTemplates,
                RoomShape.Octagon => OctagonTemplates,
                _ => RoundTemplates,
            };
            Chosen = isStart ? Template.StartPlaza : rng.Pick(pool);
            root.name = $"Layout_{Chosen}";

            switch (Chosen)
            {
                case Template.StartPlaza: StartPlaza(); break;
                case Template.Plaza: Plaza(); break;
                case Template.ColumnHall: ColumnHall(); break;
                case Template.Ruins: Ruins(); break;
                case Template.FacingArcs: FacingArcs(); break;
                case Template.Arena: Arena(); break;
            }
        }

        // ---------- Plantillas ----------

        /// Sala inicial: círculo de columnas alrededor del punto de aparición, sin tapar los ejes.
        private void StartPlaza()
        {
            ColumnRing(Vector3.zero, Mathf.Min(hx, hz) * 0.45f, 8, angleOffset: 22.5f);
        }

        /// Anillo u óvalo hueco en el centro (4 entradas alineadas a las puertas) + columnas en las esquinas.
        private void Plaza()
        {
            float min = Mathf.Min(hx, hz);
            if (rng.Value < 0.5f)
                HollowShape(Vector3.zero, ShapePattern.Ring, min * 0.35f, min * 0.35f);
            else
                HollowShape(Vector3.zero, ShapePattern.Oval, hx * 0.38f, hz * 0.28f);

            foreach (var q in Quadrants(0.72f)) Column(q);
        }

        /// Dos hileras de columnas espejadas a lo largo del eje largo de la sala.
        private void ColumnHall()
        {
            bool alongX = hx >= hz;
            float length = alongX ? hx : hz;   // eje de las hileras
            float across = alongX ? hz : hx;
            float rowOffset = across * rng.Range(0.4f, 0.55f);
            float spacing = rng.Range(4.5f, 6f);

            for (float d = AxisClearance + 1.5f; d <= length * 0.85f; d += spacing)
                foreach (float along in new[] { d, -d })
                    foreach (float side in new[] { rowOffset, -rowOffset })
                        Column(alongX ? new Vector3(along, 0f, side) : new Vector3(side, 0f, along));
        }

        /// Ruinas de construcciones espejadas en cuadrantes opuestos (a veces en los cuatro).
        /// Paredes rotas de alturas distintas, con una entrada mirando al centro.
        private void Ruins()
        {
            const float fraction = 0.55f;
            Vector3 c = Abs(QuadrantPoint(fraction));
            float maxHalfX = Mathf.Min(c.x - AxisClearance, 6f);
            float maxHalfZ = Mathf.Min(c.z - AxisClearance, 6f);
            float halfW = rng.Range(Mathf.Min(3f, maxHalfX), maxHalfX);
            float halfD = rng.Range(Mathf.Min(3f, maxHalfZ), maxHalfZ);
            bool fourCorners = rng.Value < 0.3f;
            bool mainDiagonal = rng.Value < 0.5f;
            // Misma "semilla de forma" para todas las copias: así son espejo una de otra.
            int shapeSeed = rng.Range(1, int.MaxValue);

            // En salas redondas la esquina exterior de la ruina puede tocar el borde: se achica hasta que entre.
            for (int i = 0; i < 12 && !Inside(c + new Vector3(halfW, 0f, halfD), 1.5f); i++)
            {
                halfW *= 0.9f;
                halfD *= 0.9f;
            }
            if (halfW < 2f || halfD < 2f) { Arena(); return; } // no hay lugar para una ruina con sentido

            foreach (var q in Quadrants(fraction))
            {
                bool onMain = Mathf.Sign(q.x) == Mathf.Sign(q.z);
                if (!fourCorners && onMain != mainDiagonal) continue;
                Ruin(q, halfW, halfD, new SeededRandom(shapeSeed), mirrorX: q.x < 0f, mirrorZ: q.z < 0f);
            }

            if (rng.Value < 0.5f) ColumnRing(Vector3.zero, 4f, 6, angleOffset: 30f);
        }

        /// Semicírculos abiertos hacia el centro en cuadrantes opuestos (o los cuatro): se entra y se sale.
        private void FacingArcs()
        {
            const float fraction = 0.55f;
            Vector3 c = Abs(QuadrantPoint(fraction));
            float radius = Mathf.Min(Mathf.Min(c.x, c.z) - AxisClearance, 6f);
            // Que el lomo del arco no se meta en la pared de la sala.
            for (int i = 0; i < 12 && !Inside(c + c.normalized * radius, 1.5f); i++) radius *= 0.9f;
            bool fourCorners = rng.Value < 0.5f;
            bool mainDiagonal = rng.Value < 0.5f;

            foreach (var q in Quadrants(fraction))
            {
                bool onMain = Mathf.Sign(q.x) == Mathf.Sign(q.z);
                if (!fourCorners && onMain != mainDiagonal) continue;
                Arc(q, radius, 210f, openTowards: -q);
            }

            if (rng.Value < 0.5f) Column(Vector3.zero);
        }

        /// Arena: anillo grande de columnas siguiendo la forma de la sala, con un centro despejado
        /// (a veces un monolito). Para pelear en círculo y usar las columnas de cobertura.
        private void Arena()
        {
            int count = rng.Value < 0.5f ? 8 : 12;
            float fraction = rng.Range(0.5f, 0.62f);
            float offset = 180f / count; // ninguna columna sobre los ejes de las puertas
            for (int i = 0; i < count; i++)
            {
                float a = (offset + 360f / count * i) * Mathf.Deg2Rad;
                float r = outline.InnerRadius(a, inset) * fraction;
                Column(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
            }

            if (rng.Value < 0.4f) ColumnRing(Vector3.zero, 2.2f, 4, angleOffset: 45f);
        }

        // ---------- Piezas ----------

        private void Column(Vector3 local)
        {
            if (!Inside(local, ColumnRadius + 1.5f)) return; // hileras recortadas por la forma de la sala
            GameObject go;
            if (theme.columnPrefab != null)
            {
                go = GeneratorUtils.InstantiatePrefab(theme.columnPrefab, root);
                go.transform.localPosition = local;
            }
            else
            {
                go = Block(PrimitiveType.Cylinder, "Column", local + Vector3.up * (ColumnHeight * 0.5f),
                           Quaternion.identity, new Vector3(ColumnRadius * 2f, ColumnHeight * 0.5f, ColumnRadius * 2f));
            }
            AddFootprint(local, ColumnRadius + 0.8f);
        }

        private void ColumnRing(Vector3 local, float radius, int count, float angleOffset)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (angleOffset + 360f / count * i) * Mathf.Deg2Rad;
                Column(local + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
        }

        /// Anillo u óvalo de rocas con 4 entradas alineadas a los ejes (hacia las puertas).
        private void HollowShape(Vector3 local, ShapePattern shape, float radiusX, float radiusZ)
        {
            float perimeter = shape == ShapePattern.Ring
                ? 2f * Mathf.PI * radiusX
                : Mathf.PI * (3f * (radiusX + radiusZ) - Mathf.Sqrt((3f * radiusX + radiusZ) * (radiusX + 3f * radiusZ)));
            int count = Mathf.Max(10, Mathf.RoundToInt(perimeter / RockSpacing));
            float minRadius = Mathf.Min(radiusX, radiusZ);
            float entranceDegrees = Mathf.Max(25f, (DoorwayWidth + 1f) / minRadius * Mathf.Rad2Deg);

            var go = new GameObject($"Hollow{shape}");
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            var pattern = go.AddComponent<ObstaclePatternGenerator>();
            pattern.Configure(rockPrefabs, shape, count, radiusX, radiusZ, 180f, entrances: 4,
                              entranceWidth: entranceDegrees, outward: true);
            pattern.Generate(rng);

            AddFootprint(local, Mathf.Max(radiusX, radiusZ) + 1.5f);
        }

        /// Arco de rocas cuya abertura mira hacia 'openTowards' (dirección local).
        private void Arc(Vector3 local, float radius, float degrees, Vector3 openTowards)
        {
            int count = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * radius * (degrees / 360f) / RockSpacing));

            var go = new GameObject("Arc");
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            // El arco del generador está centrado en +X local: su abertura queda en -X.
            Vector3 back = -openTowards;
            back.y = 0f;
            // Yaw de Unity: girar +X en θ da (cosθ, 0, -sinθ).
            go.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(back.z, back.x) * Mathf.Rad2Deg, 0f);

            var pattern = go.AddComponent<ObstaclePatternGenerator>();
            pattern.Configure(rockPrefabs, ShapePattern.Arc, count, radius, radius, degrees, entrances: 0,
                              entranceWidth: 0f, outward: true);
            pattern.Generate(rng);

            AddFootprint(local, radius + 1.5f);
        }

        /// Ruina rectangular: tramos de pared de ~2 m con alturas distintas, una entrada hacia el centro
        /// de la sala y a veces otra. shapeRng da la forma; mirror la espeja para que las copias sean simétricas.
        private void Ruin(Vector3 local, float halfW, float halfD, SeededRandom shapeRng, bool mirrorX, bool mirrorZ)
        {
            var ruinRoot = new GameObject("Ruin").transform;
            ruinRoot.SetParent(root, false);
            ruinRoot.localPosition = local;

            // Lados en coordenadas "sin espejar": 0 = +X, 1 = -X, 2 = +Z, 3 = -Z.
            // La entrada principal mira al centro de la sala: en el cuadrante (+,+) eso es -X o -Z.
            int mainDoor = shapeRng.Value < 0.5f ? 1 : 3;
            int extraDoor = shapeRng.Value < 0.5f ? shapeRng.Range(0, 4) : -1;
            float doorT = shapeRng.Range(-0.3f, 0.3f); // posición de la entrada a lo largo de su lado

            for (int side = 0; side < 4; side++)
            {
                bool alongZ = side < 2;                       // los lados ±X corren a lo largo de Z
                float sign = side % 2 == 0 ? 1f : -1f;
                float length = alongZ ? halfD * 2f : halfW * 2f;
                float offset = alongZ ? halfW : halfD;
                int chunks = Mathf.Max(1, Mathf.RoundToInt(length / 2f));
                float chunkLength = length / chunks;
                bool hasDoor = side == mainDoor || side == extraDoor;

                for (int c = 0; c < chunks; c++)
                {
                    float along = -length * 0.5f + chunkLength * (c + 0.5f);
                    float height = shapeRng.Range(1.2f, 3f);
                    bool rubble = shapeRng.Value < 0.12f;    // tramo caído: deja un hueco extra
                    // Saca todo tramo que toque el hueco de la entrada: el paso queda de DoorwayWidth o más.
                    if (hasDoor && Mathf.Abs(along - doorT * length) < (DoorwayWidth + chunkLength) * 0.5f) continue;
                    if (rubble) continue;

                    Vector3 p = alongZ ? new Vector3(sign * offset, 0f, along) : new Vector3(along, 0f, sign * offset);
                    if (mirrorX) p.x = -p.x;
                    if (mirrorZ) p.z = -p.z;
                    Vector3 size = alongZ
                        ? new Vector3(WallThickness, height, chunkLength + 0.05f)
                        : new Vector3(chunkLength + 0.05f, height, WallThickness);

                    Block(PrimitiveType.Cube, "Wall", p + Vector3.up * (height * 0.5f), Quaternion.identity, size, ruinRoot);
                }
            }

            AddFootprint(local, Mathf.Sqrt(halfW * halfW + halfD * halfD) + 1f);
        }

        // ---------- Helpers ----------

        /// Punto del cuadrante (+,+) sobre la diagonal de la sala, a 'fraction' del borde interior.
        /// En un rectángulo es (hx, hz) * fraction; en salas redondas queda más cerca del centro.
        private Vector3 QuadrantPoint(float fraction)
        {
            float a = Mathf.Atan2(hz, hx);
            float r = outline.InnerRadius(a, inset) * fraction;
            return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        /// El mismo punto espejado en los cuatro cuadrantes.
        private IEnumerable<Vector3> Quadrants(float fraction)
        {
            Vector3 p = QuadrantPoint(fraction);
            foreach (float sx in new[] { 1f, -1f })
                foreach (float sz in new[] { 1f, -1f })
                    yield return new Vector3(sx * p.x, 0f, sz * p.z);
        }

        private bool Inside(Vector3 local, float margin) => outline.Contains(local, inset + margin);

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private GameObject Block(PrimitiveType type, string name, Vector3 local, Quaternion rotation, Vector3 scale,
                                 Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            if (theme.structureMaterial != null) go.GetComponent<Renderer>().sharedMaterial = theme.structureMaterial;
            return go;
        }

        private void AddFootprint(Vector3 local, float radius)
        {
            Vector3 world = center + local;
            footprints.Add(new Vector4(world.x, world.y, world.z, radius));
        }
    }
}
