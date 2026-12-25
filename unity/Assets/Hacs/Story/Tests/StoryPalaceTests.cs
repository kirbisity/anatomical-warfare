using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// The palace and what lies under it (place-palace.json): every way of it walked both ways with its door open and shut by its door, the privy's shaft gone down alive and never up, every
    /// link of the level built somewhere in the place's files, nobody posted in a wall, never more than ten under arms in one place, and the sleepers.
    /// </summary>
    public class StoryPalaceTests
    {
        private static StoryPlace Place => StorySeaTests.PlaceOnce.Value;
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;
        private static DataNode Proof(string part) => StoryFiles.Content.Parse("stories/dunnottar/" + part)["proof"];

        private static TerrainData Ground(bool open)
        {
            Def def = Place.ToDef();
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in Place.Doors) states[door.Gate] = open ? "open" : "closed";
            return StageFns.StageTerrain(StoryFiles.Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
        }

        private static readonly Lazy<TerrainData> Open = new Lazy<TerrainData>(() => Ground(true)), Shut = new Lazy<TerrainData>(() => Ground(false));

        [Test]
        public void EveryWayIsWalkedBothWaysAndADoorShutStopsIt()
        {
            Assert.That(Place.Check(Level), Is.Empty);
            DataNode walks = Proof("place-palace.json")["walks"];
            var gated = new HashSet<string>(Place.Doors.Select(d => d.Link));
            for (int i = 0; i < walks.Count; i++)
            {
                string key = walks[i]["link"].Text();
                StoryLink link = Level.Links.Find(l => l.Key == key || l.B + "-" + l.A == key);
                Assert.That(link, Is.Not.Null, key + " is a link of the level");
                List<double[]> points = StorySeaTests.Points(walks[i]["points"]);
                double from = Terrain.FloorAt(Open.Value, points[0][0], points[0][1], walks[i]["floor"].Number() + 0.5);
                List<double[]> way = StorySeaTests.Walk(Open.Value, points, from, out string why);
                Assert.That(why, Is.Null, key);
                double[] last = way[way.Count - 1];
                Assert.That(new[] { Place.AreaAt(way[0][0], way[0][2], way[0][1]), Place.AreaAt(last[0], last[2], last[1]) }, Is.EquivalentTo(new[] { link.A, link.B }), key + " joins its two areas");
                if (gated.Contains(link.Key))
                {
                    StorySeaTests.Walk(Shut.Value, points, from, out why);
                    Assert.That(why, Does.Contain("in the way"), key + " with its door shut");
                }
                points.Reverse();
                StorySeaTests.Walk(Open.Value, points, last[1], out why);
                Assert.That(why, Is.Null, key + " back");
            }
        }

        [Test]
        public void EveryLinkOfTheLevelIsBuiltButTheOneKeptBack()
        {
            var built = new HashSet<string>();
            foreach (string part in new[] { "place.json", "place-top.json", "place-sea.json", "place-palace.json" })
            {
                DataNode proof = Proof(part);
                for (int i = 0; i < proof["walks"].Count; i++) built.Add(proof["walks"][i]["link"].Text());
                if (proof.Has("drops")) for (int i = 0; i < proof["drops"].Count; i++) built.Add(proof["drops"][i]["link"].Text());
            }
            foreach (StoryLink link in Level.Links)
            {
                if (built.Contains(link.Key) || built.Contains(link.B + "-" + link.A)) continue;
                Assert.That(Level.Area(link.B).Secret, Is.True, "the way " + link.Key + " is not built");
            }
        }

        [Test]
        public void ThePostsStandClearAndNoPlaceHoldsMoreThanTenUnderArms()
        {
            foreach (StoryMan man in Place.Men)
            {
                double floor = Terrain.FloorAt(Shut.Value, man.Post[0], man.Post[2], man.Post[1] + 0.1);
                Assert.That(floor, Is.EqualTo(man.Post[1]).Within(0.06), man.Id + " stands on his floor");
                Assert.That(Place.AreaAt(man.Post[0], man.Post[2], man.Post[1]), Is.EqualTo(man.Area), man.Id);
                var body = new[] { man.Post[0], man.Post[2] };
                Terrain.PushOut(StoryFiles.Tables.Config, Shut.Value, body, StoryFiles.Tables.Config.World.Terrain.BodyRadius, floor, floor + StoryFiles.Tables.Config.World.Terrain.BodyHeight, StoryFiles.Tables.Config.World.Terrain.StepUp);
                Assert.That(Math.Abs(body[0] - man.Post[0]) + Math.Abs(body[1] - man.Post[2]), Is.LessThan(0.06), man.Id + " stands clear of the masonry");
                if (man.Patrol == null) continue;
                var round = man.Patrol.ToList();
                if (round.Count > 2) round.Add(round[0]);      // (and back to its beginning: he goes round, not to and fro)
                StorySeaTests.Walk(Shut.Value, round, Terrain.FloorAt(Shut.Value, man.Patrol[0][0], man.Patrol[0][1], man.Post[1] + 0.5), out string why);
                if (man.Area != "ward" && man.Area != "wallwalk") Assert.That(why, Is.Null, man.Id + "'s round");
            }
            foreach (IGrouping<string, StoryMan> area in Place.Men.Where(m => m.Kind == "guard").GroupBy(m => m.Area)) Assert.That(area.Count(), Is.LessThanOrEqualTo(10), area.Key);
            foreach (StorySpot spot in Place.Spots)
            {
                double floor = Terrain.FloorAt(Shut.Value, spot.At[0], spot.At[1], (spot.Y ?? 1000) + 0.1);
                if (spot.Y != null) Assert.That(floor, Is.EqualTo(spot.Y.Value).Within(0.06), spot.Kind + " " + spot.Id + " lies on a floor");
            }
        }

        private static StoryRun Night(out StoryStage stage)
        {
            stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            return StoryRun.Begin(Level, stage);
        }

        private static void Advance(StoryRun run, double seconds) => Hacs.Sim.Engine.Sim.Advance(run.Stage.World, seconds, run.Stage.Thinker(run, null));

        [Test]
        public void ThePrivysShaftIsGoneDownAndNeverUp()
        {
            DataNode drops = Proof("place-palace.json")["drops"];
            Assert.That(drops.Count, Is.EqualTo(Level.Links.Count(l => l.OneWay)));
            List<double[]> points = StorySeaTests.Points(drops[0]["points"]);
            StoryLink link = Level.Links.Find(l => l.Key == drops[0]["link"].Text());
            // (each ledge within his reach down of the last; a body beside the face it has just come down is pushed off it, so the floors alone are looked at here, and the body below)
            CfgWorldTerrain spec = StoryFiles.Tables.Config.World.Terrain;
            double floor = drops[0]["floor"].Number();
            for (int i = 1; i < points.Count; i++)
                for (int k = 1; k <= 300; k++)
                {
                    double next = Terrain.FloorAt(Open.Value, points[i - 1][0] + (points[i][0] - points[i - 1][0]) * k / 300, points[i - 1][1] + (points[i][1] - points[i - 1][1]) * k / 300, floor + spec.StepUp);
                    Assert.That(floor - next, Is.LessThanOrEqualTo(spec.ReachDown), "at point " + i + ", from the floor " + floor);
                    floor = next;
                }
            var last = new[] { points[points.Count - 1][0], floor, points[points.Count - 1][1] };
            Assert.That(Place.AreaAt(points[0][0], points[0][1], 50), Is.EqualTo(link.A));
            Assert.That(Place.AreaAt(last[0], last[2], last[1]), Is.EqualTo(link.B));
            points.Reverse();
            StorySeaTests.Walk(Open.Value, points, last[1], out string why);
            Assert.That(why, Is.Not.Null, "nobody climbs it");
            // And a man goes down it, on his feet and unhurt.
            StoryRun run = Night(out StoryStage stage);
            foreach (StoryMind mind in stage.Minds.Minds) mind.State = "dead";
            Fighter me = stage.World.Fighters[0];
            points.Reverse();
            Fighters.PlaceOnFloor(me, points[0][0], points[0][1], 50, 0);
            int at = 1;
            double seconds = 0;
            while (seconds < 400 && me.State != "out" && at < points.Count)
            {
                me.Driven = true; me.Walking = true; me.Move = 0.7; me.GoTo = new[] { points[at][0], 0, points[at][1] };
                Advance(run, 0.2);
                seconds += 0.2;
                if (Math.Sqrt(Math.Pow(me.X[P.Pelvis * 3] - points[at][0], 2) + Math.Pow(me.X[P.Pelvis * 3 + 2] - points[at][1], 2)) < 0.4) at++;
            }
            TestContext.Out.WriteLine("down the shaft: " + at + " of " + points.Count + " points, " + seconds.ToString("0") + " s, state " + me.State + ", hips at " + me.X[P.Pelvis * 3 + 1].ToString("0.0") + ", stamina " + me.Stamina.ToString("0.00"));
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(at, Is.EqualTo(points.Count), "he comes out into the hole");
        }

        [Test]
        public void ASleeperSeesNothingAndWakesAtANoiseBesideHim()
        {
            StoryRun run = Night(out StoryStage stage);
            StoryMind sleeper = stage.Minds.Of("sleeper-1");
            Assert.That(sleeper.State, Is.EqualTo("sleep"));
            Fighter me = stage.World.Fighters[0], he = stage.Man("sleeper-1");
            Fighters.PlaceOnFloor(me, he.X[P.Pelvis * 3], he.X[P.Pelvis * 3 + 2] + (StorySpace.Ground(0, 1)[1] > 0 ? -2.2 : 2.2), 45, 0);
            Assert.That(stage.Minds.Sees(stage.World, Level, stage.Place, run.Facts, sleeper), Is.False);
            Advance(run, 1);
            Assert.That(sleeper.State, Is.EqualTo("sleep"), "a man standing still beside him");
            Assert.That(stage.Minds.Minds.Count(m => m.State == "sleep"), Is.EqualTo(10));
        }

        [Test]
        public void SleepersLieOnTheirBedsAndGetUpWhenWoken()
        {
            StoryRun run = Night(out StoryStage stage);
            World world = stage.World;
            Advance(run, 6);
            foreach (StoryMan man in stage.Place.Men.Where(m => m.Sleeps))
            {
                Fighter he = stage.Man(man.Id);
                double High(int part) => he.X[part * 3 + 1] - man.Post[1];
                double off = Math.Sqrt(Math.Pow(he.X[P.Pelvis * 3] - man.Post[0], 2) + Math.Pow(he.X[P.Pelvis * 3 + 2] - man.Post[2], 2));
                string how = man.Id + ": hips " + High(P.Pelvis).ToString("0.00") + ", head " + High(P.Head).ToString("0.00") + ", feet " + High(P.LFoot).ToString("0.00") + " " + High(P.RFoot).ToString("0.00") + " m over the bed, " + off.ToString("0.00") + " m off its middle, left hip " + (High(P.LHip) - High(P.RHip)).ToString("0.00") + " over the right";
                TestContext.Out.WriteLine(how);
                Assert.That(he.State, Is.EqualTo("down"), how);
                Assert.That(Math.Max(High(P.Pelvis), High(P.Head)), Is.LessThan(0.35), how);
                Assert.That(off, Is.LessThan(0.3), how);
                double over = High(P.LHip) - High(P.RHip);
                Assert.That(Math.Abs(over), int.Parse(man.Id.Substring(8)) % 3 == 1 ? Is.LessThan(0.06) : (NUnit.Framework.Constraints.IResolveConstraint)Is.GreaterThan(0.1), how);
                Assert.That(Solver.Asleep(world.Tables, he), Is.True, how + ": he costs nothing");
                Assert.That(StageBed.Own(world, he), Is.Not.Null, how + ": his weapon by him");
            }
            // Three of them, one on his back and one on each side, are woken by a noise at the door; each gets up by himself and first looks that way.
            foreach (string id in new[] { "sleeper-1", "sleeper-2", "sleeper-3" })
            {
                Fighter he = stage.Man(id);
                StoryMind mind = stage.Minds.Of(id);
                mind.Last = new[] { 185.8, he.X[P.Pelvis * 3 + 2] };
                double t = 0, up = -1, armed = -1;
                stage.Minds.Rouse(world, mind, mind.Last, "a noise");
                Assert.That(he.State, Is.EqualTo("down"), "he lies a moment first");
                bool looked = false;
                while (t < 25 && !(up >= 0 && armed >= 0 && t > up + 2))
                {
                    Advance(run, 0.1);
                    t += 0.1;
                    if (up < 0 && he.State == "up") up = t;
                    if (armed < 0 && he.Weapon != null && he.Weapon.Held) armed = t;
                    looked |= up >= 0 && t < up + 2.4 && Math.Cos(he.Yaw) > 0.7;
                }
                TestContext.Out.WriteLine(id + " is up after " + up.ToString("0.0") + " s, armed after " + armed.ToString("0.0") + " s, looked to the door: " + looked + ", hurt " + he.Hurt + ", state " + he.State + "/" + mind.State);
                Assert.That(up, Is.InRange(2.5, 14), id + " gets up, and not at once");
                Assert.That(looked, Is.True, id + " looks where the noise was");
                Assert.That(armed, Is.GreaterThan(0), id + " takes up his weapon");
            }
        }

        [Test]
        public void ASaveKeepsTheSleepersAsleep()
        {
            StoryRun run = Night(out StoryStage stage);
            Advance(run, 2);
            var save = StorySave.Of(run.Save());
            var again = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            again.Load(save, save.Facts);
            foreach (StoryMind mind in again.Minds.Minds.Where(m => m.State == "sleep"))
            {
                Assert.That(mind.Lies, Is.True);
                Assert.That(again.World.Fighters[mind.Fighter].State, Is.EqualTo("down"));
            }
        }
    }
}
