using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// The seeded random and the lattice noise the planting reads (src/env/noise.js envRandom, envValueNoise, envFbm), in the JS's order of
    /// operations. Slice L3 needs only these three; slice L2 ports the whole of noise.js (and its shared picture). When both are merged this file
    /// can be dropped for L2's (the signatures are the JS's).
    /// </summary>
    public sealed class EnvRandom
    {
        private uint _state;

        /// <summary>mulberry32 of <c>seed >>> 0</c> (the JS's ToUint32 of the seed, which is always a whole number here).</summary>
        public EnvRandom(double seed) { _state = unchecked((uint)(long)seed); }

        /// <summary>One draw, in [0, 1): <c>((t ^ (t >>> 14)) >>> 0) / 4294967296</c>. All the JS's int32 arithmetic is the same bits as uint's.</summary>
        public double Next()
        {
            unchecked
            {
                _state += 0x6d2b79f5u;
                uint t = (_state ^ (_state >> 15)) * (1u | _state);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    public static class PlantNoise
    {
        private static double Hash(int x, int z, int seed)
        {
            unchecked
            {
                int h = (x * 374761393) ^ (z * 668265263) ^ (seed * 2147483647);
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
            }
        }

        /// <summary>JS ToInt32 of a double that is a whole number (or not): the lattice cell and the seed are always whole.</summary>
        private static int I32(double x) => unchecked((int)(long)x);

        /// <summary>Smooth lattice noise, 0..1, one lattice cell per unit (noise.js envValueNoise). <c>wrap</c> (cells) makes it tile.</summary>
        public static double ValueNoise(double x, double z, double seed, double wrap = 0)
        {
            double x0 = Math.Floor(x);
            double z0 = Math.Floor(z);
            double fx = x - x0;
            double fz = z - z0;
            double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
            int s = I32(seed);
            double a = At(I32(x0), I32(z0), s, wrap);
            double b = At(I32(x0) + 1, I32(z0), s, wrap);
            double c = At(I32(x0), I32(z0) + 1, s, wrap);
            double d = At(I32(x0) + 1, I32(z0) + 1, s, wrap);
            return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz;
        }

        private static double At(int ix, int iz, int seed, double wrap)
        {
            if (wrap == 0) return Hash(ix, iz, seed);
            int w = I32(wrap);
            return Hash(((ix % w) + w) % w, ((iz % w) + w) % w, seed);
        }

        /// <summary>Noise summed over <c>octaves</c>, each twice as fine and half as strong (noise.js envFbm). <c>ridge</c> folds each octave about its middle.</summary>
        public static double Fbm(double x, double z, double seed, int octaves = 4, bool ridge = false, double wrap = 0)
        {
            double sum = 0;
            double weight = 0.5;
            double total = 0;
            double scale = 1;
            for (int octave = 0; octave < octaves; octave++)
            {
                double n = ValueNoise(x * scale + octave * 17.3, z * scale - octave * 9.1, seed + octave * 101, wrap != 0 ? wrap * scale : 0);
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
    }
}
