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
    /// The source tests of slice C7.5d's modules that run without a world made by createWorld: the same cases, assertions and tolerances.
    /// - test/fieldworks.test.js:92 (the works' part: the ditch's ground; the horse at its lip and the man across it need createWorld),
    ///   :124 (whole), :395 (the works' part: the ground field's relief; the man walking it needs createWorld, and fails at the frozen source:
    ///   `a foot is on the ground most of the time (median 0.051 m)` against &lt; 0.05; the three works assertions ported here pass there).
    /// - test/groundplan.test.js:30, :45, :58, :74 (whole; :94, Battle Mode's Pyongyang, needs the level and createWorld).
    /// - test/mingeliteinfantry.test.js:40 (the wolf-brush's sweepShare, whole).
    /// Deferred with createWorld (C7.1) and the step: the rest of fieldworks.test.js, stepover.test.js (all six), climbing.test.js (all nine),
    /// walkfield.test.js (:32 and :58 read nearestWalk, whose walkSource calls physics.js inFight, C7.3b's; :76 a story battle), qijiguang.test.js:193.
    /// </summary>
    public class FieldPortedTests
    {
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));
        private static Config Cfg => TablesOnce.Value.Config;

        private static double[] V(params double[] a) => a;

        private static List<double[]> Points(params double[][] points) => new List<double[]>(points);

        // ---- test/fieldworks.test.js ----

        /// <summary>fieldworks.test.js:24 DITCH.</summary>
        private static Works Ditch() => new Works
        {
            Ditches = new List<Ditch> { new Ditch { From = V(4, -12), To = V(4, 12), Profile = Points(V(-2.4, 0), V(-1.6, -1.2), V(-0.5, -1.2), V(0.3, 0.7), V(1.5, 0.7), V(2.6, 0)) } },
        };

        /// <summary>fieldworks.test.js:92, its works' part (the ground goes down into the ditch and up onto its bank).</summary>
        [Test]
        public void ADitchTheGroundGoesDownIntoItAndUpOntoItsBank()
        {
            GridWorks works = FieldWorks.WorksOf(new MemoTables(), new Arena { Works = Ditch() });
            Assert.That(FieldWorks.ReliefAt(works, 0, 0), Is.EqualTo(0));
            Assert.That(Math.Abs(FieldWorks.ReliefAt(works, 3, 0) + 1.2) < 1e-9, Is.True, "the bottom");
            Assert.That(Math.Abs(FieldWorks.ReliefAt(works, 5, 0) - 0.7) < 1e-9, Is.True, "the bank");
        }

        /// <summary>fieldworks.test.js:124.</summary>
        [Test]
        public void ADitchDugAlongABendingLineFollowsTheLineEasesBetweenItsPointsAndIsWholeRoundTheBends()
        {
            List<double[]> profile = Points(V(-1, 0), V(-0.5, -0.6), V(0, -0.6), V(0.5, 0));
            GridWorks works = FieldWorks.WorksOf(new MemoTables(), new Arena { Works = new Works { Ditches = new List<Ditch> { new Ditch { Points = Points(V(0, -6, 1, 1), V(0.6, 0, 1.5, 2), V(0, 6, 1, 1)), Profile = profile } } } });
            GridWorksDitch ditch = works.Ditches[0];
            Assert.That(ditch.Pieces.Count, Is.EqualTo(2));
            // At its points: the profile as dug there (heights x deep, offsets x wide).
            Assert.That(Math.Abs(FieldWorks.ReliefAt(works, 0.6 - 0.25, 0) + 0.9) < 0.01, Is.True, "the bottom at the bend, half as deep again");
            Assert.That(FieldWorks.ReliefAt(works, 0.6 - 1.7, 0) < -0.05 && FieldWorks.ReliefAt(works, 0.6 - 2.1, 0) == 0, Is.True, "twice as wide there: its lip two metres off the line");
            GridWorksDitchPiece first = ditch.Pieces[0];
            double[] nearFirst = { first.A[0] - first.Left[0] * 0.25 + first.U[0] * 0.01, first.A[1] - first.Left[1] * 0.25 + first.U[1] * 0.01 };
            Assert.That(Math.Abs(FieldWorks.ReliefAt(works, nearFirst[0], nearFirst[1]) + 0.6) < 0.01, Is.True, "at its first point as the profile says");
            // Halfway along a piece, eased between them.
            double between = FieldWorks.ReliefAt(works, 0.3 - 0.25, -3);
            Assert.That(between < -0.6 && between > -0.9, Is.True, "eased (" + between + ")");
            // No step anywhere across the bend, and nothing beyond its ends.
            double worst = 0;
            for (double x = -2; x <= 2; x += 0.1)
            {
                for (double z = -1; z <= 1; z += 0.02) worst = Js.Max(worst, Math.Abs(FieldWorks.ReliefAt(works, x, z + 0.02) - FieldWorks.ReliefAt(works, x, z)));
            }
            Assert.That(worst < 0.1, Is.True, "smooth round the bend (" + worst + " m per 2 cm)");
            Assert.That(FieldWorks.ReliefAt(works, 0, -6.5), Is.EqualTo(0), "beyond its ends, level ground");
            // A man's way over it is the longer for the climb.
            var world = new World { Arena = new Arena { Works = new Works { Ditches = new List<Ditch> { new Ditch { Points = Points(V(0, -6), V(0.6, 0), V(0, 6)), Profile = profile } } } } };
            Assert.That(FieldWorks.WalkingDistance(world, V(-3, 0), V(3, 0)) > 6.3, Is.True, "the climb counts");
        }

        /// <summary>fieldworks.test.js:395, its works' part (the ground field is relief: its corner heights are the ground; outside it, 0).</summary>
        [Test]
        public void TheLieOfTheLandIsTheGroundFieldsRelief()
        {
            // A field 40 m along x rising and falling 0.6 m over 20 m (a swale and a rise), level across.
            const int nu = 8;
            var heights = new List<double>();
            for (int j = 0; j <= 1; j += 1) for (int i = 0; i <= nu; i += 1) heights.Add(0.3 * JsMath.Sin(((double)i / nu) * 2 * Math.PI));
            var field = new Ground { At = V(0, 0), Size = V(40, 12), Cells = V(nu, 1), Heights = heights.ToArray() };
            var arena = new Arena { HalfX = 20, HalfZ = 6, Works = new Works { Ground = new List<Ground> { field } } };
            GridWorks works = FieldWorks.WorksOf(new MemoTables(), arena);
            Assert.That(works.Relief, Is.True, "a ground field is relief");
            Assert.That(Math.Abs(FieldWorks.ReliefAt(works, -10, 0) - 0.3) < 1e-9, Is.True, "the corner heights are the ground there");
            Assert.That(FieldWorks.ReliefAt(works, 30, 0), Is.EqualTo(0), "outside the field the ground is at 0");
        }

        // ---- test/groundplan.test.js ----

        /// <summary>groundplan.test.js:12 TOWN: a floor 30 by 20 m with a house (8 by 6 m, walls to 4 m) in its middle and a yard wall north of it with a 2.4 m gate.</summary>
        private static TerrainData Town() => Terrain.CreateTerrain(Cfg, new List<SolidSpec>
        {
            Terrain.SlabOf(V(0, 0), V(30, 20), 0, bottom: -2),
            Terrain.WallOf(V(0, 0), V(8, 6), -1, 4),
            Terrain.WallOf(V(-8.2, -6), V(12.4, 0.5), -1, 2.6),
            Terrain.WallOf(V(8.2, -6), V(12.4, 0.5), -1, 2.6),
        });

        /// <summary>groundplan.test.js:20 worldOn: a world on that floor: its arena, the time, and whoever is asked.</summary>
        private static World WorldOn(TerrainData terrain, List<Fighter> fighters = null) => new World(TablesOnce.Value)
        {
            Arena = new Arena { HalfX = 15, HalfZ = 10, Terrain = terrain },
            Fighters = fighters ?? new List<Fighter>(),
            Horses = new List<Horse>(),
            Events = new List<SimEvent>(),
            Time = 0,
        };

        /// <summary>groundplan.test.js:23 manAt: a man of `corner` standing at (x, z).</summary>
        private static Fighter ManAt(int id, string corner, double x, double z)
        {
            var man = new Fighter { Id = id, Corner = corner, State = FighterStates.Up, Root = V(x, z), X = new double[P.Pelvis * 3 + 3] };
            man.X[P.Pelvis * 3] = x;
            man.X[P.Pelvis * 3 + 2] = z;
            return man;
        }

        /// <summary>groundplan.test.js:30.</summary>
        [Test]
        public void ThePlanShutsTheCellsWhereAHouseOrAWallStandsForAManAndMoreWidelyForAHorseTheGateStaysOpen()
        {
            GroundPlan plan = GroundPlanFns.MakeGroundPlan(Cfg, Town(), 15, 10);
            Assert.That(!GroundPlanFns.GroundOpen(plan, 0, 0, 1) && !GroundPlanFns.GroundOpen(plan, 0, 0, 2), Is.True, "the house is shut");
            Assert.That(GroundPlanFns.GroundOpen(plan, 0, 5, 1) && GroundPlanFns.GroundOpen(plan, 0, 5, 2), Is.True, "the street south of it is open");
            // (The house's wall at z = 3: a man's room off it is shut to him, a horse's wider room more so.)
            Assert.That(!GroundPlanFns.GroundOpen(plan, 0, 3.2, 1), Is.True, "against the wall");
            // (A horse's wider room shuts more of the floor than a man's: every cell open to a horse is open to a man.)
            int man = 0;
            int horse = 0;
            for (int i = 0; i < plan.Open.Length; i++)
            {
                int bits = plan.Open[i];
                man += bits & 1;
                horse += (bits >> 1) & 1;
                if (bits == 2) Assert.Fail("a cell open to a horse but not a man");
            }
            Assert.That(horse < man, Is.True, "open to a man " + man + " cells, to a horse " + horse);
            Assert.That(GroundPlanFns.GroundOpen(plan, 0, -6, 1), Is.True, "the yard wall's gate is open to a man");
            Assert.That(!GroundPlanFns.GroundOpen(plan, -6, -6, 1), Is.True, "the yard wall is shut");
        }

        /// <summary>groundplan.test.js:45.</summary>
        [Test]
        public void AStraightWayThroughAHouseIsShutTheWalkRoundItIsLongerThanTheLineAndGoesByTheGate()
        {
            GroundPlan plan = GroundPlanFns.MakeGroundPlan(Cfg, Town(), 15, 10);
            Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, V(-8, 0), V(8, 0)), Is.False);
            Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, V(-8, 5), V(8, 5)), Is.True);
            int Index(double x, double z) => (int)(Math.Floor((x + 15) / plan.Cell) * plan.Nz + Math.Floor((z + 10) / plan.Cell));
            double[] dist = GroundPlanFns.SpreadGround(Cfg, plan, new List<int> { Index(8, 0) }, 1);
            double walk = dist[Index(-8, 0)];
            Assert.That(walk > 16.5 && walk < 22, Is.True, "round the house: " + walk + " m against 16 straight");
            // North of the yard wall, the way in is the gate: further than the line through the wall.
            double north = dist[Index(-6, -8)];
            Assert.That(north > JsMath.Hypot(14, 8) + 1, Is.True, "from beyond the yard wall: " + north + " m");
        }

        /// <summary>groundplan.test.js:58.</summary>
        [Test]
        public void AManGoingForAnEnemyBehindAHouseMakesForItsCornerAPointHeCanWalkToStraightNotIntoItsWall()
        {
            TerrainData terrain = Town();
            Fighter me = ManAt(0, "red", -8, 0);
            Fighter foe = ManAt(1, "blue", 8, 0.5);
            World world = WorldOn(terrain, new List<Fighter> { me, foe });
            double[] way = GroundPlanFns.WayOnFoot(world, me, V(8, 1, 0.5), foe);
            Assert.That(way, Is.Not.Null, "a way round");
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, me.Root, V(way[0], way[2])), Is.True, "walked to straight");
            Assert.That(Math.Abs(way[2]) > 3, Is.True, "beside the house: [" + way[0] + ", " + way[2] + "]");
            // With nothing between, no way is given: he goes straight at his man.
            Fighter open = ManAt(2, "red", -8, 6);
            Fighter foe2 = ManAt(3, "blue", 8, 6);
            Assert.That(GroundPlanFns.WayOnFoot(WorldOn(terrain, new List<Fighter> { open, foe2 }), open, V(8, 1, 6), foe2), Is.Null);
        }

        /// <summary>groundplan.test.js:79's `{ jolt }`: each knock recorded, its pace along the horse's facing added to its speed.</summary>
        private sealed class Jolts : IWorksHurt
        {
            public readonly List<double[]> Seen = new List<double[]>();

            public void Jolt(World world, Horse horse, double[] dv, string reason)
            {
                Seen.Add(dv);
                horse.Speed += dv[0] * JsMath.Cos(horse.Yaw) - dv[2] * JsMath.Sin(horse.Yaw);
            }

            public void Harm(World world, Horse horse, Capsule capsule, WorksHarm harm, SimEvent ev) => throw new InvalidOperationException("the test's tools have no harm");
        }

        private static Horse HorseAt(double[] at, double speed, double[] velocity) => new Horse
        {
            Id = 0, Corner = "red", Rider = null, Withers = 1.5, At = at, Yaw = Math.PI / 2, Speed = speed, Velocity = velocity, State = FighterStates.Up, Shove = V(0, 0), YawRate = 0,
        };

        /// <summary>groundplan.test.js:74.</summary>
        [Test]
        public void AHorseInAWallIsPutOutOfItItsPaceIntoItTakenOffARiderHeadingAtAWallIsTurnedOffIt()
        {
            TerrainData terrain = Town();
            World world = WorldOn(terrain);
            // Facing the house's south wall (yaw pi/2: toward -z), its chest a few cm into it, at a canter.
            Horse horse = HorseAt(V(0, 3.0 + 0.36 * 1.5 + 0.25), 6, V(0, 0, -6));
            var jolts = new Jolts();
            bool touched = GroundPlanFns.HorseOnSolids(world, horse, jolts);
            Assert.That(touched, Is.True);
            double[] chest = { horse.At[0], horse.At[1] - 0.36 * 1.5 };
            Assert.That(!Terrain.PushOut(Cfg, terrain, (double[])chest.Clone(), 0.2 * 1.5 - 0.01, 0.3, 1.8, 0), Is.True, "the chest is out of the wall");
            Assert.That(jolts.Seen.Count > 0 && jolts.Seen[0][2] > 5, Is.True, "its pace into the wall is taken off as a knock");
            // At a gallop straight at the wall 3 m off, the rider's way is turned to one clear for his look ahead.
            Horse rider = HorseAt(V(0, 7.5), 10, V(0, 0, -10));
            double heading = GroundPlanFns.SteerOnGround(world, rider, Math.PI / 2, V(0, -9), "blue");
            Assert.That(heading, Is.Not.EqualTo(Math.PI / 2));
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            double look = Js.Max(GroundPlanSpec.Steer.Least, 10 * GroundPlanSpec.Steer.Look);
            Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, rider.At, V(rider.At[0] + JsMath.Cos(heading) * Js.Min(look, 6), rider.At[1] - JsMath.Sin(heading) * Js.Min(look, 6)), 2), Is.True, "the new way is clear");
        }

        // ---- test/mingeliteinfantry.test.js ----

        /// <summary>mingeliteinfantry.test.js:40.</summary>
        [Test]
        public void TheWolfBrushCatchesASweepingCutFarMoreOftenThanAStraightThrust()
        {
            var blade = new Weapon { Dir = V(1, 0, 0) };
            double sweep = Brush.SweepShare(blade, V(0, 0, 6), V(0, 0, 0));
            double thrust = Brush.SweepShare(blade, V(6, 0, 0), V(0, 0, 0));
            Assert.That(sweep, Is.EqualTo(1));
            Assert.That(thrust, Is.EqualTo(BrushSpec.Straight));
            Assert.That(BrushSpec.Catches * thrust < BrushSpec.Catches * sweep / 4, Is.True);
        }
    }
}
