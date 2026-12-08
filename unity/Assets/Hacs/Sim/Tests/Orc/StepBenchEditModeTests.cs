// PB0 item 5: the whole-fight bench under the runtime that runs the tests: Unity's Mono in EditMode (the entry point), .NET under dotnet-sim.
// Explicit: a bench, not a check, so no suite runs it unasked. It is unity/bench's `steps` (StepBench.cs) in the test assembly: milestone (a)'s five
// fights made by the C# from world 0 (OrcFights.Made, the committed a12-whole fixtures), thought by Think.ThinkAll and stepped by Stepping.Step;
// a first untimed run checks every hash against the fixture's; three warm-up runs; seven timed runs, each from a world made afresh, the think and
// the step timed apart (Stopwatch around each call; world 0's making, the tables' load and every hash outside the clock), the worldHash after the
// last step checked. The number: the median of the seven runs' mean ms a step. Also the bytes a step the thread allocated (what this runtime's
// GC.GetAllocatedBytesForCurrentThread says), so Mono's count can be read beside CoreCLR's.
//
// Under Unity (the one Unity slot, heavy.sh):
//   Unity.exe -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testFilter Hacs.Sim.Tests.Orc.StepBenchEditMode
//     -testResults <file.xml> -logFile <file.log>
// The table goes to the test's output and to <temp>/hacs-stepbench-<runtime>.md (HACS_STEPBENCH_OUT names another file).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Orc
{
    [Explicit("A bench, not a check: minutes under Mono; run it by name (PB0 item 5)")]
    public class StepBenchEditMode
    {
        private static readonly string[] Five = { "duel-sengoku", "duel-colosseum", "duel-field", "2v2", "staff" };
        private const int Warmups = 3;
        private const int Runs = 7;

        private static string F(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture);

        [Test, Timeout(3600000)]
        public void TheFiveFightsTimedUnderThisRuntime()
        {
            string runtime = Type.GetType("Mono.Runtime") != null ? "mono" : "dotnet";
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            var md = new StringBuilder("| Fight | Men | Steps | Think, ms a step | Step, ms a step | Hashes | B a step |\n|---|---:|---:|---:|---:|---|---:|\n");
            var failures = new List<string>();
            foreach (string fight in Five)
            {
                string dir = Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole", fight);
                DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
                double dt = head["dt"].Number();
                int steps = head["steps"].Int();
                IReadOnlyList<DataNode> hashes = head["hashes"].Items;
                string last = hashes[steps - 1][1].Text();

                // The checking run: every hash, untimed.
                World world = OrcFights.Made(tables, ai, fight, dir, out SnapshotCodec _);
                int men = world.Fighters.Count;
                OrderedSet<double> still = OrcFights.Still(fight, world);
                string differs = null;
                for (int k = 0; k < steps && differs == null; k++)
                {
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                    if (Hacs.Game.WorldHash.Of(world) != hashes[k][0].Text()) differs = "step " + (k + 1) + " after the think";
                    Stepping.Step(world, dt);
                    if (differs == null && Hacs.Game.WorldHash.Of(world) != hashes[k][1].Text()) differs = "step " + (k + 1) + " after the step";
                }
                if (differs != null)
                {
                    failures.Add(fight + ": " + differs);
                    md.Append("| ").Append(fight).Append(" | ").Append(men).Append(" | ").Append(steps).Append(" | no time | no time | differ at ").Append(differs).Append(" | - |\n");
                    continue;
                }
                var think = new double[Runs];
                var step = new double[Runs];
                var bytes = new double[Runs];
                for (int run = -Warmups; run < Runs; run++)
                {
                    world = OrcFights.Made(tables, ai, fight, dir, out SnapshotCodec _);
                    still = OrcFights.Still(fight, world);
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    long thinkTicks = 0, stepTicks = 0;
                    long allocated = GC.GetAllocatedBytesForCurrentThread();
                    for (int k = 0; k < steps; k++)
                    {
                        long a = Stopwatch.GetTimestamp();
                        Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                        long b = Stopwatch.GetTimestamp();
                        Stepping.Step(world, dt);
                        long c = Stopwatch.GetTimestamp();
                        thinkTicks += b - a;
                        stepTicks += c - b;
                    }
                    allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
                    if (Hacs.Game.WorldHash.Of(world) != last) { differs = "run " + run + ": the last hash"; break; }
                    if (run < 0) continue;
                    think[run] = thinkTicks * 1000.0 / Stopwatch.Frequency / steps;
                    step[run] = stepTicks * 1000.0 / Stopwatch.Frequency / steps;
                    bytes[run] = (double)allocated / steps;
                }
                if (differs != null)
                {
                    failures.Add(fight + ": " + differs);
                    md.Append("| ").Append(fight).Append(" | ").Append(men).Append(" | ").Append(steps).Append(" | no time | no time | ").Append(differs).Append(" | - |\n");
                    continue;
                }
                Array.Sort(think);
                Array.Sort(step);
                Array.Sort(bytes);
                md.Append("| ").Append(fight).Append(" | ").Append(men).Append(" | ").Append(steps).Append(" | ").Append(F(think[Runs / 2], "0.0000")).Append(" | ")
                    .Append(F(step[Runs / 2], "0.0000")).Append(" | ").Append(steps).Append(" of ").Append(steps).Append(" | ").Append(F(bytes[Runs / 2], "0")).Append(" |\n");
            }
            md.Append("\n(").Append(runtime).Append(' ').Append(Environment.Version).Append("; the median of ").Append(Runs).Append(" runs after ").Append(Warmups).Append(" warm-ups)\n");
            string file = Environment.GetEnvironmentVariable("HACS_STEPBENCH_OUT");
            if (string.IsNullOrEmpty(file)) file = Path.Combine(Path.GetTempPath(), "hacs-stepbench-" + runtime + ".md");
            File.WriteAllText(file, md.ToString());
            TestContext.Progress.WriteLine(md.ToString());
            TestContext.Progress.WriteLine("written to " + file);
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }
    }
}
