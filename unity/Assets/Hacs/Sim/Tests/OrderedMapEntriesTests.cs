using System.Collections.Generic;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// OrderedMap.EntriesInto is Object.entries (and a Map's <c>[...map]</c>): the pairs in the order a loop visits them, keys and values
    /// both taken at the call, so a loop over them sees none of its body's writes. Each expectation is what Node v22 printed for the same
    /// statements on a plain object (scratchpad a8b1/r2/entries.mjs): the array indices first, ascending ("01" and "4294967295" are not
    /// indices), then the other keys in insertion order (a key deleted and set again last). sufferInjuries walks `fighter.trauma` so
    /// (physics.js:11807), and a slot walk over a plain object's map throws.
    /// </summary>
    public class OrderedMapEntriesTests
    {
        private static OrderedMap<string, double> Built()
        {
            var o = new OrderedMap<string, double>(jsObjectKeys: true);
            o["lShank"] = 1; o["10"] = 2; o["trunk"] = 3; o["2"] = 4; o["01"] = 5; o["4294967295"] = 6; o["4294967294"] = 7; o["head"] = 8;
            o.Remove("trunk");
            o["trunk"] = 9;
            return o;
        }

        private static string Show(List<KeyValuePair<string, double>> entries)
        {
            var parts = new List<string>();
            foreach (var pair in entries) parts.Add(pair.Key + "=" + pair.Value);
            return string.Join(",", parts);
        }

        [Test]
        public void APlainObjectsEntriesAreItsIndicesAscendingThenTheRestInInsertionOrder()
        {
            var entries = new List<KeyValuePair<string, double>>();
            Built().EntriesInto(entries);
            Assert.That(Show(entries), Is.EqualTo("2=4,10=2,4294967294=7,lShank=1,01=5,4294967295=6,head=8,trunk=9"));
        }

        [Test]
        public void ALoopOverTheEntriesSeesNoneOfItsBodysWrites()
        {
            OrderedMap<string, double> o = Built();
            var entries = new List<KeyValuePair<string, double>>();
            o.EntriesInto(entries);
            var seen = new List<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                seen.Add(entries[i].Key + "=" + entries[i].Value);
                if (entries[i].Key == "2")
                {
                    o["head"] = 80;
                    o["added"] = 1;
                    o["3"] = 33;
                    o.Remove("lShank");
                }
            }
            Assert.That(string.Join(",", seen), Is.EqualTo("2=4,10=2,4294967294=7,lShank=1,01=5,4294967295=6,head=8,trunk=9"));
            o.EntriesInto(entries);
            Assert.That(Show(entries), Is.EqualTo("2=4,3=33,10=2,4294967294=7,01=5,4294967295=6,head=80,trunk=9,added=1"));
        }

        [Test]
        public void AMapsEntriesAreInInsertionOrderAndTheListIsClearedFirst()
        {
            var map = new OrderedMap<string, double>();
            map["10"] = 1; map["b"] = 2; map["2"] = 3;
            map.Remove("b");
            map["b"] = 4;
            var entries = new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>("stale", 0) };
            map.EntriesInto(entries);
            Assert.That(Show(entries), Is.EqualTo("10=1,2=3,b=4"));
        }
    }
}
