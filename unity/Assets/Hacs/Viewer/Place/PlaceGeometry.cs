using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>render.js scatterRandom (:934): a seeded linear congruential generator, 0..1. Exact (32-bit integer arithmetic).</summary>
    public sealed class ScatterRandom
    {
        private uint _state;

        public ScatterRandom(uint seed) => _state = seed;

        public double Next()
        {
            unchecked { _state = _state * 1664525u + 1013904223u; }
            return _state / 4294967296.0;
        }
    }

    /// <summary>props/rural.js ruralRandom (:20): a seeded generator, 0..1. Exact (32-bit integer arithmetic, as Math.imul).</summary>
    public sealed class RuralRandom
    {
        private uint _state;

        public RuralRandom(uint seed) => _state = seed;

        public double Next()
        {
            unchecked
            {
                _state += 0x6d2b79f5u;
                uint t = (_state ^ (_state >> 15)) * (1u | _state);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    /// <summary>
    /// The geometry the places are made of, as the JS computes it (the golden checks each). The JS world's axes; doubles where the JS has numbers.
    /// Where the JS calls three.js (an Euler, a sphere's grid) three's arithmetic is written out.
    /// </summary>
    public static class PlaceGeometry
    {
        // ---- the ring (render.js buildRing :2379-2422)

        /// <summary>The ring's pieces in the order buildRing adds them, for the ring whose floor is <paramref name="ringHalf"/> (WORLD.ringHalf) wide each way.</summary>
        public static RingPart[] RingParts(double ringHalf, int red, int blue)
        {
            double half = ringHalf + 0.2;
            var parts = new System.Collections.Generic.List<RingPart>(24);
            void Box(double sx, double sy, double sz, double x, double y, double z, int colour) =>
                parts.Add(new RingPart { Kind = 0, Px = x, Py = y, Pz = z, Sx = sx, Sy = sy, Sz = sz, Ax = 0, Ay = 1, Az = 0, Colour = colour });
            Box(half * 2 + 0.6, 0.4, half * 2 + 0.6, 0, -0.2, 0, 0x9aa7b8);
            parts.Add(new RingPart { Kind = 2, Px = 0, Py = 0.002, Pz = 0, Radius = 0.9, Ax = 0, Ay = 1, Az = 0, Colour = 0x8592a6 });
            Box(half * 2 + 0.7, 1.1, half * 2 + 0.7, 0, -0.95, 0, 0x171a24);
            parts.Add(new RingPart { Kind = 3, Px = 0, Py = -1.5, Pz = 0, Sx = 40, Sy = 40, Ax = 0, Ay = 1, Az = 0, Colour = 0x0e1018 });
            var corners = new[] { (half, half, 0xd8d8d8), (-half, half, red), (-half, -half, 0xd8d8d8), (half, -half, blue) };
            foreach (var (x, z, colour) in corners)
            {
                parts.Add(new RingPart { Kind = 1, Px = x, Py = 0.72, Pz = z, Sy = 1.45, Radius = 0.06, Ax = 0, Ay = 1, Az = 0, Colour = 0x9ea3ad, Metal = 0.6 });
                Box(0.16, 1.05, 0.16, x * 0.985, 0.85, z * 0.985, colour);
            }
            foreach (double height in new[] { 0.42, 0.82, 1.22 })
            {
                for (int side = 0; side < 4; side++)
                {
                    var (ax, az, _) = corners[side];
                    var (bx, bz, _) = corners[(side + 1) % 4];
                    double length = Hypot(bx - ax, bz - az);
                    // rope.rotation.z = PI / 2; rope.rotation.y = atan2(-(bz - az), bx - ax): the cylinder's y turned by the Euler (XYZ)
                    EulerXyz(0, 1, 0, 0, JsMath.Atan2(-(bz - az), bx - ax), Math.PI / 2, out double rx, out double ry, out double rz);
                    parts.Add(new RingPart { Kind = 1, Px = (ax + bx) / 2, Py = height, Pz = (az + bz) / 2, Sy = length, Radius = 0.022, Ax = rx, Ay = ry, Az = rz, Colour = 0xeeeeee });
                }
            }
            return parts.ToArray();
        }

        private static double Hypot(double x, double z) => JsMath.Hypot(x, z);

        /// <summary>three's Euler 'XYZ' (the default) applied to a vector: R = Rx * Ry * Rz, so z first.</summary>
        public static void EulerXyz(double x, double y, double z, double ex, double ey, double ez, out double ox, out double oy, out double oz)
        {
            double a = x * JsMath.Cos(ez) - y * JsMath.Sin(ez), b = x * JsMath.Sin(ez) + y * JsMath.Cos(ez);
            x = a; y = b;
            a = x * JsMath.Cos(ey) + z * JsMath.Sin(ey); b = -x * JsMath.Sin(ey) + z * JsMath.Cos(ey);
            x = a; z = b;
            a = y * JsMath.Cos(ex) - z * JsMath.Sin(ex); b = y * JsMath.Sin(ex) + z * JsMath.Cos(ex);
            ox = x; oy = a; oz = b;
        }

        // ---- litter (render.js fieldSpots :958-968, fieldLitter :971-982)

        /// <summary>
        /// <paramref name="count"/> spots [x, z, scale, turn] over a field half[0] by half[1], kept off the fighting floor (keep half sizes, plus a metre).
        /// Appended to <paramref name="into"/> from <paramref name="at"/>.
        /// </summary>
        public static void FieldSpots(ScatterRandom random, int count, double halfX, double halfZ, double keepX, double keepZ, double smallest, double largest, double[] into, int at)
        {
            int made = 0;
            while (made < count)
            {
                double x = (random.Next() * 2 - 1) * halfX;
                double z = (random.Next() * 2 - 1) * halfZ;
                if (Math.Abs(x) < keepX + 1 && Math.Abs(z) < keepZ + 1) continue;
                double scale = smallest + random.Next() * (largest - smallest);
                double turn = random.Next() * Math.PI * 2;
                int k = (at + made) * 4;
                into[k] = x; into[k + 1] = z; into[k + 2] = scale; into[k + 3] = turn;
                made++;
            }
        }

        /// <summary>fieldLitter's spots: the tufts' ([0.7, 1.3] scale) then the stones' ([0.5, 1.8]), one generator. Four numbers a spot.</summary>
        public static void Litter(PlaceSpec spec, out double[] tufts, out double[] stones)
        {
            var random = new ScatterRandom(spec.LitterSeed);
            tufts = new double[spec.Tufts * 4];
            stones = new double[spec.Stones * 4];
            FieldSpots(random, spec.Tufts, spec.LitterHalfX, spec.LitterHalfZ, spec.HalfX, spec.HalfZ, 0.7, 1.3, tufts, 0);
            FieldSpots(random, spec.Stones, spec.LitterHalfX, spec.LitterHalfZ, spec.HalfX, spec.HalfZ, 0.5, 1.8, stones, 0);
        }

        // ---- the field's rail (props/rural.js ruralFieldRail :1285-1329)

        /// <summary>The posts and the rail sticks as the source lays them out, with its random calls in its order (spacing 4, top 0.9).</summary>
        public static void Rail(double halfX, double halfZ, out RailPost[] posts, out RailStick[] sticks)
        {
            const double spacing = 4, top = 0.9;
            var random = new RuralRandom(907);
            var postList = new System.Collections.Generic.List<RailPost>();
            var stickList = new System.Collections.Generic.List<RailStick>();
            var sides = new[]
            {
                (2 * halfX, 0.0, -halfZ, 0.0), (2 * halfX, 0.0, halfZ, 0.0),
                (2 * halfZ, -halfX, 0.0, Math.PI / 2), (2 * halfZ, halfX, 0.0, Math.PI / 2),
            };
            var done = new System.Collections.Generic.HashSet<string>();
            foreach (var (length, cx, cz, turn) in sides)
            {
                var here = new System.Collections.Generic.List<double[]>();
                for (double at = -length / 2; at <= length / 2 + 1e-6; at += spacing) here.Add(new[] { cx + (turn != 0 ? 0 : at), 0.0, cz + (turn != 0 ? at : 0) });
                foreach (double[] post in here)
                {
                    // (JS toFixed(2): the key is only to skip the corner post a second side lays again)
                    string key = Math.Round(post[0], 2, MidpointRounding.AwayFromZero).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                                 Math.Round(post[2], 2, MidpointRounding.AwayFromZero).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                    if (!done.Add(key)) continue;
                    double yaw = turn + (random.Next() < 0.5 ? 0 : Math.PI) + (random.Next() - 0.5) * 0.15;
                    double tiltX = (random.Next() - 0.5) * 0.04;
                    double tiltZ = (random.Next() - 0.5) * 0.04;
                    double grey = 0.85 + random.Next() * 0.25;
                    postList.Add(new RailPost { X = post[0], Z = post[2], Yaw = yaw, TiltX = tiltX, TiltZ = tiltZ, Grey = grey });
                }
                for (int k = 0; k < here.Count - 1; k++)
                {
                    foreach (double height in new[] { top - 0.43, top })
                    {
                        double[] a = { here[k][0], here[k][1], here[k][2] }, b = { here[k + 1][0], here[k + 1][1], here[k + 1][2] };
                        a[1] = height + (random.Next() - 0.5) * 0.03;
                        b[1] = height + (random.Next() - 0.5) * 0.03;
                        double dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
                        double l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        double ex = dx / l * 0.05, ey = dy / l * 0.05, ez = dz / l * 0.05;
                        a[0] -= ex; a[1] -= ey; a[2] -= ez;
                        b[0] += ex; b[1] += ey; b[2] += ez;
                        double mx = a[0] + (b[0] - a[0]) * 0.5, my = a[1] + (b[1] - a[1]) * 0.5, mz = a[2] + (b[2] - a[2]) * 0.5;
                        my -= 0.02 + random.Next() * 0.02;
                        double grey = 0.9 + random.Next() * 0.2;
                        double roll = (random.Next() - 0.5) * 0.2;
                        stickList.Add(new RailStick { Ax = a[0], Ay = a[1], Az = a[2], Bx = mx, By = my, Bz = mz, Roll = roll, Grey = grey });
                        stickList.Add(new RailStick { Ax = mx, Ay = my, Az = mz, Bx = b[0], By = b[1], Bz = b[2], Roll = roll, Grey = grey });
                    }
                }
            }
            posts = postList.ToArray();
            sticks = stickList.ToArray();
        }

        // ---- three's SphereGeometry

        /// <summary>SphereGeometry(radius, w, h, phiStart, phiLength, thetaStart, thetaLength): positions (xyz), uvs and indices, as three builds the grid.</summary>
        public static void Sphere(double radius, int w, int h, double phiStart, double phiLength, double thetaStart, double thetaLength, out double[] positions, out double[] uvs, out int[] indices)
        {
            double thetaEnd = Math.Min(thetaStart + thetaLength, Math.PI);
            int rows = h + 1, cols = w + 1;
            positions = new double[rows * cols * 3];
            uvs = new double[rows * cols * 2];
            var list = new System.Collections.Generic.List<int>();
            for (int iy = 0; iy <= h; iy++)
            {
                double v = (double)iy / h;
                double uOffset = 0;
                if (iy == 0 && thetaStart == 0) uOffset = 0.5 / w;
                else if (iy == h && thetaEnd == Math.PI) uOffset = -0.5 / w;
                for (int ix = 0; ix <= w; ix++)
                {
                    double u = (double)ix / w;
                    int i = iy * cols + ix;
                    positions[i * 3] = -radius * JsMath.Cos(phiStart + u * phiLength) * JsMath.Sin(thetaStart + v * thetaLength);
                    positions[i * 3 + 1] = radius * JsMath.Cos(thetaStart + v * thetaLength);
                    positions[i * 3 + 2] = radius * JsMath.Sin(phiStart + u * phiLength) * JsMath.Sin(thetaStart + v * thetaLength);
                    uvs[i * 2] = u + uOffset;
                    uvs[i * 2 + 1] = 1 - v;
                }
            }
            for (int iy = 0; iy < h; iy++)
            {
                for (int ix = 0; ix < w; ix++)
                {
                    int a = iy * cols + ix + 1, b = iy * cols + ix, c = (iy + 1) * cols + ix, d = (iy + 1) * cols + ix + 1;
                    if (iy != 0 || thetaStart > 0) { list.Add(a); list.Add(b); list.Add(d); }
                    if (iy != h - 1 || thetaEnd < Math.PI) { list.Add(b); list.Add(c); list.Add(d); }
                }
            }
            indices = list.ToArray();
        }
    }
}
