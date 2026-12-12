// PB0 (ENGINE-ROADMAP 5.1, P1's first half): the bytes the substep path allocates on duel-sengoku, counted and pinned as a ceiling (a ratchet).
// The duel is milestone (a)'s, made by the C# from its world 0 (OrcFights.Made, the committed a12-whole fixture) and thought and stepped in C#
// to its last step, as WholeFightTests runs it; a first run warms it (the JIT's, the statics' and the shared tables' first allocations are not
// the step's), then five runs from world 0 are counted: GC.GetAllocatedBytesForCurrentThread at the edges of each substep phase (exact on
// CoreCLR; the probe allocates nothing), and the least of the five is the count. dotnet-sim's `dotnet test` builds Debug, and the JIT does not
// optimize a Debug assembly (no tiering, no Dynamic PGO, no escape analysis), so there the five are equal and the count is the same process to
// process. In a Release build the count is lower (tier-1 code puts an array a method keeps to itself on the stack), falls while the tiering
// settles (hence the least of five) and differs process to process by Dynamic PGO's sampled profiles; it passes under this ceiling, and the
// ratchet's bite is the Debug count's. Each run's worldHash at the last step is checked against the fixture's, so the count is of the JS's fight.
// The same count by phase and by site, with the roadmap's suspects: unity/bench (`alloc`, and `sites` in its counting build).
using System;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class SubstepAllocationTests
    {
        /// <summary>
        /// The ceiling: duel-sengoku's substep path over its 900 steps (7,200 substeps) on CoreCLR (.NET 10), dotnet-sim's Debug build, counted on
        /// pilot-next c59476fb by PB0 (2026-12-08): 190,834,152 B (26,504 B a substep) in every one of five runs in each of three test processes,
        /// so pinned exactly, with no margin; one 48-byte array a substep more (345,600 B) fails it. A ratchet: lowered when a slice removes
        /// allocations, never raised but by the lead's ruling. Raised once, by the lead's ruling, to 190,834,688 B (+536 B over 900 steps) on
        /// cand-m26 (2026-12-08): CENSUS-3c's census fields (world.events[] gained mechanism and state, other census classes their keys) make
        /// objects the substep path allocates larger, the same objects in the same number; the fight's every step hash unchanged. Raised a second
        /// time, by the lead's ruling, to 190,836,296 B (+1,608 B) on cand-m32 (B1b-2): SimEvent's census fields how, stand and from (a JsValue)
        /// make one SimEvent 1,600 B against 1,552 (+48) and Debris' owner and offered 312 against 288 (+24), measured by `new T()` on both trees;
        /// 33 x 48 + 1 x 24 = 1,608, as m26's was 33 x 16 + 8; WholeFightTests and the dense corpus hash-equal at every step. Raised a third
        /// time, by the lead's ruling, to 190,836,560 B (+264 B) on cand-m33 (the night-r2 move, SRC-MOVE-4): night-r2's census gave
        /// world.events[] strikerShare (a double?), and one SimEvent is 1,608 B against 1,600 (+8), measured by `new T()` on b69eb768 and
        /// 472ec2b6; 33 x 8 = 264, the same 33 events; the substep path 190,836,560 B in three processes, five runs each, all equal. Raised a
        /// fourth time, by the lead's ruling, to 190,848,808 B (+12,248 B) on cand-m35 (A5a-null-2b, the setter-logged fields): +792 B are the
        /// presence masks, a SimEvent 1,608 to 1,632 B (+24, measured by 1,000 `new`) on the same 33 substep events; +11,456 B are the key
        /// logs of the 14 substep events now logged where they are made (landed 9, blocked 4, bladeBlock 1; about 818 B an event: a log of
        /// 35 keys 536 B, the params array 304 B, the lists' growth), measured, not derived to the byte; three processes all equal. The
        /// fights' every step record byte-identical; a static key array per literal would take most of the second part back (P1). Raised a
        /// fifth time, by the lead's ruling, to 190,849,128 B (+320 B) on B10b (2026-12-11): SimEvent's census field trunk (bool?,
        /// physics.js:10154) makes one SimEvent 1,640 B against 1,632 (+8) and CutWhere's travel (physics.js:10327) one CutWhere 88 against
        /// 80 (+8); 33 x 8 + 7 x 8 = 320, measured by new T(); with both fields out the count is 190,848,808 B to the byte and the fight's
        /// worldHash unchanged.
        /// </summary>
        private const long Ceiling = 190530528;
        private const int CountedRuns = 5;

        private sealed class SubstepBytes : IPhaseProbe
        {
            public readonly long[] Bytes = new long[Stepping.SubstepPhaseCount];
            /// <summary>The Substeps step phase whole: the substep phases and the loop between them (physics.js:5124-5194).</summary>
            public long Path;
            public long Substeps;
            private long _at, _pathAt;

            public void Before(World world, StepPhase phase)
            {
                if (phase == StepPhase.Substeps) _pathAt = GC.GetAllocatedBytesForCurrentThread();
            }

            public void After(World world, StepPhase phase)
            {
                if (phase == StepPhase.Substeps) Path += GC.GetAllocatedBytesForCurrentThread() - _pathAt;
            }

            public void Before(World world, SubstepPhase phase, in Substep substep)
            {
                if (phase == 0) Substeps += 1;
                _at = GC.GetAllocatedBytesForCurrentThread();
            }

            public void After(World world, SubstepPhase phase, in Substep substep) => Bytes[(int)phase] += GC.GetAllocatedBytesForCurrentThread() - _at;
        }

        [Test]
        public void TheDuelsSubstepPathAllocatesNoMoreThanItsCeiling()
        {
            if (Type.GetType("Mono.Runtime") != null)
                Assert.Ignore("The ceiling is CoreCLR's count (dotnet-sim): Mono's allocator and class library allocate otherwise, and Unity's Mono has no escape analysis; "
                    + "its own count is the EditMode bench's (StepBenchEditMode), not pinned yet");
            const string fight = "duel-sengoku";
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            string dir = Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole", fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            string last = head["hashes"].Items[steps - 1][1].Text();

            Run(tables, ai, fight, dir, dt, steps, null, last);
            SubstepBytes probe = null;
            var runs = new StringBuilder();
            for (int r = 0; r < CountedRuns; r++)
            {
                var run = new SubstepBytes();
                Run(tables, ai, fight, dir, dt, steps, run, last);
                runs.Append(r == 0 ? "" : ", ").Append(run.Path);
                if (probe == null || run.Path < probe.Path) probe = run;
            }

            long total = probe.Path;
            var phases = new StringBuilder();
            for (int q = 0; q < Stepping.SubstepPhaseCount; q++)
                if (probe.Bytes[q] != 0) phases.Append((SubstepPhase)q).Append(' ').Append(probe.Bytes[q] / probe.Substeps).Append(" B, ");
            string told = fight + "'s substep path allocated " + total + " B over its " + steps + " steps (" + probe.Substeps + " substeps: " + (total / probe.Substeps)
                + " B a substep; by phase, a substep: " + phases + "the least of " + CountedRuns + " runs: " + runs + "; the ceiling " + Ceiling + " B)";
            TestContext.Progress.WriteLine(told);
            Assert.That(total, Is.LessThanOrEqualTo(Ceiling), told + ". The ceiling is a ratchet toward roadmap 5.1 P1's 0 bytes a substep, pinned at PB0's count: "
                + "an allocation added on the substep path fails it. Take the allocation out (P1: scratch buffers on the world's engine state where the source's "
                + "object is never kept or compared), or ask the lead; when a slice removes allocations, lower the ceiling to its new count (unity/bench `alloc`).");
        }

        private static void Run(Tables tables, AiData ai, string fight, string dir, double dt, int steps, IPhaseProbe probe, string last)
        {
            World world = OrcFights.Made(tables, ai, fight, dir, out SnapshotCodec _);
            OrderedSet<double> still = OrcFights.Still(fight, world);
            for (int k = 0; k < steps; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                Stepping.Step(world, dt, probe);
            }
            Assert.That(Hacs.Game.WorldHash.Of(world), Is.EqualTo(last), fight + ": the worldHash at its last step is not the fixture's, so the count is not of the JS's fight");
        }
    }
}
