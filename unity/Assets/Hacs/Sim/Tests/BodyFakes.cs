using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What the body.js and pose.js tests share (slice C6b.3): the tables and moves (WeaponsFixture's), one world's memos (OutfitsFixture's, so
    /// the outfits golden names resolve to the objects buildBody's gear hands out), the golden (Tools~/golden/body.mjs -> Tests/Golden/body.json),
    /// a man's inputs and a pose's intent read from it, and its comparison: OutfitsFixture's encoding, with the raw inputs' own objects named
    /// "raw/&lt;key&gt;" (buildBody keeps them by reference) and the body's gear compared by OutfitsFixture itself; numbers by their bits, or
    /// within 1e-9 where their chain in the source has a transcendental (TolerantInBody, PoseCompare).
    /// A fresh object or array ({"o"}, [..]) must be one the C# made for this result: not one an earlier result had (by reference).
    /// </summary>
    internal static class BodyFixture
    {
        public static Tables T => WeaponsFixture.T;
        public static Moves M => WeaponsFixture.M;
        public static MemoTables Memo => OutfitsFixture.Memo;

        private static readonly object Gate = new object();
        private static DataNode _golden;

        public static DataNode Golden
        {
            get
            {
                lock (Gate) return _golden ?? (_golden = SimFiles.Golden("body"));
            }
        }

        /// <summary>buildBody(raw) in one world (OutfitsFixture's memos), settling each body afresh (no settled-body cache).</summary>
        public static BodyModel Build(BodyInputs raw) => Bodies.BuildBody(T, M, Memo, raw);

        // ---- the golden's inputs ------------------------------------------------------------------------------------------------------------

        /// <summary>Whether BodyInputs has a field for this key (gen-body's census of the inputs).</summary>
        public static bool Holds(string key)
        {
            try
            {
                new BodyInputs().SetKey(key);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// A man's raw inputs from the golden (null for undefined), its keys in the golden's order: look, outfit, build and arms read by their
        /// classes' own readers, the rest as scalars. A key BodyInputs has no field for is left out and named in <paramref name="dropped"/>.
        /// </summary>
        public static BodyInputs InputsOf(DataNode n, List<string> dropped = null)
        {
            if (OutfitsFixture.IsUndefined(n)) return null;
            var entries = new List<(string Key, object Value)>();
            foreach (KeyValuePair<string, DataNode> member in n["o"].Members) // js-for-of
            {
                DataNode v = member.Value;
                bool nullish = v.IsNull || OutfitsFixture.IsUndefined(v);
                object value;
                switch (member.Key)
                {
                    case "look": value = nullish ? OutfitsFixture.Scalar(v) : BodyLook.Read(OutfitsFixture.Plain(v), new TableLinks()); break;
                    case "outfit": value = nullish ? OutfitsFixture.Scalar(v) : OutfitsFixture.OutfitOf(v); break;
                    case "build": value = nullish ? OutfitsFixture.Scalar(v) : BodyBuild.Read(OutfitsFixture.Plain(v), new TableLinks()); break;
                    case "arms": value = nullish ? OutfitsFixture.Scalar(v) : BodyInputsArms.Read(OutfitsFixture.Plain(v), new TableLinks()); break;
                    case "accessories": value = nullish ? OutfitsFixture.Scalar(v) : Strings(v); break;
                    // (A weapon's maker by weapon, as BodyInputs reads it: scenarios.js ARMIES' optimal ranks hand `makes: { matchlock: ... }`.)
                    case "makes": value = nullish ? OutfitsFixture.Scalar(v) : TableMap<string>.Read(OutfitsFixture.Plain(v), new TableLinks(), (e0, l0) => e0.IsNull ? null : e0.Text()); break;
                    // (BodyInputs holds `pistol` as a JsValue: a weapon key, or null or undefined.)
                    case "pistol": value = OutfitsFixture.ValueOf(v); break;
                    default:
                        if (!Holds(member.Key))
                        {
                            dropped?.Add(member.Key);
                            continue;
                        }
                        value = OutfitsFixture.Scalar(v);
                        break;
                }
                entries.Add((member.Key, value));
            }
            return BodyInputs.JsLiteral(entries.ToArray());
        }

        private static string[] Strings(DataNode n)
        {
            var list = new string[n.Count];
            for (int i = 0; i < n.Count; i++) list[i] = n[i].IsNull ? null : n[i].Text();
            return list;
        }

        /// <summary>A golden point (number[3]); null for undefined or null.</summary>
        public static double[] Vec(DataNode n)
        {
            if (n.IsNull || OutfitsFixture.IsUndefined(n)) return null;
            var v = new double[n.Count];
            for (int i = 0; i < n.Count; i++) v[i] = SimFiles.Double(n[i]);
            return v;
        }

        /// <summary>A golden number argument: null for undefined or null.</summary>
        public static double? Number(DataNode n) => n.IsNull || OutfitsFixture.IsUndefined(n) ? (double?)null : SimFiles.Double(n);

        // ---- the intents ---------------------------------------------------------------------------------------------------------------------

        private static List<PoseIntent> _intents;

        /// <summary>The golden's intents, each read once (desiredPose places an intent's own arrays: the same objects for every body, as the JS's).</summary>
        public static List<PoseIntent> Intents
        {
            get
            {
                lock (Gate)
                {
                    if (_intents != null) return _intents;
                    DataNode all = Golden["intents"];
                    var intents = new List<PoseIntent>();
                    for (int i = 0; i < all.Count; i++) intents.Add(PoseIntent.From(all[i]["name"].Text(), all[i]["intent"]));
                    return _intents = intents;
                }
            }
        }

        // ---- comparing ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// One result's comparison: the raw inputs its "raw/" names stand for; which of its numbers are within the tolerance, with their tally
        /// (`Tolerant` null: none; else those whose path below `Root` `Tolerates`, or every one where `Tolerates` is null); its fresh objects.
        /// </summary>
        public sealed class Compare
        {
            public TableRecord Raw;
            public OutfitsFixture.KitTally Tolerant;
            /// <summary>Whether a number at this path (below `Root`: "segments.trunk.mass", "masses[3]", "[6][0]") is within the tolerance.</summary>
            public Func<string, bool> Tolerates;
            public string Root = "";
            /// <summary>Keys of the raw inputs BodyInputs has no field for: left out of `body.inputs`'s expected keys.</summary>
            public ICollection<string> Dropped = Array.Empty<string>();
            /// <summary>Whether the objects and arrays met are this result's own (a pose's points are not: an intent's arrays are placed as they are).</summary>
            public bool TrackFresh = true;
            public readonly HashSet<object> Fresh = new HashSet<object>(new ReferenceComparer());

            /// <summary>The tally a number at `where` is compared with: null (its bits) unless the policy tolerates its path.</summary>
            public OutfitsFixture.KitTally TallyAt(string where)
            {
                if (Tolerant == null || Tolerates == null) return Tolerant;
                string path = where.StartsWith(Root, StringComparison.Ordinal) ? where.Substring(Root.Length) : where;
                return Tolerates(path) ? Tolerant : null;
            }
        }

        // ---- which numbers come through a transcendental ------------------------------------------------------------------------------------
        // V8's Math.sin, cos, asin, log and `**` (fdlibm's) and .NET's (the C runtime's) may differ in the last ulp (.NET's Math.Sin(0.78) is
        // 0x3fe68143d72d4ce5, V8's 0x3fe68143d72d4ce4: the bladed polearm's hips). A number whose chain in the source has one is compared
        // within 1e-9 with a tally; a number whose chain has none, by its bits.

        /// <summary>
        /// buildBody's keys (body.js:1294-1342) whose numbers come through a transcendental: the settled composition (physiology.js
        /// settleComposition: `**`, Math.log) and all of the mass it gives (lean, fat, muscle, the gear's kilos on the body's, the particles'
        /// masses, the limbs', the strike masses); the bone T-score (Math.log) and all it gives (bone density, boneStrength's `**`, the
        /// fracture loads); boneKg's `(statureM / ref) ** 3`; ageing (aging.js, of the settled body fat and the starvation it gives) and the
        /// qualities of its `aged.muscle ** allometryExponent`; the allometric forces (`**`); the pennation (asin, sin, cos) in the top speeds;
        /// the neck (ffmi) and what reads it (chin, the head's effective mass). Besides: a segment's tissue (SettledSegmentKeys), the inputs'
        /// bodyFat (the composition's), the ankle's height and the gear's heelLift (outfits.js heelLift: sin, cos). Every other number is
        /// exact: heightM, statureM, every other length, a segment's kind and length, every other gear number, technique, skill, reach,
        /// reachScale, every other input.
        /// </summary>
        private static readonly HashSet<string> SettledKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "massKg", "bodyMassKg", "gearKg", "leanKg", "muscleKg", "boneKg", "fatKg", "ffmi", "boneDensity", "bone", "muscleQuality", "ageQuality",
            "neckIndex", "composition", "tScore", "aged", "joints", "stoop", "masses", "motorForce", "muscleForce", "strikeForce", "topSpeed",
            "aerobic", "limbKg", "headMass", "headEffectiveMass", "strikeMass", "chin", "fracture",
        };

        /// <summary>A segment's keys of its tissue (muscle, bone, fat, other: the settled masses and boneKg's): every one but kind and length.</summary>
        private static readonly HashSet<string> SettledSegmentKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "tissue", "mass", "boneRadius", "muscleRadius", "skinRadius", "fleshFirmness",
        };

        /// <summary>Whether a number at this path of a built body ("segments.trunk.mass", "gear.heelLift") is within the tolerance (SettledKeys).</summary>
        public static bool TolerantInBody(string path)
        {
            string[] parts = path.Split('.');
            string head = KeyOf(parts[0]);
            switch (head)
            {
                case "inputs": return path == "inputs.bodyFat";
                case "segments": return parts.Length > 2 && SettledSegmentKeys.Contains(KeyOf(parts[2]));
                case "lengths": return path == "lengths.ankle";
                case "gear": return path == "gear.heelLift";
                default: return SettledKeys.Contains(head);
            }
        }

        private static string KeyOf(string part)
        {
            int index = part.IndexOf('[');
            return index < 0 ? part : part.Substring(0, index);
        }

        /// <summary>
        /// A pose's comparison (its points not its own: an intent's arrays are placed as they are). The pelvis and the feet of a pose that
        /// does not lean, of a body not in heels, are exact: their chain (the hips' height, the stance's spread, the weight's shift) has no
        /// transcendental. Every other point reads one, whatever the intent: the blade's yaw (yawRotate: sin, cos) under the shoulders and
        /// the hips, and what hangs from them (knees, elbows, hands); the trunk's lean (sin, cos of stance.lean, POSE.forwardLean by default)
        /// under the neck and head; a lean into a turn (sin, cos of the bank) under every point; the heels' lift (sin, cos) under every
        /// point; the trunk's and the arm's radii (the settled tissue) under a weapon arm (clearOfTrunk) and a free elbow
        /// (elbowClearOfTrunk). Those are within the tolerance, with the tally.
        /// </summary>
        public static Compare PoseCompare(BodyModel body, PoseIntent intent, string where, OutfitsFixture.KitTally tally)
        {
            bool exactBase = !(intent?.Bank is double bank && bank != 0) && body.Gear?.HeelLift == 0;
            return new Compare
            {
                TrackFresh = false,
                Tolerant = tally,
                Root = where,
                Tolerates = path =>
                {
                    int point = PointIndex(path);
                    return !(exactBase && (point == P.Pelvis || point == P.LFoot || point == P.RFoot));
                },
            };
        }

        /// <summary>The point a path below a pose is in ("[6][0]": 6).</summary>
        private static int PointIndex(string path)
        {
            int close = path.IndexOf(']');
            Assert.That(path.StartsWith("[", StringComparison.Ordinal) && close > 1, Is.True, "a pose's path: " + path);
            return int.Parse(path.Substring(1, close - 1), System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The fresh objects of the results compared so far (each made for its own result: two never share one).</summary>
        private static readonly HashSet<object> FreshSeen = new HashSet<object>(new ReferenceComparer());

        /// <summary>A whole result compared, then its fresh objects checked against every earlier result's.</summary>
        public static void MatchResult(object actual, DataNode expected, string where, Compare compare)
        {
            Match(actual, expected, where, compare);
            Seal(compare, where);
        }

        /// <summary>This result's fresh objects checked against every earlier result's, then kept.</summary>
        public static void Seal(Compare compare, string where)
        {
            lock (Gate)
            {
                foreach (object made in compare.Fresh) // js-for-of
                    Assert.That(FreshSeen.Contains(made), Is.False, where + ": a fresh " + made.GetType().Name + " that an earlier result had too (a shared object where the JS makes a new one)");
                foreach (object made in compare.Fresh) FreshSeen.Add(made); // js-for-of
            }
        }

        /// <summary>
        /// buildBody's result: its keys in order, `inputs` less the dropped keys, `gear` by OutfitsFixture (gearTraits's own names, shape and
        /// fresh objects) and its numbers here; the numbers TolerantInBody names within the tolerance (`compare.Tolerant`'s tally), every
        /// other exact.
        /// </summary>
        public static void MatchBody(BodyModel body, DataNode expected, string where, Compare compare)
        {
            Assert.That(body, Is.Not.Null, where + ": no body");
            compare.Root = where + ".";
            compare.Tolerates = TolerantInBody;
            DataNode fresh = expected["o"];
            List<string> keys = KeysOf(body);
            Assert.That(string.Join(",", keys), Is.EqualTo(string.Join(",", MemberKeys(fresh, null))), where + ": keys in order");
            compare.Fresh.Add(body);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                object value = ValueAt(body, key);
                if (key == "gear")
                {
                    // (OutfitsFixture's numbers all within the tolerance, a tally of its own; the policy's below.)
                    OutfitsFixture.Match(value, fresh[key], where + ".gear", new OutfitsFixture.KitTally());
                    MatchNumbersIn(value, fresh[key], where + ".gear", compare);
                }
                else if (key == "inputs") MatchObject(value, fresh[key], where + ".inputs", compare, compare.Dropped);
                else Match(value, fresh[key], where + "." + key, compare);
            }
        }

        /// <summary>
        /// The numbers of a result OutfitsFixture has compared (its shape, names and fresh objects), again by this comparison's policy: an
        /// object as OutfitsFixture reads it (a record's, a state class's, a data node's: ARMOR_KINDS's, by its members); a name's (an
        /// outfits table's or memo's own) left to it.
        /// </summary>
        private static void MatchNumbersIn(object actual, DataNode expected, string where, Compare compare)
        {
            if (actual is JsValue value) actual = value.Kind == JsKind.Undefined || value.Kind == JsKind.Null ? null : TableRead.Unwrap(value);
            if (OutfitsFixture.IsNumber(expected))
            {
                MatchNumber(actual is DataNode scalar ? scalar.Number() : (double)actual, expected, where, compare.TallyAt(where));
                return;
            }
            if (expected.IsArray)
            {
                for (int i = 0; i < expected.Count; i++) MatchNumbersIn(actual is DataNode node ? node[i] : ((IList)actual)[i], expected[i], where + "[" + i + "]", compare);
                return;
            }
            if (!expected.IsObject || !expected.Has("o")) return;
            foreach (KeyValuePair<string, DataNode> member in expected["o"].Members) // js-for-of
                MatchNumbersIn(actual is DataNode data ? data[member.Key] : ValueAt(actual, member.Key), member.Value, where + "." + member.Key, compare);
        }

        private static List<string> MemberKeys(DataNode fresh, ICollection<string> skip)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in fresh.Members) // js-for-of
                if (skip == null || !skip.Contains(member.Key)) keys.Add(member.Key);
            return keys;
        }

        private static object Plain(object actual) =>
            actual is JsValue value ? value.Kind == JsKind.Undefined ? OutfitsFixture.Undefined : value.Kind == JsKind.Null ? null : TableRead.Unwrap(value) : actual;

        public static void Match(object actual, DataNode expected, string where, Compare compare)
        {
            actual = Plain(actual);
            if (expected.IsNull)
            {
                Assert.That(actual, Is.Null, where + ": expected null");
                return;
            }
            if (OutfitsFixture.IsUndefined(expected))
            {
                Assert.That(actual, Is.SameAs(OutfitsFixture.Undefined), where + ": expected undefined");
                return;
            }
            if (expected.IsBool)
            {
                Assert.That(actual, Is.EqualTo(expected.Bool()), where);
                return;
            }
            if (OutfitsFixture.IsNumber(expected))
            {
                Assert.That(actual, Is.InstanceOf<double>(), where + ": expected the number " + expected.Text());
                MatchNumber((double)actual, expected, where, compare.TallyAt(where));
                return;
            }
            if (expected.IsString)
            {
                Assert.That(actual as string, Is.EqualTo(expected.Text()), where);
                return;
            }
            if (expected.IsArray)
            {
                Assert.That(actual, Is.InstanceOf<IList>(), where + ": expected an array, got " + Show(actual));
                var list = (IList)actual;
                Assert.That(list.Count, Is.EqualTo(expected.Count), where + ": length");
                if (compare.TrackFresh && list.Count > 0) compare.Fresh.Add(list);
                for (int i = 0; i < list.Count; i++) Match(list[i], expected[i], where + "[" + i + "]", compare);
                return;
            }
            if (expected.Has("="))
            {
                string name = expected["="].Text();
                object want;
                if (name.StartsWith("raw/", StringComparison.Ordinal))
                {
                    string key = name.Substring(4);
                    Assert.That(compare.Raw != null && compare.Raw.Has(key), Is.True, where + ": the raw inputs have no " + key);
                    want = compare.Raw.Get(key);
                }
                else want = OutfitsFixture.Resolve(name);
                Assert.That(ReferenceEquals(actual, want), Is.True, where + ": expected the object " + name + " itself, got " + Show(actual));
                return;
            }
            MatchObject(actual, expected, where, compare, null);
        }

        private static void MatchObject(object actual, DataNode expected, string where, Compare compare, ICollection<string> skip)
        {
            Assert.That(expected.Has("o"), Is.True, where + ": expected a fresh object");
            DataNode fresh = expected["o"];
            Assert.That(actual, Is.Not.Null, where + ": expected an object");
            Assert.That(actual is string || actual is double || actual is bool || actual is IList, Is.False, where + ": expected an object, got " + Show(actual));
            if (compare.TrackFresh) compare.Fresh.Add(actual);
            List<string> keys = MemberKeys(fresh, skip);
            List<string> own = KeysOf(actual);
            Assert.That(string.Join(",", own), Is.EqualTo(string.Join(",", keys)), where + ": keys in order (" + actual.GetType().Name + ")");
            for (int i = 0; i < keys.Count; i++) Match(ValueAt(actual, keys[i]), fresh[keys[i]], where + "." + keys[i], compare);
        }

        /// <summary>A number by its bits, or within 1e-9 (relative, floor 1e-12) with a tally where the tally is given.</summary>
        public static void MatchNumber(double got, DataNode expected, string where, OutfitsFixture.KitTally tolerant)
        {
            double want = SimFiles.Double(expected);
            if (tolerant == null)
            {
                Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
                return;
            }
            tolerant.Compared++;
            if (SimFiles.Canonical(got) == SimFiles.Canonical(want))
            {
                tolerant.Identical++;
                return;
            }
            Assert.That(double.IsNaN(got) || double.IsInfinity(got) || double.IsNaN(want) || double.IsInfinity(want), Is.False, where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
            double scale = Math.Max(Math.Abs(got), Math.Abs(want));
            Assert.That(Math.Abs(got - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Js.NumberToString(got) + " vs " + expected.Text());
        }

        /// <summary>
        /// Object.keys of a C# object: a record's own; a JS-object map's entries'; a state class's [JsKeys], but an optional key holding nothing
        /// (as the snapshot codec writes a new object).
        /// </summary>
        private static List<string> KeysOf(object actual)
        {
            if (actual is TableRecord record) return new List<string>(record.Keys);
            if (actual is OrderedMap<string, Segment> map)
            {
                var entries = new List<string>();
                foreach (KeyValuePair<string, Segment> entry in map) entries.Add(entry.Key); // js-for-of
                return entries;
            }
            var order = (JsKeysAttribute)Attribute.GetCustomAttribute(actual.GetType(), typeof(JsKeysAttribute));
            Assert.That(order, Is.Not.Null, actual.GetType().Name + ": neither a record, a map nor a state class");
            var keys = new List<string>();
            string[] all = order.Keys.Split(',');
            for (int i = 0; i < all.Length; i++)
            {
                FieldInfo field = FieldOf(actual, all[i]);
                var js = (JsAttribute)Attribute.GetCustomAttribute(field, typeof(JsAttribute));
                object held = field.GetValue(actual);
                if (js != null && js.Optional && (held == null || held is JsValue v && v.Kind == JsKind.Undefined)) continue;
                keys.Add(all[i]);
            }
            return keys;
        }

        private static FieldInfo FieldOf(object actual, string key)
        {
            FieldInfo[] fields = actual.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                var js = (JsAttribute)Attribute.GetCustomAttribute(fields[i], typeof(JsAttribute));
                string name = js?.Key ?? char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1);
                if (name == key) return fields[i];
            }
            throw new ArgumentException(actual.GetType().Name + " has no field for " + key);
        }

        private static object ValueAt(object actual, string key)
        {
            if (actual is TableRecord record) return record.IsUndefined(key) ? OutfitsFixture.Undefined : record.Get(key);
            if (actual is OrderedMap<string, Segment> map) return map[key];
            return FieldOf(actual, key).GetValue(actual);
        }

        private static string Show(object x) => x == null ? "null" : x is TableRecord r ? x.GetType().Name + "{" + string.Join(",", r.Keys) + "}" : x.GetType().Name;
    }

    /// <summary>A style's stance as desiredPose reads it (IPoseStance), from the golden's `{ stance }` (see IPoseStance for null, NaN and 0).</summary>
    internal sealed class PoseStance : IPoseStance
    {
        public double? Blade { get; set; }
        public double? Crouch { get; set; }
        public double? Width { get; set; }
        public double? Lean { get; set; }
        public double? GuardHeight { get; set; }
        public double? Stagger { get; set; }
        public double? Even { get; set; }
        public double? Weight { get; set; }
        public double[] GuardLead { get; set; }
        public double[] GuardRear { get; set; }

        /// <summary>A key spread over POSE's own: null where absent, NaN where it holds undefined, 0 where it holds null (JS arithmetic).</summary>
        private static double? Spread(DataNode o, string key)
        {
            if (!o.Has(key)) return null;
            DataNode v = o[key];
            if (OutfitsFixture.IsUndefined(v)) return double.NaN;
            return v.IsNull ? 0 : SimFiles.Double(v);
        }

        public static PoseStance From(DataNode n)
        {
            if (n.IsNull || OutfitsFixture.IsUndefined(n)) return null;
            DataNode o = n["o"];
            DataNode At(string key) => o.Has(key) ? o[key] : null;
            double? Read(string key) => o.Has(key) ? BodyFixture.Number(o[key]) : null;
            DataNode guard = At("guard");
            bool hasGuard = guard != null && guard.IsObject && guard.Has("o");
            return new PoseStance
            {
                Blade = Spread(o, "blade"),
                Crouch = Spread(o, "crouch"),
                Width = Spread(o, "width"),
                Lean = Spread(o, "lean"),
                GuardHeight = Spread(o, "guardHeight"),
                Stagger = Read("stagger"),
                Even = Read("even"),
                Weight = Read("weight"),
                GuardLead = hasGuard && guard["o"].Has("lead") ? BodyFixture.Vec(guard["o"]["lead"]) : null,
                GuardRear = hasGuard && guard["o"].Has("rear") ? BodyFixture.Vec(guard["o"]["rear"]) : null,
            };
        }

        /// <summary>A table style's stance (moves.js STYLES[..].stance), with its own guard (`stagger` and `even` are no style's).</summary>
        public static PoseStance Of(Stance stance) => new PoseStance
        {
            Blade = stance.Blade,
            Crouch = stance.Crouch,
            Width = stance.Width,
            Lean = stance.Lean,
            GuardHeight = stance.GuardHeight,
            Weight = stance.Weight,
            GuardLead = stance.Guard?.Lead,
            GuardRear = stance.Guard?.Rear,
        };

        public PoseStance With(double? weight = null, bool noGuard = false)
        {
            var copy = (PoseStance)MemberwiseClone();
            if (weight.HasValue) copy.Weight = weight;
            if (noGuard)
            {
                copy.GuardLead = null;
                copy.GuardRear = null;
            }
            return copy;
        }
    }

    /// <summary>A man's intent as desiredPose reads it (IPoseIntent), from the golden's intents.</summary>
    internal sealed class PoseIntent : IPoseIntent
    {
        public string Name { get; set; }
        public IPoseStance Stance { get; set; }
        public double? Twist { get; set; }
        public double? Dip { get; set; }
        public double? Bank { get; set; }
        public double? HipYaw { get; set; }
        public double? HipRoll { get; set; }
        public double? Lean { get; set; }
        public double? Roll { get; set; }
        public double? Shift { get; set; }
        public double? Sway { get; set; }
        public double? KneeOut { get; set; }
        public double? WeaponReach { get; set; }
        public double? RunArms { get; set; }
        public double[] HeadOffset { get; set; }
        public double[] LHand { get; set; }
        public double[] RHand { get; set; }
        public double[] LElbow { get; set; }
        public double[] RElbow { get; set; }
        public double[] LFoot { get; set; }
        public double[] RFoot { get; set; }
        public double[] LKnee { get; set; }
        public double[] RKnee { get; set; }
        public double[] BladeDir { get; set; }
        public double[] OffBladeDir { get; set; }
        public bool Check { get; set; }
        public bool GuardTight { get; set; }
        public bool WindingUp { get; set; }
        public bool Swinging { get; set; }
        public bool OffWindingUp { get; set; }
        public bool OffSwinging { get; set; }
        public ReachOut ReachOut { get; set; }
        public Sided<double[]> GuardOffset { get; set; }
        public IReadOnlyList<string> WeaponArms { get; set; }
        public string PolearmRear { get; set; }
        public double[] LAgainst { get; set; }
        public double[] RAgainst { get; set; }
        public string OffArm { get; set; }
        public string ShieldArm { get; set; }

        /// <summary>The keys of the points desiredPose may place as the intent's own arrays (body.mjs ALIAS_KEYS).</summary>
        public static readonly string[] PointKeys = { "lHand", "rHand", "lElbow", "rElbow", "lFoot", "rFoot", "lKnee", "rKnee" };

        public double[] Point(string key)
        {
            switch (key)
            {
                case "lHand": return LHand;
                case "rHand": return RHand;
                case "lElbow": return LElbow;
                case "rElbow": return RElbow;
                case "lFoot": return LFoot;
                case "rFoot": return RFoot;
                case "lKnee": return LKnee;
                case "rKnee": return RKnee;
                default: throw new ArgumentException(key);
            }
        }

        private static bool Truthy(DataNode n) =>
            n != null && !n.IsNull && !OutfitsFixture.IsUndefined(n) && (n.IsBool ? n.Bool() : OutfitsFixture.IsNumber(n) ? SimFiles.Double(n) != 0 && !double.IsNaN(SimFiles.Double(n)) : !n.IsString || n.Text().Length > 0);

        public static PoseIntent From(string name, DataNode n)
        {
            DataNode o = n["o"];
            DataNode At(string key) => o.Has(key) ? o[key] : null;
            double? Num(string key) => o.Has(key) ? BodyFixture.Number(o[key]) : null;
            double[] Vec(string key) => o.Has(key) ? BodyFixture.Vec(o[key]) : null;
            string Text(string key) => o.Has(key) ? OutfitsFixture.Str(o[key]) : null;
            DataNode reach = At("reachOut");
            DataNode offset = At("guardOffset");
            DataNode arms = At("weaponArms");
            string[] weaponArms = null;
            if (arms != null && arms.IsArray)
            {
                weaponArms = new string[arms.Count];
                for (int i = 0; i < arms.Count; i++) weaponArms[i] = arms[i].Text();
            }
            return new PoseIntent
            {
                Name = name,
                Stance = o.Has("stance") ? PoseStance.From(o["stance"]) : null,
                Twist = Num("twist"),
                Dip = Num("dip"),
                Bank = Num("bank"),
                HipYaw = Num("hipYaw"),
                HipRoll = Num("hipRoll"),
                Lean = Num("lean"),
                Roll = Num("roll"),
                Shift = Num("shift"),
                Sway = Num("sway"),
                KneeOut = Num("kneeOut"),
                WeaponReach = Num("weaponReach"),
                RunArms = Num("runArms"),
                HeadOffset = Vec("headOffset"),
                LHand = Vec("lHand"),
                RHand = Vec("rHand"),
                LElbow = Vec("lElbow"),
                RElbow = Vec("rElbow"),
                LFoot = Vec("lFoot"),
                RFoot = Vec("rFoot"),
                LKnee = Vec("lKnee"),
                RKnee = Vec("rKnee"),
                BladeDir = Vec("bladeDir"),
                OffBladeDir = Vec("offBladeDir"),
                Check = Truthy(At("check")),
                GuardTight = Truthy(At("guardTight")),
                WindingUp = Truthy(At("windingUp")),
                Swinging = Truthy(At("swinging")),
                OffWindingUp = Truthy(At("offWindingUp")),
                OffSwinging = Truthy(At("offSwinging")),
                ReachOut = reach != null && reach.IsObject && reach.Has("o")
                    ? new ReachOut { Tilt = SimFiles.Double(reach["o"]["tilt"]), Toward = BodyFixture.Vec(reach["o"]["toward"]) }
                    : null,
                GuardOffset = offset != null && offset.IsObject && offset.Has("o")
                    ? new Sided<double[]>
                    {
                        L = offset["o"].Has("l") ? BodyFixture.Vec(offset["o"]["l"]) : null,
                        R = offset["o"].Has("r") ? BodyFixture.Vec(offset["o"]["r"]) : null,
                    }
                    : null,
                WeaponArms = weaponArms,
                PolearmRear = Text("polearmRear"),
                OffArm = Text("offArm"),
                ShieldArm = Text("shieldArm"),
            };
        }

        /// <summary>`{ stance }`: an intent with only its stance.</summary>
        public static PoseIntent OfStance(IPoseStance stance) => new PoseIntent { Name = "stance", Stance = stance };
    }
}
