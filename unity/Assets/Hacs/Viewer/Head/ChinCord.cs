using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Hacs.Viewer
{
    /// <summary>
    /// The chin cords of a hat that is tied on (wardrobe.js buildKasa: two tube cords from the pad ring down to a knot under the chin), laid on the man's own head
    /// by the fit (<see cref="HelmetFit"/>), as cloth is: the page drew them for its ball of a head, to a knot at a fixed point (0.52, -1.08, 0) head radii, which
    /// on a lattice head with a real jaw lies inside the chin, so the cords ran into the cheeks and the knot was lost in the jaw.
    /// Each cord is pulled taut over his head from where it leaves the hat (its top, where the fit put the hat) to the knot, a few millimetres off the skin, so it
    /// lies on the cheek and passes under the jaw; the knot is set under his chin on the middle line. Both sides the same rule. Done once a man with the fit.
    /// The cords stay rigid with the head: the jaw's opening (a blend shape of the face) is not followed. No UnityEngine here.
    /// </summary>
    public static class ChinCord
    {
        /// <summary>The fit kinds whose pieces are tied on under the chin (in the original only the straw kasa has chin cords; the jingasa's and the Guan Yu cap's ties hang).</summary>
        public static readonly HashSet<string> Tied = new HashSet<string> { "kasa" };

        /// <summary>A part of a tied piece reaching below this (head radii under the head's middle) is a cord or the knot: the hat itself never comes so low.</summary>
        private const double Below = -0.45;
        /// <summary>The cord's middle off the skin (head radii): its own radius (0.032) and a millimetre's air.</summary>
        private const double CordClear = 0.045;
        /// <summary>The knot's middle off the skin under the chin (head radii): its own radius (0.07) and a millimetre's air.</summary>
        private const double KnotClear = 0.08;
        /// <summary>The middle line's half width, and how far down a point's normal must face to be the chin's underside.</summary>
        private const double Midline = 0.07, UnderChin = -0.6;
        private const int Steps = 16, Iterations = 90;
        private const double Settled = 1e-4;

        /// <summary>A tied piece's cords and knot as baked: each cord's rings (vertex numbers, the top ring first), the knot's vertices.</summary>
        public sealed class Parts
        {
            public readonly List<int[][]> Cords = new List<int[][]>();
            public readonly List<int[]> Knots = new List<int[]>();
            /// <summary>Per triangle offset (into the piece's indices): whether it is a cord's or the knot's (the hat's rigid fit leaves them out).</summary>
            public HashSet<int> Triangles = new HashSet<int>();
            public bool Any => Cords.Count > 0 || Knots.Count > 0;
        }

        private static readonly ConditionalWeakTable<HelmetPiece, Parts> Cache = new ConditionalWeakTable<HelmetPiece, Parts>();
        private static readonly ConditionalWeakTable<HelmetPiece, HelmetPiece> Cut = new ConditionalWeakTable<HelmetPiece, HelmetPiece>();

        /// <summary>A tied hat's cords and knot as a piece of their own (<see cref="Split"/>), or null.</summary>
        public static HelmetPiece CordOf(HelmetPiece hat)
        {
            lock (Cut) return Cut.TryGetValue(hat, out HelmetPiece cord) ? cord : null;
        }

        /// <summary>
        /// Cut a tied hat's cords and knot out into a piece of their own, once, as the looks are loaded (the hat's finish, HelmetLookDress.Straw): the hat keeps its points and
        /// loses their triangles, so it is one mesh for every man, fitted by its matrix; the cords' small piece (the same group, anchor, look and paint) is laid on each head
        /// (<see cref="HelmetFit"/>). <paramref name="r"/> the head radius the hat was baked on. Null: no cords.
        /// </summary>
        public static HelmetPiece Split(HelmetPiece hat, double r)
        {
            lock (Cut)
            {
                if (Cut.TryGetValue(hat, out HelmetPiece had)) return had;
                Parts parts = Find(hat, r);
                if (!parts.Any) return null;
                int[] indices = hat.Indices;
                var keep = new List<int>(indices.Length);
                var cut = new List<int>();
                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    List<int> into = parts.Triangles.Contains(t) ? cut : keep;
                    into.Add(indices[t]); into.Add(indices[t + 1]); into.Add(indices[t + 2]);
                }
                // (its points in their own order: a tube's rings stay ring by ring)
                var used = new SortedSet<int>(cut);
                var map = new Dictionary<int, int>();
                foreach (int v in used) map[v] = map.Count;
                int n = map.Count;
                var cord = new HelmetPiece
                {
                    Key = hat.Key + ":cords", Group = hat.Group, Sheet = hat.Sheet, Anchor = hat.Anchor, Mode = hat.Mode, Relief = hat.Relief, Flags = hat.Flags, FitKind = hat.FitKind,
                    Origin = hat.Origin, Span = hat.Span, MaskPoint = hat.MaskPoint, MaskAxis = hat.MaskAxis, Breadth = hat.Breadth, MaskTint = hat.MaskTint,
                    Positions = new float[n * 3], Normals = new float[n * 3], Uv = new float[n * 2], Rgba = new byte[n * 4], Rough = new byte[n], Metal = new byte[n],
                };
                cord.Vertices = n;
                foreach (KeyValuePair<int, int> pair in map)
                {
                    int o = pair.Key, v = pair.Value;
                    Array.Copy(hat.Positions, o * 3, cord.Positions, v * 3, 3);
                    Array.Copy(hat.Normals, o * 3, cord.Normals, v * 3, 3);
                    Array.Copy(hat.Uv, o * 2, cord.Uv, v * 2, 2);
                    Array.Copy(hat.Rgba, o * 4, cord.Rgba, v * 4, 4);
                    cord.Rough[v] = hat.Rough[o];
                    cord.Metal[v] = hat.Metal[o];
                }
                var cordIndices = new int[cut.Count];
                for (int k = 0; k < cut.Count; k++) cordIndices[k] = map[cut[k]];
                cord.Indices = cordIndices;
                hat.Indices = keep.ToArray();
                Cut.Add(hat, cord);
                return cord;
            }
        }

        /// <summary>
        /// A hat's chin cord made from a few numbers, where no cord is baked into the hat (a kit's iron hat, the ashigaru's jingasa): where the cord leaves the hat on
        /// each side, its colour and thickness. <see cref="Make"/> turns it into a cord piece laid as the kasa's are (<see cref="HelmetFit.Cord"/>).
        /// </summary>
        public sealed class Spec
        {
            /// <summary>Where the cord leaves the hat: degrees round from the front to each side, the height over the head's middle and the reach out from its
            /// upright axis (head radii; the laying puts the top on the skin there, so the reach need only be about right).</summary>
            public double Angle = 82, Height = 0.5, Reach = 0.95;
            /// <summary>The tube's radius (metres) and the knot's (head radii), the tube's rings along it and points round each.</summary>
            public double Tube = 0.0032, Knot = 0.07;
            public int Rings = 11, Sides = 6;
            /// <summary>0xRRGGBB; the fourth colour byte, roughness (0 to 100) and metal (0 to 255) of every point.</summary>
            public uint Colour = 0xd8d0bc;
            public byte Alpha, Rough = 85, Metal;
        }

        /// <summary>
        /// A cord pair and knot made from <paramref name="spec"/> for a head of radius <paramref name="r"/>, in the head's frame: two tubes straight from where they
        /// leave the hat down to a knot under the chin, which <see cref="Lay"/> then lays taut over each man's own head. Its parts are known as made, not found.
        /// </summary>
        public static HelmetPiece Make(Spec spec, double r, string key, string group, int anchor = HelmetMeshFile.AnchorHead)
        {
            int around = spec.Sides + 1, rings = Math.Max(3, spec.Rings);
            int ball = 8, ballAround = 9;
            int n = 2 * rings * around + (ball + 1) * ballAround;
            var piece = new HelmetPiece
            {
                Key = key, Group = group, Anchor = anchor, FitKind = "",
                Positions = new float[n * 3], Normals = new float[n * 3], Uv = new float[n * 2], Rgba = new byte[n * 4], Rough = new byte[n], Metal = new byte[n],
            };
            piece.Vertices = n;
            var parts = new Parts();
            var indices = new List<int>();
            double[] knot = { 0.55 * r, -0.8 * r, 0 };
            int v = 0;
            void Put(double x, double y, double z, double nx, double ny, double nz)
            {
                piece.Positions[v * 3] = (float)x; piece.Positions[v * 3 + 1] = (float)y; piece.Positions[v * 3 + 2] = (float)z;
                piece.Normals[v * 3] = (float)nx; piece.Normals[v * 3 + 1] = (float)ny; piece.Normals[v * 3 + 2] = (float)nz;
                piece.Rgba[v * 4] = (byte)(spec.Colour >> 16); piece.Rgba[v * 4 + 1] = (byte)(spec.Colour >> 8); piece.Rgba[v * 4 + 2] = (byte)spec.Colour; piece.Rgba[v * 4 + 3] = spec.Alpha;
                piece.Rough[v] = spec.Rough; piece.Metal[v] = spec.Metal;
                v++;
            }
            void Grid(int start, int down, int round)
            {
                for (int i = 0; i + 1 < down; i++)
                    for (int j = 0; j + 1 < round; j++)
                    {
                        int a = start + i * round + j, b = a + round;
                        indices.Add(a); indices.Add(b); indices.Add(a + 1);
                        indices.Add(b); indices.Add(b + 1); indices.Add(a + 1);
                    }
            }
            double angle = spec.Angle * Math.PI / 180;
            foreach (double side in new[] { 1.0, -1.0 })
            {
                double[] top = { Math.Cos(angle) * spec.Reach * r, spec.Height * r, side * Math.Sin(angle) * spec.Reach * r };
                double[] along = Unit(knot[0] - top[0], knot[1] - top[1], knot[2] - top[2]);
                double[] across = Cross(along, new[] { 0.0, 0.0, 1.0 });
                double[] u = Unit(across[0], across[1], across[2]);
                double[] w = Cross(along, u);
                int start = v;
                var cord = new int[rings][];
                for (int k = 0; k < rings; k++)
                {
                    double share = k / (double)(rings - 1);
                    cord[k] = new int[around];
                    for (int j = 0; j < around; j++)
                    {
                        double turn = 2 * Math.PI * j / spec.Sides, c = Math.Cos(turn), s = Math.Sin(turn);
                        double nx = c * u[0] + s * w[0], ny = c * u[1] + s * w[1], nz = c * u[2] + s * w[2];
                        cord[k][j] = v;
                        Put(top[0] + (knot[0] - top[0]) * share + nx * spec.Tube, top[1] + (knot[1] - top[1]) * share + ny * spec.Tube, top[2] + (knot[2] - top[2]) * share + nz * spec.Tube, nx, ny, nz);
                    }
                }
                Grid(start, rings, around);
                parts.Cords.Add(cord);
            }
            {
                int start = v;
                var points = new int[(ball + 1) * ballAround];
                for (int i = 0; i <= ball; i++)
                    for (int j = 0; j < ballAround; j++)
                    {
                        double up = Math.PI * i / ball, turn = 2 * Math.PI * j / (ballAround - 1);
                        double nx = Math.Sin(up) * Math.Cos(turn), ny = Math.Cos(up), nz = Math.Sin(up) * Math.Sin(turn);
                        points[i * ballAround + j] = v;
                        Put(knot[0] + nx * spec.Knot * r, knot[1] + ny * spec.Knot * r, knot[2] + nz * spec.Knot * r, nx, ny, nz);
                    }
                Grid(start, ball + 1, ballAround);
                parts.Knots.Add(points);
            }
            // (each triangle wound counter-clockwise seen from outside, as three.js winds its tubes and spheres)
            float[] at = piece.Positions, nn = piece.Normals;
            for (int t = 0; t + 2 < indices.Count; t += 3)
            {
                int a = indices[t] * 3, b = indices[t + 1] * 3, c = indices[t + 2] * 3;
                double ex = at[b] - at[a], ey = at[b + 1] - at[a + 1], ez = at[b + 2] - at[a + 2], fx = at[c] - at[a], fy = at[c + 1] - at[a + 1], fz = at[c + 2] - at[a + 2];
                double dot = (ey * fz - ez * fy) * (nn[a] + nn[b] + nn[c]) + (ez * fx - ex * fz) * (nn[a + 1] + nn[b + 1] + nn[c + 1]) + (ex * fy - ey * fx) * (nn[a + 2] + nn[b + 2] + nn[c + 2]);
                if (dot < 0) { int keep = indices[t + 1]; indices[t + 1] = indices[t + 2]; indices[t + 2] = keep; }
            }
            piece.Indices = indices.ToArray();
            for (int t = 0; t < piece.Indices.Length; t += 3) parts.Triangles.Add(t);
            lock (Cache) Cache.Add(piece, parts);
            return piece;
        }

        /// <summary>The cords and knot of a piece (found once a piece, from its own geometry: the connected parts that reach under the face).</summary>
        public static Parts Of(HelmetPiece piece, double r)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(piece, out Parts had)) return had;
                Parts parts = Find(piece, r);
                Cache.Add(piece, parts);
                return parts;
            }
        }

        private static Parts Find(HelmetPiece piece, double r)
        {
            var parts = new Parts();
            int n = piece.Vertices;
            int[] indices = piece.Indices;
            float[] at = piece.Positions;
            var root = new int[n];
            for (int v = 0; v < n; v++) root[v] = v;
            // (only the points a triangle uses: a hat whose cords were cut out keeps their points, and each alone would pass for a knot)
            var used = new bool[n];
            foreach (int v in indices) used[v] = true;
            int Root(int v) { while (root[v] != v) v = root[v] = root[root[v]]; return v; }
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                root[Root(indices[t])] = Root(indices[t + 1]);
                root[Root(indices[t + 1])] = Root(indices[t + 2]);
            }
            var members = new Dictionary<int, List<int>>();
            for (int v = 0; v < n; v++)
            {
                if (!used[v]) continue;
                int k = Root(v);
                if (!members.TryGetValue(k, out List<int> list)) members[k] = list = new List<int>();
                list.Add(v);
            }
            var taken = new HashSet<int>();
            foreach (KeyValuePair<int, List<int>> part in members)
            {
                List<int> list = part.Value;
                double low = double.PositiveInfinity, z = 0;
                foreach (int v in list) { low = Math.Min(low, at[v * 3 + 1]); z += at[v * 3 + 2]; }
                z /= list.Count;
                if (low > Below * r) continue;
                if (Math.Abs(z) < 0.2 * r)
                {
                    // (a knot is small, under a fifth of the head's radius across: a deep hat's own shell reaching under the face is no knot, and stays the hat's)
                    if (Across(at, list) < KnotMost * r) { parts.Knots.Add(list.ToArray()); taken.Add(part.Key); }
                    continue;
                }
                int[][] rings = Rings(at, list, r);
                if (rings == null) continue;
                parts.Cords.Add(rings);
                taken.Add(part.Key);
            }
            for (int t = 0; t + 2 < indices.Length; t += 3)
                if (taken.Contains(Root(indices[t]))) parts.Triangles.Add(t);
            return parts;
        }

        /// <summary>The most a knot measures across (head radii): the kasa's is 0.14.</summary>
        private const double KnotMost = 0.2;

        /// <summary>A part's size: the longest side of its bounding box.</summary>
        private static double Across(float[] at, List<int> list)
        {
            double x0 = double.PositiveInfinity, y0 = x0, z0 = x0, x1 = double.NegativeInfinity, y1 = x1, z1 = x1;
            foreach (int v in list)
            {
                x0 = Math.Min(x0, at[v * 3]); x1 = Math.Max(x1, at[v * 3]);
                y0 = Math.Min(y0, at[v * 3 + 1]); y1 = Math.Max(y1, at[v * 3 + 1]);
                z0 = Math.Min(z0, at[v * 3 + 2]); z1 = Math.Max(z1, at[v * 3 + 2]);
            }
            return Math.Max(x1 - x0, Math.Max(y1 - y0, z1 - z0));
        }

        /// <summary>
        /// A tube's rings: its vertices in order run ring by ring (three.js TubeGeometry: tubular + 1 rings of radial + 1 points); the ring's size is the least that gives
        /// three or more rings each round (every point of a ring as far from its middle as the others, to a fifth). The top ring first. Null: not a tube.
        /// </summary>
        private static int[][] Rings(float[] at, List<int> list, double r)
        {
            int count = list.Count;
            for (int size = 3; size * 3 <= count; size++)
            {
                if (count % size != 0) continue;
                bool round = true;
                for (int start = 0; start < count && round; start += size)
                {
                    Centre(at, list, start, size, out double cx, out double cy, out double cz);
                    double least = double.PositiveInfinity, most = 0;
                    for (int k = start; k < start + size; k++)
                    {
                        int v = list[k];
                        double dx = at[v * 3] - cx, dy = at[v * 3 + 1] - cy, dz = at[v * 3 + 2] - cz;
                        double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        least = Math.Min(least, d); most = Math.Max(most, d);
                    }
                    if (most < 1e-6 || most > 0.2 * r || least < 0.8 * most) round = false;
                }
                if (!round) continue;
                var rings = new int[count / size][];
                for (int k = 0; k < rings.Length; k++)
                {
                    rings[k] = new int[size];
                    for (int j = 0; j < size; j++) rings[k][j] = list[k * size + j];
                }
                Centre(at, list, 0, size, out _, out double first, out _);
                Centre(at, list, count - size, size, out _, out double last, out _);
                if (last > first) Array.Reverse(rings);
                return rings;
            }
            return null;
        }

        /// <summary>A ring's middle: the mean of its distinct points (a tube's seam holds its first point twice).</summary>
        private static void Centre(float[] at, List<int> list, int start, int size, out double cx, out double cy, out double cz)
        {
            cx = cy = cz = 0;
            int distinct = 0;
            for (int k = start; k < start + size; k++)
            {
                int v = list[k];
                bool again = false;
                for (int j = start; j < k && !again; j++)
                {
                    int u = list[j];
                    again = Math.Abs(at[u * 3] - at[v * 3]) < 1e-7 && Math.Abs(at[u * 3 + 1] - at[v * 3 + 1]) < 1e-7 && Math.Abs(at[u * 3 + 2] - at[v * 3 + 2]) < 1e-7;
                }
                if (again) continue;
                cx += at[v * 3]; cy += at[v * 3 + 1]; cz += at[v * 3 + 2];
                distinct++;
            }
            cx /= distinct; cy /= distinct; cz /= distinct;
        }

        // ---- the head

        /// <summary>
        /// The head's points a cord may lie on: those of its side of the face round the line from its top to the knot, sorted into cells of <see cref="SkinCell"/> head radii
        /// (a point's nearest is looked for in its cell and those round it: some tens of points, not the lattice's thousands).
        /// </summary>
        private sealed class Skin
        {
            public double[] P, N;
            public int Count;
            public double Cell;
            public readonly Dictionary<(int, int, int), List<int>> Cells = new Dictionary<(int, int, int), List<int>>();
            public (int, int, int) CellOf(double x, double y, double z) => ((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell), (int)Math.Floor(z / Cell));
        }

        private const double SkinCell = 0.12;

        private static Skin SkinOf(FitHead head, float[] points, float[] normals, double r, double[] from, double[] to)
        {
            var p = new List<double>();
            var nn = new List<double>();
            double side = Math.Sign(from[2]), reach = 0.35 * r;
            for (int i = 0; i < head.Count; i++)
            {
                double x = points[i * 3], y = points[i * 3 + 1], z = points[i * 3 + 2];
                if (z * side < -0.1 * r) continue;
                if (x < Math.Min(from[0], to[0]) - reach || x > Math.Max(from[0], to[0]) + reach || y < Math.Min(from[1], to[1]) - reach || y > Math.Max(from[1], to[1]) + reach) continue;
                p.Add(x); p.Add(y); p.Add(z);
                nn.Add(normals[i * 3]); nn.Add(normals[i * 3 + 1]); nn.Add(normals[i * 3 + 2]);
            }
            var skin = new Skin { P = p.ToArray(), N = nn.ToArray(), Count = p.Count / 3, Cell = SkinCell * r };
            for (int i = 0; i < skin.Count; i++)
            {
                var at = skin.CellOf(skin.P[i * 3], skin.P[i * 3 + 1], skin.P[i * 3 + 2]);
                if (!skin.Cells.TryGetValue(at, out List<int> list)) skin.Cells[at] = list = new List<int>();
                list.Add(i);
            }
            return skin;
        }

        /// <summary>The point of the skin nearest (x, y, z): among the cells round its own; all of them when none is near (a point deep inside the head).</summary>
        private static int Nearest(Skin skin, double x, double y, double z)
        {
            int best = -1;
            double least = double.PositiveInfinity;
            double[] p = skin.P;
            var (cx, cy, cz) = skin.CellOf(x, y, z);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        if (!skin.Cells.TryGetValue((cx + i, cy + j, cz + k), out List<int> list)) continue;
                        foreach (int n in list)
                        {
                            double dx = p[n * 3] - x, dy = p[n * 3 + 1] - y, dz = p[n * 3 + 2] - z;
                            double d = dx * dx + dy * dy + dz * dz;
                            if (d < least) { least = d; best = n; }
                        }
                    }
            if (best >= 0) return best;
            best = 0;
            for (int i = 0, k = 0; i < skin.Count; i++, k += 3)
            {
                double dx = p[k] - x, dy = p[k + 1] - y, dz = p[k + 2] - z;
                double d = dx * dx + dy * dy + dz * dz;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }

        /// <summary>Push a point out of the skin to <paramref name="clear"/> over it (along the nearest point's normal); how far it moved.</summary>
        private static double Clear(Skin skin, double[] q, double clear, bool onto = false)
        {
            double moved = 0;
            for (int again = 0; again < 2; again++)
            {
                int i = Nearest(skin, q[0], q[1], q[2]) * 3;
                double nx = skin.N[i], ny = skin.N[i + 1], nz = skin.N[i + 2];
                double d = (q[0] - skin.P[i]) * nx + (q[1] - skin.P[i + 1]) * ny + (q[2] - skin.P[i + 2]) * nz;
                if (d >= clear && !onto) break;
                q[0] += nx * (clear - d); q[1] += ny * (clear - d); q[2] += nz * (clear - d);
                moved += Math.Abs(clear - d);
            }
            return moved;
        }

        /// <summary>
        /// Where the knot goes: under the chin on the middle line, off the skin by the knot's size. The chin's underside is the lowest point of the face's middle line whose skin faces
        /// down (the nose's and the lips' undersides face down too, higher up; the neck under the jaw faces forward). False: no chin found.
        /// </summary>
        public static bool KnotOf(FitHead head, float[] points, float[] normals, double r, out double[] knot)
        {
            knot = null;
            int best = -1;
            for (int i = 0; i < head.Count; i++)
            {
                double x = points[i * 3], y = points[i * 3 + 1], z = points[i * 3 + 2];
                if (Math.Abs(z) > Midline * r || x < 0.3 * r || y > -0.3 * r || normals[i * 3 + 1] > UnderChin) continue;
                if (best < 0 || y < points[best * 3 + 1]) best = i;
            }
            if (best < 0) return false;
            // (the normal of the middle line's point, its sideways part dropped: the knot hangs straight under the chin)
            double nx = normals[best * 3], ny = normals[best * 3 + 1];
            double length = Math.Sqrt(nx * nx + ny * ny);
            if (length < 1e-6) { nx = 0; ny = -1; length = 1; }
            knot = new[] { points[best * 3] + nx / length * KnotClear * r, points[best * 3 + 1] + ny / length * KnotClear * r, 0.0 };
            return true;
        }

        /// <summary>A cord's path pulled taut over the skin from <paramref name="from"/> to <paramref name="to"/>, <see cref="Steps"/> points.</summary>
        private static double[][] Taut(Skin skin, double[] from, double[] to, double r)
        {
            var path = new double[Steps][];
            for (int i = 0; i < Steps; i++)
            {
                double s = i / (double)(Steps - 1);
                path[i] = new[] { from[0] + (to[0] - from[0]) * s, from[1] + (to[1] - from[1]) * s, from[2] + (to[2] - from[2]) * s };
            }
            var next = new double[Steps][];
            for (int i = 0; i < Steps; i++) next[i] = new double[3];
            for (int pass = 0; pass < Iterations; pass++)
            {
                for (int i = 1; i < Steps - 1; i++)
                    for (int k = 0; k < 3; k++) next[i][k] = 0.5 * (path[i - 1][k] + path[i + 1][k]);
                double most = 0;
                for (int i = 1; i < Steps - 1; i++)
                {
                    double x = path[i][0], y = path[i][1], z = path[i][2];
                    for (int k = 0; k < 3; k++) path[i][k] = next[i][k];
                    Clear(skin, path[i], CordClear * r);
                    double dx = path[i][0] - x, dy = path[i][1] - y, dz = path[i][2] - z;
                    most = Math.Max(most, dx * dx + dy * dy + dz * dz);
                }
                // (settled: no point moves a tenth of a millimetre more)
                if (pass > 8 && most < Settled * Settled) break;
            }
            return path;
        }

        /// <summary>The path's point at a share of its length.</summary>
        private static double[] Along(double[][] path, double[] lengths, double share)
        {
            double want = share * lengths[lengths.Length - 1];
            int i = 1;
            while (i < lengths.Length - 1 && lengths[i] < want) i++;
            double span = lengths[i] - lengths[i - 1];
            double s = span < 1e-12 ? 0 : (want - lengths[i - 1]) / span;
            return new[] { path[i - 1][0] + (path[i][0] - path[i - 1][0]) * s, path[i - 1][1] + (path[i][1] - path[i - 1][1]) * s, path[i - 1][2] + (path[i][2] - path[i - 1][2]) * s };
        }

        /// <summary>Frames along a line of points: its tangents and two normals carried along it without twisting (the first normal square to the tangent, toward the face).</summary>
        private static void Frames(double[][] c, out double[][] t, out double[][] u, out double[][] w)
        {
            int n = c.Length;
            t = new double[n][]; u = new double[n][]; w = new double[n][];
            for (int k = 0; k < n; k++)
            {
                double[] a = c[Math.Max(0, k - 1)], b = c[Math.Min(n - 1, k + 1)];
                t[k] = Unit(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
            }
            double[] up = { 1, 0, 0 };
            for (int k = 0; k < n; k++)
            {
                double[] prev = k == 0 ? Cross(t[0], Cross(up, t[0])) : u[k - 1];
                double d = prev[0] * t[k][0] + prev[1] * t[k][1] + prev[2] * t[k][2];
                u[k] = Unit(prev[0] - d * t[k][0], prev[1] - d * t[k][1], prev[2] - d * t[k][2]);
                w[k] = Cross(t[k], u[k]);
            }
        }

        private static double[] Unit(double x, double y, double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z);
            return l < 1e-12 ? new double[] { 0, -1, 0 } : new[] { x / l, y / l, z / l };
        }

        private static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        /// <summary>
        /// Lay the cords and the knot of one piece of a tied group on the head: <paramref name="laid"/> (the piece's fitted positions, the head's frame) and <paramref name="normals"/>
        /// (its fitted normals) changed at the cords' and the knot's points. Returns the points moved.
        /// </summary>
        public static int Lay(FitHead head, float[] points, float[] headNormals, double r, Parts parts, HelmetPiece piece, float[] laid, float[] normals)
        {
            if (!KnotOf(head, points, headNormals, r, out double[] knot)) return 0;
            int moved = 0;
            foreach (int[][] rings in parts.Cords)
            {
                int m = rings.Length;
                // the cord as made (where the hat's fit put it): its rings' middles
                var was = new double[m][];
                for (int k = 0; k < m; k++)
                {
                    var list = new List<int>(rings[k]);
                    Centre(laid, list, 0, list.Count, out double cx, out double cy, out double cz);
                    was[k] = new[] { cx, cy, cz };
                }
                // its new line: taut over the skin from its top, where it comes from under the pad ring onto the temple, to the knot; the rings spread evenly along it
                Skin skin = SkinOf(head, points, headNormals, r, was[0], knot);
                if (skin.Count == 0) continue;
                var top = new[] { was[0][0], was[0][1], was[0][2] };
                Clear(skin, top, CordClear * r, onto: true);
                double[][] path = Taut(skin, top, knot, r);
                var lengths = new double[path.Length];
                for (int i = 1; i < path.Length; i++)
                {
                    double dx = path[i][0] - path[i - 1][0], dy = path[i][1] - path[i - 1][1], dz = path[i][2] - path[i - 1][2];
                    lengths[i] = lengths[i - 1] + Math.Sqrt(dx * dx + dy * dy + dz * dz);
                }
                var now = new double[m][];
                for (int k = 0; k < m; k++) now[k] = Along(path, lengths, k / (double)(m - 1));
                // (a ring spread between two of the path's points is on their chord, which cuts in under the chin's curve: off the skin again, all but the knot's)
                for (int k = 1; k < m - 1; k++) Clear(skin, now[k], CordClear * r);
                Frames(was, out double[][] t0, out double[][] u0, out double[][] w0);
                Frames(now, out double[][] t1, out double[][] u1, out double[][] w1);
                for (int k = 0; k < m; k++)
                    foreach (int v in rings[k])
                    {
                        double ox = laid[v * 3] - was[k][0], oy = laid[v * 3 + 1] - was[k][1], oz = laid[v * 3 + 2] - was[k][2];
                        double a = ox * t0[k][0] + oy * t0[k][1] + oz * t0[k][2], b = ox * u0[k][0] + oy * u0[k][1] + oz * u0[k][2], c = ox * w0[k][0] + oy * w0[k][1] + oz * w0[k][2];
                        for (int q = 0; q < 3; q++) laid[v * 3 + q] = (float)(now[k][q] + a * t1[k][q] + b * u1[k][q] + c * w1[k][q]);
                        double nx = normals[v * 3], ny = normals[v * 3 + 1], nz = normals[v * 3 + 2];
                        double na = nx * t0[k][0] + ny * t0[k][1] + nz * t0[k][2], nb = nx * u0[k][0] + ny * u0[k][1] + nz * u0[k][2], nc = nx * w0[k][0] + ny * w0[k][1] + nz * w0[k][2];
                        for (int q = 0; q < 3; q++) normals[v * 3 + q] = (float)(na * t1[k][q] + nb * u1[k][q] + nc * w1[k][q]);
                        moved++;
                    }
            }
            foreach (int[] part in parts.Knots)
            {
                var list = new List<int>(part);
                Centre(laid, list, 0, list.Count, out double cx, out double cy, out double cz);
                foreach (int v in part)
                {
                    laid[v * 3] += (float)(knot[0] - cx); laid[v * 3 + 1] += (float)(knot[1] - cy); laid[v * 3 + 2] += (float)(knot[2] - cz);
                    moved++;
                }
            }
            return moved;
        }
    }
}
