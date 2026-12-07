using System.Collections.Generic;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A null key in OrderedMap and OrderedSet, as a JS Map and Set hold one (review D1 of C8b part 2: ai.js:1122 perceptionOf adds a stroke's
    /// null target to a Set). Each expectation is what Node v22.23.5 printed for the same calls on a Map or Set (scratchpad c8b3/nullkeys.mjs):
    /// null keeps its place in insertion order, a set keeps its place, a delete and a set again put it last, has/delete/clear and enumeration
    /// (live, and the slots) take it, and it is neither 0 nor NaN.
    /// </summary>
    public class OrderedNullKeyTests
    {
        private static string Show(OrderedMap<string, int> map)
        {
            var parts = new List<string>();
            foreach (var pair in map) parts.Add((pair.Key ?? "null") + "=" + pair.Value);
            return string.Join(",", parts);
        }

        private static string Show(OrderedSet<double?> set)
        {
            var parts = new List<string>();
            foreach (double? value in set) parts.Add(value == null ? "null" : Js.NumberToString(value.Value));   // js-for-of
            return string.Join(",", parts);
        }

        [Test]
        public void MapHoldsNullInInsertionOrderAsAJsMapDoes()
        {
            var map = new OrderedMap<string, int>();
            map["a"] = 1;
            map[null] = 2;
            map["b"] = 3;
            Assert.That(Show(map), Is.EqualTo("a=1,null=2,b=3"));
            Assert.That(map.Count, Is.EqualTo(3));
            Assert.That(map.ContainsKey(null), Is.True);
            Assert.That(map[null], Is.EqualTo(2));
            Assert.That(map.TryGetValue(null, out int value) && value == 2, Is.True);

            map[null] = 4;
            Assert.That(Show(map), Is.EqualTo("a=1,null=4,b=3"), "setting it again keeps its place");
            Assert.That(map.Count, Is.EqualTo(3));

            Assert.That(map.Remove(null), Is.True);
            Assert.That(map.ContainsKey(null), Is.False);
            Assert.That(map.TryGetValue(null, out int _), Is.False);
            Assert.That(Show(map), Is.EqualTo("a=1,b=3"));
            Assert.That(map.Count, Is.EqualTo(2));
            Assert.That(map.Remove(null), Is.False, "a second delete finds nothing");

            map[null] = 5;
            Assert.That(Show(map), Is.EqualTo("a=1,b=3,null=5"), "deleted and set again: last");
            Assert.That(map[null], Is.EqualTo(5));

            map.Clear();
            Assert.That(Show(map), Is.EqualTo(""));
            Assert.That(map.Count, Is.EqualTo(0));
            Assert.That(map.ContainsKey(null), Is.False);
            Assert.Throws<KeyNotFoundException>(() => { int _ = map[null]; }, "a missing null key is missing, as any other");
        }

        [Test]
        public void MapEnumerationIsLiveOnNullAsForOfIs()
        {
            var map = new OrderedMap<string, int> { ["a"] = 1, [null] = 2, ["b"] = 3 };
            var seen = new List<string>();
            foreach (var pair in map)
            {
                seen.Add((pair.Key ?? "null") + "=" + pair.Value);
                if (pair.Key == "a") map.Remove(null);
            }
            Assert.That(string.Join(",", seen), Is.EqualTo("a=1,b=3"), "deleted before its turn: skipped");

            var other = new OrderedMap<string, int> { ["a"] = 1, ["b"] = 2 };
            seen.Clear();
            foreach (var pair in other)
            {
                seen.Add((pair.Key ?? "null") + "=" + pair.Value);
                if (pair.Key == "a") other[null] = 9;
            }
            Assert.That(string.Join(",", seen), Is.EqualTo("a=1,b=2,null=9"), "added during the loop: visited");
        }

        [Test]
        public void MapSlotsAndKeysHoldNull()
        {
            var map = new OrderedMap<string, int> { ["a"] = 1, [null] = 2, ["b"] = 3 };
            var slots = new List<string>();
            for (int slot = 0; slot < map.Slots; slot++)
                if (map.TryAt(slot, out string key, out int value)) slots.Add((key ?? "null") + "=" + value);
            Assert.That(string.Join(",", slots), Is.EqualTo("a=1,null=2,b=3"));
            var keys = new List<string>();
            map.KeysInto(keys);
            Assert.That(keys, Is.EqualTo(new[] { "a", null, "b" }));
        }

        [Test]
        public void MapKeepsNullThroughCompaction()
        {
            var map = new OrderedMap<string, int> { [null] = 0 };
            for (int i = 0; i < 100; i++)
            {
                map["k" + i] = i;
                map.Remove("k" + i);
            }
            map["z"] = 1;
            Assert.That(Show(map), Is.EqualTo("null=0,z=1"));
            Assert.That(map.Count, Is.EqualTo(2));
            Assert.That(map[null], Is.EqualTo(0));
            map[null] = 7;
            Assert.That(Show(map), Is.EqualTo("null=7,z=1"), "after compaction the null key is still found in its place");
        }

        [Test]
        public void MapByReferenceHoldsNull()
        {
            var map = new OrderedMap<object, int>(new ReferenceComparer());
            var key = new object();
            map[key] = 1;
            map[null] = 2;
            Assert.That(map.ContainsKey(null), Is.True);
            Assert.That(map[null], Is.EqualTo(2));
            Assert.That(map.Count, Is.EqualTo(2));
            Assert.That(map.Remove(null), Is.True);
            Assert.That(map.Count, Is.EqualTo(1));
        }

        [Test]
        public void AnObjectHasNoNullKey()
        {
            // A JS object's keys are strings (obj[null] is obj["null"]): an Object-keyed map refuses null, as it did before.
            var map = new OrderedMap<string, int>(true);
            Assert.Throws<System.ArgumentNullException>(() => map[null] = 1);
            Assert.Throws<System.ArgumentNullException>(() => map.ContainsKey(null));
        }

        [Test]
        public void SetHoldsNullApartFromZeroAndNaNAsAJsSetDoes()
        {
            var set = new OrderedSet<double?>();
            var added = new List<bool>();
            foreach (double? x in new double?[] { 1, null, 2, null, 0, double.NaN, -0.0, double.NaN }) added.Add(set.Add(x));
            Assert.That(Show(set), Is.EqualTo("1,null,2,0,NaN"));
            Assert.That(set.Count, Is.EqualTo(5));
            Assert.That(added, Is.EqualTo(new[] { true, true, true, false, true, true, false, false }));
            Assert.That(set.Contains(null), Is.True);
            Assert.That(set.Contains(0), Is.True);
            Assert.That(set.Contains(double.NaN), Is.True);

            Assert.That(set.Remove(null), Is.True);
            Assert.That(Show(set), Is.EqualTo("1,2,0,NaN"));
            Assert.That(set.Contains(null), Is.False);
            Assert.That(set.Remove(null), Is.False);

            set.Add(null);
            Assert.That(Show(set), Is.EqualTo("1,2,0,NaN,null"), "deleted and added again: last");
            var slots = new List<string>();
            for (int slot = 0; slot < set.Slots; slot++)
                if (set.TryAt(slot, out double? value)) slots.Add(value == null ? "null" : Js.NumberToString(value.Value));
            Assert.That(string.Join(",", slots), Is.EqualTo("1,2,0,NaN,null"));
            set.Clear();
            Assert.That(set.Count, Is.EqualTo(0));
            Assert.That(set.Contains(null), Is.False);
        }
    }
}
