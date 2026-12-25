using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice P-INPUT: a played man holding a weapon strikes with it on his attack keys. Each key is pressed in a fresh bout (a versus duel from the
    /// rosters, the man played) and the stroke it starts is read: a weapon's stroke runs on a blade (path "blade").
    /// </summary>
    public class PlayedArmedInputTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static readonly string[] AttackKeys = { "j", "k", "h", "u", "l", "o", "i", "n", "m", ",", "y", "r" };

        /// <summary>The first stroke the key starts for the played man (null: none), after a few steps in a fresh duel.</summary>
        private static string Pressed(string red, string key, out string what)
        {
            var errors = new List<string>();
            var live = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"versus\",\"red\":[\"" + red + "\"],\"blue\":[\"unskilled\"],\"place\":\"colosseum\"},\"seed\":3,\"playAs\":0}");
            live.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start");
            SimHost host = live.Host;
            Fighter me = host.World.Fighters[0];
            var view = new PadView { Eye = new[] { -5.0, 0 }, At = new[] { -1.0, 0 }, Half = 0.6 };
            var press = new HostTick { Dt = 0.05, Speed = 1, RealNow = 0, View = view };
            press.Keys.Add(new PadKey { Key = key, Down = true, T = 0 });
            what = me.Weapon != null && me.Weapon.Held ? me.Weapon.Kind : "(none held)";
            string made = null;
            host.Tick(press);
            for (int i = 0; i < 12 && made == null; i++)
            {
                if (me.Punch != null) made = me.Punch.TypeValue + "/" + me.Punch.Spec.Path;
                else host.Tick(new HostTick { Dt = 0.05, Speed = 1, RealNow = 0.05 * (i + 1) });
            }
            Assert.That(host.Errors, Is.Empty, red + " " + key);
            return made;
        }

        [TestCase("murmillo"), TestCase("halberdier"), TestCase("footSpear"), TestCase("tosei"), TestCase("plate")]
        public void AnArmedManStrikesWithHisWeaponOnHisHandKeys(string roster)
        {
            var report = new StringBuilder();
            foreach (string key in AttackKeys)
            {
                string made = Pressed(roster, key, out string what);
                report.AppendLine(roster + " [" + what + "] " + key + " -> " + (made ?? "nothing"));
                if ("jkuy".IndexOf(key, StringComparison.Ordinal) >= 0)
                    Assert.That(made, Does.EndWith("/blade"), "the hand key " + key + " strikes with the weapon:\n" + report);
            }
            Console.WriteLine(report.ToString());
        }

        [TestCase("murmillo"), TestCase("halberdier"), TestCase("tosei")]
        public void AClickOnHimStrikesWithTheWeapon(string roster)
        {
            foreach (string zone in new[] { "head", "body", "legs" })
                foreach (int side in new[] { -1, 0, 1 })
                {
                    string key = HostPad.ClickKey(zone, side);
                    string made = Pressed(roster, key, out string what);
                    Console.WriteLine(roster + " [" + what + "] " + key + " -> " + (made ?? "nothing"));
                    Assert.That(made, Is.Not.Null, key + " throws something");
                    Assert.That(made, Does.EndWith("/blade").Or.Contain("lowKick").Or.Contain("roundhouse"), key + " is the weapon's or a low kick");
                }
        }

        /// <summary>The view stands behind him: the right key, and the stick (a pad's or a thumb's) thrown right, take him to the right of the screen (Unity's: up x ahead), left to the left.</summary>
        [TestCase("d", 1, 1), TestCase("a", 1, -1), TestCase(null, 1, 1), TestCase(null, -1, -1)]
        public void HeGoesToTheSideThatIsMeant(string key, double thrown, int side)
        {
            var live = new LiveHost(HostData.Value, () => 0, (kind, payload, length) => { });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"versus\",\"red\":[\"tosei\"],\"blue\":[\"unskilled\"],\"place\":\"colosseum\"},\"seed\":3,\"playAs\":0}");
            live.Receive(LivePackets.Start, start, start.Length);
            SimHost host = live.Host;
            Fighter me = host.World.Fighters[0];
            double from = me.X[P.Pelvis * 3 + 2];
            for (int i = 0; i < 20; i++)
            {
                // (behind him, looking along +x)
                var tick = new HostTick { Dt = 0.05, Speed = 1, RealNow = 0.05 * i, View = new PadView { Eye = new[] { -5.0, 0 }, At = new[] { -1.0, 0 }, Half = 0.6 } };
                if (key == null) { tick.HasStick = true; tick.StickDx = thrown; tick.StickDy = 0; tick.StickAmount = 1; }
                else if (i == 0) tick.Keys.Add(new PadKey { Key = key, Down = true, T = 0 });
                host.Tick(tick);
            }
            Assert.That(host.Errors, Is.Empty);
            // (drawn, he looks along Unity's +x: its right is -z)
            double right = -SimSpace.Z(me.X[P.Pelvis * 3 + 2] - from);
            Assert.That(right * side, Is.GreaterThan(0.3), "metres to the side meant");
        }

        /// <summary>The view stands behind him: a click on the right of his man is a cut that begins on his own right (the simulation's -z), one on the left on his left.</summary>
        [TestCase("tosei"), TestCase("plate")]
        public void ACutComesFromTheSideThatIsPressed(string roster)
        {
            foreach (int side in new[] { -1, 1 })
            {
                string made = Pressed(roster, HostPad.ClickKey("body", side), out _);
                Assert.That(made, Is.Not.Null);
                Moves moves = HostData.Value.T.Moves;
                moves.All.TryGetValue(made.Split('/')[0], out MoveSpec spec);
                double begins = moves.BlowSide(spec);
                Console.WriteLine(roster + " " + (side < 0 ? "left" : "right") + " -> " + made + ", begins " + begins);
                Assert.That(begins, Is.EqualTo(-SimSpace.Side * side), made + " from the " + (side < 0 ? "left" : "right"));
            }
        }

        [Test]
        public void AManWithEmptyHandsKeepsHisFistsOnTheSameKeys()
        {
            string made = Pressed("boxer", "j", out string what);
            Assert.That(what, Is.EqualTo("(none held)"));
            Assert.That(made, Is.EqualTo("jab/straight"));
        }
    }
}
