using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice M1: V8Ieee754 (and JsMath, the door to it) against Node 22's Math, bit for bit (Tools~/golden/v8ieee.mjs -> Tests/Golden/v8ieee.json and
    /// v8ieee-fights.bin.gz): the edge cases value by value; the seeded spread (2^20 arguments per function, drawn here by the same recipes and
    /// mulberry32) and the pilot fights' arguments by a 64-bit hash of the results per chunk of 65,536. A failing chunk is named with the command
    /// that prints Node's values for it (`--dump`), so its first differing index can be found. Every NaN is one value (JS cannot see a payload).
    /// </summary>
    public class V8Ieee754GoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("v8ieee");

        public static readonly string[] Functions =
            { "sin", "cos", "tan", "asin", "acos", "atan", "atan2", "exp", "log", "log2", "log10", "cbrt", "tanh", "pow", "sqrt", "fround", "hypot2", "hypot3", "hypot4" };

        /// <summary>The function under test by its golden name: JsMath's (which calls V8Ieee754's for the fdlibm ones).</summary>
        public static Func<double[], double> Fn(string name)
        {
            switch (name)
            {
                case "sin": return a => V8Ieee754.Sin(a[0]);
                case "cos": return a => V8Ieee754.Cos(a[0]);
                case "tan": return a => V8Ieee754.Tan(a[0]);
                case "asin": return a => V8Ieee754.Asin(a[0]);
                case "acos": return a => V8Ieee754.Acos(a[0]);
                case "atan": return a => V8Ieee754.Atan(a[0]);
                case "atan2": return a => V8Ieee754.Atan2(a[0], a[1]);
                case "exp": return a => V8Ieee754.Exp(a[0]);
                case "log": return a => V8Ieee754.Log(a[0]);
                case "log2": return a => V8Ieee754.Log2(a[0]);
                case "log10": return a => V8Ieee754.Log10(a[0]);
                case "cbrt": return a => V8Ieee754.Cbrt(a[0]);
                case "tanh": return a => V8Ieee754.Tanh(a[0]);
                case "pow": return a => V8Ieee754.Pow(a[0], a[1]);
                case "sqrt": return a => JsMath.Sqrt(a[0]);
                case "fround": return a => JsMath.Fround(a[0]);
                case "hypot2": return a => JsMath.Hypot(a[0], a[1]);
                case "hypot3": return a => JsMath.Hypot(a[0], a[1], a[2]);
                case "hypot4": return a => JsMath.Hypot(a[0], a[1], a[2], a[3]);
                default: throw new ArgumentException(name);
            }
        }

        private static int Arity(string name) => name == "atan2" || name == "pow" || name == "hypot2" ? 2 : name == "hypot3" ? 3 : name == "hypot4" ? 4 : 1;

        private static long Canonical(double x) => SimFiles.Canonical(x);

        private static string Hex(double x) => Canonical(x).ToString("x16");

        // ---- the edges ----

        private static double[] Doubles(DataNode node)
        {
            byte[] bytes = Convert.FromBase64String(node.Text());
            var values = new double[bytes.Length / 8];
            for (int i = 0; i < values.Length; i++) values[i] = BitConverter.ToDouble(bytes, i * 8);
            return values;
        }

        [TestCaseSource(nameof(Functions))]
        public void TheEdgeCasesAreNodesBitForBit(string name)
        {
            DataNode entry = Golden["edges"][name];
            int arity = Arity(name);
            var args = new double[arity][];
            for (int a = 0; a < arity; a++) args[a] = Doubles(entry["arg" + a]);
            double[] want = Doubles(entry["result"]);
            Assert.That(want.Length, Is.EqualTo(entry["count"].Int()));
            Func<double[], double> f = Fn(name);
            var wrong = new List<string>();
            var tuple = new double[arity];
            for (int i = 0; i < want.Length; i++)
            {
                for (int a = 0; a < arity; a++) tuple[a] = args[a][i];
                double got = f(tuple);
                if (Canonical(got) != Canonical(want[i]) && wrong.Count < 20) wrong.Add(name + "(" + string.Join(", ", Array.ConvertAll(tuple, Hex)) + ") = " + Hex(got) + ", Node " + Hex(want[i]));
            }
            TestContext.Out.WriteLine(name + ": " + want.Length + " edge cases");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        // ---- the hash (v8ieee.mjs hasher) ----

        private sealed class ChunkHash
        {
            private uint _h1 = 0x811c9dc5, _h2 = 0x9747b28c;

            private static uint Rotl(uint x, int r) => (x << r) | (x >> (32 - r));

            private void Word(uint w)
            {
                unchecked
                {
                    for (int b = 0; b < 4; b++) _h1 = (_h1 ^ ((w >> (8 * b)) & 0xff)) * 0x01000193;
                    uint k = w * 0xcc9e2d51;
                    k = Rotl(k, 15);
                    k *= 0x1b873593;
                    _h2 ^= k;
                    _h2 = Rotl(_h2, 13);
                    _h2 = _h2 * 5 + 0xe6546b64;
                }
            }

            // (NaN as v8ieee.mjs hashes it, 0x7ff8000000000000; .NET's double.NaN is 0xfff8000000000000)
            public void Add(double x)
            {
                long bits = double.IsNaN(x) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(x);
                Word((uint)bits);
                Word((uint)(bits >> 32));
            }

            public string Hex() => _h1.ToString("x8") + _h2.ToString("x8");
        }

        /// <summary>The chunks whose hash is not Node's, as "chunk k" (the first 10), over `count` tuples drawn by `next`.</summary>
        public static List<int> WrongChunks(Func<double[], double> f, int arity, int count, int chunk, Action<double[]> next, string[] hashes)
        {
            var wrong = new List<int>();
            var tuple = new double[arity];
            var h = new ChunkHash();
            int at = 0;
            for (int i = 0; i < count; i++)
            {
                next(tuple);
                h.Add(f(tuple));
                if ((i + 1) % chunk == 0 || i + 1 == count)
                {
                    if (at >= hashes.Length || h.Hex() != hashes[at]) wrong.Add(at);
                    at++;
                    h = new ChunkHash();
                }
            }
            if (at != hashes.Length) wrong.Add(-1);
            return wrong;
        }

        private static string[] Hashes(DataNode list)
        {
            var hashes = new string[list.Count];
            for (int i = 0; i < hashes.Length; i++) hashes[i] = list[i].Text();
            return hashes;
        }

        // ---- the spread (v8ieee.mjs drawArg) ----

        private sealed class Mulberry
        {
            private uint _state;
            public Mulberry(uint seed) { _state = seed; }

            public uint Next()
            {
                unchecked
                {
                    _state += 0x6d2b79f5u;
                    uint t = _state;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t ^= t + (t ^ (t >> 7)) * (t | 61u);
                    return t ^ (t >> 14);
                }
            }
        }

        private static double Words(uint hi, uint lo) => BitConverter.Int64BitsToDouble(((long)hi << 32) | lo);

        private static double Nudge(double x, long ulps) => BitConverter.Int64BitsToDouble(unchecked(BitConverter.DoubleToInt64Bits(x) + ulps));

        private static double Draw(DataNode recipe, Mulberry next)
        {
            switch (recipe[0].Text())
            {
                case "uniform":
                {
                    double a = recipe[1].Number(), b = recipe[2].Number();
                    return a + (b - a) * (next.Next() / 4294967296.0);
                }
                case "bits":
                {
                    uint hi = next.Next();
                    uint lo = next.Next();
                    return Words(hi, lo);
                }
                case "log":
                {
                    uint sign = next.Next() & 1;
                    int lo = recipe[1].Int(), hi = recipe[2].Int();
                    int e = lo + (int)(next.Next() % (uint)(hi - lo + 1));
                    uint mh = next.Next() & 0xfffff;
                    uint ml = next.Next();
                    return Words((recipe[3].Bool() && sign != 0 ? 0x80000000u : 0u) | ((uint)(e + 1023) << 20) | mh, ml);
                }
                case "near":
                case "pio2":
                {
                    uint d = next.Next();
                    double x0 = recipe[0].Text() == "near" ? recipe[1][(int)(d % (uint)recipe[1].Count)].Number() : (1 + d % (ulong)recipe[1].Number()) * (Math.PI / 2);
                    long ulps = recipe[2].Int();
                    long off = (long)(next.Next() % (ulong)(2 * ulps + 1)) - ulps;
                    uint sign = next.Next() & 1;
                    double x = Nudge(x0, off);
                    return sign != 0 ? -x : x;
                }
                case "int":
                {
                    int lo = recipe[1].Int(), hi = recipe[2].Int();
                    return lo + (double)(next.Next() % (uint)(hi - lo + 1));
                }
                case "subnormal":
                {
                    uint hi = next.Next() & 0x800fffffu;
                    uint lo = next.Next();
                    return Words(hi, lo);
                }
                default: throw new ArgumentException(recipe[0].Text());
            }
        }

        /// <summary>The spread of one function: (family, chunk) pairs whose results are not Node's.</summary>
        public static List<string> SpreadMismatches(string name, Func<double[], double> f)
        {
            var wrong = new List<string>();
            DataNode families = Golden["spread"][name];
            int size = Golden["family"].Int(), chunk = Golden["chunk"].Int();
            for (int family = 0; family < families.Count; family++)
            {
                DataNode recipes = families[family]["recipes"];
                var next = new Mulberry((uint)families[family]["seed"].Number());
                List<int> chunks = WrongChunks(f, recipes.Count, size, chunk, tuple => { for (int a = 0; a < tuple.Length; a++) tuple[a] = Draw(recipes[a], next); }, Hashes(families[family]["hashes"]));
                for (int i = 0; i < chunks.Count; i++)
                    wrong.Add("family " + family + " chunk " + chunks[i] + " (node unity/Tools~/golden/v8ieee.mjs --dump " + name + " spread " + family + " " + chunks[i] + ")");
            }
            return wrong;
        }

        [TestCaseSource(nameof(Functions))]
        public void TheSeededSpreadIsNodesBitForBit(string name)
        {
            Assert.That(Golden["spread"][name].Count, Is.EqualTo(4));
            List<string> wrong = SpreadMismatches(name, Fn(name));
            TestContext.Out.WriteLine(name + ": " + 4 * Golden["family"].Int() + " seeded arguments");
            Assert.That(wrong, Is.Empty, name + ": results not Node's in\n" + string.Join("\n", wrong));
        }

        // ---- the fights ----

        /// <summary>The fights binary (v8ieee-fights.mjs): per function, u8 name length, name, u8 arity, u32 count, count * arity f64.</summary>
        public static OrderedMap<string, double[]> ReadFights(string file)
        {
            var map = new OrderedMap<string, double[]>();
            using (var stream = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
            using (var reader = new BinaryReader(stream))
            {
                while (true)
                {
                    int length;
                    try { length = reader.ReadByte(); }
                    catch (EndOfStreamException) { break; }
                    string name = new string(reader.ReadChars(length));
                    int arity = reader.ReadByte();
                    int count = reader.ReadInt32();
                    var values = new double[(long)count * arity];
                    for (long i = 0; i < values.Length; i++) values[i] = reader.ReadDouble();
                    map[name] = values;
                }
            }
            return map;
        }

        private static OrderedMap<string, double[]> _sample;

        private static List<int> FightMismatches(string name, double[] values, DataNode entry, Func<double[], double> f)
        {
            int arity = Arity(name);
            int count = entry["count"].Int();
            Assert.That(values.Length, Is.EqualTo((long)count * arity), name + ": the fights file and the golden disagree");
            long at = 0;
            return WrongChunks(f, arity, count, Golden["chunk"].Int(), tuple => { for (int a = 0; a < arity; a++) tuple[a] = values[at++]; }, Hashes(entry["hashes"]));
        }

        [TestCaseSource(nameof(Functions))]
        public void ThePilotFightsArgumentsAreNodesBitForBit(string name)
        {
            DataNode fights = Golden["fights"];
            if (!fights.Has(name))
            {
                Assert.That(name, Is.EqualTo("log10").Or.EqualTo("fround"), "only log10 and fround are never called by the pilot fights");
                return;
            }
            if (_sample == null) _sample = ReadFights(Path.Combine(SimFiles.Root, "Tests", "Golden", "v8ieee-fights.bin.gz"));
            DataNode entry = fights[name];
            List<int> wrong = FightMismatches(name, _sample[name], entry, Fn(name));
            TestContext.Out.WriteLine(name + ": " + entry["count"].Int() + " of the fights' " + entry["distinctInFights"].Int() + " distinct arguments (every " + entry["stride"].Int() + "th)");
            Assert.That(wrong, Is.Empty, name + ": results not Node's in chunks " + string.Join(", ", wrong) + " (node unity/Tools~/golden/v8ieee.mjs --dump " + name + " fights <chunk>)");
        }

        /// <summary>
        /// Every distinct argument of the pilot fights (~43.6 M tuples, ~360 MB, not committed): `node unity/Tools~/golden/v8ieee.mjs --full &lt;dir&gt;` writes
        /// them, and this checks them when HACS_V8IEEE_FULL names that folder; skipped otherwise.
        /// </summary>
        [Test]
        public void EveryArgumentOfThePilotFightsIsNodesBitForBit()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_V8IEEE_FULL");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_V8IEEE_FULL is not set (node unity/Tools~/golden/v8ieee.mjs --full <dir> writes the set)");
            DataNode full = Data.Parse(File.ReadAllText(Path.Combine(dir, "v8ieee-fights-full.json")), "v8ieee-fights-full.json")["tables"]["fights"];
            OrderedMap<string, double[]> all = ReadFights(Path.Combine(dir, "v8ieee-fights-full.bin.gz"));
            var wrong = new List<string>();
            long total = 0;
            foreach (KeyValuePair<string, DataNode> entry in full.Members) // js-for-of
            {
                List<int> chunks = FightMismatches(entry.Key, all[entry.Key], entry.Value, Fn(entry.Key));
                total += entry.Value["count"].Int();
                TestContext.Out.WriteLine(entry.Key + ": " + entry.Value["count"].Int() + " distinct arguments, " + chunks.Count + " chunks not Node's");
                if (chunks.Count > 0) wrong.Add(entry.Key + ": chunks " + string.Join(", ", chunks));
            }
            TestContext.Out.WriteLine(total + " distinct argument tuples of the pilot fights");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        // ---- the check itself (mutation) ----

        /// <summary>One result one ulp off, in the 2^20 of the spread, fails exactly its chunk; .NET's own sine fails many.</summary>
        [Test]
        public void TheSpreadCheckFindsOneUlpInAMillionAndNamesItsChunk()
        {
            Func<double[], double> sin = Fn("sin");
            int calls = 0;
            // family 2, index 200,000 of it: chunk 3 (65,536 a chunk)
            List<string> one = SpreadMismatches("sin", a => { double r = sin(a); return calls++ == 2 * 262144 + 200000 ? Nudge(r, 1) : r; });
            Assert.That(one, Is.EqualTo(new[] { "family 2 chunk 3 (node unity/Tools~/golden/v8ieee.mjs --dump sin spread 2 3)" }));
            List<string> dotnet = SpreadMismatches("sin", a => Math.Sin(a[0]));
            Assert.That(dotnet.Count, Is.GreaterThan(4), "System.Math.Sin is not V8's: the check must see it");
        }

        [Test]
        public void TheEdgeAndFightChecksFindOneUlp()
        {
            Func<double[], double> atan2 = Fn("atan2");
            if (_sample == null) _sample = ReadFights(Path.Combine(SimFiles.Root, "Tests", "Golden", "v8ieee-fights.bin.gz"));
            int calls = 0;
            List<int> wrong = FightMismatches("atan2", _sample["atan2"], Golden["fights"]["atan2"], a => { double r = atan2(a); return calls++ == 30000 ? Nudge(r, -1) : r; });
            Assert.That(wrong, Is.EqualTo(new[] { 0 }));
        }

        /// <summary>The golden was made by the Node the port is pinned to (PARITY D26: V8's maths are Node 22's, not every browser's).</summary>
        [Test]
        public void TheGoldenIsNode22()
        {
            Assert.That(Golden["node"].Text(), Is.EqualTo("v22.23.5"));
            Assert.That(Golden["v8"].Text(), Does.StartWith("12.4."));
        }
    }
}
