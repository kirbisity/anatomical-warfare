using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// Head gear the bake never had, made in code (kit 1652, Dunnottar's people): the blue bonnet (knitted and felted in one, a close band low on the brow and a broad flat crown hanging a
    /// little to one side, a tuft on it), a broad felt hat turned up on one side, a woman's linen coif, and the branks (an iron cage locked round the head, its bit before the mouth).
    /// Each is one look of its own, "look=made.blueBonnet": every design whose head is of that kind wears it (<see cref="HelmetLooks.HeadSource"/>), in its own colour (the role
    /// head.color). In the bake's axes (+x the face, y up, +z his left, the head's centre at the origin), on the bake's head of 98 mm. No UnityEngine here.
    /// </summary>
    public static class MadeHeads
    {
        public const string Prefix = "made.";
        public const double Radius = 0.098;
        public static readonly string[] Kinds = { "blueBonnet", "broadHat", "kerch", "branks" };

        /// <summary>Whether a head of this kind is made here.</summary>
        public static bool Has(string kind) => kind != null && Array.IndexOf(Kinds, kind) >= 0;

        /// <summary>The piece of a kind, each vertex' shade (0 to 1) of the wearer's colour beside it.</summary>
        internal static HelmetPiece Piece(string kind, out double[] shade)
        {
            var m = new Made();
            switch (kind)
            {
                case "blueBonnet": Bonnet(m); break;
                case "broadHat": Hat(m); break;
                case "kerch": Coif(m); break;
                case "branks": Branks(m); break;
                default: throw new ArgumentException("no made head " + kind);
            }
            bool iron = kind == "branks";
            shade = m.Shade.ToArray();
            int n = m.Shade.Count;
            var p = new HelmetPiece
            {
                Key = HelmetLooks.LookPrefix + Prefix + kind + ":headgear:0", Group = "headgear", Sheet = iron ? "" : HeadWrap.Sheet, Anchor = HelmetMeshFile.AnchorHead,
                Mode = iron ? HelmetMeshFile.ModePlain : HelmetMeshFile.ModeSheet, Relief = 100, Flags = 0,
                // (how it is seated: the bonnet and the hat by their band as any hat, the coif laid over the head as cloth, the cage as it is made)
                FitKind = iron ? "branks" : kind == "kerch" ? "headWrap" : "feltHat",
                Origin = new double[] { 0, 0, 0 }, Span = new double[] { 1, 1, 1 }, MaskPoint = new float[3], MaskAxis = new float[] { 1, 0, 0 }, Breadth = 1,
            };
            p.Positions = m.Positions.ToArray();
            p.Normals = m.Normals.ToArray();
            p.Uv = m.Uv.ToArray();
            p.Indices = m.Indices.ToArray();
            var rgba = new byte[n * 4];
            var rough = new byte[n];
            var metal = new byte[n];
            for (int v = 0; v < n; v++)
            {
                byte grey = (byte)Math.Round(Math.Max(0, Math.Min(1, shade[v])) * 255);
                rgba[v * 4] = rgba[v * 4 + 1] = rgba[v * 4 + 2] = grey;
                rgba[v * 4 + 3] = (byte)(m.Back[v] ? 255 : 0);
                rough[v] = (byte)(iron ? 68 : 92);
                metal[v] = (byte)(iron ? 190 : 0);
            }
            p.Rgba = rgba;
            p.Rough = rough;
            p.Metal = metal;
            p.Vertices = n;
            return p;
        }

        // ---- the parts (R the head radius) ------------------------------------------------------------------------------------------------------

        private const double R = Radius, Tile = 0.06;

        /// <summary>Knitted in the round and felted soft: a narrow band close to the brow, a low slack crown lying over it, his left side up and the fullness pulled down over his right ear and behind.</summary>
        private static void Bonnet(Made m)
        {
            // (radius, height, shade; from inside the band, out under the crown, over it to its middle)
            double[][] line =
            {
                new[] { 1.0, 0.22, 0.55 }, new[] { 1.08, 0.17, 0.8 }, new[] { 1.12, 0.25, 0.86 }, new[] { 1.1, 0.36, 0.78 }, new[] { 1.2, 0.41, 0.62 }, new[] { 1.38, 0.46, 0.6 }, new[] { 1.5, 0.55, 0.78 },
                new[] { 1.52, 0.65, 0.96 }, new[] { 1.43, 0.77, 1.0 }, new[] { 1.24, 0.88, 0.98 }, new[] { 0.98, 0.97, 0.96 }, new[] { 0.66, 1.05, 0.94 }, new[] { 0.33, 1.1, 0.92 }, new[] { 0.0, 1.12, 0.88 },
            };
            m.Lathe(line, 44, (th, radius, y) =>
            {
                double out_ = Math.Max(0, (radius - 1.12) / 0.4), low = Math.Max(0, 1 - (y - 0.2) / 0.5), over = Math.Min(1, Math.Max(0, (y - 0.4) / 0.2));
                double right = Math.Max(0, -Math.Sin(th)), left = Math.Max(0, Math.Sin(th)), back = Math.Max(0, -Math.Cos(th));
                // (the band lower behind; the crown tipped to his right and hanging there and behind; the slack of old wet knitting in it)
                return y - 0.42 * low * (1 - Math.Cos(th)) / 2
                    + over * (0.13 * Math.Sin(th) * Math.Min(radius, 1.12) - out_ * (0.4 * Math.Pow(right, 1.5) + 0.2 * back - 0.06 * left) + Math.Min(1, radius) * (0.035 * Math.Sin(4 * th + 0.7) + 0.02 * Math.Sin(7 * th + 2)));
            }, 1.04, 0.95);
            m.Ball(0, 1.13, 0, 0.1, 0.06, 0.1, 10, 6, 0.85);
        }

        /// <summary>A felt hat of the wars: a round crown, a broad limp brim, turned up on his left, a darker band.</summary>
        private static void Hat(Made m)
        {
            double[][] line =
            {
                new[] { 1.02, 0.24, 0.5 }, new[] { 1.4, 0.21, 0.62 }, new[] { 1.8, 0.2, 0.68 }, new[] { 2.06, 0.21, 0.8 }, new[] { 2.08, 0.24, 1.0 }, new[] { 1.8, 0.25, 0.98 }, new[] { 1.4, 0.27, 0.94 },
                new[] { 1.17, 0.3, 0.5 }, new[] { 1.15, 0.46, 0.45 }, new[] { 1.14, 0.48, 0.92 }, new[] { 1.1, 0.8, 1.0 }, new[] { 1.02, 1.1, 1.0 }, new[] { 0.84, 1.29, 0.98 }, new[] { 0.5, 1.37, 0.94 }, new[] { 0.0, 1.36, 0.9 },
            };
            m.Lathe(line, 48, (th, radius, y) =>
            {
                double out_ = Math.Max(0, (radius - 1.17) / 0.9), left = Math.Max(0, Math.Sin(th));
                return y + out_ * out_ * (0.95 * left * left * left - 0.24 * Math.Max(0, -Math.Sin(th)) - 0.12 * Math.Abs(Math.Cos(th)) + 0.05 * Math.Sin(3 * th + 1.1));
            }, 1.06, 0.95);
        }

        /// <summary>A linen coif: close over the hair from the brow, down over the ears, to the nape.</summary>
        private static void Coif(Made m)
        {
            const int around = 40, up = 16;
            double Edge(double th)
            {
                double back = (1 - Math.Cos(th)) / 2;
                return 0.5 - 1.05 * Math.Sin(Math.Min(1, back * 1.6) * Math.PI / 2);
            }
            foreach (bool back in new[] { false, true })
                m.Grid(around, up, (a, k) =>
                {
                    double th = 2 * Math.PI * a / around, t = k / (double)up, y0 = Edge(th), phi = t * Math.PI / 2;
                    double y = y0 + (1.17 - y0) * Math.Sin(phi), round = Math.Pow(Math.Max(0, Math.Cos(phi)), 0.55) * (1 + 0.02 * Math.Sin(th * 9) * (1 - t));
                    return new[] { Math.Cos(th) * 1.12 * round * R, y * R, Math.Sin(th) * 1.0 * round * R };
                }, (a, k) => new[] { a / (double)around * 2 * Math.PI * R / Tile, k / (double)up * 1.7 * R / Tile }, (a, k) => k < 1 ? 0.86 : 0.94 + 0.06 * k / up,
                    v => new[] { v[0], v[1] - 0.1 * R, v[2] }, back);
        }

        /// <summary>The branks: bands of iron round the brow, the jaw and the neck, others over the crown and down before the face, a bit before the mouth and a lock behind.</summary>
        private static void Branks(Made m)
        {
            const double degree = Math.PI / 180, wide = 0.13 * R, thick = 0.035 * R;
            double[] On(double az, double el)
            {
                double c = Math.Cos(el), ahead = Math.Cos(az) > 0 ? 1.36 : 1.2;
                return new[] { Math.Cos(az) * c * ahead * R, (Math.Sin(el) * 1.34 - 0.02) * R, Math.Sin(az) * c * 1.16 * R };
            }
            void Hoop(double el)
            {
                var line = new List<double[]>();
                for (int k = 0; k <= 40; k++) line.Add(On(2 * Math.PI * k / 40, el * degree));
                m.Bar(line, v => new[] { v[0], 0, v[2] }, wide, thick);
            }
            void Upright(double az, double from, double to)
            {
                var line = new List<double[]>();
                for (int k = 0; k <= 18; k++) line.Add(On(az * degree, (from + (to - from) * k / 18) * degree));
                m.Bar(line, v => v, wide, thick);
            }
            Hoop(24);
            Hoop(-36);
            Hoop(-58);
            Upright(0, -58, 90);
            Upright(180, -58, 90);
            Upright(90, -58, 90);
            Upright(-90, -58, 90);
            Upright(40, -36, 24);
            Upright(-40, -36, 24);
            // the bit: a tongue of iron from the front band in to the lips
            m.Bar(new List<double[]> { new[] { 1.26 * R, -0.52 * R, 0 }, new[] { 1.12 * R, -0.53 * R, 0 }, new[] { 0.98 * R, -0.55 * R, 0 } }, v => new[] { 0.0, 1, 0 }, 0.3 * R, 0.05 * R);
            m.Ball(-1.2, -0.42, 0, 0.09, 0.15, 0.13, 8, 6, 0.8);
        }

        // ---- points and triangles -----------------------------------------------------------------------------------------------------------------

        private sealed class Made
        {
            public readonly List<float> Positions = new List<float>(), Normals = new List<float>(), Uv = new List<float>();
            public readonly List<double> Shade = new List<double>();
            public readonly List<bool> Back = new List<bool>();
            public readonly List<int> Indices = new List<int>();

            private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
            private static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
            private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
            private static double[] Unit(double[] a)
            {
                double l = Math.Sqrt(Dot(a, a));
                return l < 1e-12 ? new[] { 0.0, 1, 0 } : new[] { a[0] / l, a[1] / l, a[2] / l };
            }

            private void Add(double[] p, double[] n, double u, double v, double shade, bool back = false)
            {
                for (int k = 0; k < 3; k++) { Positions.Add((float)p[k]); Normals.Add((float)n[k]); }
                Uv.Add((float)u);
                Uv.Add((float)v);
                Shade.Add(shade);
                Back.Add(back);
            }

            private double[] At(int v) => new double[] { Positions[v * 3], Positions[v * 3 + 1], Positions[v * 3 + 2] };

            /// <summary>A triangle, wound so it faces the way its corners' normals do (none for one with no area).</summary>
            private void Tri(int a, int b, int c)
            {
                double[] n = Cross(Sub(At(b), At(a)), Sub(At(c), At(a)));
                if (Dot(n, n) < 1e-18) return;
                var to = new double[] { Normals[a * 3] + Normals[c * 3], Normals[a * 3 + 1] + Normals[c * 3 + 1], Normals[a * 3 + 2] + Normals[c * 3 + 2] };
                Indices.Add(a);
                Indices.Add(Dot(n, to) >= 0 ? b : c);
                Indices.Add(Dot(n, to) >= 0 ? c : b);
            }

            /// <summary>A line of (radius, height, shade) in head radii turned about the upright, each point's height as <paramref name="lie"/> gives it; its outside to the right of its way.</summary>
            public void Lathe(double[][] line, int around, Func<double, double, double, double> lie, double ahead, double aside)
            {
                double[] Point(int a, int k)
                {
                    double th = 2 * Math.PI * a / around, radius = line[k][0];
                    return new[] { Math.Cos(th) * radius * ahead * R, lie(th, radius, line[k][1]) * R, Math.Sin(th) * radius * aside * R };
                }
                int first = Shade.Count, rows = line.Length;
                double along = 0;
                for (int k = 0; k < rows; k++)
                {
                    if (k > 0) along += Math.Sqrt(Math.Pow(line[k][0] - line[k - 1][0], 2) + Math.Pow(line[k][1] - line[k - 1][1], 2)) * R;
                    int before = Math.Max(0, k - 1), after = Math.Min(rows - 1, k + 1);
                    double radius = line[k][0], height = line[k][1];
                    for (int a = 0; a <= around; a++)
                    {
                        double th = 2 * Math.PI * a / around;
                        double[] way = Sub(Point(a, after), Point(a, before));
                        // (round the turn, a head radius' worth: the middle has none, and faces up)
                        double[] turn = { -Math.Sin(th) * radius * ahead, (lie(th + 0.02, radius, height) - lie(th - 0.02, radius, height)) / 0.04, Math.Cos(th) * radius * aside };
                        double[] n = radius < 1e-9 ? new[] { 0.0, 1, 0 } : Unit(Cross(way, turn));
                        double dr = line[after][0] - line[before][0], dy = line[after][1] - line[before][1];
                        double[] outward = { Math.Cos(th) * dy, -dr, Math.Sin(th) * dy };
                        if (Dot(n, outward) < 0) n = new[] { -n[0], -n[1], -n[2] };
                        Add(Point(a, k), n, a / (double)around * 2 * Math.PI * 1.3 * R / Tile, along / Tile, line[k][2]);
                    }
                }
                for (int k = 0; k + 1 < rows; k++)
                    for (int a = 0; a < around; a++)
                    {
                        int i = first + k * (around + 1) + a, j = i + around + 1;
                        Tri(i, i + 1, j + 1);
                        Tri(i, j + 1, j);
                    }
            }

            /// <summary>A grid of points, its normals turned to face <paramref name="outward"/> of each; the inside of a cloth with <paramref name="back"/>.</summary>
            public void Grid(int cols, int rows, Func<int, int, double[]> at, Func<int, int, double[]> uv, Func<int, int, double> shade, Func<double[], double[]> outward, bool back)
            {
                int first = Shade.Count;
                for (int a = 0; a <= cols; a++)
                    for (int k = 0; k <= rows; k++)
                    {
                        double[] p = at(a, k), n = Cross(Sub(at(Math.Min(cols, a + 1), k), at(Math.Max(0, a - 1), k)), Sub(at(a, Math.Min(rows, k + 1)), at(a, Math.Max(0, k - 1))));
                        double[] to = outward(p);
                        n = Dot(n, n) < 1e-18 ? Unit(to) : Unit(n);
                        if ((Dot(n, to) < 0) != back) n = new[] { -n[0], -n[1], -n[2] };
                        double[] t = uv(a, k);
                        Add(p, n, t[0], t[1], shade(a, k) * (back ? 0.7 : 1), back);
                    }
                for (int a = 0; a < cols; a++)
                    for (int k = 0; k < rows; k++)
                    {
                        int i = first + a * (rows + 1) + k, j = i + rows + 1;
                        Tri(i, j, j + 1);
                        Tri(i, j + 1, i + 1);
                    }
            }

            /// <summary>An egg at (x, y, z), its half axes, all in head radii.</summary>
            public void Ball(double x, double y, double z, double rx, double ry, double rz, int around, int up, double shade) =>
                Grid(around, up, (a, k) =>
                {
                    double th = 2 * Math.PI * a / around, ph = Math.PI * k / up;
                    return new[] { (x + Math.Cos(th) * Math.Sin(ph) * rx) * R, (y - Math.Cos(ph) * ry) * R, (z + Math.Sin(th) * Math.Sin(ph) * rz) * R };
                }, (a, k) => new[] { a / (double)around * 2 * Math.PI * rx * R / Tile, k / (double)up * Math.PI * ry * R / Tile }, (a, k) => shade, v => new[] { v[0] - x * R, v[1] - y * R, v[2] - z * R }, false);

            /// <summary>A flat bar along a line of points, <paramref name="outward"/> the way its broad face looks: four faces, each lit as itself.</summary>
            public void Bar(List<double[]> line, Func<double[], double[]> outward, double wide, double thick)
            {
                int n = line.Count;
                var corner = new double[n][][];
                var face = new double[n][][];
                for (int k = 0; k < n; k++)
                {
                    double[] at = line[k], way = Unit(Sub(line[Math.Min(n - 1, k + 1)], line[Math.Max(0, k - 1)]));
                    double[] across = Unit(Cross(way, outward(at))), up = Unit(Cross(across, way));
                    double[] C(double s, double t) => new[] { at[0] + across[0] * s * wide / 2 + up[0] * t * thick / 2, at[1] + across[1] * s * wide / 2 + up[1] * t * thick / 2, at[2] + across[2] * s * wide / 2 + up[2] * t * thick / 2 };
                    corner[k] = new[] { C(-1, 1), C(1, 1), C(1, -1), C(-1, -1) };
                    face[k] = new[] { up, across, new[] { -up[0], -up[1], -up[2] }, new[] { -across[0], -across[1], -across[2] } };
                }
                for (int side = 0; side < 4; side++)
                {
                    int first = Shade.Count;
                    for (int k = 0; k < n; k++)
                    {
                        // (beaten by hand: a little lighter and darker along it)
                        double shade = (side == 0 ? 1 : 0.72) * (0.92 + 0.08 * Math.Sin(k * 2.3));
                        Add(corner[k][side], face[k][side], k, 0, shade);
                        Add(corner[k][(side + 1) % 4], face[k][side], k, 1, shade);
                    }
                    for (int k = 0; k + 1 < n; k++)
                    {
                        int i = first + k * 2;
                        Tri(i, i + 1, i + 3);
                        Tri(i, i + 3, i + 2);
                    }
                }
            }
        }
    }
}
