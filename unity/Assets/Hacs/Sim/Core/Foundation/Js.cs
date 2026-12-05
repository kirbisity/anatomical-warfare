using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// The JavaScript behaviours the simulation's results depend on, where .NET differs. Infinity and NaN need no helper:
    /// double.PositiveInfinity / NaN compare, add and multiply as JS numbers do (but NaN.Equals(NaN) is true here: use ==).
    /// </summary>
    public static class Js
    {
        /// <summary>Math.round: half toward +Infinity (not .NET's banker's rounding), -0 kept for -0.5 &lt;= x &lt; 0 and for -0.</summary>
        public static double Round(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return x;
            double floor = Math.Floor(x);
            double r = x - floor >= 0.5 ? floor + 1 : floor;
            return r == 0 && (x < 0 || (x == 0 && double.IsNegative(x))) ? -0.0 : r;
        }

        /// <summary>Array.prototype.sort with a comparator (stable since ES2019), in place: ties keep their order. List.Sort is not stable.</summary>
        public static void StableSort<T>(List<T> list, Comparison<T> compare)
        {
            var from = list.ToArray();
            var to = new T[from.Length];
            for (int width = 1; width < from.Length; width *= 2)
            {
                for (int start = 0; start < from.Length; start += 2 * width)
                {
                    int mid = Math.Min(start + width, from.Length), end = Math.Min(start + 2 * width, from.Length);
                    int a = start, b = mid, k = start;
                    while (a < mid && b < end) to[k++] = compare(from[b], from[a]) < 0 ? from[b++] : from[a++];
                    while (a < mid) to[k++] = from[a++];
                    while (b < end) to[k++] = from[b++];
                }
                var swap = from;
                from = to;
                to = swap;
            }
            for (int i = 0; i < from.Length; i++) list[i] = from[i];
        }

        /// <summary>
        /// Number.prototype.toFixed: the exact decimal value of the double rounded half up (so (1.005).toFixed(2) is "1.00",
        /// (2.5).toFixed(0) is "3", (-2.5).toFixed(0) is "-3"), "-0.00" for a small negative, "0" for -0; |x| &gt;= 1e21 is the
        /// number's own string, NaN and the infinities by name. digits is 0..100 as in JS.
        /// </summary>
        public static string ToFixed(double x, int digits)
        {
            if (digits < 0 || digits > 100) throw new ArgumentOutOfRangeException(nameof(digits));
            if (double.IsNaN(x)) return "NaN";
            if (double.IsInfinity(x)) return x > 0 ? "Infinity" : "-Infinity";
            double abs = Math.Abs(x);
            if (abs >= 1e21) return (x < 0 ? "-" : "") + abs.ToString("R", CultureInfo.InvariantCulture).Replace("E", "e");
            long bits = BitConverter.DoubleToInt64Bits(abs);
            int exponent = (int)((bits >> 52) & 0x7ff);
            BigInteger mantissa = bits & 0xfffffffffffffL;
            if (exponent == 0) exponent = 1; else mantissa |= 1L << 52;
            exponent -= 1075;
            BigInteger scaled = mantissa * BigInteger.Pow(10, digits);
            BigInteger n = exponent >= 0 ? scaled << exponent : (scaled + (BigInteger.One << (-exponent - 1))) >> -exponent;
            string text = n.ToString(CultureInfo.InvariantCulture);
            if (digits > 0)
            {
                text = text.PadLeft(digits + 1, '0');
                text = text.Substring(0, text.Length - digits) + "." + text.Substring(text.Length - digits);
            }
            return x < 0 ? "-" + text : text;
        }
    }
}
