using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The relief round a place's fought floor (slice L0; pure, no Unity): the ground its stage's two Unity Terrains are laid from. The near one is DESIGN-TERRAIN's:
    /// one sample a metre, centred on the floor, so that T3 can later lay the sim's own height field into the middle, over a grid sized by the floor
    /// (<see cref="NearFor"/>: today's floors all take <see cref="Samples"/> over <see cref="Size"/> m; a larger floor a larger grid, never capped); the far one
    /// (16 m a sample, <see cref="FarFor"/>: <see cref="FarSamples"/> over <see cref="FarSize"/> m, or wider round a larger near one) carries the land to the
    /// source's reach (ENV.terrain.reach, 9 km), its ridges and mountains. Over the floor and the margin the sim reads (EnvLie: half + margin), the heights are the ground's as given (the sim's lie), to
    /// the bit. Beyond, a place with a land of its own (the source's PLACE_ENV terrain: its swells, ridges, scarps, mountains and fall) is that land: the family adds
    /// only its erosion (thermal, to the family's talus). A place without one (a town, a hall, a coast) is level ground with its family's hills (gradient noise, a
    /// share ridged) blended in from the margin. The relief is decoration: the sim never reads it.
    /// </summary>
    public static class PlaceRelief
    {
        /// <summary>A square heightmap centred on the floor's middle: <see cref="Samples"/> a side (2^n + 1, as Unity's are), <see cref="Step"/> m apart.</summary>
        public readonly struct Grid
        {
            public readonly int Samples;
            public readonly double Step;
            public Grid(int samples, double step) { Samples = samples; Step = step; }
            public double Size => Step * (Samples - 1);
            public double Half => Size / 2;
            /// <summary>The metres east and north of the floor's middle of sample <paramref name="i"/>.</summary>
            public double X(int i) => -Half + i * Step;
        }

        /// <summary>The near Terrain's least heightmap: 513 samples a side over 512 m (one sample a metre, the sim's cell); every floor of today takes it.</summary>
        public const int Samples = 513;
        public const double Size = 512;
        public const double Half = Size / 2;

        /// <summary>The far Terrain's least heightmap: 1025 samples over 16,384 m (16 m a sample), centred: the least near one lies over its middle (32 of its cells a side).</summary>
        public const int FarSamples = 1025;
        public const double FarSize = 16384;
        public const double FarHalf = FarSize / 2;
        public const double FarStep = FarSize / (FarSamples - 1);

        /// <summary>The land (m) the near grid keeps round the floor and the margin the sim reads: more than the widest family blend (70 m).</summary>
        public const double Ring = 96;

        /// <summary>The near and far grids' least selves.</summary>
        public static readonly Grid LeastNear = new Grid(Samples, Size / (Samples - 1)), LeastFar = new Grid(FarSamples, FarStep);

        /// <summary>
        /// The near grid for a floor of half sizes (m) and the margin the sim reads: one sample a metre, the least square of 2^n + 1 that holds the floor, the margin and
        /// <see cref="Ring"/> each way (<see cref="LeastNear"/> for every floor of today, a 135 m one included). Not capped: past one Unity Terrain's largest heightmap
        /// (4097) the stage would lay it as tiles of the same heights.
        /// </summary>
        public static Grid NearFor(double halfX, double halfZ, double margin)
        {
            double need = 2 * (Math.Max(halfX, halfZ) + margin + Ring);
            long cells = Samples - 1;
            while (cells * LeastNear.Step < need) cells *= 2;
            return new Grid((int)cells + 1, LeastNear.Step);
        }

        /// <summary>The far grid round a near one: 16 m a sample over the source's reach (<see cref="LeastFar"/>), or, round a near grid wider than a quarter of that,
        /// doubled until the near one lies within its middle quarter.</summary>
        public static Grid FarFor(Grid near)
        {
            long cells = FarSamples - 1;
            while (cells * FarStep < 4 * near.Size) cells *= 2;
            return new Grid((int)cells + 1, FarStep);
        }

        // (the grid of a square heights array: its samples a side, at the given step)
        private static Grid Of(double[] h, double step) => new Grid((int)Math.Round(Math.Sqrt(h.Length)), step);

        /// <summary>How far (m) under the near Terrain the far one's samples inside the near square lie: a crack at the seam shows ground, not sky.</summary>
        public const double Under = 2;

        /// <summary>A family's relief: how high (m) and how wide (m) its hills where a place has no land of its own (0 high: none), the share of them ridged, the octaves,
        /// the seed, the blend (m) from the floor's margin to full relief, the talus (degrees) erosion wears slopes to, and its passes.</summary>
        public struct Recipe
        {
            public double Amplitude, Wavelength, Ridge, Blend, Talus;
            public int Octaves, Seed, Erosion;
        }

        /// <summary>The recipe of a family (PlaceFamilies' ids): the field's rolling farmland, the dust's low worn mesas, the mist's steep wooded ridges; any other the field's.
        /// <paramref name="ownLand"/>: the place has the source's land, which is its relief: the family's hills are none, its erosion kept.</summary>
        public static Recipe For(string family, bool ownLand = false)
        {
            Recipe r;
            switch (family)
            {
                case PlaceFamilies.Dust: r = new Recipe { Amplitude = 14, Wavelength = 210, Ridge = 0.55, Blend = 70, Talus = 33, Octaves = 5, Seed = 61, Erosion = 24 }; break;
                case PlaceFamilies.Mist: r = new Recipe { Amplitude = 30, Wavelength = 150, Ridge = 0.7, Blend = 50, Talus = 38, Octaves = 5, Seed = 17, Erosion = 16 }; break;
                default: r = new Recipe { Amplitude = 18, Wavelength = 240, Ridge = 0.25, Blend = 60, Talus = 26, Octaves = 5, Seed = 5, Erosion = 20 }; break;
            }
            if (ownLand) r.Amplitude = 0;
            return r;
        }

        /// <summary>The metres east and north of the floor's middle of the least near grid's sample <paramref name="i"/>.</summary>
        public static double X(int i) => LeastNear.X(i);

        /// <summary>The metres east and north of the floor's middle of the least far grid's sample <paramref name="i"/>.</summary>
        public static double FarX(int i) => LeastFar.X(i);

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

        /// <summary>The family's hills at (x, z) before their weight (gradient noise, a share ridged); 0 where the recipe has none.</summary>
        public static double Relief(double x, double z, Recipe r)
        {
            if (r.Amplitude == 0) return 0;
            double u = x / r.Wavelength, v = z / r.Wavelength;
            // (a little domain warp, so the hills do not line up on the noise's grid)
            double wu = u + 0.35 * Noise(u * 0.5 + 11.3, v * 0.5 - 4.7, r.Seed + 7), wv = v + 0.35 * Noise(u * 0.5 - 8.1, v * 0.5 + 2.9, r.Seed + 13);
            double sum = 0, ridged = 0, amp = 1, norm = 0, freq = 1;
            for (int o = 0; o < r.Octaves; o++)
            {
                double n = Noise(wu * freq, wv * freq, r.Seed + o * 101);
                sum += amp * n;
                // (ridges where the noise crosses 0; centred, k^2 being about 0.55 on the mean, so ridged hills do not lift the whole land)
                double k = 1 - Math.Abs(n);
                ridged += amp * 2 * (k * k - 0.55);
                norm += amp;
                amp *= 0.5;
                freq *= 2.03;
            }
            return r.Amplitude * ((1 - r.Ridge) * sum + r.Ridge * ridged) / norm;
        }

        /// <summary>
        /// The near Terrain's heights over the floor's grid (<see cref="NearFor"/>; m; row j, column i at [j * samples + i], x = grid.X(i), z = grid.X(j)): <paramref name="ground"/> (the sim's lie and the source's
        /// land, or level) plus the family's hills at their weight, worn by <see cref="Recipe.Erosion"/> passes of thermal erosion where the weight is above 0 (each cell's
        /// share of a pass its weight), so that over the floor and its margin the heights are the ground's exactly. Its edge is then laid straight between every 16 m
        /// (<see cref="SeamEdge"/>), the far Terrain's edge there.
        /// </summary>
        public static double[] Heights(Func<double, double, double> ground, double halfX, double halfZ, double margin, Recipe r)
        {
            Grid grid = NearFor(halfX, halfZ, margin);
            int n = grid.Samples;
            var h = new double[n * n];
            var w = new double[n * n];
            // (each sample is its own: the rows on every core, the same heights)
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i), z = grid.X(j);
                    double weight = Weight(x, z, halfX, halfZ, margin, r.Blend);
                    w[j * n + i] = weight;
                    h[j * n + i] = ground(x, z) + (weight > 0 ? weight * Relief(x, z, r) : 0);
                }
            });
            Erode(h, w, n, Math.Tan(r.Talus * Math.PI / 180) * grid.Step, r.Erosion);
            SeamEdge(h);
            return h;
        }

        /// <summary>
        /// The near Terrain's edge samples laid on the straight line between its samples every <see cref="FarStep"/> m (which are the far Terrain's samples there), so the two
        /// Terrains' edges are the same line. The floor never reaches the edge (the grid keeps <see cref="Ring"/> m beyond its margin).
        /// </summary>
        public static void SeamEdge(double[] h)
        {
            Grid grid = Of(h, LeastNear.Step);
            int n = grid.Samples, every = (int)Math.Round(FarStep / grid.Step);
            for (int side = 0; side < 4; side++)
                for (int k = 0; k < n - 1; k++)
                {
                    int k0 = k / every * every, k1 = Math.Min(n - 1, k0 + every);
                    double t = (k - k0) / (double)(k1 - k0);
                    int a = At(side, k0), b = At(side, k1), c = At(side, k);
                    h[c] = h[a] + (h[b] - h[a]) * t;
                }
            int At(int side, int k) => side == 0 ? k : side == 1 ? (n - 1) * n + k : side == 2 ? k * n : k * n + n - 1;
        }

        /// <summary>
        /// The far Terrain's heights over the far grid round the near one (<see cref="FarFor"/>; row j, column i at [j * samples + i], x = grid.X(i)): beyond the near square, <paramref name="ground"/> plus the family's hills
        /// in full, worn by erosion; on the near square's edge, the near Terrain's own heights (<paramref name="near"/>, the same points); inside it, the near heights there
        /// less <see cref="Under"/> (the near Terrain is drawn over them).
        /// </summary>
        public static double[] FarHeights(Func<double, double, double> ground, double[] near, Recipe r)
        {
            Grid nearGrid = Of(near, LeastNear.Step), grid = FarFor(nearGrid);
            int n = grid.Samples, every = (int)Math.Round(FarStep / nearGrid.Step);
            int from = (int)Math.Round((grid.Half - nearGrid.Half) / FarStep), to = (int)Math.Round((grid.Half + nearGrid.Half) / FarStep);
            var h = new double[n * n];
            var w = new double[n * n];
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int a = j * n + i;
                    if (i >= from && i <= to && j >= from && j <= to)
                    {
                        bool edge = i == from || i == to || j == from || j == to;
                        h[a] = near[(j - from) * every * nearGrid.Samples + (i - from) * every] - (edge ? 0 : Under);
                        continue;
                    }
                    double x = grid.X(i), z = grid.X(j);
                    w[a] = 1;
                    h[a] = ground(x, z) + Relief(x, z, r);
                }
            });
            Erode(h, w, n, Math.Tan(r.Talus * Math.PI / 180) * FarStep, r.Erosion);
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
