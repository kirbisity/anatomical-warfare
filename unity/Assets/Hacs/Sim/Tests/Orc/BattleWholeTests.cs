// B10a's rows (PLAN-b2 section 3, D47): fights made by the C# from their own world 0 and thought and stepped in C# alone. Fixtures:
// Tests/Probes~/b10-whole/<fight>/, written by unity/Tools~/probes-b10-whole.mjs (--check there) from ORC's recorder: the fight's createWorld
// call (args-0.json, argsrec-0.json, lie-0.json), and
// - a battle's row (run.json: sarhu60 and each level unity/Docs~/lead/B10-TABLE.md shows running to its end at seed 1): D47 (the owner,
//   2026-12-09) judges a battle by running to its end with no stop, not by its hashes (a battle's chaos grows any early difference); the row
//   runs it to a side's win or its steps and fails on any exception (a NotPortedException is a mechanism not ported) or a place not a number;
// - an exact row (hashes.json and last-after-end.json: mounted, a duel, which D47 leaves exact), run as WholeFightTests runs milestone (a)'s:
//   world 0 by OrcFights.Made (the tables the fight runs with, Sim.CreateWorld of the recorded call, the fight's set-up after it); each step
//   the driver's (think then step at 1/60 s, nobody left out), its worldHash compared after the think and after the step; the last step saved
//   inside the step, at after:step:end, and compared whole (exactly); and the verdict at the end (world.over, world.verdict, boutWinner).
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
    public class BattleWholeTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b10-whole");

        /// <summary>Every row the tool wrote, by its folder (sorted).</summary>
        private static IEnumerable<string> Fights()
        {
            var names = new List<string>();
            foreach (string dir in Directory.GetDirectories(Fixtures)) names.Add(Path.GetFileName(dir));
            names.Sort(System.StringComparer.Ordinal);
            return names;
        }

        /// <summary>The exact rows (hashes.json: every step's hashes and the last record; mounted, a duel).</summary>
        private static IEnumerable<string> ExactFights() => Rows("hashes.json");

        /// <summary>The battles' rows (run.json, D47: to the end with no stop; sarhu60 and the levels at seed 1).</summary>
        private static IEnumerable<string> EndFights() => Rows("run.json");

        private static IEnumerable<string> Rows(string file)
        {
            var names = new List<string>();
            foreach (string fight in Fights()) if (File.Exists(Path.Combine(Fixtures, fight, file))) names.Add(fight); // js-for-of
            return names;
        }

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

        [Test]
        public void TheRowsHoldSarhu60AndMounted()
        {
            Assert.That(new List<string>(ExactFights()), Does.Contain("mounted"), "b10-whole holds no exact row for mounted (node unity/Tools~/probes-b10-whole.mjs)");
            Assert.That(new List<string>(EndFights()), Does.Contain("sarhu60"), "b10-whole holds no row for sarhu60 (node unity/Tools~/probes-b10-whole.mjs)");
        }

        /// <summary>
        /// D47's row: the battle from C#'s own world 0 thought and stepped as the corpus driver runs it (probe/corpus.mjs stepOut: think then
        /// step at the row's dt, to a side's win or the row's steps) with no stop (no NotPortedException, no other exception) and every man's
        /// place a number at the end. Its outcome is printed (winner, steps, each side's men not up), not asserted: the statistics judge it.
        /// </summary>
        [TestCaseSource(nameof(EndFights))]
        public void TheBattleRunsToItsEndInCSharpWithNoStop(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "run.json")), "run.json");
            Assert.That(head["fight"].Text(), Is.EqualTo(fight));
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            Assert.That(OrcFights.TableDuel(fight), Is.EqualTo(head["table"].Bool()), fight + ": the table duel's switch, OrcFights' against the recording's");
            var clock = Stopwatch.StartNew();
            World world = OrcFights.Made(T, Ai, fight, dir, out SnapshotCodec _);
            OrderedSet<double> still = OrcFights.Still(fight, world);
            int k = 0;
            string half = "think";
            try
            {
                while (k < steps && Engine.Sim.BoutWinner(world) == null)
                {
                    k++;
                    half = "think";
                    Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, still);
                    half = "step";
                    Stepping.Step(world, dt);
                }
            }
            catch (System.Exception e)
            {
                Assert.Fail(fight + ": stops at step " + k + " (" + half + "): " + e.GetType().Name + ": " + e.Message + " @ " + OrcRunner.SiteOf(e));
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                double[] x = world.Fighters[i].X;
                for (int j = 0; j < x.Length; j++) if (!double.IsFinite(x[j])) Assert.Fail(fight + ": fighter " + i + "'s x[" + j + "] is " + x[j] + " at step " + k);
            }
            int[] down = BattleWhole.DownOf(world);
            TestContext.Progress.WriteLine("to its end " + fight + ": " + world.Fighters.Count + " men, " + k + " of " + steps + " steps from C#'s world 0, winner "
                + (Engine.Sim.BoutWinner(world) ?? "none") + ", down " + down[0] + "/" + down[1] + "; " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
        }

        [TestCaseSource(nameof(ExactFights))]
        public void TheBattleFromCSharpsWorldZeroIsTheJsBattleAtEveryStep(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            Assert.That(head["fight"].Text(), Is.EqualTo(fight));
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            IReadOnlyList<DataNode> hashes = head["hashes"].Items;
            Assert.That(hashes.Count, Is.EqualTo(steps), fight + ": a pair of hashes a step");
            Assert.That(OrcFights.TableDuel(fight), Is.EqualTo(head["table"].Bool()), fight + ": the table duel's switch, OrcFights' against the recording's");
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
            TestContext.Progress.WriteLine("whole " + fight + ": " + world.Fighters.Count + " men, " + steps + " steps from C#'s world 0, every hash the JS's; " + said + "; " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
            Assert.That(failures, Is.Empty, fight + ": " + string.Join(" | ", failures));
        }
    }
}
