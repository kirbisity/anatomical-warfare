using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// What is drawn of a flag: its ground and its painting, as flat pieces given in the cloth's own fractions (x from the staff to the fly, y from the top
    /// down), cut along the lines of a grid so that they bend with the cloth, each point remembering where on the cloth it lies and how far off its face
    /// (a painted piece a hair proud of the ground, on the face it is painted on). <see cref="Skin"/> lays them on a <see cref="FlagCloth"/> as it now
    /// is, of any fineness. No engine types: built once for a kind of flag, shared by every flag of it.
    /// </summary>
    public sealed class FlagSurface
    {
        public readonly int Across, Down;
        private readonly List<float> _u = new List<float>(), _v = new List<float>(), _lift = new List<float>();
        private readonly List<uint> _colour = new List<uint>();
        private readonly List<int> _triangles = new List<int>();
        private float[] _ring = new float[64], _spare = new float[64];

        /// <summary>Cut along a grid of <paramref name="across"/> lines from staff to fly and <paramref name="down"/> from top to bottom (its outermost cells reach on outward: a fringe below the cloth hangs with its last row).</summary>
        public FlagSurface(int across, int down) { Across = Math.Max(2, across); Down = Math.Max(2, down); }

        /// <summary>Where each point lies on the cloth, how far off its face (m; its sign: the face), its colour as given, and the triangles (three points each, wound so that (b - a) cross (c - a) looks the way the piece's face does).</summary>
        public float[] U { get; private set; }
        public float[] V { get; private set; }
        public float[] Lift { get; private set; }
        public uint[] Colour { get; private set; }
        public int[] Triangles { get; private set; }
        public int Count => _u.Count;

        /// <summary>A convex piece (x y pairs, in the cloth's fractions), `lift` m off the cloth on the face of its sign, of a colour.</summary>
        public void Add(IReadOnlyList<float> ring, uint colour, float lift)
        {
            int cellsX = Across - 1, cellsY = Down - 1;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int k = 0; k + 1 < ring.Count; k += 2) { minX = Math.Min(minX, ring[k]); maxX = Math.Max(maxX, ring[k]); minY = Math.Min(minY, ring[k + 1]); maxY = Math.Max(maxY, ring[k + 1]); }
            int i0 = Math.Max(0, Math.Min(cellsX - 1, (int)Math.Floor(minX * cellsX))), i1 = Math.Max(0, Math.Min(cellsX - 1, (int)Math.Floor(maxX * cellsX)));
            int j0 = Math.Max(0, Math.Min(cellsY - 1, (int)Math.Floor(minY * cellsY))), j1 = Math.Max(0, Math.Min(cellsY - 1, (int)Math.Floor(maxY * cellsY)));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (_ring.Length < ring.Count * 2 + 16) { _ring = new float[ring.Count * 2 + 16]; _spare = new float[ring.Count * 2 + 16]; }
                    int n = ring.Count / 2;
                    for (int k = 0; k < n * 2; k++) _ring[k] = ring[k];
                    // (the outermost cells are open outward)
                    if (i > 0) n = Cut(n, 0, i / (float)cellsX, true);
                    if (i < cellsX - 1) n = Cut(n, 0, (i + 1) / (float)cellsX, false);
                    if (j > 0) n = Cut(n, 1, j / (float)cellsY, true);
                    if (j < cellsY - 1) n = Cut(n, 1, (j + 1) / (float)cellsY, false);
                    if (n < 3) continue;
                    // (no slivers)
                    float area = 0;
                    for (int k = 0; k < n; k++) { int m = (k + 1) % n; area += _ring[k * 2] * _ring[m * 2 + 1] - _ring[m * 2] * _ring[k * 2 + 1]; }
                    if (Math.Abs(area) < 1e-7f) continue;
                    int first = _u.Count;
                    for (int k = 0; k < n; k++) { _u.Add(_ring[k * 2]); _v.Add(_ring[k * 2 + 1]); _lift.Add(lift); _colour.Add(colour); }
                    // every triangle wound so that (b - a) cross (c - a) looks the way its face does, whichever way the piece was given
                    bool as_ = area > 0 == lift >= 0;
                    for (int k = 1; k + 1 < n; k++) { _triangles.Add(first); _triangles.Add(first + (as_ ? k : k + 1)); _triangles.Add(first + (as_ ? k + 1 : k)); }
                }
        }

        /// <summary>The ring in <see cref="_ring"/> kept on one side of a line of the grid (`above`: where its coordinate is the line's or more).</summary>
        private int Cut(int n, int axis, float line, bool above)
        {
            int kept = 0;
            for (int k = 0; k < n; k++)
            {
                int m = (k + 1) % n;
                float a = _ring[k * 2 + axis] - line, b = _ring[m * 2 + axis] - line;
                if (!above) { a = -a; b = -b; }
                if (a >= 0) { _spare[kept * 2] = _ring[k * 2]; _spare[kept * 2 + 1] = _ring[k * 2 + 1]; kept++; }
                if (a >= 0 != b >= 0)
                {
                    float t = a / (a - b);
                    _spare[kept * 2] = _ring[k * 2] + (_ring[m * 2] - _ring[k * 2]) * t; _spare[kept * 2 + 1] = _ring[k * 2 + 1] + (_ring[m * 2 + 1] - _ring[k * 2 + 1]) * t; kept++;
                }
            }
            float[] swap = _ring; _ring = _spare; _spare = swap;
            return kept;
        }

        /// <summary>Done adding: the arrays made.</summary>
        public void Seal()
        {
            U = _u.ToArray(); V = _v.ToArray(); Lift = _lift.ToArray(); Colour = _colour.ToArray(); Triangles = _triangles.ToArray();
        }

        /// <summary>
        /// Every point laid on the cloth as it now is: its place (x y z into <paramref name="places"/>) and the way its face looks (into <paramref name="normals"/>).
        /// A piece with a positive lift lies on the face the cloth's own normal looks from (<see cref="FlagCloth.Normal"/>: its way out from the staff cross its way down), one with a negative lift on the other.
        /// </summary>
        public void Skin(FlagCloth cloth, float[] places, float[] normals)
        {
            int ax = cloth.Across, dn = cloth.Down;
            float[] at = cloth.At, nm = cloth.Normal;
            for (int p = 0; p < U.Length; p++)
            {
                float fi = U[p] * (ax - 1), fj = V[p] * (dn - 1);
                int i = Math.Max(0, Math.Min(ax - 2, (int)Math.Floor(fi))), j = Math.Max(0, Math.Min(dn - 2, (int)Math.Floor(fj)));
                // (a little past the cloth's edge goes on as its last cell does; no further than a cell)
                float a = Math.Max(-1f, Math.Min(2f, fi - i)), b = Math.Max(-1f, Math.Min(2f, fj - j));
                int q00 = (j * ax + i) * 3, q10 = q00 + 3, q01 = q00 + ax * 3, q11 = q01 + 3;
                float w00 = (1 - a) * (1 - b), w10 = a * (1 - b), w01 = (1 - a) * b, w11 = a * b;
                float nx = nm[q00] * w00 + nm[q10] * w10 + nm[q01] * w01 + nm[q11] * w11, ny = nm[q00 + 1] * w00 + nm[q10 + 1] * w10 + nm[q01 + 1] * w01 + nm[q11 + 1] * w11,
                    nz = nm[q00 + 2] * w00 + nm[q10 + 2] * w10 + nm[q01 + 2] * w01 + nm[q11 + 2] * w11;
                float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (l > 1e-6f) { nx /= l; ny /= l; nz /= l; } else { nx = 0; ny = 0; nz = 1; }
                float off = Lift[p], side = off >= 0 ? 1 : -1;
                int o = p * 3;
                places[o] = at[q00] * w00 + at[q10] * w10 + at[q01] * w01 + at[q11] * w11 + nx * off;
                places[o + 1] = at[q00 + 1] * w00 + at[q10 + 1] * w10 + at[q01 + 1] * w01 + at[q11 + 1] * w11 + ny * off;
                places[o + 2] = at[q00 + 2] * w00 + at[q10 + 2] * w10 + at[q01 + 2] * w01 + at[q11 + 2] * w11 + nz * off;
                normals[o] = nx * side; normals[o + 1] = ny * side; normals[o + 2] = nz * side;
            }
        }
    }
}
