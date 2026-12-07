using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The AI cluster's tables and its functions of tables and plain values (C8a, census class (a)) against the JS (Tools~/golden/ai-fns.mjs ->
    /// Tests/Golden/ai-fns.json). Tables: every leaf of every table in Object.keys order, with the identity map, per module (the AI's machinery,
    /// DoctrineTables with it; the Last Stand's tables, Hacs.Game; MATCHUPS, Hacs.Content). Functions: EXACT by float64 bits, strings, booleans,
    /// key orders and lengths, but for the chains through a transcendental (exp, log, log2, pow, cos, sin, asin, atan2), which may differ by
    /// 1e-9 relative: each test counts its doubles and how many of those are bit-equal, and the counts are written to the test's output.
    /// A function that draws takes physics.js seededRandom(seed) (Rng.Seeded), and the draw after it must be the JS's: it draws as often.
    /// </summary>
    public class AiFnsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-fns");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly LastGateTables Lg = LastGateTables.Load(name => SimFiles.Read("Data", name));
        private static readonly MatchupsTables Mu = MatchupsTables.Load(name => SimFiles.Read("Data", name));

        // ---- comparison ------------------------------------------------------------------------------------------------------------------------

        /// <summary>Counts the doubles compared and the bit-equal ones; a transcendental chain may be 1e-9 off (relative), every other must be equal.</summary>
        private sealed class Meter
        {
            public int Doubles;
            public int BitEqual;
            public double Worst;

            public void Exact(double actual, DataNode expected, string where) => Check(actual, expected, where, false);

            public void Near(double actual, DataNode expected, string where) => Check(actual, expected, where, true);

            public void Check(double actual, DataNode expected, string where, bool transcendental)
            {
                Doubles++;
                long want = SimFiles.Bits(expected);
                if (SimFiles.Canonical(actual) == want)
                {
                    BitEqual++;
                    return;
                }
                double e = BitConverter.Int64BitsToDouble(want);
                double off = Math.Abs(actual - e) / Math.Max(1, Math.Abs(e));
                Assert.That(transcendental && off <= 1e-9, Is.True, where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text() + (transcendental ? " (more than 1e-9 off)" : " (not bit-equal)"));
                if (off > Worst) Worst = off;
            }

            public void Maybe(double? actual, DataNode expected, string where, bool transcendental = false)
            {
                if (expected == null || expected.IsNull || OutfitsFixture.IsUndefined(expected))
                {
                    Assert.That(actual, Is.Null, where + ": null");
                    return;
                }
                Assert.That(actual, Is.Not.Null, where + ": a number");
                Check(actual.Value, expected, where, transcendental);
            }

            public void Points(IList<double[]> actual, DataNode expected, string where, bool transcendental)
            {
                Assert.That(actual.Count, Is.EqualTo(expected.Count), where + ": its length");
                for (int i = 0; i < actual.Count; i++) Array(actual[i], expected[i], where + "[" + i + "]", transcendental);
            }

            public void Array(IList<double> actual, DataNode expected, string where, bool transcendental)
            {
                Assert.That(actual, Is.Not.Null, where);
                Assert.That(actual.Count, Is.EqualTo(expected.Count), where + ": its length");
                for (int i = 0; i < actual.Count; i++) Check(actual[i], expected[i], where + "[" + i + "]", transcendental);
            }

            public void Done(string what)
            {
                TestContext.WriteLine(what + ": " + BitEqual + " of " + Doubles + " doubles bit-equal" + (Worst > 0 ? ", the worst " + Worst.ToString("E2") + " relative" : ""));
                Assert.That(Doubles, Is.GreaterThan(0), what + ": nothing compared");
            }
        }

        private static double Num(DataNode n) => SimFiles.Double(n);

        private static double? NumOrNull(DataNode n) => n.IsNull || OutfitsFixture.IsUndefined(n) ? (double?)null : Num(n);

        private static DataNode Obj(DataNode n) => n["o"];

        private static double[] Nums(DataNode n)
        {
            var values = new double[n.Count];
            for (int i = 0; i < n.Count; i++) values[i] = Num(n[i]);
            return values;
        }

        private static OrderedMap<string, double> Weights(DataNode n)
        {
            var weights = new OrderedMap<string, double>();
            foreach (KeyValuePair<string, DataNode> member in Obj(n).Members) weights[member.Key] = Num(member.Value); // js-for-of
            return weights;
        }

        // ---- tables --------------------------------------------------------------------------------------------------------------------------------

        private sealed class Walker
        {
            private readonly DataNode _expected;
            private readonly Meter _meter;
            private int _at;
            private readonly List<object> _objects = new List<object>();
            private readonly List<string> _paths = new List<string>();
            public int Shared;
            public int Undefined;

            public Walker(DataNode expected, Meter meter)
            {
                _expected = expected;
                _meter = meter;
            }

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
                if (value is double d) { _meter.Exact(d, Next("n", path)[2], path); return; }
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
                if (value.GetType().GetCustomAttributes(typeof(JsKeysAttribute), false).Length > 0)
                {
                    // A table entry read into a census class (gen-tables-lib `kinds`, engine-review RULING-6: finisher.js FINISHER.profile is
                    // the PunchFinisher punch.finisher holds, finisher.js:759) walks as the snapshot codec writes a new object of it: its census
                    // order's keys ([JsKeys]) of the fields holding a value (absent: null, undefined, a plain double's NaN).
                    var fields = CensusFields(value);
                    DataNode keys = Next("o", path)[2];
                    Assert.That(fields.Count, Is.EqualTo(keys.Count), path + ": its keys");
                    for (int i = 0; i < keys.Count; i++) Assert.That(fields[i].Key, Is.EqualTo(keys[i].Text()), path + ": key " + i);
                    for (int i = 0; i < fields.Count; i++) Value(fields[i].Value.GetValue(value), false, path + "." + fields[i].Key);
                    return;
                }
                Assert.Fail(path + ": a " + value.GetType().Name + " is not table data");
            }

            private static List<KeyValuePair<string, System.Reflection.FieldInfo>> CensusFields(object held)
            {
                var byKey = new List<KeyValuePair<string, System.Reflection.FieldInfo>>();
                foreach (System.Reflection.FieldInfo field in held.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) // js-for-of
                {
                    var js = (JsAttribute)Attribute.GetCustomAttribute(field, typeof(JsAttribute), false);
                    byKey.Add(new KeyValuePair<string, System.Reflection.FieldInfo>(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1), field));
                }
                Assert.That((held as IJsKeyLogged)?.KeyLog, Is.Null, held.GetType().Name + ": a census class with a key log (this walk reads the census order only)");
                var present = new List<KeyValuePair<string, System.Reflection.FieldInfo>>();
                foreach (string key in ((JsKeysAttribute)held.GetType().GetCustomAttributes(typeof(JsKeysAttribute), false)[0]).Keys.Split(',')) // js-for-of
                    foreach (KeyValuePair<string, System.Reflection.FieldInfo> field in byKey) // js-for-of
                    {
                        if (field.Key != key) continue;
                        object v = field.Value.GetValue(held);
                        bool absent = v == null || v is JsValue any && any.Kind == JsKind.Undefined || v is double d && double.IsNaN(d) && field.Value.FieldType == typeof(double);
                        if (!absent) present.Add(field);
                    }
                return present;
            }
        }

        /// <summary>The generator's member name of a module's table (gen-tables-lib.mjs `camel`): SHAPE_BLOCK_MEN is ShapeBlockMen.</summary>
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

        private static (int Shared, int Undefined, int Tables) WalkModule(string module, object holder, Meter meter)
        {
            var walker = new Walker(Golden["walks"][module], meter);
            DataNode order = Golden["tables"];
            int tables = 0;
            for (int m = 0; m < order.Count; m++)
            {
                if (order[m]["module"].Text() != module) continue;
                DataNode names = order[m]["tables"];
                for (int i = 0; i < names.Count; i++)
                {
                    string member = FieldOf(names[i].Text());
                    var field = holder.GetType().GetField(member);
                    var property = field == null ? holder.GetType().GetProperty(member) : null;
                    Assert.That(field != null || property != null, Is.True, module + "." + names[i].Text() + ": no member " + member);
                    walker.Value(field != null ? field.GetValue(holder) : property.GetValue(holder), false, module + "." + names[i].Text());
                    tables++;
                }
            }
            walker.Done();
            return (walker.Shared, walker.Undefined, tables);
        }

        [Test]
        public void EveryTableEveryLeafKeyOrderAndIdentity()
        {
            var meter = new Meter();
            var holders = new (string Module, object Holder, int Tables)[]
            {
                ("ai", D.Ai, 1), ("command", D.Command, 9), ("formation", D.Formation, 2), ("finisher", D.Finisher, 1), ("fearmap", D.FearMap, 1),
                ("finalcharge", D.FinalCharge, 1), ("battlegeneral", D.BattleGeneral, 1), ("parrykeen", D.ParryKeen, 1), ("movefit", D.MoveFit, 1),
                ("riding", D.Riding, 1), ("doctrine", D.Doctrine, 1), ("lastgate", Lg, 6), ("matchups", Mu, 1),
            };
            Assert.That(Golden["tables"].Count, Is.EqualTo(holders.Length), "the modules walked");
            int shared = 0;
            for (int i = 0; i < holders.Length; i++)
            {
                Assert.That(Golden["tables"][i]["module"].Text(), Is.EqualTo(holders[i].Module));
                var walked = WalkModule(holders[i].Module, holders[i].Holder, meter);
                Assert.That(walked.Tables, Is.EqualTo(holders[i].Tables), holders[i].Module + ": its tables");
                shared += walked.Shared;
            }
            // lastgate.js:267-268: LAST_GATE_HEROES is LAST_GATE_MODES, LAST_GATE_HERO_KEYS is LAST_GATE_MODE_KEYS (the walk's "=" entries).
            Assert.That(Lg.LastGateHeroes, Is.SameAs(Lg.LastGateModes));
            Assert.That(Lg.LastGateHeroKeys, Is.SameAs(Lg.LastGateModeKeys));
            TestContext.WriteLine("shared objects: " + shared);
            meter.Done("tables");
        }

        // ---- ai.js -------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void PickWeightedAndRidingWeightedPickDrawOnceAsTheJs()
        {
            foreach (string name in new[] { "pickWeighted", "weightedPick" })
            {
                var meter = new Meter();
                DataNode rows = Golden[name];
                Assert.That(rows.Count, Is.EqualTo(100));
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    var random = Rng.Seeded(row["seed"].Number());
                    string key = name == "pickWeighted" ? AiFns.PickWeighted(Weights(row["weights"]), random) : RidingFns.WeightedPick(Weights(row["weights"]), random);
                    Assert.That(key, Is.EqualTo(OutfitsFixture.Str(row["r"])), name + " " + i);
                    meter.Exact(random.Next(), row["after"], name + " " + i + ": the draw after");
                }
                meter.Done(name);
            }
        }

        [Test]
        public void LevelGapTraitPhaseLength()
        {
            var meter = new Meter();
            DataNode rows = Golden["levelGap"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                meter.Exact(AiFns.LevelGap(a[0], a[1], a[2], a[3], a[4], a[5]), rows[i]["r"], "levelGap " + i);
            }
            rows = Golden["trait"];
            for (int i = 0; i < rows.Count; i++)
            {
                var random = Rng.Seeded(rows[i]["seed"].Number());
                meter.Near(AiFns.Trait(D, random), rows[i]["r"], "trait " + i);
                meter.Exact(random.Next(), rows[i]["after"], "trait " + i + ": the draw after");
            }
            rows = Golden["phaseLength"];
            for (int i = 0; i < rows.Count; i++)
            {
                var random = Rng.Seeded(rows[i]["seed"].Number());
                meter.Exact(AiFns.PhaseLength(random, Num(rows[i]["mean"])), rows[i]["r"], "phaseLength " + i);
                meter.Exact(random.Next(), rows[i]["after"], "phaseLength " + i + ": the draw after");
            }
            meter.Done("levelGap, trait, phaseLength");
        }

        [Test]
        public void ChokedLeadOverEveryWeaponAndStyle()
        {
            var meter = new Meter();
            DataNode golden = Golden["chokedLead"];
            TableMap<WeaponSpec> weapons = T.Weapons.Weapons;
            OrderedMap<string, StyleSpec> styles = T.Moves.Styles;
            Assert.That(weapons.Count, Is.EqualTo(golden["weapons"].Count));
            for (int w = 0; w < weapons.Count; w++) Assert.That(weapons.KeyAt(w), Is.EqualTo(golden["weapons"][w].Text()));
            var styleKeys = new List<string>();
            foreach (KeyValuePair<string, StyleSpec> style in styles) styleKeys.Add(style.Key); // js-for-of
            Assert.That(styleKeys.Count, Is.EqualTo(golden["styles"].Count));
            for (int s = 0; s < styleKeys.Count; s++) Assert.That(styleKeys[s], Is.EqualTo(golden["styles"][s].Text()));
            var leads = new Dictionary<long, DataNode>();
            DataNode rows = golden["leads"];
            for (int i = 0; i < rows.Count; i++) leads[(long)rows[i][0].Number() * 10000 + (long)rows[i][1].Number()] = rows[i][2];
            int found = 0;
            for (int w = 0; w < weapons.Count; w++)
            {
                for (int s = 0; s <= styleKeys.Count; s++)
                {
                    double? lead = AiFns.ChokedLead(D, T, weapons.ValueAt(w), s < styleKeys.Count ? styles[styleKeys[s]] : null);
                    string where = "chokedLead " + weapons.KeyAt(w) + " " + (s < styleKeys.Count ? styleKeys[s] : "undefined");
                    if (leads.TryGetValue((long)w * 10000 + s, out DataNode want))
                    {
                        found++;
                        Assert.That(lead, Is.Not.Null, where);
                        meter.Exact(lead.Value, want, where);
                    }
                    else Assert.That(lead, Is.Null, where);
                }
            }
            Assert.That(found, Is.EqualTo(rows.Count));
            Assert.That(rows.Count, Is.GreaterThan(0), "some weapons are choked up");
            Assert.That(golden["none"][0].IsNull && golden["none"][1].IsNull, Is.True);
            Assert.That(AiFns.ChokedLead(D, T, null, styles[styleKeys[0]]), Is.Null);
            Assert.That(AiFns.ChokedLead(D, T, null, null), Is.Null);
            meter.Done("chokedLead (" + rows.Count + " leads)");
        }

        [Test]
        public void StrikesWithHeadCapKnotStandingWeighedLungeReach()
        {
            var meter = new Meter();
            DataNode rows = Golden["strikesWithHead"];
            for (int i = 0; i < rows.Count; i++) Assert.That(AiFns.StrikesWithHead(T, rows[i]["name"].Text()), Is.EqualTo(rows[i]["r"].Bool()), rows[i]["name"].Text());
            rows = Golden["capKnot"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                meter.Exact(AiFns.CapKnot(D, a[0], a[1]), rows[i]["r"], "capKnot " + i);
            }
            rows = Golden["standingWeighed"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                meter.Near(AiFns.StandingWeighed(D, a[0], a[1], a[2]), rows[i]["r"], "standingWeighed " + i);
            }
            rows = Golden["lungeReach"];
            Assert.That(rows.Count, Is.EqualTo(T.Moves.All.Count));
            for (int i = 0; i < rows.Count; i++) meter.Exact(AiFns.LungeReach(D, T.Moves.All[rows[i]["name"].Text()]), rows[i]["r"], "lungeReach " + rows[i]["name"].Text());
            meter.Done("strikesWithHead, capKnot, standingWeighed, lungeReach");
        }

        private static HarmMix Mix(DataNode n)
        {
            if (n.IsNull || OutfitsFixture.IsUndefined(n)) return null;
            DataNode o = Obj(n);
            foreach (KeyValuePair<string, DataNode> member in o.Members) // js-for-of
                Assert.That(member.Key == "cut" || member.Key == "pierce" || member.Key == "blunt", Is.True, "a harm's key " + member.Key);
            return new HarmMix { Cut = o.Has("cut") ? NumOrNull(o["cut"]) : null, Pierce = o.Has("pierce") ? NumOrNull(o["pierce"]) : null, Blunt = o.Has("blunt") ? NumOrNull(o["blunt"]) : null };
        }

        [Test]
        public void HalfGuardsOfEveryHalfSwordGripAreTheGripsOwn()
        {
            DataNode rows = Golden["halfGuards"];
            Assert.That(rows.Count, Is.GreaterThan(0));
            int grips = 0;
            for (int w = 0; w < T.Weapons.Weapons.Count; w++) if (T.Weapons.Weapons.ValueAt(w).HalfSword != null) grips++;
            Assert.That(rows.Count, Is.EqualTo(grips), "every weapon with a half-sword grip");
            for (int i = 0; i < rows.Count; i++)
            {
                WeaponHalfSword grip = T.Weapons.Weapons[rows[i]["weapon"].Text()].HalfSword;
                List<AiFns.HalfGuard> guards = AiFns.HalfGuards(grip);
                DataNode r = rows[i]["r"];
                Assert.That(guards.Count, Is.EqualTo(r.Count), rows[i]["weapon"].Text());
                for (int g = 0; g < guards.Count; g++)
                {
                    Assert.That(guards[g].Name, Is.EqualTo(r[g][0].Text()));
                    TableRecord want = r[g][1].Text() == "guard" ? grip.Guard : r[g][1].Text() == "low.guard" ? (TableRecord)grip.Low.Guard : null;
                    Assert.That(want, Is.Not.Null);
                    Assert.That(guards[g].Guard, Is.SameAs(want), rows[i]["weapon"].Text() + " " + guards[g].Name + ": the grip's own guard");
                    Assert.That(guards[g].Move, Is.EqualTo(r[g][2].Text()));
                }
            }
        }

        [Test]
        public void BlowThroughAndSensedWorth()
        {
            var meter = new Meter();
            DataNode draws = Golden["armourDraws"];
            Assert.That(draws.Count, Is.EqualTo(AiFns.ArmourDrawCount));
            for (int i = 0; i < draws.Count; i++) meter.Exact(AiFns.ArmourDraw(i), draws[i], "ARMOUR_DRAWS[" + i + "]");
            DataNode rows = Golden["blowThrough"];
            Assert.That(rows.Count, Is.EqualTo(2500));
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                DataNode on = Obj(row["on"]);
                var armour = new ArmourOn
                {
                    Cut = on.Has("cut") ? NumOrNull(on["cut"]) : null,
                    Pierce = on.Has("pierce") ? NumOrNull(on["pierce"]) : null,
                    Blunt = on.Has("blunt") ? NumOrNull(on["blunt"]) : null,
                    Deflects = on.Has("deflects") ? on["deflects"].Bool() : (bool?)null,
                };
                double r = AiFns.BlowThrough(T, Mix(row["mix"]), armour, Num(row["crush"]), Num(row["joules"]), NumOrNull(row["width"]));
                meter.Near(r, row["r"], "blowThrough " + i);
            }
            rows = Golden["sensedWorth"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                meter.Near(AiFns.SensedWorth(a[0], a[1], a[2]), rows[i]["r"], "sensedWorth " + i);
            }
            meter.Done("blowThrough, sensedWorth");
        }

        // ---- command.js --------------------------------------------------------------------------------------------------------------------------

        private static void Layout(Meter meter, ShapeLayout layout, DataNode expected, string where, bool transcendental)
        {
            DataNode o = Obj(expected);
            Assert.That(o.Count, Is.EqualTo(2), where + ": local, fronts");
            meter.Points(layout.Local, o["local"], where + ".local", transcendental);
            meter.Array(layout.Fronts, o["fronts"], where + ".fronts", false);
        }

        private static void Shape(Meter meter, CommandShape shape, DataNode expected, string where)
        {
            DataNode o = Obj(expected);
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in o.Members) keys.Add(member.Key); // js-for-of
            Assert.That(shape.Keys, Is.EqualTo(keys), where + ": its keys in order");
            for (int i = 0; i < keys.Count; i++)
            {
                object value = shape.Get(keys[i]);
                if (value is double d) meter.Exact(d, o[keys[i]], where + "." + keys[i]);
                else Assert.That(value, Is.SameAs(D.Command.Command.Shape.Get(keys[i])), where + "." + keys[i] + ": the table's own object ({ ...spec })");
            }
        }

        [Test]
        public void CommandShapesBlocksAndRoom()
        {
            var meter = new Meter();
            DataNode rows = Golden["commandApart"];
            for (int i = 0; i < rows.Count; i++) meter.Exact(CommandFns.CommandApart(Nums(rows[i]["a"][0]), Nums(rows[i]["a"][1])), rows[i]["r"], "commandApart " + i);
            rows = Golden["blockSizes"];
            for (int i = 0; i < rows.Count; i++)
            {
                double count = Num(rows[i]["count"]);
                if (rows[i].Has("threw"))
                {
                    Assert.That(rows[i]["threw"].Text(), Is.EqualTo("RangeError"));
                    Assert.Throws<InvalidOperationException>(() => CommandFns.BlockSizes(D, count), "blockSizes " + count);
                    continue;
                }
                meter.Array(CommandFns.BlockSizes(D, count), rows[i]["r"], "blockSizes " + count, false);
            }
            rows = Golden["shapeRoom"];
            for (int i = 0; i < rows.Count; i++) Shape(meter, CommandFns.ShapeRoom(D, Num(rows[i]["scale"])), rows[i]["r"], "shapeRoom " + i);
            Shape(meter, CommandFns.ShapeRoom(D, T.Config.Spacing.Foot), Golden["shapeRoomDefault"], "shapeRoom()");
            rows = Golden["shapeLayout"];
            for (int i = 0; i < rows.Count; i++)
            {
                string kind = rows[i]["kind"].Text();
                Layout(meter, CommandFns.ShapeLayoutOf(D, kind, Num(rows[i]["count"]), Num(rows[i]["scale"])), rows[i]["r"], "shapeLayout " + kind + " " + rows[i]["count"].Text() + " " + rows[i]["scale"].Text(), kind == "crescent");
            }
            Layout(meter, CommandFns.ShapeLayoutOf(D, "wedge", 12, T.Config.Spacing.Foot), Golden["shapeLayoutDefault"], "shapeLayout('wedge', 12)", false);
            rows = Golden["oneShape"];
            for (int i = 0; i < rows.Count; i++)
            {
                string kind = rows[i]["kind"].Text();
                Layout(meter, CommandFns.OneShape(D, kind, Num(rows[i]["count"]), Num(rows[i]["scale"])), rows[i]["r"], "oneShape " + i, kind == "crescent");
            }
            rows = Golden["crescentShape"];
            for (int i = 0; i < rows.Count; i++) Layout(meter, CommandFns.CrescentShape(D, Num(rows[i]["count"]), Num(rows[i]["scale"])), rows[i]["r"], "crescentShape " + i, true);
            rows = Golden["meanOf"];
            for (int i = 0; i < rows.Count; i++)
            {
                var points = new List<double[]>();
                for (int p = 0; p < rows[i]["points"].Count; p++) points.Add(Nums(rows[i]["points"][p]));
                double[] mean = CommandFns.MeanOf(points);
                if (rows[i]["r"].IsNull) Assert.That(mean, Is.Null);
                else meter.Array(mean, rows[i]["r"], "meanOf " + i, false);
            }
            rows = Golden["turnedToward"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode a = rows[i]["a"];
                meter.Array(CommandFns.TurnedToward(Nums(a[0]), Nums(a[1]), Num(a[2])), rows[i]["r"], "turnedToward " + i, true);
            }
            meter.Done("command");
        }

        // ---- formation.js, finisher.js, fearmap.js, battlegeneral.js, movefit.js -----------------------------------------------------------------

        [Test]
        public void FormationFinisherFearMap()
        {
            var meter = new Meter();
            DataNode rows = Golden["dot"];
            for (int i = 0; i < rows.Count; i++) meter.Exact(FormationFns.Dot(Nums(rows[i]["a"][0]), Nums(rows[i]["a"][1])), rows[i]["r"], "dot " + i);
            rows = Golden["rankOf"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode slot = Obj(rows[i]["slot"]);
                var ranks = new List<double>(Nums(rows[i]["ranks"]));
                Assert.That(FormationFns.RankOf(ranks, new Slot { Ahead = Num(slot["ahead"]), Across = Num(slot["across"]) }), Is.EqualTo(rows[i]["r"].Int()), "rankOf " + i);
            }
            rows = Golden["handFrom"];
            for (int i = 0; i < rows.Count; i++) meter.Array(FinisherFns.HandFrom(D, Nums(rows[i]["a"][0]), Nums(rows[i]["a"][1])), rows[i]["r"], "handFrom " + i, false);
            rows = Golden["swingAcross"];
            Assert.That(rows.Count, Is.EqualTo(T.Moves.All.Count));
            for (int i = 0; i < rows.Count; i++) meter.Exact(FinisherFns.SwingAcross(T.Moves.All[rows[i]["name"].Text()]), rows[i]["r"], "swingAcross " + rows[i]["name"].Text());
            rows = Golden["scaleHarm"];
            for (int i = 0; i < rows.Count; i++)
            {
                HarmMix harm = Mix(rows[i]["harm"]);
                HarmMix scaled = FinisherFns.ScaleHarm(harm, Num(rows[i]["share"]));
                DataNode r = rows[i]["r"];
                if (harm == null)
                {
                    Assert.That(scaled, Is.Null, "scaleHarm " + i);
                    Assert.That(r.IsNull || OutfitsFixture.IsUndefined(r), Is.True);
                    continue;
                }
                DataNode o = Obj(r);
                Assert.That(o.Count, Is.EqualTo(Obj(rows[i]["harm"]).Count), "scaleHarm " + i + ": the harm's keys");
                meter.Maybe(scaled.Cut, o.Has("cut") ? o["cut"] : null, "scaleHarm " + i + ".cut");
                meter.Maybe(scaled.Pierce, o.Has("pierce") ? o["pierce"] : null, "scaleHarm " + i + ".pierce");
                meter.Maybe(scaled.Blunt, o.Has("blunt") ? o["blunt"] : null, "scaleHarm " + i + ".blunt");
            }
            rows = Golden["readMap"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode m = Obj(rows[i]["map"]);
                var map = new FearMap { OriginX = Num(m["originX"]), OriginZ = Num(m["originZ"]), Nx = Num(m["nx"]), Nz = Num(m["nz"]), Cell = Num(m["cell"]) };
                double[] values = Nums(rows[i]["grid"]);
                var gridF32 = new float[values.Length];
                for (int k = 0; k < values.Length; k++)
                {
                    gridF32[k] = (float)values[k];
                    Assert.That((double)gridF32[k], Is.EqualTo(values[k]), "a Float32Array's value");
                }
                DataNode reads = rows[i]["reads"];
                for (int k = 0; k < reads.Count; k++) meter.Exact(FearMapFns.ReadMap(map, gridF32, Num(reads[k]["x"]), Num(reads[k]["z"])), reads[k]["r"], "readMap " + i + "/" + k);
            }
            meter.Done("formation, finisher, fearmap");
        }

        [Test]
        public void BattleGeneralGuardsAndMoveFit()
        {
            var meter = new Meter();
            DataNode rows = Golden["guardCount"];
            for (int i = 0; i < rows.Count; i++) meter.Near(BattleGeneralFns.GuardCount(D, Num(rows[i]["men"])), rows[i]["r"], "guardCount " + rows[i]["men"].Text());
            rows = Golden["guardSlot"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode a = rows[i]["a"];
                meter.Array(BattleGeneralFns.GuardSlot(D, Nums(a[0]), Num(a[1]), Num(a[2]), NumOrNull(a[3])), rows[i]["r"], "guardSlot " + i, true);
            }
            rows = Golden["moveFit"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode sense = Obj(rows[i]["sense"]);
                var fit = new FitSense { InLine = sense.Has("inLine") && sense["inLine"].Bool(), GuardHigh = sense.Has("guardHigh") && sense["guardHigh"].Bool() };
                meter.Exact(MoveFitFns.MoveFit(D, T.Moves.All[rows[i]["name"].Text()], fit, Num(rows[i]["distance"]), Num(rows[i]["reach"])), rows[i]["r"], "moveFit " + i);
            }
            meter.Done("battlegeneral, movefit");
        }

        // ---- riding.js, doctrine.js ----------------------------------------------------------------------------------------------------------------

        [Test]
        public void RidingAndDoctrineGeometry()
        {
            var meter = new Meter();
            DataNode rows = Golden["ringHeading"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                DataNode options = rows[i]["options"];
                double? Option(string key) => options.IsObject && options.Has("o") && Obj(options).Has(key) ? Num(Obj(options)[key]) : (double?)null;
                meter.Near(RidingFns.RingHeading(D, a[0], a[1], a[2], Option("turn"), Option("inward"), Option("approach")), rows[i]["r"], "ringHeading " + i);
            }
            rows = Golden["yaws"];
            for (int i = 0; i < rows.Count; i++)
            {
                double yaw = Num(rows[i]["yaw"]);
                meter.Array(RidingFns.AheadOf(yaw), rows[i]["ahead"], "aheadOf " + rows[i]["yaw"].Text(), true);
                meter.Array(RidingFns.LeftwardOf(yaw), rows[i]["leftward"], "leftwardOf " + rows[i]["yaw"].Text(), true);
            }
            rows = Golden["headingOf"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"]);
                meter.Near(RidingFns.HeadingOf(a[0], a[1]), rows[i]["r"], "headingOf " + i);
                meter.Near(DoctrineFns.DocHeading(a[0], a[1]), rows[i]["doc"], "docHeading " + i);
            }
            rows = Golden["bearing"];
            for (int i = 0; i < rows.Count; i++)
            {
                Bearing bearing = RidingFns.BearingOf(Nums(rows[i]["a"][0]), Nums(rows[i]["a"][1]));
                DataNode o = Obj(rows[i]["r"]);
                meter.Near(bearing.Heading, o["heading"], "bearing " + i + ".heading");
                meter.Exact(bearing.Distance, o["distance"], "bearing " + i + ".distance");
            }
            rows = Golden["docApart"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Nums(rows[i]["a"][0]);
                double[] b = Nums(rows[i]["a"][1]);
                meter.Exact(DoctrineFns.DocApart(a, b), rows[i]["r"], "docApart " + i);
                meter.Exact(LastGateFns.LgApart(a, b), rows[i]["lg"], "lgApart " + i);
            }
            meter.Done("riding, doctrine");
        }

        // ---- lastgate.js (Hacs.Game) ----------------------------------------------------------------------------------------------------------------

        [Test]
        public void LastGateRampsStreamZoneAndClock()
        {
            var meter = new Meter();
            DataNode rows = Golden["lgRamp"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode a = rows[i]["a"];
                meter.Exact(LastGateFns.LgRamp(Nums(a[0]), Num(a[1]), Num(a[2])), rows[i]["r"], "lgRamp " + i);
            }
            rows = Golden["lgMode"];
            for (int i = 0; i < rows.Count; i++) Assert.That(LastGateFns.LgMode(Lg, rows[i]["key"].Text()), Is.SameAs(Lg.LastGateModes[rows[i]["r"].Text()]), "lgMode " + rows[i]["key"].Text());
            rows = Golden["lastGatePressure"];
            for (int i = 0; i < rows.Count; i++) meter.Exact(LastGateFns.LastGatePressure(Lg, Num(rows[i]["seconds"])), rows[i]["r"], "lastGatePressure " + i);
            rows = Golden["lastGateStream"];
            double[] rolls = { 0, 0.25, 0.5, 0.999, 1 };
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string mode = row["mode"].Text();
                double pressure = Num(row["pressure"]);
                string where = "lastGate " + mode + " " + row["pressure"].Text();
                foreach (KeyValuePair<string, DataNode> knob in Obj(row["knobs"]).Members) // js-for-of
                    meter.Maybe(LastGateFns.LastGateStreamValue(Lg, mode, knob.Key, pressure), knob.Value, where + " " + knob.Key);
                meter.Exact(LastGateFns.LastGateAlive(Lg, mode, pressure), row["alive"], where + " alive");
                meter.Exact(LastGateFns.LastGateRung(Lg, pressure, mode), row["rung"], where + " rung");
                for (int k = 0; k < rolls.Length; k++) Assert.That(LastGateFns.LastGateRebelKind(Lg, pressure, rolls[k], mode), Is.EqualTo(OutfitsFixture.Str(row["kinds"][k])), where + " kind " + rolls[k]);
            }
            meter.Exact(LastGateFns.LastGateRung(Lg, 3.5), Golden["lastGateDefaults"]["rung"], "lastGateRung(3.5)");
            Assert.That(LastGateFns.LastGateRebelKind(Lg, 3.5, 0.4), Is.EqualTo(OutfitsFixture.Str(Golden["lastGateDefaults"]["kind"])));
            LastGateZoneBox zone = LastGateFns.LastGateZone(Lg);
            meter.Array(zone.X, Obj(Golden["lastGateZone"])["x"], "lastGateZone.x", false);
            meter.Array(zone.Z, Obj(Golden["lastGateZone"])["z"], "lastGateZone.z", false);
            rows = Golden["intoLastGateZone"];
            for (int i = 0; i < rows.Count; i++) meter.Array(LastGateFns.IntoLastGateZone(Lg, Nums(rows[i]["place"])), rows[i]["r"], "intoLastGateZone " + i, false);
            rows = Golden["lastGateDefaultPlaces"];
            for (int i = 0; i < rows.Count; i++) meter.Points(LastGateFns.LastGateDefaultPlaces(Lg, Num(rows[i]["count"]), rows[i]["rides"].Bool()), rows[i]["r"], "lastGateDefaultPlaces " + i, false);
            meter.Points(LastGateFns.LastGateDefaultPlaces(Lg, 2), Golden["lastGateDefaultPlacesDefault"], "lastGateDefaultPlaces(2)", false);
            rows = Golden["lastGateClock"];
            for (int i = 0; i < rows.Count; i++) Assert.That(LastGateFns.LastGateClock(Num(rows[i]["seconds"])), Is.EqualTo(rows[i]["r"].Text()), "lastGateClock " + rows[i]["seconds"].Text());
            meter.Done("lastgate");
        }
    }
}
