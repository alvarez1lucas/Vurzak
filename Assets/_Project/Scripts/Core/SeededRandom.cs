using UnityEngine;

namespace Game.Core
{
    /// Azar con semilla propia: la misma semilla da siempre la misma secuencia,
    /// sin importar qué otros scripts usen UnityEngine.Random.
    /// Es lo que permite niveles fijos (semilla guardada en el nivel), desafíos semanales
    /// (otra semilla) y que en red todos generen el mismo mapa recibiendo solo un número.
    /// Algoritmo propio (xorshift128) para no depender de la implementación de .NET o Unity.
    public sealed class SeededRandom
    {
        private uint x, y, z, w;

        public int Seed { get; }

        public SeededRandom(int seed)
        {
            Seed = seed;
            uint s = (uint)seed;
            x = SplitMix(ref s);
            y = SplitMix(ref s);
            z = SplitMix(ref s);
            w = SplitMix(ref s);
            if ((x | y | z | w) == 0) w = 1; // xorshift no admite estado en cero
        }

        /// Semilla nueva al azar (para partidas aleatorias). Nunca devuelve 0.
        public static int NewSeed() => new System.Random().Next(1, int.MaxValue);

        /// [0, 1)
        public float Value => (NextUInt() >> 8) * (1f / 16777216f);

        /// [min, max) como UnityEngine.Random.Range(int, int).
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(NextUInt() % (uint)(max - min));
        }

        /// [min, max]
        public float Range(float min, float max) => min + Value * (max - min);

        public Vector2 InsideUnitCircle()
        {
            float angle = Value * Mathf.PI * 2f;
            float radius = Mathf.Sqrt(Value);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        public T Pick<T>(T[] items) => items[Range(0, items.Length)];

        private uint NextUInt()
        {
            uint t = x ^ (x << 11);
            x = y; y = z; z = w;
            w = w ^ (w >> 19) ^ t ^ (t >> 8);
            return w;
        }

        private static uint SplitMix(ref uint state)
        {
            state += 0x9E3779B9u;
            uint r = state;
            r = (r ^ (r >> 16)) * 0x85EBCA6Bu;
            r = (r ^ (r >> 13)) * 0xC2B2AE35u;
            return r ^ (r >> 16);
        }
    }
}
