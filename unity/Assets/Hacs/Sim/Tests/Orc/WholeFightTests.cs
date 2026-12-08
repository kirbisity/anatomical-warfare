// A12's rows (W2c; ENGINE-ROADMAP section 2, PARITY D35: milestone (a)): each of (a)'s five fights made by the C# from its own world 0 and
// thought and stepped in C# alone to its last step, against the JS's run of it. Fixtures: Tests/Probes~/a12-whole/<fight>/, written by
// unity/Tools~/probes-a12-whole.mjs (from ORC's dense recorder; --check there): the fight's createWorld call (args-0.json, argsrec-0.json,
// lie-0.json), every step's two worldHashes (hashes.json) and the last step's after:step:end record (last-after-end.json).
//
// World 0 is Sim.CreateWorld of the recorded call (World0Args) with the staff smash's set-up run in C# after it (OrcFights.SetUp); each step
// is the driver's (unity/Tools~/replay.mjs:154: thinkAll then step at 1/60 s, the staff smash's monk left out of the think), its worldHash
// compared after the think and after the step; the last step is saved inside the step, at after:step:end, and compared whole (exactly: keys
// in order, numbers by their bits, sharing); and the verdict at the end (world.over, world.verdict, boutWinner). A row that differs names the
// first step and half that does.
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Orc
{
    public class WholeFightTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole");

        /// <summary>The five fights, in milestone (a)'s order (probes-a12-whole.mjs FIGHTS).</summary>
        private static readonly string[] Five = { "duel-sengoku", "duel-colosseum", "duel-field", "2v2", "staff" };

        private static IEnumerable<string> Fights() => Five;

        /// <summary>Saves the world at after:step:end, inside the step, when asked to (as ORC saves it: brief-resume-common "Saves inside the step").</summary>
        private sealed class EndSaver : IPhaseProbe
        {
            private readonly SnapshotCodec _codec;
            public bool Save;
            public SnapshotDoc Saved;

            public EndSaver(SnapshotCodec codec) { _codec = codec; }

            public void Before(World world, StepPhase phase) { }

            public void After(World world, StepPhase phase)
            {
                if (Save && phase == StepPhase.End) Saved = _codec.SaveProbe(world, Lifetime.Step);
            }

            public void Before(World world, SubstepPhase phase, in Substep substep) { }

            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }

        [TestCaseSource(nameof(Fights))]
        public void TheFightFromCSharpsWorldZeroIsTheJsFightAtEveryStep(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            Assert.That(head["fight"].Text(), Is.EqualTo(fight));
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            IReadOnlyList<DataNode> hashes = head["hashes"].Items;
            Assert.That(hashes.Count, Is.EqualTo(steps), fight + ": a pair of hashes a step");
            var clock = Stopwatch.StartNew();

            World world = OrcFights.Made(T, Ai, fight, dir, out SnapshotCodec codec);
            // (the men the think leaves out: the fixture's, by index, are OrcFights.Still's)
            OrderedSet<double> still = OrcFights.Still(fight, world);
            DataNode stillGiven = head["still"];
            Assert.That(still.Count, Is.EqualTo(stillGiven.Count), fight + ": the men the think leaves out");
            for (int i = 0; i < stillGiven.Count; i++) Assert.That(still.Contains(world.Fighters[stillGiven[i].Int()].Id), Is.True, fight + ": still man " + i);

            var saver = new EndSaver(codec);
            for (int k = 1; k <= steps; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, OrcFights.Still(fight, world));
                string got = Hacs.Game.WorldHash.Of(world);
                string want = hashes[k - 1][0].Text();
                if (got != want) Assert.Fail(fight + ": step " + k + " of " + steps + ", after the think: worldHash expected " + want + ", got " + got + " (" + clock.Elapsed.TotalSeconds.ToString("0.0") + " s)");
                saver.Save = k == steps;
                Stepping.Step(world, dt, saver);
                got = Hacs.Game.WorldHash.Of(world);
                want = hashes[k - 1][1].Text();
                if (got != want) Assert.Fail(fight + ": step " + k + " of " + steps + ", after the step: worldHash expected " + want + ", got " + got + " (" + clock.Elapsed.TotalSeconds.ToString("0.0") + " s)");
            }

            var failures = new List<string>();
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(dir, "last-after-end.json"))), saver.Saved, 16);
            if (differences.Count > 0)
            {
                var told = new StringBuilder();
                for (int i = 0; i < differences.Count; i++) told.Append(OrcChainRunner.Told(differences[i])).Append("; ");
                failures.Add("step " + steps + "'s after:step:end record: " + differences.Count + (differences.Count >= 16 ? "+" : "") + " difference(s): " + told);
            }
            string verdict = OrcWhole.VerdictDiffers(world, head["end"], out string said);
            if (verdict != null) failures.Add("the verdict: " + verdict);
            TestContext.Progress.WriteLine("whole " + fight + ": " + steps + " steps from C#'s world 0, every hash the JS's; " + said + "; " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
            Assert.That(failures, Is.Empty, fight + ": " + string.Join(" | ", failures));
        }
    }
}
