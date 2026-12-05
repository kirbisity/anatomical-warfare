using System;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// The transcendentals the source uses (every Math.* in src/ outside the presentation), behind one door so the runtime's maths
    /// can be replaced in one place (V8 and .NET differ in the last ulp of sin, cos, exp, log, pow, atan2...). Hacs.Sim code calls
    /// these, never System.Math's (a source-scan test enforces it). For now each is System.Math's, except Hypot.
    /// </summary>
    public static class JsMath
    {
        public static double Sin(double x) => Math.Sin(x);
        public static double Cos(double x) => Math.Cos(x);
        public static double Tan(double x) => Math.Tan(x);
        public static double Atan(double x) => Math.Atan(x);
        public static double Atan2(double y, double x) => Math.Atan2(y, x);
        public static double Asin(double x) => Math.Asin(x);
        public static double Acos(double x) => Math.Acos(x);
        public static double Tanh(double x) => Math.Tanh(x);
        public static double Exp(double x) => Math.Exp(x);
        public static double Log(double x) => Math.Log(x);

        /// <summary>Math.log2: exact for the powers of two (as V8's), else Log(x) / Log(2) (netstandard2.1 has no Math.Log2; may differ from V8 in the last ulp).</summary>
        public static double Log2(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            if (x > 0 && !double.IsInfinity(x) && (bits & 0xfffffffffffffL) == 0 && (bits >> 52) > 0) return (int)(bits >> 52) - 1023;
            return Math.Log(x) / Math.Log(2);
        }

        public static double Log10(double x) => Math.Log10(x);
        /// <summary>
        /// Math.pow / `**` (ECMA-262 Number::exponentiate). System.Math.Pow is C99's, which differs in two special cases: a NaN exponent gives NaN (C99: 1 ** NaN is 1)
        /// and a base of +-1 with an infinite exponent gives NaN (C99: 1). A zero exponent gives 1 even for a NaN base. The rest (zero and infinite bases, odd, even
        /// and fractional exponents) agree and are System.Math's; so is the finite path (the last ulp of fdlibm's pow is the transcendentals' known gap).
        /// </summary>
        public static double Pow(double x, double y)
        {
            if (double.IsNaN(y)) return double.NaN;
            if (y == 0) return 1;
            if ((x == 1 || x == -1) && double.IsInfinity(y)) return double.NaN;
            return Math.Pow(x, y);
        }
        public static double Sqrt(double x) => Math.Sqrt(x);

        /// <summary>
        /// Math.fround: the nearest single-precision value (ties to even), as a Float32Array's store rounds what is written into it. The
        /// one narrowing in Hacs.Sim: a float[] ([F32] field) is written only through this (the source scan exempts this line alone).
        /// </summary>
        public static float Fround(double x) => (float)x;
        public static double Cbrt(double x) => Math.Cbrt(x);

        /// <summary>Math.hypot(a, b) as V8 computes it (builtins/math.tq MathHypot), not Sqrt(a*a + b*b).</summary>
        public static double Hypot(double a, double b) => Hypot(a, b, 0, 0, 2);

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
