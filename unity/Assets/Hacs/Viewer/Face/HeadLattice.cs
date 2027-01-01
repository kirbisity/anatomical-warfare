using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A head built on the lattice (headlattice.js buildLatticeHead's result, the cast path): the JS's arrays, its doubles kept where it had them and its Float32Arrays as float[].</summary>
    public sealed class LatticeHead
    {
        /// <summary>The points (x, y, z a vertex, head local, the radius applied), doubles as `final.flat()`.</summary>
        public double[] Positions;
        public float[] Normals, Tangents;
        /// <summary>Texture coordinates and per-vertex colours as the JS's arrays of doubles.</summary>
        public double[] Uvs, Colors;
        public int[] Indices, FarIndices;
        public double MouthY, EarZ;
        public int Rows, Stride, LidRow;
        /// <summary>(G5c) The points in unit space (the JS's `unit`: headExpressions' input) and the lattice's rows' atlas rows (`grid.rows`).</summary>
        public double[] Unit, RowValues;
        public bool Coarse;
        /// <summary>
        /// (round 16, the main look only) How far down the skirt each vertex is (0 at the jaw line, 1 where it ends in the neck, negative above the
        /// jaw line, by the atlas rows; the closing ring's 0), and the neck's own normal its column lands on (x, y, z a vertex, head local). Null
        /// where the head has no skirt. The showcase's face feathers the skirt into the neck by them (HacsUrpForward: _HeadFeather); the positions and normals are as they were.
        /// </summary>
        public float[] SkirtShares, SkirtNeckNormals;
        /// <summary>The vertices on the head's sides, whose nearest is an ear's texture coordinate (uvAt).</summary>
        internal int[] Sides;
        /// <summary>(a made face) The landmarks as its sculpt left them (solver.js `head.sculpted.marks`: its expressions are worked out on them), or null: a head with no sculpt.</summary>
        public Dictionary<string, double[]> SculptMarks;

        public int Vertices => Positions.Length / 3;

        /// <summary>uvAt: texture coordinates for a point near the head (an ear), in the head's local space: the nearest side point's.</summary>
        public void UvAt(double x, double y, double z, out double u, out double v)
        {
            int nearest = Sides[0];
            double least = double.PositiveInfinity;
            foreach (int vertex in Sides)
            {
                double dx = Positions[vertex * 3] - x, dy = Positions[vertex * 3 + 1] - y, dz = Positions[vertex * 3 + 2] - z;
                double distance = JsMath.Pow(dx, 2) + JsMath.Pow(dy, 2) + JsMath.Pow(dz, 2);
                if (distance < least) { nearest = vertex; least = distance; }
            }
            u = Uvs[nearest * 2];
            v = Uvs[nearest * 2 + 1];
        }
    }

    /// <summary>
    /// src/headlattice.js: the head of a photo face on the head model. A lattice of points laid out on the photo atlas, mixed from the five base heads
    /// by the cast's shares, plus the face's own residual, bent by the body's morph; the skirt that runs its skin onto the body's neck; normals and
    /// tangents per point; the colours painted per vertex. Ported in the source's order of operations (doubles where the JS has numbers, float where
    /// it stores a Float32Array). A made face's sculptor (`sculpt`: <see cref="IMadeFace"/>) runs on the points in unit space once the body's morph has moved them.
    /// </summary>
    public static class HeadLattice
    {
        /// <summary>
        /// (w4r, the photo heads' garbage) A build's working arrays, kept and used again by the next build. Its in-between arrays (the half lattice, the
        /// mirrored and own points, the skirt's wall, the ground's mix) are every build's: each thread has its own, one for each lattice size (<see cref="LocalFor"/>). With
        /// <see cref="Outputs"/> the head's own arrays are taken from it too, so the head is only good until the scratch is given back: a crowd photo
        /// head's, whose shape is dropped once its mesh has it. Every array taken is written whole by its build before it is read (or cleared first).
        /// </summary>
        public sealed class Scratch
        {
            public bool Outputs;
            internal double[] Half, Unit, Own, Wall, HalfMixed, Mixed, Scaled, Final, FinalUnit, Uvs, Colors;
            internal float[] WallNormals, Normals, Tangents, LiftSum, LiftWeight, LiftA, LiftB, LiftResult, SkirtShares, SkirtNeck;
            internal float[] Positions32, Normals32, Tangents32, Uvs32, Colours32, SkullColours, Residual, Table;
            internal int[] Sides;
            internal readonly List<int> SidesFound = new List<int>();

            /// <summary>The slot's array if it is <paramref name="n"/> long, else a new one put in the slot.</summary>
            internal static T[] Take<T>(ref T[] slot, int n)
            {
                if (slot == null || slot.Length != n) slot = new T[n];
                return slot;
            }
        }

        [ThreadStatic] private static Scratch[] _locals;

        /// <summary>This thread's scratch for the in-between arrays (never for a head's own), one for each sex's lattice, coarse or whole, so their sizes do not trade places.</summary>
        internal static Scratch LocalFor(bool female, bool coarse)
        {
            Scratch[] locals = _locals ??= new Scratch[4];
            int k = (female ? 1 : 0) + (coarse ? 2 : 0);
            return locals[k] ??= new Scratch();
        }

        // (w4r) the triangles of a lattice, the same for every head of its size: made once, read only
        private static readonly ConcurrentDictionary<(int, int), int[]> IndicesMade = new ConcurrentDictionary<(int, int), int[]>();
        private static readonly ConcurrentDictionary<(int, int, int, int, int), int[]> ThinnedMade = new ConcurrentDictionary<(int, int, int, int, int), int[]>();

        private static int[] SidesInto(List<int> sides, Scratch ws)
        {
            int[] into = Scratch.Take(ref ws.Sides, sides.Count);
            sides.CopyTo(into);
            return into;
        }

        private static int[] IndicesOf(int rowCount, int stride)
        {
            if (!IndicesMade.TryGetValue((rowCount, stride), out int[] made)) IndicesMade[(rowCount, stride)] = made = LatticeIndices(rowCount, stride);
            return made;
        }

        private static int[] FarIndicesOf(double[] rows, int stride)
        {
            LipRows(rows, PhotoHead.MouthRowAt, out int upper, out int lower);
            var key = (rows.Length, stride, Far, upper, lower);
            if (!ThinnedMade.TryGetValue(key, out int[] made)) ThinnedMade[key] = made = ThinnedIndices(rows.Length, stride, Far, new[] { upper, lower });
            return made;
        }

        public const double FaceSpan = 0.2, JitterRows = 0.05, JitterRound = 0.9, LidAt = 0.88;
        public const int Coarse = 2, Far = 2;
        private const double SkirtSteep = 2, SkirtInset = 0.05, SkirtLean = 0.7, SkirtCover = 0.015, SkirtLit = 0.08;
        private const double DropFrom = 0.08, DropTo = 0.12;
        /// <summary>The under-jaw's lean below level where the skirt leaves the jaw line under the jaw's body (radians, 35 degrees): with the neck going down, an angle of about 125 degrees between them.</summary>
        private const double UnderLean = 0.61;
        private const double EarRound0 = 0.15, EarRound1 = 0.4, EarRows0 = 0.3, EarRows1 = 0.8;

        /// <summary>mirrorShares: the whole lattice's shares round for a half's.</summary>
        public static double[] MirrorShares(double[] dus)
        {
            var result = new double[dus.Length * 2 - 1];
            for (int c = 0; c < dus.Length - 1; c++) result[c] = -dus[dus.Length - 1 - c];
            for (int c = 0; c < dus.Length; c++) result[dus.Length - 1 + c] = dus[c];
            return result;
        }

        /// <summary>mirrorLattice: a half lattice's points (rows x columns x 3) as the whole one's (rows x (2 columns - 1) x 3), the back's seam at both ends.</summary>
        public static double[] MirrorLattice(double[] half, int rows, int columns) => MirrorLattice(half, rows, columns, null);

        /// <summary><see cref="MirrorLattice(double[], int, int)"/> into <paramref name="into"/> (every element written), or a new array.</summary>
        public static double[] MirrorLattice(double[] half, int rows, int columns, double[] into)
        {
            int stride = columns * 2 - 1;
            double[] whole = into ?? new double[rows * stride * 3];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < stride; c++)
                {
                    int from = c < columns - 1 ? columns - 1 - c : c - (columns - 1);
                    bool mirrored = c < columns - 1;
                    int s = (r * columns + from) * 3, d = (r * stride + c) * 3;
                    whole[d] = half[s];
                    whole[d + 1] = half[s + 1];
                    whole[d + 2] = mirrored ? -half[s + 2] : half[s + 2];
                }
            }
            return whole;
        }

        /// <summary>latticeShares: a head's shares of a sex's lattices, in the lattices' order, none below zero and summing to one; weights over the data's bases (null: even).</summary>
        public static double[] LatticeShares(FaceData data, FaceData.Lattice lattice, double[] weights)
        {
            int n = lattice.Names.Length;
            var given = new double[n];
            double total = 0;
            for (int k = 0; k < n; k++)
            {
                double v = 0;
                int at = Array.IndexOf(data.Bases, lattice.Names[k]);
                if (weights != null && at >= 0) v = weights[at];
                given[k] = Math.Max(0, double.IsNaN(v) ? 0 : v);
                total += given[k];
            }
            var shares = new double[n];
            for (int k = 0; k < n; k++) shares[k] = total > 1e-9 ? given[k] / total : 1.0 / n;
            return shares;
        }

        /// <summary>latticeIndices: the lattice's triangles, two for each cell.</summary>
        public static int[] LatticeIndices(int rowCount, int stride)
        {
            var indices = new int[(rowCount - 1) * (stride - 1) * 6];
            int at = 0;
            for (int row = 0; row < rowCount - 1; row++)
            {
                for (int column = 0; column < stride - 1; column++)
                {
                    int a = row * stride + column, b = a + stride;
                    indices[at++] = a; indices[at++] = a + 1; indices[at++] = b;
                    indices[at++] = b; indices[at++] = a + 1; indices[at++] = b + 1;
                }
            }
            return indices;
        }

        /// <summary>latticeLipRows: [the upper lip's last row, the lower lip's first].</summary>
        public static void LipRows(double[] rows, double mouthRow, out int upper, out int lower)
        {
            lower = -1;
            for (int k = 0; k < rows.Length; k++) if (rows[k] >= mouthRow) { lower = k; break; }
            if (lower < 1) lower = rows.Length - 1;
            upper = lower - 1;
        }

        /// <summary>thinnedIndices: the triangles of every <paramref name="step"/>-th row and column of a whole lattice, the last row and the seam's columns always kept, and the rows of <paramref name="keep"/>.</summary>
        public static int[] ThinnedIndices(int rowCount, int stride, int step, int[] keep)
        {
            List<int> Kept(int count)
            {
                var list = new List<int>();
                for (int index = 0; index < count - 1; index += step) list.Add(index);
                list.Add(count - 1);
                return list;
            }
            int middle = (stride - 1) / 2;
            List<int> half = Kept(middle + 1);
            var columns = new List<int>();
            for (int k = half.Count - 1; k >= 1; k--) columns.Add(middle - half[k]);
            foreach (int k in half) columns.Add(middle + k);
            var rowSet = new List<int>(Kept(rowCount));
            foreach (int k in keep) if (!rowSet.Contains(k)) rowSet.Add(k);
            rowSet.Sort();
            var indices = new List<int>();
            for (int row = 0; row < rowSet.Count - 1; row++)
            {
                for (int column = 0; column < columns.Count - 1; column++)
                {
                    int a = rowSet[row] * stride + columns[column];
                    int a1 = rowSet[row] * stride + columns[column + 1];
                    int b = rowSet[row + 1] * stride + columns[column];
                    int b1 = rowSet[row + 1] * stride + columns[column + 1];
                    indices.Add(a); indices.Add(a1); indices.Add(b); indices.Add(b); indices.Add(a1); indices.Add(b1);
                }
            }
            return indices.ToArray();
        }

        /// <summary>gridNormals: each point's normal, its triangles' normals summed by their area, the seam's two columns and each pole's row made one. <paramref name="points"/>: x, y, z a point.</summary>
        public static float[] GridNormals(double[] points, int rowCount, int stride) => GridNormals(points, rowCount, stride, null);

        /// <summary><see cref="GridNormals(double[], int, int)"/> into <paramref name="into"/> (cleared first: the normals are summed), or a new array.</summary>
        public static float[] GridNormals(double[] points, int rowCount, int stride, float[] into)
        {
            int count = points.Length / 3;
            float[] normals = into ?? new float[count * 3];
            if (into != null) Array.Clear(into, 0, into.Length);
            void Add(int vertex, double nx, double ny, double nz)
            {
                normals[vertex * 3] = (float)(normals[vertex * 3] + nx);
                normals[vertex * 3 + 1] = (float)(normals[vertex * 3 + 1] + ny);
                normals[vertex * 3 + 2] = (float)(normals[vertex * 3 + 2] + nz);
            }
            void Cross(int o, int p, int q, out double x, out double y, out double z)
            {
                double e1x = points[p * 3] - points[o * 3], e1y = points[p * 3 + 1] - points[o * 3 + 1], e1z = points[p * 3 + 2] - points[o * 3 + 2];
                double e2x = points[q * 3] - points[o * 3], e2y = points[q * 3 + 1] - points[o * 3 + 1], e2z = points[q * 3 + 2] - points[o * 3 + 2];
                x = e1y * e2z - e1z * e2y;
                y = e1z * e2x - e1x * e2z;
                z = e1x * e2y - e1y * e2x;
            }
            for (int row = 0; row < rowCount - 1; row++)
            {
                for (int column = 0; column < stride - 1; column++)
                {
                    int a = row * stride + column, b = a + stride;
                    Cross(a, a + 1, b, out double fx, out double fy, out double fz);
                    Cross(b, a + 1, b + 1, out double sx, out double sy, out double sz);
                    Add(a, fx, fy, fz); Add(a + 1, fx, fy, fz); Add(b, fx, fy, fz);
                    Add(b, sx, sy, sz); Add(a + 1, sx, sy, sz); Add(b + 1, sx, sy, sz);
                }
            }
            for (int row = 0; row < rowCount; row++)
            {
                int left = row * stride, right = row * stride + stride - 1;
                for (int axis = 0; axis < 3; axis++)
                {
                    float sum = (float)((double)normals[left * 3 + axis] + normals[right * 3 + axis]);
                    normals[left * 3 + axis] = sum;
                    normals[right * 3 + axis] = sum;
                }
            }
            foreach (int row in new[] { 0, rowCount - 1 })
            {
                double s0 = 0, s1 = 0, s2 = 0;
                for (int column = 0; column < stride; column++)
                {
                    int at = (row * stride + column) * 3;
                    s0 += normals[at]; s1 += normals[at + 1]; s2 += normals[at + 2];
                }
                for (int column = 0; column < stride; column++)
                {
                    int at = (row * stride + column) * 3;
                    normals[at] = (float)s0; normals[at + 1] = (float)s1; normals[at + 2] = (float)s2;
                }
            }
            for (int vertex = 0; vertex < count; vertex++)
            {
                double length = JsMath.Hypot(normals[vertex * 3], normals[vertex * 3 + 1], normals[vertex * 3 + 2]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                for (int axis = 0; axis < 3; axis++) normals[vertex * 3 + axis] = (float)(normals[vertex * 3 + axis] / length);
            }
            return normals;
        }

        /// <summary>gridTangents: each point's tangent for the normal map (x, y, z and the bitangent's sign, -1): the way round the head squared to the point's normal.</summary>
        public static float[] GridTangents(double[] points, float[] normals, int rowCount, int stride) => GridTangents(points, normals, rowCount, stride, null);

        /// <summary><see cref="GridTangents(double[], float[], int, int)"/> into <paramref name="into"/> (every element written), or a new array.</summary>
        public static float[] GridTangents(double[] points, float[] normals, int rowCount, int stride, float[] into)
        {
            int count = points.Length / 3;
            float[] tangents = into ?? new float[count * 4];
            for (int row = 0; row < rowCount; row++)
            {
                int from = Math.Min(rowCount - 2, Math.Max(1, row));
                for (int column = 0; column < stride; column++)
                {
                    int vertex = row * stride + column;
                    double nx = normals[vertex * 3], ny = normals[vertex * 3 + 1], nz = normals[vertex * 3 + 2];
                    int before, after;
                    if (column == 0 || column == stride - 1) { before = stride - 2; after = 1; } else { before = column - 1; after = column + 1; }
                    int p = from * stride + before, q = from * stride + after;
                    double t0 = points[q * 3] - points[p * 3], t1 = points[q * 3 + 1] - points[p * 3 + 1], t2 = points[q * 3 + 2] - points[p * 3 + 2];
                    double along = t0 * nx + t1 * ny + t2 * nz;
                    t0 -= along * nx; t1 -= along * ny; t2 -= along * nz;
                    double length = JsMath.Hypot(t0, t1, t2);
                    double f0, f1, f2;
                    if (length < 1e-9) { f0 = nz; f1 = 0; f2 = -nx; } else { f0 = t0; f1 = t1; f2 = t2; }
                    double size = JsMath.Hypot(f0, f1, f2);
                    if (size == 0 || double.IsNaN(size)) size = 1;
                    tangents[vertex * 4] = (float)(f0 / size);
                    tangents[vertex * 4 + 1] = (float)(f1 / size);
                    tangents[vertex * 4 + 2] = (float)(f2 / size);
                    tangents[vertex * 4 + 3] = -1f;
                }
            }
            return tangents;
        }

        /// <summary>tablePoint: a ground table's surface in direction (x, y, z), head radii.</summary>
        public static void TablePoint(float[] table, int polars, int azimuths, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            double length = JsMath.Hypot(x, y, z);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double row = Math.Min(polars - 1e-6, (JsMath.Acos(Math.Max(-1, Math.Min(1, y / length))) / Math.PI) * polars);
            double columnRaw = ((JsMath.Atan2(z, x) + Math.PI) / (2 * Math.PI)) * azimuths;
            double column = columnRaw % azimuths;
            if (column < 0) column += 0;
            int r0 = (int)Math.Floor(row);
            int c0 = (int)Math.Floor(column) % azimuths;
            int c1 = (c0 + 1) % azimuths;
            double fr = row - r0;
            double fc = column - Math.Floor(column);
            double At(int r, int c) => table[r * azimuths + c];
            double radius = (At(r0, c0) * (1 - fc) + At(r0, c1) * fc) * (1 - fr) + (At(r0 + 1, c0) * (1 - fc) + At(r0 + 1, c1) * fc) * fr;
            ox = (x / length) * radius;
            oy = (y / length) * radius;
            oz = (z / length) * radius;
        }

        /// <summary>groundLift: how far a head's own points stand out past the points they were mixed from, as a ground table's entries (polars + 1 by azimuths).</summary>
        public static float[] GroundLift(double[] from, double[] to, int polars, int azimuths) => GroundLift(from, to, polars, azimuths, null);

        /// <summary><see cref="GroundLift(double[], double[], int, int)"/> in a scratch's arrays (the result too: read once by the caller), or new ones.</summary>
        internal static float[] GroundLift(double[] from, double[] to, int polars, int azimuths, Scratch ws)
        {
            int rows = polars + 1;
            float[] sum = ws != null ? Scratch.Take(ref ws.LiftSum, rows * azimuths) : new float[rows * azimuths];
            float[] weight = ws != null ? Scratch.Take(ref ws.LiftWeight, rows * azimuths) : new float[rows * azimuths];
            if (ws != null) { Array.Clear(sum, 0, sum.Length); Array.Clear(weight, 0, weight.Length); }
            int count = from.Length / 3;
            for (int vertex = 0; vertex < count; vertex++)
            {
                double px = from[vertex * 3], py = from[vertex * 3 + 1], pz = from[vertex * 3 + 2];
                double length = JsMath.Hypot(px, py, pz);
                if (length < 1e-9) continue;
                double change = JsMath.Hypot(to[vertex * 3], to[vertex * 3 + 1], to[vertex * 3 + 2]) - length;
                double row = Math.Min(polars - 1e-6, (JsMath.Acos(Math.Max(-1, Math.Min(1, py / length))) / Math.PI) * polars);
                double column = ((JsMath.Atan2(pz, px) + Math.PI) / (2 * Math.PI)) * azimuths;
                int r0 = (int)Math.Floor(row), c0 = (int)Math.Floor(column);
                for (int k = 0; k < 4; k++)
                {
                    int r = k < 2 ? r0 : r0 + 1, c = (k & 1) == 0 ? c0 : c0 + 1;
                    double share = k == 0 ? (1 - (row - r0)) * (1 - (column - c0))
                        : k == 1 ? (1 - (row - r0)) * (column - c0)
                        : k == 2 ? (row - r0) * (1 - (column - c0))
                        : (row - r0) * (column - c0);
                    int index = r * azimuths + (c % azimuths);
                    sum[index] = (float)(sum[index] + share * change);
                    weight[index] = (float)(weight[index] + share);
                }
            }
            float[] lift = ws != null ? Scratch.Take(ref ws.LiftA, sum.Length) : new float[sum.Length];
            for (int i = 0; i < lift.Length; i++) lift[i] = weight[i] > 1e-6 ? (float)(sum[i] / weight[i]) : float.NaN;
            double Around(float[] table, int r, int c, bool own)
            {
                double total = 0;
                int n = 0;
                for (int k = 0; k < 5; k++)
                {
                    int dr = k == 1 ? -1 : k == 2 ? 1 : 0, dc = k == 3 ? -1 : k == 4 ? 1 : 0;
                    if ((dr == 0 && dc == 0 && !own) || r + dr < 0 || r + dr >= rows) continue;
                    float value = table[(r + dr) * azimuths + ((c + dc + azimuths) % azimuths)];
                    if (!float.IsNaN(value)) { total += value; n++; }
                }
                return n > 0 ? total / n : double.NaN;
            }
            bool AnyNaN(float[] a) { foreach (float v in a) if (float.IsNaN(v)) return true; return false; }
            for (int pass = 0; pass < rows && AnyNaN(lift); pass++)
            {
                // (w4r: the two scratch arrays in turn; each pass writes every entry of the other from the last)
                float[] next = ws == null ? new float[lift.Length] : lift == ws.LiftA ? Scratch.Take(ref ws.LiftB, lift.Length) : ws.LiftA;
                for (int i = 0; i < lift.Length; i++) next[i] = float.IsNaN(lift[i]) ? (float)Around(lift, i / azimuths, i % azimuths, false) : lift[i];
                lift = next;
            }
            float[] result = ws != null ? Scratch.Take(ref ws.LiftResult, lift.Length) : new float[lift.Length];
            for (int i = 0; i < lift.Length; i++) result[i] = float.IsNaN(lift[i]) ? 0f : (float)Around(lift, i / azimuths, i % azimuths, true);
            return result;
        }

        private static void UnitOf(double[] v)
        {
            double length = JsMath.Hypot(v[0], v[1], v[2]);
            if (length == 0 || double.IsNaN(length)) length = 1;
            v[0] /= length; v[1] /= length; v[2] /= length;
        }

        private sealed class Landing
        {
            public double[] Arrive, Normal;
            public JawPoint At;
        }

        private static double Course(in JawPoint at, double y)
        {
            double over = Math.Max(0, y - at.Y);
            return at.Fill + at.Slope * (y - at.Y) - HeadJaw.MarginAt(at) - (HeadJaw.Inward * JsMath.Pow(over, 2)) / HeadJaw.Rise;
        }

        /// <summary>
        /// buildLatticeHead on the cast path: <paramref name="weights"/> his set's shares of the bases (over the data's bases), <paramref name="residual"/> his face's own
        /// head over the half lattice or null, <paramref name="jitter"/> width, eyeRow, mouthRow, <paramref name="morph"/> the body's (null: none), <paramref name="radius"/> the head's.
        /// <paramref name="sculpt"/>: a made face (the face customiser's sliders), run on the points in unit space after the morph (the web's `sculpt`): the head's
        /// surface, its skirt, normals, tangents and the expressions' landmarks follow it. Null: the head as the mix and the morph make it.
        /// </summary>
        public static LatticeHead Build(FaceData data, double radius, MorphWeights? morph, double[] weights, float[] residual, double[] jitter, bool coarse, bool female, bool lid = true, bool drawn = false, Scratch scratch = null, IMadeFace sculpt = null)
        {
            Scratch ws = scratch ?? LocalFor(female, coarse);
            bool outs = scratch != null && scratch.Outputs;
            FaceData.Lattice lattice = data.Lattices[female ? 1 : 0];
            double[] skull = data.Skull;
            double[] shares = LatticeShares(data, lattice, weights);
            int step = coarse ? Coarse : 1;
            List<int> Thinned(int count)
            {
                var kept = new List<int>();
                for (int index = 0; index < count - 1; index += step) kept.Add(index);
                kept.Add(count - 1);
                return kept;
            }
            List<int> keptRows = Thinned(lattice.Rows.Length);
            List<int> keptColumns = Thinned(lattice.Dus.Length);
            var rows = new double[keptRows.Count];
            for (int k = 0; k < rows.Length; k++) rows[k] = lattice.Rows[keptRows[k]];
            var halfDus = new double[keptColumns.Count];
            for (int k = 0; k < halfDus.Length; k++) halfDus[k] = lattice.Dus[keptColumns[k]];
            double[] dus = MirrorShares(halfDus);
            int stride = dus.Length;
            int fullColumns = lattice.Dus.Length;
            // his shares of the bases, and what his own face adds to that mix
            double[] half = Scratch.Take(ref ws.Half, keptRows.Count * keptColumns.Count * 3);
            for (int r = 0; r < keptRows.Count; r++)
            {
                for (int c = 0; c < keptColumns.Count; c++)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double sum = residual != null ? residual[(keptRows[r] * fullColumns + keptColumns[c]) * 3 + axis] : 0;
                        for (int b = 0; b < shares.Length; b++) sum = sum + shares[b] * lattice.Half[b][(keptRows[r] * fullColumns + keptColumns[c]) * 3 + axis];
                        half[(r * keptColumns.Count + c) * 3 + axis] = sum;
                    }
                }
            }
            double[] unit = MirrorLattice(half, keptRows.Count, keptColumns.Count, Scratch.Take(ref ws.Unit, keptRows.Count * (keptColumns.Count * 2 - 1) * 3));
            int count = unit.Length / 3;
            for (int v = 0; v < count; v++) { unit[v * 3] /= skull[0]; unit[v * 3 + 1] /= skull[1]; unit[v * 3 + 2] /= skull[2]; }
            // his own proportions
            HeadMarks marks = PhotoHead.Landmarks();
            int middle = (dus.Length - 1) / 2;
            int NearestRow(double wanted)
            {
                int best = 0;
                for (int index = 0; index < rows.Length; index++) if (Math.Abs(rows[index] - wanted) < Math.Abs(rows[best] - wanted)) best = index;
                return best;
            }
            int eyeRow = NearestRow(marks.EyeRow), mouthRow = NearestRow(marks.MouthRow);
            double perRow = (unit[(eyeRow * stride + middle) * 3 + 1] - unit[(mouthRow * stride + middle) * 3 + 1]) / (rows[mouthRow] - rows[eyeRow]);
            double jitterWidth = jitter != null ? jitter[0] : 0, jitterEye = jitter != null ? jitter[1] : 0, jitterMouth = jitter != null ? jitter[2] : 0;
            double[] own = Scratch.Take(ref ws.Own, unit.Length);
            for (int v = 0; v < count; v++)
            {
                double du = dus[v % stride];
                double row = rows[v / stride];
                double front = PhotoHead.Smooth(-0.2, 0.3, unit[v * 3]);
                double lift = jitterEye * JsMath.Exp(-JsMath.Pow((row - marks.EyeRow) / JitterRows, 2)) + jitterMouth * JsMath.Exp(-JsMath.Pow((row - marks.MouthRow) / JitterRows, 2));
                double widen = jitterWidth * JsMath.Exp(-JsMath.Pow((du * 2 * Math.PI) / JitterRound, 2));
                own[v * 3] = unit[v * 3];
                own[v * 3 + 1] = unit[v * 3 + 1] + perRow * lift * front;
                own[v * 3 + 2] = unit[v * 3 + 2] * (1 + widen);
            }
            double[] finalUnit = outs ? Scratch.Take(ref ws.FinalUnit, own.Length) : new double[own.Length];
            for (int v = 0; v < count; v++)
            {
                double x = own[v * 3], y = own[v * 3 + 1], z = own[v * 3 + 2];
                if (morph.HasValue)
                {
                    double mx, my, mz;
                    if (drawn) FaceMorph.HeadPointDrawn(x, y, z, morph.Value, out mx, out my, out mz);
                    else FaceMorph.HeadPoint(x, y, z, morph.Value, out mx, out my, out mz);
                    finalUnit[v * 3] = x + (mx - x) * PhotoHead.MorphGain;
                    finalUnit[v * 3 + 1] = y + (my - y) * PhotoHead.MorphGain;
                    finalUnit[v * 3 + 2] = z + (mz - z) * PhotoHead.MorphGain;
                }
                else { finalUnit[v * 3] = x; finalUnit[v * 3 + 1] = y; finalUnit[v * 3 + 2] = z; }
            }
            // a made face's sculpt on the formed points (headlattice.js: `sculpt({ points: formed, uvs, rowCount, stride })`), the uvs the lattice's own
            Dictionary<string, double[]> sculptMarks = null;
            if (sculpt != null)
            {
                var sculptUvs = new double[count * 2];
                for (int v = 0; v < count; v++) { sculptUvs[v * 2] = 0.5 + dus[v % stride]; sculptUvs[v * 2 + 1] = 1 - rows[v / stride]; }
                double[] moved = sculpt.Sculpt(finalUnit, sculptUvs, out sculptMarks);
                if (moved != null && moved.Length == finalUnit.Length) Array.Copy(moved, finalUnit, finalUnit.Length);
            }
            double[] final = outs ? Scratch.Take(ref ws.Final, finalUnit.Length) : new double[finalUnit.Length];
            for (int v = 0; v < count; v++)
            {
                final[v * 3] = finalUnit[v * 3] * skull[0] * radius;
                final[v * 3 + 1] = finalUnit[v * 3 + 1] * skull[1] * radius;
                final[v * 3 + 2] = finalUnit[v * 3 + 2] * skull[2] * radius;
            }
            // the skirt: the scan's neck under the jaw line is not drawn; this head's skin is run onto the body's neck
            int NearestColumnOf(double du)
            {
                int best = 0;
                for (int index = 0; index < dus.Length; index++) if (Math.Abs(dus[index] - du) < Math.Abs(dus[best] - du)) best = index;
                return best - middle;
            }
            int lidRow = NearestRow(LidAt);
            bool skirted = lid && lidRow > 0 && lidRow < rows.Length - 2;
            var landing = new Landing[stride];
            if (skirted)
            {
                HeadJaw line = HeadJaw.Of(data, female, morph);
                JawPoint Polar(double px, double py, double pz, out double rho, out double y, out double r)
                {
                    rho = JsMath.Hypot(px, pz);
                    y = py / radius;
                    r = rho / radius;
                    return line.At(JsMath.Atan2(Math.Abs(pz), px));
                }
                for (int row = 0; row <= lidRow; row++)
                {
                    for (int column = 0; column < stride; column++)
                    {
                        int at = (row * stride + column) * 3;
                        double px = final[at], py = final[at + 1], pz = final[at + 2];
                        JawPoint line0 = Polar(px, py, pz, out double rho, out double y, out double r);
                        if (y > line0.Y + HeadJaw.Rise || rho < 1e-9) continue;
                        double least = Course(line0, y) + SkirtCover;
                        if (r < least)
                        {
                            final[at] = (px * least) / r;
                            final[at + 2] = (pz * least) / r;
                        }
                    }
                }
                int last = rows.Length - 2;
                for (int column = 0; column < stride; column++)
                {
                    int rimAt = (lidRow * stride + column) * 3, aboveAt = ((lidRow - 1) * stride + column) * 3;
                    double[] rim = { final[rimAt], final[rimAt + 1], final[rimAt + 2] };
                    double[] above = { final[aboveAt], final[aboveAt + 1], final[aboveAt + 2] };
                    JawPoint at = Polar(rim[0], rim[1], rim[2], out double rho, out double y, out double r);
                    double outX = rho > 1e-9 ? rim[0] / rho : 1, outZ = rho > 1e-9 ? rim[2] / rho : 0;
                    double proud = Math.Abs(r - (at.Fill - at.Inset + at.Slope * (y - at.Y)));
                    double y1 = Math.Min(at.Y, y) - Math.Min(DropTo, Math.Max(DropFrom, SkirtSteep * proud));
                    // (in by the under-jaw's inset: the skirt runs in under the jaw's body before it turns down into the neck)
                    double r1 = Math.Max(0, at.Fill - at.Inset + at.Slope * (y1 - at.Y) - HeadJaw.MarginAt(at) - SkirtInset);
                    double[] end = { outX * r1 * radius, y1 * radius, outZ * r1 * radius };
                    double chord = JsMath.Hypot(end[0] - rim[0], end[1] - rim[1], end[2] - rim[2]);
                    double[] leave = { rim[0] - above[0], rim[1] - above[1], rim[2] - above[2] };
                    UnitOf(leave);
                    // (under the jaw's body the skirt leaves the jaw line inward, as the jaw's underside does, UnderLean below level, not on down the cheek's wall:
                    // by how much of the under-jaw's depth is there, so the chin's own underside, which has none, leaves as it did)
                    double undercut = HeadJaw.UnderJaw > 0 ? Math.Min(1, at.Inset / HeadJaw.UnderJaw) : 0;
                    if (undercut > 0)
                    {
                        double[] under = { -outX * Math.Cos(UnderLean), -Math.Sin(UnderLean), -outZ * Math.Cos(UnderLean) };
                        for (int axis = 0; axis < 3; axis++) leave[axis] += (under[axis] - leave[axis]) * undercut;
                        UnitOf(leave);
                    }
                    double[] arrive = { (-at.Slope - SkirtLean) * outX, -1, (-at.Slope - SkirtLean) * outZ };
                    UnitOf(arrive);
                    double[] normal = { outX, -at.Slope, outZ };
                    UnitOf(normal);
                    landing[column] = new Landing { Arrive = arrive, Normal = normal, At = at };
                    for (int row = lidRow + 1; row <= last; row++)
                    {
                        double s = (double)(row - lidRow) / (last - lidRow);
                        double h0 = 2 * JsMath.Pow(s, 3) - 3 * JsMath.Pow(s, 2) + 1;
                        double h1 = JsMath.Pow(s, 3) - 2 * JsMath.Pow(s, 2) + s;
                        double h2 = -2 * JsMath.Pow(s, 3) + 3 * JsMath.Pow(s, 2);
                        double h3 = JsMath.Pow(s, 3) - JsMath.Pow(s, 2);
                        int to = (row * stride + column) * 3;
                        for (int axis = 0; axis < 3; axis++) final[to + axis] = h0 * rim[axis] + h1 * chord * leave[axis] + h2 * end[axis] + h3 * chord * arrive[axis];
                    }
                }
            }
            // the skirt's own surface run on past its last ring in the neck's direction, for the normals there
            double[] wall = Scratch.Take(ref ws.Wall, final.Length);
            Array.Copy(final, wall, final.Length);
            if (skirted)
            {
                int ringRow = rows.Length - 2, closing = rows.Length - 1;
                double stepOut = radius * 0.05;
                double c0 = 0, c1 = 0, c2 = 0;
                for (int column = 0; column < stride; column++)
                {
                    int at = (ringRow * stride + column) * 3;
                    c0 += final[at]; c1 += final[at + 1]; c2 += final[at + 2];
                }
                double[] centre = { c0 / stride, c1 / stride, c2 / stride };
                for (int column = 0; column < stride; column++)
                {
                    int from = (ringRow * stride + column) * 3, to = (closing * stride + column) * 3;
                    for (int axis = 0; axis < 3; axis++) wall[to + axis] = final[from + axis] + landing[column].Arrive[axis] * stepOut;
                    final[to] = centre[0];
                    final[to + 1] = centre[1] + stepOut;
                    final[to + 2] = centre[2];
                }
            }
            else if (lid && lidRow < rows.Length - 1)
            {
                double c0 = 0, c2 = 0;
                for (int column = 0; column < stride; column++)
                {
                    int at = (lidRow * stride + column) * 3;
                    c0 += final[at]; c2 += final[at + 2];
                }
                double[] centre = { c0 / stride, c2 / stride };
                var ring = new double[stride * 3];
                for (int column = 0; column < stride; column++) Array.Copy(final, (lidRow * stride + column) * 3, ring, column * 3, 3);
                for (int row = lidRow + 1; row < rows.Length; row++)
                {
                    double share = (rows[row] - rows[lidRow]) / (rows[rows.Length - 1] - rows[lidRow]);
                    for (int column = 0; column < stride; column++)
                    {
                        int to = (row * stride + column) * 3;
                        final[to] = ring[column * 3] + (centre[0] - ring[column * 3]) * share;
                        final[to + 1] = ring[column * 3 + 1];
                        final[to + 2] = ring[column * 3 + 2] + (centre[1] - ring[column * 3 + 2]) * share;
                    }
                }
            }
            // texture coordinates, and the per-vertex paint: the body's marks and the face's shadow
            double[] uvs = outs ? Scratch.Take(ref ws.Uvs, count * 2) : new double[count * 2];
            double[] colors = outs ? Scratch.Take(ref ws.Colors, count * 3) : new double[count * 3];
            for (int v = 0; v < count; v++)
            {
                double du = dus[v % stride];
                double row = rows[v / stride];
                uvs[v * 2] = 0.5 + du;
                uvs[v * 2 + 1] = 1 - row;
                double pr = 1, pg = 1, pb = 1;
                if (morph.HasValue) FaceMorph.Marks(finalUnit[v * 3], finalUnit[v * 3 + 1], finalUnit[v * 3 + 2], morph.Value, out pr, out pg, out pb);
                double shade = 0;
                if (Math.Abs(du) < FaceSpan)
                {
                    PhotoHead.Structure(du, row, marks, PhotoHead.LatticeOcclusion, out _, out double s);
                    shade = s * PhotoHead.Smooth(-0.2, 0.3, finalUnit[v * 3]);
                }
                colors[v * 3] = Math.Min(1, pr * (1 - shade));
                colors[v * 3 + 1] = Math.Min(1, pg * (1 - shade));
                colors[v * 3 + 2] = Math.Min(1, pb * (1 - shade));
            }
            // the hair's ground: the lattices' own, mixed as they are
            // (w4r: read here only, for the ears' place: the scratch's, cleared, as it is summed)
            float[] table = Scratch.Take(ref ws.Table, lattice.Table[0].Length);
            Array.Clear(table, 0, table.Length);
            for (int b = 0; b < shares.Length; b++)
            {
                double share = shares[b];
                if (share > 0) for (int i = 0; i < table.Length; i++) table[i] = (float)(table[i] + share * lattice.Table[b][i]);
            }
            if (residual != null)
            {
                double[] halfMixed = Scratch.Take(ref ws.HalfMixed, keptRows.Count * keptColumns.Count * 3);
                for (int r = 0; r < keptRows.Count; r++)
                    for (int c = 0; c < keptColumns.Count; c++)
                        for (int axis = 0; axis < 3; axis++)
                        {
                            double sum = 0;
                            for (int b = 0; b < shares.Length; b++) sum = sum + shares[b] * lattice.Half[b][(keptRows[r] * fullColumns + keptColumns[c]) * 3 + axis];
                            halfMixed[(r * keptColumns.Count + c) * 3 + axis] = sum;
                        }
                double[] mixed = MirrorLattice(halfMixed, keptRows.Count, keptColumns.Count, Scratch.Take(ref ws.Mixed, own.Length));
                double[] scaled = Scratch.Take(ref ws.Scaled, own.Length);
                for (int v = 0; v < count; v++) { scaled[v * 3] = own[v * 3] * skull[0]; scaled[v * 3 + 1] = own[v * 3 + 1] * skull[1]; scaled[v * 3 + 2] = own[v * 3 + 2] * skull[2]; }
                float[] lift = GroundLift(mixed, scaled, data.Polars, data.Azimuths, ws);
                for (int index = 0; index < table.Length; index++) table[index] = (float)(table[index] + lift[index]);
            }
            // where the ears sit and which vertices are the head's sides
            List<int> sides = ws.SidesFound;
            sides.Clear();
            for (int v = 0; v < count; v++)
            {
                double du = Math.Abs(dus[v % stride]);
                double row = rows[v / stride];
                if (du >= EarRound0 && du <= EarRound1 && row >= EarRows0 && row <= EarRows1) sides.Add(v);
            }
            float[] normals = GridNormals(final, rows.Length, stride, outs ? Scratch.Take(ref ws.Normals, final.Length) : null);
            float[] skirtShares = null, skirtNeck = null;
            if (skirted)
            {
                int last = rows.Length - 2;
                // (w4r: an outputs scratch's, cleared: the closing ring's are not written and stay zero)
                skirtShares = outs ? Scratch.Take(ref ws.SkirtShares, count) : new float[count];
                skirtNeck = outs ? Scratch.Take(ref ws.SkirtNeck, count * 3) : new float[count * 3];
                if (outs) { Array.Clear(skirtShares, 0, count); Array.Clear(skirtNeck, 0, count * 3); }
                // (every row's, by its atlas row: negative above the jaw line, where the photo's own neck under the chin is)
                for (int row = 0; row <= last; row++)
                    for (int column = 0; column < stride; column++)
                    {
                        int v = row * stride + column;
                        skirtShares[v] = (float)((rows[row] - rows[lidRow]) / (rows[last] - rows[lidRow]));
                        for (int axis = 0; axis < 3; axis++) skirtNeck[v * 3 + axis] = (float)landing[column].Normal[axis];
                    }
                float[] wallNormals = GridNormals(wall, rows.Length, stride, Scratch.Take(ref ws.WallNormals, wall.Length));
                Array.Copy(wallNormals, normals, (last + 1) * stride * 3);
                for (int row = lidRow + 1; row <= last; row++)
                {
                    for (int column = 0; column < stride; column++)
                    {
                        int at = (row * stride + column) * 3;
                        Landing l = landing[column];
                        double outside = JsMath.Hypot(final[at], final[at + 2]) / radius - (Course(l.At, final[at + 1] / radius) - l.At.Inset);
                        double share = 1 - PhotoHead.Smooth(0, SkirtLit, outside);
                        double m0 = normals[at] * (1 - share) + l.Normal[0] * share;
                        double m1 = normals[at + 1] * (1 - share) + l.Normal[1] * share;
                        double m2 = normals[at + 2] * (1 - share) + l.Normal[2] * share;
                        double length = JsMath.Hypot(m0, m1, m2);
                        if (length == 0 || double.IsNaN(length)) length = 1;
                        normals[at] = (float)(m0 / length);
                        normals[at + 1] = (float)(m1 / length);
                        normals[at + 2] = (float)(m2 / length);
                    }
                }
            }
            double earZ;
            {
                TablePoint(table, data.Polars, data.Azimuths, -0.06, -0.08, 1, out _, out _, out double gz);
                earZ = Math.Abs(gz / skull[2]);
            }
            return new LatticeHead
            {
                Positions = final,
                Normals = normals,
                SkirtShares = skirtShares,
                SkirtNeckNormals = skirtNeck,
                Tangents = GridTangents(final, normals, rows.Length, stride, outs ? Scratch.Take(ref ws.Tangents, count * 4) : null),
                Uvs = uvs,
                Colors = colors,
                // (w4r: the same triangles for every head of this lattice, made once and shared, read only)
                Indices = IndicesOf(rows.Length, stride),
                FarIndices = coarse ? null : FarIndicesOf(rows, stride),
                MouthY = finalUnit[(mouthRow * stride + middle) * 3 + 1] * skull[1],
                EarZ = earZ,
                Rows = rows.Length,
                Stride = stride,
                LidRow = lid ? lidRow : rows.Length - 1,
                Coarse = coarse,
                Sides = outs ? SidesInto(sides, ws) : sides.ToArray(),
                Unit = finalUnit,
                RowValues = rows,
                SculptMarks = sculptMarks,
            };
        }
    }
}
