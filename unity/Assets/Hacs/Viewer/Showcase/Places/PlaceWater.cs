using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The landscape's water (PlaceLandscape; pure, no Unity): a river or stream in its valley, a pond, a paddy. Each is laid as a line of points (the river's spline:
    /// PlaceLandscapeStage hands them to com.unity.splines' SplineContainer for the editor), settled on the land so its water never runs uphill, carved into a grid's
    /// heights as a channel with sloping banks, and drawn as one water surface following it (<see cref="Surface"/>). Nothing is carved inside the kept rectangle
    /// (PlaceDress.Keep): the fought floor and the margin the sim reads stay the sim's.
    /// </summary>
    public static class PlaceWater
    {
        /// <summary>None; a flowing river; a frozen one (ice); a dry wash (a channel and no water).</summary>
        public enum Kind { None, Flowing, Frozen, Dry }

        /// <summary>The water stands this far (m) below the land it was settled on.</summary>
        public const double Freeboard = 0.6;
        /// <summary>The banks' rise (m per m) from the water's edge, and how far (m) past the edge a carve reaches before it fades back into the land.</summary>
        // (12-21, judged in Unity: at 0.35 over 30 m a river settled under a rolling land cut a gorge with pale rock walls where the fade met the land; a gentler bank reaching
        // 90 m meets the land on its own before the fade, so the river lies in a green valley)
        public const double BankSlope = 0.22, BankReach = 90;
        /// <summary>The spacing (m) of a river's points.</summary>
        public const double Step = 4;

        /// <summary>
        /// A river: it runs along x (<see cref="Axis"/> 0, its middle at z = <see cref="Centre"/>(x)) or along z (axis 1, x = Centre(z)), meandering only away from the floor
        /// (its middle never nearer than <see cref="Offset"/>); its points every <see cref="Step"/> m over <see cref="Reach"/> m each way, and its water's level at each.
        /// </summary>
        public sealed class River
        {
            public Kind Kind;
            public int Axis;
            public double Offset, Half, Depth, Reach, Amp, Len1, Len2, Phase1, Phase2;
            /// <summary>The points (Unity x, z) and the water's level (m) at each, from one end to the other.</summary>
            public double[] X, Z, Level;

            /// <summary>
            /// A meandering river <paramref name="offset"/> m off the floor's middle across its axis (the sign its side), <paramref name="half"/> m half wide, its meanders
            /// keeping its middle at least <paramref name="clear"/> m off (they swing outward only, so never nearer than the offset).
            /// </summary>
            public static River Meander(Kind kind, int axis, double offset, double half, double depth, double reachAlong, double clear, int seed)
            {
                var random = new Random(seed * 7 + 3);
                var r = new River
                {
                    Kind = kind, Axis = axis, Offset = Math.Sign(offset) * Math.Max(Math.Abs(offset), clear), Half = half, Depth = depth, Reach = reachAlong,
                    Amp = 25 + random.NextDouble() * 35, Len1 = 140 + random.NextDouble() * 120, Len2 = 55 + random.NextDouble() * 40,
                    Phase1 = random.NextDouble() * 6.283, Phase2 = random.NextDouble() * 6.283,
                };
                int n = (int)Math.Round(2 * reachAlong / Step) + 1;
                r.X = new double[n]; r.Z = new double[n]; r.Level = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double t = -reachAlong + i * Step, c = r.Centre(t);
                    r.X[i] = axis == 0 ? t : c;
                    r.Z[i] = axis == 0 ? c : t;
                }
                return r;
            }

            /// <summary>The middle's distance across the axis at <paramref name="t"/> m along it: the offset, swung outward by up to <see cref="Amp"/> m.</summary>
            public double Centre(double t)
            {
                double m = 0.7 * Math.Sin(t / Len1 + Phase1) + 0.3 * Math.Sin(t / Len2 + Phase2);
                return Offset + Math.Sign(Offset) * Amp * (0.5 + 0.5 * m);
            }

            // (the middle's slope across per metre along)
            private double Lean(double t) => (Centre(t + 0.5) - Centre(t - 0.5));

            /// <summary>How far (m) (x, z) is from the river's middle, across it (the offset from the middle line over its lean: close for its gentle meanders).</summary>
            public double Across(double x, double z)
            {
                double t = Axis == 0 ? x : z, c = Axis == 0 ? z : x;
                if (Math.Abs(t) > Reach) return double.PositiveInfinity;
                double lean = Lean(t);
                return Math.Abs(c - Centre(t)) / Math.Sqrt(1 + lean * lean);
            }

            /// <summary>
            /// (12-21, judged in Unity) Keep only the river's run that lies in its land: settled to run only down over 2.6 km of rolling hills, its water fell to the
            /// whole run's lowest point and cut a gorge tens of metres deep on its high side, the houses' pads left standing on pillars. Trimmed to the stretch about its
            /// nearest point to the field where the land stands at most <paramref name="deepest"/> m over the water (at least <paramref name="least"/> points), then settled
            /// again on that stretch alone, its ends rounded by the carve as a stream rising from and sinking into its valley.
            /// </summary>
            public void Trim(Func<double, double, double> ground, double deepest, int least)
            {
                int n = X.Length, mid = n / 2;
                double Depth(int i) => ground(X[i], Z[i]) - Level[i];
                int a = mid, b = mid;
                while (a > 0 && Depth(a - 1) <= deepest) a--;
                while (b < n - 1 && Depth(b + 1) <= deepest) b++;
                while (b - a + 1 < Math.Min(least, n)) { if (a > 0) a--; if (b < n - 1) b++; }
                if (a == 0 && b == n - 1) return;
                double[] Slice(double[] v) { var o = new double[b - a + 1]; Array.Copy(v, a, o, 0, o.Length); return o; }
                X = Slice(X); Z = Slice(Z); Level = Slice(Level);
                Settle(ground);
            }

            /// <summary>
            /// Settle the river on <paramref name="ground"/>: its water <see cref="Freeboard"/> under the land at each point, then never above any point upstream (the higher end
            /// its source), so it runs only down.
            /// </summary>
            public void Settle(Func<double, double, double> ground)
            {
                int n = X.Length;
                for (int i = 0; i < n; i++) Level[i] = ground(X[i], Z[i]) - Freeboard;
                // (a smoothing first, so one dip does not set the river's whole run below it)
                var smooth = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double sum = 0; int count = 0;
                    for (int k = Math.Max(0, i - 3); k <= Math.Min(n - 1, i + 3); k++) { sum += Level[k]; count++; }
                    smooth[i] = sum / count;
                }
                bool fromStart = smooth[0] >= smooth[n - 1];
                double low = double.MaxValue;
                for (int s = 0; s < n; s++)
                {
                    int i = fromStart ? s : n - 1 - s;
                    low = Math.Min(low, Math.Min(smooth[i], Level[i]));
                    Level[i] = low;
                }
            }
        }

        /// <summary>A pond: an ellipse about (X, Z), its radii, turned <see cref="Turn"/> degrees; its water's level once settled, its depth, and its banks' reach (m).</summary>
        public sealed class Pond
        {
            public double X, Z, Rx, Rz, Turn, Depth = 1, Bank = 10, Level;

            /// <summary>The ellipse's measure at (x, z): below 1 inside, 1 on the rim; and the radius (m) along that way.</summary>
            public double Measure(double x, double z, double grow, out double radius)
            {
                double a = Turn * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                double dx = x - X, dz = z - Z, u = dx * c - dz * s, v = dx * s + dz * c;
                double rx = Rx + grow, rz = Rz + grow;
                double e = Math.Sqrt(u * u / (rx * rx) + v * v / (rz * rz));
                double ang = Math.Atan2(v / rz, u / rx);
                radius = Math.Sqrt(Math.Pow(rx * Math.Cos(ang), 2) + Math.Pow(rz * Math.Sin(ang), 2));
                return e;
            }

            public bool Inside(double x, double z, double clear) => Measure(x, z, clear, out _) <= 1;

            /// <summary>The rim's point at <paramref name="angle"/> (radians), Unity x and z.</summary>
            public void Rim(double angle, double grow, out double x, out double z)
            {
                double a = Turn * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                double u = (Rx + grow) * Math.Cos(angle), v = (Rz + grow) * Math.Sin(angle);
                x = X + u * c + v * s;
                z = Z - u * s + v * c;
            }

            /// <summary>Settle the pond: its water a little under the lowest of its rim and of the land 3 m round it, so its banks hold it all round, a slope's downhill side too.</summary>
            public void Settle(Func<double, double, double> ground)
            {
                double low = double.MaxValue;
                for (int ring = 0; ring <= 3; ring++)
                    for (int k = 0; k < 48; k++)
                    {
                        Rim(k * Math.PI / 24, ring, out double x, out double z);
                        low = Math.Min(low, ground(x, z));
                    }
                Level = low - 0.15;
            }
        }

        /// <summary>A paddy: a level cell about (X, Z), half sizes; its water's level and the ground under it (a terrace where the land rolls).</summary>
        public sealed class Paddy
        {
            public double X, Z, HalfW, HalfD, Level;
            /// <summary>Whether young rice stands in it (12-22: else open water between its bunds).</summary>
            public bool Rice = true;
            /// <summary>The water's depth over the paddy's floor (m) and the skirt (m) its terrace blends back over.</summary>
            public const double Water = 0.15, Skirt = 1.5;

            public static Paddy Of(double x, double z, double width, double depth) => new Paddy { X = x, Z = z, HalfW = width / 2, HalfD = depth / 2 };

            /// <summary>Settle the paddy: its water at the mean of the land under it, less a little.</summary>
            public void Settle(Func<double, double, double> ground)
            {
                double sum = 0;
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) sum += ground(X + i * HalfW, Z + j * HalfD);
                Level = sum / 9 - 0.05;
            }
        }

        /// <summary>The channel's profile at <paramref name="r"/> m from its middle for a water level: a rounded bed under the water, banks rising beyond its edge.</summary>
        public static double Profile(double r, double half, double depth, double level) =>
            r <= half ? level - depth * (1 - (r / half) * (r / half)) : level + (r - half) * BankSlope;

        /// <summary>
        /// Carve <paramref name="river"/> into a grid's heights (m, [j * n + i]): every sample within its reach lowered to its profile (never raised), the cut fading back into
        /// the land over the reach's outer part; samples <paramref name="skip"/> holds (the kept rectangle) untouched.
        /// </summary>
        public static int Carve(double[] heights, PlaceRelief.Grid grid, River river, Func<double, double, bool> skip)
        {
            int n = grid.Samples, carved = 0;
            double reach = river.Half + BankReach;
            var best = new Dictionary<int, double>();
            for (int s = 0; s + 1 < river.X.Length; s++)
            {
                double ax = river.X[s], az = river.Z[s], bx = river.X[s + 1], bz = river.Z[s + 1];
                if (Math.Max(Math.Abs(ax), Math.Abs(az)) - reach > grid.Half) continue;
                int i0 = Math.Max(0, (int)Math.Floor((Math.Min(ax, bx) - reach + grid.Half) / grid.Step)), i1 = Math.Min(n - 1, (int)Math.Ceiling((Math.Max(ax, bx) + reach + grid.Half) / grid.Step));
                int j0 = Math.Max(0, (int)Math.Floor((Math.Min(az, bz) - reach + grid.Half) / grid.Step)), j1 = Math.Min(n - 1, (int)Math.Ceiling((Math.Max(az, bz) + reach + grid.Half) / grid.Step));
                double ex = bx - ax, ez = bz - az, len2 = ex * ex + ez * ez;
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = grid.X(i), z = grid.X(j);
                        double t = len2 > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * ex + (z - az) * ez) / len2)) : 0;
                        double px = ax + ex * t - x, pz = az + ez * t - z, r = Math.Sqrt(px * px + pz * pz);
                        if (r >= reach || skip(x, z)) continue;
                        int k = j * n + i;
                        double level = river.Level[s] + (river.Level[s + 1] - river.Level[s]) * t;
                        double cut = Math.Min(heights[k], Profile(r, river.Half, river.Depth, level));
                        double w = 1 - PlaceLandscape.Smooth((r - reach * 0.75) / (reach * 0.25));
                        double h = heights[k] + (cut - heights[k]) * w;
                        if (!best.TryGetValue(k, out double had) || h < had) best[k] = h;
                    }
            }
            foreach (var kv in best) { if (kv.Value < heights[kv.Key]) { heights[kv.Key] = kv.Value; carved++; } }
            return carved;
        }

        /// <summary>Carve a pond: its bowl under the water, its banks rising from the rim and fading back over <see cref="Pond.Bank"/> m; never raised, never inside <paramref name="skip"/>.</summary>
        public static int Carve(double[] heights, PlaceRelief.Grid grid, Pond pond, Func<double, double, bool> skip)
        {
            int n = grid.Samples, carved = 0;
            double reach = Math.Max(pond.Rx, pond.Rz) + pond.Bank;
            ForBox(grid, pond.X, pond.Z, reach, (i, j, x, z) =>
            {
                if (skip(x, z)) return;
                double e = pond.Measure(x, z, 0, out double radius);
                double r = e * radius, beyond = r - radius;
                if (beyond > pond.Bank) return;
                int k = j * n + i;
                double profile = e <= 1 ? pond.Level - pond.Depth * (1 - e * e) : pond.Level + beyond * BankSlope;
                double w = e <= 1 ? 1 : 1 - PlaceLandscape.Smooth((beyond - pond.Bank * 0.5) / (pond.Bank * 0.5));
                double h = heights[k] + (Math.Min(heights[k], profile) - heights[k]) * w;
                if (h < heights[k]) { heights[k] = h; carved++; }
            });
            return carved;
        }

        /// <summary>Lay a paddy: its floor level (<see cref="Paddy.Water"/> under its water), a terrace on rolling land, blending back over <see cref="Paddy.Skirt"/> m; never inside <paramref name="skip"/>.</summary>
        public static int Carve(double[] heights, PlaceRelief.Grid grid, Paddy paddy, Func<double, double, bool> skip)
        {
            int n = grid.Samples, laid = 0;
            double floor = paddy.Level - Paddy.Water;
            ForBox(grid, paddy.X, paddy.Z, Math.Max(paddy.HalfW, paddy.HalfD) + Paddy.Skirt, (i, j, x, z) =>
            {
                if (skip(x, z)) return;
                double u = Math.Max(0, Math.Abs(x - paddy.X) - paddy.HalfW), v = Math.Max(0, Math.Abs(z - paddy.Z) - paddy.HalfD);
                double out_ = Math.Max(u, v);
                if (out_ > Paddy.Skirt) return;
                int k = j * n + i;
                double w = 1 - PlaceLandscape.Smooth(out_ / Paddy.Skirt);
                heights[k] += (floor - heights[k]) * w;
                laid++;
            });
            return laid;
        }

        private static void ForBox(PlaceRelief.Grid grid, double cx, double cz, double reach, Action<int, int, double, double> each)
        {
            int n = grid.Samples;
            int i0 = Math.Max(0, (int)Math.Floor((cx - reach + grid.Half) / grid.Step)), i1 = Math.Min(n - 1, (int)Math.Ceiling((cx + reach + grid.Half) / grid.Step));
            int j0 = Math.Max(0, (int)Math.Floor((cz - reach + grid.Half) / grid.Step)), j1 = Math.Min(n - 1, (int)Math.Ceiling((cz + reach + grid.Half) / grid.Step));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++) each(i, j, grid.X(i), grid.X(j));
        }

        // ---- the water's surfaces

        /// <summary>A surface's mesh: its vertices (x, y, z, Unity's frame) and triangles (indices, clockwise from above, as Unity's front faces).</summary>
        public sealed class Mesh
        {
            public readonly List<double> Vertices = new List<double>();
            public readonly List<int> Triangles = new List<int>();
            public int Count => Vertices.Count / 3;
            public int Add(double x, double y, double z) { Vertices.Add(x); Vertices.Add(y); Vertices.Add(z); return Count - 1; }
        }

        /// <summary>The overlap (m) of a river's surface onto its banks, past its edge: the bank rises from the edge, so the surface's edge sinks into it and never shows a gap.</summary>
        public const double Overlap = 0.8;

        /// <summary>A river's water: a ribbon over its points at its level, <see cref="River.Half"/> + <see cref="Overlap"/> m each side of its middle. None for a dry wash.</summary>
        public static Mesh Surface(River river)
        {
            var mesh = new Mesh();
            if (river.Kind == Kind.Dry || river.Kind == Kind.None) return mesh;
            int n = river.X.Length;
            double w = river.Half + Overlap;
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
                double tx = river.X[b] - river.X[a], tz = river.Z[b] - river.Z[a], l = Math.Sqrt(tx * tx + tz * tz);
                double nx = -tz / l, nz = tx / l;
                // (round 2: the water narrowed to a point over its last points where the river was trimmed short of the far land: its square end in the meadow's
                // wide view read as a grey pole standing on the field)
                double end = Math.Min(i, n - 1 - i) / 5.0, taper = end >= 1 ? 1 : 0.1 + 0.9 * end * end * (3 - 2 * end);
                double wi = w * taper;
                mesh.Add(river.X[i] - nx * wi, river.Level[i], river.Z[i] - nz * wi);
                mesh.Add(river.X[i] + nx * wi, river.Level[i], river.Z[i] + nz * wi);
                if (i == 0) continue;
                int p = 2 * (i - 1), q = 2 * i;
                Quad(mesh, p, p + 1, q + 1, q);
            }
            return mesh;
        }

        /// <summary>A pond's water: an ellipse at its level, <see cref="Overlap"/> m past its rim.</summary>
        public static Mesh Surface(Pond pond, int sides = 32)
        {
            var mesh = new Mesh();
            int middle = mesh.Add(pond.X, pond.Level, pond.Z);
            for (int k = 0; k < sides; k++)
            {
                pond.Rim(k * 2 * Math.PI / sides, Overlap, out double x, out double z);
                mesh.Add(x, pond.Level, z);
            }
            for (int k = 0; k < sides; k++) Turned(mesh, middle, 1 + k, 1 + (k + 1) % sides);
            return mesh;
        }

        /// <summary>The paddies' water: a quad a paddy at its level, the bunds between them left dry (0.3 m in from each edge).</summary>
        public static Mesh Surface(IList<Paddy> paddies)
        {
            var mesh = new Mesh();
            foreach (Paddy p in paddies)
            {
                double w = Math.Max(0.2, p.HalfW - 0.3), d = Math.Max(0.2, p.HalfD - 0.3);
                int a = mesh.Add(p.X - w, p.Level, p.Z - d), b = mesh.Add(p.X + w, p.Level, p.Z - d), c = mesh.Add(p.X + w, p.Level, p.Z + d), e = mesh.Add(p.X - w, p.Level, p.Z + d);
                Quad(mesh, a, b, c, e);
            }
            return mesh;
        }

        // (a quad of four indices as two triangles facing up; and a triangle turned to face up)
        private static void Quad(Mesh m, int a, int b, int c, int d) { Turned(m, a, b, c); Turned(m, a, c, d); }

        private static void Turned(Mesh m, int a, int b, int c)
        {
            // (Unity's front faces wind clockwise seen from their front: from above, with x to the right and z up the page, (b - a) x (c - a) is negative (Unity's
            // own upward quad (0,0,0), (0,0,1), (1,0,1) gives -1))
            double ax = m.Vertices[3 * a], az = m.Vertices[3 * a + 2];
            double cross = (m.Vertices[3 * b] - ax) * (m.Vertices[3 * c + 2] - az) - (m.Vertices[3 * b + 2] - az) * (m.Vertices[3 * c] - ax);
            if (cross > 0) { m.Triangles.Add(a); m.Triangles.Add(c); m.Triangles.Add(b); }
            else { m.Triangles.Add(a); m.Triangles.Add(b); m.Triangles.Add(c); }
        }
    }
}
