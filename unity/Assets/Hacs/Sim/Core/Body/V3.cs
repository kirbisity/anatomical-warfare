// src/pose.js:114-127 `vec` (slice C6a): the 3-vector arithmetic every body module shares, a leaf of its own (ENGINE-DESIGN 3.2: weapons.js and
// joints.js import only this from pose.js). Each function returns a new array, as the source's does; the arithmetic is the source's, in its order.
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class V3
    {
        public static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };

        public static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };

        public static double[] Scale(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };

        public static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

        public static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        /// <summary>A square root, not hypot (the source's choice: the same length for these sizes, many times cheaper).</summary>
        public static double Length(double[] a) => JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);

        /// <summary>`a / (length || 1)`: a zero or NaN length divides by 1.</summary>
        public static double[] Normalize(double[] a)
        {
            double length = Js.Or(JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]), 1);
            return new[] { a[0] / length, a[1] / length, a[2] / length };
        }

        public static double[] Lerp(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
    }
}
