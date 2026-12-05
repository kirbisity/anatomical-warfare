using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// A point or direction of the JS world in doubles: src/pose.js `vec`, each operation the source's own (the same order of
    /// operations, so the same bits). A struct: the rig and the loft make none on the heap.
    /// </summary>
    public struct D3
    {
        public double X, Y, Z;

        public D3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static readonly D3 Zero = new D3(0, 0, 0);
        public static readonly D3 UnitX = new D3(1, 0, 0);
        public static readonly D3 UnitY = new D3(0, 1, 0);

        public static D3 Add(in D3 a, in D3 b) => new D3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static D3 Sub(in D3 a, in D3 b) => new D3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static D3 Scale(in D3 a, double s) => new D3(a.X * s, a.Y * s, a.Z * s);
        public static double Dot(in D3 a, in D3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static D3 Cross(in D3 a, in D3 b) => new D3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        /// <summary>vec.length: a square root, not Math.hypot.</summary>
        public static double Length(in D3 a) => Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z);

        /// <summary>vec.normalize: a zero (or NaN) length divides by 1.</summary>
        public static D3 Normalize(in D3 a)
        {
            double length = Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z);
            if (length == 0 || double.IsNaN(length)) length = 1;
            return new D3(a.X / length, a.Y / length, a.Z / length);
        }

        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
