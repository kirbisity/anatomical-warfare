using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A tall man bends under a lintel or a low ceiling, by his own height and no more than it asks, and straightens beyond it; a short man walks through as he is (Physics/Intent.LowOver.cs).</summary>
    public class LowDoorTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private sealed class Walk { public double Before, Under, Beyond, Most, X, Seconds = double.NaN, Falls; public Fighter Man; }

        /// <summary>A man of that height walks along x from -5 to 6, something `deep` metres deep hanging `high` over the floor from x 0 (0: nothing).</summary>
        private static Walk Through(double height, double high, double deep, bool run = false)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["samurai"]);
            inputs.HeightCm = height;
            World world = Hacs.Sim.Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = inputs, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" } },
                Content.Given(new WorldOptions { Seed = 1 }));
            var solids = new List<SolidSpec> { Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 80, 80 }, 0) };
            if (high > 0) solids.Add(Terrain.SlabOf(new[] { deep / 2, 0 }, new[] { deep, 30 }, high + 1, 0, high));
            world.Arena = new Arena { HalfX = 40, HalfZ = 40, Terrain = Terrain.CreateTerrain(T.Config, solids) };
            foreach (Fighter man in world.Fighters) man.Arena = world.Arena;
            Fighter me = world.Fighters[0];
            me.Player = true;
            Fighters.PlaceOnFloor(me, -5, 0, 0, 0);
            Fighters.PlaceOnFloor(world.Fighters[1], 0, 30, 0, 0);
            var walk = new Walk { Man = me };
            Hacs.Sim.Engine.Sim.Advance(world, 14, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                double x = me.X[P.Head * 3], top = me.X[P.Head * 3 + 1] + me.Radius[P.Head];
                me.Walking = !run;
                me.RunMode = run;
                me.GoTo = new double[] { 9, 0, 0 };
                me.Move = 1;
                walk.Most = Math.Max(walk.Most, me.Stoops);
                if (x > -4 && x < -2.5) walk.Before = Math.Max(walk.Before, top);
                if (x > -0.05 && x < deep + 0.05) walk.Under = Math.Max(walk.Under, top);
                if (x > deep + 1.5 && x < deep + 3) walk.Beyond = Math.Max(walk.Beyond, top);
                if (double.IsNaN(walk.Seconds) && x > 5) walk.Seconds = w.Time;
                if (me.State != "up") walk.Falls++;
            });
            walk.X = me.X[P.Pelvis * 3];
            return walk;
        }

        [Test]
        public void ATallManStoopsUnderALintelAndAShortOneWalksThrough([Values(0.2, 3.0)] double deep, [Values(false, true)] bool run)
        {
            Walk open = Through(188, 0, deep, run), tall = Through(188, 1.82, deep, run), low = Through(188, 1.74, deep, run), small = Through(160, 1.82, deep, run);
            foreach ((string name, Walk walk) in new[] { ("in the open", open), ("under 1.82", tall), ("under 1.74", low), ("160 cm, under 1.82", small) })
                TestContext.Out.WriteLine("low door: " + (run ? "running" : "walking") + ", " + deep.ToString("0.0") + " m deep, " + name + ": top of his head " + walk.Before.ToString("0.00") + " before, " + walk.Under.ToString("0.00") + " under, "
                    + walk.Beyond.ToString("0.00") + " beyond; stooped " + walk.Most.ToString("0.00") + "; at x 5 after " + walk.Seconds.ToString("0.0") + " s, ends at " + walk.X.ToString("0.0") + ", " + walk.Man.State + ", steps not up " + walk.Falls);
            Assert.That(open.Most, Is.Zero);
            Assert.That(small.Most, Is.Zero, "he need not bend");
            Assert.That(tall.Most, Is.GreaterThan(0.05));
            Assert.That(low.Most, Is.GreaterThan(tall.Most), "the lower the deeper");
            Assert.That(tall.Under, Is.LessThan(1.82), "his head clears it");
            Assert.That(low.Under, Is.LessThan(1.74));
            Assert.That(tall.Man.State, Is.EqualTo("up"));
            Assert.That(tall.Falls + low.Falls, Is.Zero, "and he does not fall over it");
            Assert.That(tall.Beyond, Is.EqualTo(open.Beyond).Within(0.04), "upright again beyond");
            Assert.That(low.Seconds, Is.LessThan(open.Seconds + 1.5), "hardly slower");
        }
    }
}
