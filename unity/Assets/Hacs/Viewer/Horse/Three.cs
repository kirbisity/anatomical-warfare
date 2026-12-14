using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The three.js (r128) arithmetic the horse view calls, written out as the library has it (it is not in the C# build): Matrix4 as 16
    /// doubles, column-major; Quaternion.setFromEuler and setFromRotationMatrix; Matrix4.compose, makeBasis, makeScale; Vector3.normalize
    /// (times 1 / length, as three's divideScalar), addScaledVector, crossVectors, applyMatrix4. The golden tool writes the same out in JS.
    /// </summary>
    public static class Three
    {
        public const int XYZ = 0, YXZ = 1;

        public static void Identity(double[] m, int at)
        {
            for (int i = 0; i < 16; i++) m[at + i] = (i % 5 == 0) ? 1 : 0;
        }

        public static void Translation(double[] m, double x, double y, double z)
        {
            Identity(m, 0);
            m[12] = x; m[13] = y; m[14] = z;
        }

        public static void Scale(double[] m, double x, double y, double z)
        {
            Array.Clear(m, 0, 16);
            m[0] = x; m[5] = y; m[10] = z; m[15] = 1;
        }

        /// <summary>Matrix4.makeBasis(x, y, z) (the columns), at <paramref name="at"/>.</summary>
        public static void Basis(double[] m, int at, double[] x, double[] y, double[] z)
        {
            m[at] = x[0]; m[at + 4] = y[0]; m[at + 8] = z[0]; m[at + 12] = 0;
            m[at + 1] = x[1]; m[at + 5] = y[1]; m[at + 9] = z[1]; m[at + 13] = 0;
            m[at + 2] = x[2]; m[at + 6] = y[2]; m[at + 10] = z[2]; m[at + 14] = 0;
            m[at + 3] = 0; m[at + 7] = 0; m[at + 11] = 0; m[at + 15] = 1;
        }

        public static void Normalize(double[] v)
        {
            double length = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            if (length == 0) length = 1;
            double s = 1 / length;
            v[0] *= s; v[1] *= s; v[2] *= s;
        }

        public static void Cross(double[] a, double[] b, double[] into)
        {
            double x = a[1] * b[2] - a[2] * b[1], y = a[2] * b[0] - a[0] * b[2], z = a[0] * b[1] - a[1] * b[0];
            into[0] = x; into[1] = y; into[2] = z;
        }

        /// <summary>horseview.js baseHorseFrame: y from <paramref name="from"/> to <paramref name="to"/>, x towards <paramref name="forward"/> square to it, the origin at from.</summary>
        [ThreadStatic] private static double[] _y, _x, _z;

        public static void BaseFrame(double[] from, double[] to, double[] forward, double[] into)
        {
            // (round 25, the per-frame garbage: the three axes in this thread's kept arrays, not three new ones a leg a frame; the same sums)
            double[] y = _y ??= new double[3], x = _x ??= new double[3], z = _z ??= new double[3];
            y[0] = to[0] - from[0]; y[1] = to[1] - from[1]; y[2] = to[2] - from[2];
            Normalize(y);
            x[0] = forward[0]; x[1] = forward[1]; x[2] = forward[2];
            double d = -(x[0] * y[0] + x[1] * y[1] + x[2] * y[2]);
            x[0] += y[0] * d; x[1] += y[1] * d; x[2] += y[2] * d;
            Normalize(x);
            z[0] = 0; z[1] = 0; z[2] = 0;
            Cross(x, y, z);
            Basis(into, 0, x, y, z);
            into[12] = from[0]; into[13] = from[1]; into[14] = from[2];
        }

        /// <summary>Quaternion.setFromEuler (the order XYZ or YXZ).</summary>
        public static void QuaternionOfEuler(double ex, double ey, double ez, int order, double[] q)
        {
            double c1 = JsMath.Cos(ex / 2), c2 = JsMath.Cos(ey / 2), c3 = JsMath.Cos(ez / 2);
            double s1 = JsMath.Sin(ex / 2), s2 = JsMath.Sin(ey / 2), s3 = JsMath.Sin(ez / 2);
            if (order == XYZ)
            {
                q[0] = s1 * c2 * c3 + c1 * s2 * s3;
                q[1] = c1 * s2 * c3 - s1 * c2 * s3;
                q[2] = c1 * c2 * s3 + s1 * s2 * c3;
                q[3] = c1 * c2 * c3 - s1 * s2 * s3;
            }
            else
            {
                q[0] = s1 * c2 * c3 + c1 * s2 * s3;
                q[1] = c1 * s2 * c3 - s1 * c2 * s3;
                q[2] = c1 * c2 * s3 - s1 * s2 * c3;
                q[3] = c1 * c2 * c3 + s1 * s2 * s3;
            }
        }

        /// <summary>Quaternion.setFromRotationMatrix (the rotation part of the matrix at <paramref name="at"/>).</summary>
        public static void QuaternionOfMatrix(double[] te, int at, double[] q)
        {
            double m11 = te[at], m12 = te[at + 4], m13 = te[at + 8], m21 = te[at + 1], m22 = te[at + 5], m23 = te[at + 9], m31 = te[at + 2], m32 = te[at + 6], m33 = te[at + 10];
            double trace = m11 + m22 + m33;
            if (trace > 0)
            {
                double s = 0.5 / Math.Sqrt(trace + 1.0);
                q[3] = 0.25 / s; q[0] = (m32 - m23) * s; q[1] = (m13 - m31) * s; q[2] = (m21 - m12) * s;
            }
            else if (m11 > m22 && m11 > m33)
            {
                double s = 2.0 * Math.Sqrt(1.0 + m11 - m22 - m33);
                q[3] = (m32 - m23) / s; q[0] = 0.25 * s; q[1] = (m12 + m21) / s; q[2] = (m13 + m31) / s;
            }
            else if (m22 > m33)
            {
                double s = 2.0 * Math.Sqrt(1.0 + m22 - m11 - m33);
                q[3] = (m13 - m31) / s; q[0] = (m12 + m21) / s; q[1] = 0.25 * s; q[2] = (m23 + m32) / s;
            }
            else
            {
                double s = 2.0 * Math.Sqrt(1.0 + m33 - m11 - m22);
                q[3] = (m21 - m12) / s; q[0] = (m13 + m31) / s; q[1] = (m23 + m32) / s; q[2] = 0.25 * s;
            }
        }

        /// <summary>Matrix4.compose(position, quaternion, (1, 1, 1)).</summary>
        public static void Compose(double[] te, int at, double px, double py, double pz, double[] q)
        {
            double x = q[0], y = q[1], z = q[2], w = q[3];
            double x2 = x + x, y2 = y + y, z2 = z + z;
            double xx = x * x2, xy = x * y2, xz = x * z2, yy = y * y2, yz = y * z2, zz = z * z2, wx = w * x2, wy = w * y2, wz = w * z2;
            te[at] = (1 - (yy + zz)); te[at + 1] = (xy + wz); te[at + 2] = (xz - wy); te[at + 3] = 0;
            te[at + 4] = (xy - wz); te[at + 5] = (1 - (xx + zz)); te[at + 6] = (yz + wx); te[at + 7] = 0;
            te[at + 8] = (xz + wy); te[at + 9] = (yz - wx); te[at + 10] = (1 - (xx + yy)); te[at + 11] = 0;
            te[at + 12] = px; te[at + 13] = py; te[at + 14] = pz; te[at + 15] = 1;
        }
    }
}
