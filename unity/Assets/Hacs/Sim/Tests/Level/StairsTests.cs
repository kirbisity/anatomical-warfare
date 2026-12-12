// Slice B3-L2: test/stairs.test.js (10 sites: 16 cases, the three gaits' loop written out) and test/botnav.test.js (3), case for case with
// their assertions and tolerances, on the harness (tools/stairs.js, tools/botnav.js in LevelHarness). The treks build a stage world (lone): its
// awareness (B3-A1) and the forger (levelPreset, B3-T) are not ported, so those cases are Ignored, naming them; the stair data, the terrain and
// the path finder run.
using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.LevelHarness;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class StairsTests
    {
        private static readonly Lazy<List<Stair>> DunnottarStairsOnce = new Lazy<List<Stair>>(() => StairsOfStage(Dunnottar));
        private static readonly Lazy<List<Stair>> YardStairsOnce = new Lazy<List<Stair>>(() => StairsOfStage(Testyard));
        private static List<Stair> DunnottarStairs => DunnottarStairsOnce.Value;
        private static List<Stair> YardStairs => YardStairsOnce.Value;

        private static string Strings(List<string> list) => "[" + string.Join(",", list.ConvertAll(s => "\"" + s + "\"")) + "]";

        /// <summary>stairs.test.js:20 trouble: what went wrong on a trek, if anything.</summary>
        private static string Trouble(TrekLog log) => log.Ok ? null :
            "{\"done\":" + (log.Done ? "true" : "false") + ",\"reached\":" + log.Reached + ",\"air\":" + Js.NumberToString(log.Air) + ",\"events\":" + Strings(log.Events) + ",\"states\":[" + string.Join(",", log.StateChanges) + "],\"legs\":" + Js.NumberToString(log.Legs) + ",\"trunk\":" + Js.NumberToString(log.Trunk) + ",\"broken\":" + Strings(log.Broken) + "}";

        [Test]
        public void StairsTheStageDataHasTheFlightsThisTestWalks()
        {
            Assert.That(DunnottarStairs.Count >= 8, Is.True, DunnottarStairs.Count + " stairs in Dunnottar");
            Assert.That(DunnottarStairs.Exists(stair => stair.Winding && stair.Steps >= 80), Is.True, "the winding stair of the round tower");
            Assert.That(DunnottarStairs.Exists(stair => stair.Steps >= 36), Is.True, "a long straight flight");
            Assert.That(YardStairs.Count >= 3, Is.True, "the test yard has two flights and a winding stair");
        }

        private static void EveryFlight(string gait) => Pending(() =>
        {
            var bad = new List<string>();
            foreach (Stair stair in DunnottarStairs) // js-for-of
            {
                foreach (string dir in new[] { "up", "down" }) // js-for-of
                {
                    string problem = Trouble(ClimbStair(Dunnottar, stair, "forger", 1, dir, gait));
                    if (problem != null) bad.Add(stair.Name + " " + dir + ": " + problem);
                }
            }
            Assert.That(bad, Is.Empty);
        });

        private static void LongFlights(string gait) => Pending(() =>
        {
            List<Stair> longOnes = DunnottarStairs.FindAll(stair => stair.Winding || stair.Steps >= 36 || stair.Name.StartsWith("gate/", StringComparison.Ordinal) || stair.Name.StartsWith("vault/flight#8", StringComparison.Ordinal));
            var bad = new List<string>();
            foreach (string body in new[] { "heavy", "light" }) // js-for-of
            {
                foreach (Stair stair in longOnes) // js-for-of
                {
                    foreach (string dir in new[] { "up", "down" }) // js-for-of
                    {
                        string problem = Trouble(ClimbStair(Dunnottar, stair, body, 3, dir, gait));
                        if (problem != null) bad.Add(body + " " + stair.Name + " " + dir + ": " + problem);
                    }
                }
            }
            Assert.That(bad, Is.Empty);
        });

        private static void YardFlights(string gait) => Pending(() =>
        {
            var bad = new List<string>();
            foreach (Stair stair in YardStairs) // js-for-of
            {
                foreach (string body in new[] { "forger", "light" }) // js-for-of
                {
                    foreach (string dir in new[] { "up", "down" }) // js-for-of
                    {
                        string problem = Trouble(ClimbStair(Testyard, stair, body, 1, dir, gait));
                        if (problem != null) bad.Add(body + " " + stair.Name + " " + dir + ": " + problem);
                    }
                }
            }
            Assert.That(bad, Is.Empty);
        });

        [Test] public void StairsTheForgerWalksUpAndDownEveryFlightOfDunnottar() => EveryFlight("walk");
        [Test] public void StairsTheForgerRunsUpAndDownEveryFlightOfDunnottar() => EveryFlight("run");
        [Test] public void StairsTheForgerSprintsUpAndDownEveryFlightOfDunnottar() => EveryFlight("sprint");
        [Test] public void StairsAHeavyManAndALightOneWalkTheLongFlightsAndTheWindingStair() => LongFlights("walk");
        [Test] public void StairsAHeavyManAndALightOneRunTheLongFlightsAndTheWindingStair() => LongFlights("run");
        [Test] public void StairsAHeavyManAndALightOneSprintTheLongFlightsAndTheWindingStair() => LongFlights("sprint");
        [Test] public void StairsTheTestYardsFlightsAndWindingStairWalk() => YardFlights("walk");
        [Test] public void StairsTheTestYardsFlightsAndWindingStairRun() => YardFlights("run");
        [Test] public void StairsTheTestYardsFlightsAndWindingStairSprint() => YardFlights("sprint");

        [Test]
        public void StairsAManInHeavyGearWalksAndRunsTheWindingStairAndALongFlight() => Pending(() =>
        {
            Stair spiral = DunnottarStairs.Find(stair => stair.Winding);
            Stair flight = DunnottarStairs.Find(stair => stair.Name.StartsWith("gate/", StringComparison.Ordinal));
            var bad = new List<string>();
            foreach (string body in new[] { "maximilian", "ronin", "knight" }) // js-for-of
            {
                foreach ((Stair stair, string dir, string gait) in new[] { (spiral, "down", "walk"), (spiral, "up", "run"), (flight, "up", "run"), (flight, "down", "run") }) // js-for-of
                {
                    string problem = Trouble(ClimbStair(Dunnottar, stair, body, 1, dir, gait));
                    if (problem != null) bad.Add(body + " " + stair.Name + " " + dir + " " + gait + ": " + problem);
                }
            }
            Assert.That(bad, Is.Empty);
        });

        [Test]
        public void StairsRunningAFlightIsSlowerThanRunningOnTheFlatAndWalkingIsNotHeld() => Pending(() =>
        {
            Stair stair = DunnottarStairs.Find(candidate => candidate.Name.StartsWith("gate/", StringComparison.Ordinal));
            Func<string, double> speedOf = gait =>
            {
                TrekLog log = ClimbStair(Dunnottar, stair, "forger", 1, "up", gait);
                Assert.That(log.Ok, Is.True, Trouble(log));
                return log.World.Time;
            };
            double walking = speedOf("walk");
            double running = speedOf("run");
            Assert.That(running < walking, Is.True, "the same flight takes " + Js.ToFixed(running, 1) + " s run and " + Js.ToFixed(walking, 1) + " s walked");
            double length = JsMath.Hypot(stair.Route[2][0] - stair.Route[1][0], stair.Route[2][1] - stair.Route[1][1]);
            Assert.That(length / (running - 1) < 2.4, Is.True, Js.ToFixed(length / running, 2) + " m/s up the flight");
        });

        private sealed class Struck
        {
            public bool Fell, Out;
            public double Trunk, Legs, Slid;
            public List<string> Broken;

            public override string ToString() => "{\"fell\":" + (Fell ? "true" : "false") + ",\"out\":" + (Out ? "true" : "false") + ",\"trunk\":" + Js.NumberToString(Trunk) + ",\"legs\":" + Js.NumberToString(Legs) + ",\"broken\":" + Strings(Broken) + ",\"slid\":" + Js.NumberToString(Slid) + "}";
        }

        /// <summary>stairs.test.js:101 struckOnAFlight: a man on the middle of a flight struck along it, and left to fall for 8 s.</summary>
        private static Struck StruckOnAFlight(string bodyName, double impulse, double along, uint seed = 1)
        {
            Stair stair = DunnottarStairs.Find(candidate => candidate.Name.StartsWith("vault/", StringComparison.Ordinal));
            double[] from = stair.Route[1], to = stair.Route[2];
            double[] mid = { (from[0] + to[0]) / 2, (from[1] + to[1]) / 2 };
            double length = JsMath.Hypot(to[0] - from[0], to[1] - from[1]);
            double[] direction = { (to[0] - from[0]) / length, (to[1] - from[1]) / length };
            double yaw = JsMath.Atan2(-direction[1], direction[0]);
            (World world, Fighter me) = Lone(Dunnottar, bodyName, seed, mid, (stair.Floor + stair.Top) / 2, yaw);
            Fighters.PlaceOnFloor(me, mid[0], mid[1], Terrain.FloorAt(world.Arena.Terrain, mid[0], mid[1], stair.Top), yaw);
            me.Walking = true;
            for (int step = 0; step < 60; step += 1) Sim.Engine.Sim.Advance(world, 1.0 / 60, (current, dt) => StageFns.UpdateStage(current));
            double[] start = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
            var shares = new List<double[]>();
            int[] trunk = T.TrunkParticles;
            for (int i = 0; i < trunk.Length; i++) shares.Add(new double[] { trunk[i], 1 });
            Knocks.DeliverImpulse(T, new Impulse { Fighter = me, Shares = shares, Direction = new[] { direction[0] * along, 0, direction[1] * along }, ImpulseValue = impulse });
            me.HitAt[P.Neck] = world.Time;
            for (int step = 0; step < 60 * 8; step += 1) Sim.Engine.Sim.Advance(world, 1.0 / 60, (current, dt) => StageFns.UpdateStage(current));
            double slid = ((me.X[P.Pelvis * 3] - start[0]) * direction[0] + (me.X[P.Pelvis * 3 + 2] - start[1]) * direction[1]) * along;
            var broken = new List<string>();
            if (me.Broken != null) foreach (string part in me.Broken) broken.Add(part); // js-for-of
            return new Struck
            {
                Fell = world.Events.Exists(e => e.Kind == "fell" && e.Fighter == me.Id), Out = me.State == "out",
                Trunk = me.Trauma != null && me.Trauma.TryGetValue("trunk", out double t) ? t : 0, Legs = Wounding.LegShare(world, me), Broken = broken, Slid = slid,
            };
        }

        [Test]
        public void StairsAShoveOnAFlightStillPutsAManDownAndABlowDownItSendsHimSliding() => Pending(() =>
        {
            foreach (string body in new[] { "forger", "heavy", "light" }) // js-for-of
            {
                Struck back = StruckOnAFlight(body, 400, -1);
                Assert.That(back.Fell, Is.True, body + ": a hard blow down the flight puts him down");
                Assert.That(back.Slid > 1.5, Is.True, body + ": and he goes down some steps of it (" + Js.ToFixed(back.Slid, 1) + " m)");
                Assert.That(!back.Out && back.Trunk < 1.2 && back.Broken.Count == 0, Is.True, body + ": a tumble down a few treads is not lethal: " + back);
                Struck forward = StruckOnAFlight(body, 400, 1);
                Assert.That(forward.Fell, Is.True, body + ": a blow up the flight puts him down");
                Assert.That(!forward.Out && forward.Trunk < 1.2 && forward.Legs < 0.5 && forward.Broken.Count == 0, Is.True, body + ": a fall onto the steps is a bruise: " + forward);
                Struck nudge = StruckOnAFlight(body, 100, -1);
                Assert.That(!nudge.Out && nudge.Trunk < 0.3, Is.True, body + ": " + nudge);
            }
        });

        [Test]
        public void StairsFallingForwardOntoTheStepsWhicheverWayHeLandsKillsNobodyAndBreaksNoLeg() => Pending(() =>
        {
            var bad = new List<string>();
            foreach (string body in new[] { "forger", "light" }) // js-for-of
            {
                foreach (double impulse in new double[] { 120, 250, 400 }) // js-for-of
                {
                    foreach (uint seed in new uint[] { 1, 2, 3, 4 }) // js-for-of
                    {
                        Struck result = StruckOnAFlight(body, impulse, 1, seed);
                        if (result.Out || result.Trunk > 1.2 || result.Broken.Count > 0 || result.Legs > 0.5) bad.Add(body + " " + Js.NumberToString(impulse) + " seed " + seed + ": " + result);
                    }
                }
            }
            Assert.That(bad, Is.Empty);
        });

        [Test]
        public void StairsAStumbleDownAFewTreadsIsASitDownAndASlideNotALanding() => Pending(() =>
        {
            Struck stumble = StruckOnAFlight("forger", 250, -1);
            Assert.That(stumble.Fell && stumble.Slid > 1 && stumble.Slid < 4, Is.True, Js.ToFixed(stumble.Slid, 1) + " m down the flight");
            Assert.That(!stumble.Out && stumble.Trunk < 0.5 && stumble.Legs < 0.1 && stumble.Broken.Count == 0, Is.True, stumble.ToString());
        });

        [Test]
        public void TerrainAWallBelowTheFloorHisHigherFootStandsOnDoesNotStopHimALedgeFaceStillDoes()
        {
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new List<SolidSpec> { Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 20, 20 }, 0), Terrain.WallOf(new double[] { 5, 0 }, new double[] { 1, 6 }, -1, 0.2) });
            var at = new[] { 4.8, 0 };
            Assert.That(Terrain.PushOut(T.Config, terrain, at, 0.3, 0.05, 1.75, 0.45, 0.05), Is.True);
            var lead = new[] { 4.8, 0 };
            Assert.That(Terrain.PushOut(T.Config, terrain, lead, 0.3, 0.05, 1.75, 0.45, 0.36), Is.False);
            TerrainData flight = Terrain.CreateTerrain(T.Config, new List<SolidSpec> { Terrain.StairsOf(new double[] { 0, 0 }, new double[] { 4, 2 }, 4, 0, 0.2) });
            var bottom = new[] { -1.6, 0 };
            Assert.That(Terrain.PushOut(T.Config, flight, bottom, 0.3, 0.05, 1.75, 0.45, 0.36), Is.False, "a flight of 0.2 m risers is climbed, not a wall");
        }

        // ---- test/botnav.test.js ----------------------------------------------------------------------------------------------------------

        /// <summary>botnav.test.js:11 yard: a flat floor with a wall along z = 0 from x = -10 to 10, a door in it at x 2..4.</summary>
        private static TerrainData NavYard() => Terrain.CreateTerrain(T.Config, new List<SolidSpec>
        {
            Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 60, 60 }, 0, bottom: -5),
            Terrain.WallOf(new double[] { -4, 0 }, new[] { 12, 0.4 }, -1, 3),
            Terrain.WallOf(new double[] { 7, 0 }, new[] { 6, 0.4 }, -1, 3),
        });

        [Test]
        public void BotnavAPointBehindAWallIsReachedByTheDoorAPointInTheOpenByAStraightLine()
        {
            TerrainData terrain = NavYard();
            List<double[]> round = FindPath(terrain, new double[] { -2, -3, 0 }, new double[] { -2, 3 });
            Assert.That(round, Is.Not.Null, "a way round");
            Assert.That(round.Exists(p => Math.Abs(p[1]) < 0.5 && p[0] > 1.5 && p[0] < 4.5), Is.True, "through the door");
            List<double[]> straight = FindPath(terrain, new double[] { -2, -3, 0 }, new double[] { -8, -9 });
            Assert.That(straight.Count <= 16, Is.True, straight.Count + " cells for 8 m");
        }

        [Test]
        public void BotnavNoWayIntoAClosedRoomAndASpotInAWallCannotBeStoodOn()
        {
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new List<SolidSpec>
            {
                Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 60, 60 }, 0, bottom: -5), Terrain.WallOf(new double[] { 0, 4 }, new[] { 8, 0.4 }, -1, 3), Terrain.WallOf(new double[] { 0, -4 }, new[] { 8, 0.4 }, -1, 3),
                Terrain.WallOf(new double[] { 4, 0 }, new[] { 0.4, 8 }, -1, 3), Terrain.WallOf(new double[] { -4, 0 }, new[] { 0.4, 8 }, -1, 3),
            });
            Assert.That(FindPath(terrain, new double[] { 10, 10, 0 }, new double[] { 0, 0 }), Is.Null);
            Assert.That(Standable(terrain, 4, 0, 0, 0.45), Is.Null);
            Assert.That(Standable(terrain, 10, 10, 0, 0.45), Is.EqualTo(0));
        }

        [Test]
        public void BotnavWhereOneFloorLiesOverAnotherTheGoalIsOnTheFloorItIsTold()
        {
            var states = new OrderedMap<string, string>();
            foreach (StageMechanism m in StageFns.MechanismsOf(Dunnottar)) states[m.Id] = m.HasState("open") ? "open" : m.State; // js-for-of
            var ids = new List<string>();
            for (int i = 0; i < Dunnottar.Sections.Count; i++) ids.Add(Dunnottar.Sections[i].Id);
            TerrainData terrain = StageFns.StageTerrain(T.Config, Dunnottar, ids, states);
            double[] from = { 1.7, -32.4, 4.2 };
            List<double[]> up = FindPath(terrain, from, new[] { 6.6, -26.3 }, new NavOptions { ToY = 6 });
            Assert.That(up, Is.Not.Null, "a way up and in");
            Assert.That(up.Count < 30, Is.True, up.Count + " cells (about " + Js.ToFixed(up.Count / 2.0, 0) + " m): the stair's head and a turn");
            double x = up[up.Count - 1][0], z = up[up.Count - 1][1];
            Assert.That(JsMath.Hypot(x - 6.6, z + 26.3) < 1 && Standable(terrain, x, z, 6, 0.5) == 6, Is.True, "at the point, on the upper floor");
            List<double[]> down = FindPath(terrain, from, new[] { 6.6, -26.3 }, new NavOptions { ToY = 1.4 });
            Assert.That(down != null && down.Count > up.Count, Is.True, "and the way to the same point on the lower floor is the longer one, down the stair and round");
        }
    }
}
