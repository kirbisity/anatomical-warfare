using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A battle watched (nobody played, playAs -1) gets the AI's level of detail, as a played one does (owner, 2026-12-14): the viewer's camera view
    /// goes with each tick (the pad's view), the host puts it in the command (SimHost.Tick, HostPad.ViewNow), and the recording carries it as any
    /// command's field. A headless watch sends no view and has none.
    /// </summary>
    public class WatchedBattleViewTests
    {
        private const int Men = 150, Ticks = 8;

        // (a camera looking at ground well off the two armies: the men are far from what it sees)
        private const string FarView = "{\"view\":{\"eye\":[190,0],\"at\":[200,0],\"half\":0.6}}";

        private static int Counted(World world, string detail)
        {
            int n = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Detail == detail) n++;
            return n;
        }

        private static BigBattleBench.Run Ran(string view)
        {
            BigBattleBench.Run run = BigBattleBench.Start(Men);
            for (int i = 0; i < Ticks; i++) BigBattleBench.Tick(run, i, view);
            Assert.That(run.Errors, Is.Empty);
            return run;
        }

        [Test]
        public void AWatchedBattleWithACameraViewThinksFewerMenInFullThanOneWithoutIt()
        {
            BigBattleBench.Run seen = Ran(FarView);
            BigBattleBench.Run blind = Ran("{}");
            Assert.That(seen.Host.World.LargeBattle, Is.True, "a large battle");
            Assert.That(blind.Host.Host.Command.View, Is.Null, "no camera: no view in the command");
            Assert.That(seen.Host.Host.Command.View, Is.Not.Null, "the camera's view is in the command of a watched battle");
            Assert.That(seen.Host.World.View, Is.Not.Null, "and the world has it");
            int full = Counted(seen.Host.World, "full"), fullBlind = Counted(blind.Host.World, "full");
            Assert.That(fullBlind, Is.GreaterThan(0), "without a view the men are in full detail");
            Assert.That(full, Is.LessThan(fullBlind), "with the view fewer men are in full detail (" + full + " against " + fullBlind + ")");
            Assert.That(Counted(seen.Host.World, "proxy") + Counted(seen.Host.World, "unseen") + Counted(seen.Host.World, "coarse"), Is.GreaterThan(0), "some men are at a lesser detail");
        }

        [Test]
        public void AWatchedBattleWithACameraViewReplaysBitForBitFromItsRecording()
        {
            BigBattleBench.Run run = Ran(FarView);
            string recording = run.Host.Host.RecordingTail();
            string hash = WorldHash.Of(run.Host.World);
            DataNode tail = Data.ParseJson(recording, "the recording");
            Assert.That(tail["hash"].Text(), Is.EqualTo(hash));
            Assert.That(recording, Does.Contain("\"view\":{\"eye\":[190,0]"), "the view is in the recording as a played battle's is");

            // the replay: a fresh world of the same start, each recorded command change applied and each step taken, as sim.js replayRecording does
            BigBattleBench.Run again = BigBattleBench.Start(Men);
            World world = again.Host.World;
            SimCommand command = SimStep.NewCommand();
            var play = BigBattleBench.HostData.Value.Play.Fresh();
            ControlOrders orders = again.Host.Host.Orders.Orders;
            int steps = 0;
            string last = null;
            foreach (DataNode entry in tail["stream"].Items) // js-for-of
            {
                if (entry.Has("h")) { last = entry["h"].Text(); if (steps > 0) Assert.That(WorldHash.Of(world), Is.EqualTo(last), "the hash after step " + steps); }
                else if (entry.Has("s"))
                {
                    Patch(command, entry["s"]);
                    SimStep.StepSim(play, world, command, orders, null, again.Host.Host.Hooks);
                    steps++;
                }
                else if (entry.Has("o") || entry.Has("a")) Assert.That(Canonical(entry.Has("o") ? entry["o"] : null), Is.EqualTo(Canonical(entry.Has("o") ? DataOf(again.Host.Host.Orders.Json()) : null)), "orders as the recording has them");
                else Assert.Fail("an entry this replay does not know");
            }
            Assert.That(steps, Is.EqualTo(tail["steps"].Int()), "the recorded steps");
            Assert.That(steps, Is.GreaterThan(0));
            Assert.That(WorldHash.Of(world), Is.EqualTo(hash), "the replayed world is the watched one, bit for bit");
        }

        private static DataNode DataOf(string json) => Data.ParseJson(json, "orders");

        private static string Canonical(DataNode n) => n == null ? "" : HostRecorder.Json(n);

        private static void Patch(SimCommand c, DataNode change)
        {
            foreach (KeyValuePair<string, DataNode> member in change.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "mode": c.Mode = v.IsNull ? null : v.Text(); break;
                    case "player": c.Player = v.IsNull ? (int?)null : v.Int(); break;
                    case "view":
                        c.View = v.IsNull ? null : new View
                        {
                            Eye = new[] { v["eye"].Items[0].Number(), v["eye"].Items[1].Number() },
                            Ahead = new[] { v["ahead"].Items[0].Number(), v["ahead"].Items[1].Number() },
                            Half = v["half"].Number(),
                            At = v.Has("at") ? new[] { v["at"].Items[0].Number(), v["at"].Items[1].Number() } : null,
                        };
                        break;
                    default: throw new FormatException("command." + member.Key + ": a key this watched battle's replay does not read");
                }
            }
        }
    }
}
