using System;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// <c>Math.sin</c> rounded correctly (the nearest double to the true sine, unless the sine lies within 1e-30 of a rounding boundary), as the page's Chrome
    /// gives it (glibc's; the golden tools install the same, unity/Tools~/threelite.mjs installPageMath), by double-double arithmetic: the argument is brought to
    /// within a quarter turn with pi/2 in four doubles, and the Taylor series is summed in double-double. .NET's <c>Math.Sin</c> is within an ulp, not always
    /// the nearest. It matters in one place of the planting: trees.js envTreeCrown hashes a tree's position with <c>sin(...) * 43758.5453</c>, which carries
    /// an ulp of the sine into the ninth digit of the crown, the boughs and the cards. Every sin and cos of the planting therefore goes through this class
    /// (the tests check it against the page's values); <c>JsMath</c> still serves Pow and Hypot.
    /// </summary>
    public static class RoundedSin
    {
        private struct DD
        {
            public double Hi, Lo;
            public DD(double hi, double lo) { Hi = hi; Lo = lo; }
        }

        private static DD TwoSum(double a, double b)
        {
            double s = a + b;
            double bb = s - a;
            return new DD(s, (a - (s - bb)) + (b - bb));
        }

        private static DD QuickTwoSum(double a, double b)
        {
            double s = a + b;
            return new DD(s, b - (s - a));
        }

        private static DD TwoProd(double a, double b)
        {
            double p = a * b;
            double t = 134217729.0 * a;
            double ahi = t - (t - a), alo = a - ahi;
            t = 134217729.0 * b;
            double bhi = t - (t - b), blo = b - bhi;
            return new DD(p, ((ahi * bhi - p) + ahi * blo + alo * bhi) + alo * blo);
        }

        private static DD Add(DD a, DD b)
        {
            DD s = TwoSum(a.Hi, b.Hi);
            DD t = TwoSum(a.Lo, b.Lo);
            s.Lo += t.Hi;
            s = QuickTwoSum(s.Hi, s.Lo);
            s.Lo += t.Lo;
            return QuickTwoSum(s.Hi, s.Lo);
        }

        private static DD Neg(DD a) => new DD(-a.Hi, -a.Lo);

        private static DD Mul(DD a, DD b)
        {
            DD p = TwoProd(a.Hi, b.Hi);
            p.Lo += a.Hi * b.Lo + a.Lo * b.Hi;
            return QuickTwoSum(p.Hi, p.Lo);
        }

        private static DD DivSmall(DD a, double b)
        {
            double q1 = a.Hi / b;
            DD r = Add(a, Neg(TwoProd(q1, b)));
            double q2 = r.Hi / b;
            r = Add(r, Neg(TwoProd(q2, b)));
            double q3 = r.Hi / b;
            return Add(QuickTwoSum(q1, q2), new DD(q3, 0));
        }

        // pi / 2 in four doubles (the quad-double library's pi, halved).
        private static readonly double[] HalfPi = { 1.570796326794896558, 6.123233995736766036e-17, -1.497384904859169833e-33, 5.562271104316826408e-50 };

        // 1 / n! for n up to 30.
        private static readonly DD[] InverseFactorial = MakeInverseFactorials();

        private static DD[] MakeInverseFactorials()
        {
            var table = new DD[31];
            table[0] = new DD(1, 0);
            for (int n = 1; n < table.Length; n++) table[n] = DivSmall(table[n - 1], n);
            return table;
        }

        /// <summary><c>Math.sin(x)</c> with correct rounding.</summary>
        public static double Sin(double x) => Eval(x, 0);

        /// <summary><c>Math.cos(x)</c> with correct rounding (the sine a quarter turn on).</summary>
        public static double Cos(double x) => Eval(x, 1);

        private static double Eval(double x, int shift)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return double.NaN;
            if (Math.Abs(x) < 1e-9 || Math.Abs(x) > 1e9) return shift == 0 ? Math.Sin(x) : Math.Cos(x);
            double k = Math.Round(x / HalfPi[0]);
            DD r = new DD(x, 0);
            for (int i = 0; i < HalfPi.Length; i++) r = Add(r, Neg(TwoProd(k, HalfPi[i])));
            DD square = Mul(r, r);
            // sin r = r - r^3/3! + ..., cos r = 1 - r^2/2! + ...: Horner in r^2.
            int quadrant = (int)((((long)k + shift) % 4 + 4) % 4);
            DD sum;
            if (quadrant == 0 || quadrant == 2)
            {
                sum = InverseFactorial[29];
                for (int n = 27; n >= 1; n -= 2) sum = Add(InverseFactorial[n], Neg(Mul(sum, square)));
                sum = Mul(sum, r);
            }
            else
            {
                sum = InverseFactorial[28];
                for (int n = 26; n >= 0; n -= 2) sum = Add(InverseFactorial[n], Neg(Mul(sum, square)));
            }
            double result = sum.Hi + sum.Lo;
            return quadrant >= 2 ? -result : result;
        }
    }
}
