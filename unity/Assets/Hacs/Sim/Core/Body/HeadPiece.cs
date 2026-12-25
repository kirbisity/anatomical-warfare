// What a man wears on his head, as his own hands, hilt and shaft meet it: the helmet's real size in place of the skull's ball (Body/BodyVolume.cs Head), from
// the measure of the kit he is drawn in (the content's tables/helmetheights.json: Tools~/armour/helmet_heights.py). Two eggs in the head's own frame, the
// helmet's common width and what stands out of it (a brim, a snouted visor, a sallet's tail, a flared neck guard). The ball stays under them: an open
// helmet leaves the face bare. Nothing is allocated after it is made.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>The head's frame: its middle, up (from the neck through it), fore and his left (the shoulders', made square to up). A value.</summary>
    public struct HeadFrame
    {
        public double X, Y, Z;
        public double Ux, Uy, Uz;
        public double Fx, Fy, Fz;
        public double Sx, Sy, Sz;

        /// <summary>The frame of the particles in <paramref name="x"/> (a fighter's X); false where the neck has no length or the shoulders lie along it.</summary>
        public static bool From(double[] x, out HeadFrame f) => From(
            x[P.Head * 3], x[P.Head * 3 + 1], x[P.Head * 3 + 2], x[P.Neck * 3], x[P.Neck * 3 + 1], x[P.Neck * 3 + 2],
            x[P.LShoulder * 3] - x[P.RShoulder * 3], x[P.LShoulder * 3 + 1] - x[P.RShoulder * 3 + 1], x[P.LShoulder * 3 + 2] - x[P.RShoulder * 3 + 2], out f);

        /// <summary>The frame of a pose (its 15 points).</summary>
        public static bool From(IReadOnlyList<double[]> pose, out HeadFrame f)
        {
            double[] head = pose[P.Head], neck = pose[P.Neck], ls = pose[P.LShoulder], rs = pose[P.RShoulder];
            return From(head[0], head[1], head[2], neck[0], neck[1], neck[2], ls[0] - rs[0], ls[1] - rs[1], ls[2] - rs[2], out f);
        }

        /// <summary>The frame of a head at (hx, hy, hz) over a neck at (nx, ny, nz), his left about (sx, sy, sz).</summary>
        public static bool From(double hx, double hy, double hz, double nx, double ny, double nz, double sx, double sy, double sz, out HeadFrame f)
        {
            f = default;
            double ux = hx - nx, uy = hy - ny, uz = hz - nz;
            double length = JsMath.Sqrt(ux * ux + uy * uy + uz * uz);
            if (length < 1e-6) return false;
            ux /= length; uy /= length; uz /= length;
            double along = sx * ux + sy * uy + sz * uz;
            sx -= ux * along; sy -= uy * along; sz -= uz * along;
            double size = JsMath.Sqrt(sx * sx + sy * sy + sz * sz);
            if (size < 1e-6) return false;
            sx /= size; sy /= size; sz /= size;
            f.X = hx; f.Y = hy; f.Z = hz;
            f.Ux = ux; f.Uy = uy; f.Uz = uz;
            f.Sx = sx; f.Sy = sy; f.Sz = sz;
            // (fore: up across his left)
            f.Fx = uy * sz - uz * sy; f.Fy = uz * sx - ux * sz; f.Fz = ux * sy - uy * sx;
            return true;
        }
    }

    public sealed class HeadPiece
    {
        // (each egg: its middle before and over the head's, and its half depth, half height and half width; m)
        private readonly double[] _eggs;
        public readonly int Eggs;
        /// <summary>The furthest any of it is from the head's middle (m): nothing further off than this and its own radius touches it.</summary>
        public readonly double Reach;
        /// <summary>How often it was looked at (the far look: is the hand or the line within <see cref="Reach"/>?) and how often asked in full. Counted for the test's print.</summary>
        public long Looks, Asks;

        private HeadPiece(double[] eggs, int count, double reach) { _eggs = eggs; Eggs = count; Reach = reach; }

        /// <summary>
        /// The piece of a table's row (HelmetHeights.Of: the bowl, the crest, then each egg as how far it reaches before, behind, beside, over and under
        /// the head's middle; shares of his height) on a man <paramref name="height"/> m tall. Null: nothing measured, or nothing of any size.
        /// </summary>
        public static HeadPiece Of(double[] row, double height)
        {
            if (row == null || row.Length < 7 || !(height > 0)) return null;
            double[] eggs = new double[10];
            int count = 0;
            double reach = 0;
            for (int at = 2; at + 5 <= row.Length && count < 2; at += 5)
            {
                double fore = row[at], back = row[at + 1], side = row[at + 2], over = row[at + 3], under = row[at + 4];
                if (double.IsNaN(fore) || double.IsNaN(back) || double.IsNaN(side) || double.IsNaN(over) || double.IsNaN(under)) continue;
                double deep = (fore + back) / 2 * height, high = (over + under) / 2 * height, wide = side * height;
                if (!(deep > 1e-4) || !(wide > 1e-4)) continue;
                // (a brim is thin, not nothing)
                if (!(high > Thin)) high = Thin;
                int e = count * 5;
                eggs[e] = (fore - back) / 2 * height; eggs[e + 1] = (over - under) / 2 * height;
                eggs[e + 2] = deep; eggs[e + 3] = high; eggs[e + 4] = wide;
                double f = Math.Abs(eggs[e]) + deep, u = Math.Abs(eggs[e + 1]) + high;
                reach = Js.Max(reach, JsMath.Sqrt(f * f + u * u + wide * wide));
                count += 1;
            }
            return count == 0 ? null : new HeadPiece(eggs, count, reach);
        }

        private const double Thin = 0.004;

        /// <summary>
        /// Where the bone or line from a to b, <paramref name="r"/> thick, lies deepest in the piece: <paramref name="s"/> of the way along it, the way out
        /// there (a unit, the egg's own way out) and how far along that way it has to go to lie on it (m). False: it is clear.
        /// </summary>
        public bool Deepest(in HeadFrame f, double ax, double ay, double az, double bx, double by, double bz, double r, out double s, out double nx, out double ny, out double nz, out double depth)
        {
            Asks += 1;
            s = 0; nx = 0; ny = 0; nz = 0; depth = 0;
            ax -= f.X; ay -= f.Y; az -= f.Z; bx -= f.X; by -= f.Y; bz -= f.Z;
            double af = ax * f.Fx + ay * f.Fy + az * f.Fz, au = ax * f.Ux + ay * f.Uy + az * f.Uz, aside = ax * f.Sx + ay * f.Sy + az * f.Sz;
            double bf = bx * f.Fx + by * f.Fy + bz * f.Fz, bu = bx * f.Ux + by * f.Uy + bz * f.Uz, bside = bx * f.Sx + by * f.Sy + bz * f.Sz;
            double lf = 0, lu = 0, ls = 0;
            for (int e = 0; e < Eggs * 5; e += 5)
            {
                // (in the egg's own measure, each way by its half size and the bone's radius, it is the ball of radius 1)
                double hf = _eggs[e + 2] + r, hu = _eggs[e + 3] + r, hs = _eggs[e + 4] + r;
                double pf = af - _eggs[e], pu = au - _eggs[e + 1];
                double df = bf - af, du = bu - au, ds = bside - aside;
                double qf = pf / hf, qu = pu / hu, qs = aside / hs, ef = df / hf, eu = du / hu, es = ds / hs;
                double size = ef * ef + eu * eu + es * es;
                double t = size < 1e-12 ? 0 : -(qf * ef + qu * eu + qs * es) / size;
                if (t < 0) t = 0; else if (t > 1) t = 1;
                qf += ef * t; qu += eu * t; qs += es * t;
                double inside = qf * qf + qu * qu + qs * qs;
                if (inside >= 1) continue;
                // The way out: the egg's own at the place, and along it as far as its skin.
                double wf = qf / hf, wu = qu / hu, ws = qs / hs;
                double w = JsMath.Sqrt(wf * wf + wu * wu + ws * ws);
                if (w < 1e-9) { wf = 1; wu = 0; ws = 0; } else { wf /= w; wu /= w; ws /= w; }
                double a = wf * wf / (hf * hf) + wu * wu / (hu * hu) + ws * ws / (hs * hs);
                double b = (pf + df * t) * wf / (hf * hf) + (pu + du * t) * wu / (hu * hu) + (aside + ds * t) * ws / (hs * hs);
                double far = (-b + JsMath.Sqrt(Js.Max(0, b * b - a * (inside - 1)))) / a;
                if (far > depth) { depth = far; s = t; lf = wf; lu = wu; ls = ws; }
            }
            if (!(depth > 0)) return false;
            nx = f.Fx * lf + f.Ux * lu + f.Sx * ls; ny = f.Fy * lf + f.Uy * lu + f.Sy * ls; nz = f.Fz * lf + f.Uz * lu + f.Sz * ls;
            return true;
        }
    }
}
