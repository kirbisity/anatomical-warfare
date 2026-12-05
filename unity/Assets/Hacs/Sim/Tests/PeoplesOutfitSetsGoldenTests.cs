using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// outfitsets.js and peoples.js (C4c) against the JS (Tools~/golden/peoples-outfitsets.mjs -> Tests/Golden/peoples-outfitsets.json), EXACT (float64
    /// bits; strings, booleans, key lists and lengths equal; identity by reference): every table leaf in Object.keys order, the keys holding undefined and
    /// the identity map; peopleBuilds() on the real PEOPLES (every build key for key, `ages` the table's own array); peopleBuilds on the inputs a JS caller
    /// can pass (undefined, an `of` that is no people, no ranks, a chain, rounding edges, key orders, an empty mix, an Object.prototype name).
    /// </summary>
    public class PeoplesOutfitSetsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("peoples-outfitsets");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        // ---- tables: the walk of bodytypes.mjs `walk` over the loaded tables -------------------------------------------------------------------

        private sealed class Walker
        {
            private readonly DataNode _expected;
            private int _at;
            private readonly List<object> _objects = new List<object>();
            private readonly List<string> _paths = new List<string>();
            public int Shared;
            public int Undefined;

            public Walker(DataNode expected) { _expected = expected; }

            public void Done() => Assert.That(_at, Is.EqualTo(_expected.Count), "entries walked");

            private DataNode Next(string kind, string path)
            {
                Assert.That(_at, Is.LessThan(_expected.Count), path + ": more than the JS walked");
                DataNode e = _expected[_at++];
                Assert.That(e[1].Text(), Is.EqualTo(path), "the walk's order at entry " + (_at - 1));
                Assert.That(e[0].Text(), Is.EqualTo(kind), path + ": its kind");
                return e;
            }

            private int Seen(object value)
            {
                for (int i = 0; i < _objects.Count; i++) if (ReferenceEquals(_objects[i], value)) return i;
                return -1;
            }

            public void Value(object value, bool undefined, string path)
            {
                if (undefined) { Undefined++; Next("u", path); return; }
                if (value is JsValue js)
                {
                    Assert.That(js.Kind, Is.Not.EqualTo(JsKind.Undefined), path + ": a JsValue of a present key holds undefined");
                    Value(TableRead.Unwrap(js), false, path);
                    return;
                }
                if (value == null) { Next("z", path); return; }
                if (value is double d) { Exact(d, Next("n", path)[2], path); return; }
                if (value is string s) { Assert.That(s, Is.EqualTo(Next("s", path)[2].Text()), path); return; }
                if (value is bool b) { Assert.That(b, Is.EqualTo(Next("b", path)[2].Bool()), path); return; }
                int seen = Seen(value);
                if (seen >= 0)
                {
                    Shared++;
                    Assert.That(_paths[seen], Is.EqualTo(Next("=", path)[2].Text()), path + ": the object it is");
                    return;
                }
                _objects.Add(value);
                _paths.Add(path);
                if (value is TableRecord record)
                {
                    DataNode keys = Next("o", path)[2];
                    Assert.That(record.Keys.Count, Is.EqualTo(keys.Count), path + ": its keys");
                    for (int i = 0; i < keys.Count; i++) Assert.That(record.Keys[i], Is.EqualTo(keys[i].Text()), path + ": key " + i);
                    for (int i = 0; i < keys.Count; i++)
                    {
                        string key = record.Keys[i];
                        Value(record.Get(key), record.IsUndefined(key), path + "." + key);
                    }
                    return;
                }
                if (value is IList list)
                {
                    Assert.That(list.Count, Is.EqualTo(Next("a", path)[2].Int()), path + ": its length");
                    for (int i = 0; i < list.Count; i++) Value(list[i], false, path + "[" + i + "]");
                    return;
                }
                Assert.Fail(path + ": a " + value.GetType().Name + " is not table data");
            }
        }

        /// <summary>The generator's field name of a module's table (gen-tables-lib.mjs `camel`): OUTFIT_SETS is OutfitSets.</summary>
        private static string FieldOf(string table)
        {
            var name = new StringBuilder();
            string lower = table.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                if (lower[i] == '_' && i + 1 < lower.Length) name.Append(char.ToUpperInvariant(lower[++i]));
                else name.Append(name.Length == 0 ? char.ToUpperInvariant(lower[i]) : lower[i]);
            }
            return name.ToString();
        }

        private static object ModuleOf(string module)
        {
            switch (module)
            {
                case "outfitsets": return T.OutfitSets;
                case "peoples": return T.Peoples;
                default: throw new ArgumentException(module);
            }
        }

        [Test]
        public void EveryTableLeafKeyOrderAndIdentity()
        {
            var walker = new Walker(Golden["tables"]);
            DataNode order = Golden["tableOrder"];
            int tables = 0;
            for (int m = 0; m < order.Count; m++)
            {
                string module = order[m]["module"].Text();
                object holder = ModuleOf(module);
                DataNode names = order[m]["tables"];
                for (int i = 0; i < names.Count; i++)
                {
                    var field = holder.GetType().GetField(FieldOf(names[i].Text()));
                    Assert.That(field, Is.Not.Null, module + "." + names[i].Text() + ": no field " + FieldOf(names[i].Text()));
                    walker.Value(field.GetValue(holder), false, module + "." + names[i].Text());
                    tables++;
                }
            }
            walker.Done();
            Assert.That(tables, Is.EqualTo(5), "outfitsets 4 tables, peoples 1");
            Assert.That(walker.Shared, Is.EqualTo(3), "objects met again: two blurbs and the wokou's bare head");
            Assert.That(walker.Undefined, Is.EqualTo(0), "keys holding undefined");
        }

        [Test]
        public void TheSharedObjectsAreOneInstance()
        {
            OutfitSetsTables s = T.OutfitSets;
            Assert.That(s.OutfitSets["bayara"][0].Blurb.Object, Is.SameAs(s.OutfitBlurbs["bayara"]));
            Assert.That(s.OutfitSets["cumanHeavy"][0].Blurb.Object, Is.SameAs(s.OutfitBlurbs["cumanHeavy"]));
            Assert.That(s.OutfitSets["wokouArmoured"][1].Patch.Protection.Regions["head"], Is.SameAs(s.OutfitSets["wokouArmoured"][0].Patch.Protection.Regions["head"]));
        }

        // ---- peopleBuilds ----------------------------------------------------------------------------------------------------------------------

        private static void CheckBuild(PeopleBuild actual, DataNode expected, double[][] tableAges, PeopleRank source, string where)
        {
            DataNode keys = expected["keys"];
            Assert.That(actual.Keys.Length, Is.EqualTo(keys.Count), where + ": keys");
            for (int i = 0; i < keys.Count; i++) Assert.That(actual.Keys[i], Is.EqualTo(keys[i].Text()), where + ": key " + i);
            Exact(actual.HeightCm, expected["heightCm"], where + ".heightCm");
            Exact(actual.WeightKg, expected["weightKg"], where + ".weightKg");
            Exact(actual.Exercise, expected["exercise"], where + ".exercise");
            AssertKey(keys, "skill", actual.Skill.HasValue, where);
            if (actual.Skill.HasValue) Exact(actual.Skill.Value, expected["skill"], where + ".skill");
            AssertKey(keys, "spread", actual.Spread.HasValue, where);
            if (actual.Spread.HasValue) Exact(actual.Spread.Value, expected["spread"], where + ".spread");
            AssertKey(keys, "ages", actual.Ages != null, where);
            if (actual.Ages != null)
            {
                DataNode rows = expected["ages"]["rows"];
                Assert.That(actual.Ages.Length, Is.EqualTo(rows.Count), where + ".ages");
                for (int r = 0; r < rows.Count; r++)
                {
                    Assert.That(actual.Ages[r].Length, Is.EqualTo(rows[r].Count), where + ".ages[" + r + "]");
                    for (int c = 0; c < rows[r].Count; c++) Exact(actual.Ages[r][c], rows[r][c], where + ".ages[" + r + "][" + c + "]");
                }
                Assert.That(ReferenceEquals(actual.Ages, source.Ages), Is.EqualTo(expected["ages"]["table"].Bool()), where + ".ages is the table's own array");
            }
            AssertKey(keys, "mix", actual.Mix != null, where);
            if (actual.Mix != null)
            {
                DataNode mix = expected["mix"];
                Assert.That(actual.Mix.Length, Is.EqualTo(mix.Count), where + ".mix");
                for (int m = 0; m < mix.Count; m++)
                {
                    Exact(actual.Mix[m].Share, mix[m][0], where + ".mix[" + m + "] share");
                    CheckBuild(actual.Mix[m].Build, mix[m][1], null, (PeopleRank)source.Mix[m][1].Object, where + ".mix[" + m + "]");
                }
            }
        }

        private static void AssertKey(DataNode keys, string key, bool present, string where)
        {
            bool listed = false;
            for (int i = 0; i < keys.Count; i++) if (keys[i].Text() == key) listed = true;
            Assert.That(present, Is.EqualTo(listed), where + ": '" + key + "' present");
        }

        private static void CheckBuilds(OrderedMap<string, OrderedMap<string, PeopleBuild>> actual, DataNode expected, TableMap<PeopleSpec> peoples, string where)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count), where + ": peoples");
            for (int p = 0; p < expected.Count; p++)
            {
                string name = expected[p][0].Text();
                DataNode ranks = expected[p][1];
                Assert.That(actual.ContainsKey(name), Is.True, where + ": " + name);
                OrderedMap<string, PeopleBuild> built = actual[name];
                Assert.That(built.Count, Is.EqualTo(ranks.Count), where + "." + name + ": ranks");
                for (int r = 0; r < ranks.Count; r++)
                {
                    string rank = ranks[r][0].Text();
                    Assert.That(built.ContainsKey(rank), Is.True, where + "." + name + "." + rank);
                    CheckBuild(built[rank], ranks[r][1], null, peoples[name].Ranks[rank], where + "." + name + "." + rank);
                }
            }
            // The order of the keys of the result: the expected's (OrderedMap enumerates in insertion order, as an object's keys).
            int at = 0;
            foreach (var peopleEntry in actual) // js-for-of
            {
                Assert.That(peopleEntry.Key, Is.EqualTo(expected[at][0].Text()), where + ": people " + at);
                int ra = 0;
                foreach (var rankEntry in peopleEntry.Value) // js-for-of
                {
                    Assert.That(rankEntry.Key, Is.EqualTo(expected[at][1][ra][0].Text()), where + "." + peopleEntry.Key + ": rank " + ra);
                    ra++;
                }
                at++;
            }
        }

        [Test]
        public void PeopleBuildsOfTheRealPeoples()
        {
            var peoples = T.Peoples.Peoples;
            CheckBuilds(PeopleBuilds.Of(T.Peoples), Golden["builds"], peoples, "peopleBuilds()");
            // `peoples = PEOPLES` for undefined: the same, whether passed or not.
            CheckBuilds(PeopleBuilds.Of(T.Peoples, null), Golden["builds"], peoples, "peopleBuilds(undefined)");
            CheckBuilds(PeopleBuilds.Of(T.Peoples, peoples), Golden["builds"], peoples, "peopleBuilds(PEOPLES)");
        }

        [Test]
        public void PeopleBuildsOnWhatACallerCanPass()
        {
            DataNode edges = Golden["edges"];
            int ran = 0, threw = 0;
            for (int i = 0; i < edges.Count; i++)
            {
                DataNode edge = edges[i];
                string label = "edge[" + i + "] " + edge["label"].Text();
                DataNode input = Data.Parse("{\"version\":1,\"t\":" + edge["input"].Text() + "}", "edge")["t"];
                TableMap<PeopleSpec> peoples = TableMap<PeopleSpec>.Read(input, new TableLinks(), (e, l) => PeopleSpec.Read(e, l));
                if (edge["kind"].Text() == "prototype")
                {
                    // JS reads Object.prototype's `constructor` (a function: every figure NaN, no throw); the port reads the table only and throws, as for any unknown `of`.
                    Assert.That(edge.Has("result"), Is.True, label + ": the JS result is on record");
                    Assert.Throws<InvalidOperationException>(() => PeopleBuilds.Of(T.Peoples, peoples), label);
                    threw++;
                }
                else if (edge.Has("throws"))
                {
                    Assert.That(edge["throws"].Text(), Is.EqualTo("TypeError"), label);
                    Assert.Throws<InvalidOperationException>(() => PeopleBuilds.Of(T.Peoples, peoples), label);
                    threw++;
                }
                else
                {
                    CheckBuilds(PeopleBuilds.Of(T.Peoples, peoples), edge["result"], peoples, label);
                    ran++;
                }
            }
            Assert.That(ran, Is.EqualTo(10));
            Assert.That(threw, Is.EqualTo(3));
        }
    }
}
