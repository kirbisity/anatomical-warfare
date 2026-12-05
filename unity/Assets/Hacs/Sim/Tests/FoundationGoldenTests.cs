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
            world.Next();
            world.Next();
            Assert.That(cast.State, Is.EqualTo(7u), "a draw from the world's stream does not move the cast's");
            Assert.That(world.State, Is.Not.EqualTo(7u));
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
            {
                Assert.That(Js.ToUint32(SimFiles.Double(entry["x"])), Is.EqualTo((uint)entry["expect"].Number()), entry["x"].Text());
                Assert.That(Js.ToInt32(SimFiles.Double(entry["x"])), Is.EqualTo(entry["int32"].Int()), "x | 0 of " + entry["x"].Text());
            }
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
                            if (!map.JsObjectKeys)
                            {
                                // The slots walked without an enumerator: the same entries in the same order, a removed key's slot skipped.
                                var slots = new List<string>();
                                for (int slot = 0; slot < map.Slots; slot++)
                                    if (map.TryAt(slot, out string key, out int value)) slots.Add(key + "=" + value);
                                Assert.That(slots, Is.EqualTo(expect), step.Path + " (slots)");
                            }
                            break;
                    }
                }
            }
        }

        [Test]
        public void OrderedMapMissingKeyThrowsAndObjectKeysNeedStrings()
        {
            var map = new OrderedMap<string, int> { ["a"] = 1, ["b"] = 2 };
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => { int _ = map["missing"]; });
            Assert.Throws<System.ArgumentException>(() => new OrderedMap<int, int>(true));
        }

        [Test]
        public void CompactionWaitsForTheOpenEnumeratorAndRunsAfterItIsDisposed()
        {
            // The contract: no compaction while an enumerator is open (it indexes the entries; JS keeps iterating whatever changes). Only a manual
            // GetEnumerator() can stay open without a loop ending, and Core outside Foundation may not call it (source scan), so this is a Foundation-only case.
            var map = new OrderedMap<int, int> { [-1] = 0 };
            var open = map.GetEnumerator();
            open.MoveNext();
            for (int i = 0; i < 100000; i++) { map[i] = i; map.Remove(i); }
            Assert.That(Entries(map), Is.GreaterThan(100000), "growth continues while the enumerator is open");
            open.Dispose();
            map[0] = 0;
            Assert.That(Entries(map), Is.LessThan(10), "the next mutation after Dispose compacts");
            Assert.That(map.Count, Is.EqualTo(2));
        }

        private static int Entries(OrderedMap<int, int> map) =>
            ((System.Collections.IList)typeof(OrderedMap<int, int>).GetField("_entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(map)).Count;

        [Test]
        public void DeletingEachVisitedKeyAndAddingAnotherKeepsIteratingAsJsDoes()
        {
            DataNode churn = Golden["churn"];
            var map = new OrderedMap<string, int>();
            for (int i = 0; i < churn["start"].Int(); i++) map["a" + i] = i;
            var visited = new List<string>();
            int added = 0;
            foreach (var pair in map)
            {
                visited.Add(pair.Key);
                map.Remove(pair.Key);
                if (added < churn["additions"].Int()) { map["b" + added] = added; added++; }
            }
            var expect = new List<string>();
            foreach (DataNode key in churn["visited"].Items) expect.Add(key.Text());
            Assert.That(visited, Is.EqualTo(expect));
            Assert.That(map.Count, Is.EqualTo(churn["left"].Int()));
        }

        private static void Apply(OrderedMap<string, int> map, IReadOnlyList<DataNode> op)
        {
            if (op[0].Text() == "set") map[op[1].Text()] = op.Count > 2 ? op[2].Int() : 0;
            else if (op[0].Text() == "delete") map.Remove(op[1].Text());
            else map.Clear();
        }

        [Test]
        public void EnumerationIsLiveAsForOfAndForInAre_SetAddDeleteClearWhileLooping()
        {
            foreach (DataNode entry in Golden["iteration"].Items)
            {
                string kind = entry["kind"].Text();
                DataNode actions = entry["actions"];
                var done = new HashSet<string>();
                var seen = new List<string>();
                var map = new OrderedMap<string, int>(kind == "object");
                foreach (DataNode pair in entry["init"].Items) map[pair[0].Text()] = pair[1].Int();
                if (kind == "set")
                {
                    var set = new OrderedSet<string>();
                    foreach (var pair in map) set.Add(pair.Key);
                    foreach (string value in set)
                    {
                        seen.Add(value);
                        if (actions.Has(value) && done.Add(value))
                            foreach (DataNode op in actions[value].Items)
                            {
                                if (op[0].Text() == "set") set.Add(op[1].Text());
                                else if (op[0].Text() == "delete") set.Remove(op[1].Text());
                                else set.Clear();
                            }
                    }
                }
                else
                {
                    foreach (var pair in map)
                    {
                        seen.Add(pair.Key + "=" + pair.Value);
                        if (actions.Has(pair.Key) && done.Add(pair.Key)) foreach (DataNode op in actions[pair.Key].Items) Apply(map, op.Items);
                    }
                }
                var expect = new List<string>();
                foreach (DataNode value in entry["expect"].Items) expect.Add(value.Text());
                Assert.That(seen, Is.EqualTo(expect), kind + ": " + entry["name"].Text());
            }
        }

        [Test]
        public void StableSortWithANumericComparatorTreatsNaNAndZeroAsTies()
        {
            foreach (DataNode entry in Golden["sortDouble"].Items)
            {
                var items = new List<KeyValuePair<double, int>>();
                foreach (DataNode key in entry["keys"].Items) items.Add(new KeyValuePair<double, int>(SimFiles.Double(key), items.Count));
                Js.StableSort(items, (a, b) => a.Key - b.Key);
                var order = new List<int>();
                foreach (var item in items) order.Add(item.Value);
                var expect = new List<int>();
                foreach (DataNode index in entry["order"].Items) expect.Add(index.Int());
                Assert.That(order, Is.EqualTo(expect), entry.Path);
            }
        }

        [Test]
        public void MaxMinAndSignAreMathMaxMinSign()
        {
            foreach (DataNode entry in Golden["maxMin"].Items)
            {
                double a = SimFiles.Double(entry["a"]), b = SimFiles.Double(entry["b"]);
                Assert.That(Bits(Js.Max(a, b)), Is.EqualTo(SimFiles.Bits(entry["max"])), "max " + entry.Path);
                Assert.That(Bits(Js.Min(a, b)), Is.EqualTo(SimFiles.Bits(entry["min"])), "min " + entry.Path);
            }
            foreach (DataNode entry in Golden["sign"].Items) Assert.That(Bits(Js.Sign(SimFiles.Double(entry["x"]))), Is.EqualTo(SimFiles.Bits(entry["expect"])), entry.Path);
        }

        [Test]
        public void HypotIsV8sHypotBitForBit()
        {
            foreach (DataNode entry in Golden["hypot"].Items)
            {
                IReadOnlyList<DataNode> args = entry["args"].Items;
                double actual = args.Count == 2 ? JsMath.Hypot(SimFiles.Double(args[0]), SimFiles.Double(args[1])) : JsMath.Hypot(SimFiles.Double(args[0]), SimFiles.Double(args[1]), SimFiles.Double(args[2]));
                Assert.That(Bits(actual), Is.EqualTo(SimFiles.Bits(entry["expect"])), entry.Path);
            }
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

        // The same list is read by the Menu's JsNumberTests.MatchesTheSimsVectors (JsNumber copies Js.ParseNumber): the two cannot drift apart.
        [Test]
        public void ParseNumberReadsTheSameVectorsAsTheMenusCopy()
        {
            foreach (DataNode entry in Golden["numbers"].Items)
                Assert.That(Bits(Js.ParseNumber(entry["text"].Text())), Is.EqualTo(SimFiles.Bits(entry["expect"])), entry["text"].Text());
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
