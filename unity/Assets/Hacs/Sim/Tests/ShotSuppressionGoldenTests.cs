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
    /// <summary>
    /// physics/suppression.js (C7.5c) against the JS on the fighters of real probe states (Tools~/golden/shot-suppression.mjs ->
    /// Tests/Golden/shot-suppression.json, as C7.5a's golden/down-up.mjs): the committed records Probes~/c7-5c archers step 100 (before the
    /// arrows) and port step 100 (before the thrown), loaded, and the same calls made on the same men.
    /// - pure: per man, every function that changes nothing, steadyUnderFire with one thing about him changed and put back, a machine's
    ///   feelNearMiss, feelHit and addVolleyShock; the world after them saves as the record again.
    /// - groups: chains of ops, each from the record afresh (one per man, one of the world). Each op: its result, then what it wrote (each
    ///   key's value), then the JS's bits put into what it wrote, after which the save must hash as the JS's record after the op did:
    ///   nothing else written, nothing else differs. The last op of the world's chain strikes a guard with a ball and its event: the JS
    ///   reels (physics.js reelBy), the C# stops at reelBy's placeholder (C7.4b).
    /// Exact but where a number went through `**` or Math.exp (suppressionLevel, volleyShockLevel, suppressedShare, feelHit's felt: System.Math's
    /// last ulp is not V8's, JsMath), at 1e-12 relative, counted (how many are bit-identical all the same).
    /// </summary>
    public class ShotSuppressionGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("shot-suppression");
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5c");

        /// <summary>A number: its bits, or within 1e-12 relative of them (counted).</summary>
        private sealed class Near
        {
            public int Identical, Within;

            public void Check(double actual, DataNode expected, string where)
            {
                double want = SimFiles.Double(expected);
                if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { Identical++; return; }
                bool close = !double.IsNaN(want) && !double.IsInfinity(want) && Math.Abs(actual - want) <= 1e-12 * Js.Max(Math.Abs(actual), Math.Abs(want));
                Assert.That(close, Is.True, where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text() + " (1e-12 relative)");
                Within++;
            }

            /// <summary>A number the source may hold undefined ('u') or null: null here.</summary>
            public void Maybe(double? actual, DataNode expected, string where)
            {
                if (expected.IsNull || (expected.IsString && expected.Text() == "u")) Assert.That(actual, Is.Null, where + ": undefined");
                else
                {
                    Assert.That(actual.HasValue, Is.True, where + ": undefined, the JS has " + expected.Text());
                    Check(actual.Value, expected, where);
                }
            }

            public void Vector(double[] actual, DataNode expected, string where)
            {
                if (expected.IsNull || (expected.IsString && expected.Text() == "u"))
                {
                    Assert.That(actual, Is.Null, where);
                    return;
                }
                Assert.That(actual, Is.Not.Null, where);
                Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
                for (int i = 0; i < actual.Length; i++) Check(actual[i], expected[i], where + "[" + i + "]");
            }
        }

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static bool Undefined(DataNode node) => node.IsNull || (node.IsString && node.Text() == "u");

        private static double[] Vector(DataNode node)
        {
            var v = new double[node.Count];
            for (int i = 0; i < v.Length; i++) v[i] = Num(node[i]);
            return v;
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

        /// <summary>The site's record, checked to be the one the golden was made on, loaded.</summary>
        private static World Load(DataNode site, out SnapshotCodec codec)
        {
            string text = File.ReadAllText(Path.Combine(ProbeDir, site["record"].Text()));
            Assert.That(Sha256(text), Is.EqualTo(site["sha"].Text()), site["record"].Text() + ": not the record the golden was made on (rerun shot-suppression.mjs)");
            codec = new SnapshotCodec(T);
            return codec.LoadProbe(SnapshotDoc.Parse(text));
        }

        private static string Saved(SnapshotCodec codec, World world) => Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson());

        // ---- pure ------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>One thing about him changed, as the generator's VARIANTS: the way to put it back.</summary>
        private static Action Change(World world, Fighter f, string variant)
        {
            switch (variant)
            {
                case "skill":
                {
                    double? kept = f.Body.Skill;
                    f.Body.Skill = 0.9;
                    return () => f.Body.Skill = kept;
                }
                case "running":
                case "runningStill":
                {
                    bool? running = f.Running;
                    double move = f.Move;
                    f.Running = true;
                    f.Move = variant == "running" ? 1 : 0;
                    return () => { f.Running = running; f.Move = move; };
                }
                case "courage":
                {
                    double kept = f.Body.Gear.Courage;
                    f.Body.Gear.Courage = 0.5;
                    return () => f.Body.Gear.Courage = kept;
                }
                case "adrenaline":
                {
                    double? kept = f.Adrenaline;
                    f.Adrenaline = 1.7;
                    return () => f.Adrenaline = kept;
                }
                case "fear":
                {
                    double? kept = f.Fear;
                    f.Fear = 0.5;
                    return () => f.Fear = kept;
                }
                case "discipline":
                {
                    bool had = world.Discipline.TryGetValue(f.Corner, out double kept);
                    world.Discipline[f.Corner] = 0.6;
                    return () =>
                    {
                        if (had) world.Discipline[f.Corner] = kept;
                        else world.Discipline.Remove(f.Corner);
                    };
                }
                case "machine":
                {
                    bool kept = f.Body.Gear.Machine;
                    f.Body.Gear.Machine = true;
                    return () => f.Body.Gear.Machine = kept;
                }
                default: throw new ArgumentException(variant);
            }
        }

        [Test]
        public void EveryFunctionThatChangesNothingOnEveryManOfTheStates()
        {
            DataNode sites = Golden["sites"];
            var worlds = new World[sites.Count];
            var codecs = new SnapshotCodec[sites.Count];
            for (int s = 0; s < sites.Count; s++) worlds[s] = Load(sites[s], out codecs[s]);
            var near = new Near();
            DataNode entries = Golden["pure"];
            for (int i = 0; i < entries.Count; i++)
            {
                DataNode entry = entries[i];
                World world = worlds[(int)entry["site"].Number()];
                Fighter f = world.Fighters[(int)entry["fighter"].Number()];
                string fn = entry["fn"].Text();
                string variant = entry.Has("variant") ? entry["variant"].Text() : null;
                string where = sites[(int)entry["site"].Number()]["fight"].Text() + " f" + f.Id + " " + fn + (variant != null ? " (" + variant + ")" : "");
                Action back = variant != null ? Change(world, f, variant) : null;
                DataNode @out = entry["out"];
                switch (fn)
                {
                    case "steadyUnderFire": near.Check(Suppression.SteadyUnderFire(world, f), @out, where); break;
                    case "suppressionLevel": near.Check(Suppression.SuppressionLevel(world, f), @out, where); break;
                    case "volleyShockLevel": near.Check(Suppression.VolleyShockLevel(world, f), @out, where); break;
                    case "volleyShockFelt": near.Check(Suppression.VolleyShockFelt(world, f), @out, where); break;
                    case "volleyShockShare": near.Check(Suppression.VolleyShockShare(world, f), @out, where); break;
                    case "suppressedShare": near.Check(Suppression.SuppressedShare(world, f), @out, where); break;
                    case "underFireSpread": near.Check(Suppression.UnderFireSpread(world, f), @out, where); break;
                    case "flinchShare": near.Check(Suppression.FlinchShare(f), @out, where); break;
                    case "nearMissable":
                    {
                        Fighter shooter = entry["shooter"].IsNull ? null : world.Fighters[(int)entry["shooter"].Number()];
                        Assert.That(Suppression.NearMissable(shooter, f), Is.EqualTo(@out.Bool()), where);
                        break;
                    }
                    case "missOf":
                    {
                        PathMiss miss = Suppression.MissOf(f, Vector(entry["from"]), Vector(entry["to"]));
                        near.Check(miss.Miss, @out["miss"], where + ".miss");
                        near.Check(miss.S, @out["s"], where + ".s");
                        near.Vector(miss.Point, @out["point"], where + ".point");
                        near.Vector(miss.On, @out["on"], where + ".on");
                        break;
                    }
                    case "feelNearMiss": near.Check(Suppression.FeelNearMiss(world, f, Num(entry["weight"])), @out, where); break;
                    case "feelHit": near.Check(Suppression.FeelHit(world, f, Num(entry["joules"]), Num(entry["momentum"])), @out, where); break;
                    case "addVolleyShock":
                        Suppression.AddVolleyShock(world, f, Num(entry["weight"]));
                        Assert.That(Undefined(@out), Is.True, where);
                        break;
                    default: throw new ArgumentException(fn);
                }
                back?.Invoke();
            }
            for (int s = 0; s < sites.Count; s++)
                Assert.That(Saved(codecs[s], worlds[s]), Is.EqualTo(sites[s]["sha"].Text()), sites[s]["record"].Text() + ": the pure calls changed it");
            TestContext.Progress.WriteLine("suppression pure: " + entries.Count + " calls; numbers " + near.Identical + " bit-identical, " + near.Within + " within 1e-12 relative");
        }

        // ---- groups ------------------------------------------------------------------------------------------------------------------------------------

        private static IEnumerable<TestCaseData> GroupCases()
        {
            DataNode groups = Golden["groups"];
            for (int i = 0; i < groups.Count; i++)
                yield return new TestCaseData(i).SetName("AChainOfOpsWritesWhatTheJsWroteAndNothingElse(" + Golden["sites"][(int)groups[i]["site"].Number()]["fight"].Text() + " " + groups[i]["name"].Text() + ")");
        }

        [TestCaseSource(nameof(GroupCases))]
        public void AChainOfOpsWritesWhatTheJsWroteAndNothingElse(int index)
        {
            DataNode group = Golden["groups"][index];
            DataNode site = Golden["sites"][(int)group["site"].Number()];
            World world = Load(site, out SnapshotCodec codec);
            var near = new Near();
            DataNode ops = group["ops"];
            for (int i = 0; i < ops.Count; i++)
            {
                DataNode op = ops[i];
                string where = site["fight"].Text() + " " + group["name"].Text() + " op " + i + " " + op["fn"].Text() + (op.Has("hit") ? " " + op["hit"].Text() : "");
                if (op.Has("reels"))
                {
                    TheLastBlowOnAGuard(world, op, near, where);
                    continue;
                }
                Run(world, group, op, near, where);
                foreach (KeyValuePair<string, DataNode> written in op["writes"].Members) // js-for-of
                    Written(world, written.Key, written.Value, near, where + " wrote " + written.Key);
                Assert.That(Saved(codec, world), Is.EqualTo(op["after"].Text()), where + ": the record after it, the JS's writes put in, is not the JS's: something else written, or written otherwise");
            }
            TestContext.Progress.WriteLine(site["fight"].Text() + " " + group["name"].Text() + ": " + ops.Count + " ops; numbers " + near.Identical + " bit-identical, " + near.Within + " within 1e-12 relative");
        }

        private static void Run(World world, DataNode group, DataNode op, Near near, string where)
        {
            DataNode @out = op["out"];
            Fighter f = group["fighter"].IsNull ? null : world.Fighters[(int)group["fighter"].Number()];
            switch (op["fn"].Text())
            {
                case "feelNearMiss":
                    near.Check(Suppression.FeelNearMiss(world, f, Num(op["weight"]), Vector(op["at"]), Vector(op["dir"]), Num(op["speed"]), Num(op["miss"]), op["by"].Number()), @out, where);
                    return;
                case "feelNearMisses":
                    for (int k = 0; k < (int)op["times"].Number(); k++) near.Check(Suppression.FeelNearMiss(world, f, Num(op["weight"])), @out[k], where + " #" + k);
                    return;
                case "flinchPose":
                    Suppression.FlinchPose(world.Tables, f, f.Intent);
                    return;
                case "addVolleyShock":
                    Suppression.AddVolleyShock(world, f, Num(op["weight"]));
                    return;
                case "feelHit":
                {
                    SimEvent hit = op["event"].Bool() ? new SimEvent { Effects = new List<string>() } : null;
                    double seconds = Suppression.FeelHit(world, f, Num(op["joules"]), Num(op["momentum"]), op["spared"].Bool(), op["guard"].IsNull ? null : op["guard"].Text(), hit);
                    // (His flinch put back to none, as the source's test does between hits.)
                    f.Flinch = 0;
                    near.Check(seconds, @out["seconds"], where);
                    Effects(hit, @out["effects"], where);
                    return;
                }
                case "halfLifeOn":
                    world.Time += Num(op["by"]);
                    near.Check(Suppression.VolleyShockLevel(world, f), @out["volleyShockLevel"], where + " volleyShockLevel");
                    near.Check(Suppression.SuppressionLevel(world, f), @out["suppressionLevel"], where + " suppressionLevel");
                    near.Check(Suppression.SuppressedShare(world, f), @out["suppressedShare"], where + " suppressedShare");
                    near.Check(Suppression.VolleyShockShare(world, f), @out["volleyShockShare"], where + " volleyShockShare");
                    near.Check(Suppression.UnderFireSpread(world, f), @out["underFireSpread"], where + " underFireSpread");
                    near.Check(Suppression.FlinchShare(f), @out["flinchShare"], where + " flinchShare");
                    return;
                case "feelPasses":
                {
                    // The passes of the men the generator listed (every man but the one the path starts from, in order): missOf of each,
                    // checked against the JS's first.
                    Fighter shooter = op["shooter"].IsNull ? null : world.Fighters[(int)op["shooter"].Number()];
                    double[] from = Vector(op["from"]);
                    double[] to = Vector(op["to"]);
                    DataNode list = op["passed"];
                    var passed = new OrderedMap<double, NearPass>();
                    for (int k = 0; k < list.Count; k++)
                    {
                        DataNode want = list[k];
                        Fighter other = world.Fighters[(int)want["fighter"].Number()];
                        PathMiss miss = Suppression.MissOf(other, from, to);
                        near.Check(miss.Miss, want["miss"], where + " f" + other.Id + " miss");
                        near.Check(miss.S, want["s"], where + " f" + other.Id + " s");
                        near.Vector(miss.Point, want["point"], where + " f" + other.Id + " point");
                        near.Vector(miss.On, want["on"], where + " f" + other.Id + " on");
                        passed[other.Id] = new NearPass { Fighter = other, Miss = miss.Miss, S = miss.S, Point = miss.Point, On = miss.On }.With(Num(op["speed"]), Num(op["joules"]));
                    }
                    Assert.That(Suppression.FeelPasses(world, shooter, passed), Is.EqualTo((int)@out.Number()), where + ": how many flinched");
                    return;
                }
                default: throw new ArgumentException(op["fn"].Text());
            }
        }

        private static void Effects(SimEvent hit, DataNode expected, string where)
        {
            if (expected.IsNull)
            {
                Assert.That(hit, Is.Null, where);
                return;
            }
            var want = new List<string>();
            for (int k = 0; k < expected.Count; k++) want.Add(expected[k].Text());
            Assert.That(hit.Effects, Is.EqualTo(want), where + ": the event's effects");
        }

        /// <summary>The world chain's last op: a ball on a guard with its event. The JS reels him (physics.js reelBy): the C# stops at reelBy's placeholder.</summary>
        private static void TheLastBlowOnAGuard(World world, DataNode op, Near near, string where)
        {
            Fighter f = world.Fighters[(int)op["fighter"].Number()];
            var hit = new SimEvent { Effects = new List<string>() };
            if (op["reels"].Bool())
            {
                var thrown = Assert.Throws<NotPortedException>(() => Suppression.FeelHit(world, f, Num(op["joules"]), Num(op["momentum"]), false, op["guard"].Text(), hit), where);
                Assert.That(thrown.Message, Is.EqualTo("not ported: physics.js:11559 reelBy (C7.4b)"), where);
                return;
            }
            near.Check(Suppression.FeelHit(world, f, Num(op["joules"]), Num(op["momentum"]), false, op["guard"].Text(), hit), op["out"]["seconds"], where);
            Effects(hit, op["out"]["effects"], where);
        }

        /// <summary>A value the op wrote (by the generator's key): the C#'s, compared; then the JS's bits put in its place.</summary>
        private static void Written(World world, string key, DataNode value, Near near, string where)
        {
            string[] parts = key.Split('.');
            switch (parts[0])
            {
                case "time":
                    near.Check(world.Time, value, where);
                    world.Time = Num(value);
                    return;
                case "underFire":
                    Assert.That(world.UnderFire, Is.Not.Null, where);
                    Assert.That(world.UnderFire.TryGetValue(parts[1], out double since), Is.True, where);
                    near.Check(since, value, where);
                    world.UnderFire[parts[1]] = Num(value);
                    return;
                case "nearMisses":
                    Assert.That(world.NearMisses, Is.Not.Null, where);
                    if (parts[1] == "flinches")
                    {
                        near.Check(world.NearMisses.Flinches, value, where);
                        world.NearMisses.Flinches = Num(value);
                    }
                    else
                    {
                        near.Check(world.NearMisses.Seconds, value, where);
                        world.NearMisses.Seconds = Num(value);
                    }
                    return;
                case "events":
                    if (parts.Length == 1)
                    {
                        Assert.That(world.Events.Count, Is.EqualTo((int)Num(value)), where);
                        return;
                    }
                    EventWritten(world.Events[int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)], parts[2], value, near, where);
                    return;
                default:
                {
                    Assert.That(parts[0][0], Is.EqualTo('f'), where);
                    Fighter f = world.Fighters[int.Parse(parts[0].Substring(1), System.Globalization.CultureInfo.InvariantCulture)];
                    string field = parts.Length == 3 ? parts[1] + "." + parts[2] : parts[1];
                    switch (field)
                    {
                        case "suppressed": f.Suppressed = Maybe(f.Suppressed, value, near, where); return;
                        case "suppressedAt": f.SuppressedAt = Maybe(f.SuppressedAt, value, near, where); return;
                        case "volleyShock": f.VolleyShock = Maybe(f.VolleyShock, value, near, where); return;
                        case "volleyShockAt": f.VolleyShockAt = Maybe(f.VolleyShockAt, value, near, where); return;
                        case "underFireAt": f.UnderFireAt = Maybe(f.UnderFireAt, value, near, where); return;
                        case "flinch": f.Flinch = Maybe(f.Flinch, value, near, where); return;
                        case "flinchFor": f.FlinchFor = Maybe(f.FlinchFor, value, near, where); return;
                        case "intent.dip": f.Intent.Dip = Maybe(f.Intent.Dip, value, near, where); return;
                        case "intent.lean": f.Intent.Lean = Maybe(f.Intent.Lean, value, near, where); return;
                        default: throw new ArgumentException(key);
                    }
                }
            }
        }

        /// <summary>A number the source may hold undefined: compared, and the JS's value returned to be put in.</summary>
        private static double? Maybe(double? actual, DataNode value, Near near, string where)
        {
            near.Maybe(actual, value, where);
            return Undefined(value) ? (double?)null : Num(value);
        }

        private static void EventWritten(SimEvent e, string field, DataNode value, Near near, string where)
        {
            switch (field)
            {
                case "time":
                    near.Check(e.Time, value, where);
                    e.Time = Num(value);
                    return;
                case "fighter": e.Fighter = Maybe(e.Fighter, value, near, where); return;
                case "attacker": e.Attacker = Maybe(e.Attacker, value, near, where); return;
                case "seconds": e.Seconds = Maybe(e.Seconds, value, near, where); return;
                case "strength": e.Strength = Maybe(e.Strength, value, near, where); return;
                case "speed": e.Speed = Maybe(e.Speed, value, near, where); return;
                case "normal":
                case "point":
                {
                    double[] actual = field == "normal" ? e.Normal : e.Point;
                    near.Vector(actual, value, where);
                    // (In place: the array the event holds is the one it was given.)
                    if (actual != null) for (int k = 0; k < actual.Length; k++) actual[k] = Num(value[k]);
                    return;
                }
                default: throw new ArgumentException(field);
            }
        }
    }
}
