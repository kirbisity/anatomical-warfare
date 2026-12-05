using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source tests of slice C7.3a's code that call it alone, with the same assertions: test/heat.test.js "the air", test/footing.test.js
    /// "the footing on a body", test/perfpaths.test.js's two grid tests (their men are bare fighters holding only `x`); footing.test.js:117
    /// "a heavy man walking over a lighter crawler", ignored: stale at the frozen commit.
    /// Deferred (each builds its men with createWorld, C7.1, and most step them with advance, or use ai.js thinkAll, control.js, formation.js,
    /// physics/mounted.js): heat.test.js "every man starts at 37 C", "work warms him", "his kit", "armour costs breath", "hot past 38.5 C",
    /// "two blown men stand off", "in the ranks"; gaitwalk.test.js all four; footing.test.js "a hoof on a crawling man's back", "armour takes a
    /// hoof", "a horse galloping through men", "what a crawler holds"; perfpaths.test.js "within a think" (ai.js).
    /// </summary>
    public class RootsFeetPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => T.Config;

        // ---- test/heat.test.js ----

        [Test]
        public void TheAirDampHeatLetsFarLessSweatEvaporateThanTemperateAirHotDryDesertAirNearlyAsMuch()
        {
            Assert.That(HeatFns.EvaporationShare(Cfg, HeatFns.ClimateOf(Cfg, "jiangnan")) < 0.6, Is.True);
            Assert.That(HeatFns.EvaporationShare(Cfg, HeatFns.ClimateOf(Cfg, "carrhae")) > 0.85, Is.True);
            Assert.That(HeatFns.ClimateOf(Cfg, "nowhere"), Is.SameAs(Cfg.World.Heat.Climates.Temperate));
        }

        // ---- test/footing.test.js ----

        private static Underfoot Under(double offset, double[] velocity = null)
        {
            const double R = 0.17;
            double rise = Math.Sqrt(R * R - offset * offset);
            return new Underfoot { Fighter = new Fighter { Body = new BodyModel { MassKg = 110 } }, Height = 0.6, Radius = 0.12, Normal = new[] { 0, rise / R, offset / R }, Velocity = velocity ?? new double[] { 0, 0, 0 } };
        }

        [Test]
        public void TheFootingOnABodyOnItsCrestASoleHoldsOffItsSideItSlidesAFasterStepIsCheckedHarderAMovingBackCarriesALightMan()
        {
            double[] down = { 0, -1, 0 };
            FootingFound still = Footing.FootingOn(Cfg, Under(0), down, new double[] { 0, 0, 0 }, 0.9, 80, false);
            Assert.That(still.Slipped, Is.False);
            Assert.That(still.Size < 1e-9, Is.True);
            FootingFound side = Footing.FootingOn(Cfg, Under(0.14), down, new double[] { 0, 0, 0 }, 0.9, 80, false);
            Assert.That(side.Slipped, Is.True);
            Assert.That(side.Size > 1, Is.True, "slid off at " + side.Size.ToString("F2") + " m/s");
            FootingFound walk = Footing.FootingOn(Cfg, Under(0), down, new double[] { 1.3, 0, 0 }, 0.9, 80, false);
            FootingFound run = Footing.FootingOn(Cfg, Under(0), down, new double[] { 4, 0, 0 }, 0.9, 80, false);
            Assert.That(run.Size > 2.5 * walk.Size, Is.True);
            FootingFound light = Footing.FootingOn(Cfg, Under(0, new double[] { 0.6, 0, 0 }), down, new double[] { 0, 0, 0 }, 0.9, 60, false);
            FootingFound heavy = Footing.FootingOn(Cfg, Under(0, new double[] { 0.6, 0, 0 }), down, new double[] { 0, 0, 0 }, 0.9, 130, false);
            Assert.That(light.Size > heavy.Size, Is.True);
            FootingFound pressed = Footing.FootingOn(Cfg, Under(0, new double[] { 0.6, 0, 0 }), down, new double[] { 1.3, 0, 0 }, 0.9, 130, true);
            Assert.That(pressed.Size < walk.Size, Is.True, "pressed flat, the body is low and still under him");
        }

        /// <summary>
        /// `createWorld([{ inputs: man(red), corner: 'red' }, { inputs: man(blue), corner: 'blue' }], { seed, arena: FIELD })` with
        /// `man = (key) => normaliseInputs(structuredClone(PRESETS[key]))` and FIELD `{ halfX: 40, halfZ: 20 }` (footing.test.js:12-13):
        /// createWorld's entries are C7.1's, normaliseInputs C6b.3's.
        /// </summary>
        private static World TwoMen(string red, string blue, uint seed) => throw new NotPortedException("physics.js:2321 createWorld (C7.1); body.js normaliseInputs (C6b.3)");

        /// <summary>physics.js:3959 startCrawl(world, fighter, effect): C7.3b's.</summary>
        private static void StartCrawl(World world, Fighter fighter, string effect) => throw new NotPortedException("physics.js:3959 startCrawl (C7.3b)");

        private sealed class WalkTally
        {
            // (`{ landed: 0, flattened: 0, slipped: 0, over: 0 }`: slipped is never counted, as in the source.)
            public int Landed = 0, Flattened = 0, Slipped = 0, Over = 0;
        }

        /// <summary>`walkOver(walker, crawler)` (footing.test.js:93): a man of `walker` walking over a man of `crawler` crawling across his way, over a few placings.</summary>
        private static WalkTally WalkOver(string walker, string crawler)
        {
            var tally = new WalkTally();
            double[][] placings = { new[] { -0.15, 0 }, new[] { 0, Math.PI / 2 }, new[] { 0.15, 1 }, new[] { 0, 2.2 }, new[] { 0.3, Math.PI / 2 }, new[] { -0.3, 1 } };
            for (int p = 0; p < placings.Length; p++)
            {
                double z = placings[p][0], yaw = placings[p][1];
                World w = TwoMen(walker, crawler, 3);
                Fighter a = w.Fighters[0], b = w.Fighters[1];
                Engine.Sim.PlaceFighter(a, -4, 0);
                Engine.Sim.PlaceFighter(b, 0, z);
                b.Yaw = yaw;
                StartCrawl(w, b, "test");
                Engine.Sim.Advance(w, 0.6);
                for (double t = 0; t < 5 && a.X[P.Pelvis * 3] < 3; t += 1.0 / 60)
                {
                    a.Move = 1;
                    a.Yaw = 0;
                    a.Cooldown = 99;
                    b.Move = 0.3;
                    b.Cooldown = 99;
                    Engine.Sim.Advance(w, 1.0 / 60);
                }
                var steps = new List<SimEvent>();
                for (int i = 0; i < w.Events.Count; i++)
                    if (w.Events[i].Kind == "trodden" && w.Events[i].Attacker == a.Id) steps.Add(w.Events[i]);
                if (steps.Count == 0) continue;
                tally.Landed += 1;
                bool flattened = false, over = false;
                for (int i = 0; i < steps.Count; i++)
                {
                    if (steps[i].Flattened == true) flattened = true;
                    if (steps[i].Fell == true || steps[i].Effects.Contains("stumbles")) over = true;
                }
                if (flattened) tally.Flattened += 1;
                if (over) tally.Over += 1;
            }
            return tally;
        }

        [Test]
        [Ignore("source test stale: test/footing.test.js:117 fails at the frozen commit (stumbles or falls: light 1, heavy 1; it asserts light > heavy); it also needs createWorld (C7.1), normaliseInputs (C6b.3), startCrawl (C7.3b)")]
        public void AHeavyManWalkingOverALighterCrawlerPressesHimFlatAndKeepsHisFeetALightManOnAHeavyOneIsThrownAbout()
        {
            WalkTally heavy = WalkOver("heavy", "street");
            WalkTally light = WalkOver("street", "heavy");
            Assert.That(heavy.Landed >= 4 && light.Landed >= 4, Is.True, "stepped on him: " + heavy.Landed + ", " + light.Landed);
            Assert.That(heavy.Flattened >= heavy.Landed - 1, Is.True, "heavy flattens " + heavy.Flattened + " of " + heavy.Landed);
            Assert.That(light.Flattened, Is.EqualTo(0), "the heavy crawler holds a light man up");
            Assert.That(light.Over > heavy.Over, Is.True, "stumbles or falls: light " + light.Over + ", heavy " + heavy.Over);
        }

        // ---- test/perfpaths.test.js ----

        /// <summary>`scatter(count, random, spread)`: men as the grids read them, only the hips (x, z).</summary>
        private static List<Fighter> Scatter(int count, Rng random, double spread)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < count; i++)
            {
                var x = new double[P.Pelvis * 3 + 3];
                x[P.Pelvis * 3] = (random.Next() - 0.5) * spread;
                x[P.Pelvis * 3 + 2] = (random.Next() - 0.5) * spread;
                men.Add(new Fighter { X = x });
            }
            return men;
        }

        [Test]
        public void AKeptGridRefilledFindsTheSameMenInTheSameOrderAsANewSpatialGrid()
        {
            Rng random = Rng.Seeded(3);
            FloorGrid grid = Timers.NewFloorGrid();
            foreach (var (count, cell) in new[] { (70, 3.0), (200, 2.5), (12, 6.0) }) // js-for-of
            {
                List<Fighter> men = Scatter(count, random, 40);
                var points = new List<double[]>();
                for (int i = 0; i < men.Count; i++) points.Add(new[] { men[i].X[P.Pelvis * 3], men[i].X[P.Pelvis * 3 + 2] });
                SpatialGrid fresh = Timers.NewSpatialGrid(points, cell);
                Timers.FillGrid(grid, men, cell);
                for (int index = 0; index < count; index++) Assert.That(new List<double>(Timers.GridNear(grid, index)), Is.EqualTo(fresh.Near(index)), count + " men, man " + index);
            }
        }

        [Test]
        public void ALookRoundAPointTakesInEveryManWithinItsRadiusInIndexOrder()
        {
            Rng random = Rng.Seeded(5);
            List<Fighter> men = Scatter(150, random, 50);
            FloorGrid grid = Timers.FillGrid(Timers.NewFloorGrid(), men, 6);
            foreach (double radius in new[] { 2.5, 6, 18 }) // js-for-of
            {
                for (int probe = 0; probe < 20; probe++)
                {
                    double x = (random.Next() - 0.5) * 50;
                    double z = (random.Next() - 0.5) * 50;
                    var found = new List<double>(Timers.GridAround(grid, x, z, radius));
                    var sorted = new List<double>(found);
                    sorted.Sort();
                    Assert.That(found, Is.EqualTo(sorted));
                    for (int index = 0; index < men.Count; index++)
                    {
                        if (JsMath.Hypot(men[index].X[P.Pelvis * 3] - x, men[index].X[P.Pelvis * 3 + 2] - z) <= radius)
                            Assert.That(found.Contains(index), Is.True, "man " + index + " within " + radius + " m");
                    }
                }
            }
        }
    }
}
