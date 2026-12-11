using System;
using System.IO;
using System.IO.Compression;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G10: a battle the C# simulation fights, written by <see cref="BattleRecorder"/> and played by the viewer's own reader. The C#'s own
    /// flagship duel (Game/FlagshipDuels, createSim from content alone, stepped by sim.js stepSim as livesim watches a bout) recorded at
    /// replay.mjs's length and unjudged is the JS's replay of it byte for byte (inflated): the frame producer, the file's header, frames and
    /// trailer, and the sim, all at once. Judged, a fight's record holds the world's men and sides, ends its tail after the C#'s own verdict, and
    /// its last frame puts every man's body where the world has it. A stop ends the record at the last whole frame.
    /// </summary>
    public class CSharpBattleTests
    {
        private const string SengokuTitle = "Duel in Sekigahara's wood in mist: plate knight against a Tosei samurai (the same duel, seed 7, in the sengoku clearing)";

        private static LiveHostData Data => CSharpSim.Data;

        private static string Replays => Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays");

        /// <summary>A flagship duel made by createSim and stepped by stepSim with nobody played (livesim's watched bout); <paramref name="made"/> hears its world.</summary>
        private static BattleStart Flagship(string fight, string title, string place, bool judge, Action<World> made = null, Func<int, bool> stopAt = null)
        {
            ControlPlay play = Data.Play.Fresh();
            SimCommand command = SimStep.NewCommand();
            command.Mode = "sandbox";
            var orders = new ControlOrders();
            int steps = 0;
            return new BattleStart
            {
                Key = fight, Title = title, Place = place, Made = "createSim", Driver = "sim",
                Make = () =>
                {
                    World world = FlagshipDuels.Create(Data.T, Data.ReadData, fight);
                    made?.Invoke(world);
                    return world;
                },
                Step = world =>
                {
                    steps++;
                    if (stopAt != null && stopAt(steps)) throw new NotPortedException("G10's test: a stop at step " + steps);
                    SimStep.StepSim(play, world, command, orders);
                },
                Judge = judge ? world => BattleEnd.JudgeBattle(Data.Ai, world) : (Func<World, Verdict>)null,
            };
        }

        private static byte[] Inflate(byte[] file)
        {
            using var input = new MemoryStream(file);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }

        [Test]
        public void TheCSharpFlagshipDuelUnjudgedIsTheJsReplayByteForByte()
        {
            byte[] file = BattleRecorder.RecordBytes(Data.T, Data.Faces, Flagship("duel-sengoku", SengokuTitle, "sengoku", false), new BattleRun { Steps = 900 }, out BattleResult result);
            Assert.That(result.Stop, Is.Null, "the duel ran its 900 steps");
            Assert.That(result.Frames, Is.EqualTo(901));
            byte[] ours = Inflate(file);
            byte[] theirs = Inflate(File.ReadAllBytes(Path.Combine(Replays, "duel-sengoku.bytes")));
            int at = 0;
            while (at < ours.Length && at < theirs.Length && ours[at] == theirs[at]) at++;
            Assert.That(at == ours.Length && at == theirs.Length, Is.True, "the C# record and replay.mjs's differ at byte " + at + " of " + ours.Length + " and " + theirs.Length);
        }

        [Test]
        public void AJudgedFightsRecordHoldsTheWorldsMenAndEndsItsTailAfterTheVerdict()
        {
            World world = null;
            var run = new BattleRun { TailSeconds = 1, MaxSteps = 3600 };
            byte[] file = BattleRecorder.RecordBytes(Data.T, Data.Faces, Flagship("duel-colosseum", "the Colosseum's duel, C#", "colosseum", true, w => world = w), run, out BattleResult result);
            Assert.That(result.Stop, Is.Null);
            Assert.That(world.Verdict, Is.Not.Null, "the duel is decided within 60 s");
            Assert.That(result.Verdict, Is.SameAs(world.Verdict), "the record's verdict is the C# run's own");
            Assert.That(result.VerdictStep, Is.GreaterThan(0));
            Assert.That(result.Steps, Is.EqualTo(result.VerdictStep + 60), "fought on one second after the verdict");
            RecordedJsFrames replay = RecordedJsFrames.FromBytes(file);
            Assert.That(replay.FrameCount, Is.EqualTo(result.Steps + 1), "a frame a step, and world 0");
            Assert.That(replay.FighterCount, Is.EqualTo(world.Fighters.Count));
            Assert.That(replay.Events.Count, Is.EqualTo(result.Events));
            int[] last = replay.AbsoluteChannels(replay.FrameCount - 1);
            for (int f = 0; f < world.Fighters.Count; f++)
            {
                Assert.That(replay.Fighter(f).Corner, Is.EqualTo(world.Fighters[f].Corner == "red" ? 0 : 1), "fighter " + f + "'s side");
                for (int i = 0; i < 45; i++)
                    Assert.That(last[replay.ChannelStart(f) + i], Is.EqualTo((int)HrplFrames.Quantise(world.Fighters[f].X[i])), "fighter " + f + "'s particle channel " + i + " at the last frame");
            }
        }

        [Test]
        public void AStopEndsTheRecordAtTheLastWholeFrame()
        {
            byte[] file = BattleRecorder.RecordBytes(Data.T, Data.Faces, Flagship("duel-sengoku", SengokuTitle, "sengoku", true, stopAt: step => step == 5), new BattleRun(), out BattleResult result);
            Assert.That(result.Stop, Is.InstanceOf<NotPortedException>());
            Assert.That(result.StopStep, Is.EqualTo(5));
            Assert.That(result.Steps, Is.EqualTo(4));
            RecordedJsFrames replay = RecordedJsFrames.FromBytes(file);
            Assert.That(replay.FrameCount, Is.EqualTo(5), "world 0 and the four steps before the stop");
        }

        [Test]
        public void AStrideOfTwoRecordsEveryOtherStep()
        {
            byte[] file = BattleRecorder.RecordBytes(Data.T, Data.Faces, Flagship("duel-sengoku", SengokuTitle, "sengoku", false), new BattleRun { Steps = 20, Stride = 2 }, out BattleResult result);
            RecordedJsFrames replay = RecordedJsFrames.FromBytes(file);
            Assert.That(replay.FrameCount, Is.EqualTo(11));
            Assert.That(replay.Stride, Is.EqualTo(2));
            Assert.That(replay.FrameSeconds, Is.EqualTo(2f / 60f).Within(1e-6f));
        }
    }
}
