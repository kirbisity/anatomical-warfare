using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>The user's horse model decoded (src/horsebase.js horseBaseMesh): points in withers' heights (x forward, y up, z to its left).</summary>
    public sealed class HorseBaseMesh
    {
        public float[] Points, Uvs, Tail;
        public int[] Triangles;
        public byte[] Weights, Dock;
        public int Count => Points.Length / 3;
    }

    /// <summary>A surface measured off the mesh (horsebase.js hbSurface): the point at station s (0..1 along), angle a round it, stood off by d.</summary>
    public sealed class HorseSurface
    {
        public const int Stations = 40, Rays = 40;
        private readonly double[][] _centres = new double[Stations + 1][];
        private readonly double[][] _ups = new double[Stations + 1][];
        private readonly float[] _radii = new float[(Stations + 1) * Rays];

        /// <summary>Station i's middle guess and its up (the top, a = π/2), `at` and `up` out.</summary>
        public delegate void Axis(double s, double[] at, double[] up);

        public HorseSurface(double[] tris, Axis axis)
        {
            const double Reach = HorseBase.Reach;
            var at = new double[3];
            var up = new double[3];
            var dir = new double[3];
            for (int i = 0; i <= Stations; i++)
            {
                axis(i / (double)Stations, at, up);
                var down = new[] { -up[0], -up[1], -up[2] };
                double top = HorseBase.Cast(tris, at, up), bottom = HorseBase.Cast(tris, at, down);
                bool hasTop = top >= 0 && top < Reach, hasBottom = bottom >= 0 && bottom < Reach;
                double shift = hasTop && hasBottom ? (top - bottom) / 2 : 0;
                var centre = new[] { at[0] + up[0] * shift, at[1] + up[1] * shift, at[2] + up[2] * shift };
                _centres[i] = centre;
                _ups[i] = new[] { up[0], up[1], up[2] };
                for (int j = 0; j < Rays; j++)
                {
                    double a = j / (double)Rays * HorseBase.Tau;
                    dir[0] = up[0] * JsMath.Sin(a);
                    dir[1] = up[1] * JsMath.Sin(a);
                    dir[2] = JsMath.Cos(a) + up[2] * JsMath.Sin(a);
                    double hit = HorseBase.Cast(tris, centre, dir);
                    // (the JS keeps a double in a Float32Array: `radii`)
                    _radii[i * Rays + j] = hit >= 0 && hit < Reach ? (float)hit : -1f;
                }
            }
            // A ray that met nothing takes its neighbours' round the ring.
            for (int i = 0; i <= Stations; i++)
            {
                for (int j = 0; j < Rays; j++)
                {
                    if (_radii[i * Rays + j] >= 0) continue;
                    double sum = 0;
                    int count = 0;
                    for (int k = 1; k < Rays / 2 && count == 0; k++)
                    {
                        for (int s = 0; s < 2; s++)
                        {
                            int jj = s == 0 ? j - k : j + k;
                            float r = _radii[i * Rays + (jj + Rays) % Rays];
                            if (r >= 0) { sum += r; count++; }
                        }
                    }
                    _radii[i * Rays + j] = count > 0 ? (float)(sum / count) : 0f;
                }
            }
        }

        public void At(double s, double a, double d, double[] into)
        {
            double fs = Math.Max(0, Math.Min(1, s)) * Stations;
            int i0 = Math.Min(Stations - 1, (int)Math.Floor(fs));
            double ts = fs - i0;
            double fa = ((a / HorseBase.Tau % 1 + 1) % 1) * Rays;
            int j0 = (int)Math.Floor(fa) % Rays;
            int j1 = (j0 + 1) % Rays;
            double ta = fa - Math.Floor(fa);
            double ring0 = _radii[i0 * Rays + j0] * (1 - ta) + _radii[i0 * Rays + j1] * ta;
            double ring1 = _radii[(i0 + 1) * Rays + j0] * (1 - ta) + _radii[(i0 + 1) * Rays + j1] * ta;
            double r = ring0 * (1 - ts) + ring1 * ts + d;
            double[] c0 = _centres[i0], c1 = _centres[i0 + 1], u0 = _ups[i0], u1 = _ups[i0 + 1];
            double ux = u0[0] + (u1[0] - u0[0]) * ts, uy = u0[1] + (u1[1] - u0[1]) * ts, uz = u0[2] + (u1[2] - u0[2]) * ts;
            double sin = JsMath.Sin(a), cos = JsMath.Cos(a);
            into[0] = c0[0] + (c1[0] - c0[0]) * ts + ux * sin * r;
            into[1] = c0[1] + (c1[1] - c0[1]) * ts + uy * sin * r;
            into[2] = c0[2] + (c1[2] - c0[2]) * ts + cos * r + uz * sin * r;
        }
    }

    /// <summary>The model's surfaces and landmarks (horsebase.js horseBaseFit), as far as the view and the tack need them.</summary>
    public sealed class HorseFit
    {
        public HorseSurface Body, Neck, Head;
        public double[] NeckPivot, Poll, Muzzle, TailRoot, DockRoot;
        public double HeadLength, HeadAngle, TrunkFrom, TrunkTo;

        /// <summary>horsebase.js bodyFn(x, a, d): x along the trunk as the loft's, clamped to the model's trunk (a round cap past either end).</summary>
        public void BodyAt(double x, double a, double d, double[] into)
        {
            double s = (x - TrunkFrom) / (TrunkTo - TrunkFrom);
            if (s >= 0 && s <= 1) { Body.At(s, a, d, into); return; }
            int end = s < 0 ? 0 : 1;
            var top = new double[3];
            var bottom = new double[3];
            var ring = new double[3];
            Body.At(end, Math.PI / 2, 0, top);
            Body.At(end, -Math.PI / 2, 0, bottom);
            double cx = (top[0] + bottom[0]) / 2, cy = (top[1] + bottom[1]) / 2;
            double half = (top[1] - bottom[1]) / 2;
            double past = Math.Min(half, Math.Abs(x - (end == 1 ? TrunkTo : TrunkFrom)));
            double ratio = past / half;
            double shrink = JsMath.Sqrt(Math.Max(0, 1 - ratio * ratio));
            Body.At(end, a, 0, ring);
            double outward = JsMath.Hypot(ring[1] - cy, ring[2]);
            if (outward == 0) outward = 1;
            double scale = shrink + d / outward;
            into[0] = cx + (end == 1 ? past : -past);
            into[1] = cy + (ring[1] - cy) * scale;
            into[2] = ring[2] * scale;
        }

        /// <summary>The trunk's height at x, a = π/2 or -π/2 (the loft's `backAt` and its belly).</summary>
        public double BodyY(double x, double a)
        {
            var p = new double[3];
            BodyAt(x, a, 0, p);
            return p[1];
        }
    }

    /// <summary>src/horsebase.js: the model's mesh decoded and its fit measured, once.</summary>
    public static class HorseBase
    {
        public const double Tau = Math.PI * 2;
        /// <summary>HB_REACH: no part of a horse is further than this from the middle of its own cross-section.</summary>
        public const double Reach = 0.32;
        private const double TailShare = 0.5;
        private const double DockRadius = 0.04;
        private const int PartBody = 0, PartNeck = 1, PartHead = 2;

        private static HorseBaseMesh _mesh;
        private static HorseFit _fit;

        public static HorseBaseMesh Mesh()
        {
            if (_mesh != null) return _mesh;
            byte[] pb = Convert.FromBase64String(HorseBaseData.Points), ub = Convert.FromBase64String(HorseBaseData.Uvs), tb = Convert.FromBase64String(HorseBaseData.Triangles);
            var mesh = new HorseBaseMesh { Weights = Convert.FromBase64String(HorseBaseData.Weights) };
            byte[] tail = Convert.FromBase64String(HorseBaseData.Tail);
            mesh.Points = new float[pb.Length / 2];
            for (int i = 0; i < mesh.Points.Length; i++) mesh.Points[i] = (float)(BitConverter.ToInt16(pb, i * 2) / 16000.0);
            mesh.Uvs = new float[ub.Length / 2];
            for (int i = 0; i < mesh.Uvs.Length; i++) mesh.Uvs[i] = (float)(BitConverter.ToUInt16(ub, i * 2) / 65535.0);
            mesh.Triangles = new int[tb.Length / 2];
            for (int i = 0; i < mesh.Triangles.Length; i++) mesh.Triangles[i] = BitConverter.ToUInt16(tb, i * 2);
            mesh.Tail = new float[tail.Length];
            for (int i = 0; i < tail.Length; i++) mesh.Tail[i] = (float)(tail[i] / 255.0);
            double[] root = HorseBaseData.DockRoot, end = HorseBaseData.DockEnd;
            double bx = end[0] - root[0], by = end[1] - root[1];
            double boneSquared = bx * bx + by * by;
            mesh.Dock = new byte[mesh.Count];
            for (int v = 0; v < mesh.Count; v++)
            {
                double x = mesh.Points[v * 3], y = mesh.Points[v * 3 + 1], z = mesh.Points[v * 3 + 2];
                double along = ((x - root[0]) * bx + (y - root[1]) * by) / boneSquared;
                double t = Math.Min(1, along);
                mesh.Dock[v] = (byte)(along >= 0 && JsMath.Hypot(x - root[0] - bx * t, y - root[1] - by * t, z) < DockRadius ? 1 : 0);
            }
            _mesh = mesh;
            return mesh;
        }

        /// <summary>The nearest a ray from <paramref name="o"/> along unit <paramref name="d"/> meets the triangles (each 9 numbers; Möller-Trumbore), or -1.</summary>
        public static double Cast(double[] tris, double[] o, double[] d)
        {
            double best = double.PositiveInfinity;
            for (int b = 0; b < tris.Length; b += 9)
            {
                double e1x = tris[b + 3] - tris[b], e1y = tris[b + 4] - tris[b + 1], e1z = tris[b + 5] - tris[b + 2];
                double e2x = tris[b + 6] - tris[b], e2y = tris[b + 7] - tris[b + 1], e2z = tris[b + 8] - tris[b + 2];
                double px = d[1] * e2z - d[2] * e2y, py = d[2] * e2x - d[0] * e2z, pz = d[0] * e2y - d[1] * e2x;
                double det = e1x * px + e1y * py + e1z * pz;
                if (Math.Abs(det) < 1e-12) continue;
                double inv = 1 / det;
                double tx = o[0] - tris[b], ty = o[1] - tris[b + 1], tz = o[2] - tris[b + 2];
                double u = (tx * px + ty * py + tz * pz) * inv;
                if (u < 0 || u > 1) continue;
                double qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
                double v = (d[0] * qx + d[1] * qy + d[2] * qz) * inv;
                if (v < 0 || u + v > 1) continue;
                double t = (e2x * qx + e2y * qy + e2z * qz) * inv;
                if (t > 1e-6 && t < best) best = t;
            }
            return best < double.PositiveInfinity ? best : -1;
        }

        private delegate bool Keep(int vertex);

        /// <summary>The triangles whose three corners pass <paramref name="keep"/>, flat (each 9 numbers, the points as doubles).</summary>
        private static double[] Triangles(HorseBaseMesh mesh, Keep keep)
        {
            int n = 0;
            int[] t = mesh.Triangles;
            for (int k = 0; k < t.Length; k += 3) if (keep(t[k]) && keep(t[k + 1]) && keep(t[k + 2])) n++;
            var flat = new double[n * 9];
            int at = 0;
            for (int k = 0; k < t.Length; k += 3)
            {
                if (!(keep(t[k]) && keep(t[k + 1]) && keep(t[k + 2]))) continue;
                for (int c = 0; c < 3; c++) for (int axis = 0; axis < 3; axis++) flat[at++] = mesh.Points[t[k + c] * 3 + axis];
            }
            return flat;
        }

        private static double[] Unit(double x, double y, double z)
        {
            double length = JsMath.Hypot(x, y, z);
            if (length == 0) length = 1;
            return new[] { x / length, y / length, z / length };
        }

        public static HorseFit Fit()
        {
            if (_fit != null) return _fit;
            HorseBaseMesh mesh = Mesh();
            float[] points = mesh.Points;
            byte[] weights = mesh.Weights;
            string[] parts = HorseBaseData.Parts;
            Keep trunk = v => weights[v * 3] == PartBody && !(mesh.Tail[v] > TailShare);
            Keep upperLeg = v => parts[weights[v * 3]].EndsWith(".upper", StringComparison.Ordinal);
            double[] trunkSkin = Triangles(mesh, v => trunk(v) || upperLeg(v));
            double[] neckSkin = Triangles(mesh, v => weights[v * 3] == PartNeck || trunk(v));
            double[] headSkin = Triangles(mesh, v => weights[v * 3] == PartHead);
            double front = double.NegativeInfinity, back = double.PositiveInfinity;
            for (int v = 0; v < mesh.Count; v++)
            {
                if (!trunk(v) || mesh.Dock[v] != 0) continue;
                front = Math.Max(front, points[v * 3]);
                back = Math.Min(back, points[v * 3]);
            }
            const double inset = 0.02;
            double trunkFrom = back + inset, trunkTo = front - inset;
            const double trunkMiddle = 0.76;
            var fit = new HorseFit { TrunkFrom = trunkFrom, TrunkTo = trunkTo };
            fit.Body = new HorseSurface(trunkSkin, (double s, double[] at, double[] up) =>
            {
                at[0] = trunkFrom + (trunkTo - trunkFrom) * s; at[1] = trunkMiddle; at[2] = 0;
                up[0] = 0; up[1] = 1; up[2] = 0;
            });
            double[] neckPivot = HorseBaseData.NeckPivot, poll = HorseBaseData.Poll;
            double[] neckAlong = Unit(poll[0] - neckPivot[0], poll[1] - neckPivot[1], 0);
            double[] neckUp = { -neckAlong[1], neckAlong[0], 0 };
            const double neckStart = 0.2;
            fit.Neck = new HorseSurface(neckSkin, (double t, double[] at, double[] up) =>
            {
                double share = neckStart + (1 - neckStart) * t;
                at[0] = neckPivot[0] + (poll[0] - neckPivot[0]) * share; at[1] = neckPivot[1] + (poll[1] - neckPivot[1]) * share; at[2] = 0;
                up[0] = neckUp[0]; up[1] = neckUp[1]; up[2] = neckUp[2];
            });
            // The head: from the poll to the muzzle's tip (the head's point furthest down its bone's line), its top the face.
            double[] tip = poll;
            double reach = 0;
            double[] tipJoint = HorseBaseData.HeadTip;
            double[] headDirection = Unit(tipJoint[0] - poll[0], tipJoint[1] - poll[1], 0);
            for (int v = 0; v < mesh.Count; v++)
            {
                if (weights[v * 3] != PartHead) continue;
                double along = (points[v * 3] - poll[0]) * headDirection[0] + (points[v * 3 + 1] - poll[1]) * headDirection[1];
                if (along > reach)
                {
                    reach = along;
                    tip = new[] { poll[0] + headDirection[0] * along, poll[1] + headDirection[1] * along, 0 };
                }
            }
            double[] headAlong = Unit(tip[0] - poll[0], tip[1] - poll[1], 0);
            double[] headUp = { -headAlong[1], headAlong[0], 0 };
            const double headInset = 0.03;
            double[] tipFinal = tip;
            fit.Head = new HorseSurface(headSkin, (double s, double[] at, double[] up) =>
            {
                double share = headInset + (1 - 2 * headInset) * s;
                at[0] = poll[0] + (tipFinal[0] - poll[0]) * share; at[1] = poll[1] + (tipFinal[1] - poll[1]) * share; at[2] = 0;
                up[0] = headUp[0]; up[1] = headUp[1]; up[2] = 0;
            });
            fit.NeckPivot = neckPivot;
            fit.Poll = poll;
            fit.Muzzle = tip;
            fit.HeadLength = reach;
            fit.HeadAngle = JsMath.Atan2(-headAlong[1], headAlong[0]);
            fit.TailRoot = HorseBaseData.DockEnd;
            fit.DockRoot = HorseBaseData.DockRoot;
            _fit = fit;
            return fit;
        }
    }
}
