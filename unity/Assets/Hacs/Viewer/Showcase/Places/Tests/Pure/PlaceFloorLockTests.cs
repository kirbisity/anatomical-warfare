using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The floor lock (terrain design S1, section 2.2): an authored place's near Terrain over the floor and the sim's margin is stamped from the sim's own ground, and a
    // check fails where a held sample is further from it than Unity's 16-bit heightmap can come. The sim's ground here is a field laid as the sim lays it
    // (works.ground), read through the viewer's seam to the sim's own Terrain.FieldHeight (Land/EnvLie.At).
    public sealed class PlaceFloorLockTests
    {
        private const double HalfX = 25, HalfZ = 15, Margin = 2;

        // (an uneven field over the floor and the margin, its own rise along z so a turned-over z would show: 1 m cells, minimum corner (-27, -17), as a .hland's ToGround lays it)
        private static Ground Field()
        {
            const int nu = 54, nv = 34;
            var heights = new double[(nu + 1) * (nv + 1)];
            var random = new Random(7);
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++) heights[i + j * (nu + 1)] = -1.5 + j * 0.07 + random.NextDouble() * 0.4;
            return new Ground { At = new double[] { 0, 0 }, Size = new double[] { nu, nv }, Cells = new double[] { nu, nv }, Heights = heights, Base = 0 };
        }

        private static Arena ArenaOn(Ground field) => new Arena { HalfX = HalfX, HalfZ = HalfZ, Works = new Works { Ground = new List<Ground> { field } } };

        // (LandFieldTests' small field: 2 x 2 cells of 2 m, minimum corner (-2, -2); rows z = -2: 0 1 2, z = 0: 0.5 2 3, z = 2: 1 2 4)
        private static Ground Small() => new Ground
        {
            At = new double[] { 0, 0 }, Size = new double[] { 4, 4 }, Cells = new double[] { 2, 2 }, Heights = new double[] { 0, 1, 2, 0.5, 2, 3, 1, 2, 4 }, Base = 0,
        };

        private static PlaceFloorLock.Area Area => new PlaceFloorLock.Area(HalfX, HalfZ, Margin);

        // (a land beyond the floor unlike the sim's: a person's sculpting)
        private static double Sculpted(double x, double z) => 3 + 2 * Math.Sin(x * 0.07) * Math.Cos(z * 0.05);

        private static double[] SculptedHeights(PlaceRelief.Grid grid)
        {
            int n = grid.Samples;
            var h = new double[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) h[j * n + i] = Sculpted(grid.X(i), grid.X(j));
            return h;
        }

        [Test]
        // (the sim's FieldHeight by hand, LandFieldTests' values: corners, edges, and both sides of a cell's diagonal)
        [TestCase(-2, -2, 0.0)]
        [TestCase(0, 0, 2.0)]
        [TestCase(2, 2, 4.0)]
        [TestCase(-2, 2, 1.0)]
        [TestCase(-1, -2, 0.5)]
        [TestCase(-2, -1, 0.25)]
        [TestCase(-0.5, -1.5, 1.0)]
        [TestCase(-1.5, -0.5, 0.75)]
        public void TheLocksGroundIsTheSimsFieldHeight(double x, double z, double want)
        {
            Func<double, double, double> sim = PlaceFloorLock.SimGround(new List<Ground> { Small() });
            Assert.That(sim(x, z), Is.EqualTo(want).Within(1e-12));
        }

        [Test]
        public void TheLocksGroundCoversItsFieldsAndNoMore()
        {
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            Assert.That(sim(-27, -17), Is.EqualTo(Field().Heights[0]).Within(1e-12));
            Assert.That(sim(27, 17), Is.EqualTo(Field().Heights[Field().Heights.Length - 1]).Within(1e-12));
            Assert.That(sim(40, 0), Is.EqualTo(0), "(no field covers it: the sim's ground there is 0)");
            // (two fields over one point add, as the sim's relief adds them)
            Func<double, double, double> two = PlaceFloorLock.SimGround(new List<Ground> { Small(), Small() });
            Assert.That(two(0, 0), Is.EqualTo(4.0).Within(1e-12));
            Assert.That(PlaceFloorLock.SimGround(new Arena { HalfX = 10, HalfZ = 10 }), Is.Null, "(an arena with no ground has nothing to lock)");
        }

        [Test]
        public void TheStampWritesTheFloorAndItsMarginFromTheSimInUnitysFrameAndNothingElse()
        {
            PlaceRelief.Grid grid = PlaceRelief.NearFor(HalfX, HalfZ, Margin);
            var lattice = PlaceFloorLock.Lattice.Of(grid);
            double[] h = SculptedHeights(grid);
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            int written = PlaceFloorLock.Stamp(h, lattice, Area, sim);
            Assert.That(written, Is.EqualTo((2 * 27 + 1) * (2 * 17 + 1)));
            int n = grid.Samples;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i), z = grid.X(j);
                    double want = Math.Abs(x) <= HalfX + Margin && Math.Abs(z) <= HalfZ + Margin ? sim(x, -z) : Sculpted(x, z);
                    Assert.That(h[j * n + i], Is.EqualTo(want), "at Unity (" + x + ", " + z + ")");
                }
            // (the field rises along the sim's z: Unity's far side (+z) is the sim's near side, lower)
            Assert.That(h[(n / 2 + 15) * n + n / 2], Is.LessThan(h[(n / 2 - 15) * n + n / 2]));
        }

        [Test]
        public void AStampedTerrainHeldAsUnityHoldsItIsTheSameFloor()
        {
            PlaceRelief.Grid grid = PlaceRelief.NearFor(HalfX, HalfZ, Margin);
            var lattice = PlaceFloorLock.Lattice.Of(grid);
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            double[] h = SculptedHeights(grid);
            PlaceFloorLock.Stamp(h, lattice, Area, sim);
            PlaceFloorLock.Unit unit = PlaceFloorLock.ToUnit(h, grid.Samples);
            PlaceFloorLock.Quantise(unit);
            PlaceFloorLock.Check check = PlaceFloorLock.SameFloor(unit, lattice, Area, sim);
            Assert.That(check.Same, Is.True, check.ToString());
            Assert.That(check.Checked, Is.EqualTo((2 * 27 + 1) * (2 * 17 + 1)));
            Assert.That(check.Worst, Is.LessThanOrEqualTo(unit.Range / PlaceFloorLock.HeightSteps));
        }

        [Test]
        public void ASculptedFloorFailsAndTheRestampMendsIt()
        {
            PlaceRelief.Grid grid = PlaceRelief.NearFor(HalfX, HalfZ, Margin);
            var lattice = PlaceFloorLock.Lattice.Of(grid);
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            double[] h = SculptedHeights(grid);
            PlaceFloorLock.Stamp(h, lattice, Area, sim);
            PlaceFloorLock.Unit unit = PlaceFloorLock.ToUnit(h, grid.Samples);
            PlaceFloorLock.Quantise(unit);
            int n = grid.Samples, mid = n / 2;
            // (one sample on the floor moved by two steps of the heightmap: a brush's least touch)
            unit.Heights[mid + 3, mid - 5] += 2f / PlaceFloorLock.HeightSteps;
            PlaceFloorLock.Check check = PlaceFloorLock.SameFloor(unit, lattice, Area, sim);
            Assert.That(check.Same, Is.False);
            Assert.That(check.Off, Is.EqualTo(1));
            Assert.That(check.WorstX, Is.EqualTo(grid.X(mid - 5)));
            Assert.That(check.WorstZ, Is.EqualTo(grid.X(mid + 3)));
            // (a hill raised past the margin is free)
            PlaceFloorLock.Unit mended = PlaceFloorLock.Restamp(unit, lattice, Area, sim);
            mended.Heights[mid, mid + (int)(HalfX + Margin) + 1] = 1f;
            PlaceFloorLock.Quantise(mended);
            Assert.That(PlaceFloorLock.SameFloor(mended, lattice, Area, sim).Same, Is.True);
        }

        [Test]
        public void TheRestampWidensTheRangeWhereTheSimLiesOutsideIt()
        {
            PlaceRelief.Grid grid = PlaceRelief.NearFor(HalfX, HalfZ, Margin);
            var lattice = PlaceFloorLock.Lattice.Of(grid);
            // (a land sculpted all at 10 m: the sim's floor, about 0, lies under its whole range)
            int n = grid.Samples;
            var flat = new double[n * n];
            for (int k = 0; k < flat.Length; k++) flat[k] = 10;
            PlaceFloorLock.Unit held = PlaceFloorLock.ToUnit(flat, n);
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            PlaceFloorLock.Unit stamped = PlaceFloorLock.Restamp(held, lattice, Area, sim);
            PlaceFloorLock.Quantise(stamped);
            Assert.That(stamped.Low, Is.LessThan(1));
            Assert.That(PlaceFloorLock.SameFloor(stamped, lattice, Area, sim).Same, Is.True);
            Assert.That(stamped.At(0, 0), Is.EqualTo(10).Within(stamped.Range / PlaceFloorLock.HeightSteps), "(the land beyond keeps its metres)");
        }

        [Test]
        public void AGridThatMissesTheFloorOrNoSimGroundIsNotTheSameFloor()
        {
            var away = new PlaceFloorLock.Lattice(5, 1, 100, 100);
            var unit = new PlaceFloorLock.Unit { Heights = new float[5, 5], Low = 0, Range = 1 };
            Func<double, double, double> sim = PlaceFloorLock.SimGround(ArenaOn(Field()));
            Assert.That(PlaceFloorLock.SameFloor(unit, away, Area, sim).Same, Is.False);
            Assert.That(PlaceFloorLock.SameFloor(unit, new PlaceFloorLock.Lattice(5, 1, -2, -2), Area, null).Same, Is.False);
        }

        [Test]
        public void TheToleranceIsOneHeightmapStepAndFloatRounding()
        {
            Assert.That(PlaceFloorLock.Tolerance(0, PlaceFloorLock.HeightSteps), Is.EqualTo(1).Within(0.01));
            Assert.That(PlaceFloorLock.Tolerance(-3, 6), Is.GreaterThan(6.0 / PlaceFloorLock.HeightSteps));
            Assert.That(PlaceFloorLock.Tolerance(-3, 6), Is.LessThan(6.0 / PlaceFloorLock.HeightSteps + 1e-5));
            Assert.That(PlaceFloorLock.Quantised(0.5f), Is.EqualTo((float)(16383.0 / PlaceFloorLock.HeightSteps)));
            Assert.That(PlaceFloorLock.Quantised(1.2f), Is.EqualTo(1f));
        }
    }
}
