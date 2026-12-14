using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The shortcuts made for Unity's Mono (u-perf-monojit) give the bits of the code they replaced: each is checked here against that code, copied
    /// below, on ordinary numbers and on the special ones (NaN, the infinities, the zeros, the edges of the ranges).
    /// </summary>
    public class MonoFastPathTests
    {
        private static ulong _s = 0x2545F4914F6CDD1DUL;
        private static ulong Next() { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return _s; }
        private static double Unit() => (Next() >> 11) / 9007199254740992.0;

        private static IEnumerable<double> Numbers()
        {
            double[] special =
            {
                0.0, -0.0, 1, -1, 0.5, -0.5, double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue, double.Epsilon, -double.Epsilon,
                4294967295.0, 4294967296.0, 4294967297.0, -4294967295.0, -4294967296.0, -4294967297.0, 4294967295.5, -4294967295.5, 2147483648.0, -2147483648.0, 1e20, -1e20,
                9007199254740992.0, 1e-300, 1e300,
            };
            foreach (double v in special) yield return v;
            for (int i = 0; i < 4000; i++) yield return (Unit() - 0.5) * Math.Pow(10, Math.Floor(Unit() * 24) - 6);
            for (int i = 0; i < 2000; i++) yield return Math.Floor((Unit() - 0.5) * 20);
            for (int i = 0; i < 1000; i++) yield return BitConverter.Int64BitsToDouble((long)Next());
        }

        private static long Bits(double x) => double.IsNaN(x) ? BitConverter.DoubleToInt64Bits(double.NaN) : BitConverter.DoubleToInt64Bits(x);

        [Test]
        public void MaxAndMinAreTheNaNAndZeroAwareOnes()
        {
            var list = new List<double>(Numbers());
            for (int i = 0; i < list.Count; i++)
            {
                double a = list[i], b = list[(i * 7 + 3) % list.Count];
                foreach (double[] pair in new[] { new[] { a, b }, new[] { a, a }, new[] { 0.0, -0.0 }, new[] { -0.0, 0.0 }, new[] { a, double.NaN }, new[] { a, 0.0 }, new[] { -0.0, a } })
                {
                    double x = pair[0], y = pair[1];
                    double wantMax = double.IsNaN(x) || double.IsNaN(y) ? double.NaN : x == y ? (double.IsNegative(x) ? y : x) : x > y ? x : y;
                    double wantMin = double.IsNaN(x) || double.IsNaN(y) ? double.NaN : x == y ? (double.IsNegative(x) ? x : y) : x < y ? x : y;
                    Assert.That(Bits(Js.Max(x, y)), Is.EqualTo(Bits(wantMax)), "Max(" + x + ", " + y + ")");
                    Assert.That(Bits(Js.Min(x, y)), Is.EqualTo(Bits(wantMin)), "Min(" + x + ", " + y + ")");
                }
            }
        }

        private static uint ToUint32Reference(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double m = Math.Truncate(x) % 4294967296.0;
            return (uint)(m < 0 ? m + 4294967296.0 : m);
        }

        [Test]
        public void ToUint32WrapsAsItDid()
        {
            foreach (double x in Numbers())
            {
                Assert.That(Js.ToUint32(x), Is.EqualTo(ToUint32Reference(x)), "ToUint32(" + x + ")");
                Assert.That(Js.ToInt32(x), Is.EqualTo(unchecked((int)ToUint32Reference(x))), "ToInt32(" + x + ")");
            }
        }

        private static double HypotReference(double a, double b)
        {
            const int count = 2;
            double x0 = Math.Abs(a), x1 = Math.Abs(b), x2 = 0, x3 = 0;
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

        [Test]
        public void HypotOfTwoIsTheLoopsResult()
        {
            var list = new List<double>(Numbers());
            for (int i = 0; i < list.Count; i++)
            {
                double a = list[i], b = list[(i * 13 + 5) % list.Count];
                Assert.That(Bits(JsMath.Hypot(a, b)), Is.EqualTo(Bits(HypotReference(a, b))), "Hypot(" + a + ", " + b + ")");
                double c = (Unit() - 0.5) * 100, d = (Unit() - 0.5) * 100;
                Assert.That(Bits(JsMath.Hypot(c, d)), Is.EqualTo(Bits(HypotReference(c, d))), "Hypot(" + c + ", " + d + ")");
            }
        }

        [Test]
        public void StableSortAscendingOrdersAsTheMergeDid()
        {
            double[] from = null, to = null;
            for (int round = 0; round < 3000; round++)
            {
                int n = (int)(Next() % 60);
                var list = new List<double>();
                for (int i = 0; i < n; i++)
                {
                    ulong kind = Next() % 5;
                    list.Add(kind == 0 ? Math.Floor(Unit() * 6) : kind == 1 ? -Math.Floor(Unit() * 6) : kind == 2 ? (Unit() - 0.5) * 10 : kind == 3 ? (i % 7 == 0 ? double.PositiveInfinity : -1.5) : (i % 11 == 0 && round % 5 == 0 ? double.NaN : 0.0));
                }
                // the reference: the bottom-up stable merge, as it was
                var want = new List<double>(list);
                MergeReference(want);
                var got = new List<double>(list);
                Js.StableSortAscending(got, ref from, ref to);
                Assert.That(got.Count, Is.EqualTo(want.Count));
                for (int i = 0; i < got.Count; i++) Assert.That(Bits(got[i]), Is.EqualTo(Bits(want[i])), "round " + round + " place " + i);
            }
        }

        [Test]
        public void StableSortAscendingOrdersRunsAndLongListsAsTheMergeDid()
        {
            double[] from = null, to = null;
            for (int round = 0; round < 600; round++)
            {
                // a grid query's shape: a few cells' lists, each ascending, joined; and long ones with many runs (more than the run merge takes)
                var list = new List<double>();
                int cells = 1 + (int)(Next() % (round % 4 == 0 ? 120UL : 12UL));
                for (int c = 0; c < cells; c++)
                {
                    double at = Math.Floor(Unit() * 500);
                    int count = (int)(Next() % 14);
                    for (int i = 0; i < count; i++) { list.Add(at); at += Math.Floor(Unit() * 7); }
                }
                if (round % 7 == 0) list.Add(-0.0);
                if (round % 11 == 0) list.Add(0.0);
                var want = new List<double>(list);
                MergeReference(want);
                var got = new List<double>(list);
                Js.StableSortAscending(got, ref from, ref to);
                Assert.That(got.Count, Is.EqualTo(want.Count));
                for (int i = 0; i < got.Count; i++) Assert.That(Bits(got[i]), Is.EqualTo(Bits(want[i])), "round " + round + " place " + i);
            }
        }

        private static void MergeReference(List<double> list)
        {
            int n = list.Count;
            double[] from = list.ToArray(), to = new double[n];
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
                double[] swap = from; from = to; to = swap;
            }
            for (int i = 0; i < n; i++) list[i] = from[i];
        }

        [Test]
        public void TheKeyLogKeepsItsKeysInOrder()
        {
            // against a plain list of (key, undefined) pairs: Set, Added, Delete, Has, Copy and the readers
            for (int round = 0; round < 200; round++)
            {
                var log = JsKeyLog.Of();
                var keys = new List<string>();
                var undef = new List<bool>();
                for (int step = 0; step < 300; step++)
                {
                    // keys: literals (the same objects) and equal copies built at run time
                    string key = ((int)(Next() % 40) % 2 == 0 ? "key" + (int)(Next() % 40) : new string(("k" + (int)(Next() % 40)).ToCharArray()));
                    switch (Next() % 5)
                    {
                        case 0:
                        case 1:
                        {
                            bool u = Next() % 3 == 0;
                            int at = keys.IndexOf(key);
                            bool isNew = at < 0;
                            if (isNew) { keys.Add(key); undef.Add(u); } else undef[at] = u;
                            Assert.That(log.Set(key, u), Is.EqualTo(isNew));
                            break;
                        }
                        case 2:
                        {
                            int at = keys.IndexOf(key);
                            bool had = at >= 0;
                            if (had) { keys.RemoveAt(at); undef.RemoveAt(at); }
                            Assert.That(log.Delete(key), Is.EqualTo(had));
                            break;
                        }
                        case 3:
                            Assert.That(log.Has(key), Is.EqualTo(keys.IndexOf(key) >= 0));
                            break;
                        default:
                        {
                            if (Next() % 2 == 0) log = log.Copy();
                            break;
                        }
                    }
                    Assert.That(log.Count, Is.EqualTo(keys.Count));
                }
                for (int i = 0; i < keys.Count; i++) { Assert.That(log.KeyAt(i), Is.EqualTo(keys[i])); Assert.That(log.UndefinedAt(i), Is.EqualTo(undef[i])); }
            }
        }
    }
}
