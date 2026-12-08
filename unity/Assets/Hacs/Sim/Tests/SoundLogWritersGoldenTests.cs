using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice AUD-b: audio/log.js's writers (Physics/SoundLog.Writers.cs) against the JS (Tools~/golden/soundlog-writers.mjs ->
    /// Tests/Golden/soundlog-writers.json), on committed B2 frames the golden's replays reach (sha256 of the same text). Each site's rows are
    /// replayed in order on the loaded record: every call's result EXACT (f64 by bits; readSounds' events by their ring slot) and the whole probe
    /// record after it (the world with world.sounds and soundsCount, and engine.audiolog: fellAt, swings, punchesHeard) by sha256. A record
    /// that differs is EXACT BUT THE RING'S HOLES when, with the C#-made ring's nulls written undefined (the JS's `new Array(4096)` holes), it
    /// is the JS's byte for byte: the census' World.Sounds is not [Js(Undefined = true)] (finding: shape-overrides UNDEFINED['world.sounds']),
    /// so a C#-made ring's holes save null; nothing else is let through.
    /// </summary>
    public class SoundLogWritersGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("soundlog-writers");
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");
        private static readonly Regex F64 = new Regex(@"^\S+ [0-9a-f]{16}$");

        /// <summary>Each writer's returns no row reaches, with why (an input no fight or sequence here gives).</summary>
        private static readonly Dictionary<string, string> Unreached = new Dictionary<string, string>
        {
            ["trackPunchSwing:no limb"] = "a punch whose `limb` is undefined (a grapple's P[undefined]) is NaN here; the golden gives no such punch (its record writes limb NaN, not undefined: a census Punch.Limb is a number)",
        };

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static string Text(string path)
        {
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        // ---- the golden's values ----------------------------------------------------------------------------------------------------------------

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");
        private static double Num(DataNode node) => SimFiles.Double(node);

        private static double[] Point(DataNode node)
        {
            var point = new double[node.Count];
            for (int i = 0; i < point.Length; i++) point[i] = Num(node[i]);
            return point;
        }

        private static Fighter Man(World world, DataNode node) => node.IsNull ? null : ManById(world, node["f"].Int());

        private static Fighter ManById(World world, int id)
        {
            foreach (Fighter fighter in world.Fighters) if (fighter.Id == id) return fighter;
            throw new InvalidOperationException("no man " + id);
        }

        private static Weapon Held(Fighter man, string hand) => hand == "weapon" ? man.Weapon : hand == "offWeapon" ? man.OffWeapon : throw new InvalidOperationException(hand);

        /// <summary>A data literal `{ o: [[key, value]...] }` as SoundLog.Data makes one: each key's field set, a key holding undefined logged so.</summary>
        private static Sound Literal(DataNode node, out double[] at)
        {
            at = null;
            var sound = new Sound();
            var keys = new List<string>();
            foreach (DataNode pair in node["o"].Items)
            {
                string key = pair[0].Text();
                DataNode value = pair[1];
                bool undefinedValue = IsUndefined(value);
                keys.Add(undefinedValue ? key + ":u" : key);
                if (undefinedValue) continue;
                switch (key)
                {
                    case "at": at = Point(value); break;
                    case "kind": sound.Kind = value.Text(); break;
                    case "strength": sound.Strength = Num(value); break;
                    case "mass": sound.Mass = Num(value); break;
                    case "who": sound.Who = Num(value); break;
                    case "speed": sound.Speed = Num(value); break;
                    case "length": sound.Length = Num(value); break;
                    case "head": sound.Head = value.Text(); break;
                    case "energy": sound.Energy = Num(value); break;
                    case "covering": sound.Covering = value.Text(); break;
                    case "striker": sound.Striker = value.Text(); break;
                    case "severity": sound.Severity = Num(value); break;
                    default: throw new InvalidOperationException("a literal's key the test cannot set: " + key);
                }
            }
            return SoundLog.Data(sound, keys.ToArray());
        }

        /// <summary>The value of `key` in a literal of soundHit's options, or null.</summary>
        private static DataNode Option(DataNode node, string key)
        {
            foreach (DataNode pair in node["o"].Items) if (pair[0].Text() == key) return pair[1];
            return null;
        }

        // ---- a site, replayed --------------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public readonly OrderedMap<string, int[]> ByFunction = new OrderedMap<string, int[]>(); // exact, holes, failed
            public readonly OrderedMap<string, int> ByReturn = new OrderedMap<string, int>();
            public readonly List<string> Failures = new List<string>();

            public void Add(string fn, string ret, int kind)
            {
                if (!ByFunction.TryGetValue(fn, out int[] counts)) ByFunction[fn] = counts = new int[3];
                counts[kind] += 1;
                string label = fn + ":" + ret;
                ByReturn[label] = (ByReturn.TryGetValue(label, out int n) ? n : 0) + 1;
            }
        }

        /// <summary>The record with the C#-made ring's holes (nulls) written undefined, as the JS's `new Array(4096)` writes them.</summary>
        private static string WithHoles(SnapshotDoc doc)
        {
            SnapshotRow root = doc.Rows[doc.Root];
            SnapshotRow world = doc.Rows[root.Values[root.Keys.IndexOf("world")].Row];
            int at = world.Keys.IndexOf("sounds");
            if (at < 0 || world.Values[at].Kind != SnapshotValueKind.Ref) return doc.ToJson();
            SnapshotRow ring = doc.Rows[world.Values[at].Row];
            for (int i = 0; i < ring.Values.Count; i++) if (ring.Values[i].Kind == SnapshotValueKind.Null) ring.Values[i] = SnapshotValue.Undefined;
            return doc.ToJson();
        }

        private static void Site(DataNode site, Tally tally)
        {
            string file = site["record"].Text();
            string text = Text(Path.Combine(ProbeDir, file));
            Assert.That(Sha256(text), Is.EqualTo(site["sha"].Text()), file + ": not the record the golden was made on (rerun soundlog-writers.mjs)");
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            bool ringMadeHere = world.Sounds == null;
            var kept = new Dictionary<Weapon, double[]>();
            DataNode rows = site["rows"];
            for (int r = 0; r < rows.Count; r++)
            {
                DataNode row = rows[r];
                string op = row["op"].Text();
                string where = site["fight"].Text() + "@" + site["frame"].Int() + " row " + r;
                switch (op)
                {
                    case "ear":
                        world.Ear = new Ear { X = Num(row["x"]), Y = Num(row["y"]), Z = Num(row["z"]), Radius = Num(row["radius"]) };
                        world.JsSet("ear");
                        continue;
                    case "time": world.Time = Num(row["to"]); continue;
                    case "count":
                        world.SoundsCount = Num(row["to"]);
                        world.JsSet("soundsCount");
                        continue;
                    case "state": ManById(world, row["id"].Int()).State = row["value"].Text(); continue;
                    case "tipv":
                    {
                        Fighter man = ManById(world, row["id"].Int());
                        Weapon weapon = Held(man, row["hand"].Text());
                        if (!kept.ContainsKey(weapon)) kept[weapon] = weapon.TipVelocity;
                        if (row.Has("restore")) weapon.TipVelocity = kept[weapon];
                        else if (row["v"].IsNull) weapon.TipVelocity = null;
                        else for (int k = 0; k < 3; k++) weapon.TipVelocity[k] = Num(row["v"][k]);
                        continue;
                    }
                    case "punch":
                    {
                        Fighter man = ManById(world, row["id"].Int());
                        if (row.Has("spec")) man.Punch.Spec = world.Tables.Moves.All[row["spec"].Text()];
                        if (row.Has("t")) man.Punch.T = Num(row["t"]);
                        if (row.Has("landed")) man.Punch.Landed = row["landed"].Bool();
                        continue;
                    }
                    case "call": break;
                    default: throw new InvalidOperationException(where + ": no op " + op);
                }
                string fn = row["fn"].Text();
                string ret = row["ret"].Text();
                string failed = null;
                try
                {
                    failed = Call(world, fn, row["a"], row.Has("r") ? row["r"] : null);
                    if (row.Has("threw")) failed = "the JS threw " + row["threw"].Text() + ", the C# did not";
                }
                catch (Exception e) when (!(e is AssertionException))
                {
                    if (!row.Has("threw")) failed = "threw " + e.GetType().Name + ": " + e.Message;
                }
                int kind = 0;
                if (failed == null)
                {
                    SnapshotDoc doc = codec.SaveProbe(world, Lifetime.Carried);
                    string want = row["sha"].Text();
                    if (Sha256(doc.ToJson()) != want)
                    {
                        if (ringMadeHere && Sha256(WithHoles(doc)) == want) kind = 1;
                        else failed = "the record after it is not the JS's (sha256)";
                    }
                }
                if (failed != null)
                {
                    kind = 2;
                    tally.Failures.Add(where + " " + fn + " (" + ret + "): " + failed);
                }
                tally.Add(fn, ret, kind);
                // (A record that differs is the state every later row starts from: one failure is enough to name.)
                if (failed != null && tally.Failures.Count >= 20) return;
            }
        }

        /// <summary>The call; null when its result is the JS's, else what differs.</summary>
        private static string Call(World world, string fn, DataNode a, DataNode expected)
        {
            switch (fn)
            {
                case "soundEvent":
                {
                    Sound data = Literal(a[1], out double[] at);
                    SoundLog.SoundEvent(world, a[0].Text(), at, data);
                    return null;
                }
                case "readSounds":
                {
                    SoundsRead read = SoundLog.ReadSounds(world, Num(a[0]));
                    if (SimFiles.Canonical(read.Cursor) != SimFiles.Bits(expected["cursor"])) return "cursor " + read.Cursor.ToString("R") + ", the JS's " + expected["cursor"].Text();
                    DataNode events = expected["events"];
                    if (read.Events.Count != events.Count) return read.Events.Count + " events, the JS's " + events.Count;
                    for (int i = 0; i < events.Count; i++)
                    {
                        Sound want = IsUndefined(events[i]) ? null : world.Sounds[(int)Num(events[i])];
                        if (!ReferenceEquals(read.Events[i], want)) return "event " + i + " is not the ring's slot " + (IsUndefined(events[i]) ? "(undefined)" : events[i].Text());
                    }
                    return null;
                }
                case "soundHit":
                {
                    DataNode options = a[4];
                    DataNode covering = Option(options, "covering"), braced = Option(options, "braced"), deltaV = Option(options, "deltaV");
                    SoundLog.SoundHit(world, Man(world, a[0]), Man(world, a[1]), a[2].Text(), Point(a[3]), Num(Option(options, "energy")), Num(Option(options, "impulse")),
                        Option(options, "striker").Text(), covering?.Text(), braced != null && braced.Bool(), deltaV != null ? Num(deltaV) : 0);
                    return null;
                }
                case "soundWound":
                    SoundLog.SoundWound(world, Man(world, a[0]), a[1].Text(), Num(a[2]), Point(a[3]));
                    return null;
                case "cutSeverity":
                {
                    double got = SoundLog.CutSeverity(Num(a[0]));
                    return SimFiles.Canonical(got) == SimFiles.Bits(expected) ? null : "got " + got.ToString("R") + ", the JS's " + expected.Text();
                }
                case "soundVoice":
                    SoundLog.SoundVoice(world, Man(world, a[0]), a[1].Text(), Num(a[2]), a[3].IsNull ? null : Literal(a[3], out double[] _));
                    return null;
                case "soundDown":
                    SoundLog.SoundDown(world, Man(world, a[0]), a[1].Text(), Point(a[2]), Num(a[3]));
                    return null;
                case "soundStep":
                    SoundLog.SoundStep(world, Man(world, a[0]), a[1].Text(), Point(a[2]), Num(a[3]));
                    return null;
                case "trackSwing":
                {
                    Fighter man = Man(world, a[0]);
                    Weapon weapon = Held(man, a[1]["w"][1].Text());
                    SoundLog.TrackSwing(world, man, weapon, a[2].IsNull ? null : Arms.StrokeOf(man, weapon));
                    return null;
                }
                case "trackPunchSwing":
                    SoundLog.TrackPunchSwing(world, Man(world, a[0]));
                    return null;
                default: throw new InvalidOperationException("no writer " + fn);
            }
        }

        // ---- the tests ---------------------------------------------------------------------------------------------------------------------------

        [Test]
        [Timeout(3600000)]   // (Unity's Mono took 588 s at f212e1ee, every value exact (A12 W2d); the framework's default stops a test at 180 s)
        public void EveryWriterCallIsTheJsOnRealWorlds()
        {
            var tally = new Tally();
            DataNode sites = Golden["sites"];
            int calls = 0;
            for (int s = 0; s < sites.Count; s++)
            {
                foreach (DataNode row in sites[s]["rows"].Items) if (row["op"].Text() == "call") calls++;
                Site(sites[s], tally);
            }
            var report = new StringBuilder();
            int exact = 0, holes = 0, failed = 0;
            foreach (KeyValuePair<string, int[]> entry in tally.ByFunction)
            {
                report.Append(entry.Key + ": exact " + entry.Value[0] + ", exact but the ring's holes " + entry.Value[1] + ", failed " + entry.Value[2] + "\n");
                exact += entry.Value[0];
                holes += entry.Value[1];
                failed += entry.Value[2];
            }
            foreach (KeyValuePair<string, int> entry in tally.ByReturn) report.Append("  " + entry.Key + " " + entry.Value + "\n");
            report.Append("calls " + calls + ": exact " + exact + ", exact but the ring's holes " + holes + ", failed " + failed + "\n");
            TestContext.WriteLine(report.ToString());
            Assert.That(tally.Failures, Is.Empty, report + string.Join("\n", tally.Failures));
            Assert.That(exact + holes, Is.EqualTo(calls), "every call replayed");
        }

        [Test]
        public void EveryReturnOfEachWriterIsReached()
        {
            var missing = new List<string>();
            foreach (KeyValuePair<string, DataNode> fn in Golden["returns"].Members)
                foreach (KeyValuePair<string, DataNode> ret in fn.Value.Members)
                {
                    string label = fn.Key + ":" + ret.Key;
                    bool reached = ret.Value.Number() > 0;
                    if (reached && Unreached.ContainsKey(label)) missing.Add(label + " is reached now: drop it from Unreached");
                    if (!reached && !Unreached.ContainsKey(label)) missing.Add(label + " is reached by no row");
                }
            Assert.That(missing, Is.Empty, string.Join("\n", missing));
        }

        [Test]
        public void CutSeverityIsTheSourcesShareOfCutFull()
        {
            // (log.js:211: Math.min(1, joules / CUT_FULL), CUT_FULL 80: the golden's grid is the proof; these name the edges.)
            Assert.That(SoundLog.CutSeverity(40), Is.EqualTo(0.5));
            Assert.That(SoundLog.CutSeverity(80), Is.EqualTo(1));
            Assert.That(SoundLog.CutSeverity(1000), Is.EqualTo(1));
            Assert.That(double.IsNaN(SoundLog.CutSeverity(double.NaN)), Is.True);
        }
    }
}
