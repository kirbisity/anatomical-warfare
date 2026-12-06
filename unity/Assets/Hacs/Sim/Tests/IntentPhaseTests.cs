using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity for slice C7.3b's step phases (ChooseDetail, PhysicalMen, Proxies, Blocks) and the Prelude's intent stage (updateIntent): the JS
    /// engine's state before (Probes~/c7-3b, written by unity/Tools~/probes-c7-3b.mjs), loaded, the C# run on it, saved, and the save's sha256
    /// compared with the JS record's after (byte-equal: every number by its bits, rng.state exact). A path that reaches another slice's
    /// placeholder is Inconclusive, naming the placeholder.
    /// </summary>
    public class IntentPhaseTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-3b");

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

        private static string AfterHash(string fight, int step, string phase)
        {
            DataNode after = Data.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "after.json")), fight + "/after.json")["tables"]["after"];
            string found = null;
            foreach (KeyValuePair<string, DataNode> record in after.Members) // js-for-of
                if (record.Key.StartsWith("step" + step + "/") && record.Key.EndsWith("-after-" + phase + ".json")) found = record.Value.Text();
            Assert.That(found, Is.Not.Null, fight + " after " + phase);
            return found;
        }

        private static string Before(string fight, int step, string phase)
        {
            string[] files = Directory.GetFiles(Path.Combine(Fixtures, fight, "step" + step), "*-before-" + phase + ".json");
            Assert.That(files.Length, Is.EqualTo(1), fight + " before " + phase);
            return files[0];
        }

        /// <summary>Whether the phase has work at the record: a blow on a block among the step's events; a pose; a tier-3 or 4 fight.</summary>
        private static bool HasWork(World world, StepPhase phase)
        {
            if (phase == StepPhase.Blocks)
            {
                for (int i = (int)(world.BlockCursor ?? 0); i < world.Events.Count; i++)
                {
                    string kind = world.Events[i].Kind;
                    if (kind == "blocked" || kind == "bladeBlock" || kind == "parry" || kind == "beatenThrough" || kind == "deflect") return true;
                }
                return false;
            }
            if (phase == StepPhase.Proxies)
            {
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Detail == FighterDetails.Proxy && Physics.IntentFns.ProxyBeat(world, world.Fighters[i])) return true;
                return false;
            }
            return world.Fighters.Count > 0;
        }

        [TestCase("duel", 97, StepPhase.Blocks, "blocks")]
        [TestCase("duel", 185, StepPhase.Blocks, "blocks")]
        [TestCase("duel", 300, StepPhase.PhysicalMen, "physicalMen")]
        [TestCase("sarhu60", 101, StepPhase.ChooseDetail, "chooseDetail")]
        [TestCase("sarhu60", 101, StepPhase.Proxies, "proxies")]
        public void ThePhaseAloneTakesTheBeforeRecordToTheAfter(string fight, int step, StepPhase phase, string name)
        {
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Before(fight, step, name)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            Assert.That(HasWork(world, phase), Is.True, fight + ": the phase has work at this step");
            try
            {
                Stepping.Run(world, phase, 1.0 / 60);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive("blocked by a placeholder: " + e.Message);
            }
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            if (Sha256(saved.ToJson()) != AfterHash(fight, step, name))
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail(fight + " " + name + ": the save is not the JS's after record; against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }
    }
}
