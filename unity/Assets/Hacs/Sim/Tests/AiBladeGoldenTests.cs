using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C8e (the blade, A10): ai.js's choice of whom to fight, the answers to a blow, what gets through a man's kit, where a blow is put
    /// and the half-sword, against their real calls in six real fights (Golden/ai-blade.json and its records, Probes~/c8e-blade, written by
    /// unity/Tools~/golden/ai-blade.mjs through hash-checked load hooks): each call's state loaded from the probe record taken as the source's
    /// call was entered, the call made on it with the same arguments, and the result, the generator's state and the whole probe record after
    /// (sha256 of the save) the source's, bit for bit. A row that stops at another lane's placeholder (AiFns.BladePending.cs) is Inconclusive
    /// only if <see cref="Waiting"/> lists it with that placeholder (THINK-COMMON rule 4): an unlisted stop fails, and so does a listed row that
    /// is now exact.
    /// </summary>
    public class AiBladeGoldenTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode golden;

        private static DataNode Golden => golden ?? (golden = Data.Parse(SimFiles.Read("Tests", "Golden", "ai-blade.json"), "ai-blade.json")["tables"]);

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>
        /// The rows that stop at a placeholder: "fn fight n | the placeholder's message" (the join's work list: each becomes exact when its
        /// owner's port replaces the placeholder). AiBladeWaiting, at the end of this file, holds them.
        /// </summary>
        private static readonly Dictionary<string, string> Waiting = ReadWaiting();

        private static Dictionary<string, string> ReadWaiting()
        {
            var rows = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string row in AiBladeWaiting.Rows)
            {
                int bar = row.IndexOf(" | ", StringComparison.Ordinal);
                rows.Add(row.Substring(0, bar), row.Substring(bar + 3));
            }
            return rows;
        }

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static string RecordText(string record)
        {
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8e-blade", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string KeyOf(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " " + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiBladeGolden " + KeyOf(calls[i]));
        }

        [TestCaseSource(nameof(Calls))]
        public void EachCallOnItsRecordIsTheSources(int index)
        {
            DataNode call = Golden["calls"].Items[index];
            string fn = call["fn"].Text();
            string key = KeyOf(call);
            string text = RecordText(call["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][0].Number()), "the generator as the call was entered");
            object result;
            try
            {
                result = Invoke(world, fn, call["args"].Items);
            }
            catch (NotPortedException e)
            {
                if (!Waiting.TryGetValue(key, out string listed)) Assert.Fail("WAITING-UNLISTED " + key + " | " + e.Message);
                Assert.That(e.Message, Is.EqualTo(listed), key + ": stops at another placeholder than the list says");
                Assert.Inconclusive("listed: blocked by " + e.Message);
                return;
            }
            Assert.That(Waiting.ContainsKey(key), Is.False, "LISTED-EXACT " + key + ": listed as waiting on " + (Waiting.ContainsKey(key) ? Waiting[key] : "") + " but ran: take it off AiBladeWaiting.Rows");
            var differences = new List<string>();
            Match(call["result"], Encode(world, fn, result), "result", differences);
            Assert.That(differences, Is.Empty, fn + ": the result is not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][1].Number()), fn + ": the generator after the call");
            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            string after = call["after"].Text();
            string want = after == "same" ? Sha256(text) : after;
            if (Sha256(saved) != want)
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(text), SnapshotDoc.Parse(saved));
                Assert.Fail(fn + ": the save is not the source's record after the call; against the record before: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        public static IEnumerable<TestCaseData> Swept()
        {
            foreach (KeyValuePair<string, DataNode> fight in Golden["harmSweep"].Members) yield return new TestCaseData(fight.Key).SetName("AiBladeGolden harmThrough sweep " + fight.Key);
        }

        /// <summary>
        /// harmThrough on every zone of the fight's kits (the brief's extra proof; ai-blade.mjs sweep): on the world after its first step, each man's kit from
        /// each other man, every strike of that man's style at every zone, a thrust laid for the gap too; every result bit for bit, and nothing
        /// drawn or written (the source's sweep checks the same of itself).
        /// </summary>
        [TestCaseSource(nameof(Swept))]
        public void HarmThroughOnEveryZoneOfTheKitsIsTheSources(string fight)
        {
            DataNode sweep = Golden["harmSweep"][fight];
            string text = RecordText(sweep["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(world.Rng.State, Is.EqualTo((uint)sweep["rng"].Number()), "the generator as the sweep began");
            var differences = new List<string>();
            int rows = 0;
            foreach (DataNode row in sweep["rows"].Items)
            {
                string[] cells = row.Text().Split(' ');
                Fighter attacker = world.Fighters[int.Parse(cells[0], System.Globalization.CultureInfo.InvariantCulture)];
                Fighter defender = world.Fighters[int.Parse(cells[1], System.Globalization.CultureInfo.InvariantCulture)];
                double have = AiFns.HarmThrough(D, world.Tables, attacker, defender, T.Moves.All[cells[2]], cells[3], cells[4] == "1");
                long want = Convert.ToInt64(cells[6], 16);
                if (BitConverter.DoubleToInt64Bits(have) != want) differences.Add(string.Join(" ", cells, 0, 5) + ": " + cells[5] + " " + cells[6] + ", not " + have.ToString("R") + " " + BitConverter.DoubleToInt64Bits(have).ToString("x16"));
                rows += 1;
            }
            Assert.That(rows, Is.GreaterThan(0), fight + ": no rows swept");
            Assert.That(differences, Is.Empty, fight + ": " + differences.Count + " of " + rows + " results not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)sweep["rng"].Number()), "harmThrough drew");
            Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(Sha256(text)), "harmThrough wrote");
        }

        /// <summary>Every row of the waiting list is a row of the golden (a list that names no row is stale).</summary>
        [Test]
        public void TheWaitingListNamesRowsOfTheGolden()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (DataNode call in Golden["calls"].Items) keys.Add(KeyOf(call));
            foreach (string listed in Waiting.Keys) Assert.That(keys.Contains(listed), Is.True, listed + " is on AiBladeWaiting.Rows but no row of the golden");
        }

        /// <summary>
        /// D19's tripwire: fighter.mayTarget (level mode's awareness, a function on a man) is read as absent (AiFns.MayTargetAbsent) because the
        /// census never saw it; the day a Fighter field binds it, this fails, naming the stand-in to swap for the field.
        /// </summary>
        [Test]
        public void TheCensusHasNoMayTarget()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (FieldInfo field in typeof(Fighter).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1));
            }
            Assert.That(keys, Does.Contain("corner"), "Fighter no longer binds world.fighters[].corner: point this test at the type that does");
            Assert.That(keys, Does.Not.Contain("mayTarget"), "world.fighters[].mayTarget is now Fighter's: read it in AiFns.FoeOf and ChooseFocus (ai.js:1883, :1963) in place of MayTargetAbsent");
        }

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static readonly object Undefined = new object();

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "chooseDefence": return AiFns.ChooseDefence(D, world, Man(world, a[0]), Man(world, a[1]), Style(a[2]), PunchOf(world, a[3]), RngOf(world, a[4]));
                case "diveUnder": return AiFns.DiveUnder(D, world, Man(world, a[1]), Man(world, a[2]), PunchOf(world, a[3]), Num(a[4]), RngOf(world, a[5]));
                case "grappleUnder": return AiFns.GrappleUnder(D, world, Man(world, a[1]), Style(a[2]), RngOf(world, a[3]));
                case "shotCounter": AiFns.ShotCounter(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), RngOf(world, a[4])); return Undefined;
                case "heaviness": return AiFns.Heaviness(D, world, Man(world, a[0]), PunchOf(world, a[1]), Given(a, 2) ? Man(world, a[2]) : null);
                case "foeOf": return AiFns.FoeOf(D, world.Tables, Man(world, a[0]), Man(world, a[1]));
                case "chooseFocus": return AiFns.ChooseFocus(D, world, Man(world, a[1]));
                case "holdWithBrush": return AiFns.HoldWithBrush(D, world, Man(world, a[1]), Man(world, a[2]));
                case "closerAtHand": return AiFns.CloserAtHand(D, world, Man(world, a[1]), Man(world, a[2]));
                case "strikeFouled": return AiFns.StrikeFouled(D, world, Man(world, a[1]), MoveOf(world, a[2]), Man(world, a[3]));
                case "stopThrust":
                {
                    Dictionary<string, DataNode> o = Pairs(a[3]);
                    return AiFns.StopThrust(D, world, Man(world, a[1]), Man(world, a[2]), new StopThrustOptions { Style = Style(o["style"]), Plan = Plan(o["plan"]), Cadence = Cadence(o["cadence"]), Distance = Num(o["distance"]), Cramped = o["cramped"].Bool() });
                }
                case "keepGuard": AiFns.KeepGuard(D, world, Man(world, a[1])); return Undefined;
                case "riposte": return AiFns.Riposte(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]));
                case "harmThrough":
                {
                    string zone = Given(a, 3) ? Str(a[3]) : "body";
                    bool laid = Given(a, 4) && Pairs(a[4]).TryGetValue("laid", out DataNode flag) && !IsUndefined(flag) && flag.Bool();
                    return AiFns.HarmThrough(D, world.Tables, Man(world, a[0]), Man(world, a[1]), MoveOf(world, a[2]), zone, laid);
                }
                case "goesToGrips": return AiFns.GoesToGrips(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]));
                case "bestHarmThrough": return AiFns.BestHarmThrough(D, world.Tables, Man(world, a[0]), Man(world, a[1]));
                case "guardWill": return AiFns.GuardWill(D, world.Tables, Man(world, a[0]));
                case "byReading": return AiFns.ByReading(D, world.Tables, Man(world, a[0]), Vector(a[1]));
                case "waitsOut": return AiFns.WaitsOut(D, world.Tables, Man(world, a[0]), Man(world, a[1]), PunchOf(world, a[2]), RngOf(world, a[3]));
                case "guardWorth": return AiFns.GuardWorth(D, world.Tables, Man(world, a[0]), Man(world, a[1]), PunchOf(world, a[2]));
                case "zoneWeights": return AiFns.ZoneWeightsOf(D, world.Tables, Man(world, a[0]), ManOrNull(world, a[1]), MoveOf(world, a[2]), Num(a[3]));
                case "senseArmour":
                {
                    var choices = new OrderedMap<string, double>(jsObjectKeys: true);
                    foreach (DataNode pair in a[2]["o"].Items) choices[pair[0].Text()] = Num(pair[1]);
                    Func<string, double> worth = AiFns.SenseArmour(D, world.Tables, Man(world, a[0]), ManOrNull(world, a[1]), choices);
                    return new Weighed { Worth = worth, Choices = choices };
                }
                case "aimZone": return AiFns.AimZone(D, world, Man(world, a[0]), ManOrNull(world, a[1]), MoveOf(world, a[2]), RngOf(world, a[3])) ?? Undefined;
                case "halfSwordPays": return AiFns.HalfSwordPays(D, world, Man(world, a[0]), ManOrNull(world, a[1]));
                case "halfLineClear": return AiFns.HalfLineClear(D, world, Man(world, a[0]), Man(world, a[1]), T.Moves.All[a[2]["moveFrom"].Text()].From, Str(a[3]));
                case "halfMarkWorth": return AiFns.HalfMarkWorth(D, world, Man(world, a[0]), Man(world, a[1]), MoveOf(world, a[2]), Str(a[3]), Given(a, 4) ? Num(a[4]) : (double?)null);
                case "halfGuardFor": return AiFns.HalfGuardFor(D, world, Man(world, a[0]), Man(world, a[1]), world.Fighters[a[2]["halfSwordOf"].Int()].Weapon.Spec.HalfSword, Given(a, 3) ? Str(a[3]) : "high");
                case "clashStrength": return (object)AiFns.ClashStrength(world.Events[a[0]["event"].Int()], Num(a[1])) ?? null;
                case "keepHalfSword": return AiFns.KeepHalfSword(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]));
                case "aimsForGap": return AiFns.AimsForGap(D, world.Tables, Man(world, a[0]), ManOrNull(world, a[1]), a[2].IsNull ? null : MoveOf(world, a[2]), a[3].IsNull || IsUndefined(a[3]) ? null : Str(a[3]), RngOf(world, a[4]));
                case "fitSense": return AiFns.FitSense(D, world.Tables, Man(world, a[0]), Man(world, a[1]));
                case "timedParryAt":
                {
                    TimedParryOptions options = null;
                    if (Given(a, 4))
                    {
                        Dictionary<string, DataNode> o = Pairs(a[4]);
                        if (o.Count != 1 || !o.ContainsKey("held")) throw new InvalidOperationException("timedParryAt options with keys other than held");
                        options = new TimedParryOptions { Held = IsUndefined(o["held"]) ? (bool?)null : o["held"].Bool() };
                    }
                    return (object)AiFns.TimedParryAt(D, world, Man(world, a[1]), PunchOf(world, a[2]), RngOf(world, a[3]), options) ?? null;
                }
                default: throw new InvalidOperationException("ai-blade golden: no call " + fn);
            }
        }

        /// <summary>senseArmour's result: its `worth`, and the choices it weighed in place.</summary>
        private sealed class Weighed
        {
            public Func<string, double> Worth;
            public OrderedMap<string, double> Choices;
        }

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static bool Given(IReadOnlyList<DataNode> a, int at) => a.Count > at && !IsUndefined(a[at]);

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static Fighter ManOrNull(World world, DataNode node) => node.IsNull || IsUndefined(node) ? null : Man(world, node);

        private static Punch PunchOf(World world, DataNode node) => world.Fighters[node["punch"].Int()].Punch;

        private static Rng RngOf(World world, DataNode node) => node.Has("random") ? world.Rng : throw new InvalidOperationException("a generator argument that is not world.random");

        private static StyleSpec Style(DataNode node) => T.Moves.Styles[node["style"].Text()];

        private static MoveSpec MoveOf(World world, DataNode node) =>
            node.Has("move") ? T.Moves.All[node["move"].Text()] : node.Has("punchSpec") ? world.Fighters[node["punchSpec"].Int()].Punch.Spec : throw new InvalidOperationException("a move argument of no tag this test reads");

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static string Str(DataNode node) => node.IsNull ? null : node.Text();

        private static double[] Vector(DataNode node)
        {
            var vector = new double[node.Items.Count];
            for (int i = 0; i < vector.Length; i++) vector[i] = Num(node.Items[i]);
            return vector;
        }

        private static Dictionary<string, DataNode> Pairs(DataNode node)
        {
            var pairs = new Dictionary<string, DataNode>(StringComparer.Ordinal);
            foreach (DataNode pair in node["o"].Items) pairs[pair[0].Text()] = pair[1];
            return pairs;
        }

        /// <summary>
        /// decide's `plan` (ai.js:4783): a STRATEGIES entry, or the literal `{ ...basePlan, range, pressure, tempo, defend, heavy }` made from
        /// one (its label names it; its cadence is the entry's, shared by the spread), each number as the source held it.
        /// </summary>
        private static StrategySpec Plan(DataNode node)
        {
            if (node.Has("plan")) return T.Moves.Strategies[node["plan"].Text()];
            Dictionary<string, DataNode> o = Pairs(node);
            StrategySpec basePlan = null;
            foreach (KeyValuePair<string, StrategySpec> entry in T.Moves.Strategies)
                if (entry.Value.Label == o["label"].Text()) basePlan = entry.Value;
            if (basePlan == null) throw new InvalidOperationException("a plan labelled " + o["label"].Text() + " that no strategy has");
            if (o.Count != 9) throw new InvalidOperationException("decide's plan with " + o.Count + " keys");
            StrategySpec plan = basePlan.Copy();
            plan.Weight = Num(o["weight"]);
            plan.Range = Num(o["range"]);
            plan.Tempo = Num(o["tempo"]);
            plan.Pressure = Num(o["pressure"]);
            plan.Defend = Num(o["defend"]);
            plan.Counter = Num(o["counter"]);
            plan.Heavy = Num(o["heavy"]);
            return plan;
        }

        private static CadenceRates Cadence(DataNode node)
        {
            Dictionary<string, DataNode> o = Pairs(node);
            if (o.Count != 6) throw new InvalidOperationException("cadenceOf's result with " + o.Count + " keys");
            return new CadenceRates { Work = Num(o["work"]), Move = Num(o["move"]), Burst = Num(o["burst"]), Mobility = Num(o["mobility"]), Opening = Num(o["opening"]), Nerve = Num(o["nerve"]) };
        }

        // ---- the result, encoded as the golden encodes it --------------------------------------------------------------------------------------

        private sealed class Tagged : List<KeyValuePair<string, object>>
        {
        }

        private static Tagged Tag(string key, object value) => new Tagged { new KeyValuePair<string, object>(key, value) };

        private static Tagged Plain(params KeyValuePair<string, object>[] pairs)
        {
            var o = new Tagged();
            o.AddRange(pairs);
            return Tag("o", o);
        }

        private static KeyValuePair<string, object> P(string key, object value) => new KeyValuePair<string, object>(key, value);

        private static List<object> Items<TItem>(TItem[] items)
        {
            if (items == null) return null;
            var list = new List<object>();
            for (int i = 0; i < items.Length; i++) list.Add(items[i]);
            return list;
        }

        private static object Encode(World world, string fn, object value)
        {
            switch (value)
            {
                case null: return null;
                case bool flag: return flag;
                case double number: return number;
                case string text: return text;
                case Fighter f: return Tag("f", (double)f.Id);
                case DefenceChoice choice: return Plain(P("name", choice.Name), P("side", choice.Side));
                case FitSense sense: return Plain(P("inLine", sense.InLine), P("guardHigh", sense.GuardHigh));
                case ZoneWeights zoned: return Plain(P("zones", Items(zoned.Zones)), P("weights", Items(zoned.Weights)), P("through", Items(zoned.Through)));
                case Weighed weighed:
                {
                    var worth = new List<object>();
                    var choices = new Tagged();
                    foreach (KeyValuePair<string, double> entry in weighed.Choices)
                    {
                        worth.Add(new List<object> { entry.Key, weighed.Worth(entry.Key) });
                        choices.Add(new KeyValuePair<string, object>(entry.Key, entry.Value));
                    }
                    return new Tagged { P("worth", worth), P("choices", Tag("o", choices)) };
                }
                default:
                    if (value == Undefined) return Undefined;
                    throw new InvalidOperationException(fn + ": a result of type " + value.GetType().Name);
            }
        }

        private static void Match(DataNode want, object have, string path, List<string> differences)
        {
            if (want.IsNull)
            {
                if (have != null) differences.Add(path + ": null, not " + have);
                return;
            }
            if (want.IsBool)
            {
                if (!(have is bool flag) || flag != want.Bool()) differences.Add(path + ": " + want.Bool() + ", not " + have);
                return;
            }
            if (want.IsString)
            {
                string text = want.Text();
                if (F64.IsMatch(text))
                {
                    if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want))
                        differences.Add(path + ": " + text + ", not " + (have is double d ? d.ToString("R") + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16") : have));
                }
                else if (!(have is string got) || got != text) differences.Add(path + ": " + text + ", not " + have);
                return;
            }
            if (want.IsArray)
            {
                if (!(have is List<object> items) || items.Count != want.Items.Count)
                {
                    differences.Add(path + ": an array of " + want.Items.Count + ", not " + have);
                    return;
                }
                for (int i = 0; i < items.Count; i++) Match(want.Items[i], items[i], path + "[" + i + "]", differences);
                return;
            }
            if (IsUndefined(want))
            {
                if (have != Undefined) differences.Add(path + ": undefined, not " + have);
                return;
            }
            var members = new List<KeyValuePair<string, DataNode>>(want.Members);
            if (!(have is Tagged pairs))
            {
                differences.Add(path + ": an object, not " + have);
                return;
            }
            if (members.Count == 1 && members[0].Key == "o" && pairs.Count == 1 && pairs[0].Key == "o")
            {
                IReadOnlyList<DataNode> wantPairs = members[0].Value.Items;
                var havePairs = (Tagged)pairs[0].Value;
                var wantKeys = new List<string>();
                var haveKeys = new List<string>();
                foreach (DataNode pair in wantPairs) wantKeys.Add(pair[0].Text());
                foreach (KeyValuePair<string, object> pair in havePairs) haveKeys.Add(pair.Key);
                if (string.Join(",", wantKeys) != string.Join(",", haveKeys))
                {
                    differences.Add(path + ": keys " + string.Join(",", wantKeys) + ", not " + string.Join(",", haveKeys));
                    return;
                }
                for (int i = 0; i < wantPairs.Count; i++) Match(wantPairs[i][1], havePairs[i].Value, path + "." + wantKeys[i], differences);
                return;
            }
            if (members.Count != pairs.Count)
            {
                differences.Add(path + ": " + members.Count + " keys, not " + pairs.Count);
                return;
            }
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].Key != pairs[i].Key)
                {
                    differences.Add(path + ": key " + members[i].Key + ", not " + pairs[i].Key);
                    return;
                }
                Match(members[i].Value, pairs[i].Value, path + "." + members[i].Key, differences);
            }
        }
    }

    /// <summary>
    /// AiBladeGoldenTests' list of the rows that stop at a placeholder (THINK-COMMON rule 4), by owner: "fn fight n | the NotPorted message".
    /// The join's work list: a row leaves it when its owner's port makes it exact (the test then fails until it is taken off).
    /// </summary>
    internal static class AiBladeWaiting
    {
        public static readonly string[] Rows =
        {
            // C8b6: ai.js:1297 guardingAgainst (C8b6)
            "chooseFocus 2v2 1209 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            "chooseFocus duel-colosseum 4 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            "chooseFocus duel-sengoku 0 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            "chooseFocus duel-sengoku 1 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            "chooseFocus duel-sengoku 2 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            "chooseFocus sarhu60 6076 | not ported: ai.js:1297 guardingAgainst (C8b6)",
            // C8c: ai.js:3245 pastFighting (C8c)
            "closerAtHand sarhu60 5768 | not ported: ai.js:3245 pastFighting (C8c)",
            // A2: physics.js:1252 guardReading (A2)
            "byReading 2v2 0 | not ported: physics.js:1252 guardReading (A2)",
            "byReading duel-sengoku 0 | not ported: physics.js:1252 guardReading (A2)",
            "byReading duel-sengoku 2 | not ported: physics.js:1252 guardReading (A2)",
            "byReading sarhu60 0 | not ported: physics.js:1252 guardReading (A2)",
            "guardWill 2v2 1 | not ported: physics.js:1252 guardReading (A2)",
            "guardWill duel-sengoku 0 | not ported: physics.js:1252 guardReading (A2)",
            "guardWill duel-sengoku 1 | not ported: physics.js:1252 guardReading (A2)",
            "guardWill sarhu60 0 | not ported: physics.js:1252 guardReading (A2)",
            "guardWill sarhu60 1 | not ported: physics.js:1252 guardReading (A2)",
            "waitsOut duel-colosseum 19 | not ported: physics.js:1252 guardReading (A2)",
            "waitsOut duel-sengoku 0 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt 2v2 0 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-colosseum 0 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-field 1 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-field 3 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-field 4 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-sengoku 0 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt duel-sengoku 1 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt sarhu60 0 | not ported: physics.js:1252 guardReading (A2)",
            "timedParryAt sarhu60 1 | not ported: physics.js:1252 guardReading (A2)",
            // TA7: physics.js:2828 opponentFor (TA7); ported as Arms.OpponentFor, Intent.Pending.cs not rewired to it (findings)
            "stopThrust 2v2 115 | not ported: physics.js:2828 opponentFor (TA7)",
            "stopThrust 2v2 118 | not ported: physics.js:2828 opponentFor (TA7)",
            "stopThrust duel-colosseum 24 | not ported: physics.js:2828 opponentFor (TA7)",
            // C7.3b: physics.js:3129 blockFor (C7.3b); ported as IntentFns.BlockFor, Wounds.Injury.cs guardOverrun not rewired to it, nor to
            // IntentFns.BeatenThrough (findings). Rewired, with longPoint (A2) ported, every chooseDefence row here ran exact (C8e handoff).
            "chooseDefence duel-colosseum 0 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-colosseum 1 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-colosseum 5 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-colosseum 6 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-colosseum 7 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-colosseum 8 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 0 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 1 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 3 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 4 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 5 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 6 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 8 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 9 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence duel-sengoku 10 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence sarhu60 0 | not ported: physics.js:3129 blockFor (C7.3b)",
            "chooseDefence sarhu60 1 | not ported: physics.js:3129 blockFor (C7.3b)",
            "diveUnder 2v2 4 | not ported: physics.js:3129 blockFor (C7.3b)",
            "diveUnder duel-colosseum 6 | not ported: physics.js:3129 blockFor (C7.3b)",
            "diveUnder duel-sengoku 0 | not ported: physics.js:3129 blockFor (C7.3b)",
            "heaviness 2v2 28 | not ported: physics.js:3129 blockFor (C7.3b)",
            "heaviness duel-colosseum 18 | not ported: physics.js:3129 blockFor (C7.3b)",
            "heaviness duel-sengoku 0 | not ported: physics.js:3129 blockFor (C7.3b)",
            "heaviness sarhu60 0 | not ported: physics.js:3129 blockFor (C7.3b)",
        };
    }
}
