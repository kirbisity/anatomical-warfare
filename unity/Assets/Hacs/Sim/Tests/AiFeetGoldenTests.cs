using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C8d (the feet, A10): ai.js's ranks, cadence, room and ground fight against their real calls in real fights (Golden/ai-feet.json
    /// and its records, Probes~/c8d-feet, written by unity/Tools~/golden/ai-feet.mjs through a hash-checked load hook, inert by its own check):
    /// each call's state loaded from the probe record taken as the source's call was entered, the call made on it with the same arguments,
    /// and the result, the generator's state and the whole probe record after (sha256 of the save) the source's, bit for bit. A row that
    /// stops at a placeholder (another lane's function, or the physics not merged) is Inconclusive only if it is on <see cref="Waiting"/>,
    /// with the placeholder it stops at: a row stopping off the list fails, and a listed row that no longer stops fails until it is taken off.
    /// </summary>
    public class AiFeetGoldenTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode Golden => Data.Parse(SimFiles.Read("Tests", "Golden", "ai-feet.json"), "ai-feet.json")["tables"];

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>
        /// The rows that stop at a placeholder, "fn fight #n", and the placeholder (the start of its NotPortedException message): the join's
        /// work list. Each is Inconclusive while it stops there.
        /// </summary>
        private static readonly Dictionary<string, string> Waiting = new Dictionary<string, string>
        {
            // Wounding.LegShare's own placeholder for physics.js legBroken (Wounds.Injury.cs), though IntentFns.LegBroken is ported (findings).
            ["crawlOnBrokenLimb duel-sengoku #0"] = "not ported: physics.js:3996 legBroken (C7.3b)",
            // C8b6's knowsNoFear: a battle's man in the band short of contact.
            ["holdShort sarhu60 #1841"] = "not ported: ai.js:3950 knowsNoFear (C8b6)",
            ["holdShort sarhu60 #1867"] = "not ported: ai.js:3950 knowsNoFear (C8b6)",
            // C8e's foeOf: the enemies looked over.
            ["comingAt sarhu60 #0"] = "not ported: ai.js:1882 foeOf (C8e)",
            ["goForWeapon sarhu60 #8700"] = "not ported: ai.js:1882 foeOf (C8e)",
            ["goForWeapon sarhu60 #9446"] = "not ported: ai.js:1882 foeOf (C8e)",
            ["keepAway sarhu60 #0"] = "not ported: ai.js:1882 foeOf (C8e)",
            ["keepAway sarhu60 #1"] = "not ported: ai.js:1882 foeOf (C8e)",
            // A2's nearestOpponent: the man crawled away from.
            ["crawlAway sarhu60 #0"] = "not ported: physics.js:2835 nearestOpponent (A2)",
            ["crawlAway sarhu60 #1"] = "not ported: physics.js:2835 nearestOpponent (A2)",
        };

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
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8d-feet", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string RowName(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " #" + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiFeetGolden " + RowName(calls[i]));
        }

        [Test]
        public void EveryWaitingRowIsAGoldenRow()
        {
            var rows = new HashSet<string>();
            foreach (DataNode call in Golden["calls"].Items) rows.Add(RowName(call));
            foreach (string row in Waiting.Keys) Assert.That(rows, Does.Contain(row), "Waiting names a row the golden no longer has: " + row);
        }

        [TestCaseSource(nameof(Calls))]
        public void EachCallOnItsRecordIsTheSources(int index)
        {
            DataNode call = Golden["calls"].Items[index];
            string fn = call["fn"].Text();
            string row = RowName(call);
            string text = RecordText(call["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][0].Number()), "the generator as the call was entered");
            IReadOnlyList<DataNode> a = call["args"].Items;
            object result;
            bool jsThrew = call["result"].IsObject && call["result"].Has("threw");
            try
            {
                result = Invoke(world, fn, a);
            }
            catch (NotPortedException e)
            {
                if (!Waiting.TryGetValue(row, out string placeholder)) Assert.Fail("unlisted Inconclusive: " + row + " stops at " + e.Message);
                Assert.That(e.Message, Does.StartWith(placeholder), row + " is listed as waiting on another placeholder");
                Assert.Inconclusive("waiting on a placeholder: " + e.Message);
                return;
            }
            catch (Exception e) when (jsThrew)
            {
                Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops at its placeholder: take it off Waiting");
                Assert.Pass("the source threw too (" + call["result"]["threw"].Text() + "): " + e.GetType().Name + " " + e.Message);
                return;
            }
            Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops at its placeholder: take it off Waiting");
            Assert.That(jsThrew, Is.False, fn + ": the source threw (" + (jsThrew ? call["result"]["threw"].Text() : "") + "), the port did not");
            var differences = new List<string>();
            Match(call["result"], Encode(world, result), "result", differences);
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

        // ---- the census's gaps this lane stands in for or stops at (D19): tripwires ----------------------------------------------------------

        private static HashSet<string> KeysOf(Type type)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1));
            }
            return keys;
        }

        /// <summary>
        /// ai.js:3942 relentless reads `inputs.relentless`, which BodyInputs has no field for: AiFns.FeetPending.cs reads it as absent (false).
        /// pressOn's `fighter.aiUnpinned` and couchedCharge's `fighter.couched = { backUntil }` have no field either: both throw where written.
        /// </summary>
        [Test]
        public void TheCensusHasNoneOfTheKeysTheFeetStandInForOrStopAt()
        {
            HashSet<string> inputs = KeysOf(typeof(BodyInputs));
            Assert.That(inputs, Does.Contain("charging"), "BodyInputs no longer binds inputs.charging: point this test at the type that does");
            Assert.That(inputs, Does.Not.Contain("relentless"), "inputs.relentless is now BodyInputs': read it in relentless (ai.js:3942; AiFns.FeetPending.cs stands in for it as false)");
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("couched"), "Fighter no longer binds world.fighters[].couched: point this test at the type that does");
            Assert.That(fighters, Does.Not.Contain("aiUnpinned"), "world.fighters[].aiUnpinned is now Fighter's: write it in AiFns.PressOn (ai.js:2859)");
            Assert.That(typeof(Fighter).GetField("Couched").FieldType, Is.EqualTo(typeof(string)), "fighter.couched is no longer a string: hold couchedCharge's { backUntil } in it (ai.js:3039)");
        }

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "holdRank": return AiFns.HoldRank(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]));
                case "keepWithLeader": AiFns.KeepWithLeader(D, world, Man(world, a[1])); return Undefined;
                case "keepWithHisMen": AiFns.KeepWithHisMen(D, world, Man(world, a[1])); return Undefined;
                case "goForWeapon": return AiFns.GoForWeapon(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]));
                case "hesitancy": return AiFns.Hesitancy(D, world, Man(world, a[1]), Man(world, a[2]));
                case "comingAt": return AiFns.ComingAt(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), Man(world, a[4]));
                case "holdShort": return AiFns.HoldShort(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), Num(a[4]), Num(a[5]));
                case "cadenceStep":
                {
                    var o = new Dictionary<string, DataNode>();
                    foreach (DataNode pair in a[3]["opts"].Items) o[pair[0].Text()] = pair[1];
                    bool pressing = o.TryGetValue("pressing", out DataNode p) && !IsUndefined(p) && p.Bool();
                    return AiFns.CadenceStep(D, world, Man(world, a[1]), Man(world, a[2]), Num(o["distance"]), Num(o["range"]), o["wary"].Bool(), Cadence(o["cadence"]), Num(o["dt"]), pressing);
                }
                case "catchBreath": return AiFns.CatchBreath(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), Num(a[4]));
                case "holdTheRange": return AiFns.HoldTheRange(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), Cadence(a[4]), Num(a[5]));
                case "pointGap": return AiFns.PointGap(T, Man(world, a[0]), Man(world, a[1]));
                case "giveGround": AiFns.GiveGround(D, world, Man(world, a[1]), Man(world, a[2])); return Undefined;
                case "pressOn": AiFns.PressOn(D, world, Man(world, a[1]), Man(world, a[2])); return Undefined;
                case "makeRoom": return AiFns.MakeRoom(D, world, Man(world, a[1]), Man(world, a[2]));
                case "plantNearPoint": AiFns.PlantNearPoint(D, T, Man(world, a[0]), Man(world, a[1])); return Undefined;
                case "nextGap": return AiFns.NextGap(D, world, Man(world, a[1]), Style(a[2]), Plan(a[3]), Cadence(a[4]));
                case "holdDown": return AiFns.HoldDown(D, world, Man(world, a[1]), Man(world, a[2]));
                case "couchedCharge": return AiFns.CouchedCharge(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]));
                case "crawlOnBrokenLimb": AiFns.CrawlOnBrokenLimb(D, world, Man(world, a[1]), Num(a[2])); return Undefined;
                case "keepAway": AiFns.KeepAway(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3])); return Undefined;
                case "runFromFire": AiFns.RunFromFire(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3])); return Undefined;
                case "escapePoint": return AiFns.EscapePoint(D, world, Man(world, a[1]), Man(world, a[2]));
                case "crawlAway": AiFns.CrawlAway(D, world, Man(world, a[1]), Num(a[2])); return Undefined;
                case "groundFight": return AiFns.GroundFight(D, world, Man(world, a[1]), Num(a[2]));
                default: throw new InvalidOperationException("ai-feet golden: no call " + fn);
            }
        }

        private static readonly object Undefined = new object();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static double Num(DataNode node) => SimFiles.Double(node);

        /// <summary>A STYLES entry by its tag `{style: key}`.</summary>
        private static StyleSpec Style(DataNode node)
        {
            if (!node.IsObject || !node.Has("style")) throw new InvalidOperationException("ai-feet golden: a style that is no STYLES entry");
            return T.Moves.Styles[node["style"].Text()];
        }

        /// <summary>
        /// decide's plan: a STRATEGIES entry `{plan: key}`, or the plan decide makes from one (ai.js:4783 `{ ...basePlan, range, pressure, tempo,
        /// defend, heavy }`, then shaken, enraged, paced) `{plain: ...}`, as the StrategySpec it is: every key it holds.
        /// </summary>
        private static StrategySpec Plan(DataNode node)
        {
            if (node.IsObject && node.Has("plan")) return T.Moves.Strategies[node["plan"].Text()];
            var plan = new StrategySpec();
            foreach (DataNode pair in node["plain"]["o"].Items)
            {
                string key = pair[0].Text();
                DataNode value = pair[1];
                switch (key)
                {
                    case "label": plan.Label = value.Text(); break;
                    case "weight": plan.Weight = SimFiles.Double(value); break;
                    case "range": plan.Range = SimFiles.Double(value); break;
                    case "tempo": plan.Tempo = SimFiles.Double(value); break;
                    case "pressure": plan.Pressure = SimFiles.Double(value); break;
                    case "defend": plan.Defend = SimFiles.Double(value); break;
                    case "counter": plan.Counter = SimFiles.Double(value); break;
                    case "heavy": plan.Heavy = SimFiles.Double(value); break;
                    case "cadence":
                        if (IsUndefined(value)) break;
                        plan.Cadence = new StrategyCadence();
                        foreach (DataNode tilt in value["o"].Items)
                        {
                            double? v = IsUndefined(tilt[1]) ? (double?)null : SimFiles.Double(tilt[1]);
                            switch (tilt[0].Text())
                            {
                                case "work": plan.Cadence.Work = v; break;
                                case "move": plan.Cadence.Move = v; break;
                                case "burst": plan.Cadence.Burst = v; break;
                                case "mobility": plan.Cadence.Mobility = v; break;
                                case "opening": plan.Cadence.Opening = v; break;
                                default: throw new InvalidOperationException("a plan's cadence has a key " + tilt[0].Text());
                            }
                        }
                        break;
                    default: throw new InvalidOperationException("decide's plan has a key " + key);
                }
            }
            return plan;
        }

        /// <summary>cadenceOf's result from its tag `{plain: {o: [[key, value], ...]}}`: every key it makes, in its order.</summary>
        private static CadenceRates Cadence(DataNode node)
        {
            var rates = new CadenceRates();
            var keys = new List<string>();
            foreach (DataNode pair in node["plain"]["o"].Items)
            {
                string key = pair[0].Text();
                double value = SimFiles.Double(pair[1]);
                keys.Add(key);
                switch (key)
                {
                    case "work": rates.Work = value; break;
                    case "move": rates.Move = value; break;
                    case "burst": rates.Burst = value; break;
                    case "mobility": rates.Mobility = value; break;
                    case "opening": rates.Opening = value; break;
                    case "nerve": rates.Nerve = value; break;
                    default: throw new InvalidOperationException("cadenceOf's result has a key " + key);
                }
            }
            Assert.That(string.Join(",", keys), Is.EqualTo("work,move,burst,mobility,opening,nerve"), "cadenceOf's keys");
            return rates;
        }

        // ---- the result, encoded as the golden encodes it --------------------------------------------------------------------------------------

        private static object Encode(World world, object value)
        {
            switch (value)
            {
                case null: return null;
                case bool flag: return flag;
                case double number: return number;
                case double[] vector:
                {
                    var items = new List<object>();
                    for (int i = 0; i < vector.Length; i++) items.Add(vector[i]);
                    return items;
                }
                default:
                    if (ReferenceEquals(value, Undefined)) return Undefined;
                    throw new InvalidOperationException("a result of type " + value.GetType().Name);
            }
        }

        private static void Match(DataNode want, object have, string path, List<string> differences)
        {
            if (IsUndefined(want))
            {
                if (!ReferenceEquals(have, Undefined)) differences.Add(path + ": undefined, not " + have);
                return;
            }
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
            if (want.IsString && F64.IsMatch(want.Text()))
            {
                if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want))
                    differences.Add(path + ": " + want.Text() + ", not " + (have is double d ? d.ToString("R") + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16") : have));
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
            differences.Add(path + ": a result this test does not read (" + want + ")");
        }
    }
}
