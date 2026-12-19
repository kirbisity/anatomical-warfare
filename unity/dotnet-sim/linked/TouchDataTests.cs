#if !UNITY_5_3_OR_NEWER // dotnet-sim only: it links the viewer's LiveKeys (Hacs.Sim.Tests.csproj), which Unity's Hacs.Sim.Tests assembly does not see
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice U-TOUCHDATA: what the phone controls read and write. The strike under way and the last aimed ask (HostPad.StrikeOf, HostPad.LastAsk, which
    /// CSharpSim hands the viewer), and the analog stick (a tick's `stick`, written by LiveKeys, taken by HostPad.Touch as touch.js handle 224-231 sets
    /// orders.stick): walks at 0.3 and runs at 1.0 by the web's formulas, and a key log with stick ticks replays to the same hash.
    /// </summary>
    public class TouchDataTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static LiveHost Start(string red, out List<string> errors)
        {
            var seen = new List<string>();
            var live = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) seen.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"versus\",\"red\":[\"" + red + "\"],\"blue\":[\"unskilled\"],\"place\":\"colosseum\"},\"seed\":3,\"playAs\":0}");
            live.Receive(LivePackets.Start, start, start.Length);
            errors = seen;
            return live;
        }

        // ---- the shove along the finger's ray, the fan's combo window ------------------------------------------------------------------------

        private static HostTick Press(string key, double t = 0)
        {
            var tick = new HostTick { Dt = 0.05, Speed = 1, RealNow = t, View = new PadView { Eye = new[] { -5.0, 0 }, At = new[] { -1.0, 0 }, Half = 0.6 } };
            tick.Keys.Add(new PadKey { Key = key, Down = true, T = t });
            return tick;
        }

        private static string Num(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void AShoveWithARayAimsAlongItAndWithoutOneAtTheFoe()
        {
            LiveHost live = Start("boxer", out List<string> errors);
            Assert.That(errors, Is.Empty);
            SimHost host = live.Host;
            Fighter me = host.World.Fighters[0], foe = host.World.Fighters[1];
            double[] chest = V3.Lerp(Fighters.Point(foe.X, P.Pelvis), Fighters.Point(foe.X, P.Head), 0.6);

            host.Tick(Press(HostPad.ShoveKey));
            Assert.That(host.Pad.LastShove, Is.EqualTo(chest).Within(1e-9), "no ray: the man he faces");

            // A ray along +x at the foe's waist height, from three metres before him: it meets his body at the waist, not at 0.6 of it.
            double[] waist = Fighters.Point(foe.X, P.Pelvis);
            host.Tick(Press(HostPad.ShovePrefix + Num(waist[0] - 3) + "," + Num(waist[1]) + "," + Num(waist[2]) + ",1,0,0", 0.1));
            Assert.That(host.Pad.LastShove[1], Is.EqualTo(waist[1]).Within(0.02), "the ray's own height on him");
            Assert.That(Math.Abs(host.Pad.LastShove[1] - chest[1]), Is.GreaterThan(0.05));

            // A ray that misses every man: the air before him, within his reach of him and above the floor.
            double[] hips = Fighters.Point(me.X, P.Pelvis);
            host.Tick(Press(HostPad.ShovePrefix + Num(hips[0]) + ",5," + Num(hips[2] + 40) + ",0,-0.1,-1", 0.2));
            double[] air = host.Pad.LastShove;
            double off = Math.Sqrt((air[0] - hips[0]) * (air[0] - hips[0]) + (air[2] - hips[2]) * (air[2] - hips[2]));
            Assert.That(off, Is.LessThanOrEqualTo(Wounding.ReachOf(me) * 0.9 + 1e-9));
            Assert.That(air[1], Is.GreaterThanOrEqualTo(0.15));
        }

        [Test]
        public void AFanButtonPressedAgainWithinTheWindowIsACombo()
        {
            LiveHost live = Start("boxer", out List<string> errors);
            Assert.That(errors, Is.Empty);
            SimHost host = live.Host;
            var moves = host.Pad.StyleMoves();
            string move = null;
            for (int i = 0; i < moves.Count && move == null; i++) if (moves[i].Group != null) move = moves[i].Move;
            Assert.That(move, Is.Not.Null);

            host.Tick(Press(HostPad.AskKey(move)));
            Assert.That(host.Pad.LastAsk.Move, Is.EqualTo(move));
            Assert.That(host.Pad.LastAsk.Again, Is.False, "a first press");
            host.Tick(Press(HostPad.AskAgainKey(move), 0.1));
            Assert.That(host.Pad.LastAsk.Move, Is.EqualTo(move));
            Assert.That(host.Pad.LastAsk.Again, Is.True, "a quick second press of the button");
            Assert.That(FightUi.AgainWithin, Is.EqualTo(0.7));
        }

        // ---- 1 and 2: the strike under way, the last ask --------------------------------------------------------------------------------------

        [Test]
        public void AClickKeyIsTheLastAskAndTheStrikeNameShowsWhileItIsUnderWayAndIsNullAfter()
        {
            LiveHost live = Start("boxer", out List<string> errors);
            Assert.That(errors, Is.Empty);
            SimHost host = live.Host;
            Fighter me = host.World.Fighters[0];
            Assert.That(host.Pad.LastAsk, Is.Null, "nothing asked yet");
            Assert.That(HostPad.StrikeOf(me), Is.Null, "no strike yet");

            var view = new PadView { Eye = new[] { -5.0, 0 }, At = new[] { -1.0, 0 }, Half = 0.6 };
            var press = new HostTick { Dt = 0.05, Speed = 1, RealNow = 0, View = view };
            press.Keys.Add(new PadKey { Key = HostPad.ClickKey("head", 1), Down = true, T = 0 });
            host.Tick(press);
            HostAsk ask = host.Pad.LastAsk;
            Assert.That(ask, Is.Not.Null, "a click key asks");
            Assert.That(ask.Zone, Is.EqualTo("head"));
            Assert.That(ask.ScreenSide, Is.EqualTo(1));
            Assert.That(ask.Move, Is.Not.Null);
            Assert.That(ask.Group, Is.Not.Null.And.AnyOf("straight", "side", "down", "rising", "low", "push"), "the move's FightUiMove.Group");
            Assert.That(ask.At, Is.EqualTo(0).Within(0.1), "the world time it was asked");
            Console.WriteLine("last ask: " + ask.Move + " " + ask.Zone + " side " + ask.ScreenSide + " group " + ask.Group + " at " + ask.At);

            string seen = null;
            int sawNull = 0;
            for (int i = 0; i < 60; i++)
            {
                string name = HostPad.StrikeOf(me);
                if (name != null) seen = seen ?? name;
                else if (seen != null) sawNull++;
                host.Tick(new HostTick { Dt = 0.05, Speed = 1, RealNow = 0.05 * (i + 1) });
            }
            Assert.That(seen, Is.EqualTo(ask.Move), "the strike under way is the move asked, by its name");
            Assert.That(sawNull, Is.GreaterThan(0), "and null once it is over");
            Assert.That(HostPad.StrikeOf(me), Is.Null);
        }

        // ---- 3: the stick -------------------------------------------------------------------------------------------------------------------

        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static SimHost Played(out Fighter me)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            var host = new SimHost(Play.Fresh(), world, () => 0, "sandbox");
            me = world.Fighters[0];
            return host;
        }

        private static string StickTick(double dx, double dy, double amount, bool first)
        {
            var keys = new LiveKeys();
            // (a camera looking along +x, as the tests above: ahead [1, 0], right [0, 1])
            keys.View(-5, 0, -1, 0, 0.6);
            if (first) keys.Play(0);
            keys.Stick(dx, dy, amount);
            return keys.Json();
        }

        private static void Tick(SimHost host, string json, double realNow)
        {
            host.Tick(HostTick.FromJson(1.0 / 60, 1, realNow, json == null ? null : Data.ParseJson(json, "tick")));
        }

        // (The JS's numbers, node on the same man (PRESETS.heavy, createWorld seed 1): stickPace(0.3) = { pace 0.5930232558139534, running false },
        // walkPace(me, 0.3) = 0.8320396175309355; stickPace(1) = { running true, run 1 }, runShare(me, 1) = 1, runShare(me, 0.5) = 0.6427700309868891 at 0.8.)
        [Test]
        public void AStickTickAtPointThreeWalksAtTheWebsWalkPaceAndAtOneRunsAtTheFullRunShare()
        {
            SimHost host = Played(out Fighter me);
            double x0 = me.X[P.Pelvis * 3];
            Tick(host, StickTick(0, -1, 0.3, true), 0);
            Assert.That(host.Orders.Orders.Stick, Is.Not.Null, "the stick is the orders'");
            Assert.That(host.Orders.Orders.Stick.Amount, Is.EqualTo(0.3));
            // (screen up, dy -1: the way the camera looks, +x)
            Assert.That(host.Orders.Orders.Stick.Dir[0], Is.EqualTo(1).Within(1e-12));
            Assert.That(host.Orders.Orders.Stick.Dir[1], Is.EqualTo(0).Within(1e-12));
            Assert.That(me.Running, Is.Not.EqualTo(true), "a walk");
            Assert.That(me.Move, Is.EqualTo(0.5930232558139534).Within(1e-9), "stickPace(0.3).pace of the JS");
            for (int i = 1; i < 90; i++) Tick(host, null, i / 60.0);
            Assert.That(me.Running, Is.Not.EqualTo(true), "still a walk");
            double walked = me.X[P.Pelvis * 3] - x0;

            Tick(host, StickTick(0, -1, 1, false), 2);
            Assert.That(me.Running, Is.EqualTo(true), "the full throw runs");
            Assert.That(me.RunMode, Is.EqualTo(true));
            Assert.That(me.Move, Is.EqualTo(1).Within(1e-9), "runShare(me, 1) of the JS: his sprint");
            for (int i = 1; i < 90; i++) Tick(host, null, 2 + i / 60.0);
            double ran = me.X[P.Pelvis * 3] - x0 - walked;
            Assert.That(ran, Is.GreaterThan(walked * 1.3), "a run goes further than the walk in as many steps");

            // (a fresh man: the run share reads his state, which the sprint above has tired)
            SimHost fresh = Played(out me);
            Tick(fresh, StickTick(0, -1, 0.8, true), 0);
            Assert.That(me.Move, Is.EqualTo(0.6427700309868891).Within(1e-9), "runShare(me, stickPace(0.8).run = 0.5) of the JS");

            Tick(host, "{\"stick\":null}", 5);
            Assert.That(host.Orders.Orders.Stick, Is.Null, "let go");
            Assert.That(host.Errors, Is.Empty);
        }

        [Test]
        public void ATickWithoutAStickLeavesTheOrdersAsTheyWere()
        {
            var keys = new LiveKeys();
            keys.View(-5, 0, -1, 0, 0.6);
            Assert.That(keys.Json(), Does.Not.Contain("stick"), "no stick field unless one was set");
            keys.Stick(0.5, -0.5, 0.75);
            Assert.That(keys.Json(), Does.Contain("\"stick\":{\"dx\":0.5,\"dy\":-0.5,\"amount\":0.75}"));
            keys.Sent();
            Assert.That(keys.Json(), Does.Not.Contain("stick"), "sent once, like the keys");
            keys.StickEnd();
            Assert.That(keys.Json(), Does.Contain("\"stick\":null"));
        }

        // ---- the key log ------------------------------------------------------------------------------------------------------------------

        private static byte[] Payload(double dt, double realNow, string json)
        {
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes(dt));
            bytes.AddRange(BitConverter.GetBytes(1.0));
            bytes.AddRange(BitConverter.GetBytes(realNow));
            bytes.Add(0);
            if (json != null) bytes.AddRange(Encoding.UTF8.GetBytes(json));
            return bytes.ToArray();
        }

        private static string Log(bool withStick)
        {
            var log = new List<string>();
            var keys = new LiveKeys();
            for (int i = 0; i < 240; i++)
            {
                double t = i * 0.05;
                keys.View(-5, 0, -1, 0, 0.6);
                if (i == 0) keys.Play(0);
                if (withStick)
                {
                    if (i == 2) keys.Stick(0.2, -0.9, 0.3);
                    if (i == 40) keys.Stick(-0.6, -0.6, 1);
                    if (i == 90) keys.Stick(0.9, 0.1, 0.8);
                    if (i == 130) keys.StickEnd();
                }
                if (i == 60) keys.Press("j", t);
                if (i == 61) keys.Release("j", t);
                log.Add(keys.Json());
                keys.Sent();
            }
            return string.Join("\n", log);
        }

        private static string Replay(string log)
        {
            LiveHost live = Start("boxer", out List<string> errors);
            Assert.That(errors, Is.Empty);
            string[] ticks = log.Split('\n');
            for (int i = 0; i < ticks.Length; i++)
            {
                byte[] payload = Payload(0.05, i * 0.05, ticks[i]);
                live.Receive(LivePackets.Tick, payload, payload.Length);
            }
            Assert.That(errors, Is.Empty);
            return WorldHash.Of(live.World);
        }

        [Test]
        public void AKeyLogWithStickTicksReplaysToTheSameHashAndTheStickIsWhatMovesIt()
        {
            string log = Log(true);
            Assert.That(log, Does.Contain("\"stick\":{"));
            string first = Replay(log), second = Replay(log);
            Assert.That(second, Is.EqualTo(first), "the same log, the same world");
            string without = Replay(Log(false));
            Assert.That(without, Is.Not.EqualTo(first), "the stick moved the man");
            Assert.That(Replay(Log(false)), Is.EqualTo(without), "a log with no stick is as it was");
            Console.WriteLine("stick log hash " + first + ", the same log with no stick " + without);
        }
    }
}
#endif
