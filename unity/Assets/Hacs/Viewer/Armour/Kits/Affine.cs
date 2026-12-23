using System;

namespace Hacs.Viewer
{
    /// <summary>A bone's map from the bind pose to where it is posed: three columns and a place, in the JS world's axes (x forward, y up, z to the l side). A struct: the kits' solver makes none on the heap.</summary>
    public struct Affine
    {
        public D3 X, Y, Z, T;

        public static readonly Affine Identity = new Affine { X = new D3(1, 0, 0), Y = new D3(0, 1, 0), Z = new D3(0, 0, 1) };

        /// <summary>From a column-major 4×4 (three.js order) at <paramref name="at"/>.</summary>
        public static Affine Of(double[] m, int at) => new Affine
        {
            X = new D3(m[at], m[at + 1], m[at + 2]), Y = new D3(m[at + 4], m[at + 5], m[at + 6]), Z = new D3(m[at + 8], m[at + 9], m[at + 10]), T = new D3(m[at + 12], m[at + 13], m[at + 14]),
        };

        /// <summary>As <see cref="Of(double[], int)"/>, from floats (<see cref="Skinning.BoneMatrices"/>' output).</summary>
        public static Affine Of(float[] m, int at) => new Affine
        {
            X = new D3(m[at], m[at + 1], m[at + 2]), Y = new D3(m[at + 4], m[at + 5], m[at + 6]), Z = new D3(m[at + 8], m[at + 9], m[at + 10]), T = new D3(m[at + 12], m[at + 13], m[at + 14]),
        };

        public D3 Vector(in D3 v) => new D3(X.X * v.X + Y.X * v.Y + Z.X * v.Z, X.Y * v.X + Y.Y * v.Y + Z.Y * v.Z, X.Z * v.X + Y.Z * v.Y + Z.Z * v.Z);

        public D3 Point(in D3 p) => D3.Add(Vector(p), T);

        /// <summary><paramref name="a"/> after <paramref name="b"/>.</summary>
        public static Affine Multiply(in Affine a, in Affine b) => new Affine { X = a.Vector(b.X), Y = a.Vector(b.Y), Z = a.Vector(b.Z), T = a.Point(b.T) };

        /// <summary>A turn of <paramref name="angle"/> (rad, right-handed) about the line through <paramref name="point"/> along the unit <paramref name="axis"/>.</summary>
        public static Affine Turn(in D3 point, in D3 axis, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle), k = 1 - c;
            double x = axis.X, y = axis.Y, z = axis.Z;
            var turn = new Affine
            {
                X = new D3(c + x * x * k, y * x * k + z * s, z * x * k - y * s),
                Y = new D3(x * y * k - z * s, c + y * y * k, z * y * k + x * s),
                Z = new D3(x * z * k + y * s, y * z * k - x * s, c + z * z * k),
            };
            turn.T = D3.Sub(point, turn.Vector(point));
            return turn;
        }

        /// <summary>The turn from a bone's bind frame to its posed one (the axes alone).</summary>
        public static Affine TurnOf(in BoneFrame posed, in BoneFrame bind) => new Affine
        {
            X = Along(posed, bind.X.X, bind.Y.X, bind.Z.X), Y = Along(posed, bind.X.Y, bind.Y.Y, bind.Z.Y), Z = Along(posed, bind.X.Z, bind.Y.Z, bind.Z.Z),
        };

        private static D3 Along(in BoneFrame f, double x, double y, double z) =>
            new D3(f.X.X * x + f.Y.X * y + f.Z.X * z, f.X.Y * x + f.Y.Y * y + f.Z.Y * z, f.X.Z * x + f.Y.Z * y + f.Z.Z * z);

        private static double Dot(double a0, double b0, double a1, double b1, double a2, double b2) => a0 * b0 + a1 * b1 + a2 * b2;

        /// <summary>The axis (unit) and angle (0..pi) of the turn that takes <paramref name="from"/> to <paramref name="to"/>, both pure turns; false where there is none.</summary>
        public static bool TurnBetween(in Affine from, in Affine to, out D3 axis, out double angle)
        {
            double m00 = Dot(to.X.X, from.X.X, to.Y.X, from.Y.X, to.Z.X, from.Z.X), m01 = Dot(to.X.X, from.X.Y, to.Y.X, from.Y.Y, to.Z.X, from.Z.Y), m02 = Dot(to.X.X, from.X.Z, to.Y.X, from.Y.Z, to.Z.X, from.Z.Z);
            double m10 = Dot(to.X.Y, from.X.X, to.Y.Y, from.Y.X, to.Z.Y, from.Z.X), m11 = Dot(to.X.Y, from.X.Y, to.Y.Y, from.Y.Y, to.Z.Y, from.Z.Y), m12 = Dot(to.X.Y, from.X.Z, to.Y.Y, from.Y.Z, to.Z.Y, from.Z.Z);
            double m20 = Dot(to.X.Z, from.X.X, to.Y.Z, from.Y.X, to.Z.Z, from.Z.X), m21 = Dot(to.X.Z, from.X.Y, to.Y.Z, from.Y.Y, to.Z.Z, from.Z.Y), m22 = Dot(to.X.Z, from.X.Z, to.Y.Z, from.Y.Z, to.Z.Z, from.Z.Z);
            // (through the quaternion, by its largest part: sound at a half turn too)
            double w, x, y, z, trace = m00 + m11 + m22;
            if (trace > 0) { w = trace + 1; x = m21 - m12; y = m02 - m20; z = m10 - m01; }
            else if (m00 >= m11 && m00 >= m22) { w = m21 - m12; x = 1 + m00 - m11 - m22; y = m01 + m10; z = m02 + m20; }
            else if (m11 >= m22) { w = m02 - m20; x = m01 + m10; y = 1 + m11 - m00 - m22; z = m12 + m21; }
            else { w = m10 - m01; x = m02 + m20; y = m12 + m21; z = 1 + m22 - m00 - m11; }
            if (w < 0) { w = -w; x = -x; y = -y; z = -z; }
            double s = Math.Sqrt(x * x + y * y + z * z);
            axis = D3.UnitY;
            angle = 0;
            if (!(s > 1e-9 * Math.Max(1e-12, w))) return false;
            axis = new D3(x / s, y / s, z / s);
            angle = 2 * Math.Atan2(s, w);
            return true;
        }
    }
}
