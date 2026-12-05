using System.Collections.Generic;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The foundation against the JS (Tools~/golden/foundation.mjs -> Tests/Golden/foundation.json): doubles by their bits.</summary>
    public class FoundationGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("foundation");

        private static long Bits(double x) => SimFiles.Canonical(x);

        [Test]
        public void RngDrawsAreTheJsDrawsBitForBit()
        {
            foreach (DataNode entry in Golden["rng"].Items)
            {
                double seed = SimFiles.Double(entry["seed"]);
                Assert.That(Js.ToUint32(seed), Is.EqualTo((uint)entry["state"].Number()), entry.Path);
                var rng = Rng.Seeded(seed);
                IReadOnlyList<DataNode> draws = entry["draws"].Items;
                for (int i = 0; i < draws.Count; i++) Assert.That(Bits(rng.Next()), Is.EqualTo(SimFiles.Bits(draws[i])), entry.Path + " draw " + i);
                var one = Rng.Seeded(seed);
                one.Next();
                Assert.That(one.State, Is.EqualTo((uint)entry["stateAfterOne"].Number()), entry.Path + " state after one draw");
            }
        }

        [Test]
        public void TwoStreamsFromOneSeedAreIndependent()
        {
            var cast = Rng.Seeded(7);
            var world = new Rng(7);
            double first = new Rng(7).Next();
            Assert.That(cast.Next(), Is.EqualTo(first));
            cast.Next();
            cast.Next();
            Assert.That(world.Next(), Is.EqualTo(first), "the world's stream starts where the cast's did, and is not moved by it");
        }

        [Test]
        public void FnvHashAndPieceDrawMatch()
        {
            foreach (DataNode entry in Golden["fnv"].Items)
            {
                string text = entry["text"].Text();
                Assert.That(Fnv.Hash(text), Is.EqualTo((uint)entry["hash"].Number()), entry.Path);
                Assert.That(Bits(Fnv.PieceDraw(text)), Is.EqualTo(SimFiles.Bits(entry["draw"])), entry.Path);
            }
        }

        [Test]
        public void RoundIsMathRound()
        {
            foreach (DataNode entry in Golden["round"].Items)
                Assert.That(Bits(Js.Round(SimFiles.Double(entry["x"]))), Is.EqualTo(SimFiles.Bits(entry["expect"])), entry["x"].Text());
        }

        [Test]
        public void ToFixedIsNumberToFixed()
        {
            foreach (DataNode entry in Golden["toFixed"].Items)
                Assert.That(Js.ToFixed(SimFiles.Double(entry["x"]), entry["digits"].Int()), Is.EqualTo(entry["expect"].Text()), entry["x"].Text() + " " + entry["digits"].Int());
        }

        [Test]
        public void ToFixedRefusesDigitsOutsideZeroTo100()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Js.ToFixed(1, -1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Js.ToFixed(1, 101));
        }

        [Test]
        public void ToUint32IsShiftRightZero()
        {
            foreach (DataNode entry in Golden["toUint32"].Items)
                Assert.That(Js.ToUint32(SimFiles.Double(entry["x"])), Is.EqualTo((uint)entry["expect"].Number()), entry["x"].Text());
        }

        [Test]
        public void StableSortKeepsTiesInOrderAsTheJsSortDoes()
        {
            foreach (DataNode entry in Golden["sort"].Items)
            {
                var items = new List<KeyValuePair<int, int>>();
                foreach (DataNode key in entry["keys"].Items) items.Add(new KeyValuePair<int, int>(key.Int(), items.Count));
                bool descending = entry["descending"].Bool();
                Js.StableSort(items, (a, b) => descending ? b.Key.CompareTo(a.Key) : a.Key.CompareTo(b.Key));
                var order = new List<int>();
                foreach (var item in items) order.Add(item.Value);
                var expect = new List<int>();
                foreach (DataNode index in entry["order"].Items) expect.Add(index.Int());
                Assert.That(order, Is.EqualTo(expect), entry.Path);
            }
        }

        [Test]
        public void OrderedMapEnumeratesAsAJsMapAndAJsObjectDo()
        {
            foreach (DataNode run in Golden["orderedMap"].Items)
            {
                var map = new OrderedMap<string, int>(run["object"].Bool());
                foreach (DataNode step in run["steps"].Items)
                {
                    IReadOnlyList<DataNode> op = step["op"].Items;
                    switch (op[0].Text())
                    {
                        case "set": map[op[1].Text()] = op[2].Int(); break;
                        case "delete": map.Remove(op[1].Text()); break;
                        case "clear": map.Clear(); break;
                        default:
                            var actual = new List<string>();
                            foreach (var pair in map) actual.Add(pair.Key + "=" + pair.Value);
                            var expect = new List<string>();
                            foreach (DataNode entry in step["expect"].Items) expect.Add(entry.Text());
                            Assert.That(actual, Is.EqualTo(expect), step.Path);
                            Assert.That(map.Count, Is.EqualTo(expect.Count));
                            break;
                    }
                }
            }
        }

        [Test]
        public void OrderedMapRefusesChangeWhileEnumerating()
        {
            var map = new OrderedMap<string, int> { ["a"] = 1, ["b"] = 2 };
            Assert.Throws<System.InvalidOperationException>(() => { foreach (var pair in map) map[pair.Key + "x"] = 0; });
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => { int _ = map["missing"]; });
            Assert.Throws<System.ArgumentException>(() => new OrderedMap<int, int>(true));
        }

        [Test]
        public void OrAndCoalesceDifferOnZeroNaNAndEmpty()
        {
            foreach (DataNode entry in Golden["or"].Items)
            {
                double? x = entry["x"].IsNull ? (double?)null : SimFiles.Double(entry["x"]);
                Assert.That(Bits(Js.Or(x, 7)), Is.EqualTo(SimFiles.Bits(entry["or"])), "or " + entry.Path);
                Assert.That(Bits(Js.Coalesce(x, 7)), Is.EqualTo(SimFiles.Bits(entry["coalesce"])), "coalesce " + entry.Path);
            }
            foreach (DataNode entry in Golden["orStrings"].Items)
            {
                string text = entry["text"].IsNull ? null : entry["text"].Text();
                Assert.That(Js.Or(text, "fallback"), Is.EqualTo(entry["or"].Text()), entry.Path);
                Assert.That(Js.Coalesce(text, "fallback"), Is.EqualTo(entry["coalesce"].Text()), entry.Path);
            }
        }

        [Test]
        public void NumbersReadBackAsTheJsParsesThem()
        {
            foreach (DataNode entry in Golden["numbers"].Items)
            {
                DataNode parsed = Data.Parse("{\"version\":1,\"tables\":{\"n\":" + entry["text"].Text() + "}}", "numbers")["tables"]["n"];
                Assert.That(Bits(parsed.Number()), Is.EqualTo(SimFiles.Bits(entry["expect"])), entry["text"].Text());
            }
        }
    }
}
