using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Js.NumberToString's fast path (ShortestDouble: limbs, no BigInteger) writes exactly the text of the BigInteger search it replaced. The reference
    /// below is that search, line for line (Js.ShortestDigits and RoundTripCandidate as they were), on ParseNumber.
    /// </summary>
    public class JsNumberToStringTests
    {
        private static string Reference(double x)
        {
            if (double.IsNaN(x)) return "NaN";
            if (double.IsInfinity(x)) return x > 0 ? "Infinity" : "-Infinity";
            if (x == 0) return "0";
            string sign = x < 0 ? "-" : "";
            double abs = Math.Abs(x);
            if (abs < 9007199254740992.0 && Math.Floor(abs) == abs) return sign + ((long)abs).ToString(CultureInfo.InvariantCulture);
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

        private static void ShortestDigits(double abs, out string digits, out int point)
        {
            long bits = BitConverter.DoubleToInt64Bits(abs);
            int exponent2 = (int)((bits >> 52) & 0x7ff);
            BigInteger mantissa = bits & 0xfffffffffffffL;
            if (exponent2 == 0) exponent2 = 1; else mantissa |= 1L << 52;
            exponent2 -= 1075;
            string all;
            int exponent10;
            if (exponent2 >= 0) { all = (mantissa << exponent2).ToString(CultureInfo.InvariantCulture); exponent10 = 0; }
            else { all = (mantissa * BigInteger.Pow(5, -exponent2)).ToString(CultureInfo.InvariantCulture); exponent10 = exponent2; }
            int exactPoint = all.Length + exponent10;
            point = exactPoint;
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
            bool downOk = Js.ParseNumber(down + "e" + (point - p).ToString(CultureInfo.InvariantCulture)) == abs;
            if (exactDown) return downOk ? down : null;
            bool upOk = Js.ParseNumber(up + "e" + (upPoint - p).ToString(CultureInfo.InvariantCulture)) == abs;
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

        private static ulong _s = 0x9E3779B97F4A7C15UL;
        private static ulong Next() { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return _s; }
        private static double Unit() => (Next() >> 11) / 9007199254740992.0;

        private static void Check(double x, List<string> bad)
        {
            string want = Reference(x), got = Js.NumberToString(x);
            if (want != got && bad.Count < 20) bad.Add(BitConverter.DoubleToInt64Bits(x).ToString("x16") + ": want " + want + " got " + got);
        }

        [Test]
        public void ThePinnedTexts()
        {
            Assert.That(Js.NumberToString(0.1), Is.EqualTo("0.1"));
            Assert.That(Js.NumberToString(0.1 + 0.2), Is.EqualTo("0.30000000000000004"));
            Assert.That(Js.NumberToString(-1.5), Is.EqualTo("-1.5"));
            Assert.That(Js.NumberToString(1e-7), Is.EqualTo("1e-7"));
            Assert.That(Js.NumberToString(0.000001), Is.EqualTo("0.000001"));
            Assert.That(Js.NumberToString(123456.789), Is.EqualTo("123456.789"));
            Assert.That(Js.NumberToString(5e-324), Is.EqualTo("5e-324"));
            Assert.That(Js.NumberToString(1.7976931348623157e308), Is.EqualTo("1.7976931348623157e+308"));
            Assert.That(Js.NumberToString(9007199254740993.0), Is.EqualTo("9007199254740992"));
            Assert.That(Js.NumberToString(4503599627370495.5), Is.EqualTo("4503599627370495.5"));
        }

        [Test]
        public void TheFastPathWritesTheTextsOfTheBigIntegerSearch()
        {
            var bad = new List<string>();
            int count = 0;
            // the magnitudes the sim writes: positions, angles, fears, times (about 1e-9 to 1e7), random in a binade and random in the line
            for (int i = 0; i < 300000; i++) { Check((Unit() - 0.5) * Math.Pow(10, Math.Floor(Unit() * 17) - 9), bad); count++; }
            for (int i = 0; i < 100000; i++) { Check(BitConverter.Int64BitsToDouble((long)(Next() & 0x7fffffffffffffffUL)), bad); count++; }
            // short decimals and their small arithmetic (the nearest doubles of 1-5 digit decimals, sums, products)
            for (int i = 0; i < 200000; i++)
            {
                double a = (long)(Next() % 100000) / Math.Pow(10, (int)(Next() % 6)), b = (long)(Next() % 1000) / 100.0;
                Check(a, bad); Check(a + b, bad); Check(a * b, bad); Check(a / 3, bad); Check(Math.Sqrt(a), bad); count += 5;
            }
            // dyadics (exactly short) and the powers of two with their neighbours (the lowest double of a binade has the narrower gap below)
            for (int e = -1074; e <= 1023; e++)
            {
                double p = Math.Pow(2, e);
                Check(p, bad); Check(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(p) + 1), bad); Check(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(p) - 1), bad); count += 3;
            }
            for (int i = 0; i < 20000; i++) { Check((Next() >> 40) / (double)(1 << (int)(Next() % 30)), bad); Check(1.0 / (1 + Next() % 100000), bad); count += 2; }
            Assert.That(bad, Is.Empty, count + " numbers checked");
        }
    }
}
