using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source tests of the AI cluster whose subjects C8a ported, case for case (test/battlegeneral.test.js, test/command.test.js,
    /// test/ridelock.test.js). The rest of those files (and fearmap, finisher, guards, hesitation, fear, rout, lastgate, crawlmode, squad,
    /// battlebar) build worlds with physics.js createWorld, a scenario or a Last Stand run: they wait for C8b and C9a (c8a/CENSUS.md).
    /// </summary>
    public class AiPortedTests
    {
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static double Hypot(double[] p) => JsMath.Hypot(p[0], p[1]);

        private static double Apart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        private static double Mean(List<double> values)
        {
            double sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return sum / Js.Max(1, values.Count);
        }

        private static double Wrap(double angle) => JsMath.Atan2(JsMath.Sin(angle), JsMath.Cos(angle));

        // ---- test/battlegeneral.test.js:69 -----------------------------------------------------------------------------------------------------

        [Test]
        public void EachGuardHasHisOwnPlaceRoundHisGeneral_ARingApartFromTheOthersAndFromHim_TheFrontLeftOpen()
        {
            var places = new List<double[]>();
            for (int index = 0; index < 5; index++) places.Add(BattleGeneralFns.GuardSlot(D, new double[] { 0, 0 }, 0, index, 2));
            for (int a = 0; a < places.Count; a += 1)
            {
                Assert.That(Math.Abs(Hypot(places[a]) - 2) < 1e-9, Is.True, "on the ring");
                // (Facing yaw 0 is +x: before him is +x.)
                Assert.That(places[a][0] < 1.01, Is.True, "none straight before him");
                for (int b = a + 1; b < places.Count; b += 1) Assert.That(JsMath.Hypot(places[a][0] - places[b][0], places[a][1] - places[b][1]) > 1.99, Is.True, a + ", " + b + " apart");
            }
        }

        // ---- test/command.test.js:419 ----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheCrescent_OneThinRankForAModerateSide_BowedWithItsHornsForward_CentredBeforeHim()
        {
            double foot = T.Config.Spacing.Foot;
            CommandShape shape = CommandFns.ShapeRoom(D, foot);
            ShapeLayout layout = CommandFns.ShapeLayoutOf(D, "crescent", 30, foot);
            List<double[]> local = layout.Local;
            Assert.That(local.Count, Is.EqualTo(30));
            Assert.That(new HashSet<double>(layout.Fronts).Count, Is.EqualTo(1), "one rank");
            var across = new List<double>();
            for (int i = 0; i < local.Count; i++) across.Add(local[i][1]);
            Assert.That(Math.Abs(Mean(across)) < 1e-9, Is.True, "centred on him across the front");
            double[] middle = local[0];
            for (int i = 1; i < local.Count; i++) if (Math.Abs(local[i][1]) < Math.Abs(middle[1])) middle = local[i];
            double[] left = local[0];
            double[] right = local[0];
            for (int i = 1; i < local.Count; i++)
            {
                if (local[i][1] > left[1]) left = local[i];
                if (local[i][1] < right[1]) right = local[i];
            }
            Assert.That(middle[0] > 0, Is.True, "its middle ahead of him: he behind it");
            foreach (double[] horn in new[] { left, right }) // js-for-of
                Assert.That(horn[0] > middle[0] + 3, Is.True, "a horn forward of its middle (" + Js.ToFixed(horn[0], 2) + " against " + Js.ToFixed(middle[0], 2) + ")");
            // Each man a line's file from the next round the bow.
            var sorted = new List<double[]>(local);
            Js.StableSort(sorted, (a, b) => a[1] - b[1]);
            var steps = new List<double>();
            for (int index = 0; index < sorted.Count - 1; index++) steps.Add(Apart(sorted[index + 1], sorted[index]));
            for (int i = 0; i < steps.Count; i++) Assert.That(Math.Abs(steps[i] - shape.File) < 0.1, Is.True, "file spacing: step " + i + " " + Js.ToFixed(steps[i], 2) + " m");
            // A great host takes a second rank rather than an endless bow, the front (inner) rank ahead of the rear (ninety at a
            // man's room, physics/config.js SPACING: more than the bow's longest round in one rank).
            ShapeLayout big = CommandFns.ShapeLayoutOf(D, "crescent", 90, foot);
            Assert.That(new HashSet<double>(big.Fronts).Count, Is.EqualTo(2));
            double most = double.NegativeInfinity;
            double least = double.PositiveInfinity;
            for (int i = 0; i < big.Local.Count; i++)
            {
                most = Js.Max(most, big.Local[i][1]);
                least = Js.Min(least, big.Local[i][1]);
            }
            Assert.That(most - least < 60, Is.True, Js.ToFixed(most - least, 1) + " m horn to horn");
        }

        // ---- test/command.test.js:456 ----------------------------------------------------------------------------------------------------------

        [Test]
        public void AWedgeOrASquareOfMoreThanFifty_BlocksOfUpToFifty_AsEqualAsMayBe_SideBySideWithAGap()
        {
            double foot = T.Config.Spacing.Foot;
            CommandShape shape = CommandFns.ShapeRoom(D, foot);
            Assert.That(D.Command.ShapeBlockMen, Is.EqualTo(50));
            Assert.That(CommandFns.BlockSizes(D, 110), Is.EqualTo(new double[] { 37, 37, 36 }));
            Assert.That(CommandFns.BlockSizes(D, 50), Is.EqualTo(new double[] { 50 }));
            Assert.That(CommandFns.BlockSizes(D, 51), Is.EqualTo(new double[] { 26, 25 }));
            Assert.That(CommandFns.BlockSizes(D, 100), Is.EqualTo(new double[] { 50, 50 }));
            Assert.That(CommandFns.BlockSizes(D, 101), Is.EqualTo(new double[] { 34, 34, 33 }));
            Assert.That(CommandFns.BlockSizes(D, 12), Is.EqualTo(new double[] { 12 }));
            foreach (string kind in new[] { "wedge", "square" }) // js-for-of
            {
                List<double[]> local = CommandFns.ShapeLayoutOf(D, kind, 110, foot).Local;
                Assert.That(local.Count, Is.EqualTo(110));
                List<double> across = SortedAcross(local);
                // The blocks parted by gaps across the front at least the gap wide: two of them for three blocks.
                int gaps = 0;
                for (int index = 0; index < across.Count - 1; index++) if (across[index + 1] - across[index] > shape.BlockGap - 0.01) gaps++;
                Assert.That(gaps, Is.EqualTo(2), kind + ": three blocks");
                Assert.That(Math.Abs(across[0] + across[across.Count - 1]) < 1e-6, Is.True, kind + ": the row centred on him");
            }
            // The line, the crescent: one front however many.
            foreach (string kind in new[] { "line", "crescent" }) // js-for-of
            {
                List<double> across = SortedAcross(CommandFns.ShapeLayoutOf(D, kind, 110, foot).Local);
                for (int index = 0; index < across.Count - 1; index++) Assert.That(across[index + 1] - across[index] < shape.BlockGap, Is.True, kind + ": no blocks");
            }
        }

        private static List<double> SortedAcross(List<double[]> local)
        {
            var across = new List<double>();
            for (int i = 0; i < local.Count; i++) across.Add(local[i][1]);
            Js.StableSort(across, (a, b) => a - b);
            return across;
        }

        // ---- test/ridelock.test.js:41 ------------------------------------------------------------------------------------------------------------

        [Test]
        public void RingHeading_OnTheRingAQuarterTurnFromTheMan_TurnedInWhenOutside_OutWhenInside_OnATangentFromFarOff()
        {
            Assert.That(Math.Abs(Wrap(RidingFns.RingHeading(D, 0, 20, 20, turn: 1) + Math.PI / 2)) < 1e-9, Is.True);
            Assert.That(Math.Abs(Wrap(RidingFns.RingHeading(D, 0, 20, 20, turn: -1) - Math.PI / 2)) < 1e-9, Is.True);
            // Outside the ring: turned towards him (less than a quarter turn off); inside: away (more).
            Assert.That(Math.Abs(RidingFns.RingHeading(D, 0, 28, 20, turn: 1)) < Math.PI / 2, Is.True);
            Assert.That(Math.Abs(RidingFns.RingHeading(D, 0, 12, 20, turn: 1)) > Math.PI / 2, Is.True);
            // Far off: the tangent line (asin of radius over distance off the line to him).
            Assert.That(Math.Abs(RidingFns.RingHeading(D, 0, 40, 20, turn: 1, approach: 1.6) + JsMath.Asin(0.5)) < 1e-9, Is.True);
        }
    }
}
