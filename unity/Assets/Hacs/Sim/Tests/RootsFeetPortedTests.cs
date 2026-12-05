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
    /// "the footing on a body", test/perfpaths.test.js's two grid tests (their men are bare fighters holding only `x`).
    /// Deferred (each builds its men with createWorld, C7.1, and most step them with advance, or use ai.js thinkAll, control.js, formation.js,
    /// physics/mounted.js): heat.test.js "every man starts at 37 C", "work warms him", "his kit", "armour costs breath", "hot past 38.5 C",
    /// "two blown men stand off", "in the ranks"; gaitwalk.test.js all four; footing.test.js "a hoof on a crawling man's back", "armour takes a
    /// hoof", "a horse galloping through men", "a heavy man walking over a lighter crawler" (also stale: it fails at the frozen commit,
    /// light 1 vs heavy 1 stumbles), "what a crawler holds"; perfpaths.test.js "within a think" (ai.js).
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
