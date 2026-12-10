// Slice G10: the battles C# can start, one function each, each filling in a BattleStart (Viewer/Replays/BattleRecorder.cs): how world 0 is
// made, its driver, its judge. This is the one place a new way of starting a battle joins.
//
//  - args:      a createWorld call the JS recorded (probe/world0.mjs's files: args-0.json, argsrec-0.json, lie-0.json, written by
//               unity/Tools~/live/orc.mjs's dense recorder or by unity/Tools~/battles/jsbattle.mjs), made again by Sim.CreateWorld and the
//               fight's set-up (OrcFights.Made, as WholeFightTests, StepBench `battle` and B10a's BattleWhole make it). Driver `replay`:
//               thinkAll then step at 1/60 s (replay.mjs fights, probe/corpus.mjs stepOut), so the C# run is the JS-recorded run's twin.
//  - createSim: C#'s own createSim from content alone (Game/FlagshipDuels: livesim.mjs NAMED). Driver `sim` (sim.js stepSim with a command
//               that plays nobody, as livesim watches a bout) or `replay`.
//  - level:     B6a's seam. A scenario level's world 0 from the game's own setup: SimSetup.CreateSim(setup with Scenario = key, Seed = seed)
//               over B6a's Content/Scenarios. Not on this base (SimSetup.SimLevel throws at sim.js:64); when B6a merges, Level() makes the
//               BoutSetup and calls it, and nothing else changes.
//
// Every start is judged as the page judges (battleend.js judgeBattle after each step, never on a stage) unless the run asks for none.
using System;
using System.IO;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests;
using Hacs.Sim.Tests.Orc;
using Hacs.Viewer;

namespace Hacs.Battles
{
    /// <summary>What every start is made from, loaded once: the tables, the AI's and control's data, the faces' manifest.</summary>
    internal sealed class BattleData
    {
        public readonly Tables T;
        public readonly AiData Ai;
        public readonly ControlPlay Play;
        public readonly HrplFaceManifest Faces;
        public readonly Func<string, string> ReadData = name => SimFiles.Read("Data", name);

        public BattleData()
        {
            T = HacsPack.LoadTables(ReadData);
            Ai = AiData.Load(ReadData);
            Play = ControlPlay.Load(ReadData, Ai);
            // (the pack's faces' manifest, as the page fetches it: the repository's assets/faces/manifest.json)
            string assets = Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "..", "assets"));
            Faces = HrplFaceManifest.Read(path => File.ReadAllText(Path.Combine(assets, path)));
        }
    }

    internal static class BattleStarts
    {
        public const double Dt = 1.0 / 60;

        /// <summary>A fight tools/simcases.js scaledBattle makes (replay.mjs sarhu60, probe/corpus.mjs battle:&lt;key&gt;).</summary>
        private static bool Scaled(string fight) => fight == "sarhu60" || fight.StartsWith("corpus-battle-", StringComparison.Ordinal);

        /// <summary>
        /// A recorded createWorld call (<paramref name="world0"/>: args-0.json, argsrec-0.json, lie-0.json) made again, then the fight's set-up:
        /// OrcFights.SetUp's, and a scaled battle's man played (tools/simcases.js scaledBattle :62-63: the last of red's men, as StepBench
        /// `battle` sets it) where the set-up has not set him. Driver `replay`.
        /// </summary>
        public static BattleStart Args(BattleData d, string fight, string world0, string title, string place, bool judge)
        {
            OrderedSet<double> still = null;
            return new BattleStart
            {
                Key = fight, Title = title ?? fight, Place = place, Made = "args", Driver = "replay",
                Make = () =>
                {
                    World world = OrcFights.Made(d.T, d.Ai, fight, world0, out SnapshotCodec _);
                    if (Scaled(fight) && world.Perceiver == null)
                    {
                        Fighter lastRed = null;
                        foreach (Fighter f in world.Fighters) if (f.Corner == "red") lastRed = f; // js-for-of
                        world.Perceiver = lastRed?.Id;
                    }
                    still = OrcFights.Still(fight, world);
                    return world;
                },
                Step = world =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(d.Ai, world, Dt, still);
                    Stepping.Step(world, Dt);
                },
                Judge = judge ? Judge(d) : null,
            };
        }

        /// <summary>A flagship duel by C#'s own createSim (FlagshipDuels), stepped by <paramref name="driver"/> (`sim` or `replay`).</summary>
        public static BattleStart CreateSim(BattleData d, string fight, double? seed, string title, string place, string driver, bool judge)
        {
            var start = new BattleStart
            {
                Key = fight, Title = title ?? fight, Place = place, Made = "createSim", Driver = driver,
                Make = () => FlagshipDuels.Create(d.T, d.ReadData, fight, seed) ?? throw new ArgumentException("FlagshipDuels makes no " + fight + " (duel-sengoku, duel-colosseum)"),
                Judge = judge ? Judge(d) : null,
            };
            if (driver == "sim")
            {
                // (livesim's bout watched: sim.js newCommand with the setup's mode and nobody played; control.js newOrders)
                ControlPlay play = d.Play.Fresh();
                SimCommand command = SimStep.NewCommand();
                command.Mode = "sandbox";
                var orders = new ControlOrders();
                start.Step = world => SimStep.StepSim(play, world, command, orders);
            }
            else if (driver == "replay")
            {
                var none = new OrderedSet<double>();
                start.Step = world =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(d.Ai, world, Dt, none);
                    Stepping.Step(world, Dt);
                };
            }
            else throw new ArgumentException("no driver " + driver + " (sim, replay)");
            return start;
        }

        /// <summary>
        /// B6a's seam: a scenario level's world 0 from the game's own setup (sim.js createSim with `scenario: key`). On this base SimSetup.SimLevel
        /// stops at sim.js:64 (B6a ports scenarios.js battleOf and cast.js); when B6a merges this makes the BoutSetup and calls
        /// SimSetup.CreateSim(setup, SimLevel(setup, scenarios), places, call => SimWorld.CreateWorld(...)), driver `sim`.
        /// </summary>
        public static BattleStart Level(BattleData d, string key, double seed) =>
            throw new NotSupportedException("level " + key + " seed " + seed + ": a level's world 0 from the game's own setup is B6a's (SimSetup.SimLevel stops at sim.js:64 on this base); record it from its createWorld call meanwhile (--world0, jsbattle.mjs writes it)");

        /// <summary>battleend.js judgeBattle as the page calls it after a tick (main.js:1496, simworker.js:72): never on a stage.</summary>
        private static Func<World, Verdict> Judge(BattleData d) => world => world.Stage == null ? BattleEnd.JudgeBattle(d.Ai, world) : null;
    }
}
