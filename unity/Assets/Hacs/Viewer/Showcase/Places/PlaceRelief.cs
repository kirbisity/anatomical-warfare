using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The relief round a place's fought floor (slice L0 session 2; pure, no Unity): the ground the stage's Unity Terrain is laid from. DESIGN-TERRAIN's layout:
    /// <see cref="Samples"/> samples a side over <see cref="Size"/> metres, one a metre, centred on the floor, so that T3 can later lay the sim's own height field into
    /// the middle. Over the floor and the margin the sim reads (EnvLie: half + margin), the heights are the ground's as given (the sim's lie, or level), to the bit;
    /// beyond, a family's relief (gradient noise, ridges and a rim of hills that hides the horizon's edge) comes in over a blend, then thermal erosion wears it to its
    /// talus. The relief is decoration: the sim never reads it.
    /// </summary>
    public static class PlaceRelief
    {
        /// <summary>The Terrain's heightmap: 513 samples a side over 512 m (Unity's 2^n + 1; one sample a metre, the sim's cell).</summary>
        public const int Samples = 513;
        public const double Size = 512;
        public const double Half = Size / 2;

        /// <summary>A family's relief: how high (m) and how wide (m) its hills, the share of them ridged, how high the rim of hills at the Terrain's edge rises (m), the octaves,
        /// the seed, the blend (m) from the floor's margin to full relief, the talus (degrees) erosion wears slopes to, and its passes.</summary>
        public struct Recipe
        {
            public double Amplitude, Wavelength, Ridge, RimRise, Blend, Talus;
            public int Octaves, Seed, Erosion;
        }

        /// <summary>The recipe of a family (PlaceFamilies' ids): the field's rolling farmland, the dust's low worn mesas, the mist's steep wooded ridges; any other the field's.</summary>
        public static Recipe For(string family)
        {
            switch (family)
            {
                case PlaceFamilies.Dust: return new Recipe { Amplitude = 14, Wavelength = 210, Ridge = 0.55, RimRise = 34, Blend = 70, Talus = 33, Octaves = 5, Seed = 61, Erosion = 24 };
                case PlaceFamilies.Mist: return new Recipe { Amplitude = 30, Wavelength = 150, Ridge = 0.7, RimRise = 52, Blend = 50, Talus = 38, Octaves = 5, Seed = 17, Erosion = 16 };
                default: return new Recipe { Amplitude = 18, Wavelength = 240, Ridge = 0.25, RimRise = 30, Blend = 60, Talus = 26, Octaves = 5, Seed = 5, Erosion = 20 };
            }
        }

        /// <summary>The metres east and north of the floor's middle of sample (<paramref name="i"/>, <paramref name="j"/>).</summary>
        public static double X(int i) => -Half + i * (Size / (Samples - 1));

        /// <summary>
        /// The relief's weight at (x, z): 0 over the floor and the margin the sim reads (|x| &lt;= halfX + margin, |z| &lt;= halfZ + margin), rising as a smoothstep to 1 over
        /// <paramref name="blend"/> metres beyond (the distance to that rectangle).
        /// </summary>
        public static double Weight(double x, double z, double halfX, double halfZ, double margin, double blend)
        {
            double dx = Math.Max(0, Math.Abs(x) - (halfX + margin)), dz = Math.Max(0, Math.Abs(z) - (halfZ + margin));
            double d = Math.Sqrt(dx * dx + dz * dz);
            if (d <= 0) return 0;
            double t = Math.Min(1, d / Math.Max(1e-6, blend));
            return t * t * (3 - 2 * t);
        }

        /// <summary>The family's relief at (x, z) before its weight: hills (gradient noise, a share ridged) and the rim's hills toward the Terrain's edge.</summary>
        public static double Relief(double x, double z, Recipe r)
        {
            double u = x / r.Wavelength, v = z / r.Wavelength;
            // (a little domain warp, so the hills do not line up on the noise's grid)
            double wu = u + 0.35 * Noise(u * 0.5 + 11.3, v * 0.5 - 4.7, r.Seed + 7), wv = v + 0.35 * Noise(u * 0.5 - 8.1, v * 0.5 + 2.9, r.Seed + 13);
            double sum = 0, ridged = 0, amp = 1, norm = 0, freq = 1;
            for (int o = 0; o < r.Octaves; o++)
            {
                double n = Noise(wu * freq, wv * freq, r.Seed + o * 101);
                sum += amp * n;
                // (ridges where the noise crosses 0; centred, k^2 being about 0.55 on the mean, so ridged hills do not lift the whole land above its rim)
                double k = 1 - Math.Abs(n);
                ridged += amp * 2 * (k * k - 0.55);
                norm += amp;
                amp *= 0.5;
                freq *= 2.03;
            }
            double hills = ((1 - r.Ridge) * sum + r.Ridge * ridged) / norm;
            double edge = Math.Max(Math.Abs(x), Math.Abs(z));
            double rimT = Math.Min(1, Math.Max(0, (edge - (Half - 120)) / 110));
            // (the rim's height varies along it, 0.6 to 1 of its rise: the noise is about -1 to 1 about 0)
            double rim = r.RimRise * rimT * rimT * (3 - 2 * rimT) * (0.8 + 0.2 * Noise(x / 90, z / 90, r.Seed + 29));
            return r.Amplitude * hills + rim;
        }

        /// <summary>
        /// The Terrain's heights (m; row j, column i at [j * Samples + i], x = <see cref="X"/>(i), z = X(j)): <paramref name="ground"/> (the sim's lie, the source's land, or
        /// level) plus the relief at its weight, worn by <see cref="Recipe.Erosion"/> passes of thermal erosion where the weight is above 0 (each cell's share of a pass its
        /// weight), so that over the floor and its margin the heights are the ground's exactly.
        /// </summary>
        public static double[] Heights(Func<double, double, double> ground, double halfX, double halfZ, double margin, Recipe r)
        {
            int n = Samples;
            var h = new double[n * n];
            var w = new double[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = X(i), z = X(j);
                    double weight = Weight(x, z, halfX, halfZ, margin, r.Blend);
                    w[j * n + i] = weight;
                    h[j * n + i] = ground(x, z) + (weight > 0 ? weight * Relief(x, z, r) : 0);
                }
            Erode(h, w, n, Math.Tan(r.Talus * Math.PI / 180) * (Size / (n - 1)), r.Erosion);
            return h;
        }

        /// <summary>
        /// Thermal erosion: where a cell stands above a neighbour by more than <paramref name="talus"/> (m per sample), half the excess slides down to it, times both cells'
        /// weights; a cell of weight 0 neither gives nor takes. Material is kept (what leaves one cell lands on the other).
        /// </summary>
        public static void Erode(double[] h, double[] w, int n, double talus, int passes)
        {
            var delta = new double[h.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                Array.Clear(delta, 0, delta.Length);
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int a = j * n + i;
                        if (w[a] <= 0) continue;
                        if (i + 1 < n) Slide(h, w, delta, a, a + 1, talus);
                        if (j + 1 < n) Slide(h, w, delta, a, a + n, talus);
                    }
                for (int k = 0; k < h.Length; k++) h[k] += delta[k];
            }
        }

        private static void Slide(double[] h, double[] w, double[] delta, int a, int b, double talus)
        {
            if (w[b] <= 0) return;
            double d = h[a] - h[b];
            double excess = Math.Abs(d) - talus;
            if (excess <= 0) return;
            // (a quarter each way: a cell has four neighbours, so no pass overshoots)
            double move = 0.25 * excess * Math.Min(w[a], w[b]) * Math.Sign(d);
            delta[a] -= move;
            delta[b] += move;
        }

        /// <summary>2D gradient noise (Perlin's, quintic fade), about -1 to 1, the same for a seed on every machine (an integer hash, no tables).</summary>
        public static double Noise(double x, double y, int seed)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y);
            int ix = (int)fx, iy = (int)fy;
            double tx = x - fx, ty = y - fy;
            double a = Dot(ix, iy, tx, ty, seed), b = Dot(ix + 1, iy, tx - 1, ty, seed), c = Dot(ix, iy + 1, tx, ty - 1, seed), d = Dot(ix + 1, iy + 1, tx - 1, ty - 1, seed);
            double u = tx * tx * tx * (tx * (tx * 6 - 15) + 10), v = ty * ty * ty * (ty * (ty * 6 - 15) + 10);
            return 1.41 * (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v);
        }

        private static double Dot(int ix, int iy, double dx, double dy, int seed)
        {
            uint hash = (uint)ix * 0x8da6b343u ^ (uint)iy * 0xd8163841u ^ (uint)seed * 0xcb1ab31fu;
            hash ^= hash >> 15; hash *= 0x2c1b3c6du; hash ^= hash >> 12; hash *= 0x297a2d39u; hash ^= hash >> 15;
            double angle = (hash & 0xffff) / 65536.0 * 2 * Math.PI;
            return Math.Cos(angle) * dx + Math.Sin(angle) * dy;
        }
    }
}
