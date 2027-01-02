// Dunnottar's first ground (slice 1: the Black Hill, the Fiddle Head, the Gate, Benholm's loops, the Lion's Den, the Pends), as the
// simulation's own terrain made from the place's data: every opening passable by a man, no way out of the world, the stairs climbable,
// the gun loops' sight lines as drawn. What is walked and looked along is the place's own data (place.json "proof"), not this file's.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryDunnottarPlaceTests
    {
        private static readonly Lazy<StoryLevel> LevelOnce = new Lazy<StoryLevel>(() => StoryLevel.Load(StoryFiles.Content, "dunnottar"));
        private static readonly Lazy<StoryPlace> PlaceOnce = new Lazy<StoryPlace>(() => StoryPlace.Of(StoryFiles.Content.Parse("stories/dunnottar/place.json")));   // (the first area, as these checks walk it; the whole place with its parts is loaded against the level below)
        private static DataNode Proof => StoryFiles.Content.Parse("stories/dunnottar/place.json")["proof"];
        private static CfgWorldTerrain Spec => StoryFiles.Tables.Config.World.Terrain;

        private static TerrainData Ground(bool gateOpen)
        {
            Def def = PlaceOnce.Value.ToDef();
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in PlaceOnce.Value.Doors) states[door.Gate] = gateOpen ? "open" : "closed";
            return StageFns.StageTerrain(StoryFiles.Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
        }

        /// <summary>Whether a man can stand at (x, z) on the floor `floor`: nothing of the masonry pushes his body from the spot.</summary>
        private static bool Stands(TerrainData terrain, double x, double z, double floor)
        {
            var at = new[] { x, z };
            bool moved = Terrain.PushOut(StoryFiles.Tables.Config, terrain, at, Spec.BodyRadius, floor, floor + Spec.BodyHeight, Spec.StepUp);
            return !moved || Math.Sqrt((at[0] - x) * (at[0] - x) + (at[1] - z) * (at[1] - z)) <= 0.04;
        }

        /// <summary>
        /// Walks from point to point ([x, z] each) by steps of a hand's length, from the floor at the first: null if a man walks it (the floor
        /// under each step within his step up and his reach down, his body clear of the masonry), or where and why he does not. `end`: the floor he ends on.
        /// </summary>
        private static string Walk(TerrainData terrain, IList<double[]> points, double floor, out double end)
        {
            const double step = 0.1;
            end = floor;
            for (int i = 1; i < points.Count; i++)
            {
                double length = Math.Sqrt(Math.Pow(points[i][0] - points[i - 1][0], 2) + Math.Pow(points[i][1] - points[i - 1][1], 2));
                int count = Math.Max(1, (int)Math.Ceiling(length / step));
                for (int k = 1; k <= count; k++)
                {
                    double x = points[i - 1][0] + (points[i][0] - points[i - 1][0]) * k / count;
                    double z = points[i - 1][1] + (points[i][1] - points[i - 1][1]) * k / count;
                    double next = Terrain.FloorAt(terrain, x, z, end + Spec.StepUp);
                    string where = " at " + x.ToString("0.0") + ", " + z.ToString("0.0") + " from the floor " + end.ToString("0.00");
                    if (double.IsInfinity(next)) return "no floor" + where;
                    if (end - next > Spec.ReachDown) return "a drop of " + (end - next).ToString("0.00") + where;
                    if (!Stands(terrain, x, z, next)) return "the masonry is in the way" + where;
                    end = next;
                }
            }
            return null;
        }

        /// <summary>A point of the proof, written as the place is in the picture's plan ([east, north] or [east, north, height]), in the simulation's space.</summary>
        private static double[] Point(DataNode node)
        {
            double[] plan = StoryPlace.Numbers(node);
            double[] ground = StorySpace.Ground(plan[0], plan[1]);
            return plan.Length > 2 ? new[] { ground[0], ground[1], plan[2] } : ground;
        }

        private static List<double[]> Points(DataNode list)
        {
            var points = new List<double[]>();
            for (int i = 0; i < list.Count; i++) points.Add(Point(list[i]));
            return points;
        }

        [Test]
        public void ThePlaceLoadsAgainstItsLevel()
        {
            StoryPlace place = PlaceOnce.Value;
            Assert.That(place.Check(LevelOnce.Value), Is.Empty);
            Assert.That(place.Regions.Count, Is.EqualTo(6));
            Assert.That(StoryPlace.Load(StoryFiles.Content, "dunnottar").Check(LevelOnce.Value), Is.Empty, "the whole place, with the top of the rock");
            Assert.That(place.Men.Count, Is.LessThanOrEqualTo(LevelOnce.Value.Settings.MenMost));
            TerrainData ground = Ground(false);
            foreach (StoryMan man in place.Men)
            {
                Assert.That(Terrain.FloorAt(ground, man.Post[0], man.Post[2], man.Post[1] + 0.1), Is.EqualTo(man.Post[1]).Within(0.01), man.Id + " stands on his floor");
                Assert.That(Stands(ground, man.Post[0], man.Post[2], man.Post[1]), Is.True, man.Id + " stands clear of the masonry");
                Assert.That(place.AreaAt(man.Post[0], man.Post[2], man.Post[1]), Is.EqualTo(man.Area), man.Id);
                if (man.Patrol != null) foreach (double[] point in man.Patrol) Assert.That(double.IsInfinity(Terrain.FloorAt(ground, point[0], point[1], man.Post[1] + 9)), Is.False, man.Id + "'s round has a floor under every point (a round may climb a flight: the guardroom's corporal goes up the second pend)");
            }
            foreach (StorySpot spot in place.Spots) Assert.That(place.AreaAt(spot.At[0], spot.At[1], Terrain.FloorAt(ground, spot.At[0], spot.At[1])), Is.Not.Null, spot.Kind + " " + spot.Id);
        }

        /// <summary>The drawn rock (Tools~/story/make_dunnottar_crag.py) was baked of the ground as it is now: else the boxes it left out and the ones it stands on are others.</summary>
        [Test]
        public void TheBakedRockIsOfThisGround()
        {
            using var file = new System.IO.BinaryReader(System.IO.File.OpenRead(System.IO.Path.Combine(StoryFiles.Assets, "Hacs", "Viewer", "Resources", "hacs-crag-dunnottar.bytes")));
            Assert.That(new string(file.ReadChars(4)), Is.EqualTo("CRAG"));
            Assert.That(file.ReadInt32(), Is.EqualTo(1));
            file.ReadBytes(24);
            string[] parts = { "place.json", "place-top.json", "place-sea.json", "place-palace.json", "place-deep.json" };
            Assert.That(file.ReadInt32(), Is.EqualTo(parts.Length));
            foreach (string part in parts) Assert.That(file.ReadInt32(), Is.EqualTo(StoryFiles.Content.Parse("stories/dunnottar/" + part)["ground"].Count), part + ": run make_dunnottar_crag.py again");
        }

        [Test]
        public void TheGateLiesNorthOfTheLionsDenInThePictureAndInTheWorld()
        {
            // In the picture: the file itself, read raw.
            DataNode areas = StoryFiles.Content.Parse("stories/dunnottar/place.json")["areas"];
            double North(string area) => areas[area][areas[area].Count - 1]["at"][1].Number();
            Assert.That(North("gate"), Is.GreaterThan(North("lionden")), "in the plan the gate is north of the den");
            Assert.That(North("benholm"), Is.GreaterThan(North("gate")), "and the lodging north of the gate");
            Assert.That(areas["pends"][0]["at"][0].Number(), Is.GreaterThan(areas["gate"][0]["at"][0].Number()), "and the pends east of it, toward the rock");
            // In the world: the ground the simulation is given. The court is found by its floor and the den by its, and the story's one
            // function says which way north is there.
            TerrainData ground = Ground(false);
            StoryPlace place = PlaceOnce.Value;
            double[] court = StorySpace.Ground(34, 0), den = StorySpace.Ground(36, -19), lodging = StorySpace.Ground(34, 9.5);
            Assert.That(Terrain.FloorAt(ground, court[0], court[1]), Is.EqualTo(26), "the court behind the gate");
            Assert.That(Terrain.FloorAt(ground, den[0], den[1]), Is.EqualTo(30), "the den");
            Assert.That(place.AreaAt(court[0], court[1], 26), Is.EqualTo("gate"));
            Assert.That(place.AreaAt(den[0], den[1], 30), Is.EqualTo("lionden"));
            Assert.That(place.AreaAt(lodging[0], lodging[1], 26), Is.EqualTo("benholm"));
            Assert.That(StorySpace.Plan(court[0], court[1])[1], Is.GreaterThan(StorySpace.Plan(den[0], den[1])[1]), "in the world the gate is north of the den");
            StoryMan corporal = place.Men.Find(m => m.Id == "gate-corporal"), keeper = place.Men.Find(m => m.Id == "pend-4");
            Assert.That(StorySpace.Plan(corporal.Post[0], corporal.Post[2])[1], Is.GreaterThan(StorySpace.Plan(den[0], den[1])[1]));
            // A facing goes the same road: the corporal looks west down the stair, the man at the pend's head north along his round's wall.
            Assert.That(StorySpace.FacingOf(Math.Cos(corporal.Facing), -Math.Sin(corporal.Facing)), Is.EqualTo(Math.PI).Within(1e-9).Or.EqualTo(-Math.PI).Within(1e-9));
            Assert.That(StorySpace.FacingOf(Math.Cos(keeper.Facing), -Math.Sin(keeper.Facing)), Is.EqualTo(Math.PI / 2).Within(1e-9));
            // And the stage's definition is that same ground.
            Def def = place.ToDef();
            SectionTerrain courtSlab = def.Sections[0].Terrain.Find(solid => solid.Id == "court"), denSlab = def.Sections[0].Terrain.Find(solid => solid.Id == "den");
            Assert.That(StorySpace.Plan(courtSlab.At[0], courtSlab.At[1])[1], Is.GreaterThan(StorySpace.Plan(denSlab.At[0], denSlab.At[1])[1]));
        }

        [Test]
        public void NoSignOfTheWorldsAxesIsOutsideTheOneFile()
        {
            // The story's sources never turn a plan into the world themselves: only StorySpace names the simulation's ground axes for a place.
            foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(StoryFiles.StoryRoot, "Core"), "*.cs"))
            {
                string name = System.IO.Path.GetFileName(file);
                if (name == "StorySpace.cs" || name == "StoryPlace.cs") continue;
                Assert.That(System.IO.File.ReadAllText(file), Does.Not.Contain("StorySpace."), name + " reads positions already turned by StoryPlace");
            }
            Assert.That(System.IO.File.ReadAllText(System.IO.Path.Combine(StoryFiles.StoryRoot, "Core", "StoryPlace.cs")), Does.Contain("StorySpace.Ground("));
        }

        [Test]
        public void EveryFlightIsClimbedAndComeDown()
        {
            TerrainData ground = Ground(true);
            DataNode flights = Proof["flights"];
            Assert.That(flights.Count, Is.EqualTo(8));
            for (int i = 0; i < flights.Count; i++)
            {
                string id = flights[i]["id"].Text();
                double[] foot = Point(flights[i]["foot"]), head = Point(flights[i]["head"]);
                double run = Math.Sqrt(Math.Pow(head[0] - foot[0], 2) + Math.Pow(head[1] - foot[1], 2));
                Assert.That((head[2] - foot[2]) / run, Is.LessThanOrEqualTo(Spec.SlopeMost), id + " is no steeper than a man climbs");
                Assert.That((head[2] - foot[2]) / flights[i]["steps"].Number(), Is.LessThanOrEqualTo(0.2), id + ": a step is a step");
                // A little beyond each end, along the flight.
                double ux = (head[0] - foot[0]) / run, uz = (head[1] - foot[1]) / run;
                var up = new List<double[]> { new[] { foot[0] - ux * 0.6, foot[1] - uz * 0.6 }, new[] { head[0] + ux * 0.6, head[1] + uz * 0.6 } };
                Assert.That(Walk(ground, up, foot[2], out double top), Is.Null, id + " up");
                Assert.That(top, Is.EqualTo(head[2]).Within(0.01), id + " up");
                up.Reverse();
                Assert.That(Walk(ground, up, head[2], out double bottom), Is.Null, id + " down");
                Assert.That(bottom, Is.EqualTo(foot[2]).Within(0.01), id + " down");
                // And at its edges, a body's breadth in.
                double half = flights[i]["width"].Number() / 2 - Spec.BodyRadius - 0.05;
                foreach (double side in new[] { -half, half })
                {
                    var edge = new List<double[]> { new[] { foot[0] + ux * 0.2 - uz * side, foot[1] + uz * 0.2 + ux * side }, new[] { head[0] - ux * 0.2 - uz * side, head[1] - uz * 0.2 + ux * side } };
                    Assert.That(Walk(ground, edge, Terrain.FloorAt(ground, edge[0][0], edge[0][1], foot[2] + Spec.StepUp), out double _), Is.Null, id + " along its edge");
                }
            }
        }

        [Test]
        public void EveryWayBetweenTwoAreasIsWalkedBothWays()
        {
            TerrainData ground = Ground(true);
            StoryPlace place = PlaceOnce.Value;
            DataNode walks = Proof["walks"];
            var walked = new List<string>();
            for (int i = 0; i < walks.Count; i++)
            {
                string key = walks[i]["link"].Text();
                StoryLink link = LevelOnce.Value.Links.Find(l => l.Key == key);
                Assert.That(link, Is.Not.Null, key + " is a link of the level");
                List<double[]> points = Points(walks[i]["points"]);
                // (Where floors lie over one another the walk says which it begins on.)
                double from = walks[i].Has("floor") ? walks[i]["floor"].Number() : Terrain.FloorAt(ground, points[0][0], points[0][1]);
                Assert.That(Terrain.FloorAt(ground, points[0][0], points[0][1], from + 0.1), Is.EqualTo(from).Within(0.01), key + " begins on a floor");
                Assert.That(place.AreaAt(points[0][0], points[0][1], from), Is.EqualTo(link.A), key + " begins in its first area");
                Assert.That(Walk(ground, points, from, out double to), Is.Null, key);
                double[] last = points[points.Count - 1];
                Assert.That(place.AreaAt(last[0], last[1], to), Is.EqualTo(link.B), key + " ends in its second area");
                points.Reverse();
                Assert.That(Walk(ground, points, to, out double back), Is.Null, key + " back");
                Assert.That(back, Is.EqualTo(from).Within(0.01), key + " back");
                walked.Add(key);
            }
            // Every link of the level between two areas this place holds is one of them.
            foreach (StoryLink link in LevelOnce.Value.Links)
                if (place.Regions.ContainsKey(link.A) && place.Regions.ContainsKey(link.B))
                    Assert.That(walked, Does.Contain(link.Key), "the way " + link.Key + " is not built");
        }

        [Test]
        public void TheLoopsAndTheGuardroomAreUnderCoverAndTheCourtIsNot()
        {
            StoryPlace place = PlaceOnce.Value;
            foreach (StoryMan man in place.Men)
            {
                bool covered = place.CoveredAt(man.Post[0], man.Post[2], man.Post[1] + 0.9);
                bool should = man.Id.StartsWith("gunner-") || man.Id == "pend-1" || man.Id == "pend-2" || man.Id == "pend-3";
                Assert.That(covered, Is.EqualTo(should), man.Id);
            }
        }

        [Test]
        public void TheGateShutStopsAManAndOpenLetsHimThroughUpright()
        {
            DataNode walks = Proof["walks"];
            List<double[]> through = null;
            for (int i = 0; i < walks.Count; i++) if (walks[i]["link"].Text() == "fiddle-gate") through = Points(walks[i]["points"]);
            TerrainData shut = Ground(false), open = Ground(true);
            double from = Terrain.FloorAt(shut, through[0][0], through[0][1]);
            Assert.That(Walk(shut, through, from, out double _), Does.Contain("masonry"));
            Assert.That(Walk(open, through, from, out double _), Is.Null);
            StoryDoor door = PlaceOnce.Value.Doors[0];
            Assert.That(door.Size[1], Is.GreaterThanOrEqualTo(2 * Spec.BodyRadius + 0.6), "a man and his arms");
            Assert.That(door.Top - door.Bottom, Is.GreaterThanOrEqualTo(Spec.BodyHeight + 0.3), "under the lintel with his helmet on");
            // The lintel does not stop his head; the jambs stop his shoulders.
            Assert.That(Stands(open, door.At[0], door.At[1], door.Bottom), Is.True);
            Assert.That(Stands(open, door.At[0], door.At[1] + door.Size[1] / 2 + 0.2, door.Bottom), Is.False);
        }

        [Test]
        public void NobodyWalksOutOfTheWorld()
        {
            TerrainData ground = Ground(true);
            StoryPlace place = PlaceOnce.Value;
            const double step = 0.25;
            var seen = new HashSet<(long, long, long)>();
            var queue = new Queue<(long Ix, long Iz, double Floor)>();
            void Reach(long ix, long iz, double floor)
            {
                if (seen.Add((ix, iz, (long)Math.Round(floor * 2)))) queue.Enqueue((ix, iz, floor));
            }
            Reach((long)Math.Round(place.StartAt[0] / step), (long)Math.Round(place.StartAt[2] / step), place.StartAt[1]);
            int lost = 0, falls = 0;
            var areas = new HashSet<string>();
            var outside = new List<string>();
            while (queue.Count > 0)
            {
                (long ix, long iz, double floor) = queue.Dequeue();
                string area = place.AreaAt(ix * step, iz * step, floor);
                if (area == null) { if (outside.Count < 5) outside.Add((ix * step) + ", " + (iz * step) + " at " + floor); continue; }
                areas.Add(area);
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    double x = (ix + dx) * step, z = (iz + dz) * step;
                    double next = Terrain.FloorAt(ground, x, z, floor + Spec.StepUp);
                    if (double.IsInfinity(next) || next < ground.Sea) { lost += 1; continue; }      // over the cliff into the sea: lost, and so not out
                    if (!Stands(ground, x, z, next)) continue;
                    if (floor - next > Spec.ReachDown) falls += 1;                                       // a fall inside the world: he lands, and goes on from there
                    Reach(ix + dx, iz + dz, next);
                }
            }
            Assert.That(outside, Is.Empty, "ground a man reaches that is in no area of the place");
            Assert.That(areas, Is.EquivalentTo(new[] { "moor", "fiddle", "gate", "benholm", "lionden", "pends" }), "and he reaches every area of it");
            Assert.That(lost, Is.GreaterThan(100), "the neck has the sea on both sides");
            Assert.That(seen.Count, Is.GreaterThan(100000));
            // The leaguer's side is shut: nobody walks west, north or south off the hill.
            Assert.That(seen.Min(cell => cell.Item1) * step, Is.GreaterThanOrEqualTo(-210));
            TestContext.Out.WriteLine(seen.Count + " places to stand, " + lost + " steps into the sea, " + falls + " falls inside the world");
        }

        [Test]
        public void TheGateShutLeavesTheLionsDenTheOnlyWayIn()
        {
            // With the portcullis down the court is still reached: by the den and the keeper's stair, as the routes say.
            TerrainData ground = Ground(false);
            DataNode walks = Proof["walks"];
            foreach (string key in new[] { "fiddle-lionden", "lionden-gate" })
                for (int i = 0; i < walks.Count; i++)
                    if (walks[i]["link"].Text() == key)
                    {
                        List<double[]> points = Points(walks[i]["points"]);
                        Assert.That(Walk(ground, points, Terrain.FloorAt(ground, points[0][0], points[0][1]), out double _), Is.Null, key);
                    }
        }

        [Test]
        public void TheGunLoopsSweepTheApproachAndAreBlindAtTheFootOfTheirWall()
        {
            TerrainData ground = Ground(false);
            DataNode loops = Proof["loops"];
            Assert.That(loops.Count, Is.EqualTo(9), "three floors of three");
            bool Sees(int loop, double[] point)
            {
                double[] eye = Point(loops[loop]["eye"]);
                return !Terrain.RayBlocked(ground, new[] { eye[0], eye[1] }, new[] { point[0], point[1] }, eye[2], point[2] + 1.2);
            }
            var uses = new int[loops.Count];
            foreach (double[] point in Points(Proof["swept"]))
            {
                int seeing = 0;
                for (int i = 0; i < loops.Count; i++) if (Sees(i, point)) { seeing += 1; uses[i] += 1; }
                Assert.That(seeing, Is.GreaterThanOrEqualTo(2), "loops that see a man at " + string.Join(", ", point));
            }
            Assert.That(uses.Count(n => n > 0), Is.GreaterThanOrEqualTo(6), "most loops bear on the approach");
            foreach (double[] point in Points(Proof["dead"]))
                for (int i = 0; i < loops.Count; i++)
                    Assert.That(Sees(i, point), Is.False, "the loop " + i + " sees the foot of its own wall at " + string.Join(", ", point));
            // A loop is a slit: the man behind it is seen from the approach only along it, and not from beside.
            double[] eye0 = Point(loops[0]["eye"]);
            Assert.That(Terrain.RayBlocked(ground, new[] { eye0[0], eye0[1] }, StorySpace.Ground(20, 19.5), eye0[2], 25.2), Is.True, "not from the side");
            // And the gate's own men do not see the approach through the gate wall while it is shut.
            Assert.That(Terrain.RayBlocked(ground, StorySpace.Ground(33, 0), StorySpace.Ground(12, 0), 27.6, 20.2), Is.True);
        }
    }
}
