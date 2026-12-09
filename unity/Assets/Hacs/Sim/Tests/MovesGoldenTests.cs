using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// src/moves.js against the JS (Tools~/golden/moves.mjs -> Tests/Golden/moves.json): every table as leaves ("path|kind|value", doubles by their bits, -0 kept)
    /// and every function over fixed inputs. The tables are read from Sim/Data/moves.json; the golden comes from the live module, so a stale data file fails here.
    /// </summary>
    public class MovesGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("moves");
        private static readonly Moves Table = Moves.Load(Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"]);

        // ---- doubles and leaves

        /// <summary>"&lt;JS text&gt; &lt;bits&gt;" -> the bits, after checking the text parses to them on this runtime.</summary>
        private static long Bits(string f64)
        {
            string[] parts = f64.Split(' ');
            long bits = long.Parse(parts[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            Assert.That(SimFiles.Canonical(Js.ParseNumber(parts[0])), Is.EqualTo(SimFiles.Canonical(BitConverter.Int64BitsToDouble(bits))), f64);
            return SimFiles.Canonical(BitConverter.Int64BitsToDouble(bits));
        }

        private static double Double(string f64) => BitConverter.Int64BitsToDouble(Bits(f64));

        private static string Hex(double x) => SimFiles.Canonical(x).ToString("x16", CultureInfo.InvariantCulture);

        /// <summary>A golden leaf with its number turned into bits, so leaves compare as text.</summary>
        private static string Canon(string leaf)
        {
            string[] parts = leaf.Split(new[] { '|' }, 3);
            return parts.Length == 3 && parts[1] == "n" ? parts[0] + "|n|" + Bits(parts[2]).ToString("x16", CultureInfo.InvariantCulture) : leaf;
        }

        private static List<string> CanonAll(DataNode list)
        {
            var r = new List<string>();
            for (int i = 0; i < list.Count; i++) r.Add(Canon(list[i].Text()));
            r.Sort(StringComparer.Ordinal);
            return r;
        }

        private static string Key(string field) => field == "HiltText" || field == "HiltFlag" ? "hilt" : field == "JsSingle" ? "single" : char.ToLowerInvariant(field[0]) + field.Substring(1);

        /// <summary>The leaves of a typed record, as the golden writes the JS object's (any order: the list is sorted by the caller).</summary>
        private static void Leaves(object value, string path, List<string> o)
        {
            switch (value)
            {
                case double d: o.Add(path + "|n|" + Hex(d)); return;
                case string s: o.Add(path + "|s|" + s); return;
                case bool b: o.Add(path + "|b|" + (b ? "true" : "false")); return;
                case IDictionary _: throw new InvalidOperationException(path);
                // A mixed key (E1: MoveSpec.Hilt, a string or a bool): its value; undefined is an absent key.
                case JsValue j:
                    if (j.Kind == JsKind.String) Leaves(j.Text, path, o);
                    else if (j.Kind == JsKind.Bool) Leaves(j.Bool, path, o);
                    else if (j.Kind == JsKind.Number) Leaves(j.Number, path, o);
                    else if (j.Kind != JsKind.Undefined) throw new InvalidOperationException(path + ": a " + j.Kind);
                    return;
            }
            Type type = value.GetType();
            if (type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)))
            {
                var list = (IList)value;
                if (list.Count == 0) o.Add(path + "|a|[]");
                for (int i = 0; i < list.Count; i++) Leaves(list[i], path + "[" + i + "]", o);
                return;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OrderedMap<,>))
            {
                int count = 0;
                foreach (object pair in (IEnumerable)value) // js-for-of
                {
                    Type pt = pair.GetType();
                    Leaves(pt.GetProperty("Value").GetValue(pair), path + "." + pt.GetProperty("Key").GetValue(pair), o);
                    count++;
                }
                if (count == 0) o.Add(path + "|o|{}");
                return;
            }
            int before = o.Count;
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
            {
                object v = field.GetValue(value);
                // (A setter-logged field's storage, gen-shape's `Stored<Name>` (A5a-null-2b), is named by its [Js] key.)
                string key = field.Name.StartsWith("Stored", StringComparison.Ordinal) && field.GetCustomAttribute<JsAttribute>() is JsAttribute js && js.Key != null ? js.Key : Key(field.Name);
                if (v != null) Leaves(v, path + "." + key, o);
            }
            if (o.Count == before) o.Add(path + "|o|{}");
        }

        private static List<string> LeavesOf(object record)
        {
            var o = new List<string>();
            Leaves(record, "", o);
            o.Sort(StringComparer.Ordinal);
            return o;
        }

        private static void AssertLeaves(DataNode expected, object actual, string where)
        {
            List<string> want = CanonAll(expected);
            Assert.That(LeavesOf(actual), Is.EqualTo(want), where);
        }

        private static void AssertTable<T>(DataNode golden, OrderedMap<string, T> table, string name)
        {
            var keys = new List<string>();
            foreach (var m in golden.Members) keys.Add(m.Key); // js-for-of
            var have = new List<string>();
            foreach (var m in table) have.Add(m.Key); // js-for-of
            Assert.That(have, Is.EqualTo(keys), name + " keys, in order");
            foreach (var m in golden.Members) AssertLeaves(m.Value, table[m.Key], name + "." + m.Key); // js-for-of
        }

        private static List<string> Strings(DataNode list)
        {
            var r = new List<string>();
            for (int i = 0; i < list.Count; i++) r.Add(list[i].Text());
            return r;
        }

        // ---- the tables

        [Test]
        public void MovesTableEqualsTheJs() => AssertTable(Golden["moves"], Table.All, "MOVES");

        [Test]
        public void DefencesStylesAndStrategiesEqualTheJs()
        {
            AssertTable(Golden["defences"], Table.Defences, "DEFENCES");
            AssertTable(Golden["styles"], Table.Styles, "STYLES");
            AssertTable(Golden["strategies"], Table.Strategies, "STRATEGIES");
        }

        [Test]
        public void DerivedListsAreTheJsLists()
        {
            Assert.That(Table.StyleKeys, Is.EqualTo(Strings(Golden["styleKeys"])), "STYLE_KEYS");
            Assert.That(Table.CustomStyleKeys, Is.EqualTo(Strings(Golden["customStyleKeys"])), "CUSTOM_STYLE_KEYS");
            var keys = new List<string>();
            foreach (var m in Table.TapMoves) keys.Add(m.Key); // js-for-of
            var want = new List<string>();
            foreach (var m in Golden["tapMoves"].Members) want.Add(m.Key); // js-for-of
            Assert.That(keys, Is.EqualTo(want), "TAP_MOVES keys");
            foreach (var m in Golden["tapMoves"].Members) Assert.That(Table.TapMoves[m.Key], Is.EqualTo(Strings(m.Value)), "TAP_MOVES." + m.Key); // js-for-of
        }

        [Test]
        public void TapSidesAndPointRoomAreTheJs()
        {
            var leaves = new List<string>();
            TapSides t = Table.TapSides;
            Leaves(t.Lateral, ".lateral", leaves);
            Leaves(t.AngledHand, ".angledHand", leaves);
            Leaves(t.AngledIn, ".angledIn", leaves);
            Leaves(t.BackhandWindup, ".backhandWindup", leaves);
            int at = 0;
            foreach (string path in t.LimbPaths) Leaves(path, ".limbPaths{" + at++ + "}", leaves); // js-for-of
            at = 0;
            foreach (string weapon in t.NoJab) Leaves(weapon, ".noJab{" + at++ + "}", leaves); // js-for-of
            var jab = new List<string>();
            Leaves(t.Jab, ".jab", jab);
            leaves.AddRange(jab);
            leaves.Sort(StringComparer.Ordinal);
            Assert.That(leaves, Is.EqualTo(CanonAll(Golden["tapSides"])));
            Assert.That(SimFiles.Canonical(Table.PointRoomDeadFrom), Is.EqualTo(Bits(Golden["pointRoom"].Text())));
        }

        // ---- the lookups

        [Test]
        public void MovesForAndTapAttacksListTheJsNamesInOrder()
        {
            foreach (DataNode e in Golden["movesFor"].Items) Assert.That(Table.MovesFor(e["style"].Text()), Is.EqualTo(Strings(e["out"])), e.Path);
            foreach (DataNode e in Golden["tapAttacks"].Items) Assert.That(Table.TapAttacks(e["style"].Text()), Is.EqualTo(Strings(e["out"])), e.Path);
        }

        // ---- inputs

        private sealed class Body : IMoveBody
        {
            private readonly DataNode _n;
            public Body(DataNode n) { _n = n; }
            // (A pointRoomOf case gives only the fields it reads: the others are never reached.)
            private double Get(string key) => _n.Has(key) ? _n[key].Number() : 0;
            private double Length(string key) => _n.Has("lengths") && _n["lengths"].Has(key) ? _n["lengths"][key].Number() : 0;
            public double HeightM => Get("heightM");
            public double Reach => Get("reach");
            public double Ankle => Length("ankle");
            public double Shank => Length("shank");
            public double Thigh => Length("thigh");
            public double HeadRadius => Length("headRadius");
        }

        private sealed class Weapon : IMoveWeapon
        {
            private readonly DataNode _n;
            public Weapon(DataNode n) { _n = n; }
            private double? Opt(string key) => _n.Has(key) ? _n[key].Number() : (double?)null;
            public bool Ranged => _n.Has("ranged") && _n["ranged"].Bool();
            public double? StrikeFrom => Opt("strikeFrom");
            public double? Reach => Opt("reach");
            public double? Length => Opt("length");
            public bool HasHalfSword => _n.Has("halfSword");
            public double? HalfSwordAlong => _n.Has("halfSword") && _n["halfSword"].Has("along") ? _n["halfSword"]["along"].Number() : (double?)null;
        }

        private sealed class Fighter : IMoveFighter
        {
            private readonly DataNode _n;
            public Fighter(DataNode n) { _n = n; }
            public IMoveBody Body => new Body(_n["body"]);
            public IMoveWeapon HeldWeapon => _n.Has("weapon") && _n["weapon"]["held"].Bool() ? new Weapon(_n["weapon"]["spec"]) : null;
        }

        private static IMoveBody BodyAt(int i) => new Body(Golden["strikeInputs"]["bodies"][i]);

        private static KickForm FormAt(int i)
        {
            DataNode n = Golden["strikeInputs"]["forms"][i];
            if (n.IsNull) return null;
            return new KickForm
            {
                Ceiling = n.Has("ceiling") ? n["ceiling"].Number() : (double?)null,
                KneeCeiling = n.Has("kneeCeiling") ? n["kneeCeiling"].Number() : (double?)null,
                Chamber = n.Has("chamber") ? n["chamber"].Number() : (double?)null,
            };
        }

        // ---- the functions

        [Test]
        public void StrikeTargetsAreTheJsTargetsBitForBit()
        {
            DataNode input = Golden["strikeInputs"];
            foreach (DataNode row in Golden["strikeTargets"].Items)
            {
                string[] f = row.Text().Split(new[] { '|' }, 7);
                MoveSpec move;
                if (f[0].Contains("/"))
                {
                    string[] s = f[0].Split('/');
                    move = new MoveSpec { Limb = s[0], Path = s[1], Reach = s[2] == "-" ? null : s[2], Windup = s[3] == "-" ? (double?)null : Double(s[3]) };
                }
                else move = Table.All[f[0]];
                DataNode aimNode = input["aims"][int.Parse(f[2], CultureInfo.InvariantCulture)];
                double[] aim = { Double(aimNode[0].Text()), Double(aimNode[1].Text()), Double(aimNode[2].Text()) };
                OrderedMap<string, double[]> got = Moves.StrikeTargets(move, Double(f[1]), aim, BodyAt(int.Parse(f[3], CultureInfo.InvariantCulture)), Double(input["follows"][int.Parse(f[5], CultureInfo.InvariantCulture)].Text()), FormAt(int.Parse(f[4], CultureInfo.InvariantCulture)));
                var want = new List<string>();
                if (f[6].Length > 0)
                    foreach (string part in f[6].Split(';'))
                    {
                        string[] kv = part.Split('=');
                        string[] xyz = kv[1].Split(',');
                        want.Add(kv[0] + "=" + Bits(xyz[0]).ToString("x16", CultureInfo.InvariantCulture) + "," + Bits(xyz[1]).ToString("x16", CultureInfo.InvariantCulture) + "," + Bits(xyz[2]).ToString("x16", CultureInfo.InvariantCulture));
                    }
                var have = new List<string>();
                foreach (var m in got) have.Add(m.Key + "=" + Hex(m.Value[0]) + "," + Hex(m.Value[1]) + "," + Hex(m.Value[2])); // js-for-of
                Assert.That(have, Is.EqualTo(want), row.Text());
            }
        }

        [Test]
        public void MoveRangeIsTheJsRangeBitForBit()
        {
            DataNode input = Golden["rangeInputs"];
            foreach (DataNode row in Golden["moveRange"].Items)
            {
                string[] f = row.Text().Split(new[] { '|' }, 4);
                MoveSpec move = f[0][0] == '#' ? MoveSpec.Read(input["moves"][int.Parse(f[0].Substring(1), CultureInfo.InvariantCulture)]) : Table.All[f[0]];
                DataNode w = input["weapons"][int.Parse(f[1], CultureInfo.InvariantCulture)];
                double got = Moves.MoveRange(move, BodyAt(int.Parse(f[2], CultureInfo.InvariantCulture)), w.IsNull ? null : new Weapon(w));
                Assert.That(SimFiles.Canonical(got), Is.EqualTo(Bits(f[3])), row.Text());
            }
        }

        [Test]
        public void BlowSideIsTheJsSide()
        {
            DataNode inputs = Golden["blowSideInputs"];
            foreach (DataNode row in Golden["blowSide"].Items)
            {
                string[] f = row.Text().Split(new[] { '|' }, 2);
                MoveSpec spec = f[0] == "null" || f[0] == "undefined" ? null : f[0][0] == '#' ? MoveSpec.Read(inputs[int.Parse(f[0].Substring(1), CultureInfo.InvariantCulture)]) : Table.All[f[0]];
                Assert.That(SimFiles.Canonical(Table.BlowSide(spec)), Is.EqualTo(Bits(f[1])), row.Text());
            }
        }

        [Test]
        public void PointRoomOfIsTheJsDistanceOrNull()
        {
            for (int i = 0; i < Golden["pointRoomOf"].Count; i++)
            {
                DataNode input = Golden["pointRoomInputs"][i];
                string want = Golden["pointRoomOf"][i].Text();
                double? got = Table.PointRoomOf(new Fighter(input["fighter"]), new Fighter(input["man"]));
                if (want == "null") Assert.That(got, Is.Null, "case " + i);
                else Assert.That(SimFiles.Canonical(got.Value), Is.EqualTo(Bits(want)), "case " + i);
            }
        }

        [Test]
        public void MirroredMovesAreTheJsMoves()
        {
            foreach (DataNode e in Golden["mirrored"].Items)
                AssertLeaves(e["out"], Moves.Mirrored(Table.All[e["base"].Text()], MoveSpec.Read(e["change"])), e.Path);
        }

        [Test]
        public void TapMirrorAndTapAngledAreTheJsMoves()
        {
            foreach (var m in Golden["tapMirror"].Members) // js-for-of
            {
                if (m.Value.Count == 1 && m.Value[0].Text() == "throws") { Assert.That(() => Table.TapMirror(m.Key, Table.All[m.Key]), Throws.Exception, m.Key); continue; }
                AssertLeaves(m.Value, Table.TapMirror(m.Key, Table.All[m.Key]), "tapMirror " + m.Key);
            }
            foreach (var m in Golden["tapAngled"].Members) // js-for-of
            {
                string[] f = m.Key.Split('/');
                AssertLeaves(m.Value, Table.TapAngled(f[0], Table.All[f[0]], double.Parse(f[1], CultureInfo.InvariantCulture)), "tapAngled " + m.Key);
            }
        }

        [Test]
        public void TapFellowsIsTheJsMatrix()
        {
            DataNode names = Golden["fellowNames"];
            for (int a = 0; a < names.Count; a++)
            {
                string row = Golden["tapFellows"][a].Text();
                for (int b = 0; b < names.Count; b++)
                {
                    char got;
                    try { got = Table.TapFellows(Table.All[names[a].Text()], Table.All[names[b].Text()]) ? '1' : '0'; }
                    catch (NullReferenceException) { got = 'x'; }
                    Assert.That(got, Is.EqualTo(row[b]), names[a].Text() + " / " + names[b].Text());
                }
            }
        }
    }
}
