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
    /// <summary>A man on hands and knees goes flat under what hangs low over his way, by his own body's height, and up again beyond it; under what is too low for him he does not go, and is not hurt.</summary>
    public class CrawlUnderTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        /// <summary>He creeps along x from -2.5 for a minute and a half, a floor 3 m long and 30 wide hanging `high` over the ground from x 0 (0: none).</summary>
        private static (double X, double Hips, double Top, Fighter Man) Creep(string preset, double high)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Hacs.Sim.Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            var solids = new List<SolidSpec> { Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 60, 60 }, 0) };
            if (high > 0) solids.Add(Terrain.SlabOf(new[] { 1.5, 0 }, new double[] { 3, 30 }, high + 0.1, 0, high));
            // (A field, not the ring two men box in: its edge is 2.6 m off.)
            world.Arena = new Arena { HalfX = 40, HalfZ = 40, Terrain = Terrain.CreateTerrain(T.Config, solids) };
            foreach (Fighter man in world.Fighters) man.Arena = world.Arena;
            Fighter me = world.Fighters[0];
            // (The man played: another looks for a way round.)
            me.Player = true;
            Fighters.PlaceOnFloor(me, -2.5, 0, 0, 0);
            Fighters.PlaceOnFloor(world.Fighters[1], 0, 25, 0, 0);
            double hips = double.PositiveInfinity, top = 0;
            Assert.That(ControlFns.PlayerCrawl(world, me, true), Is.True);
            Hacs.Sim.Engine.Sim.Advance(world, 90, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                me.Crawling = true;
                me.GoTo = new double[] { 20, 0, 0 };
                me.Move = 1;
                double x = me.X[P.Pelvis * 3];
                if (x < 0.3 || x > 2.7) return;
                hips = Math.Min(hips, me.X[P.Pelvis * 3 + 1]);
                for (int i = 0; i < P.Count; i++) top = Math.Max(top, me.X[i * 3 + 1]);
            });
            return (me.X[P.Pelvis * 3], hips, top, me);
        }

        [Test]
        public void UnderALowFloorHeGoesFlatAndOutAgain([Values("light", "samurai")] string preset)
        {
            var open = Creep(preset, 0);
            double belly = Roots.CrawlHeight(new World(T), open.Man, 1), knees = Roots.CrawlHeight(new World(T), open.Man, 0);
            double high = Math.Round(belly + 0.3, 2);
            var under = Creep(preset, high);
            var shut = Creep(preset, Math.Round(belly - 0.02, 2));
            TestContext.Out.WriteLine("crawl: " + preset + " " + knees.ToString("0.00") + " on his knees, " + belly.ToString("0.00") + " flat; in the open he comes to " + open.X.ToString("0.0") + "; under " + high + " to " + under.X.ToString("0.0") + " (hips down to " + under.Hips.ToString("0.00") + ", in the open " + open.Hips.ToString("0.00")
                + ", highest " + under.Top.ToString("0.00") + "); before " + (belly - 0.02).ToString("0.00") + " he stops at " + shut.X.ToString("0.0") + ", " + shut.Man.State);
            Assert.That(under.Hips, Is.LessThan(open.Hips - 0.03), "he goes lower than on his knees");
            Assert.That(under.X, Is.GreaterThan(3.5), "he comes out beyond it");
            Assert.That(under.Top, Is.LessThan(high + 0.02), "and nothing of him over it");
            Assert.That(under.Man.State, Is.EqualTo("up"));
            Assert.That(shut.X, Is.LessThan(0), "too low: he does not go in");
            Assert.That(shut.Man.State, Is.EqualTo("up"), "and it does not hurt him");
        }

        [Test]
        public void WhoOnlyLiesThereStaysWhereHeLies([Values("light", "samurai")] string preset)
        {
            World world = Hacs.Sim.Engine.Sim.CreateWorld(T, new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            }, Content.Given(new WorldOptions { Seed = 1 }));
            world.Arena = new Arena { HalfX = 40, HalfZ = 40 };
            foreach (Fighter man in world.Fighters) man.Arena = world.Arena;
            Fighter me = world.Fighters[0];
            me.Player = true;
            Fighters.PlaceOnFloor(me, 0, 0, 0, 0);
            Fighters.PlaceOnFloor(world.Fighters[1], 0, 25, 0, 0);
            ControlFns.PlayerCrawl(world, me, true);
            void Lie(double seconds) => Hacs.Sim.Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                me.Move = 0;
                me.GoTo = new[] { me.X[P.Pelvis * 3] + 3, 0, me.X[P.Pelvis * 3 + 2] };
            });
            Lie(4);
            double x = me.X[P.Pelvis * 3], z = me.X[P.Pelvis * 3 + 2];
            Lie(60);
            double slid = Math.Sqrt(Math.Pow(me.X[P.Pelvis * 3] - x, 2) + Math.Pow(me.X[P.Pelvis * 3 + 2] - z, 2));
            TestContext.Out.WriteLine("crawl: " + preset + " lying still a minute slid " + slid.ToString("0.00") + " m");
            Assert.That(slid, Is.LessThan(0.1));
        }
    }
}
