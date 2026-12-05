using System;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// src/env/noise.js: the open air's seeded lattice noise (<see cref="Random"/>, <see cref="Value"/>, <see cref="Fbm"/>) and the one small picture of noise every
    /// env shader reads (<see cref="Values"/>, read on the processor by <see cref="At"/>). Doubles where the JS has numbers; the picture is a Float32Array in the JS and a
    /// float[] here. No Unity types: the same code runs under dotnet and in the editor tests.
    /// </summary>
    public static class EnvNoise
    {
        /// <summary>The picture's width in texels (ENV_NOISE_SIZE) and how many lattice cells cross it (ENV_NOISE_CELLS).</summary>
        public const int Size = 256, Cells = 16;

        /// <summary>JS ToInt32 of a number (what Math.imul and the bit operators do to their operands), as the bits.</summary>
        public static uint ToUint32(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double t = Math.Truncate(x);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return (uint)m;
        }

        /// <summary>envRandom(seed): mulberry32. The same land from the same seed.</summary>
        public sealed class Generator
        {
            private uint _state;
            public Generator(double seed) { _state = ToUint32(seed); }

            public double Next()
            {
                unchecked
                {
                    _state = _state + 0x6d2b79f5u;
                    uint t = (_state ^ (_state >> 15)) * (1u | _state);
                    t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                    return (double)(t ^ (t >> 14)) / 4294967296.0;
                }
            }
        }

        public static Generator Random(double seed) => new Generator(seed);

        private static double Hash(double x, double z, double seed)
        {
            unchecked
            {
                uint h = ToUint32(x) * 374761393u ^ ToUint32(z) * 668265263u ^ ToUint32(seed) * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (double)(h ^ (h >> 16)) / 4294967296.0;
            }
        }

        private static double Cell(double ix, double iz, double seed, double wrap)
        {
            if (wrap != 0) return Hash(((ix % wrap) + wrap) % wrap, ((iz % wrap) + wrap) % wrap, seed);
            return Hash(ix, iz, seed);
        }

        /// <summary>envValueNoise(x, z, seed, wrap): smooth lattice noise, 0..1, one lattice cell per unit. `wrap` (cells) makes it tile.</summary>
        public static double Value(double x, double z, double seed, double wrap = 0)
        {
            double x0 = Math.Floor(x);
            double z0 = Math.Floor(z);
            double fx = x - x0;
            double fz = z - z0;
            double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
            double a = Cell(x0, z0, seed, wrap);
            double b = Cell(x0 + 1, z0, seed, wrap);
            double c = Cell(x0, z0 + 1, seed, wrap);
            double d = Cell(x0 + 1, z0 + 1, seed, wrap);
            return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz;
        }

        /// <summary>envFbm(x, z, seed, octaves, ridge, wrap): noise summed over octaves, each twice as fine and half as strong, 0..1; `ridge` folds each octave about its middle.</summary>
        public static double Fbm(double x, double z, double seed, int octaves = 4, bool ridge = false, double wrap = 0)
        {
            double sum = 0;
            double weight = 0.5;
            double total = 0;
            double scale = 1;
            for (int octave = 0; octave < octaves; octave++)
            {
                double n = Value(x * scale + octave * 17.3, z * scale - octave * 9.1, seed + octave * 101, wrap != 0 ? wrap * scale : 0);
                if (ridge)
                {
                    n = 1 - Math.Abs(n * 2 - 1);
                    n *= n;
                }
                sum += n * weight;
                total += weight;
                weight *= 0.5;
                scale *= 2;
            }
            return sum / total;
        }

        private static float[] _values;

        /// <summary>envNoiseValues(): the picture's values, 0..1, four to a texel ([0] smooth noise, [1] another seed, [2] four octaves, [3] four octaves from another seed). Made once.</summary>
        public static float[] Values()
        {
            if (_values != null) return _values;
            var data = new float[Size * Size * 4];
            for (int row = 0; row < Size; row++)
            {
                for (int column = 0; column < Size; column++)
                {
                    double x = ((double)column / Size) * Cells;
                    double z = ((double)row / Size) * Cells;
                    int at = (row * Size + column) * 4;
                    data[at] = (float)Value(x, z, 5, Cells);
                    data[at + 1] = (float)Value(x, z, 71, Cells);
                    data[at + 2] = (float)Fbm(x, z, 13, 4, false, Cells);
                    data[at + 3] = (float)Fbm(x, z, 29, 4, false, Cells);
                }
            }
            _values = data;
            return data;
        }

        /// <summary>The picture as the texture holds it: each value to 8 bits as envNoiseTexture does (Math.round: halves up).</summary>
        public static byte[] Bytes()
        {
            float[] values = Values();
            var bytes = new byte[values.Length];
            for (int i = 0; i < values.Length; i++) bytes[i] = (byte)Math.Floor(Math.Min(1.0, Math.Max(0.0, values[i])) * 255 + 0.5);
            return bytes;
        }

        private static int Wrap(int i) => ((i % Size) + Size) % Size;

        /// <summary>envNoiseAt(u, v, channel): the picture read on the processor as a shader reads it, `u`, `v` in turns of the picture.</summary>
        public static double At(double u, double v, int channel)
        {
            float[] values = Values();
            double x = (u - Math.Floor(u)) * Size - 0.5;
            double z = (v - Math.Floor(v)) * Size - 0.5;
            double xf = Math.Floor(x);
            double zf = Math.Floor(z);
            int x0 = (int)xf;
            int z0 = (int)zf;
            double fx = x - xf;
            double fz = z - zf;
            double a = values[(Wrap(z0) * Size + Wrap(x0)) * 4 + channel];
            double b = values[(Wrap(z0) * Size + Wrap(x0 + 1)) * 4 + channel];
            double c = values[(Wrap(z0 + 1) * Size + Wrap(x0)) * 4 + channel];
            double d = values[(Wrap(z0 + 1) * Size + Wrap(x0 + 1)) * 4 + channel];
            double top = a + (b - a) * fx;
            double bottom = c + (d - c) * fx;
            return top + (bottom - top) * fz;
        }
    }
}
