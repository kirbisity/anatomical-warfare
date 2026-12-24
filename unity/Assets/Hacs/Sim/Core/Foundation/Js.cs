using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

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

        /// <summary>
        /// Number("...") for a decimal literal (<c>-?digits[.digits][e[+-]digits]</c>, or Infinity, -Infinity, NaN): the nearest
        /// double, ties to even, -0 kept. double.Parse is not used because Unity's Mono rounds some literals one ulp off and
        /// reads "-0" as 0 (found by the golden tests). Up to 15 digits and a power of ten up to 22 is one exact multiply or divide;
        /// anything else is exact big-integer division.
        /// </summary>
        public static double ParseNumber(string text)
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

        /// <summary>
        /// Number::toString for a finite double of 1e21 or more, always in exponent form ("1.2345e+25"): the shortest digit string that
        /// reads back as the same double (ParseNumber), taken as the exact integer value rounded to 1, 2, ... 17 digits.
        /// </summary>
        private static string LargeToString(double abs)
        {
            long bits = BitConverter.DoubleToInt64Bits(abs);
            BigInteger exact = (new BigInteger(bits & 0xfffffffffffffL) | (1L << 52)) << (int)((bits >> 52) - 1075);
            string all = exact.ToString(CultureInfo.InvariantCulture);
            for (int p = 1; p <= 17; p++)
            {
                string digits = all.Substring(0, p);
                int exponent = all.Length - 1;
                if (all.Length > p && all[p] >= '5')
                {
                    digits = (BigInteger.Parse(digits, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture);
                    if (digits.Length > p) { digits = digits.Substring(0, p); exponent++; }
                }
                string text = digits.Substring(0, 1) + (p > 1 ? "." + digits.Substring(1) : "") + "e+" + exponent;
                if (ParseNumber(text) == abs) return text; // (the shortest has no trailing zero: one digit fewer would have read back)
            }
            throw new InvalidOperationException("no shortest form for " + abs);
        }

        /// <summary>
        /// Number::toString(x) / String(x), as JSON.stringify writes a number: the shortest digit string that reads back as the same
        /// double (ParseNumber), the closer of the two such strings of that length when both read back (ties to an even last digit,
        /// as V8), laid out as ECMA-262 Number::toString does ("1e+21", "1.5e-7", "0.000001", "123"). "NaN", "Infinity",
        /// "-Infinity"; -0 is "0". Found from the double's exact decimal value, so it is the same on every runtime.
        /// </summary>
        public static string NumberToString(double x)
        {
            if (double.IsNaN(x)) return "NaN";
            if (double.IsInfinity(x)) return x > 0 ? "Infinity" : "-Infinity";
            if (x == 0) return "0";
            string sign = x < 0 ? "-" : "";
            double abs = Math.Abs(x);
            if (abs < 9007199254740992.0 && Math.Floor(abs) == abs) return sign + ((long)abs).ToString(CultureInfo.InvariantCulture);
            // (the fast path is ShortestDouble: the same digits without BigInteger, for the magnitudes below 2^53; the rest, below, is the reference and the fallback)
            Span<char> fast = stackalloc char[24];
            if (ShortestDouble.TryDigits(abs, fast, out int fastCount, out int fastPoint)) return sign + Layout(fast.Slice(0, fastCount), fastPoint);
            ShortestDigits(abs, out string digits, out int point);
            int k = digits.Length;
            int n = point;
            string text;
            if (k <= n && n <= 21) text = digits + new string('0', n - k);
            else if (0 < n && n <= 21) text = digits.Substring(0, n) + "." + digits.Substring(n);
            else if (-6 < n && n <= 0) text = "0." + new string('0', -n) + digits;
            else
            {
                int e = n - 1;
                text = digits.Substring(0, 1) + (k > 1 ? "." + digits.Substring(1) : "") + "e" + (e < 0 ? "-" : "+") + Math.Abs(e).ToString(CultureInfo.InvariantCulture);
            }
            return sign + text;
        }

        /// <summary>NumberToString's layout of the digits of 0.digits x 10^n (Number::toString steps 6-10), the same as the code in NumberToString, in one allocation.</summary>
        private static string Layout(ReadOnlySpan<char> digits, int n)
        {
            int k = digits.Length;
            Span<char> o = stackalloc char[64];
            int at = 0;
            if (k <= n && n <= 21)
            {
                digits.CopyTo(o); at = k;
                for (int i = k; i < n; i++) o[at++] = '0';
            }
            else if (0 < n && n <= 21)
            {
                digits.Slice(0, n).CopyTo(o); at = n;
                o[at++] = '.';
                digits.Slice(n).CopyTo(o.Slice(at)); at += k - n;
            }
            else if (-6 < n && n <= 0)
            {
                o[at++] = '0'; o[at++] = '.';
                for (int i = 0; i < -n; i++) o[at++] = '0';
                digits.CopyTo(o.Slice(at)); at += k;
            }
            else
            {
                int e = n - 1;
                o[at++] = digits[0];
                if (k > 1) { o[at++] = '.'; digits.Slice(1).CopyTo(o.Slice(at)); at += k - 1; }
                o[at++] = 'e'; o[at++] = e < 0 ? '-' : '+';
                int magnitude = e < 0 ? -e : e;
                int width = magnitude >= 100 ? 3 : magnitude >= 10 ? 2 : 1;
                for (int i = width - 1; i >= 0; i--) { o[at + i] = (char)('0' + magnitude % 10); magnitude /= 10; }
                at += width;
            }
            return new string(o.Slice(0, at));
        }

        /// <summary>The shortest round-trip digits of a positive finite double (no trailing zero), and the place of the decimal point: value = 0.digits x 10^point.</summary>
        private static void ShortestDigits(double abs, out string digits, out int point)
        {
            long bits = BitConverter.DoubleToInt64Bits(abs);
            int exponent2 = (int)((bits >> 52) & 0x7ff);
            BigInteger mantissa = bits & 0xfffffffffffffL;
            if (exponent2 == 0) exponent2 = 1; else mantissa |= 1L << 52;
            exponent2 -= 1075;
            // The exact value as all its decimal digits S x 10^e10.
            string all;
            int exponent10;
            if (exponent2 >= 0) { all = (mantissa << exponent2).ToString(CultureInfo.InvariantCulture); exponent10 = 0; }
            else { all = (mantissa * BigInteger.Pow(5, -exponent2)).ToString(CultureInfo.InvariantCulture); exponent10 = exponent2; }
            int exactPoint = all.Length + exponent10;
            point = exactPoint;
            // Reading back is monotonic in the length (a p-digit string that reads back makes a (p+1)-digit one), so search it.
            int low = 1, high = 17;
            string best = null;
            while (low <= high)
            {
                int p = (low + high) / 2;
                string found = RoundTripCandidate(all, p, exactPoint, abs, out int foundPoint);
                if (found != null) { best = found; point = foundPoint; high = p - 1; }
                else low = p + 1;
            }
            if (best == null) throw new InvalidOperationException("no shortest form for a double");
            digits = best.TrimEnd('0');
        }

        /// <summary>Of the two p-digit decimals around the exact value (`all` its digits, 0.all x 10^point), the one that reads back as `abs` (the closer if both, ties even), or null.</summary>
        private static string RoundTripCandidate(string all, int p, int point, double abs, out int candidatePoint)
        {
            candidatePoint = point;
            if (all.Length <= p) return all;
            string down = all.Substring(0, p);
            string rest = all.Substring(p);
            bool exactDown = rest.TrimEnd('0').Length == 0;
            string up = (BigInteger.Parse(down, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture);
            int upPoint = point;
            if (up.Length > p) { up = up.Substring(0, p); upPoint = point + 1; }
            bool downOk = ParseNumber(down + "e" + (point - p).ToString(CultureInfo.InvariantCulture)) == abs;
            if (exactDown) return downOk ? down : null;
            bool upOk = ParseNumber(up + "e" + (upPoint - p).ToString(CultureInfo.InvariantCulture)) == abs;
            if (downOk && upOk)
            {
                int compare = string.CompareOrdinal(rest, "5".PadRight(rest.Length, '0'));
                bool takeUp = compare > 0 || (compare == 0 && (down[p - 1] - '0') % 2 == 1);
                if (takeUp) { candidatePoint = upPoint; return up; }
                return down;
            }
            if (upOk) { candidatePoint = upPoint; return up; }
            return downOk ? down : null;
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

        /// <summary>
        /// JS `Number(text)` for a StrDecimalLiteral only: an optional sign, then digits with an optional `.` and digits, or `.` and digits, then an optional
        /// exponent (`e` or `E`, optional sign, digits); anything else is NaN. NOT the whole of `Number()`: whitespace, "", hex, "Infinity" are NaN here
        /// (the source's callers pass strings of [-\d.e] only). ".5" and "5." are read (ParseNumber refuses them: they are normalised first); "-0" is -0.
        /// </summary>
        public static double ToNumber(string text)
        {
            int i = 0;
            string sign = "";
            if (i < text.Length && (text[i] == '-' || text[i] == '+')) sign = text[i++] == '-' ? "-" : "";
            int wholeStart = i;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
            string whole = text.Substring(wholeStart, i - wholeStart);
            string fraction = "";
            bool point = i < text.Length && text[i] == '.';
            if (point)
            {
                int fractionStart = ++i;
                while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
                fraction = text.Substring(fractionStart, i - fractionStart);
            }
            if (whole.Length == 0 && fraction.Length == 0) return double.NaN;
            string exponent = "";
            if (i < text.Length && (text[i] == 'e' || text[i] == 'E'))
            {
                int exponentStart = ++i;
                if (i < text.Length && (text[i] == '-' || text[i] == '+')) i++;
                int digitsStart = i;
                while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
                if (i == digitsStart) return double.NaN;
                exponent = "e" + text.Substring(exponentStart, i - exponentStart);
            }
            if (i != text.Length) return double.NaN;
            return ParseNumber(sign + (whole.Length == 0 ? "0" : whole) + (fraction.Length == 0 ? "" : "." + fraction) + exponent);
        }

        /// <summary>Math.max(a, b): NaN if either is NaN; max(-0, 0) is 0.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Max(double a, double b)
        {
            if (a > b) return a; // (neither NaN, not equal: the answers below; small enough to inline, which Mono does only when told)
            if (b > a) return b;
            return MaxOfTies(a, b);
        }

        private static double MaxOfTies(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            if (a == b) return double.IsNegative(a) ? b : a;
            return a > b ? a : b;
        }

        /// <summary>Math.min(a, b): NaN if either is NaN; min(-0, 0) is -0.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Min(double a, double b)
        {
            if (a < b) return a; // (as Max)
            if (b < a) return b;
            return MinOfTies(a, b);
        }

        private static double MinOfTies(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            if (a == b) return double.IsNegative(a) ? a : b;
            return a < b ? a : b;
        }

        /// <summary>
        /// `a === b` on strings (the same characters), for the short names the hot loops compare (a corner, a state, an event's kind). string.Equals
        /// reaches SpanHelpers.SequenceEqual for two equal-length strings that are not the same object, a call Mono does not make cheap; this
        /// compares the characters in place.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool SameText(string a, string b)
        {
            if ((object)a == (object)b) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Math.sign: NaN for NaN, the zero itself (-0 stays -0) for zero, else -1 or 1 (System.Math.Sign throws on NaN and returns an int).</summary>
        public static double Sign(double x) => double.IsNaN(x) || x == 0 ? x : x > 0 ? 1 : -1;

        /// <summary><c>x >>> 0</c> on a number: truncate, wrap modulo 2^32 (negatives too); NaN and the infinities are 0.</summary>
        public static uint ToUint32(double x)
        {
            // (the in-range case is a truncating convert and a wrap: the % below is fmod, a runtime call on Mono; -1 < x < 0 gives 0 as -0 % 2^32 does)
            if (x > -4294967296.0 && x < 4294967296.0) return unchecked((uint)(long)x);
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double m = Math.Truncate(x) % 4294967296.0;
            return (uint)(m < 0 ? m + 4294967296.0 : m);
        }

        /// <summary><c>x | 0</c> on a number: truncate, wrap modulo 2^32 into the signed range; NaN and the infinities are 0.</summary>
        public static int ToInt32(double x) => unchecked((int)ToUint32(x));

        /// <summary><c>x || fallback</c> on a number: 0, -0, NaN and absent (null) all fall through.</summary>
        public static double Or(double? x, double fallback) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value) ? x.Value : fallback;

        /// <summary><c>x || fallback</c> on a number that is there: Or(double?, double) without the Nullable (a call on Mono) for the many calls that pass a double.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Or(double x, double fallback) => x != 0 && x == x ? x : fallback;

        /// <summary><c>x || fallback</c> on a string: "" and absent (null) fall through.</summary>
        public static string Or(string x, string fallback) => string.IsNullOrEmpty(x) ? fallback : x;

        /// <summary><c>x ?? fallback</c> on a number: only absent (null) falls through; 0 and NaN stay.</summary>
        public static double Coalesce(double? x, double fallback) => x ?? fallback;

        /// <summary><c>x ?? fallback</c> on a reference: only absent (null) falls through; "" stays.</summary>
        public static T Coalesce<T>(T x, T fallback) where T : class => x ?? fallback;

        /// <summary>Array.prototype.sort with a comparator (stable since ES2019), in place: ties keep their order. List.Sort is not stable.</summary>
        public static void StableSort<T>(List<T> list, Comparison<T> compare) => StableSort(list, (a, b) => (double)compare(a, b));

        /// <summary>
        /// `list.sort((a, b) => a - b)` for numbers that are not NaN or infinite: the same bottom-up stable merge as <see cref="StableSort{T}(List{T}, Func{T, T, double})"/>
        /// (b goes before a only where b - a is negative), over two scratch arrays the caller keeps (grown here) instead of two fresh ones and a delegate a call.
        /// </summary>
        public static void StableSortAscending(List<double> list, ref double[] fromBuf, ref double[] toBuf)
        {
            int n = list.Count;
            if (fromBuf == null || fromBuf.Length < n)
            {
                fromBuf = new double[n * 2];
                toBuf = new double[n * 2];
            }
            double[] from = fromBuf;
            for (int i = 0; i < n; i++) from[i] = list[i];
            double[] sorted = SortedInPlace(from, toBuf, n);
            for (int i = 0; i < n; i++) list[i] = sorted[i];
        }

        /// <summary>
        /// <see cref="StableSortAscending(List{double}, ref double[], ref double[])"/> on the first <paramref name="n"/> numbers of <paramref name="from"/>
        /// (and <paramref name="to"/> as scratch, both at least that long): the array that holds them sorted, which is one of the two.
        /// </summary>
        public static double[] SortedInPlace(double[] from, double[] to, int n)
        {
            bool notANumber = false;
            for (int i = 0; i < n; i++) if (from[i] != from[i]) notANumber = true;
            if (n <= 24 && !notANumber)
            {
                // A few numbers, none NaN: a stable insertion sort (b - a < 0 is b < a for these, a strict weak order, so the stable result is the merge's, whatever the method).
                for (int i = 1; i < n; i++)
                {
                    double x = from[i];
                    int j = i - 1;
                    while (j >= 0 && x - from[j] < 0) { from[j + 1] = from[j]; j--; }
                    from[j + 1] = x;
                }
                return from;
            }
            if (!notANumber)
            {
                // Longer, none NaN: the data are often a few ascending runs (the grid's cells, each in index order): merge the runs, left into right, as the
                // bottom-up merge does (the same strict weak order, the same stable result), when there are not many.
                Span<int> bounds = stackalloc int[66];
                int runs = 1;
                bounds[0] = 0;
                for (int i = 1; i < n && runs <= 64; i++) if (from[i] - from[i - 1] < 0) bounds[runs++] = i;
                if (runs <= 64)
                {
                    bounds[runs] = n;
                    while (runs > 1)
                    {
                        int merged = 0;
                        for (int r = 0; r < runs; r += 2)
                        {
                            int start = bounds[r], mid = bounds[r + 1], end = r + 1 < runs ? bounds[r + 2] : mid;
                            int a = start, b = mid, k = start;
                            while (a < mid && b < end) to[k++] = from[b] - from[a] < 0 ? from[b++] : from[a++];
                            while (a < mid) to[k++] = from[a++];
                            while (b < end) to[k++] = from[b++];
                            bounds[merged++] = start;
                        }
                        bounds[merged] = n;
                        runs = merged;
                        double[] swapped = from;
                        from = to;
                        to = swapped;
                    }
                    return from;
                }
            }
            for (int width = 1; width < n; width *= 2)
            {
                for (int start = 0; start < n; start += 2 * width)
                {
                    int mid = start + width < n ? start + width : n, end = start + 2 * width < n ? start + 2 * width : n;
                    int a = start, b = mid, k = start;
                    while (a < mid && b < end) to[k++] = from[b] - from[a] < 0 ? from[b++] : from[a++];
                    while (a < mid) to[k++] = from[a++];
                    while (b < end) to[k++] = from[b++];
                }
                double[] swap = from;
                from = to;
                to = swap;
            }
            return from;
        }

        /// <summary>The same for ints (indices): `(a, b) => a - b`.</summary>
        public static void StableSortAscending(List<int> list, ref int[] fromBuf, ref int[] toBuf)
        {
            int n = list.Count;
            if (fromBuf == null || fromBuf.Length < n)
            {
                fromBuf = new int[n * 2];
                toBuf = new int[n * 2];
            }
            int[] from = fromBuf;
            int[] to = toBuf;
            for (int i = 0; i < n; i++) from[i] = list[i];
            for (int width = 1; width < n; width *= 2)
            {
                for (int start = 0; start < n; start += 2 * width)
                {
                    int mid = start + width < n ? start + width : n, end = start + 2 * width < n ? start + 2 * width : n;
                    int a = start, b = mid, k = start;
                    while (a < mid && b < end) to[k++] = from[b] - from[a] < 0 ? from[b++] : from[a++];
                    while (a < mid) to[k++] = from[a++];
                    while (b < end) to[k++] = from[b++];
                }
                int[] swap = from;
                from = to;
                to = swap;
            }
            for (int i = 0; i < n; i++) list[i] = from[i];
        }

        /// <summary>
        /// The same with a comparator that returns a number as JS comparators do (a - b): only a negative result puts b before a, so
        /// NaN (Infinity - Infinity) and 0 are ties, as V8 reads them. Merge sort: a comparator that is not a consistent order
        /// (not transitive, or not antisymmetric) may order differently from V8's TimSort.
        /// </summary>
        public static void StableSort<T>(List<T> list, Func<T, T, double> compare)
        {
            T[] from = null, to = null;
            StableSort(list, compare, ref from, ref to);
        }

        /// <summary>StableSort over two scratch arrays the caller keeps (grown here), for a sort made every step.</summary>
        public static void StableSort<T>(List<T> list, Func<T, T, double> compare, ref T[] fromBuf, ref T[] toBuf)
        {
            int n = list.Count;
            if (fromBuf == null || fromBuf.Length < n) { fromBuf = new T[n]; toBuf = new T[n]; }
            T[] from = fromBuf, to = toBuf;
            list.CopyTo(from);
            for (int width = 1; width < n; width *= 2)
            {
                for (int start = 0; start < n; start += 2 * width)
                {
                    int mid = Math.Min(start + width, n), end = Math.Min(start + 2 * width, n);
                    int a = start, b = mid, k = start;
                    while (a < mid && b < end) to[k++] = compare(from[b], from[a]) < 0 ? from[b++] : from[a++];
                    while (a < mid) to[k++] = from[a++];
                    while (b < end) to[k++] = from[b++];
                }
                var swap = from;
                from = to;
                to = swap;
            }
            for (int i = 0; i < n; i++) list[i] = from[i];
        }

        /// <summary>
        /// `Number(x.toFixed(digits))` of a finite number, no text made: toFixed's own whole number n (the double's exact value times 10^digits, a half up,
        /// here in 128 bits) and n / 10^digits, which is the nearest double to that decimal, as reading the text gives (both are whole numbers a double
        /// holds, and a division is rounded once). By the text where a number is past that: more than 6 digits, or n of 2^53 or more.
        /// </summary>
        public static double ToFixedNumber(double x, int digits)
        {
            ulong ten = digits == 4 ? 10000UL : digits == 3 ? 1000UL : digits == 2 ? 100UL : digits == 1 ? 10UL : digits == 0 ? 1UL : digits == 5 ? 100000UL : digits == 6 ? 1000000UL : 0UL;
            double abs = Math.Abs(x);
            if (ten == 0 || !(abs * ten < 4503599627370496.0)) return ParseNumber(ToFixed(x, digits));
            long bits = BitConverter.DoubleToInt64Bits(abs);
            int exponent = (int)((bits >> 52) & 0x7ff);
            ulong mantissa = (ulong)bits & 0xfffffffffffffUL;
            if (exponent == 0) exponent = 1; else mantissa |= 1UL << 52;
            int down = 1075 - exponent; // (the value is mantissa / 2^down; above 0, as the value is below 2^52)
            ulong n = 0;
            if (down < 80)
            {
                ulong high = (mantissa >> 32) * ten, low = (mantissa & 0xffffffffUL) * ten;
                ulong lo = (high << 32) + low, hi = (high >> 32) + (lo < low ? 1UL : 0UL);
                // (a half added, then the shift)
                if (down <= 64)
                {
                    ulong half = 1UL << (down - 1), sum = lo + half;
                    if (sum < lo) hi++;
                    n = down == 64 ? hi : (hi << (64 - down)) | (sum >> down);
                }
                else n = (hi + (1UL << (down - 65))) >> (down - 64);
            }
            double whole = n;
            return x < 0 ? -(whole / ten) : whole / ten;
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
            if (abs >= 1e21) return (x < 0 ? "-" : "") + LargeToString(abs);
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
