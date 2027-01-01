using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The giwa town kit's stone (GiwaKit): terraces, worn stairs, balustrades, lanterns, boulders, yard walls, the battered city wall and its gate's block.</summary>
    public static partial class GiwaKit
    {
        /// <summary>A stone terrace, its top at local y 0 and its face down to <paramref name="under"/> below: coursed stone under a pale coping, broken snow on it.</summary>
        public static void Terrace(TownMesh m, TownFrame f, double w, double d, double under, TownStyle st, int detail, string stone = null)
        {
            double cope = Math.Min(0.16, under * 0.5);
            m.Box(stone ?? st.Stone, f, -w / 2 + 0.08, w / 2 - 0.08, -under, -cope, -d / 2 + 0.08, d / 2 - 0.08, 0.6, false, false);
            m.Box(st.Coping, f, -w / 2, w / 2, -cope, 0, -d / 2, d / 2, 0.9, true);
            Snow(m, f, -w / 2, w / 2, -d / 2, d / 2, (x, z) => 0, st, detail, 1.6);
        }

        /// <summary>Broken snow lying on a flat or a slope (<paramref name="at"/>: its height at local x, z), in ragged patches, thicker along the edges.</summary>
        public static void Snow(TownMesh m, TownFrame f, double x0, double x1, double z0, double z1, Func<double, double, double> at, TownStyle st, int detail, double patch)
        {
            if (st.Snow <= 0) return;
            double cell = detail >= 2 ? 0.45 : detail == 1 ? 1.1 : 2.6;
            int nx = Math.Max(1, (int)Math.Round((x1 - x0) / cell)), nz = Math.Max(1, (int)Math.Round((z1 - z0) / cell));
            if (nx * nz > 1200) { double k = Math.Sqrt(nx * nz / 1200.0); nx = Math.Max(1, (int)(nx / k)); nz = Math.Max(1, (int)(nz / k)); }
            int seed = Seed(f, 3, 17);
            bool Lies(int i, int j)
            {
                if (i < 0 || j < 0 || i >= nx || j >= nz) return false;
                P3 p = f.P(x0 + (x1 - x0) * (i + 0.5) / nx, 0, z0 + (z1 - z0) * (j + 0.5) / nz);
                bool edge = nx > 2 && nz > 2 && (i == 0 || j == 0 || i == nx - 1 || j == nz - 1);
                return TownMesh.Broken(p.X, p.Z, patch, seed) < st.Snow * (edge ? 1.25 : 0.95) + (edge ? 0.12 : 0);
            }
            P3 C(double i, double j) { double x = x0 + (x1 - x0) * i / nx, z = z0 + (z1 - z0) * j / nz; return f.P(x, at(x, z) + 0.02 + 0.03 * st.Snow, z); }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (!Lies(i, j)) continue;
                    // (its open sides drawn in, so a patch's edge is ragged and not a grid's)
                    double In(int a, int b, int s) => Lies(a, b) ? 0 : 0.18 + 0.25 * TownMesh.Hash(i * 31 + s, j, seed);
                    double l = In(i - 1, j, 1), r = In(i + 1, j, 2), b0 = In(i, j - 1, 3), t = In(i, j + 1, 4);
                    m.Quad(st.White, C(i + l, j + b0), C(i + 1 - r, j + b0 * 0.6), C(i + 1 - r * 0.6, j + 1 - t), C(i + l * 0.6, j + 1 - t * 0.6), P3.Up, 1, 1, i * cell, j * cell);
                }
        }

        /// <summary>
        /// A flight of worn stone steps, <paramref name="wide"/> m wide, climbing along local +x from x = -<paramref name="run"/> / 2 at y 0: <paramref name="steps"/> treads of
        /// <paramref name="rise"/> each, their edges uneven, snow lying at their backs, cheek stones either side (<paramref name="cheeks"/>).
        /// </summary>
        public static void Stairs(TownMesh m, TownFrame f, double run, double wide, int steps, double rise, TownStyle st, int detail, double under = 0.5, bool cheeks = true)
        {
            double tread = run / steps, hw = wide / 2;
            int seed = Seed(f, 19, 23);
            if (detail == 0) m.Beam(st.Coping, f, -run / 2, run / 2, -under, -under, rise * 0.5, steps * rise, -hw, hw, 0.8);
            else
                for (int k = 0; k < steps; k++)
                {
                    double x0 = -run / 2 + k * tread, top = (k + 1) * rise, x = x0 + 0.02 * TownMesh.Hash(k, seed, 1), low = k == 0 ? -under : top - rise - 0.02;
                    // (each step's nose and its tread, worn a little lower toward the middle of the way)
                    m.Quad(st.Coping, f.P(x, low, -hw), f.P(x, low, hw), f.P(x, top - 0.012, hw), f.P(x, top - 0.012, -hw), f.Way(-1, 0, 0), 0.55, 0.85);
                    foreach (int s in Sides)
                    {
                        m.Quad(st.Coping, f.P(x, top - 0.012, s * hw), f.P(x0 + tread + 0.03, top, s * hw), f.P(x0 + tread + 0.03, top - 0.018, 0), f.P(x, top - 0.03, 0), P3.Up, 0.95, 0.9, k);
                        double h = TownMesh.Hash(k, s, seed);
                        if (st.Snow <= 0 || h > 0.3 + st.Snow) continue;
                        double z1 = s * hw * (0.75 - 0.75 * st.Snow * h);
                        m.Quad(st.White, f.P(x0 + tread * 0.35, top + 0.018, s * hw), f.P(x0 + tread * 0.55, top + 0.012, z1), f.P(x0 + tread, top + 0.05, z1), f.P(x0 + tread, top + 0.06, s * hw), P3.Up);
                    }
                }
            foreach (int s in Sides)
            {
                double over = cheeks ? 0.24 : 0.02;
                m.Beam(st.Stone, f, -run / 2, run / 2, -under, -under, cheeks ? rise * 0.7 : 0, steps * rise + (cheeks ? 0.12 : 0), Math.Min(s * hw, s * (hw + over)), Math.Max(s * hw, s * (hw + over)), 0.65);
            }
        }

        /// <summary>A balustrade from <paramref name="a"/> to <paramref name="b"/> (points at its foot; it climbs with them): round-headed stone posts, a rail and low panels, snow on the rail;
        /// or (<paramref name="timber"/>) a pavilion's thin wooden one.</summary>
        public static void Balustrade(TownMesh m, P3 a, P3 b, TownStyle st, int detail, double high = 0.95, string surface = null, bool timber = false)
        {
            string made = surface ?? st.Coping;
            double length = new P3(b.X - a.X, 0, b.Z - a.Z).Length;
            if (length < 0.6 || detail == 0) return;
            int n = Math.Max(1, (int)Math.Round(length / 1.7));
            double yaw = -Math.Atan2(b.Z - a.Z, b.X - a.X) * 180 / Math.PI, post = timber ? 0.06 : 0.11;
            for (int k = 0; k <= n; k++)
            {
                var f = new TownFrame(P3.Lerp(a, b, k / (double)n), yaw);
                m.Box(made, f, -post, post, -0.15, high, -post, post, 0.7);
                if (!timber) m.Lump(made, f.P(0, high + 0.1, 0), new P3(0.12, 0.17, 0.12), 0, 0, 0, 1, 0.8, detail >= 2 ? 8 : 6, 3, st.White, st.Snow * 0.8, 0.6, true);
            }
            var rail = new List<P3> { a + P3.Up * (high * 0.72), b + P3.Up * (high * 0.72) };
            m.Bar(made, rail, post * 1.3, 0.11, 0.02);
            Dust(m, st, rail, post * 1.3, 0.11, (int)Math.Floor(a.X * 7 + a.Z));
            m.Bar(made, new List<P3> { a + P3.Up * 0.06, b + P3.Up * 0.06 }, post * 1.1, timber ? 0.1 : high * 0.38, 0.05);
        }

        /// <summary>A stone lantern, <paramref name="high"/> m: a stepped foot, a waisted shaft, the fire box and its lamp (<paramref name="lit"/>: it burns), a broad cap under snow, a jewel.</summary>
        public static void Lantern(TownMesh m, TownFrame f, double high, TownStyle st, int detail, bool lit)
        {
            double s = high / 2.3;
            int sides = detail >= 2 ? 8 : 6;
            m.Box(st.Stone, f, -0.42 * s, 0.42 * s, -0.4, 0.16 * s, -0.42 * s, 0.42 * s, 0.6);
            m.Box(st.Stone, f, -0.32 * s, 0.32 * s, 0.16 * s, 0.34 * s, -0.32 * s, 0.32 * s, 0.8);
            m.Pole(st.Stone, f.P(0, 0.34 * s, 0), f.P(0, 0.75 * s, 0), 0.21 * s, 0.14 * s, sides);
            m.Pole(st.Stone, f.P(0, 0.75 * s, 0), f.P(0, 1.1 * s, 0), 0.14 * s, 0.2 * s, sides);
            m.Box(st.Stone, f, -0.31 * s, 0.31 * s, 1.1 * s, 1.22 * s, -0.31 * s, 0.31 * s, 0.9, true);
            m.Box(lit ? st.Lamp : "dark", f, -0.17 * s, 0.17 * s, 1.22 * s, 1.62 * s, -0.17 * s, 0.17 * s, 1, false, false);
            foreach (int x in Sides)
                foreach (int z in Sides) m.Box(st.Stone, f, (x * 0.2 - 0.05) * s, (x * 0.2 + 0.05) * s, 1.22 * s, 1.62 * s, (z * 0.2 - 0.05) * s, (z * 0.2 + 0.05) * s, 0.9, false, false);
            // (the cap: a hollow-sloped stone roof turned up at its corners)
            double r = 0.48 * s, y0 = 1.62 * s, y1 = 1.95 * s;
            bool white = st.Snow > 0.15;
            for (int k = 0; k < 4; k++)
            {
                TownFrame g = f.Child(0, 0, 0, 90 * k);
                P3 a = g.P(-r, y0 + 0.07 * s, r), b = g.P(0, y0, r * 0.96), c = g.P(r, y0 + 0.07 * s, r), ia = g.P(-r * 0.45, y0 + 0.17 * s, r * 0.45), ic = g.P(r * 0.45, y0 + 0.17 * s, r * 0.45);
                P3 w = g.Way(0, 0.5, 1), front = g.Way(0, 0, 1), down = P3.Up * (-0.07 * s), mid = P3.Lerp(ia, ic, 0.5), over = P3.Up * (white ? 0.03 : 0);
                m.Quad(st.Stone, a + down, b + down, b, a, front);
                m.Quad(st.Stone, b + down, c + down, c, b, front);
                m.Quad(st.Stone, a, b, mid, ia, w);
                m.Quad(st.Stone, b, c, ic, mid, w);
                m.Tri(white ? st.White : st.Stone, ia + over, ic + over, f.P(0, y1, 0) + over, w);
                if (white) m.Quad(st.White, P3.Lerp(ia, a, 0.7) + over, P3.Lerp(ic, c, 0.7) + over, ic + over, ia + over, w);
                m.Tri(st.Stone, a + down, c + down, f.P(0, y0 - 0.02, 0), -P3.Up, 0.6);
            }
            m.Lump(st.Stone, f.P(0, y1 + 0.1 * s, 0), new P3(0.09, 0.14, 0.09) * s, 0, 0, 0, 1, 0.9, 6, 3, st.White, st.Snow, 0.6, true);
            if (white) Drift(m, st.White, f.P(0.06 * s, 0, -0.05 * s), 0.8 * s, 0.8 * s, 0.12, 0, 7, sides + 4);
        }

        /// <summary>A dark granite boulder, <paramref name="size"/> m across and <paramref name="high"/> m over its foot, rounded and split along its joints, snow on what looks up.</summary>
        public static void Rock(TownMesh m, P3 foot, double size, double high, TownStyle st, int detail, int seed)
        {
            double yaw = 360 * TownMesh.Hash(seed, 3, 5), longer = 1 + 0.25 * TownMesh.Hash(seed, 4, 5);
            int around = detail >= 2 ? 16 : detail == 1 ? 11 : 8, up = detail >= 2 ? 8 : detail == 1 ? 6 : 4;
            m.Lump("boulder", foot + P3.Up * (high * 0.22), new P3(size * 0.56 * longer, high * 0.82, size * 0.56), yaw, 0.14, 5, seed, 0.6, around, up, st.White, st.Snow * 1.15, 0.6);
            // (12-24: the snow drifted against its foot, heaped a little down the wind: low, a hand's height at the stone's edge, so a foot beside it does not sink)
            if (st.Snow > 0.15) Drift(m, st.White, new P3(foot.X + size * 0.12, foot.Y, foot.Z - size * 0.09), size * 0.56 * longer * 1.45, size * 0.56 * 1.45, Math.Min(0.2, high * 0.25), yaw, seed + 17, around);
        }

        /// <summary>A low heap of drifted snow round a thing's foot: the top of a flat lump <paramref name="high"/> m at its middle (inside the thing), feathering to the ground.</summary>
        public static void Drift(TownMesh m, string white, P3 foot, double alongRadius, double acrossRadius, double high, double yaw, int seed, int around)
        {
            m.Lump(white, foot - P3.Up * 0.03, new P3(alongRadius, high + 0.03, acrossRadius), yaw, 0.1, 0, seed, 0.0, around, 3, null, 0, 0.55, true);
        }

        // ---- walls

        /// <summary>A yard wall from local x0 to x1, <paramref name="high"/> m: plaster on a field-stone foot under a small tile roof, or (<paramref name="field"/>) dry field stone alone.</summary>
        public static void YardWall(TownMesh m, TownFrame f, double x0, double x1, double thick, double high, double under, TownStyle st, int detail, bool field)
        {
            double t = thick / 2;
            int seed = Seed(f, 7, 3);
            if (!field)
            {
                m.Box(st.Rubble, f, x0, x1, -under, 0.5, -t - 0.04, t + 0.04, 0.6);
                m.Box(st.Wall, f, x0, x1, 0.5, high - 0.2, -t, t, 0.75, false, false);
                Cap(m, f, x0, x1, high - 0.2, high - 0.2, t + 0.22, 0.3, st, detail, st.Tile);
                return;
            }
            int n = Math.Max(1, (int)Math.Round((x1 - x0) / (detail >= 2 ? 1.1 : 3)));
            double H(int k) => high - 0.16 + 0.2 * TownMesh.Hash(k, seed, 3);
            for (int k = 0; k < n; k++)
            {
                double a = x0 + (x1 - x0) * k / n, b = x0 + (x1 - x0) * (k + 1) / n;
                m.Beam(st.Rubble, f, a, b, -under, -under, H(k), H(k + 1), -t, t, 0.62);
                if (st.Snow > 0 && TownMesh.Hash(k, seed, 4) < 0.25 + st.Snow) m.Beam(st.White, f, a + 0.06, b - 0.05, H(k), H(k + 1), H(k) + 0.05 + 0.05 * st.Snow, H(k + 1) + 0.05, -t * 0.85, t * 0.8);
            }
        }

        /// <summary>A wall's little roof along x from x0 to x1, its eaves at y0..y1 (it may climb), <paramref name="half"/> m out either side: tile with its rows and round ends, or (<paramref name="stone"/>) sloped slabs.</summary>
        public static void Cap(TownMesh m, TownFrame f, double x0, double x1, double y0, double y1, double half, double rise, TownStyle st, int detail, string surface, bool stone = false)
        {
            double Y(double x) => y0 + (y1 - y0) * (x - x0) / Math.Max(1e-6, x1 - x0);
            int seed = Seed(f, 5, 13);
            foreach (int s in Sides)
            {
                P3 up = f.Way(0, half, s * rise), out_ = f.Way(0, 0, s);
                m.Quad(surface, f.P(x0, y0, s * half), f.P(x1, y1, s * half), f.P(x1, y1 + rise, 0), f.P(x0, y0 + rise, 0), up, 0.95, 1, x0);
                m.Quad(surface, f.P(x0, y0 - 0.07, s * half), f.P(x1, y1 - 0.07, s * half), f.P(x1, y1, s * half), f.P(x0, y0, s * half), out_, 0.8, 0.9, x0);
                if (detail > 0) m.Quad(stone ? surface : st.Under, f.P(x0, y0 - 0.07, s * half), f.P(x1, y1 - 0.07, s * half), f.P(x1, y1 - 0.02, 0), f.P(x0, y0 - 0.02, 0), -P3.Up, 0.5, 0.4, x0);
                if (!stone && detail >= 2)
                {
                    int rows = Math.Max(1, (int)Math.Round((x1 - x0) / st.RowEvery));
                    for (int k = 0; k <= rows; k++)
                    {
                        double x = x0 + (x1 - x0) * k / rows;
                        m.Pole(surface, f.P(x, Y(x) + 0.03, s * (half + 0.02)), f.P(x, Y(x) + rise + 0.02, 0), 0.065, 0.065, 5);
                        m.Disc(st.RidgeTile, f.P(x, Y(x) + 0.03, s * (half + 0.03)), out_, 0.078, 7);
                    }
                }
                if (st.Snow <= 0 || st.SnowRope) continue;
                int n = Math.Max(1, (int)Math.Round((x1 - x0) / (stone ? 0.8 : detail >= 2 ? st.RowEvery : 0.9)));
                for (int k = 0; k < n; k++)
                {
                    double a = x0 + (x1 - x0) * (k + (stone ? 0.02 : 0.22)) / n, b = x0 + (x1 - x0) * (k + (stone ? 0.99 : 0.78)) / n;
                    P3 at = f.P(a, 0, s);
                    if (TownMesh.Broken(at.X, at.Z, 1.7, seed) > 0.2 + st.Snow) continue;
                    double low = 0.12 + 0.5 * TownMesh.Hash(k, s, seed);
                    P3 S(double x, double t) => f.P(x, Y(x) + rise * t + 0.03, s * half * (1 - t));
                    m.Quad(st.White, S(a, low), S(b, low * 0.7), S(b, 1), S(a, 1), up);
                }
            }
            if (st.Snow > 0 && st.SnowRope)
            {
                // (the rope: runs of it along the ridge, each of its own width and height, its line a little off the ridge's and up and down, a gap where the wind took it)
                double over = stone ? 0.02 : 0.11, x = x0 + 0.05;
                int run = 0;
                while (x < x1 - 0.3)
                {
                    double length = Math.Min(x1 - 0.05 - x, 1.2 + 3.4 * TownMesh.Hash(run, seed, 31)), wide = 0.26 + 0.12 * TownMesh.Hash(run, seed, 32), high = 0.05 + 0.07 * st.Snow * (0.6 + 0.8 * TownMesh.Hash(run, seed, 33));
                    int steps = Math.Max(2, (int)Math.Round(length / 0.4));
                    var rope = new List<P3>();
                    for (int k = 0; k <= steps; k++)
                    {
                        double u = x + length * k / steps, end = Math.Min(k, steps - k) == 0 ? -0.04 : 0;
                        rope.Add(f.P(u, Y(u) + rise + over - 0.03 + end + 0.03 * TownMesh.Hash(run * 37 + k, seed, 34), 0.05 * (TownMesh.Hash(run * 37 + k, seed, 35) - 0.5)));
                    }
                    m.Bar(st.White, rope, wide, high, 0.09);
                    x += length + (TownMesh.Hash(run, seed, 36) < 0.45 ? 0.25 + 0.9 * TownMesh.Hash(run, seed, 37) : -0.08);
                    run++;
                }
            }
            m.Tri(surface, f.P(x0, y0 - 0.07, -half), f.P(x0, y0 - 0.07, half), f.P(x0, y0 + rise, 0), f.Way(-1, 0, 0), 0.85);
            m.Tri(surface, f.P(x1, y1 - 0.07, -half), f.P(x1, y1 - 0.07, half), f.P(x1, y1 + rise, 0), f.Way(1, 0, 0), 0.85);
            if (stone || detail == 0) return;
            var line = new List<P3> { f.P(x0, y0 + rise - 0.02, 0), f.P(x1, y1 + rise - 0.02, 0) };
            m.Bar(st.RidgeTile, line, 0.16, 0.13);
            Dust(m, st, line, 0.16, 0.13, seed);
        }

        /// <summary>A city wall's section: its outer foot at local z <see cref="Outer"/>, leaning back <see cref="Batter"/> m to the walk, the parapet's thickness and height, the walk's depth behind it (m).</summary>
        public struct WallSection { public double Outer, Batter, Thick, Parapet, Walk; }

        /// <summary>
        /// A length of a stone city wall, local x0 to x1, its outer face local +z, its foot on <paramref name="g0"/>..<paramref name="g1"/> and its walk at <paramref name="t0"/>..<paramref name="t1"/>:
        /// great weathered stones low down, smaller squared courses over them, the seam wandering; the walk behind a parapet (<see cref="Parapet"/>); its inner side down to
        /// <paramref name="i0"/>..<paramref name="i1"/>. <paramref name="drift"/>: the snow blown against its foot (m high, 0: none).
        /// </summary>
        public static void CityWall(TownMesh m, TownFrame f, double x0, double x1, double g0, double g1, double t0, double t1, double i0, double i1, WallSection s, TownStyle st, int detail, double drift)
        {
            double outer = s.Outer, head = outer - s.Batter, back = head - s.Thick - s.Walk;
            const double sunk = 1.4;
            int cuts = detail > 0 ? 2 : 1;
            P3 out_ = f.Way(0, 0, 1);
            double Chance(double x, int salt) { P3 p = f.P(x, 0, 0); return TownMesh.Hash((int)Math.Floor(p.X + 0.5), (int)Math.Floor(p.Z + 0.5), salt); }
            for (int k = 0; k < cuts; k++)
            {
                double u = k / (double)cuts, v = (k + 1.0) / cuts, a = x0 + (x1 - x0) * u, b = x0 + (x1 - x0) * v;
                double ga = g0 + (g1 - g0) * u, gb = g0 + (g1 - g0) * v, ta = t0 + (t1 - t0) * u, tb = t0 + (t1 - t0) * v, ma = 0.38 + 0.2 * Chance(a, 51), mb = 0.38 + 0.2 * Chance(b, 51);
                P3 Face(double x, double g, double t, double y) => f.P(x, g + (t - g) * y, outer - s.Batter * y);
                double world = f.P(a, 0, 0).X + f.P(a, 0, 0).Z;
                m.Quad("citystone", f.P(a, ga - sunk, outer + s.Batter * 0.2), f.P(b, gb - sunk, outer + s.Batter * 0.2), Face(b, gb, tb, 0), Face(a, ga, ta, 0), out_, 0.5, 0.55, world, -sunk);
                m.Quad("citystone", Face(a, ga, ta, 0), Face(b, gb, tb, 0), Face(b, gb, tb, mb), Face(a, ga, ta, ma), out_, 0.55, 0.85, world);
                m.Quad(st.Stone, Face(a, ga, ta, ma), Face(b, gb, tb, mb), Face(b, gb, tb, 1), Face(a, ga, ta, 1), out_, 0.85, 1, world, ma * (ta - ga));
                if (drift <= 0 || st.Snow <= 0) continue;
                double da = drift * (0.5 + 0.9 * Chance(a, 52)) * (0.4 + st.Snow), db = drift * (0.5 + 0.9 * Chance(b, 52)) * (0.4 + st.Snow);
                m.Quad(st.White, f.P(a, ga + da * 0.35, outer + 0.55), f.P(b, gb + db * 0.35, outer + 0.55), f.P(b, gb + db, outer - 0.02), f.P(a, ga + da, outer - 0.02), f.Way(0, 1, 0.7));
                m.Quad(st.White, f.P(a, ga - 0.12, outer + 1.7), f.P(b, gb - 0.12, outer + 1.7), f.P(b, gb + db * 0.35, outer + 0.55), f.P(a, ga + da * 0.35, outer + 0.55), f.Way(0, 1, 0.3));
            }
            m.Quad(st.Coping, f.P(x0, t0, back), f.P(x1, t1, back), f.P(x1, t1, head), f.P(x0, t0, head), P3.Up, 0.9, 0.9, f.At.X + f.At.Z + x0);
            m.Quad(st.Stone, f.P(x0, Math.Min(i0, t0) - 0.6, back), f.P(x1, Math.Min(i1, t1) - 0.6, back), f.P(x1, t1, back), f.P(x0, t0, back), f.Way(0, 0, -1), 0.7, 1, x0);
            Snow(m, f, x0, x1, back, head - s.Thick, (x, z) => t0 + (t1 - t0) * (x - x0) / (x1 - x0), st, detail, 1.9);
            Parapet(m, f, x0, x1, t0, t1, head - s.Thick, head, s.Parapet, st, detail);
        }

        /// <summary>A parapet (yeojang) from x0 to x1 on y0..y1, between local z0 and z1 (out): long level merlons with narrow gaps, stepping up a climb, each pierced and roofed with sloped slabs under snow.</summary>
        public static void Parapet(TownMesh m, TownFrame f, double x0, double x1, double y0, double y1, double z0, double z1, double high, TownStyle st, int detail)
        {
            double Y(double x) => y0 + (y1 - y0) * (x - x0) / (x1 - x0);
            int n = Math.Max(1, (int)Math.Round((x1 - x0) / 2.5));
            TownFrame g = f.Child(0, 0, (z0 + z1) / 2);
            m.Beam(st.Brick, f, x0, x1, y0 - 0.05, y1 - 0.05, y0 + high * 0.42, y1 + high * 0.42, z0, z1, 0.75);
            for (int k = 0; k < n; k++)
            {
                double a = x0 + (x1 - x0) * k / n + 0.09, b = x0 + (x1 - x0) * (k + 1) / n - 0.09, top = Math.Max(Y(a), Y(b)) + high - 0.12;
                m.Beam(st.Brick, f, a, b, Y(a) + high * 0.4, Y(b) + high * 0.4, top, top, z0, z1, 0.85, false, false);
                Cap(m, g, a - 0.04, b + 0.04, top, top, (z1 - z0) / 2 + 0.1, 0.17, st, detail, st.Coping, true);
                if (detail == 0) continue;
                int holes = detail >= 2 ? 2 : 1;
                for (int h = 0; h < holes; h++)
                    foreach (int s in Sides)
                    {
                        double x = a + (b - a) * (h + 0.5) / holes, z = s > 0 ? z1 + 0.006 : z0 - 0.006, y = Y(x) + high * 0.5;
                        m.Quad("dark", f.P(x - 0.1, y, z), f.P(x + 0.1, y, z), f.P(x + 0.1, y + 0.26, z), f.P(x - 0.1, y + 0.26, z), f.Way(0, 0, s));
                    }
            }
        }

        /// <summary>
        /// A gate's block about the frame's foot, <paramref name="wide"/> along its face (front local +z) by <paramref name="deep"/>, <paramref name="high"/> m to its terrace: an arched
        /// passage <paramref name="way"/> m wide (its arch springing at <paramref name="spring"/>, rising <paramref name="rise"/>) with its ring of cut stones, its studded leaves standing open;
        /// grey brick over granite footings; a parapet before and behind.
        /// </summary>
        public static void GateBlock(TownMesh m, TownFrame f, double wide, double deep, double high, double way, double spring, double rise, TownStyle st, int detail, double under = 1.4)
        {
            double hw = wide / 2, hd = deep / 2, a = way / 2, foot = Math.Min(1.3, spring * 0.5);
            const double ring = 0.42;
            int arc = detail >= 2 ? 14 : detail == 1 ? 10 : 6;
            foreach (int s in Sides)
            {
                TownFrame g = s > 0 ? f : f.Child(0, 0, 0, 180);
                P3 out_ = g.Way(0, 0, 1);
                foreach (int side in Sides)
                {
                    double x0 = side > 0 ? a : -hw, x1 = side > 0 ? hw : -a;
                    m.Quad("citystone", g.P(x0, -under, hd), g.P(x1, -under, hd), g.P(x1, foot, hd), g.P(x0, foot, hd), out_, 0.5, 0.85, x0);
                    m.Quad(st.Brick, g.P(x0, foot, hd), g.P(x1, foot, hd), g.P(x1, high, hd), g.P(x0, high, hd), out_, 0.8, 1, x0);
                }
                for (int k = 0; k < arc; k++)
                {
                    double t0 = Math.PI * k / arc, t1 = Math.PI * (k + 1) / arc, tm = (t0 + t1) / 2;
                    P3 On(double t, double r, double z) => g.P(-(a + r) * Math.Cos(t), spring + (rise + r) * Math.Sin(t), z);
                    P3 lo = On(t0, 0, hd), hi = On(t1, 0, hd);
                    m.Quad(st.Brick, lo, hi, g.P(-a * Math.Cos(t1), high, hd), g.P(-a * Math.Cos(t0), high, hd), out_, 0.9, 1, -a * Math.Cos(t0));
                    m.Quad(st.Coping, On(t0, 0, hd + 0.05), On(t1, 0, hd + 0.05), On(t1, ring, hd + 0.05), On(t0, ring, hd + 0.05), out_, 0.8, k % 2 == 0 ? 0.95 : 0.82);
                    m.Quad(st.Coping, On(t0, ring, hd), On(t1, ring, hd), On(t1, ring, hd + 0.05), On(t0, ring, hd + 0.05), g.Way(-Math.Cos(tm), Math.Sin(tm), 0));
                    if (s > 0) m.Quad(st.Stone, On(t0, 0, -hd), On(t1, 0, -hd), hi, lo, f.Way(Math.Cos(tm), -Math.Sin(tm), 0), 0.55, 0.55);
                }
                Parapet(m, g, -hw, hw, high, high, hd - 0.5, hd, 1.05, st, detail);
                m.Box(st.Coping, g, -hw, hw, high - 0.16, high - 0.02, hd, hd + 0.08, 0.9, true);
                // the passage's side, and the block's end
                m.Quad(st.Stone, f.P(s * a, -under, -hd), f.P(s * a, -under, hd), f.P(s * a, spring, hd), f.P(s * a, spring, -hd), f.Way(-s, 0, 0), 0.5, 0.65);
                m.Quad("citystone", f.P(s * hw, -under, -hd), f.P(s * hw, -under, hd), f.P(s * hw, foot, hd), f.P(s * hw, foot, -hd), f.Way(s, 0, 0), 0.5, 0.85);
                m.Quad(st.Brick, f.P(s * hw, foot, -hd), f.P(s * hw, foot, hd), f.P(s * hw, high, hd), f.P(s * hw, high, -hd), f.Way(s, 0, 0), 0.8, 1);
                // (a leaf of planks standing open against the passage's side, its studs)
                double leaf = a * 0.94, z0 = -hd + 0.6;
                m.Box(st.Red, f, Math.Min(s * a, s * (a - 0.13)), Math.Max(s * a, s * (a - 0.13)), 0.06, spring, z0, z0 + leaf, 0.7);
                if (detail < 2) continue;
                for (double y = 0.4; y < spring; y += 0.45)
                    for (double z = z0 + 0.2; z < z0 + leaf; z += 0.36) m.Disc("dark", f.P(s * (a - 0.145), y, z), f.Way(-s, 0, 0), 0.05, 6);
            }
            m.Quad(st.Coping, f.P(-hw, high, -hd), f.P(hw, high, -hd), f.P(hw, high, hd), f.P(-hw, high, hd), P3.Up, 0.9, 0.9);
            Snow(m, f, -hw, hw, -hd + 0.5, hd - 0.5, (x, z) => high, st, detail, 1.9);
        }
    }
}
