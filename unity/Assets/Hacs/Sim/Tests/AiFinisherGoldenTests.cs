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
    /// Slice C8f (the finisher, A10): finisher.js's unported rest against its real calls in real fights (Golden/ai-finisher.json and its records,
    /// Probes~/c8f-finisher, written by unity/Tools~/golden/ai-finisher.mjs through hash-checked load hooks): each call's state loaded from the
    /// probe record taken as the source's call was entered, the call made on it with the same arguments, and the result, the generator's state and
    /// the whole probe record after (sha256 of the save) the source's, bit for bit; and the sweeps of its geometry on worlds where a man lies
    /// helpless. decide's `spare` closure (an argument of finishTarget and startFinisher) is the source's own answers, replayed in order: each call's
    /// man, its answer, and what it did (the man's `spared`, the generator), so the finisher is proven on what the caller's closure said. A row that
    /// stops at a placeholder or at a loaded finisher's `spare` (FinisherFns.SpareMarker) is Inconclusive only if <see cref="AiFinisherWaiting"/>
    /// lists it with that message (THINK-COMMON rule 4): an unlisted stop fails, and so does a listed row that is now exact.
    /// </summary>
    public class AiFinisherGoldenTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode golden;

        private static DataNode Golden => golden ?? (golden = Data.Parse(SimFiles.Read("Tests", "Golden", "ai-finisher.json"), "ai-finisher.json")["tables"]);

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        private static readonly Dictionary<string, string> Waiting = ReadWaiting(AiFinisherWaiting.Rows);
        private static readonly Dictionary<string, string> Shapes = ReadWaiting(AiFinisherWaiting.Shape);

        private static Dictionary<string, string> ReadWaiting(string[] listed)
        {
            var rows = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string row in listed)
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
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8f-finisher", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string KeyOf(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " " + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiFinisherGolden " + KeyOf(calls[i]));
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
            var spare = new Replay(world, call["spare"].Items);
            object result;
            try
            {
                result = Invoke(world, fn, call["args"].Items, spare);
            }
            catch (NotPortedException e)
            {
                if (!Waiting.TryGetValue(key, out string listed)) Assert.Fail("WAITING-UNLISTED " + key + " | " + e.Message);
                Assert.That(e.Message, Is.EqualTo(listed), key + ": stops at another placeholder than the list says");
                Assert.Inconclusive("listed: blocked by " + e.Message);
                return;
            }
            Assert.That(Waiting.ContainsKey(key), Is.False, "LISTED-EXACT " + key + ": listed as waiting on " + (Waiting.ContainsKey(key) ? Waiting[key] : "") + " but ran: take it off AiFinisherWaiting.Rows");
            var differences = new List<string>();
            Match(call["result"], Encode(fn, result), "result", differences);
            Assert.That(differences, Is.Empty, fn + ": the result is not the source's");
            Assert.That(spare.Used, Is.EqualTo(call["spare"].Items.Count), fn + ": spare called " + spare.Used + " times, the source's " + call["spare"].Items.Count);
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][1].Number()), fn + ": the generator after the call");
            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            string after = call["after"].Text();
            string want = after == "same" ? Sha256(text) : after;
            if (Sha256(saved) != want && Shapes.TryGetValue(key, out string extra))
            {
                // Listed: the save is the source's record after but for a key the codec writes and the source does not (census needs c8f.md); with
                // that text taken out once, the save must be the source's record byte for byte, else the row fails.
                int at = saved.IndexOf(extra, StringComparison.Ordinal);
                if (at < 0 || Sha256(saved.Remove(at, extra.Length)) != want) Assert.Fail(fn + ": listed as the source's record after but for " + extra + ", and it is not; " + AfterDifference(call, text, saved, want));
                Assert.Inconclusive("listed: the save is the source's record after but for " + extra + " (census: Finisher holds no key log; needs c8f.md)");
            }
            Assert.That(Shapes.ContainsKey(key), Is.False, "LISTED-EXACT " + key + ": listed on AiFinisherWaiting.Shape but its save is the source's: take it off");
            if (Sha256(saved) != want) Assert.Fail(fn + ": the save is not the source's record after the call; " + AfterDifference(call, text, saved, want));
        }

        /// <summary>
        /// What the save differs by: against the source's own record after, where the golden holds it (the record of a later row entered on that very
        /// state, named by its sha256), else against the record before; by value, and where the texts first part (a key the codec writes or not).
        /// </summary>
        private static string AfterDifference(DataNode call, string before, string saved, string want)
        {
            string fight = call["fight"].Text();
            string source = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8f-finisher", fight, want.Substring(0, 16) + ".json.gz");
            bool own = File.Exists(source);
            string against = own ? RecordText(fight + "/" + want.Substring(0, 16) + ".json.gz") : before;
            List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(against), SnapshotDoc.Parse(saved));
            int at = 0;
            while (at < against.Length && at < saved.Length && against[at] == saved[at]) at++;
            int from = Math.Max(0, at - 160);
            return (own ? "against the source's record after: " : "against the record before: ") + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved))
                + " | texts part at " + at + ": source ..." + against.Substring(from, Math.Min(320, against.Length - from)) + " | here ..." + saved.Substring(from, Math.Min(320, saved.Length - from));
        }

        public static IEnumerable<TestCaseData> Sweeps()
        {
            foreach (KeyValuePair<string, DataNode> fight in Golden["sweeps"].Members)
                for (int i = 0; i < fight.Value.Items.Count; i++) yield return new TestCaseData(fight.Key, i).SetName("AiFinisherGolden sweep " + fight.Key + " step " + fight.Value.Items[i]["step"].Int());
        }

        /// <summary>
        /// The geometry swept on a world of the fight where a man lies helpless (ai-finisher.mjs sweepWorld): leastProtected of every man, regionPoint
        /// of every region, and planFinisher from every place and side, for every man on his feet over every man helpless; the calls they make inside
        /// (firstMet, lineIn, lineFrom, kneelingPlace ...) by novelty. Each in order on the one world, its result bit for bit, then the generator and
        /// the record after the whole sweep the source's.
        /// </summary>
        [TestCaseSource(nameof(Sweeps))]
        public void TheSweptGeometryIsTheSources(string fight, int index)
        {
            DataNode sweep = Golden["sweeps"][fight].Items[index];
            string text = RecordText(sweep["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(world.Rng.State, Is.EqualTo((uint)sweep["rng"][0].Number()), "the generator as the sweep began");
            var differences = new List<string>();
            int rows = 0;
            foreach (DataNode call in sweep["calls"].Items)
            {
                string fn = call["fn"].Text();
                object result = Invoke(world, fn, call["args"].Items, new Replay(world, new DataNode[0]));
                Match(call["result"], Encode(fn, result), fn + " #" + rows, differences);
                rows += 1;
            }
            Assert.That(rows, Is.GreaterThan(0), "no calls swept");
            Assert.That(differences, Is.Empty, fight + ": " + differences.Count + " of " + rows + " results not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)sweep["rng"][1].Number()), "the generator after the sweep");
            string after = sweep["after"].Text();
            Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(after == "same" ? Sha256(text) : after), "the record after the sweep");
        }

        /// <summary>Every row of the waiting list is a row of the golden (a list that names no row is stale).</summary>
        [Test]
        public void TheWaitingListNamesRowsOfTheGolden()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (DataNode call in Golden["calls"].Items) keys.Add(KeyOf(call));
            foreach (string listed in Waiting.Keys) Assert.That(keys.Contains(listed), Is.True, listed + " is on AiFinisherWaiting.Rows but no row of the golden");
            foreach (string listed in Shapes.Keys) Assert.That(keys.Contains(listed), Is.True, listed + " is on AiFinisherWaiting.Shape but no row of the golden");
        }

        /// <summary>
        /// The brief's first proof: in the fight of the kneeling execution (`every`), startFinisher and updateFinisher are rows on every call the
        /// source made (the counts of pass 1), and finishTarget on every call made while a man lay helpless (`everyFinishTarget`, pass 1's list:
        /// the calls whose answer can be a man), each of those a row.
        /// </summary>
        [Test]
        public void TheKneelingExecutionsFightIsKeptOnEveryCall()
        {
            string every = Golden["every"].Text();
            foreach (DataNode fn in Golden["everyFns"].Items)
            {
                string name = fn.Text();
                var kept = new HashSet<int>();
                foreach (DataNode call in Golden["calls"].Items) if (call["fight"].Text() == every && call["fn"].Text() == name) kept.Add(call["n"].Int());
                if (name == "finishTarget")
                {
                    Assert.That(Golden["everyFinishTarget"].Items.Count, Is.GreaterThan(0), every + ": no finishTarget call while a man lay helpless");
                    foreach (DataNode n in Golden["everyFinishTarget"].Items) Assert.That(kept.Contains(n.Int()), Is.True, every + ": finishTarget call " + n.Int() + " (a man helpless) is no row");
                    continue;
                }
                int made = Golden["counts"][every].Has(name) ? Golden["counts"][every][name].Int() : 0;
                Assert.That(made, Is.GreaterThan(0), every + ": no call of " + name);
                Assert.That(kept.Count, Is.EqualTo(made), every + ": " + name + " kept on " + kept.Count + " of its " + made + " calls");
            }
        }

        /// <summary>
        /// Finding 6's mechanism (c8e): a finisher started here holds the caller's closure, and brokenOff calls it. On the first startFinisher row of the
        /// golden that the source began (its result true), a spare that says "spared" is handed to StartFinisher: the state holds it (the key's marker
        /// and the closure), and the next UpdateFinisher, the man still helpless and within reach, asks it and gives the finisher up, "spares him".
        /// </summary>
        [Test]
        public void AFinisherStartedHereHoldsAndCallsItsSpare()
        {
            DataNode row = null;
            foreach (DataNode call in Golden["calls"].Items)
                if (call["fn"].Text() == "startFinisher" && call["result"].IsBool && call["result"].Bool()) { row = call; break; }
            Assert.That(row, Is.Not.Null, "no startFinisher row that began a finisher");
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(RecordText(row["record"].Text())));
            IReadOnlyList<DataNode> a = row["args"].Items;
            Fighter fighter = Man(world, a[1]);
            Fighter target = Man(world, a[2]);
            int asked = 0;
            Func<Fighter, bool> spare = man => { asked += 1; Assert.That(man, Is.SameAs(target)); return true; };
            Assert.That(FinisherFns.StartFinisher(D, world, fighter, target, new StartFinisherOptions { Spare = spare }), Is.True);
            Assert.That(fighter.Finisher.Spare, Is.SameAs(JsFunction.Held), "the key holds a function's marker, as the source's record does");
            Assert.That(fighter.Finisher.SpareCall, Is.SameAs(spare), "the closure itself is held");
            int events = world.Events.Count;
            Assert.That(FinisherFns.UpdateFinisher(D, world, fighter, 1.0 / 60), Is.False, "spared, the finisher is given up");
            Assert.That(asked, Is.EqualTo(1));
            Assert.That(fighter.Finisher, Is.Null);
            Assert.That(world.Events[events].Kind, Is.EqualTo("finisherAborted"));
            Assert.That(world.Events[events].Effects, Is.EqualTo(new List<string> { "spares him" }));
        }

        /// <summary>
        /// D19's tripwires (unity/Docs~/lead/needs/c8f.md): `fighter.orderPickup` and `fighter.finisher.struck` are stood in for by FinisherPending
        /// (written as nothing, read as absent, the write NotPorted) because the census never saw them; the day a field binds one, this fails, naming
        /// the stand-in to swap for the field.
        /// </summary>
        [Test]
        public void TheCensusHasNoOrderPickupNorStruck()
        {
            HashSet<string> fighter = KeysOf(typeof(Fighter));
            HashSet<string> finisher = KeysOf(typeof(Finisher));
            Assert.That(fighter, Does.Contain("finisher"), "Fighter no longer binds world.fighters[].finisher: point this test at the type that does");
            Assert.That(finisher, Does.Contain("thrustAt"), "Finisher no longer binds the finisher's thrustAt: point this test at the type that does");
            Assert.That(fighter, Does.Not.Contain("orderPickup"), "world.fighters[].orderPickup is now Fighter's: write it in FinisherFns.StartExecution (finisher.js:462) in place of FinisherPending.ClearOrderPickup");
            Assert.That(finisher, Does.Not.Contain("struck"), "world.fighters[].finisher.struck is now Finisher's: read and write it in FinisherFns.UpdateFinisher (finisher.js:772, :780-781) in place of FinisherPending.Struck and SetStruck");
        }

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

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static readonly object Undefined = new object();

        /// <summary>decide's `spare` as the source's own answers, in order (each call's man checked; the man's `spared` and the generator set as after).</summary>
        private sealed class Replay
        {
            private readonly World _world;
            private readonly IReadOnlyList<DataNode> _calls;
            public int Used;

            public Replay(World world, IReadOnlyList<DataNode> calls)
            {
                _world = world;
                _calls = calls;
            }

            public bool Call(Fighter man)
            {
                if (Used >= _calls.Count) throw new InvalidOperationException("spare called more often than the source's " + _calls.Count);
                DataNode call = _calls[Used];
                Used += 1;
                Assert.That(man.Id, Is.EqualTo(call["f"].Int()), "spare asked of another man than the source's");
                Assert.That(_world.Rng.State, Is.EqualTo((uint)call["rng"][0].Number()), "the generator as spare was asked");
                DataNode spared = call["spared"][1];
                if (!IsUndefined(spared))
                {
                    if (man.Spared != spared.Bool()) man.JsSet("spared");
                    man.Spared = spared.Bool();
                }
                _world.Rng.State = (uint)call["rng"][1].Number();
                return call["result"].Bool();
            }
        }

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a, Replay spare)
        {
            Tables t = world.Tables;
            switch (fn)
            {
                case "regionPoint": return FinisherFns.RegionPoint(Man(world, a[0]), Str(a[1]), Vec(world, a[2]), Given(a, 3) ? Str(a[3]) : null);
                case "stops": return FinisherFns.Stops(D, t, Man(world, a[0]), EntryOf(a[1]));
                case "stopsIn": return FinisherFns.StopsIn(D, t, GearOf(world, a[0]), Str(a[1]), Given(a, 2) ? Str(a[2]) : null);
                case "firstMet": return FinisherFns.FirstMet(D, t, Man(world, a[0]), Vec(world, a[1]), Vec(world, a[2]));
                case "lineIn": return FinisherFns.LineIn(D, t, Man(world, a[0]), Vec(world, a[1]), Vec(world, a[2]), !Given(a, 3) || a[3].Bool());
                case "lineFrom": return FinisherFns.LineFrom(D, t, Man(world, a[0]), Vec(world, a[1]), Vec(world, a[2]), a[3].Bool());
                case "planFinisher": return FinisherFns.PlanFinisher(D, t, Man(world, a[0]), Man(world, a[1]), Given(a, 2) ? PlanOptions(world, a[2]) : null);
                case "nearerShoulder": return FinisherFns.NearerShoulder(Man(world, a[0]), Vec(world, a[1]));
                case "bodyFrame": return FinisherFns.BodyFrame(Man(world, a[0]));
                case "leastProtected": return FinisherFns.LeastProtected(D, t, Man(world, a[0]));
                case "executable": return FinisherFns.Executable(world, Man(world, a[1]));
                case "executionOffered":
                {
                    Dictionary<string, DataNode> o = Given(a, 2) ? Pairs(a[2]) : new Dictionary<string, DataNode>();
                    return FinisherFns.ExecutionOffered(D, world, ManOrNull(world, a[1]), new ExecutionOfferedOptions { Locked = NumOrNull(o, "locked") });
                }
                case "executionThrough": return FinisherFns.ExecutionThrough(D, t, GearOf(world, a[0]), EntryOf(a[1]), Str(a[2]), HarmOf(a[3]));
                case "executionBlow": return FinisherFns.ExecutionBlow(D, t, Man(world, a[0]), Man(world, a[1]));
                case "startExecution":
                {
                    Dictionary<string, DataNode> o = Given(a, 3) ? Pairs(a[3]) : new Dictionary<string, DataNode>();
                    return FinisherFns.StartExecution(D, world, ManOrNull(world, a[1]), ManOrNull(world, a[2]), new StartExecutionOptions { Asked = BoolOrNull(o, "asked") });
                }
                case "engaged": return FinisherFns.Engaged(D, world, Man(world, a[1]), Given(a, 2) && a[2].Bool());
                case "finishTarget":
                {
                    Dictionary<string, DataNode> o = Given(a, 2) ? Pairs(a[2]) : new Dictionary<string, DataNode>();
                    var options = new FinishTargetOptions
                    {
                        Anyone = BoolOrNull(o, "anyone"), Locked = NumOrNull(o, "locked"), Range = NumOrNull(o, "range"), Watched = BoolOrNull(o, "watched"),
                        Unclaimed = BoolOrNull(o, "unclaimed"), Spare = SpareOf(o, spare),
                    };
                    return FinisherFns.FinishTarget(D, world, Man(world, a[1]), options);
                }
                case "claimedNear":
                {
                    var claimed = new List<object>();
                    foreach (double id in FinisherFns.ClaimedNear(D, world, Man(world, a[1]), Num(a[2]))) claimed.Add(id);
                    return claimed;
                }
                case "kneelingPlace":
                {
                    Dictionary<string, DataNode> o = Given(a, 3) ? Pairs(a[3]) : new Dictionary<string, DataNode>();
                    return FinisherFns.KneelingPlace(D, Man(world, a[0]), Man(world, a[1]), Vec(world, a[2]), NumOrNull(o, "along"), NumOrNull(o, "side"));
                }
                case "standingPlace": return FinisherFns.StandingPlace(D, t, Man(world, a[0]), Man(world, a[1]), Given(a, 2) ? Str(a[2]) : null);
                case "executeSteps": return FinisherFns.ExecuteSteps(D, Man(world, a[0]), Man(world, a[1]), Vec(world, a[2]));
                case "startFinisher":
                {
                    Dictionary<string, DataNode> o = Given(a, 3) ? Pairs(a[3]) : new Dictionary<string, DataNode>();
                    var options = new StartFinisherOptions { Region = o.TryGetValue("region", out DataNode region) && !IsUndefined(region) ? Str(region) : null, Force = BoolOrNull(o, "force"), Range = NumOrNull(o, "range"), Spare = SpareOf(o, spare) };
                    return FinisherFns.StartFinisher(D, world, Man(world, a[1]), ManOrNull(world, a[2]), options);
                }
                case "settleAim": return FinisherFns.SettleAim(D, world, Man(world, a[0]), Man(world, a[1]), FinisherOf(world, a[2]), Given(a, 3) && a[3].Bool());
                case "lineClear": return FinisherFns.LineClear(D, t, Man(world, a[0]), Man(world, a[1]), Vec(world, a[2]));
                case "endFinisher": FinisherFns.EndFinisher(world, Man(world, a[1]), Str(a[2]), Man(world, a[3])); return Undefined;
                case "updateFinisher": return FinisherFns.UpdateFinisher(D, world, Man(world, a[1]), Num(a[2]));
                case "stepTowards": FinisherFns.StepTowards(D, world, Man(world, a[1]), Vec(world, a[2]), Vec(world, a[3])); return Undefined;
                case "turned": return FinisherFns.Turned(Man(world, a[0]), Vec(world, a[1]));
                default: throw new InvalidOperationException("ai-finisher golden: no call " + fn);
            }
        }

        private static Func<Fighter, bool> SpareOf(Dictionary<string, DataNode> o, Replay spare)
        {
            if (!o.TryGetValue("spare", out DataNode node) || node.IsNull || IsUndefined(node)) return null;
            if (!node.IsObject || !node.Has("spare")) throw new InvalidOperationException("a spare that is not decide's closure");
            return spare.Call;
        }

        private static PlanFinisherOptions PlanOptions(World world, DataNode node)
        {
            Dictionary<string, DataNode> o = Pairs(node);
            var options = new PlanFinisherOptions();
            if (o.TryGetValue("places", out DataNode places) && !IsUndefined(places))
            {
                options.Places = new double?[places.Items.Count];
                for (int i = 0; i < places.Items.Count; i++) options.Places[i] = places.Items[i].IsNull ? (double?)null : Num(places.Items[i]);
            }
            if (o.TryGetValue("sides", out DataNode sides) && !sides.IsNull && !IsUndefined(sides)) options.Sides = Vec(world, sides);
            if (o.TryGetValue("kneeling", out DataNode kneeling) && !kneeling.IsNull && !IsUndefined(kneeling)) options.Kneeling = Vec(world, kneeling);
            if (o.TryGetValue("current", out DataNode current) && !current.IsNull && !IsUndefined(current)) options.Current = FinisherOf(world, current);
            return options;
        }

        private static Entry EntryOf(DataNode node)
        {
            Dictionary<string, DataNode> o = Pairs(node);
            return new Entry
            {
                Region = Str(o["region"]), Key = Str(o["key"]), Move = Str(o["move"]),
                Zone = o.TryGetValue("zone", out DataNode zone) && !IsUndefined(zone) ? Str(zone) : null,
                Gap = o.TryGetValue("gap", out DataNode gap) && !IsUndefined(gap) ? gap.Bool() : (bool?)null,
            };
        }

        private static HarmMix HarmOf(DataNode node)
        {
            if (node.IsNull || IsUndefined(node)) return null;
            Dictionary<string, DataNode> o = Pairs(node);
            return new HarmMix { Cut = NumOrNull(o, "cut"), Pierce = NumOrNull(o, "pierce"), Blunt = NumOrNull(o, "blunt") };
        }

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static bool Given(IReadOnlyList<DataNode> a, int at) => a.Count > at && !IsUndefined(a[at]);

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static Fighter ManOrNull(World world, DataNode node) => node.IsNull || IsUndefined(node) ? null : Man(world, node);

        private static Finisher FinisherOf(World world, DataNode node) => world.Fighters[node["finisherOf"].Int()].Finisher;

        private static GearTraits GearOf(World world, DataNode node) => world.Fighters[node["gear"].Int()].Body.Gear;

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static string Str(DataNode node) => node.IsNull ? null : node.Text();

        private static double? NumOrNull(Dictionary<string, DataNode> o, string key) => o.TryGetValue(key, out DataNode node) && !node.IsNull && !IsUndefined(node) ? Num(node) : (double?)null;

        private static bool? BoolOrNull(Dictionary<string, DataNode> o, string key) => o.TryGetValue(key, out DataNode node) && !node.IsNull && !IsUndefined(node) ? node.Bool() : (bool?)null;

        /// <summary>A world point: an array of numbers, or `{ lastAimOf: id }`, that man's finisher's lastAim itself (the source passes it by reference).</summary>
        private static double[] Vec(World world, DataNode node)
        {
            if (node.IsObject && node.Has("lastAimOf")) return world.Fighters[node["lastAimOf"].Int()].Finisher.LastAim;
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

        private static List<object> Items(double[] items)
        {
            if (items == null) return null;
            var list = new List<object>();
            for (int i = 0; i < items.Length; i++) list.Add(items[i]);
            return list;
        }

        private static Tagged EntryPlain(Entry entry)
        {
            var pairs = new List<KeyValuePair<string, object>> { P("region", entry.Region), P("key", entry.Key), P("move", entry.Move) };
            if (entry.Zone != null) pairs.Add(P("zone", entry.Zone));
            if (entry.Gap != null) pairs.Add(P("gap", entry.Gap.Value));
            return Plain(pairs.ToArray());
        }

        private static object Encode(string fn, object value)
        {
            switch (value)
            {
                case null: return null;
                case bool flag: return flag;
                case double number: return number;
                case string text: return text;
                case Fighter f: return Tag("f", (double)f.Id);
                case double[] vector: return Items(vector);
                case List<object> list: return list;
                case FirstMetHit hit: return Plain(P("key", hit.Key), P("point", Items(hit.Point)), P("normal", Items(hit.Normal)));
                case FinisherLine line: return Plain(P("stops", line.Stops), P("zone", line.Zone), P("key", line.Key));
                case Entry entry: return EntryPlain(entry);
                case Plan plan:
                    return Plain(P("entry", EntryPlain(plan.Entry)), P("shoulder", plan.Shoulder), P("side", plan.Side), P("along", plan.Along.HasValue ? (object)plan.Along.Value : null),
                        P("stops", plan.Stops), P("zone", plan.Zone), P("key", plan.Key), P("score", plan.Score));
                case BodyFrameOf frame: return Plain(P("along", Items(frame.Along)), P("across", Items(frame.Across)));
                case ExecutionBlowOf blow: return Plain(P("move", blow.Move), P("entry", EntryPlain(blow.Entry)), P("mode", blow.Mode), P("through", blow.Through), P("draw", blow.Draw));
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
            if (want.IsNumber)
            {
                // A tag's id ({f: 3}, {gear: 3}): written as a plain JSON number, an integer.
                if (!(have is double id) || id != want.Number()) differences.Add(path + ": " + want.Number() + ", not " + have);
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
    /// AiFinisherGoldenTests' list of the rows that stop (THINK-COMMON rule 4), by owner: "fn fight n | the NotPorted message". The join's work list:
    /// a row leaves it when what it waits on is ported (the test then fails until it is taken off).
    /// </summary>
    /// <summary>
    /// The rows that stop at a placeholder, "fn fight n | the message". All stop at one: decide's `spare` held by a loaded finisher
    /// (FinisherFns.SpareMarker, c8e finding 6): the record holds the codec's marker, not the closure, so brokenOff (finisher.js:684) cannot
    /// ask it. The mechanism is proven on a finisher started here (AFinisherStartedHereHoldsAndCallsItsSpare); these rows wait on the lead's
    /// choice of how a loaded finisher gets decide's closure back (scratchpad findings c8f).
    /// </summary>
    internal static class AiFinisherWaiting
    {
        private const string Spare = "not ported: " + FinisherFns.SpareMarker;

        /// <summary>
        /// The rows whose save is the source's record after the call but for a key the codec writes and the source does not, "fn fight n | the text":
        /// a ground finisher just begun has no `lastAim` until its first update (finisher.js:598, :708), and the generated Finisher (no key log, the
        /// key not optional: the census, taken between steps, never saw it absent) is saved with `"lastAim":null` (census needs c8f.md, A6).
        /// </summary>
        public static readonly string[] Shape =
        {
            "startFinisher duel-field 0 | ,\"lastAim\":null",
        };

        public static readonly string[] Rows =
        {
            "updateFinisher duel-field 0 | " + Spare,
            "updateFinisher duel-field 1 | " + Spare,
            "updateFinisher duel-field 2 | " + Spare,
            "updateFinisher duel-field 3 | " + Spare,
            "updateFinisher duel-field 4 | " + Spare,
            "updateFinisher duel-field 5 | " + Spare,
            "updateFinisher duel-field 6 | " + Spare,
            "updateFinisher duel-field 7 | " + Spare,
            "updateFinisher duel-field 8 | " + Spare,
            "updateFinisher duel-field 9 | " + Spare,
            "updateFinisher duel-field 10 | " + Spare,
            "updateFinisher duel-field 11 | " + Spare,
            "updateFinisher duel-field 12 | " + Spare,
            "updateFinisher duel-field 13 | " + Spare,
            "updateFinisher duel-field 14 | " + Spare,
            "updateFinisher duel-field 15 | " + Spare,
            "updateFinisher duel-field 16 | " + Spare,
            "updateFinisher duel-field 17 | " + Spare,
            "updateFinisher duel-field 18 | " + Spare,
            "updateFinisher duel-field 19 | " + Spare,
            "updateFinisher duel-field 20 | " + Spare,
            "updateFinisher duel-field 21 | " + Spare,
            "updateFinisher duel-field 22 | " + Spare,
            "updateFinisher duel-field 23 | " + Spare,
            "updateFinisher duel-field 24 | " + Spare,
            "updateFinisher duel-field 25 | " + Spare,
            "updateFinisher duel-field 26 | " + Spare,
            "updateFinisher duel-field 27 | " + Spare,
            "updateFinisher duel-field 28 | " + Spare,
            "updateFinisher duel-field 29 | " + Spare,
            "updateFinisher duel-field 30 | " + Spare,
            "updateFinisher duel-field 31 | " + Spare,
            "updateFinisher duel-field 32 | " + Spare,
            "updateFinisher duel-field 33 | " + Spare,
            "updateFinisher duel-field 34 | " + Spare,
            "updateFinisher duel-field 35 | " + Spare,
            "updateFinisher duel-field 36 | " + Spare,
            "updateFinisher duel-field 37 | " + Spare,
            "updateFinisher duel-field 38 | " + Spare,
            "updateFinisher duel-field 39 | " + Spare,
            "updateFinisher duel-field 40 | " + Spare,
            "updateFinisher duel-field 41 | " + Spare,
            "updateFinisher duel-field 42 | " + Spare,
            "updateFinisher duel-field 43 | " + Spare,
            "updateFinisher duel-field 44 | " + Spare,
            "updateFinisher duel-field 45 | " + Spare,
            "updateFinisher duel-field 46 | " + Spare,
            "updateFinisher duel-field 47 | " + Spare,
            "updateFinisher duel-field 48 | " + Spare,
            "updateFinisher duel-field 49 | " + Spare,
            "updateFinisher duel-field 50 | " + Spare,
            "updateFinisher duel-field 51 | " + Spare,
            "updateFinisher duel-field 52 | " + Spare,
            "updateFinisher duel-field 53 | " + Spare,
            "updateFinisher duel-field 54 | " + Spare,
            "updateFinisher duel-field 55 | " + Spare,
            "updateFinisher duel-field 56 | " + Spare,
            "updateFinisher duel-field 57 | " + Spare,
            "updateFinisher duel-field 58 | " + Spare,
            "updateFinisher duel-field 59 | " + Spare,
            "updateFinisher duel-field 60 | " + Spare,
            "updateFinisher duel-field 61 | " + Spare,
            "updateFinisher duel-field 62 | " + Spare,
            "updateFinisher duel-field 63 | " + Spare,
            "updateFinisher duel-field 64 | " + Spare,
            "updateFinisher duel-field 65 | " + Spare,
            "updateFinisher duel-field 66 | " + Spare,
            "updateFinisher duel-field 67 | " + Spare,
            "updateFinisher duel-field 68 | " + Spare,
            "updateFinisher duel-field 69 | " + Spare,
            "updateFinisher duel-field 70 | " + Spare,
            "updateFinisher duel-field 71 | " + Spare,
            "updateFinisher duel-field 72 | " + Spare,
            "updateFinisher duel-field 73 | " + Spare,
            "updateFinisher duel-field 74 | " + Spare,
            "updateFinisher duel-field 75 | " + Spare,
            "updateFinisher duel-field 76 | " + Spare,
            "updateFinisher duel-field 77 | " + Spare,
            "updateFinisher duel-field 78 | " + Spare,
            "updateFinisher duel-field 79 | " + Spare,
            "updateFinisher duel-field 80 | " + Spare,
            "updateFinisher duel-field 81 | " + Spare,
            "updateFinisher duel-field 82 | " + Spare,
            "updateFinisher duel-field 83 | " + Spare,
            "updateFinisher duel-field 84 | " + Spare,
            "updateFinisher duel-field 85 | " + Spare,
            "updateFinisher sarhu60 3 | " + Spare,
            "updateFinisher sarhu60 5 | " + Spare,
        };
    }
}
