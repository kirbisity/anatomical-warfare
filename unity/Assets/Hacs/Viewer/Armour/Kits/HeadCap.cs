using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// How close a kit's cap or hood lies to the head, by the way from the head's middle: made once from the kit's own cloth, in head radii. A man's own head is not the one the
    /// cap was cut on, and where it was the fuller its painted hair and its ears stood out through the linen: what lies under the cloth is drawn in under it
    /// (<see cref="Tuck"/>), whatever the cap and whatever the head. What no cloth covers stays as it is.
    /// </summary>
    public sealed class HeadCap
    {
        private const int Across = 120, Down = 60;
        /// <summary>How far under the cloth the head is kept (head radii, some 4 mm), and how far over it a point may stand and still be the head's under it (an ear's).</summary>
        public const double Under = 0.045, Over = 0.45;

        private readonly float[] _near = new float[Across * Down];

        private HeadCap() { for (int k = 0; k < _near.Length; k++) _near[k] = float.PositiveInfinity; }

        /// <summary>
        /// The cap of <paramref name="kit"/>'s parts that <paramref name="cloth"/> names, null for none. <paramref name="head"/>: the head's matrix on the body the kit was made on
        /// (HelmetPlacement.Head: columns, all of one scale); <paramref name="radius"/>: that head's radius.
        /// </summary>
        public static HeadCap Of(KitFile kit, Func<string, bool> cloth, double[] head, double radius)
        {
            var wanted = new bool[kit.Parts.Length];
            bool any = false;
            for (int p = 0; p < wanted.Length; p++) any |= wanted[p] = cloth(kit.Parts[p]);
            if (!any) return null;
            double square = head[0] * head[0] + head[1] * head[1] + head[2] * head[2], over = 1 / (square * radius);
            D3 Local(int v)
            {
                double x = kit.Position[v * 3] - head[12], y = kit.Position[v * 3 + 1] - head[13], z = kit.Position[v * 3 + 2] - head[14];
                return new D3((x * head[0] + y * head[1] + z * head[2]) * over, (x * head[4] + y * head[5] + z * head[6]) * over, (x * head[8] + y * head[9] + z * head[10]) * over);
            }
            var cap = new HeadCap();
            int[][] triangles = kit.TrianglesOf;
            for (int p = 0; p < wanted.Length; p++)
            {
                if (!wanted[p]) continue;
                foreach (int t in triangles[p]) Cloth(t);
            }
            return cap;

            void Cloth(int t)
            {
                D3 a = Local(kit.Index[t]), b = Local(kit.Index[t + 1]), c = Local(kit.Index[t + 2]);
                double longest = Math.Max(D3.Length(D3.Sub(a, b)), Math.Max(D3.Length(D3.Sub(b, c)), D3.Length(D3.Sub(c, a))));
                int n = Math.Min(200, 1 + (int)(longest / 0.018));
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n - i; j++)
                    {
                        double u = (double)i / n, v = (double)j / n, w = 1 - u - v;
                        cap.Lay(a.X * w + b.X * u + c.X * v, a.Y * w + b.Y * u + c.Y * v, a.Z * w + b.Z * u + c.Z * v);
                    }
            }
        }

        private void Lay(double x, double y, double z)
        {
            double r = Math.Sqrt(x * x + y * y + z * z);
            if (r < 0.3) return;
            int at = Cell(x, y, z, r);
            if (r < _near[at]) _near[at] = (float)r;
        }

        private static int Cell(double x, double y, double z, double r)
        {
            int down = Math.Min(Down - 1, (int)(Math.Acos(Math.Max(-1, Math.Min(1, y / r))) / Math.PI * Down));
            int across = (int)((Math.Atan2(z, x) / (2 * Math.PI) + 0.5) * Across);
            return down * Across + Math.Min(Across - 1, across);
        }

        /// <summary>How near the middle the cloth lies that way (head radii; infinity: none there), the nearest of the cells about it.</summary>
        public double Near(double x, double y, double z)
        {
            double r = Math.Sqrt(x * x + y * y + z * z);
            if (r < 1e-9) return double.PositiveInfinity;
            int at = Cell(x, y, z, r), down = at / Across, across = at % Across;
            float near = _near[at];
            if (float.IsPositiveInfinity(near)) return near;
            for (int i = Math.Max(0, down - 1); i <= Math.Min(Down - 1, down + 1); i++)
                for (int j = -1; j <= 1; j++) near = Math.Min(near, _near[i * Across + (across + j + Across) % Across]);
            return near;
        }

        /// <summary>
        /// For each of a head's <paramref name="count"/> points (xyz in its own axes, <paramref name="radius"/> its radius): what it is scaled by toward the middle to lie under the
        /// cloth (1: left as it is). Null where no point is moved.
        /// </summary>
        public float[] Tuck(float[] points, int count, double radius)
        {
            float[] by = null;
            for (int v = 0; v < count; v++)
            {
                double x = points[v * 3] / radius, y = points[v * 3 + 1] / radius, z = points[v * 3 + 2] / radius, r = Math.Sqrt(x * x + y * y + z * z), near = Near(x, y, z);
                if (r <= near - Under || r > near + Over) continue;
                if (by == null) { by = new float[count]; for (int k = 0; k < count; k++) by[k] = 1f; }
                by[v] = (float)((near - Under) / r);
            }
            return by;
        }

        /// <summary>The same, done to <paramref name="points"/> itself: a crowd head's, which never loses its cap.</summary>
        public void TuckIn(float[] points, int count, double radius)
        {
            float[] by = Tuck(points, count, radius);
            if (by == null) return;
            for (int v = 0; v < count; v++) for (int k = 0; k < 3; k++) points[v * 3 + k] *= by[v];
        }
    }
}
