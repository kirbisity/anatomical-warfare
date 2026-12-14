using System;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// The transcendentals the source uses (every Math.* in src/ outside the presentation), behind one door: Hacs.Sim code calls these, never
    /// System.Math's (a source-scan test enforces it). Each is V8's, bit for bit (PARITY D26, slice M1): sin to pow are V8Ieee754's (V8 12.4's
    /// fdlibm, as Node 22 computes them), Hypot is V8's builtin's algorithm, Sqrt is IEEE's (correctly rounded on every runtime), Fround a float
    /// store. Proved against Node by Tests/Golden/v8ieee.json (unity/Tools~/golden/v8ieee.mjs).
    /// </summary>
    public static class JsMath
    {
        public static double Sin(double x) => V8Ieee754.Sin(x);
        public static double Cos(double x) => V8Ieee754.Cos(x);
        public static double Tan(double x) => V8Ieee754.Tan(x);
        public static double Atan(double x) => V8Ieee754.Atan(x);
        public static double Atan2(double y, double x) => V8Ieee754.Atan2(y, x);
        public static double Asin(double x) => V8Ieee754.Asin(x);
        public static double Acos(double x) => V8Ieee754.Acos(x);
        public static double Tanh(double x) => V8Ieee754.Tanh(x);
        public static double Exp(double x) => V8Ieee754.Exp(x);
        public static double Log(double x) => V8Ieee754.Log(x);
        public static double Log2(double x) => V8Ieee754.Log2(x);
        public static double Log10(double x) => V8Ieee754.Log10(x);

        /// <summary>
        /// Math.pow / `**` (ECMA-262 Number::exponentiate): fdlibm's e_pow.c, which V8 12.4 computes for both (TurboFan's `x ** 2` as x * x and its
        /// constant folding give the same bits). Its special cases are ECMAScript's, not C99's: a NaN exponent gives NaN, (+-1) ** +-Infinity is NaN,
        /// and a zero exponent gives 1 even for a NaN base.
        /// </summary>
        // (y is 2: V8's pow answers x * x there, after the NaN tests that x * x answers the same; the many squares are not worth the full routine's setup)
        public static double Pow(double x, double y) => y == 2 ? x * x : V8Ieee754.Pow(x, y);
        public static double Sqrt(double x) => Math.Sqrt(x);

        /// <summary>
        /// Math.fround: the nearest single-precision value (ties to even), as a Float32Array's store rounds what is written into it. The
        /// one narrowing in Hacs.Sim: a float[] ([F32] field) is written only through this (the source scan exempts this line alone).
        /// </summary>
        public static float Fround(double x) => (float)x;
        public static double Cbrt(double x) => V8Ieee754.Cbrt(x);

        /// <summary>Math.hypot(a, b) as V8 computes it (builtins/math.tq MathHypot), not Sqrt(a*a + b*b).</summary>
        public static double Hypot(double a, double b)
        {
            // Hypot(a, b, 0, 0, 2) written out: its loop's first step leaves sum = n0 * n0 and compensation +0 (n0 * n0 - 0 = n0 * n0, 0 + s = s,
            // (s - 0) - s = +0), and the second step's compensation is not read. Equal-bit results; the tests below the loop's special cases are unchanged.
            double x0 = Math.Abs(a), x1 = Math.Abs(b);
            double max = x0 > x1 ? x0 : x1;
            // (Both finite and not NaN, which is where x0 + x1 is below infinity, and not both zero: the general case, the two tests below not made.)
            if (x0 + x1 < double.PositiveInfinity && max > 0)
            {
                double f0 = x0 / max, f1 = x1 / max;
                return Math.Sqrt(f0 * f0 + f1 * f1) * max;
            }
            if (x0 == double.PositiveInfinity || x1 == double.PositiveInfinity) return double.PositiveInfinity;
            if (x0 != x0 || x1 != x1) return double.NaN;
            if (max == 0) return 0;
            double n0 = x0 / max, n1 = x1 / max;
            double sum = n0 * n0 + n1 * n1;
            return Math.Sqrt(sum) * max;
        }

        /// <summary>Math.hypot(a, b, c).</summary>
        public static double Hypot(double a, double b, double c) => Hypot(a, b, c, 0, 3);

        /// <summary>Math.hypot(a, b, c, d) (physics.js:2061 quatFromTo's `Math.hypot(...q)`).</summary>
        public static double Hypot(double a, double b, double c, double d) => Hypot(a, b, c, d, 4);

        // V8's algorithm: any infinity gives +Infinity (even beside a NaN), else any NaN gives NaN, else all zeros give +0; otherwise
        // the absolute values are divided by the largest (no overflow or underflow), squared and summed with Kahan compensation,
        // and the root is scaled back: Sqrt(sum) * max. The first `count` of a, b, c, d are the arguments.
        private static double Hypot(double a, double b, double c, double d, int count)
        {
            double x0 = Math.Abs(a), x1 = Math.Abs(b), x2 = count >= 3 ? Math.Abs(c) : 0, x3 = count == 4 ? Math.Abs(d) : 0;
            if (double.IsInfinity(x0) || double.IsInfinity(x1) || double.IsInfinity(x2) || double.IsInfinity(x3)) return double.PositiveInfinity;
            if (double.IsNaN(x0) || double.IsNaN(x1) || double.IsNaN(x2) || double.IsNaN(x3)) return double.NaN;
            double max = x0 > x1 ? x0 : x1;
            if (x2 > max) max = x2;
            if (x3 > max) max = x3;
            if (max == 0) return 0;
            double sum = 0, compensation = 0;
            for (int i = 0; i < count; i++)
            {
                double n = (i == 0 ? x0 : i == 1 ? x1 : i == 2 ? x2 : x3) / max;
                double summand = n * n - compensation;
                double preliminary = sum + summand;
                compensation = (preliminary - sum) - summand;
                sum = preliminary;
            }
            return Math.Sqrt(sum) * max;
        }
    }
}
