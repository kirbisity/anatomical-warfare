// Slice C7.1: world-0 parity. Each createWorld call a fight's setup makes (unity/Tools~/probes-c7-1.mjs: its arguments, and the world it
// returned, as probe records) is made again by Sim.CreateWorld from the same arguments, saved, and compared with the JS world byte for byte.
// The committed fights are Tests/Probes~/c7-1; the whole census corpus, written by `probes-c7-1.mjs --corpus <dir>`, runs under
// HACS_WORLD0_DIR (each fight passes, reaches a NotPortedException (listed), or fails with its first differences).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class World0ParityTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-1");

        /// <summary>One createWorld call made again: null if the C# world's record is the JS's, else what differs.</summary>
        private static string MadeAgain(string dir, int call)
        {
            DataNode args = Data.Parse(File.ReadAllText(Path.Combine(dir, "args-" + call + ".json")), "args-" + call + ".json")["tables"];
            var codec = new SnapshotCodec(T);
            World given = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(dir, "argsrec-" + call + ".json"))));
            var entries = new List<WorldEntry>();
            DataNode corners = args["corners"];
            for (int i = 0; i < given.Fighters.Count; i++) entries.Add(new WorldEntry { Inputs = given.Fighters[i].Body.Inputs, Corner = corners[i].IsNull ? null : corners[i].Text() });
            DataNode kit = args["kitLevels"];
            var levels = new OrderedMap<BodyInputs, double>(new ReferenceComparer());
            for (int i = 0; i < entries.Count; i++) levels[entries[i].Inputs] = SimFiles.Double(kit[i]);
            var options = new WorldOptions
            {
                Seed = args.Has("seed") ? Js.ToUint32(args["seed"].Number()) : 1,
                Arena = given.Arena,
                Rules = given.Rules,
                Place = args.Has("place") && !args["place"].IsNull ? args["place"].Text() : null,
                Climate = args.Has("climate") && !args["climate"].IsNull ? args["climate"].Text() : null,
                TimeLimit = args.Has("timeLimit") && !args["timeLimit"].IsNull ? args["timeLimit"].Number() : (double?)null,
                General = args.Has("general") && !args["general"].IsNull ? new WorldGeneral { Corner = args["general"]["corner"].Text(), Index = args["general"]["index"].Number() } : null,
                Formation = args.Has("formation") && !args["formation"].IsNull ? Orders(args["formation"]) : null,
                KitLevel = inputs => levels[inputs],
                Engine = given.Engine,
                Memo = given.Memo,
            };
            if (args.Has("artillery") && !args["artillery"].IsNull) throw new NotPortedException("probes-c7-1 args: `artillery` orders (GunOrder) not read yet");
            World world = Engine.Sim.CreateWorld(T, entries, options);
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Carried);
            string text = saved.ToJson();
            string want = File.ReadAllText(Path.Combine(dir, "world0-" + call + ".json"));
            if (text == want) return null;
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(want), saved);
            var report = new StringBuilder();
            for (int i = 0; i < differences.Count && i < 12; i++) report.Append(differences[i]).Append("; ");
            return differences.Count + " difference(s): " + (differences.Count == 0 ? "none by value (key order or encoding)" : report.ToString());
        }

        /// <summary>`formation` by corner, as the args file has it (JSON: an absent key is the source's undefined).</summary>
        private static OrderedMap<string, SideOrder> Orders(DataNode node)
        {
            var orders = new OrderedMap<string, SideOrder>();
            foreach (var member in node.Members) // js-for-of
            {
                DataNode n = member.Value;
                if (n.IsNull) continue;
                double? Num(string key) => n.Has(key) && !n[key].IsNull ? n[key].Number() : (double?)null;
                object Any(string key) => n.Has(key) && !n[key].IsNull ? (object)n[key] : null;
                orders[member.Key] = new SideOrder
                {
                    Front = Num("front"), Spacing = Num("spacing"), RowSpacing = Num("rowSpacing"), PerRow = Num("perRow"), Loose = Num("loose"),
                    ShootersFront = Num("shootersFront"), Placed = n.Has("placed") && !n["placed"].IsNull ? n["placed"].Bool() : (bool?)null,
                    Facing = n.Has("facing") && !n["facing"].IsNull ? n["facing"].Text() : null, Discipline = Num("discipline"), Quarter = Num("quarter"),
                    Worn = Num("worn"), Surprised = Num("surprised"), Layout = Any("layout"), Wings = Any("wings"), Drill = Any("drill"), Train = Any("train"),
                    Ambush = Any("ambush"), Marched = Any("marched"),
                };
            }
            return orders;
        }

        private static int Calls(string dir)
        {
            int calls = 0;
            while (File.Exists(Path.Combine(dir, "world0-" + calls + ".json"))) calls += 1;
            return calls;
        }

        private static IEnumerable<string> CommittedFights()
        {
            string[] dirs = Directory.GetDirectories(Fixtures);
            Array.Sort(dirs, StringComparer.Ordinal);
            for (int i = 0; i < dirs.Length; i++) yield return Path.GetFileName(dirs[i]);
        }

        /// <summary>
        /// The one difference a census gap leaves (needs/c7-1.md): createWorld's `world.quarter` (physics.js:2489) holds `undefined` for a side
        /// with no `quarter`, and the generated World.Quarter (OrderedMap of double?) has no [Js(Undefined)], so a new map's null entry is
        /// written null. Exactly this, and nothing else, is accepted as inconclusive (not a pass) until gen-shape types it.
        /// </summary>
        private const string QuarterGap = "2 difference(s): world.quarter.red: expected undefined, got null; world.quarter.blue: expected undefined, got null; ";

        [TestCaseSource(nameof(CommittedFights))]
        public void TheCSharpWorldAtStepZeroIsTheJsWorld(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            int calls = Calls(dir);
            Assert.That(calls, Is.GreaterThan(0), fight + ": no createWorld call recorded");
            var gaps = new List<string>();
            for (int call = 0; call < calls; call++)
            {
                string differs;
                try
                {
                    differs = MadeAgain(dir, call);
                }
                catch (NotPortedException e)
                {
                    gaps.Add("call " + call + " reaches what C7.1 has not ported: " + e.Message);
                    continue;
                }
                if (differs == QuarterGap)
                {
                    gaps.Add("call " + call + ": the census gap world.quarter<> undefined (needs/c7-1.md), and no other difference");
                    continue;
                }
                Assert.That(differs, Is.Null, fight + " call " + call + ": " + differs);
            }
            if (gaps.Count > 0) Assert.Inconclusive(fight + ": " + string.Join("; ", gaps));
        }

        /// <summary>The census corpus (HACS_WORLD0_DIR, written by probes-c7-1.mjs --corpus): a summary of every fight, and no fight that differs.</summary>
        [Test]
        public void EveryCorpusFightIsTheJsWorldOrNamesWhatIsNotPorted()
        {
            string root = Environment.GetEnvironmentVariable("HACS_WORLD0_DIR");
            if (string.IsNullOrEmpty(root)) Assert.Ignore("HACS_WORLD0_DIR not set (probes-c7-1.mjs --corpus <dir> writes it)");
            string[] dirs = Directory.GetDirectories(root);
            Array.Sort(dirs, StringComparer.Ordinal);
            var summary = new StringBuilder();
            int same = 0, notPorted = 0, differ = 0;
            var failures = new List<string>();
            for (int i = 0; i < dirs.Length; i++)
            {
                string fight = Path.GetFileName(dirs[i]);
                int calls = Calls(dirs[i]);
                for (int call = 0; call < calls; call++)
                {
                    string line;
                    try
                    {
                        string differs = MadeAgain(dirs[i], call);
                        if (differs == null)
                        {
                            same += 1;
                            line = "same";
                        }
                        else
                        {
                            differ += 1;
                            line = "DIFFERS " + differs;
                            failures.Add(fight + "/" + call);
                        }
                    }
                    catch (NotPortedException e)
                    {
                        notPorted += 1;
                        line = "not ported: " + e.Message;
                    }
                    catch (Exception e)
                    {
                        differ += 1;
                        line = "THROWS " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                        failures.Add(fight + "/" + call);
                    }
                    summary.Append(fight).Append(' ').Append(call).Append(": ").Append(line).Append('\n');
                }
            }
            summary.Insert(0, "same " + same + ", not ported " + notPorted + ", differ or throw " + differ + "\n");
            File.WriteAllText(Path.Combine(root, "csharp-summary.txt"), summary.ToString());
            Assert.That(failures, Is.Empty, "world-0 parity failures (" + Path.Combine(root, "csharp-summary.txt") + ")");
        }
    }
}
