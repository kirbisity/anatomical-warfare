// Slice C7.5a's golden (Tests/Golden/down-up.json, unity/Tools~/golden/down-up.mjs): every exported function of rising.js, diveroll.js,
// grappling.js, quadruped.js and afflictions.js, called by the JS on the fighters of the committed probe records (Tests/Probes~/c7-5a,
// checked by hash to be the state the JS called them on), called here on the same records loaded into the typed World.
//   pure: the function's result, every double by its bits.
//   ops:  a function that changes the world, alone on a fresh load of its record: its result, and the probe record saved after it
//         (SnapshotCodec.SaveProbe) against the sha256 of the JS's record after the same call: the whole world, bit for bit.
// A call that reaches another slice's placeholder (NotPortedException: DownUpPlaceholders, or a census gap) is counted as blocked,
// by its message, and printed; any other throw or difference fails. A failing op's after-state: run `down-up.mjs --records DIR` and
// set HACS_C75A_RECORDS=DIR for its differences.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class DownUpGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("down-up");
        private static readonly Tables T = Hacs.Sim.Engine.Tables.Load(name => SimFiles.Read("Data", name));

        private static string RecordFile(int site) => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5a", Golden["sites"][site]["record"].Text());

        private static World Load(int site) => new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(RecordFile(site))));

        // ---- results as trees: null, bool, string, double, object[] and Obj (an object's members, by name) ----

        private sealed class Obj : List<KeyValuePair<string, object>>
        {
            /// <summary>An object of `key, value, key, value ...`; a null value of an Optional (`Opt`) is left out, as JSON leaves undefined.</summary>
            public Obj(params object[] pairs)
            {
                for (int i = 0; i < pairs.Length; i += 2)
                    if (!(pairs[i + 1] is Absent)) Add(new KeyValuePair<string, object>((string)pairs[i], pairs[i + 1]));
            }
        }

        private sealed class Absent
        {
        }

        private static readonly Absent Missing = new Absent();

        /// <summary>A key the source leaves undefined when it has no value.</summary>
        private static object Opt(double? value) => value.HasValue ? (object)value.Value : Missing;

        private static object Opt(bool? value) => value.HasValue ? (object)value.Value : Missing;

        private static object Arr(double[] values)
        {
            if (values == null) return null;
            var items = new object[values.Length];
            for (int i = 0; i < values.Length; i++) items[i] = values[i];
            return items;
        }

        private static object Arr(IList<double[]> values)
        {
            if (values == null) return null;
            var items = new object[values.Count];
            for (int i = 0; i < values.Count; i++) items[i] = Arr(values[i]);
            return items;
        }

        private static void Match(DataNode want, object got, string path, List<string> bad)
        {
            switch (got)
            {
                case null:
                    if (!want.IsNull) bad.Add(path + ": got null, want " + Show(want));
                    return;
                case bool b:
                    if (!want.IsBool || want.Bool() != b) bad.Add(path + ": got " + (b ? "true" : "false") + ", want " + Show(want));
                    return;
                case string s:
                    if (!want.IsString || want.Text() != s) bad.Add(path + ": got \"" + s + "\", want " + Show(want));
                    return;
                case int n:
                    // (An id the golden holds as a plain number; any other number is an f64.)
                    if (!want.IsNumber) Match(want, (double)n, path, bad);
                    else if (want.Number() != n) bad.Add(path + ": got " + n + ", want " + Js.NumberToString(want.Number()));
                    return;
                case double d:
                    if (!want.IsString || want.Text().IndexOf(' ') < 0) bad.Add(path + ": got " + Js.NumberToString(d) + ", want " + Show(want));
                    else if (SimFiles.Bits(want) != SimFiles.Canonical(d)) bad.Add(path + ": got " + Js.NumberToString(d) + ", want " + want.Text());
                    return;
                case object[] items:
                    if (!want.IsArray || want.Count != items.Length)
                    {
                        bad.Add(path + ": got an array of " + items.Length + ", want " + Show(want));
                        return;
                    }
                    for (int i = 0; i < items.Length; i++) Match(want[i], items[i], path + "[" + i + "]", bad);
                    return;
                case Obj members:
                    if (!want.IsObject)
                    {
                        bad.Add(path + ": got an object, want " + Show(want));
                        return;
                    }
                    var seen = new HashSet<string>();
                    for (int i = 0; i < members.Count; i++)
                    {
                        seen.Add(members[i].Key);
                        if (!want.Has(members[i].Key)) bad.Add(path + "." + members[i].Key + ": not in the source's result");
                        else Match(want[members[i].Key], members[i].Value, path + "." + members[i].Key, bad);
                    }
                    foreach (KeyValuePair<string, DataNode> member in want.Members) // js-for-of (a test's walk)
                        if (!seen.Contains(member.Key)) bad.Add(path + "." + member.Key + ": missing (the source's is " + Show(member.Value) + ")");
                    return;
                default:
                    throw new ArgumentException(path + ": no tree for " + got.GetType().Name);
            }
        }

        private static string Show(DataNode node) =>
            node.IsNull ? "null" : node.IsBool ? (node.Bool() ? "true" : "false") : node.IsString ? "\"" + node.Text() + "\"" : node.IsArray ? "an array of " + node.Count : node.IsObject ? "an object" : "a number";

        // ---- the C# results, as the source's objects ----

        private static object Tree(RiseForces r) => new Obj("arm", new Obj("l", r.Arm.L, "r", r.Arm.R), "leg", new Obj("l", r.Leg.L, "r", r.Leg.R), "weight", r.Weight);

        private static object Tree(RiseMargins m) => new Obj("braced", m.Braced, "lead", m.Lead, "push", m.Push, "step", m.Step, "kneel", m.Kneel, "stand", m.Stand);

        private static object Tree(PartTarget p) => new Obj("target", Arr(p.Target), "velocity", Arr(p.Velocity));

        private static object Tree(JumpModel j) => new Obj("v", j.V, "height", j.Height, "flight", j.Flight, "force", j.Force, "push", j.Push, "cost", j.Cost, "can", j.Can);

        private static object Tree(DiveRollCapacity c) => new Obj("kg", c.Kg, "jump", Tree(c.Jump), "legLength", c.LegLength, "shortening", c.Shortening, "legs", c.Legs,
            "armForce", c.ArmForce, "armGive", c.ArmGive, "bone", c.Bone, "fold", c.Fold, "loss", c.Loss);

        private static object Tree(DiveRollModel m) => new Obj("phase", m.Phase, "t", m.T, "elapsed", m.Elapsed, "side", m.Side, "diagonal", m.Diagonal, "dir", Arr(m.Dir),
            "lift", m.Lift, "centre", Arr(m.Centre), "v", Arr(m.V), "angle", m.Angle, "spin", m.Spin, "gather", m.Gather, "running", m.Running,
            "capacity", Tree(m.Capacity), "from", Arr(m.From), "flight", m.Flight, "touch", m.Touch, "energy", m.Energy, "slam", m.Slam,
            "travelled", m.Travelled, "outcome", m.Outcome, "gathered", m.Gathered, "stand", Opt(m.Stand), "dive", Opt(m.Dive), "boost", Opt(m.Boost),
            "armRatio", Opt(m.ArmRatio), "contact", Opt(m.Contact), "reach", Opt(m.Reach), "settle", Opt(m.Settle), "carried", Opt(m.Carried), "hurt", Opt(m.Hurt));

        private static object Tree(DiveRollOutlook o) => new Obj("outcome", o.Outcome, "dive", o.Dive, "distance", o.Distance, "seconds", o.Seconds, "slam", o.Slam,
            "armRatio", o.ArmRatio, "carry", o.Carry, "fold", o.Fold, "takeoff", o.Takeoff, "clean", o.Clean);

        private static object Tree(BiteSpec b) => b == null ? null : new Obj("first", Opt(b.First), "every", Opt(b.Every), "pierceShare", Opt(b.PierceShare), "slash", Opt(b.Slash),
            "low", Opt(b.Low), "forceN", b.ForceN, "depth", b.Depth);

        private static object Tree(QuadBody q) => new Obj("gearFoot", Opt(q.GearFoot), "accelKey", Opt(q.AccelKey), "fit", q.Fit, "arm", q.Arm, "leg", q.Leg,
            "hipHeight", q.HipHeight, "shoulderHeight", q.ShoulderHeight, "lean", q.Lean, "power", q.Power, "legPush", q.LegPush, "armPush", q.ArmPush,
            "hand", Arr(q.Hand), "feetOut", q.FeetOut, "top", q.Top, "accel", q.Accel, "gallopFrom", q.GallopFrom, "rearSeconds", q.RearSeconds, "dropSeconds", q.DropSeconds);

        private static object Tree(ColdGround g) => g == null ? null : new Obj("share", g.Share, "tau", g.Tau, "at", g.At, "frozen", g.Frozen);

        private static object Fighters(List<Fighter> fighters)
        {
            var items = new object[fighters.Count];
            for (int i = 0; i < fighters.Count; i++) items[i] = new Obj("fighter", fighters[i].Id);
            return items;
        }

        private static double D(DataNode entry, string key) => SimFiles.Double(entry[key]);

        // ---- the calls ----

        private static object Pure(World world, DataNode e)
        {
            Fighter f = e.Has("fighter") ? world.Fighters[e["fighter"].Int()] : null;
            Fighter o = e.Has("other") ? world.Fighters[e["other"].Int()] : null;
            switch (e["fn"].Text())
            {
                case "riseForces": return Tree(Rising.RiseForces(world, f, D(e, "strength")));
                case "riseMargins": return Tree(e.Has("lead") ? Rising.RiseMargins(world, f, D(e, "strength"), e["lead"].Text()) : Rising.RiseMargins(world, f));
                case "stagePace": return Rising.StagePace(T, D(e, "margin"));
                case "riseTarget": return Tree(Rising.RiseTarget(T, f, e["index"].Int()));
                case "liftMargin":
                {
                    LiftMargin lift = Rising.LiftMargin(T, f.Body, D(e, "scale"));
                    return new Obj("legs", lift.Legs, "arms", lift.Arms, "kg", lift.Kg);
                }
                case "standWobble":
                {
                    Wobble wobble = Rising.StandWobble(T, f);
                    return new Obj("t", wobble.T, "seconds", wobble.Seconds, "size", wobble.Size);
                }
                case "tuckFold": return DiveRoll.TuckFold(T, f.Body);
                case "diveRollBody":
                    return Tree(e.Has("legs")
                        ? DiveRoll.DiveRollBody(world, f, new Sided<double> { L = D(e["legs"], "l"), R = D(e["legs"], "r") }, D(e, "strength"))
                        : DiveRoll.DiveRollBody(world, f));
                case "diveRollModel": return Tree(Model(world, f, e));
                case "stepDiveRollModel":
                {
                    DiveRollModel model = Model(world, f, e);
                    string outcome = null;
                    int steps = 0;
                    for (int n = 0; n < 600 && outcome == null; n++, steps++) outcome = DiveRoll.StepDiveRollModel(T, model, f, D(e, "dt"));
                    return new Obj("steps", steps, "outcome", outcome, "model", Tree(model));
                }
                case "diveRollOutlook": return Tree(DiveRoll.DiveRollOutlook(world, f, D(e, "speed"), D(e, "side")));
                case "wantsDiveRoll": return DiveRoll.WantsDiveRoll(world, f, e.Has("striker") ? world.Fighters[e["striker"].Int()] : null);
                case "grapplingOf": return Grappling.GrapplingOf(T, f);
                case "grappleOver": return Grappling.GrappleOver(T, f, o);
                case "grappleEdge": return Grappling.GrappleEdge(T, f, o);
                case "clinchGrip":
                {
                    ClinchHold hold = Grappling.ClinchGrip(T, f, o);
                    return new Obj("index", hold.Index, "drop", hold.Drop);
                }
                case "shoulderThrowOf":
                {
                    ShoulderThrowOutcome thrown = Grappling.ShoulderThrowOf(world, f, o);
                    return new Obj("lifts", thrown.Lifts, "spare", thrown.Spare, "energy", thrown.Energy, "speed", thrown.Speed);
                }
                case "shootable": return Grappling.Shootable(T, f, o);
                case "biteOf": return Tree(Grappling.BiteOf(T, f));
                case "pinPoints": return Arr(Grappling.PinPoints(f));
                case "pinnedBy": return Fighters(Grappling.PinnedBy(world, f));
                case "neckLow": return Grappling.NeckLow(T, f);
                case "quadBody": return Tree(Quadruped.QuadBody(world, f.Body));
                case "goesOnFours": return Quadruped.GoesOnFours(world, f.Body);
                case "quadWanted": return Quadruped.QuadWanted(world, f);
                case "onFours": return Quadruped.OnFours(f);
                case "quadBearing": return Quadruped.QuadBearing(f);
                case "quadRunSpeed":
                {
                    double? speed = Quadruped.QuadRunSpeed(world, f, e["sprint"].Bool());
                    return speed.HasValue ? (object)speed.Value : null;
                }
                case "quadRush":
                {
                    QuadCharge charge = Quadruped.QuadRush(world, f);
                    return charge == null ? null : new Obj("speed", charge.Speed, "accel", charge.Accel);
                }
                case "handsBase": return Arr(Quadruped.HandsBase(f));
                case "styledCharge": return Quadruped.StyledCharge(f);
                case "nauseaOf": return Afflictions.NauseaOf(f);
                case "staminaCeiling": return Afflictions.StaminaCeiling(f);
                case "nauseaRecovery": return Afflictions.NauseaRecovery(f);
                case "recoverUnder": return Afflictions.RecoverUnder(f, D(e, "gain"));
                case "heaveOf": return Afflictions.HeaveOf(f, D(e, "time"));
                case "chillOf": return Afflictions.ChillOf(f);
                case "coldStrength": return Afflictions.ColdStrength(f);
                case "tissueInsulation": return Afflictions.TissueInsulation(f.Body, D(e, "area"));
                case "frozenToDeath": return Afflictions.FrozenToDeath(f);
                default: throw new ArgumentException("no pure call " + e["fn"].Text());
            }
        }

        private static DiveRollModel Model(World world, Fighter f, DataNode e) =>
            DiveRoll.DiveRollModel(world, f, D(e, "speed"), new[] { SimFiles.Double(e["dir"][0]), SimFiles.Double(e["dir"][1]) },
                new[] { SimFiles.Double(e["centre"][0]), SimFiles.Double(e["centre"][1]), SimFiles.Double(e["centre"][2]) }, D(e, "side"));

        private static object Op(World world, DataNode e)
        {
            Fighter f = world.Fighters[e["fighter"].Int()];
            Fighter o = e.Has("other") ? world.Fighters[e["other"].Int()] : null;
            switch (e["fn"].Text())
            {
                case "restedToRise": return new object[] { Rising.RestedToRise(T, f, D(e, "dt")), Rising.RestedToRise(T, f, D(e, "dt")) };
                case "beginRise":
                    Rising.BeginRise(world, f, e["fromKnees"].Bool());
                    return null;
                case "updateRise": return Rising.UpdateRise(world, f, D(e, "dt"));
                case "riseTarget":
                {
                    var targets = new object[P.Count];
                    for (int part = 0; part < P.Count; part++) targets[part] = Tree(Rising.RiseTarget(T, f, part));
                    return targets;
                }
                case "startDiveRoll": return DiveRoll.StartDiveRoll(world, f);
                case "updateDiveRoll":
                {
                    bool started = DiveRoll.StartDiveRoll(world, f);
                    int count = e["steps"].Int();
                    var steps = new object[count];
                    for (int n = 0; n < count; n++)
                    {
                        var targets = new object[P.Count];
                        for (int part = 0; part < P.Count; part++) targets[part] = Tree(DiveRoll.DiveRollTarget(T, f, part));
                        steps[n] = new Obj("targets", targets, "result", DiveRoll.UpdateDiveRoll(world, f, D(e, "dt")));
                    }
                    return new Obj("started", started, "steps", steps);
                }
                case "holdClinch":
                    Grappling.HoldClinch(world, f);
                    return null;
                case "startPin": return Grappling.StartPin(world, f);
                case "countPin":
                    Grappling.CountPin(world, f, D(e, "dt"));
                    return null;
                case "driveClinch":
                    Grappling.DriveClinch(world, f, o);
                    return null;
                case "throwFromHold":
                    Grappling.ThrowFromHold(world, f, o);
                    return null;
                case "shoulderThrow": return Grappling.ShoulderThrow(world, f, o);
                case "drive":
                    Grappling.Drive(world, f, o, new[] { SimFiles.Double(e["direction"][0]), SimFiles.Double(e["direction"][1]), SimFiles.Double(e["direction"][2]) },
                        D(e, "share"), D(e, "reaction"));
                    return null;
                case "quadPose":
                    Quadruped.QuadPose(world, f, f.Intent, D(e, "dt"));
                    return null;
                case "stepNausea":
                    Afflictions.StepNausea(world, f, D(e, "dt"));
                    return null;
                case "stepCold":
                    Afflictions.StepCold(world, f, f.Heat.Kit, D(e, "made"), D(e, "dry"), D(e, "dt"));
                    return null;
                case "groundContact":
                    return Tree(Afflictions.GroundContactOf(world, f, world.Climate?.Air ?? T.Config.World.Heat.Reference.Air));
                default: throw new ArgumentException("no op " + e["fn"].Text());
            }
        }

        private static string Label(DataNode e, string group, int at)
        {
            var label = new StringBuilder(group + "[" + at + "] " + e["fn"].Text() + " site " + e["site"].Int());
            foreach (KeyValuePair<string, DataNode> member in e.Members) // js-for-of (a test's label)
                if (member.Key != "fn" && member.Key != "site" && member.Key != "out" && member.Key != "after" && member.Key != "threw" && !member.Value.IsObject && !member.Value.IsArray)
                    label.Append(' ').Append(member.Key).Append('=').Append(member.Value.IsString ? member.Value.Text().Split(' ')[0] : member.Value.IsBool ? (member.Value.Bool() ? "true" : "false") : Js.NumberToString(member.Value.Number()));
            return label.ToString();
        }

        /// <summary>A blocked call, counted by its function and the placeholder it reached.</summary>
        private static void Blocked(Dictionary<string, int> blocked, DataNode e, NotPortedException thrown)
        {
            string key = e["fn"].Text() + " <- " + thrown.Message;
            blocked.TryGetValue(key, out int count);
            blocked[key] = count + 1;
        }

        private static void Report(string group, int matched, int total, Dictionary<string, int> blocked)
        {
            TestContext.WriteLine(group + ": " + matched + " of " + total + " match the source bit for bit; " + (total - matched) + " blocked:");
            var lines = new List<string>();
            foreach (KeyValuePair<string, int> pair in blocked) lines.Add("  " + pair.Value + " x " + pair.Key); // js-for-of (a test's report)
            lines.Sort(string.CompareOrdinal);
            for (int i = 0; i < lines.Count; i++) TestContext.WriteLine(lines[i]);
        }

        [Test]
        public void TheRecordsAreTheStatesTheSourceWasCalledOn()
        {
            DataNode sites = Golden["sites"];
            Assert.That(sites.Count, Is.GreaterThan(0));
            for (int site = 0; site < sites.Count; site++)
            {
                World world = Load(site);
                DataNode fighters = sites[site]["fighters"];
                Assert.That(world.Fighters.Count, Is.EqualTo(fighters.Count), RecordFile(site));
                for (int i = 0; i < fighters.Count; i++)
                {
                    Fighter f = world.Fighters[i];
                    Assert.That(f.Id, Is.EqualTo(fighters[i]["id"].Int()), RecordFile(site));
                    Assert.That(f.State, Is.EqualTo(fighters[i]["state"].Text()), RecordFile(site) + " fighter " + i);
                    Assert.That(f.Rise?.Stage, Is.EqualTo(fighters[i]["rise"].IsNull ? null : fighters[i]["rise"].Text()), RecordFile(site) + " fighter " + i);
                    Assert.That(f.Pin != null, Is.EqualTo(fighters[i]["pin"].Bool()), RecordFile(site) + " fighter " + i);
                }
            }
        }

        [Test]
        public void PureFunctionsMatchTheSource()
        {
            DataNode entries = Golden["pure"];
            var worlds = new Dictionary<int, World>();
            var bad = new List<string>();
            var blocked = new Dictionary<string, int>();
            int matched = 0;
            for (int at = 0; at < entries.Count; at++)
            {
                DataNode e = entries[at];
                int site = e["site"].Int();
                if (!worlds.TryGetValue(site, out World world)) worlds[site] = world = Load(site);
                string label = Label(e, "pure", at);
                object got;
                try
                {
                    got = e["fn"].Text() == "groundChills" ? Afflictions.GroundChills(world) : Pure(world, e);
                }
                catch (NotPortedException thrown)
                {
                    Blocked(blocked, e, thrown);
                    continue;
                }
                catch (Exception thrown)
                {
                    bad.Add(label + ": threw " + thrown.GetType().Name + " " + thrown.Message);
                    continue;
                }
                int before = bad.Count;
                Match(e["out"], got, label, bad);
                if (bad.Count == before) matched++;
            }
            Report("pure", matched, entries.Count, blocked);
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
            Assert.That(matched, Is.GreaterThan(0));
        }

        [Test]
        public void OpsMatchTheSourceAndLeaveItsWorld()
        {
            DataNode entries = Golden["ops"];
            string records = Environment.GetEnvironmentVariable("HACS_C75A_RECORDS");
            var bad = new List<string>();
            var blocked = new Dictionary<string, int>();
            int matched = 0;
            for (int at = 0; at < entries.Count; at++)
            {
                DataNode e = entries[at];
                int site = e["site"].Int();
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(RecordFile(site))));
                string label = Label(e, "ops", at);
                object got;
                try
                {
                    got = Op(world, e);
                    if (e.Has("threw"))
                    {
                        bad.Add(label + ": the source threw (" + e["threw"].Text() + "), this did not");
                        continue;
                    }
                }
                catch (NotPortedException thrown)
                {
                    Blocked(blocked, e, thrown);
                    continue;
                }
                catch (Exception thrown)
                {
                    if (!e.Has("threw")) bad.Add(label + ": threw " + thrown.GetType().Name + " " + thrown.Message);
                    continue;
                }
                int before = bad.Count;
                Match(e["out"], got, label, bad);
                string after = codec.SaveProbe(world, Lifetime.Substep).ToJson();
                if (Sha256(after) != e["after"].Text() && bad.Count == before && PinnedToThrowFailedOrder(e) && Sha256(InThrowFailedSourceOrder(after)) == e["after"].Text())
                {
                    // The source's world but for the one key order the census lacks (ShoulderThrowLeavesTheSourcesWorldButThrowFailedsKeyOrder).
                    string key = e["fn"].Text() + " <- " + ThrowFailedOrder;
                    blocked.TryGetValue(key, out int count);
                    blocked[key] = count + 1;
                    continue;
                }
                if (Sha256(after) != e["after"].Text())
                {
                    string detail = "";
                    if (!string.IsNullOrEmpty(records))
                    {
                        DataNode s = Golden["sites"][site];
                        string file = Path.Combine(records, s["fight"].Text() + "-" + s["step"].Int() + "-" + e["fn"].Text() + "-" + e["fighter"].Int() + (e.Has("other") ? "-" + e["other"].Int() : "") + ".json");
                        detail = ": " + string.Join("; ", new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(File.ReadAllText(file)), SnapshotDoc.Parse(after), 20));
                    }
                    bad.Add(label + ": the world after it is not the source's (sha256)" + detail);
                }
                if (bad.Count == before) matched++;
            }
            Report("ops", matched, entries.Count, blocked);
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
            Assert.That(matched, Is.GreaterThan(0));
        }

        // ---- the one difference pinned: throwFailed's key order (census need, needs/c7-5a.md) ----
        // shoulderThrow at subway 700 and 760 (fighter 1 on 0) fails to lift and pushes a throwFailed event (grappling.js:357), world.events[18]
        // of the record after it. SimEvent's [JsKeyOrders] has no order for that kind, so the codec writes it in declaration order,
        // `time,kind,effects,attacker,defender`, where the source writes `time,kind,attacker,defender,effects`. These two ops pass only if
        // the world after, with that one object's keys put in the source's order, is the source's to the byte (its sha256): any other
        // difference fails. DownUpStandInTests.SimEventHasNoKeyOrderForThrowFailed trips when the census gains the order: then drop this.

        private const string ThrowFailedOrder = "SimEvent throwFailed key order (E4)";
        private const int ThrowFailedEvent = 18;

        /// <summary>One of the two ops pinned to throwFailed's key order.</summary>
        private static bool PinnedToThrowFailedOrder(DataNode e)
        {
            DataNode site = Golden["sites"][e["site"].Int()];
            int step = site["step"].Int();
            return e["fn"].Text() == "shoulderThrow" && site["fight"].Text() == "scenario-subway" && (step == 700 || step == 760)
                && e["fighter"].Int() == 1 && e.Has("other") && e["other"].Int() == 0;
        }

        /// <summary>
        /// The probe record `after` with world.events[18] in the source's key order, if it is a throwFailed written
        /// `time,kind,effects,attacker,defender`; else `after` as it is. (attacker and defender are numbers, so no row is renumbered.)
        /// </summary>
        private static string InThrowFailedSourceOrder(string after)
        {
            SnapshotDoc doc = SnapshotDoc.Parse(after);
            SnapshotValue world = Member(doc.Rows[doc.Root], "world");
            if (world.Kind != SnapshotValueKind.Ref) return after;
            SnapshotValue events = Member(doc.Rows[world.Row], "events");
            if (events.Kind != SnapshotValueKind.Ref || doc.Rows[events.Row].Values.Count <= ThrowFailedEvent) return after;
            SnapshotValue thrown = doc.Rows[events.Row].Values[ThrowFailedEvent];
            if (thrown.Kind != SnapshotValueKind.Ref) return after;
            SnapshotRow row = doc.Rows[thrown.Row];
            if (row.Kind != SnapshotRowKind.Object || string.Join(",", row.Keys) != "time,kind,effects,attacker,defender" || Member(row, "kind").Text != "throwFailed") return after;
            string[] source = { "time", "kind", "attacker", "defender", "effects" };
            var values = new List<SnapshotValue>(source.Length);
            for (int k = 0; k < source.Length; k++) values.Add(Member(row, source[k]));
            row.Keys = new List<string>(source);
            row.Values = values;
            return doc.ToJson();
        }

        private static SnapshotValue Member(SnapshotRow row, string key)
        {
            int at = row.Keys == null ? -1 : row.Keys.IndexOf(key);
            return at < 0 ? SnapshotValue.Undefined : row.Values[at];
        }

        [TestCase("scenario-subway", 700)]
        [TestCase("scenario-subway", 760)]
        public void ShoulderThrowLeavesTheSourcesWorldButThrowFailedsKeyOrder(string fight, int step)
        {
            DataNode entries = Golden["ops"];
            DataNode e = null;
            for (int at = 0; at < entries.Count && e == null; at++)
            {
                DataNode site = Golden["sites"][entries[at]["site"].Int()];
                if (site["fight"].Text() == fight && site["step"].Int() == step && PinnedToThrowFailedOrder(entries[at])) e = entries[at];
            }
            Assert.That(e, Is.Not.Null, fight + " " + step + ": no shoulderThrow of fighter 1 on 0 in the golden");
            int index = e["site"].Int();
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(RecordFile(index))));
            object got = Op(world, e);
            var bad = new List<string>();
            Match(e["out"], got, "shoulderThrow", bad);
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
            string after = codec.SaveProbe(world, Lifetime.Substep).ToJson();
            Assert.That(Sha256(after), Is.Not.EqualTo(e["after"].Text()), "the world after is the source's now: drop the throwFailed pin for the strict check");
            Assert.That(Sha256(InThrowFailedSourceOrder(after)), Is.EqualTo(e["after"].Text()), "the world after differs from the source's in more than throwFailed's key order");
            Assert.Inconclusive(fight + " " + step + " shoulderThrow: " + ThrowFailedOrder + ": world.events[" + ThrowFailedEvent + "] is written time,kind,effects,attacker,defender, the source's time,kind,attacker,defender,effects");
        }

        private static string Sha256(string text)
        {
            using (SHA256 hash = SHA256.Create())
            {
                byte[] bytes = hash.ComputeHash(new UTF8Encoding(false).GetBytes(text));
                var hex = new StringBuilder(bytes.Length * 2);
                const string Digits = "0123456789abcdef";
                for (int i = 0; i < bytes.Length; i++) hex.Append(Digits[bytes[i] >> 4]).Append(Digits[bytes[i] & 15]);
                return hex.ToString();
            }
        }
    }
}
