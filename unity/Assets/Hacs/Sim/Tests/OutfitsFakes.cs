using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What the outfits.js tests share (slice C6b.2): the tables and moves (WeaponsFixture's), one world's outfits memos, the golden's decoding and its
    /// generic comparison (Tools~/golden/outfits-fns.mjs: a number f64, undefined {"u":0}, a fresh object {"o":{...}}, an object handed out by
    /// reference {"=":"name"}, resolved here against the same tables and memo and compared by ReferenceEquals).
    /// </summary>
    internal static class OutfitsFixture
    {
        public static Tables T => WeaponsFixture.T;
        public static Moves M => WeaponsFixture.M;

        /// <summary>One world's memos (world.Memo.Outfits), shared by every golden comparison so the names "spec:..", "arm:.." resolve to the objects handed out.</summary>
        public static readonly OutfitsMemo Memo = new OutfitsMemo();

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        public static bool IsNumber(DataNode n) => n.IsString && F64.IsMatch(n.Text());

        public static bool IsUndefined(DataNode n) => n.IsObject && n.Has("u");

        /// <summary>A golden value as a JsRecord holds it: a number boxed, undefined JsUndefined.Value, a fresh object a JsRecord, an array typed by its elements.</summary>
        public static object Decode(DataNode n)
        {
            if (n.IsNull) return null;
            if (n.IsBool) return n.Bool();
            if (IsNumber(n)) return SimFiles.Double(n);
            if (n.IsString) return n.Text();
            if (n.IsArray)
            {
                var items = new object[n.Count];
                bool strings = true, numbers = true;
                for (int i = 0; i < items.Length; i++)
                {
                    items[i] = Decode(n[i]);
                    strings &= items[i] is string;
                    numbers &= items[i] is double;
                }
                if (items.Length > 0 && strings) return Array.ConvertAll(items, x => (string)x);
                if (items.Length > 0 && numbers) return Array.ConvertAll(items, x => (double)x);
                return items;
            }
            if (IsUndefined(n)) return JsUndefined.Value;
            if (n.Has("=")) return Resolve(n["="].Text());
            var record = new JsRecord();
            foreach (KeyValuePair<string, DataNode> member in n["o"].Members) record.Set(member.Key, Decode(member.Value)); // js-for-of
            return record;
        }

        /// <summary>A golden string argument: undefined and null are null.</summary>
        public static string Str(DataNode n) => n.IsNull || IsUndefined(n) ? null : n.Text();

        // ---- names --------------------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, object> Named = new Dictionary<string, object>();

        private static object Root(string name)
        {
            OutfitsTables o = T.Outfits;
            OutfitSetsTables s = T.OutfitSets;
            switch (name)
            {
                case "OUTFITS": return o.Outfits;
                case "HELMETS": return o.Helmets;
                case "UNDER_ARMOUR": return o.UnderArmour;
                case "HAND_COVERS": return o.HandCovers;
                case "FOOT_COVERS": return o.FootCovers;
                case "MOVEMENT": return o.Movement;
                case "HEADGEAR": return o.Headgear;
                case "FACTIONS": return o.Factions;
                case "ARMOUR_METALS": return o.ArmourMetals;
                case "STEEL_FINISHES": return o.SteelFinishes;
                case "ARMOUR_DECOR": return o.ArmourDecor;
                case "RAGS": return o.Rags;
                case "ARM_SLOT": return o.ArmSlot;
                case "ARMOUR_TIERS": return o.ArmourTiers;
                case "OUTFIT_KEYS": return o.OutfitKeys;
                case "PICKABLE_OUTFIT_KEYS": return o.PickableOutfitKeys;
                case "FACTION_KEYS": return o.FactionKeys;
                case "CLOTH_COLORS": return o.ClothColors;
                case "OUTFIT_SETS": return s.OutfitSets;
                case "OUTFIT_BLURBS": return s.OutfitBlurbs;
                case "HELM_NAMES": return s.HelmNames;
                case "ARM_NAMES": return s.ArmNames;
                case "helmChoices": return Outfits.HelmChoices(T, Memo);
                case "armChoices": return Outfits.ArmChoices(T, Memo);
                case "NO_HELMET": return Memo.NoHelmet;
                case "NO_ARMS": return Outfits.NoArms(T, Memo);
            }
            if (name.StartsWith("sets:")) return Outfits.OutfitSets(T, Memo, name.Substring(5));
            int slash = name.IndexOf('/');
            if (name.StartsWith("spec:")) return Outfits.SetSpec(T, Memo, name.Substring(5, slash - 5), name.Substring(slash + 1));
            if (name.StartsWith("arm:")) return Outfits.ArmPieceOf(T, Memo, name.Substring(4, slash - 4), int.Parse(name.Substring(slash + 1)));
            throw new ArgumentException("no root " + name);
        }

        /// <summary>The object a golden name stands for: a table's own (its path from the exported table) or a memo's.</summary>
        public static object Resolve(string name)
        {
            lock (Named)
            {
                if (Named.TryGetValue(name, out object known)) return known;
                string[] parts = name.Split('/');
                int first = parts[0].StartsWith("spec:") || parts[0].StartsWith("arm:") ? 2 : 1;
                object at = Root(string.Join("/", parts, 0, first));
                for (int i = first; i < parts.Length; i++) at = Step(at, parts[i], name);
                Named[name] = at;
                return at;
            }
        }

        private static object Step(object at, string key, string name)
        {
            switch (at)
            {
                case TableRecord record:
                    Assert.That(record.Has(key), Is.True, name + ": no key " + key);
                    return record.Get(key);
                case Array array: return array.GetValue(int.Parse(key));
                case DataNode node: return node.IsArray ? node[int.Parse(key)] : node[key];
                default: throw new ArgumentException(name + ": cannot step into " + (at?.GetType().Name ?? "null") + " by " + key);
            }
        }

        // ---- comparing ---------------------------------------------------------------------------------------------------------------------

        /// <summary>How many numbers a tolerant comparison met and how many came out bit-identical.</summary>
        public sealed class KitTally
        {
            public int Compared;
            public int Identical;
        }

        /// <summary>
        /// Whether `actual` is what the JS returned: by reference for a name; key by key in order for a fresh object (which must be a fresh one here too:
        /// a JsRecord, or a data node of ARMOR_KINDS); element by element for an array; numbers by bits, or within 1e-9 (relative, floor 1e-12) with a tally.
        /// </summary>
        public static void Match(object actual, DataNode expected, string where, KitTally tolerant = null)
        {
            if (actual is JsValue value) actual = value.Kind == JsKind.Undefined ? JsUndefined.Value : TableRead.Unwrap(value);
            // (A data node's scalar, ARMOR_KINDS's, as its value.)
            if (actual is DataNode scalar && !scalar.IsArray && !scalar.IsObject)
                actual = scalar.IsNull ? null : scalar.IsBool ? scalar.Bool() : scalar.IsNumber ? scalar.Number() : (object)scalar.Text();
            if (expected.IsNull)
            {
                Assert.That(actual, Is.Null, where + ": expected null");
                return;
            }
            if (IsUndefined(expected))
            {
                Assert.That(actual, Is.SameAs(JsUndefined.Value), where + ": expected undefined");
                return;
            }
            if (expected.IsBool)
            {
                Assert.That(actual, Is.EqualTo(expected.Bool()), where);
                return;
            }
            if (IsNumber(expected))
            {
                double want = SimFiles.Double(expected);
                double got;
                if (actual is DataNode n) got = n.Number();
                else
                {
                    Assert.That(actual, Is.InstanceOf<double>(), where + ": expected the number " + expected.Text());
                    got = (double)actual;
                }
                if (tolerant == null)
                {
                    Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                    return;
                }
                tolerant.Compared++;
                if (SimFiles.Canonical(got) == SimFiles.Canonical(want)) { tolerant.Identical++; return; }
                Assert.That(double.IsNaN(got) || double.IsInfinity(got) || double.IsNaN(want) || double.IsInfinity(want), Is.False, where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                double scale = Math.Max(Math.Abs(got), Math.Abs(want));
                Assert.That(Math.Abs(got - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                return;
            }
            if (expected.IsString)
            {
                string got = actual is DataNode n ? n.Text() : actual as string;
                Assert.That(got, Is.EqualTo(expected.Text()), where);
                return;
            }
            if (expected.IsArray)
            {
                if (actual is DataNode node)
                {
                    Assert.That(node.IsArray, Is.True, where + ": expected an array");
                    Assert.That(node.Count, Is.EqualTo(expected.Count), where + ": length");
                    for (int i = 0; i < node.Count; i++) Match(node[i], expected[i], where + "[" + i + "]", tolerant);
                    return;
                }
                Assert.That(actual, Is.InstanceOf<Array>(), where + ": expected an array, got " + (actual?.GetType().Name ?? "null"));
                var array = (Array)actual;
                Assert.That(array.Length, Is.EqualTo(expected.Count), where + ": length");
                for (int i = 0; i < array.Length; i++) Match(array.GetValue(i), expected[i], where + "[" + i + "]", tolerant);
                return;
            }
            if (expected.Has("="))
            {
                string name = expected["="].Text();
                Assert.That(ReferenceEquals(actual, Resolve(name)), Is.True, where + ": expected the object " + name + " itself, got " + Show(actual));
                return;
            }
            DataNode fresh = expected["o"];
            if (actual is DataNode data)
            {
                Assert.That(data.IsObject, Is.True, where + ": expected an object");
                foreach (KeyValuePair<string, DataNode> member in fresh.Members) Match(data[member.Key], member.Value, where + "." + member.Key, tolerant); // js-for-of
                Assert.That(data.Count, Is.EqualTo(fresh.Count), where + ": keys");
                return;
            }
            Assert.That(actual, Is.InstanceOf<JsRecord>(), where + ": the JS made a fresh object here, got " + Show(actual));
            var record = (TableRecord)actual;
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in fresh.Members) keys.Add(member.Key); // js-for-of
            Assert.That(string.Join(",", record.Keys), Is.EqualTo(string.Join(",", keys)), where + ": keys in order");
            foreach (KeyValuePair<string, DataNode> member in fresh.Members) // js-for-of
                Match(record.IsUndefined(member.Key) ? JsUndefined.Value : record.Get(member.Key), member.Value, where + "." + member.Key, tolerant);
        }

        private static string Show(object x) => x == null ? "null" : x is TableRecord r ? x.GetType().Name + "{" + string.Join(",", r.Keys) + "}" : x.GetType().Name;

        /// <summary>A golden result `{ r }` or `{ threw }`: the call's value compared, or the call made to throw.</summary>
        public static void Expect(Func<object> call, DataNode row, string where, KitTally tolerant = null)
        {
            if (row.Has("threw"))
            {
                Assert.That(() => call(), Throws.Exception, where + ": the JS threw " + row["threw"].Text());
                return;
            }
            Match(call(), row["r"], where, tolerant);
        }

        public static void Report(string group, KitTally tally) =>
            TestContext.Out.WriteLine(group + ": " + tally.Compared + " values at 1e-9, " + tally.Identical + " bit-identical");
    }

    /// <summary>A man's inputs as outfits.js and loadout.js read them, from a golden's plain object (outfits-fns.mjs inputs).</summary>
    internal sealed class OutfitInputs : IOutfitInputs
    {
        public OutfitChoice Outfit { get; set; }
        public string Faction { get; set; }
        public string Sex { get; set; }
        public double? HeightCm { get; set; }
        public string Sidearm { get; set; }
        public JsValue Throwable { get; set; } = JsValue.Undefined;
        public JsValue Pistol { get; set; } = JsValue.Undefined;
        public bool EndlessAmmo { get; set; }
        public JsValue Gloves { get; set; } = JsValue.Undefined;
        public string Style { get; set; }
        public string RideWith { get; set; }
        public bool Mounted { get; set; }
        public string ArmsSecond { get; set; }
        public string ArmsThird { get; set; }

        public ILoadoutInputs WithOutfitKind(string kind) =>
            new LoadoutInputs { Style = Style, OutfitKind = kind, RideWith = RideWith, Mounted = Mounted, ArmsSecond = ArmsSecond, ArmsThird = ArmsThird, Sidearm = Sidearm };

        private static JsValue Value(object x)
        {
            switch (x)
            {
                case JsUndefined _: return JsValue.Undefined;
                case null: return JsValue.Null;
                case bool b: return JsValue.Of(b);
                case double d: return JsValue.Of(d);
                case string s: return JsValue.Of(s);
                default: return JsValue.OfObject(x);
            }
        }

        /// <summary>The inputs a golden writes (null for undefined).</summary>
        public static OutfitInputs From(DataNode n)
        {
            object decoded = OutfitsFixture.Decode(n);
            if (decoded is JsUndefined) return null;
            var inputs = (TableRecord)decoded;
            TableRecord arms = JsObj.Rec(inputs, "arms");
            TableRecord outfit = JsObj.Rec(inputs, "outfit");
            return new OutfitInputs
            {
                Outfit = outfit == null ? null : OutfitChoice.From(outfit),
                Faction = JsObj.Str(inputs, "faction"),
                Sex = JsObj.Str(inputs, "sex"),
                HeightCm = JsObj.Num(inputs, "heightCm"),
                Sidearm = JsObj.Str(inputs, "sidearm"),
                Throwable = Value(JsObj.Raw(inputs, "throwable")),
                Pistol = Value(JsObj.Raw(inputs, "pistol")),
                EndlessAmmo = JsObj.Truthy(inputs, "endlessAmmo"),
                Gloves = Value(JsObj.Raw(inputs, "gloves")),
                Style = JsObj.Str(inputs, "style"),
                RideWith = JsObj.Str(inputs, "rideWith"),
                Mounted = JsObj.Truthy(inputs, "mounted"),
                ArmsSecond = JsObj.Str(arms, "second"),
                ArmsThird = JsObj.Str(arms, "third"),
            };
        }
    }
}
