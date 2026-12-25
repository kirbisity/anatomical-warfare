using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A man on his hands and knees starts nothing that wants his feet: the charge (the key R), the shot at the legs, the clinch.</summary>
    public class CrawlChargeTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        /// <summary>The player 3 m from a still man, on his knees or not; the charge asked for once; how far he came in 1.5 s and whether he charged.</summary>
        private static (bool Charged, double Came) Charge(string preset, bool crawling)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Hacs.Sim.Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            Fighter me = world.Fighters[0];
            Hacs.Sim.Engine.Sim.PlaceFighter(me, 0, 0);
            Hacs.Sim.Engine.Sim.PlaceFighter(world.Fighters[1], 3, 0);
            bool charged = false;
            void Step(double seconds) => Hacs.Sim.Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                ControlFns.DirectFighter(k, w, me, orders, dt);
                charged |= me.Rush != null;
            });
            Step(0.3);
            if (crawling)
            {
                Assert.That(ControlFns.PlayerCrawl(world, me, true), Is.True, preset + ": down on his knees");
                Step(1);
            }
            string rush = T.Moves.All.First(entry => entry.Value.Kind == "rush").Key;
            double from = me.X[P.Pelvis * 3];
            orders.Requests.Add(new ControlRequest { Move = rush, Zone = "body", Strength = "quick", At = world.Time });
            for (int i = 0; i < 90; i += 1) Step(1.0 / 60);
            return (charged, me.X[P.Pelvis * 3] - from);
        }

        [TestCase("light")]
        [TestCase("samurai")]
        public void OnHisKneesTheChargeDoesNotGo_OnHisFeetItDoes(string preset)
        {
            Assert.That(Charge(preset, false).Charged, Is.True, preset + ": on his feet he charges");
            (bool charged, double came) = Charge(preset, true);
            Assert.That(charged, Is.False, preset + ": on his knees he does not");
            Assert.That(Math.Abs(came), Is.LessThan(0.3), preset + ": nor is he carried forward");
        }
    }
}
