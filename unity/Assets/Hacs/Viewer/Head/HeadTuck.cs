using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// src/headtuck.js's looking-up of worn pieces' triangles (slice G4-W2b): the triangles sorted into cells of <see cref="Cell"/>, and the rays cast into them that the head's fit
    /// (<see cref="HelmetFit"/>, src/headfit.js) asks: the nearest hit along a ray within a reach, whether a ray is blocked. The same arithmetic in doubles as the JS (a ray steps a
    /// quarter of a cell and looks through the cells it is in). No UnityEngine here.
    /// </summary>
    public static class HeadTuck
    {
        /// <summary>headtuck.js HEAD_TUCK: how far a point may stand out through a piece and still be under it (m), how far inside the piece a covered point is laid, the cell (m), and how squarely a surface must face to cover.</summary>
        public const double Reach = 0.03, Margin = 0.003, Cell = 0.03, Facing = 0.5;

        /// <summary>The triangles in the head's frame (9 doubles a triangle) and the cells' lists of triangle offsets.</summary>
        public sealed class Grid
        {
            public double[] Tris;
            public int Length;
            public readonly Dictionary<(int, int, int), List<int>> Cells = new Dictionary<(int, int, int), List<int>>();
        }

        /// <summary>headtuck.js headTuckGrid: null when there are no triangles; a triangle spanning more than 8 cells any way is left out.</summary>
        public static Grid BuildGrid(double[] tris, int length)
        {
            if (length == 0) return null;
            var grid = new Grid { Tris = tris, Length = length };
            for (int t = 0; t < length; t += 9)
            {
                int lx = 0, ly = 0, lz = 0, hx = 0, hy = 0, hz = 0;
                for (int k = 0; k < 3; k++)
                {
                    double a = tris[t + k], b = tris[t + 3 + k], c = tris[t + 6 + k];
                    int lo = (int)Math.Floor(Math.Min(a, Math.Min(b, c)) / Cell), hi = (int)Math.Floor(Math.Max(a, Math.Max(b, c)) / Cell);
                    if (k == 0) { lx = lo; hx = hi; } else if (k == 1) { ly = lo; hy = hi; } else { lz = lo; hz = hi; }
                }
                if (hx - lx > 8 || hy - ly > 8 || hz - lz > 8) continue;
                for (int x = lx; x <= hx; x++)
                    for (int y = ly; y <= hy; y++)
                        for (int z = lz; z <= hz; z++)
                        {
                            if (!grid.Cells.TryGetValue((x, y, z), out List<int> list)) grid.Cells[(x, y, z)] = list = new List<int>();
                            list.Add(t);
                        }
            }
            return grid;
        }

        /// <summary>The cosine between <paramref name="d"/> (a unit vector) and the normal of the triangle at <paramref name="t"/>.</summary>
        private static double FacingOf(double[] tris, int t, double[] d)
        {
            double e1x = tris[t + 3] - tris[t], e1y = tris[t + 4] - tris[t + 1], e1z = tris[t + 5] - tris[t + 2];
            double e2x = tris[t + 6] - tris[t], e2y = tris[t + 7] - tris[t + 1], e2z = tris[t + 8] - tris[t + 2];
            double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
            double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            return length < 1e-18 ? 0 : (nx * d[0] + ny * d[1] + nz * d[2]) / length;
        }

        /// <summary>Where a ray from <paramref name="o"/> along <paramref name="d"/> meets the triangle at <paramref name="t"/> (Moller-Trumbore, both faces), or Infinity.</summary>
        public static double Ray(double[] o, double[] d, double[] tris, int t)
        {
            double ax = tris[t], ay = tris[t + 1], az = tris[t + 2];
            double e1x = tris[t + 3] - ax, e1y = tris[t + 4] - ay, e1z = tris[t + 5] - az;
            double e2x = tris[t + 6] - ax, e2y = tris[t + 7] - ay, e2z = tris[t + 8] - az;
            double px = d[1] * e2z - d[2] * e2y, py = d[2] * e2x - d[0] * e2z, pz = d[0] * e2y - d[1] * e2x;
            double det = e1x * px + e1y * py + e1z * pz;
            if (Math.Abs(det) < 1e-12) return double.PositiveInfinity;
            double inv = 1 / det;
            double sx = o[0] - ax, sy = o[1] - ay, sz = o[2] - az;
            double u = (sx * px + sy * py + sz * pz) * inv;
            if (u < 0 || u > 1) return double.PositiveInfinity;
            double qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x;
            double v = (d[0] * qx + d[1] * qy + d[2] * qz) * inv;
            if (v < 0 || u + v > 1) return double.PositiveInfinity;
            double hit = (e2x * qx + e2y * qy + e2z * qz) * inv;
            return hit >= 0 ? hit : double.PositiveInfinity;
        }

        private static (int, int, int) CellOf(double[] o, double[] d, double along, double far)
        {
            double a = Math.Min(along, far);
            return ((int)Math.Floor((o[0] + d[0] * a) / Cell), (int)Math.Floor((o[1] + d[1] * a) / Cell), (int)Math.Floor((o[2] + d[2] * a) / Cell));
        }

        /// <summary>headtuck.js headTuckNearest: how far along <paramref name="d"/> from <paramref name="o"/> the nearest triangle lies between <paramref name="near"/> and <paramref name="far"/>, or Infinity; with <paramref name="facing"/> only triangles facing along the ray at least that much.</summary>
        public static double Nearest(Grid grid, double[] o, double[] d, HashSet<int> seen, double far, double near, double facing)
        {
            double step = Cell * 0.25;
            double nearest = double.PositiveInfinity;
            seen.Clear();
            bool any = false;
            (int, int, int) last = default;
            for (double along = near; along <= far + step; along += step)
            {
                (int, int, int) here = CellOf(o, d, along, far);
                if (any && here == last) continue;
                last = here;
                any = true;
                if (!grid.Cells.TryGetValue(here, out List<int> list)) continue;
                for (int k = 0; k < list.Count; k++)
                {
                    int t = list[k];
                    if (!seen.Add(t)) continue;
                    if (facing > 0 && Math.Abs(FacingOf(grid.Tris, t, d)) < facing) continue;
                    double hit = Ray(o, d, grid.Tris, t);
                    if (hit >= near && hit <= far) nearest = Math.Min(nearest, hit);
                }
            }
            return nearest;
        }

        /// <summary>headtuck.js headTuckBlocked: whether a ray from <paramref name="o"/> along <paramref name="d"/> meets any triangle within <paramref name="far"/>.</summary>
        public static bool Blocked(Grid grid, double[] o, double[] d, double far, HashSet<int> seen)
        {
            double step = Cell * 0.25;
            seen.Clear();
            bool any = false;
            (int, int, int) last = default;
            for (double along = 0; along <= far + step; along += step)
            {
                (int, int, int) here = CellOf(o, d, along, far);
                if (any && here == last) continue;
                last = here;
                any = true;
                if (!grid.Cells.TryGetValue(here, out List<int> list)) continue;
                for (int k = 0; k < list.Count; k++)
                {
                    int t = list[k];
                    if (!seen.Add(t)) continue;
                    if (Ray(o, d, grid.Tris, t) <= far) return true;
                }
            }
            return false;
        }
    }
}
