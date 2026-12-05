using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/terrain.test.js ("The queries" and the tuning/field cases): the same cases, assertions and tolerances, on the C# port of src/physics/terrain.js.
    /// Deferred (they need physics.js createWorld/advance/placeOnFloor, levelmode/stage.js, test/walker.js, which are not ported): `an arena without terrain keeps the old
    /// floor (floorUnder)`; the "A body on it" tests (a walker climbs and descends x4, a body ends a climb up on the ledge, a kerb of 0.25 m, walls stop a walker, the wall of the
    /// corridor and its low roof, falls x2, the sea x2). The other 29 importers of terrain.js are deferred with their modules.
    /// </summary>
    public class TerrainTests
    {
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;

        private static void Near(double actual, double expected, double tolerance = 1e-9, string message = "") => Assert.That(Math.Abs(actual - expected) <= tolerance, Is.True, message + " " + actual.ToString("R") + " is not " + expected.ToString("R"));

        private static double[] V(params double[] a) => a;

        private static TerrainData Make(params SolidSpec[] solids) => Terrain.CreateTerrain(Cfg, solids);

        private static TerrainData Make(IList<SolidSpec> solids, double sea = double.NegativeInfinity) => Terrain.CreateTerrain(Cfg, solids, sea);

        private static double FloorAt(TerrainData t, double x, double z, double y = double.PositiveInfinity, double tolerance = 0.02) => Terrain.FloorAt(t, x, z, y, tolerance);

        private static long Bits(double x) => BitConverter.DoubleToInt64Bits(x);

        [Test]
        public void FloorAtASlabIsItsTopInsideItsFootprintAndNothingOutside()
        {
            var terrain = Make(Terrain.SlabOf(V(10, 5), V(4, 2), 1.5));
            Near(FloorAt(terrain, 10, 5), 1.5);
            Near(FloorAt(terrain, 11.9, 5.9), 1.5);
            Assert.That(FloorAt(terrain, 12.1, 5), Is.EqualTo(double.NegativeInfinity));
            Assert.That(FloorAt(terrain, 10, 6.1), Is.EqualTo(double.NegativeInfinity));
        }

        [Test]
        public void FloorAtASlabTurnedByYawIsTurnedAsAFighterIs()
        {
            var terrain = Make(Terrain.SlabOf(V(0, 0), V(6, 1), 2, Math.PI / 2));
            // Turned a quarter: the long way runs along z now.
            Near(FloorAt(terrain, 0, 2.9), 2);
            Assert.That(FloorAt(terrain, 2.9, 0), Is.EqualTo(double.NegativeInfinity));
            var diagonal = Make(Terrain.SlabOf(V(0, 0), V(6, 1), 2, Math.PI / 4));
            // +45 degrees: toward +x and -z.
            Near(FloorAt(diagonal, 2, -2), 2);
            Assert.That(FloorAt(diagonal, 2, 2), Is.EqualTo(double.NegativeInfinity));
        }

        [Test]
        public void FloorAtARampRisesEvenlyFromItsLowEndToItsHigh()
        {
            var terrain = Make(Terrain.RampOf(V(0, 0), V(4, 2), 0, 1));
            Near(FloorAt(terrain, -2, 0), 0, 1e-9);
            Near(FloorAt(terrain, 0, 0), 0.5);
            Near(FloorAt(terrain, 1, 0.9), 0.75);
            Near(FloorAt(terrain, 2, 0), 1);
            var down = Make(Terrain.RampOf(V(0, 0), V(4, 2), 1, 0));
            Near(FloorAt(down, -1, 0), 0.75);
        }

        [Test]
        public void FloorAtAFlightIsDiscreteTreadsTheFirstAtFromPlusRiseTheLastAtFromPlusStepsTimesRise()
        {
            var terrain = Make(Terrain.StairsOf(V(0, 0), V(3, 1), 10, 2, 0.2));
            for (int step = 0; step < 10; step += 1) Near(FloorAt(terrain, -1.5 + (step + 0.5) * 0.3, 0), 2 + (step + 1) * 0.2, 1e-9, "tread " + step);
            // Level across a tread, a step at its edge.
            Near(FloorAt(terrain, -1.5 + 0.05, 0), 2.2);
            Near(FloorAt(terrain, -1.5 + 0.25, 0), 2.2);
            Near(FloorAt(terrain, -1.5 + 0.35, 0), 2.4);
        }

        [Test]
        public void FloorAtWindingStairsClimbRoundTheirCentreATreadEach()
        {
            var spec = new WindingSpec { At = V(5, 5), Inner = 0.5, Outer = 2, Start = 0, Turn = Math.PI, Steps = 12, From = 0, Rise = 0.2 };
            var terrain = Make(Terrain.WindingStairs(spec));
            for (int step = 0; step < 12; step += 1)
            {
                double[] xz = Terrain.WindingTread(spec, step);
                Near(FloorAt(terrain, xz[0], xz[1]), (step + 1) * 0.2, 1e-9, "tread " + step);
            }
            Assert.That(FloorAt(terrain, 5, 5), Is.EqualTo(double.NegativeInfinity));
        }

        [Test]
        public void FloorAtTheHighestTopAtOrJustUnderTheHeightAskedAStairOverAVault()
        {
            var terrain = Make(Terrain.SlabOf(V(0, 0), V(10, 10), 0), Terrain.SlabOf(V(0, 0), V(4, 4), 3, 0, 2.5));
            Near(FloorAt(terrain, 0, 0, 0.1), 0, 1e-9, "standing in the vault");
            Near(FloorAt(terrain, 0, 0, 3.05), 3, 1e-9, "standing on the stair");
            Near(FloorAt(terrain, 0, 0, 2.4), 0, 1e-9, "a head just under it");
            Near(FloorAt(terrain, 0, 0), 3, 1e-9, "no height: the highest");
            Near(FloorAt(terrain, 0, 0, 2.9, 0.15), 3, 1e-9, "a tolerance of a stride");
        }

        [Test]
        public void FloorAtWallsAndCeilingsAreNotFloors()
        {
            var terrain = Make(Terrain.WallOf(V(0, 0), V(2, 2), 0, 3), Terrain.CeilingOf(V(0, 0), V(2, 2), 2.5));
            Assert.That(FloorAt(terrain, 0, 0), Is.EqualTo(double.NegativeInfinity));
        }

        [Test]
        public void FloorAtTheGridAgreesWithTryingEverySolidOverManyPoints()
        {
            var solids = new List<SolidSpec>
            {
                Terrain.SlabOf(V(0, 0), V(30, 30), 0),
                Terrain.StairsOf(V(4, 4), V(3, 2), 8, 0, 0.2, 0.6),
                Terrain.RampOf(V(-6, 3), V(5, 2), 0, 1.5, -1.1),
                Terrain.SlabOf(V(-5, -6), V(6, 4), 2.4, 2.2, 1),
            };
            solids.AddRange(Terrain.WindingStairs(new WindingSpec { At = V(8, -7), Inner = 0.4, Outer = 1.8, Steps = 16, Rise = 0.15, Turn = Math.PI * 1.5 }));
            var grid = Make(solids);
            double seed = 12345;
            Func<double> random = () =>
            {
                seed = (seed * 1103515245 + 12345) % 2147483648;
                return seed / 2147483648;
            };
            for (int sample = 0; sample < 400; sample += 1)
            {
                double x = (random() - 0.5) * 36;
                double z = (random() - 0.5) * 36;
                double y = random() * 4;
                // Each solid alone: the highest top among them at or below y.
                double best = double.NegativeInfinity;
                for (int k = 0; k < solids.Count; k++) best = Js.Max(best, FloorAt(Make(solids[k]), x, z, y));
                Assert.That(Bits(FloorAt(grid, x, z, y)), Is.EqualTo(Bits(best)), "at " + Js.ToFixed(x, 2) + ", " + Js.ToFixed(z, 2) + ", " + Js.ToFixed(y, 2));
            }
        }

        private static bool Push(TerrainData terrain, double[] at, double radius, double low, double high, double? stepUp = null, double? wallLow = null, double wallExtra = 0)
            => Terrain.PushOut(Cfg, terrain, at, radius, low, high, stepUp, wallLow, wallExtra);

        [Test]
        public void PushOutAWallStopsASphereAndSaysWhichWayItWasPushed()
        {
            var terrain = Make(Terrain.WallOf(V(0, 0), V(4, 0.4), 0, 2));
            // A part 0.5 m up, 0.2 m radius, 0.1 m from the face: pushed out to touch it.
            var at = V(0.5, 0.3);
            Assert.That(Push(terrain, at, 0.2, 0.3, 0.7), Is.True);
            Near(at[1], 0.2 + 0.2, 1e-9);
            Near(at[0], 0.5, 1e-9);
            // (deepEqual of the strict assert: Object.is, so 0 is not -0)
            Assert.That(Bits(terrain.Normal[0]), Is.EqualTo(Bits(0.0)));
            Assert.That(Bits(terrain.Normal[1]), Is.EqualTo(Bits(1.0)));
            // Over the top of it, or clear of it, nothing.
            Assert.That(Push(terrain, V(0.5, 0.3), 0.2, 2.1, 2.5), Is.False);
            Assert.That(Push(terrain, V(0.5, 0.9), 0.2, 0.3, 0.7), Is.False);
            // From the other side, the other way.
            var behind = V(0, -0.3);
            Assert.That(Push(terrain, behind, 0.2, 0.3, 0.7), Is.True);
            Near(behind[1], -0.4, 1e-9);
            Near(terrain.Normal[1], -1);
        }

        [Test]
        public void PushOutAWallTurnedByYawPushesAlongItsOwnNormal()
        {
            var terrain = Make(Terrain.WallOf(V(0, 0), V(6, 0.4), 0, 2, Math.PI / 4));
            var at = V(0.2, 0.2);
            // The wall's v axis (its thickness) is (sin yaw, cos yaw) = (0.707, 0.707): the point is 0.28 m along it, the face 0.2.
            Assert.That(Push(terrain, at, 0.2, 0.3, 0.7), Is.True);
            Near(JsMath.Hypot(at[0], at[1]), 0.2 + 0.2, 1e-9);
            Near(terrain.Normal[0], 0.7071067811865476, 1e-9); // Math.SQRT1_2
        }

        [Test]
        public void PushOutARiseWithinAStrideIsSteppedOntoATallerFaceIsALedgeAndAManUnderItIsPushedOut()
        {
            var kerb = Make(Terrain.SlabOf(V(0, 0), V(4, 4), 0.25));
            Assert.That(Push(kerb, V(2.05, 0), 0.1, 0.05, 0.25), Is.False, "a kerb: the part is lifted by the floor, not pushed");
            var ledge = Make(Terrain.SlabOf(V(0, 0), V(4, 4), 1, 0, 0));
            var at = V(2.05, 0);
            Assert.That(Push(ledge, at, 0.1, 0.05, 0.25), Is.True, "a ledge: pushed away from its face");
            Near(at[0], 2.1, 1e-9);
            var under = V(1.5, 0);
            Assert.That(Push(ledge, under, 0.1, 0.05, 0.25), Is.True, "inside it");
            Assert.That(Math.Abs(under[0]) > 2 || Math.Abs(under[1]) > 2, Is.True, "out through a face");
            // Standing on top of it, nothing.
            Assert.That(Push(ledge, V(1.9, 0), 0.1, 1.0, 1.2), Is.False);
        }

        [Test]
        public void PushOutInsideAFlightUnderATreadAPartGoesBackDownTheRiserNotOutThroughTheSide()
        {
            var terrain = Make(Terrain.StairsOf(V(0, 0), V(3, 2), 10, 0, 0.2));
            // 0.15 m into tread 5 (top 1.2), a foot 0.3 m above the floor: the riser is 0.15 m behind it, the side 0.9 m.
            var at = V(-1.5 + 5 * 0.3 + 0.15, 0.1);
            Assert.That(Push(terrain, at, 0.05, 0.3, 0.4), Is.True);
            Assert.That(at[0] < -1.5 + 5 * 0.3, Is.True, "back off the riser: " + at[0]);
            Near(at[1], 0.1, 1e-9);
        }

        [Test]
        public void CeilingAtTheUndersideOfTheLowestCeilingAbove()
        {
            var terrain = Make(Terrain.CeilingOf(V(0, 0), V(4, 4), 3), Terrain.CeilingOf(V(0, 0), V(2, 2), 5));
            Near(Terrain.CeilingAt(terrain, 0, 0, 1), 3);
            Near(Terrain.CeilingAt(terrain, 0, 0, 3.5), 5);
            Assert.That(Terrain.CeilingAt(terrain, 0, 0, 6), Is.EqualTo(double.PositiveInfinity));
            Assert.That(Terrain.CeilingAt(terrain, 9, 9, 1), Is.EqualTo(double.PositiveInfinity));
        }

        [Test]
        public void RayBlockedWallsBlockALineOfSightAtTheirHeightAndOnlyThere()
        {
            var terrain = Make(Terrain.WallLine(V(0, -5), V(0, 5), 0.4, 0, 2), Terrain.WallOf(V(10, 0), V(0.4, 10), 0, 0.5));
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 0), V(3, 0), 1.5), Is.True, "through the tall wall");
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 0), V(3, 0), 2.5), Is.False, "over it");
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 8), V(3, 8), 1.5), Is.False, "round the end of it");
            Assert.That(Terrain.RayBlocked(terrain, V(8, 0), V(12, 0), 1.5), Is.False, "over a low wall at eye height");
            Assert.That(Terrain.RayBlocked(terrain, V(8, 0), V(12, 0), 0.3), Is.True, "through it at the knee");
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 0), V(-1, 0), 1.5), Is.False, "short of it");
            // A slope of sight: eye 1.5 at one end, 3 at the other, passing the wall at 2.25.
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 0), V(3, 0), 1.5, 3), Is.False);
            Assert.That(Terrain.RayBlocked(terrain, V(-3, 0), V(3, 0), 3, 1.5), Is.False);
        }

        [Test]
        public void RayBlockedALedgeInTheWayBlocksTheLineBelowItsTop()
        {
            var terrain = Make(Terrain.SlabOf(V(0, 0), V(20, 20), 0), Terrain.SlabOf(V(5, 0), V(2, 4), 3, 0, 0));
            Assert.That(Terrain.RayBlocked(terrain, V(0, 0), V(10, 0), 1.7), Is.True);
            Assert.That(Terrain.RayBlocked(terrain, V(0, 0), V(10, 0), 3.5), Is.False);
            Assert.That(Terrain.RayBlocked(terrain, V(0, 6), V(10, 6), 1.7), Is.False);
        }

        [Test]
        public void AwayFromEdgesAFootAimedAtATreadEdgeIsMovedOntoOneTread()
        {
            var terrain = Make(Terrain.StairsOf(V(0, 0), V(3, 2), 10, 0, 0.2));
            var edge = V(-1.5 + 0.3 + 0.01, 0);
            double before = FloorAt(terrain, edge[0], edge[1], 3);
            double[] moved = Terrain.AwayFromEdges(terrain, V(edge[0], edge[1]), 3);
            Near(FloorAt(terrain, moved[0], moved[1], 3), before, 1e-9, "the same tread");
            Assert.That(Math.Abs(FloorAt(terrain, moved[0] - 0.05, moved[1], 3) - before) < 0.01 && Math.Abs(FloorAt(terrain, moved[0] + 0.05, moved[1], 3) - before) < 0.01, Is.True, "clear of the edges");
            // In the middle of a tread: not moved.
            double[] middle = Terrain.AwayFromEdges(terrain, V(-1.5 + 0.45, 0), 3);
            Near(middle[0], -1.5 + 0.45);
        }

        [Test]
        public void WorldTerrainIsTheOnePlaceTheTuningLives()
        {
            CfgWorldTerrain terrain = Cfg.World.Terrain;
            foreach (string key in new[] { "cell", "margin", "stepUp", "stepDown", "bodyRadius", "bodyHeight", "liftRate", "sag", "fall" })
                Assert.That(terrain.Num(key).HasValue || terrain.Obj(key) != null, Is.True, key);
            ConfigObject fall = terrain.Obj("fall");
            foreach (string key in new[] { "safe", "legs", "bodyFrom", "body", "stumble", "ankleFrom", "ankleTo", "compress", "compressFrom" }) Assert.That(fall.Num(key).HasValue, Is.True, key);
        }

        [Test]
        public void AFieldIsRollingGroundTheFloorIsItsGridOfHeightsCellByCellAndItNeverPushesABodySideways()
        {
            // A 20 x 10 m field of 10 x 5 cells, centred on (4, -3): a hill of 3 m in the middle of a plain.
            double[] cells = V(10, 5);
            Func<double, double, double> hill = (x, z) => 3 * JsMath.Exp(-((x - 4) * (x - 4) + (z + 3) * (z + 3)) / 18);
            var heights = new List<double>();
            for (int j = 0; j <= cells[1]; j += 1) for (int i = 0; i <= cells[0]; i += 1) heights.Add(hill(4 - 10 + i * 2, -3 - 5 + j * 2));
            var terrain = Make(Terrain.FieldOf(V(4, -3), V(20, 10), cells, heights.ToArray()));
            // At the grid's corners the floor is the height given; inside a cell it is the flat triangle's.
            Assert.That(Math.Abs(FloorAt(terrain, 4, -4) - hill(4, -4)) < 1e-9, Is.True);
            Assert.That(Math.Abs(FloorAt(terrain, 0, -2) - hill(0, -2)) < 1e-9, Is.True);
            Assert.That(Math.Abs(FloorAt(terrain, 5, -3) - (hill(4, -4) + hill(6, -2)) / 2) < 1e-9, Is.True, "the diagonal runs from a cell's (i, j) corner to its (i + 1, j + 1) corner");
            Assert.That(Math.Abs(Terrain.FieldHeight(heights.ToArray(), 10, 5, (5 + 6) / 20.0, (-3 + 8) / 10.0) - FloorAt(terrain, 5, -3)) < 1e-12, Is.True, "what draws the field asks the same function");
            Assert.That(FloorAt(terrain, 15, -3), Is.EqualTo(double.NegativeInfinity), "off the field there is no floor");
            // A man low on its flank is not shoved out through its edge: the field is walked, not a block.
            var at = V(3, -3);
            Assert.That(Push(terrain, at, 0.3, 0, 1.7), Is.False);
            Assert.That(at, Is.EqualTo(V(3, -3)));
            // The hill hides what is behind it; over its top the line is clear.
            Assert.That(Terrain.RayBlocked(terrain, V(-4, -3), V(12, -3), 1.5), Is.True);
            Assert.That(Terrain.RayBlocked(terrain, V(-4, -7.5), V(12, -7.5), 1.5), Is.False);
            var refused = Assert.Throws<ArgumentException>(() => Make(Terrain.FieldOf(V(0, 0), V(4, 4), V(2, 2), V(0, 0, 0))));
            Assert.That(refused.Message, Does.Contain("heights"));
        }
    }
}
