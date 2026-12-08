// C9m: the two flagship duels made by C#'s own createSim with nothing handed in (Game/FlagshipDuels.cs Create: tools/livesim.mjs NAMED's setup,
// the place's floor from PLACE_ARENAS, the lie of its land from PLACE_ENV (Content/Places/PlaceLieTables, gen-placelie.mjs), the kit level
// from armycost.js (Content/Cost/ArmyCost, gen-armycost.mjs), a fresh process's engine state and memos), against A12's fixtures
// (Tests/Probes~/a12-whole/<fight>/, probes-a12-whole.mjs; WholeFightTests runs the same fights from their recorded createWorld call).
//
// World 0: against the fixture's world 0 (its recorded createWorld call made again, World0Args, with the recorder process's engine state and
// memos), saved at Carried and compared exactly. Equal but for what createSim writes that the replay's createWorld does not (world.largeBattle,
// sim.js:88; world.simQuality, sim.js:91, seen since A5a-null-2 logs its first write) and the memos (D7: a fresh process's against the recorder's warmed ones, which the motion does not read); anything else fails.
// Then the fight from createSim's world 0: the driver's step (replay.mjs:154: thinkAll then step at 1/60 s), both worldHashes at every step
// against the fixture's, to the last, and the verdict there (world.over, world.verdict, boutWinner).
using System;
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
    public class FlagshipCreateSimTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole");

        /// <summary>The two duels livesim.mjs NAMED holds (FlagshipDuels.Named).</summary>
        private static IEnumerable<string> Duels() => new[] { "duel-sengoku", "duel-colosseum" };

        /// <summary>A world-0 difference told apart: under the memos, world.largeBattle, world.simQuality, or anything else.</summary>
        private static string KindOf(SnapshotDifference difference)
        {
            if (difference.Path.StartsWith("memo.", StringComparison.Ordinal) || difference.Path.StartsWith("tables(memo.", StringComparison.Ordinal)) return "memo";
            if (difference.Path == "world.largeBattle") return "largeBattle";
            return difference.Path == "world.simQuality" ? "simQuality" : "other";
        }

        [TestCaseSource(nameof(Duels))]
        public void WorldZeroByCreateSimIsTheFixturesButForLargeBattleAndTheMemos(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            World replay = World0Args.Make(T, dir, 0, out SnapshotCodec replayCodec);
            World made = OrcFights.Flagship(T, fight);
            List<SnapshotDifference> all = new SnapshotDiff { Relative = 0 }.Compare(replayCodec.SaveProbe(replay, Lifetime.Carried), new SnapshotCodec(T).SaveProbe(made, Lifetime.Carried), 100000);
            int memo = 0, largeBattle = 0, simQuality = 0;
            var other = new StringBuilder();
            int others = 0;
            for (int i = 0; i < all.Count; i++)
            {
                switch (KindOf(all[i]))
                {
                    case "memo": memo += 1; break;
                    case "largeBattle": largeBattle += 1; break;
                    case "simQuality": simQuality += 1; break;
                    default:
                        if (others < 16) other.Append(OrcChainRunner.Told(all[i])).Append("; ");
                        others += 1;
                        break;
                }
            }
            TestContext.Progress.WriteLine(fight + " world 0 by createSim against the fixture's: " + all.Count + " differences, " + memo + " under memo., " + largeBattle + " world.largeBattle, " + simQuality + " world.simQuality, " + others + " other");
            Assert.That(others, Is.EqualTo(0), fight + ": world 0 differs beyond the memos, world.largeBattle and world.simQuality: " + other);
            Assert.That(largeBattle, Is.EqualTo(1), fight + ": createSim writes world.largeBattle (sim.js:88), which the replay's createWorld does not");
            Assert.That(made.LargeBattle, Is.False, fight + ": a sandbox duel is no large battle (no level)");
            Assert.That(simQuality, Is.EqualTo(1), fight + ": createSim writes world.simQuality (sim.js:91), which the replay's createWorld does not");
            Assert.That(made.SimQuality, Is.EqualTo("high"), fight + ": livesim.mjs NAMED gives no simQuality, so createSim's 'high' (sim.js:91)");
        }

        [TestCaseSource(nameof(Duels))]
        public void TheFightFromCreateSimsWorldZeroIsTheFixturesAtEveryStepToItsVerdict(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            Assert.That(head["fight"].Text(), Is.EqualTo(fight));
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            IReadOnlyList<DataNode> hashes = head["hashes"].Items;
            Assert.That(hashes.Count, Is.EqualTo(steps), fight + ": a pair of hashes a step");
            Assert.That(head["still"].Count, Is.EqualTo(0), fight + ": the think leaves no man out");
            var clock = Stopwatch.StartNew();

            World world = OrcFights.Flagship(T, fight);
            for (int k = 1; k <= steps; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, OrcFights.Still(fight, world));
                string got = Hacs.Game.WorldHash.Of(world);
                string want = hashes[k - 1][0].Text();
                if (got != want) Assert.Fail(fight + " by createSim: step " + k + " of " + steps + ", after the think: worldHash expected " + want + ", got " + got);
                Stepping.Step(world, dt);
                got = Hacs.Game.WorldHash.Of(world);
                want = hashes[k - 1][1].Text();
                if (got != want) Assert.Fail(fight + " by createSim: step " + k + " of " + steps + ", after the step: worldHash expected " + want + ", got " + got);
            }
            string verdict = OrcWhole.VerdictDiffers(world, head["end"], out string said);
            TestContext.Progress.WriteLine("whole " + fight + " by createSim: " + steps + " steps, every hash the JS's; " + said + "; " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
            Assert.That(verdict, Is.Null, fight + " by createSim: the verdict: " + verdict);
        }
    }
}
