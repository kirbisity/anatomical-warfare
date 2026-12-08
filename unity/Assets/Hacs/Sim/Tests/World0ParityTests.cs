// Slice C7.1: world-0 parity. Each createWorld call a fight's setup makes (unity/Tools~/probes-c7-1.mjs: its arguments, and the world it
// returned, as probe records) is made again by Sim.CreateWorld from the same arguments (World0Args), saved, and compared with the JS world byte for byte.
// The committed fights are Tests/Probes~/c7-1; the whole census corpus, written by `probes-c7-1.mjs --corpus <dir>`, runs under
// HACS_WORLD0_DIR (each fight passes, reaches a NotPortedException (listed), or fails with its first differences).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class World0ParityTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-1");

        /// <summary>One createWorld call made again (World0Args): null if the C# world's record is the JS's, else what differs.</summary>
        private static string MadeAgain(string dir, int call)
        {
            World world = World0Args.Make(T, dir, call, out SnapshotCodec codec);
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Carried);
            string text = saved.ToJson();
            string want = File.ReadAllText(Path.Combine(dir, "world0-" + call + ".json"));
            if (text == want) return null;
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(want), saved);
            var report = new StringBuilder();
            for (int i = 0; i < differences.Count && i < 12; i++) report.Append(differences[i]).Append("; ");
            return differences.Count + " difference(s): " + (differences.Count == 0 ? "none by value (key order or encoding)" : report.ToString());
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
