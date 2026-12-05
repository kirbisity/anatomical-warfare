using System;
using System.Globalization;
using System.Numerics;

namespace Hacs.Menu
{
    /// <summary>
    /// JS Number() for a JSON number literal. A copy of Hacs.Sim.Foundation.Js.ParseNumber (the menu core cannot reference the simulation
    /// assembly, and the two assemblies stay independent); keep the two the same.
    /// </summary>
    public static class JsNumber
    {
        /// <summary>
        /// Number("...") for a decimal literal (<c>-?digits[.digits][e[+-]digits]</c>, or Infinity, -Infinity, NaN): the nearest
        /// double, ties to even, -0 kept. double.Parse is not used because Unity's Mono rounds some literals one ulp off and
        /// reads "-0" as 0 (found by the golden tests). Up to 15 digits and a power of ten up to 22 is one exact multiply or divide;
        /// anything else is exact big-integer division.
        /// </summary>
        public static double Parse(string text)
        {
            bool negative = text.StartsWith("-", StringComparison.Ordinal);
            string body = negative ? text.Substring(1) : text;
            if (body == "Infinity") return negative ? double.NegativeInfinity : double.PositiveInfinity;
            if (body == "NaN") return double.NaN;
            int i = 0;
            var digits = new System.Text.StringBuilder();
            int exponent = 0;
            while (i < body.Length && body[i] >= '0' && body[i] <= '9') digits.Append(body[i++]);
            int whole = digits.Length;
            if (i < body.Length && body[i] == '.')
            {
                i++;
                while (i < body.Length && body[i] >= '0' && body[i] <= '9') digits.Append(body[i++]);
                exponent = whole - digits.Length;
            }
            if (whole == 0) throw new FormatException("not a number: " + text);
            if (i < body.Length && (body[i] == 'e' || body[i] == 'E'))
            {
                i++;
                bool negativeExponent = i < body.Length && body[i] == '-';
                if (i < body.Length && (body[i] == '-' || body[i] == '+')) i++;
                int start = i;
                int written = 0;
                while (i < body.Length && body[i] >= '0' && body[i] <= '9') written = Math.Min(written * 10 + (body[i++] - '0'), 100000);
                if (i == start) throw new FormatException("not a number: " + text);
                exponent += negativeExponent ? -written : written;
            }
            if (i != body.Length) throw new FormatException("not a number: " + text);

            string significant = digits.ToString().TrimStart('0');
            double sign = negative ? -1.0 : 1.0;
            if (significant.Length == 0) return negative ? -0.0 : 0.0;
            int trimmed = significant.Length;
            significant = significant.TrimEnd('0');
            exponent += trimmed - significant.Length;
            if (significant.Length + exponent > 310) return negative ? double.NegativeInfinity : double.PositiveInfinity;
            if (significant.Length + exponent < -330) return negative ? -0.0 : 0.0;

            if (significant.Length <= 15 && exponent >= -22 && exponent <= 22)
            {
                double value = long.Parse(significant, CultureInfo.InvariantCulture);
                double power = 1;
                for (int k = 0; k < Math.Abs(exponent); k++) power *= 10;
                return sign * (exponent < 0 ? value / power : value * power);
            }

            BigInteger mantissa = BigInteger.Parse(significant, CultureInfo.InvariantCulture);
            BigInteger quotient;
            bool sticky = false;
            int exponent2 = 0;
            if (exponent >= 0) quotient = mantissa * BigInteger.Pow(10, exponent);
            else
            {
                BigInteger divisor = BigInteger.Pow(10, -exponent);
                int shift = 64 - (BitLength(mantissa) - BitLength(divisor));
                if (shift >= 0) mantissa <<= shift; else divisor <<= -shift;
                quotient = BigInteger.DivRem(mantissa, divisor, out BigInteger remainder);
                sticky = !remainder.IsZero;
                exponent2 = -shift;
            }
            int bitLength = BitLength(quotient);
            if (bitLength < 64) { quotient <<= 64 - bitLength; exponent2 -= 64 - bitLength; bitLength = 64; }
            int top = bitLength - 1 + exponent2;
            int keep = top >= -1022 ? 53 : 53 - (-1022 - top);
            int drop = bitLength - keep;
            BigInteger kept = quotient >> drop;
            BigInteger rest = quotient - (kept << drop);
            BigInteger half = BigInteger.One << (drop - 1);
            if (rest > half || (rest == half && (sticky || !kept.IsEven))) kept += 1;
            long bits = top >= -1022 ? ((long)(top + 1023) << 52) + (long)kept - (1L << 52) : (long)kept;
            if (bits >= 0x7ff0000000000000L) return negative ? double.NegativeInfinity : double.PositiveInfinity;
            double result = BitConverter.Int64BitsToDouble(bits);
            return negative ? -result : result;
        }

        private static int BitLength(BigInteger n)
        {
            byte[] bytes = n.ToByteArray();
            int length = bytes.Length;
            while (length > 1 && bytes[length - 1] == 0) length--;
            int bits = (length - 1) * 8;
            for (int top = bytes[length - 1]; top > 0; top >>= 1) bits++;
            return bits;
        }
    }
}
