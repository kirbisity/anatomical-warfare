using System;
using UnityEngine;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The shared noise picture of the open air (src/env/noise.js envValueNoise, envFbm, envNoiseValues; noisetexture.js), ported for the cloud sheet, the gusts and the
    /// grain every env shader reads: 256 x 256 texels, four channels (single noise, the same from another seed, four octaves, four octaves from another seed), 16 lattice
    /// cells across, tiling. The processor-side lattice noise (envValueNoise, envFbm) is here for the terrain slice to use; this slice reads only the picture.
    /// </summary>
    public static class AirNoise
    {
        public const int Size = 256, Cells = 16;

        private static float[] _values;
        private static Texture2D _texture;

        /// <summary>JS ToInt32 of a double (Math.imul's arguments).</summary>
        private static int ToInt32(double d) => unchecked((int)(long)d);

        private static double Hash(double x, double z, double seed)
        {
            unchecked
            {
                int h = ToInt32(x) * 374761393 ^ ToInt32(z) * 668265263 ^ ToInt32(seed) * 2147483647;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
            }
        }

        /// <summary>Smooth lattice noise, 0..1, one lattice cell per unit; <paramref name="wrap"/> (cells) makes it tile (noise.js envValueNoise).</summary>
        public static double ValueNoise(double x, double z, double seed, double wrap = 0)
        {
            double x0 = Math.Floor(x), z0 = Math.Floor(z);
            double fx = x - x0, fz = z - z0;
            double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
            double a = At(x0, z0, seed, wrap), b = At(x0 + 1, z0, seed, wrap), c = At(x0, z0 + 1, seed, wrap), d = At(x0 + 1, z0 + 1, seed, wrap);
            return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz;
        }

        private static double At(double ix, double iz, double seed, double wrap) =>
            wrap != 0 ? Hash(((ix % wrap) + wrap) % wrap, ((iz % wrap) + wrap) % wrap, seed) : Hash(ix, iz, seed);

        /// <summary>Noise summed over octaves, each twice as fine and half as strong, 0..1 (noise.js envFbm).</summary>
        public static double Fbm(double x, double z, double seed, int octaves = 4, bool ridge = false, double wrap = 0)
        {
            double sum = 0, weight = 0.5, total = 0, scale = 1;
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

        /// <summary>The picture's values, 0..1, four to a texel, a row at a time from v = 0 (noise.js envNoiseValues; the JS's Float32Array).</summary>
        public static float[] Values()
        {
            if (_values != null) return _values;
            var data = new float[Size * Size * 4];
            for (int row = 0; row < Size; row++)
            {
                for (int column = 0; column < Size; column++)
                {
                    double x = (double)column / Size * Cells, z = (double)row / Size * Cells;
                    int at = (row * Size + column) * 4;
                    data[at] = (float)ValueNoise(x, z, 5, Cells);
                    data[at + 1] = (float)ValueNoise(x, z, 71, Cells);
                    data[at + 2] = (float)Fbm(x, z, 13, 4, false, Cells);
                    data[at + 3] = (float)Fbm(x, z, 29, 4, false, Cells);
                }
            }
            _values = data;
            return data;
        }

        /// <summary>The picture as the 8-bit bytes the page's texture holds (noisetexture.js: Math.round(clamp(v) * 255)).</summary>
        public static byte[] Bytes()
        {
            float[] values = Values();
            var bytes = new byte[values.Length];
            for (int i = 0; i < values.Length; i++) bytes[i] = (byte)Math.Floor(Math.Min(1.0, Math.Max(0.0, values[i])) * 255 + 0.5);
            return bytes;
        }

        /// <summary>The picture read on the processor as a shader reads it (noise.js envNoiseAt): u, v in turns of the picture, channel 0..3.</summary>
        public static double At(double u, double v, int channel)
        {
            float[] values = Values();
            double x = (u - Math.Floor(u)) * Size - 0.5, z = (v - Math.Floor(v)) * Size - 0.5;
            double x0 = Math.Floor(x), z0 = Math.Floor(z), fx = x - x0, fz = z - z0;
            double Tex(double ix, double iz) => values[((((int)iz % Size) + Size) % Size * Size + (((int)ix % Size) + Size) % Size) * 4 + channel];
            double top = Tex(x0, z0) + (Tex(x0 + 1, z0) - Tex(x0, z0)) * fx;
            double bottom = Tex(x0, z0 + 1) + (Tex(x0 + 1, z0 + 1) - Tex(x0, z0 + 1)) * fx;
            return top + (bottom - top) * fz;
        }

        /// <summary>The picture as a texture (made once): RGBA 8 bit, repeating, mip-mapped, trilinear, not sRGB.</summary>
        public static Texture2D Texture()
        {
            if (_texture != null) return _texture;
            byte[] bytes = Bytes();
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = "uEnvNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 1 };
            texture.SetPixelData(bytes, 0);
            texture.Apply(true, false);
            _texture = texture;
            return texture;
        }
    }
}
