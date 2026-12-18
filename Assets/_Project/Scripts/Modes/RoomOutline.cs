using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Modes
{
    public enum RoomShape { Rectangle, Circle, Octagon, Organic }

    /// Silueta de una sala vista desde arriba, como un radio por ángulo (todas las formas son
    /// "estrelladas" desde el centro). La usan el piso, las paredes, los spawns y las plantillas.
    ///
    /// Garantías:
    /// - Sobre los ejes (0°, 90°, 180°, 270°) el radio es exactamente halfX / halfZ: ahí llegan los pasillos.
    /// - Nunca sale del rectángulo halfX × halfZ: la sala no invade la celda vecina.
    /// - Orgánica: borde ondulado suave (sin picos) y plano cerca de las puertas.
    public class RoomOutline
    {
        public RoomShape Shape { get; }
        public float HalfX { get; }
        public float HalfZ { get; }

        private const float OctagonCut = 1.45f; // 1 = rombo, 2 = rectángulo
        private readonly float[] amplitudes, frequencies, phases;

        public RoomOutline(RoomShape shape, float halfX, float halfZ, SeededRandom rng)
        {
            Shape = shape;
            HalfX = halfX;
            HalfZ = halfZ;

            if (shape != RoomShape.Organic) return;
            // Tres ondas con frecuencias enteras (así el borde cierra sin salto).
            amplitudes = new float[3];
            frequencies = new float[3];
            phases = new float[3];
            for (int i = 0; i < 3; i++)
            {
                frequencies[i] = rng.Range(3, 7) + i * 2;
                amplitudes[i] = rng.Range(0.04f, 0.09f) / (i + 1);
                phases[i] = rng.Range(0f, Mathf.PI * 2f);
            }
        }

        /// Distancia del centro al borde en ese ángulo (radianes, 0 = +X, π/2 = +Z).
        public float Radius(float angle)
        {
            float c = Mathf.Abs(Mathf.Cos(angle)), s = Mathf.Abs(Mathf.Sin(angle));
            float rect = Mathf.Min(c > 1e-4f ? HalfX / c : float.MaxValue, s > 1e-4f ? HalfZ / s : float.MaxValue);

            switch (Shape)
            {
                case RoomShape.Circle:
                    return Ellipse(c, s);
                case RoomShape.Octagon:
                    return Mathf.Min(rect, OctagonCut / (c / HalfX + s / HalfZ));
                case RoomShape.Organic:
                {
                    float wave = 0f;
                    for (int i = 0; i < amplitudes.Length; i++)
                        wave += amplitudes[i] * Mathf.Sin(frequencies[i] * angle + phases[i]);
                    // sin²(2θ) vale 0 sobre los ejes: el borde queda liso donde están las puertas.
                    float window = Mathf.Pow(Mathf.Sin(2f * angle), 2f);
                    // Un poco más chica que la elipse para que las ondas tengan lugar hacia afuera.
                    float r = Ellipse(c, s) * (1f - 0.06f * window + wave * window);
                    return Mathf.Min(r, rect);
                }
                default:
                    return rect;
            }
        }

        private float Ellipse(float c, float s) => 1f / Mathf.Sqrt(c * c / (HalfX * HalfX) + s * s / (HalfZ * HalfZ));

        /// Radio del borde menos un margen hacia adentro (nunca negativo).
        public float InnerRadius(float angle, float inset) => Mathf.Max(0f, Radius(angle) - inset);

        /// ¿El punto (local a la sala, XZ) está adentro dejando 'margin' metros hasta el borde?
        public bool Contains(Vector3 local, float margin)
        {
            float d = new Vector2(local.x, local.z).magnitude;
            if (d < 1e-3f) return true;
            return d <= Radius(Mathf.Atan2(local.z, local.x)) - margin;
        }

        /// Puntos del borde (locales), recorridos en sentido antihorario visto desde arriba.
        /// Las esquinas del rectángulo y del octógono se incluyen exactas.
        public List<Vector3> Perimeter(float inset, float step = 1f)
        {
            var points = new List<Vector3>();
            if (Shape == RoomShape.Rectangle || Shape == RoomShape.Octagon)
            {
                foreach (var corner in Corners(inset)) points.Add(corner);
                return points;
            }

            // Curvas: ángulos parejos, con resolución según el tamaño.
            float approxPerimeter = Mathf.PI * (HalfX + HalfZ);
            int segments = Mathf.Max(32, Mathf.RoundToInt(approxPerimeter / step));
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.PI * 2f * i / segments;
                float r = InnerRadius(a, inset);
                points.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            return points;
        }

        private IEnumerable<Vector3> Corners(float inset)
        {
            float x = HalfX - inset, z = HalfZ - inset;
            if (Shape == RoomShape.Rectangle)
            {
                yield return new Vector3(x, 0f, -z);
                yield return new Vector3(x, 0f, z);
                yield return new Vector3(-x, 0f, z);
                yield return new Vector3(-x, 0f, -z);
                yield break;
            }

            // Octógono: rectángulo con las esquinas cortadas por |x|/HalfX + |z|/HalfZ = OctagonCut.
            // Con el margen aplicado las rectas se corren hacia adentro de forma pareja.
            float cut = OctagonCut - inset * (1f / HalfX + 1f / HalfZ) * 0.7f;
            float zAtX = (cut - x / HalfX) * HalfZ; // donde la diagonal corta el lado vertical
            float xAtZ = (cut - z / HalfZ) * HalfX; // donde corta el lado horizontal
            var quadrant = new[]
            {
                new Vector3(x, 0f, zAtX),
                new Vector3(xAtZ, 0f, z),
            };
            // Recorrido antihorario por los 4 cuadrantes.
            foreach (var (sx, sz, flip) in new[] { (1f, 1f, false), (-1f, 1f, true), (-1f, -1f, false), (1f, -1f, true) })
            {
                var a = new Vector3(quadrant[0].x * sx, 0f, quadrant[0].z * sz);
                var b = new Vector3(quadrant[1].x * sx, 0f, quadrant[1].z * sz);
                if (flip) { yield return b; yield return a; }
                else { yield return a; yield return b; }
            }
        }

        /// Malla plana del piso (abanico desde el centro), con UV de 0 a 1 sobre el rectángulo de la sala.
        public Mesh BuildFloorMesh()
        {
            var rim = Perimeter(0f, 0.75f);
            var vertices = new Vector3[rim.Count + 1];
            var uvs = new Vector2[rim.Count + 1];
            var triangles = new int[rim.Count * 3];

            vertices[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < rim.Count; i++)
            {
                vertices[i + 1] = rim[i];
                uvs[i + 1] = new Vector2(rim[i].x / (HalfX * 2f) + 0.5f, rim[i].z / (HalfZ * 2f) + 0.5f);
                // El borde va antihorario visto desde arriba: centro, siguiente, actual = cara hacia arriba.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % rim.Count + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = $"Floor_{Shape}" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
