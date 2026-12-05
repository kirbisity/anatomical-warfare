using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What the outfits.js tests share (slice C6b.2): the tables and moves (WeaponsFixture's), one world's memos, the golden's inputs and its
    /// generic comparison (Tools~/golden/outfits-fns.mjs: a number f64, undefined {"u":0}, a fresh object {"o":{...}}, an object handed out by
    /// reference {"=":"name"}, resolved here against the same tables and memos and compared by ReferenceEquals).
    /// A fresh object ({"o"}) must be one the C# made for this result: not any object of the tables or of the world's memos (by reference), and
    /// not one an earlier result handed out (a memo's object handed out where the source makes a copy fails here).
    /// </summary>
    internal static class OutfitsFixture
    {
        public static Tables T => WeaponsFixture.T;
        public static Moves M => WeaponsFixture.M;

        /// <summary>One world's memos (world.Memo), shared by every golden comparison so the names "spec:..", "arm:.." resolve to the objects handed out.</summary>
        public static readonly MemoTables Memo = new MemoTables();

        /// <summary>What a C# value is where the JS's is undefined (a key holding undefined, firstDesignOf's undefined, a JsValue.Undefined).</summary>
        public static readonly object Undefined = new object();

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        public static bool IsNumber(DataNode n) => n.IsString && F64.IsMatch(n.Text());

        public static bool IsUndefined(DataNode n) => n.IsObject && n.Has("u");

        /// <summary>A golden string argument: undefined and null are null.</summary>
        public static string Str(DataNode n) => n.IsNull || IsUndefined(n) ? null : n.Text();

        /// <summary>A golden scalar as JsWith/JsLiteral take it: a number boxed, a string, a bool, null; undefined JsValue.Undefined.</summary>
        public static object Scalar(DataNode n)
        {
            if (n.IsNull) return null;
            if (IsUndefined(n)) return JsValue.Undefined;
            if (n.IsBool) return n.Bool();
            if (IsNumber(n)) return SimFiles.Double(n);
            if (n.IsString) return n.Text();
            throw new ArgumentException(n.Path + ": not a scalar");
        }

        /// <summary>A golden scalar as a JsValue.</summary>
        public static JsValue ValueOf(DataNode n)
        {
            object x = Scalar(n);
            switch (x)
            {
                case null: return JsValue.Null;
                case JsValue v: return v;
                case bool b: return JsValue.Of(b);
                case double d: return JsValue.Of(d);
                default: return JsValue.Of((string)x);
            }
        }

        /// <summary>The entries of a golden fresh object of scalars, for a class's JsLiteral.</summary>
        public static (string Key, object Value)[] Entries(DataNode o)
        {
            var entries = new List<(string Key, object Value)>();
            foreach (KeyValuePair<string, DataNode> member in o["o"].Members) entries.Add((member.Key, Scalar(member.Value))); // js-for-of
            return entries.ToArray();
        }

        /// <summary>A golden value as plain JSON (for a table class's own reader): numbers by their JS text.</summary>
        public static string PlainJson(DataNode n)
        {
            var text = new StringBuilder();
            WritePlain(text, n);
            return text.ToString();
        }

        private static void WritePlain(StringBuilder text, DataNode n)
        {
            if (n.IsNull) { text.Append("null"); return; }
            if (n.IsBool) { text.Append(n.Bool() ? "true" : "false"); return; }
            if (IsNumber(n)) { text.Append(n.Text().Split(' ')[0]); return; }
            if (n.IsString) { text.Append('"').Append(n.Text().Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"'); return; }
            if (n.IsArray)
            {
                text.Append('[');
                for (int i = 0; i < n.Count; i++)
                {
                    if (i > 0) text.Append(',');
                    WritePlain(text, n[i]);
                }
                text.Append(']');
                return;
            }
            Assert.That(n.Has("o"), Is.True, n.Path + ": an object by reference where plain data was expected");
            text.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, DataNode> member in n["o"].Members) // js-for-of
            {
                if (IsUndefined(member.Value)) continue;
                if (!first) text.Append(',');
                first = false;
                text.Append('"').Append(member.Key).Append("\":");
                WritePlain(text, member.Value);
            }
            text.Append('}');
        }

        /// <summary>A golden object read by a table class's own reader (TableLinks of none).</summary>
        public static DataNode Plain(DataNode n) => Data.Parse("{\"version\":1,\"value\":" + PlainJson(n) + "}", n.Path)["value"];

        /// <summary>`inputs.outfit` from the golden (null for undefined or null).</summary>
        public static OutfitChoice OutfitOf(DataNode n)
        {
            if (n.IsNull || IsUndefined(n)) return null;
            var outfit = new OutfitChoice();
            foreach (KeyValuePair<string, DataNode> member in n["o"].Members) // js-for-of
            {
                DataNode v = member.Value;
                bool nullish = v.IsNull || IsUndefined(v);
                switch (member.Key)
                {
                    case "helm":
                    case "arms":
                        outfit.Put(member.Key, nullish ? Scalar(v) : new KitRef(v["o"].Has("kind") ? Str(v["o"]["kind"]) : null, v["o"].Has("design") ? SimFiles.Double(v["o"]["design"]) : (double?)null));
                        break;
                    case "paint":
                        outfit.Put("paint", nullish ? Scalar(v) : TableMap<string>.Read(Plain(v), new TableLinks(), (e, l) => e.IsNull ? null : e.Text()));
                        break;
                    case "tear": outfit.Put("tear", nullish ? Scalar(v) : BodyOutfitTear.JsLiteral(Entries(v))); break;
                    case "colors": outfit.Put("colors", nullish ? Scalar(v) : BodyOutfitColors.JsLiteral(Entries(v))); break;
                    case "badge": outfit.Put("badge", nullish ? Scalar(v) : BodyOutfitBadge.Read(Plain(v), new TableLinks())); break;
                    case "tint": outfit.Put("tint", nullish ? Scalar(v) : BodyOutfitTint.Read(Plain(v), new TableLinks())); break;
                    case "crest": outfit.Put("crest", nullish ? Scalar(v) : BodyOutfitCrest.Read(Plain(v), new TableLinks())); break;
                    default: outfit.Put(member.Key, Scalar(v)); break;
                }
            }
            return outfit;
        }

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
                case "NO_HELMET": return Memo.Outfits.NoHelmet;
                case "NO_ARMS": return Outfits.NoArms(T, Memo);
                case "NO_PROTECTION": return Memo.Outfits.NoProtection;
            }
            if (name.StartsWith("sets:")) return Outfits.OutfitSets(T, Memo, name.Substring(5));
            int slash = name.IndexOf('/');
            if (name.StartsWith("spec:")) return Outfits.SetSpec(T, Memo, name.Substring(5, slash - 5), name.Substring(slash + 1));
            if (name.StartsWith("arm:")) return Outfits.ArmPieceOf(T, Memo, name.Substring(4, slash - 4), int.Parse(name.Substring(slash + 1)));
            throw new ArgumentException("no root " + name);
        }

        /// <summary>
        /// The object a golden name stands for: a table's own (its path from the exported table) or a memo's. An OUTFIT_SETS patch's helmet or gaps
        /// is the spec's own kind made of it once per world (Outfits.HelmetOfPatch, GapsOfPatch: INTERIM, the patch types are gen-outfitsets').
        /// </summary>
        public static object Resolve(string name)
        {
            lock (Named)
            {
                if (Named.TryGetValue(name, out object known)) return known;
                string[] parts = name.Split('/');
                int first = parts[0].StartsWith("spec:") || parts[0].StartsWith("arm:") ? 2 : 1;
                object at = Root(string.Join("/", parts, 0, first));
                for (int i = first; i < parts.Length; i++) at = Step(at, parts[i], name);
                if (at is OutfitSetPatchHelmet helmet) at = Outfits.HelmetOfPatch(Memo, helmet);
                else if (at is OutfitSetPatchGaps gaps) at = Outfits.GapsOfPatch(Memo, gaps);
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
                case IList list: return list[int.Parse(key)];
                case DataNode node: return node.IsArray ? node[int.Parse(key)] : node[key];
                default: throw new ArgumentException(name + ": cannot step into " + (at?.GetType().Name ?? "null") + " by " + key);
            }
        }

        // ---- the objects of the tables and the memos ----------------------------------------------------------------------------------------

        private static HashSet<object> _shared;

        /// <summary>Every object (record, list) of the tables the golden names and of the world's memos the golden dumps, by reference.</summary>
        private static HashSet<object> Shared()
        {
            lock (Named)
            {
                if (_shared != null) return _shared;
                var shared = new HashSet<object>(new ReferenceComparer());
                string[] roots =
                {
                    "OUTFITS", "HELMETS", "UNDER_ARMOUR", "HAND_COVERS", "FOOT_COVERS", "MOVEMENT", "HEADGEAR", "FACTIONS", "ARMOUR_METALS", "STEEL_FINISHES",
                    "ARMOUR_DECOR", "RAGS", "ARM_SLOT", "ARMOUR_TIERS", "OUTFIT_KEYS", "PICKABLE_OUTFIT_KEYS", "FACTION_KEYS", "CLOTH_COLORS", "OUTFIT_SETS",
                    "OUTFIT_BLURBS", "HELM_NAMES", "ARM_NAMES",
                };
                for (int i = 0; i < roots.Length; i++) Walk(Root(roots[i]), shared);
                DataNode memo = SimFiles.Golden("outfits-fns")["memo"];
                for (int i = 0; i < memo.Count; i++) Walk(Resolve(memo[i]["name"].Text()), shared);
                _shared = shared;
                return shared;
            }
        }

        private static void Walk(object x, HashSet<object> seen)
        {
            if (x is JsValue v) x = v.Object;
            if (x == null || x is string || x is DataNode || x.GetType().IsValueType || !seen.Add(x)) return;
            if (x is TableRecord record)
            {
                for (int i = 0; i < record.Keys.Count; i++) Walk(record.Get(record.Keys[i]), seen);
                return;
            }
            if (x is IList list)
            {
                for (int i = 0; i < list.Count; i++) Walk(list[i], seen);
            }
        }

        /// <summary>The fresh objects of the results compared so far (each made for its own result: two results never share one).</summary>
        private static readonly HashSet<object> FreshSeen = new HashSet<object>(new ReferenceComparer());

        /// <summary>The expected keys the C# classes cannot hold (C6b.2 report): `cover.arms` (gen-shape's Cover), `look.armor.arms` (gen-outfits' OutfitDesignArmor).</summary>
        public static int KnownGaps;

        // ---- comparing ---------------------------------------------------------------------------------------------------------------------

        /// <summary>How many numbers a tolerant comparison met and how many came out bit-identical.</summary>
        public sealed class KitTally
        {
            public int Compared;
            public int Identical;
        }

        /// <summary>What one comparison collects: the fresh objects of this result, and whether a memo's own contents are being compared (no identity rule).</summary>
        private sealed class Compare
        {
            public readonly HashSet<object> Fresh = new HashSet<object>(new ReferenceComparer());
            public bool MemoDump;
            public KitTally Tolerant;
        }

        /// <summary>
        /// Whether `actual` is what the JS returned: by reference for a name; key by key in order for a fresh object (made for this result: see the
        /// class); element by element for an array; numbers by bits, or within 1e-9 (relative, floor 1e-12) with a tally.
        /// </summary>
        public static void Match(object actual, DataNode expected, string where, KitTally tolerant = null) => MatchResult(actual, expected, where, tolerant, false);

        /// <summary>A memo's own contents (the golden's `memo`): compared by value, the objects in them by the same rules but for freshness.</summary>
        public static void MatchMemo(object actual, DataNode expected, string where, KitTally tolerant) => MatchResult(actual, expected, where, tolerant, true);

        private static void MatchResult(object actual, DataNode expected, string where, KitTally tolerant, bool memoDump)
        {
            var compare = new Compare { MemoDump = memoDump, Tolerant = tolerant };
            Match(actual, expected, where, compare);
            if (memoDump) return;
            foreach (object made in compare.Fresh) // js-for-of
                Assert.That(FreshSeen.Contains(made), Is.False, where + ": a fresh " + made.GetType().Name + " that an earlier result handed out too (a memo's or a shared object where the JS makes a new one)");
            foreach (object made in compare.Fresh) FreshSeen.Add(made); // js-for-of
        }

        private static object Plain(object actual)
        {
            if (actual is JsValue value) return value.Kind == JsKind.Undefined ? Undefined : value.Kind == JsKind.Null ? null : TableRead.Unwrap(value);
            // (A data node's scalar, ARMOR_KINDS's, as its value.)
            if (actual is DataNode scalar && !scalar.IsArray && !scalar.IsObject)
                return scalar.IsNull ? null : scalar.IsBool ? scalar.Bool() : scalar.IsNumber ? scalar.Number() : (object)scalar.Text();
            return actual;
        }

        private static void Match(object actual, DataNode expected, string where, Compare compare)
        {
            actual = Plain(actual);
            if (expected.IsNull)
            {
                Assert.That(actual, Is.Null, where + ": expected null");
                return;
            }
            if (IsUndefined(expected))
            {
                Assert.That(actual, Is.SameAs(Undefined), where + ": expected undefined");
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
                Assert.That(actual, Is.InstanceOf<double>(), where + ": expected the number " + expected.Text());
                double got = (double)actual;
                if (compare.Tolerant == null)
                {
                    Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                    return;
                }
                compare.Tolerant.Compared++;
                if (SimFiles.Canonical(got) == SimFiles.Canonical(want)) { compare.Tolerant.Identical++; return; }
                Assert.That(double.IsNaN(got) || double.IsInfinity(got) || double.IsNaN(want) || double.IsInfinity(want), Is.False, where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                double scale = Math.Max(Math.Abs(got), Math.Abs(want));
                Assert.That(Math.Abs(got - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                return;
            }
            if (expected.IsString)
            {
                Assert.That(actual as string, Is.EqualTo(expected.Text()), where);
                return;
            }
            if (expected.IsArray)
            {
                if (actual is DataNode node)
                {
                    Assert.That(node.IsArray, Is.True, where + ": expected an array");
                    Assert.That(node.Count, Is.EqualTo(expected.Count), where + ": length");
                    for (int i = 0; i < node.Count; i++) Match(node[i], expected[i], where + "[" + i + "]", compare);
                    return;
                }
                Assert.That(actual, Is.InstanceOf<IList>(), where + ": expected an array, got " + Show(actual));
                var list = (IList)actual;
                Assert.That(list.Count, Is.EqualTo(expected.Count), where + ": length");
                if (!compare.MemoDump && list.Count > 0)
                    Assert.That(Shared().Contains(list), Is.False, where + ": the JS made a new array here, the C# handed out a table's or a memo's");
                for (int i = 0; i < list.Count; i++) Match(list[i], expected[i], where + "[" + i + "]", compare);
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
                foreach (KeyValuePair<string, DataNode> member in fresh.Members) Match(data[member.Key], member.Value, where + "." + member.Key, compare); // js-for-of
                Assert.That(data.Count, Is.EqualTo(fresh.Count), where + ": keys");
                return;
            }
            Assert.That(actual, Is.Not.Null, where + ": expected an object");
            Assert.That(actual is string || actual is double || actual is bool || actual is IList, Is.False, where + ": expected an object, got " + Show(actual));
            if (!compare.MemoDump)
            {
                Assert.That(Shared().Contains(actual), Is.False, where + ": the JS made a new object here, the C# handed out a table's or a memo's (" + Show(actual) + ")");
                compare.Fresh.Add(actual);
            }
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in fresh.Members) keys.Add(member.Key); // js-for-of
            List<string> own = KeysOf(actual);
            // (Known gaps: a key the class cannot hold.)
            if ((actual is OutfitDesignArmor || actual is Cover) && keys.Contains("arms") && !own.Contains("arms"))
            {
                keys.Remove("arms");
                KnownGaps++;
            }
            Assert.That(string.Join(",", own), Is.EqualTo(string.Join(",", keys)), where + ": keys in order (" + actual.GetType().Name + ")");
            for (int i = 0; i < keys.Count; i++) Match(ValueAt(actual, keys[i]), fresh[keys[i]], where + "." + keys[i], compare);
        }

        /// <summary>Object.keys of a C# object: a record's own; a state class's [JsKeys] (all of them: its fields are always set).</summary>
        private static List<string> KeysOf(object actual)
        {
            if (actual is TableRecord record) return new List<string>(record.Keys);
            var order = (JsKeysAttribute)Attribute.GetCustomAttribute(actual.GetType(), typeof(JsKeysAttribute));
            Assert.That(order, Is.Not.Null, actual.GetType().Name + ": neither a record nor a state class");
            return new List<string>(order.Keys.Split(','));
        }

        private static object ValueAt(object actual, string key)
        {
            if (actual is TableRecord record) return record.IsUndefined(key) ? Undefined : record.Get(key);
            FieldInfo[] fields = actual.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                var js = (JsAttribute)Attribute.GetCustomAttribute(fields[i], typeof(JsAttribute));
                string name = js?.Key ?? char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1);
                if (name == key) return fields[i].GetValue(actual);
            }
            throw new ArgumentException(actual.GetType().Name + " has no field for " + key);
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

        private static bool Truthy(JsValue v) =>
            v.Kind == JsKind.Bool ? v.Bool : v.Kind == JsKind.Number ? v.Number != 0 && !double.IsNaN(v.Number) : v.Kind == JsKind.String ? v.Text.Length > 0 : v.Kind == JsKind.Object;

        /// <summary>The inputs a golden writes (null for undefined).</summary>
        public static OutfitInputs From(DataNode n)
        {
            if (OutfitsFixture.IsUndefined(n)) return null;
            DataNode o = n["o"];
            JsValue At(string key) => o.Has(key) ? (o[key].IsObject && !OutfitsFixture.IsUndefined(o[key]) ? JsValue.OfObject(o[key]) : OutfitsFixture.ValueOf(o[key])) : JsValue.Undefined;
            string Text(string key) => At(key).Kind == JsKind.String ? At(key).Text : null;
            DataNode arms = o.Has("arms") && o["arms"].IsObject && o["arms"].Has("o") ? o["arms"]["o"] : null;
            return new OutfitInputs
            {
                Outfit = o.Has("outfit") ? OutfitsFixture.OutfitOf(o["outfit"]) : null,
                Faction = Text("faction"),
                Sex = Text("sex"),
                HeightCm = At("heightCm").Kind == JsKind.Number ? At("heightCm").Number : (double?)null,
                Sidearm = Text("sidearm"),
                Throwable = At("throwable"),
                Pistol = At("pistol"),
                EndlessAmmo = Truthy(At("endlessAmmo")),
                Gloves = At("gloves"),
                Style = Text("style"),
                RideWith = Text("rideWith"),
                Mounted = Truthy(At("mounted")),
                ArmsSecond = arms != null && arms.Has("second") ? OutfitsFixture.Str(arms["second"]) : null,
                ArmsThird = arms != null && arms.Has("third") ? OutfitsFixture.Str(arms["third"]) : null,
            };
        }
    }
}
