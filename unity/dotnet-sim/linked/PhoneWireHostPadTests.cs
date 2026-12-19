#if !UNITY_5_3_OR_NEWER // dotnet-sim only: it starts a LiveHost over the repo's assets, as TouchDataTests does
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// PHONE-WIRE: the keys the phone's touch controls send. The Buttons fan asks for a move of the style's list by name (`ask-<move>`, through the
    /// click key's own path: LastAsk, a request on the orders), and a press held sends the shove (control.js pressHeld, which touch.js's hold queues on
    /// orders.holds).
    /// </summary>
    public class PhoneWireHostPadTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static SimHost Start(string red)
        {
            var errors = new List<string>();
            var live = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"versus\",\"red\":[\"" + red + "\"],\"blue\":[\"unskilled\"],\"place\":\"colosseum\"},\"seed\":3,\"playAs\":0}");
            live.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty);
            return live.Host;
        }

        private static readonly PadView View = new PadView { Eye = new[] { -5.0, 0 }, At = new[] { -1.0, 0 }, Half = 0.6 };

        private static double _now;

        private static void Press(SimHost host, string key, bool withView = true)
        {
            var tick = new HostTick { Dt = 0.05, Speed = 1, RealNow = _now };
            if (withView) tick.View = View;
            tick.Keys.Add(new PadKey { Key = key, Down = true, T = _now });
            host.Tick(tick);
            _now += 0.05;
        }

        [Test]
        public void AnAskKeyAsksForTheMoveByNameAtItsOwnZoneFromItsOwnGroup()
        {
            SimHost host = Start("boxer");
            Press(host, "g", true); // (a view first, so the side is the screen's)
            List<FightUiMove> moves = host.Pad.StyleMoves();
            Assert.That(moves, Is.Not.Empty, "the style's moves, as the fan lists them");
            List<FightUiGroup> fan = FightUi.Buttons(moves);
            Assert.That(fan[0].Group, Is.EqualTo("straight"), "the web's group order");
            for (int i = 1; i < fan.Count; i++) Assert.That(Array.IndexOf(new[] { "straight", "side", "down", "rising", "low", "push" }, fan[i].Group), Is.GreaterThan(Array.IndexOf(new[] { "straight", "side", "down", "rising", "low", "push" }, fan[i - 1].Group)));
            int asked = 0;
            for (int i = 0; i < moves.Count; i++)
            {
                FightUiMove entry = moves[i];
                // (the key is lower-cased on the way, as every key of the pad is: rHook is asked as `ask-rhook`)
                Press(host, HostPad.AskKey(entry.Move).ToLowerInvariant());
                HostAsk ask = host.Pad.LastAsk;
                Assert.That(ask, Is.Not.Null, entry.Move);
                Assert.That(ask.Move, Is.EqualTo(entry.Move), "the move named, whatever the case of its key");
                Assert.That(ask.Zone, Is.EqualTo(FightUi.ZoneOf(entry)), entry.Move + ": fightUiZoneOf");
                Assert.That(ask.Group, Is.EqualTo(entry.Group), entry.Move);
                Assert.That(Math.Abs(ask.ScreenSide), Is.LessThanOrEqualTo(1));
                asked++;
            }
            Assert.That(asked, Is.GreaterThan(3));
            Console.WriteLine("asked " + asked + " moves by name; the fan: " + fan.Count + " buttons");
        }

        [Test]
        public void AnAskedMoveIsThrownAsThatMoveAndAnUnknownNameAsksNothing()
        {
            SimHost host = Start("boxer");
            Fighter me = host.World.Fighters[0];
            Press(host, "g");
            Press(host, "ask-nosuchmove");
            Assert.That(host.Pad.LastAsk, Is.Null, "no such move in his style: nothing asked");
            Press(host, "ask-cross");
            Assert.That(host.Pad.LastAsk?.Move, Is.EqualTo("cross"));
            string seen = null;
            for (int i = 0; i < 40 && seen == null; i++)
            {
                seen = HostPad.StrikeOf(me);
                host.Tick(new HostTick { Dt = 0.05, Speed = 1, RealNow = _now });
                _now += 0.05;
            }
            Assert.That(seen, Is.EqualTo("cross"), "the blow under way is the one named");
        }

        [Test]
        public void ThePathOfAnAskKeyIsTheClickKeys()
        {
            // the same request on the orders: a click key and the ask key for the move it picks leave the same LastAsk move, zone and group
            SimHost a = Start("boxer");
            Press(a, "g");
            Press(a, HostPad.ClickKey("head", 0));
            HostAsk clicked = a.Pad.LastAsk;
            SimHost b = Start("boxer");
            Press(b, "g");
            Press(b, HostPad.AskKey(clicked.Move).ToLowerInvariant());
            Assert.That(b.Pad.LastAsk.Move, Is.EqualTo(clicked.Move));
            Assert.That(b.Pad.LastAsk.Group, Is.EqualTo(clicked.Group));
        }

        [Test]
        public void AShoveKeyPressesTheShoveOfTheStylesPushAtHisMan()
        {
            SimHost host = Start("boxer");
            Fighter me = host.World.Fighters[0];
            Assert.That(me.FaceAt, Is.Null);
            Press(host, HostPad.ShoveKey);
            Assert.That(me.FaceAt, Is.Not.Null, "pressHeld turned him to the press");
            Assert.That(host.Orders.Orders.Holds, Is.Empty, "the press was taken by the step");
            string seen = null;
            for (int i = 0; i < 30 && seen == null; i++)
            {
                seen = HostPad.StrikeOf(me);
                host.Tick(new HostTick { Dt = 0.02, Speed = 1, RealNow = _now });
                _now += 0.02;
            }
            Assert.That(seen, Is.Not.Null, "a push is thrown");
            Assert.That(host.World.Tables.Moves.All[seen].Push == true || host.World.Tables.Moves.All[seen].Bash == true || seen == "oshi", Is.True, "and it is a push: " + seen);
        }
    }
}
#endif
