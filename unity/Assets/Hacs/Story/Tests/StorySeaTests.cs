using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// The way by the sea (place-sea.json): every way of it walked at the tide it is meant for and shut at the other; nobody caught by a rising sea without the time to reach dry ground; no state
    /// of the level a rest's tide locks a man into; and what the water does to a man in it (StageWade).
    /// </summary>
    public class StorySeaTests
    {
        internal static readonly Lazy<StoryLevel> LevelOnce = new Lazy<StoryLevel>(() => StoryLevel.Load(StoryFiles.Content, "dunnottar"));
        internal static readonly Lazy<StoryPlace> PlaceOnce = new Lazy<StoryPlace>(() => StoryPlace.Load(StoryFiles.Content, "dunnottar"));
        private static DataNode Proof => StoryFiles.Content.Parse("stories/dunnottar/place-sea.json")["proof"];
        private static CfgWorldTerrain Spec => StoryFiles.Tables.Config.World.Terrain;

        private static readonly Lazy<TerrainData> GroundOnce = new Lazy<TerrainData>(() =>
        {
            Def def = PlaceOnce.Value.ToDef();
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in PlaceOnce.Value.Doors) states[door.Gate] = "closed";
            return StageFns.StageTerrain(StoryFiles.Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
        });

        private static double[] Point(DataNode node) => StorySpace.Ground(node[0].Number(), node[1].Number());

        internal static List<double[]> Points(DataNode list)
        {
            var points = new List<double[]>();
            for (int i = 0; i < list.Count; i++) points.Add(Point(list[i]));
            return points;
        }

        // Every place a foot is set on the way, [x, floor, z], a hand's length apart; `why`: where and why he does not get on, or null.
        private static List<double[]> Walk(List<double[]> points, double floor, out string why) => Walk(GroundOnce.Value, points, floor, out why);

        internal static List<double[]> Walk(TerrainData terrain, List<double[]> points, double floor, out string why)
        {
            var at = new List<double[]> { new[] { points[0][0], floor, points[0][1] } };
            why = null;
            for (int i = 1; i < points.Count; i++)
            {
                double dx = points[i][0] - points[i - 1][0], dz = points[i][1] - points[i - 1][1];
                int count = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dz * dz) / 0.1));
                for (int k = 1; k <= count; k++)
                {
                    double x = points[i - 1][0] + dx * k / count, z = points[i - 1][1] + dz * k / count, next = Terrain.FloorAt(terrain, x, z, floor + Spec.StepUp);
                    string where = " at " + x.ToString("0.0") + ", " + z.ToString("0.0") + " from the floor " + floor.ToString("0.00");
                    if (double.IsInfinity(next)) why = "no floor" + where;
                    else if (floor - next > Spec.ReachDown) why = "a drop of " + (floor - next).ToString("0.00") + where;
                    else
                    {
                        var body = new[] { x, z };
                        if (Terrain.PushOut(StoryFiles.Tables.Config, terrain, body, Spec.BodyRadius, next, next + Spec.BodyHeight, Spec.StepUp) && Math.Sqrt((body[0] - x) * (body[0] - x) + (body[1] - z) * (body[1] - z)) > 0.04) why = "the rock is in the way" + where;
                    }
                    if (why != null) return at;
                    floor = next;
                    at.Add(new[] { x, floor, z });
                }
            }
            return at;
        }

        private static double Depth(string tide, double[] at) => PlaceOnce.Value.Water.Over(at[0], at[2]) ? Math.Max(0, PlaceOnce.Value.Water.Levels[tide] - at[1]) : 0;

        [Test]
        public void ThePlaceLoadsWithItsSea()
        {
            Assert.That(PlaceOnce.Value.Check(LevelOnce.Value), Is.Empty);
            Assert.That(PlaceOnce.Value.Water.Levels["high"] - PlaceOnce.Value.Water.Levels["low"], Is.EqualTo(3.5));
        }

        [TestCase("place-sea.json")]
        [TestCase("place-deep.json")]
        public void EveryWayIsWalkedAtItsTideAndShutAtTheOther(string part)
        {
            const double wade = 0.75, shut = 1.6;
            DataNode walks = StoryFiles.Content.Parse("stories/dunnottar/" + part)["proof"]["walks"];
            var walked = new List<string>();
            for (int i = 0; i < walks.Count; i++)
            {
                string key = walks[i]["link"].Text();
                StoryLink link = LevelOnce.Value.Links.Find(l => l.Key == key);
                Assert.That(link, Is.Not.Null, key + " is a link of the level");
                List<double[]> points = Points(walks[i]["points"]);
                double from = walks[i].Has("floor") ? Terrain.FloorAt(GroundOnce.Value, points[0][0], points[0][1], walks[i]["floor"].Number() + 0.5) : Terrain.FloorAt(GroundOnce.Value, points[0][0], points[0][1]);
                List<double[]> way = Walk(points, from, out string why);
                Assert.That(why, Is.Null, key);
                double[] last = way[way.Count - 1];
                var ends = new[] { PlaceOnce.Value.AreaAt(way[0][0], way[0][2], way[0][1]), PlaceOnce.Value.AreaAt(last[0], last[2], last[1]) };
                Assert.That(ends, Is.EquivalentTo(new[] { link.A, link.B }), key + " joins its two areas");
                points.Reverse();
                Walk(points, last[1], out why);
                Assert.That(why, Is.Null, key + " back");
                string tide = walks[i].Has("tide") ? walks[i]["tide"].Text() : null;
                Assert.That(link.Needs.Tide, Is.EqualTo(tide), key + " asks the level's tide");
                double low = way.Max(at => Depth("low", at)), high = way.Max(at => Depth("high", at));
                TestContext.Out.WriteLine(key + ": " + (way.Count * 0.1).ToString("0") + " m, deepest " + low.ToString("0.00") + " at low water, " + high.ToString("0.00") + " at high");
                Assert.That(low, Is.LessThanOrEqualTo(wade), key + " at low water");
                if (tide == null) Assert.That(high, Is.Zero, key + " is dry at high water");
                else Assert.That(high, Is.GreaterThan(shut), key + " is shut at high water");
                walked.Add(key);
            }
            var built = new HashSet<string>(StoryFiles.Content.Parse("stories/dunnottar/" + part)["areas"].Members.Select(m => m.Key));
            foreach (StoryLink link in LevelOnce.Value.Links)
                if (built.Contains(link.A) && built.Contains(link.B) && link.Key != "moor-fiddle") Assert.That(walked, Does.Contain(link.Key), "the way " + link.Key + " is not built");
        }

        [Test]
        public void ARisingSeaLeavesTimeToReachDryGroundFromEveryStepOfTheFoot()
        {
            StoryWater water = PlaceOnce.Value.Water;
            List<double[]> foot = Walk(Points(Proof["foot"]), 0.2, out string why);
            Assert.That(why, Is.Null);
            var dry = new List<double[]>();
            for (int i = 0; i < Proof["refuges"].Count; i++) dry.Add(Point(Proof["refuges"][i]["at"]));
            // (each refuge's nearest step of the foot, and how far off it lies)
            var gate = dry.Select(at => { int near = 0; double best = double.PositiveInfinity; for (int k = 0; k < foot.Count; k++) { double d = Math.Sqrt(Math.Pow(foot[k][0] - at[0], 2) + Math.Pow(foot[k][2] - at[1], 2)); if (d < best) { best = d; near = k; } } return (near, best); }).ToList();
            double worst = 0;
            for (int start = 0; start < foot.Count; start += 10)
            {
                double least = double.PositiveInfinity;
                foreach ((int near, double off) in gate)
                {
                    // He sees it come (the word is said when it turns), walks to the nearest dry ground as the water lets him, and is never in it over his chest.
                    double time = 5, deepest = 0;
                    int way = Math.Sign(near - start);
                    for (int k = start; ; k += way)
                    {
                        double deep = Math.Max(0, water.Levels["low"] + water.Rise * time - foot[k][1]);
                        deepest = Math.Max(deepest, deep);
                        time += 0.1 / (1.2 * Share(deep));
                        if (k == near) break;
                    }
                    double left = off;
                    while (left > 0) { double deep = Math.Max(0, water.Levels["low"] + water.Rise * time - foot[near][1]); deepest = Math.Max(deepest, deep); time += 0.1 / (1.2 * Share(deep)); left -= 0.1; }
                    least = Math.Min(least, deepest);
                }
                worst = Math.Max(worst, least);
                Assert.That(least, Is.LessThan(1.2), "caught at " + foot[start][0].ToString("0") + ", " + foot[start][2].ToString("0"));
            }
            TestContext.Out.WriteLine("the deepest a man who turns at once is in it: " + worst.ToString("0.00") + " m");
        }

        [Test]
        public void AManShutInByTheTideWaitsOnTheLedgeAndCannotPassTheWater()
        {
            StoryRun run = Night("high", out StoryStage stage);
            Fighter me = stage.World.Fighters[0];
            StoryBox ledge = stage.Place.Water.Ledges[stage.Place.Water.Ledges.Count - 1];
            Fighters.PlaceOnFloor(me, ledge.At[0], ledge.At[1], 4.6, 0);
            Advance(run, 1);
            Assert.That(run.Facts.Area, Is.EqualTo("deep"));
            Assert.That(stage.Wade.Swimming, Is.Empty, "the ledge is dry at high water");
            // In at the stair's foot at high water: the roof of the passage is under the sea, and a man at the surface comes no further.
            double[] foot = StorySpace.Ground(196.5, -10.4), beyond = StorySpace.Ground(190.8, -10.4);
            Fighters.PlaceOnFloor(me, foot[0], foot[1], 1.8, 0);
            for (int i = 0; i < 40; i++)
            {
                me.Driven = true; me.Walking = true; me.Move = 1; me.GoTo = new[] { beyond[0], 0, beyond[1] };
                Advance(run, 0.25);
            }
            double east = StorySpace.Ground(1, 0)[0] * me.X[P.Pelvis * 3];
            TestContext.Out.WriteLine("at high water he is held at " + east.ToString("0.0") + " east, hips at " + me.X[P.Pelvis * 3 + 1].ToString("0.0"));
            Assert.That(east, Is.GreaterThan(194), "the way is shut by the water");
            // On the ledge again: after a while the sea turns for him.
            me.GoTo = null; me.Move = 0;
            Fighters.PlaceOnFloor(me, ledge.At[0], ledge.At[1], 4.6, 0);
            for (int i = 0; i < 160 && stage.WaterLevel > 0.05; i++) Advance(run, 1);
            Assert.That(me.X[P.Pelvis * 3 + 1], Is.GreaterThan(5), "he stayed on the ledge");
            Assert.That(stage.WaterLevel, Is.LessThan(0.1), "the way is open again");
            Assert.That(me.State, Is.EqualTo("up"));
        }

        private static double Share(double deep) => deep <= 0.15 ? 1 : deep <= 0.3 ? 0.9 : deep <= 0.5 ? 0.75 : deep <= 0.8 ? 0.55 : deep <= 1.0 ? 0.4 : 0.3;

        [Test]
        public void NoTideLocksAManInWhenOnlyARestMovesIt()
        {
            // In the world nobody waits but at a fire: the level walked without the waiting move.
            StoryLevel level = LevelOnce.Value;
            var seen = new Dictionary<long, StoryFacts>();
            var next = new Dictionary<long, List<long>>();
            var queue = new Queue<long>();
            long Add(StoryFacts facts) { long key = level.KeyOf(facts); if (!seen.ContainsKey(key)) { seen[key] = facts; queue.Enqueue(key); } return key; }
            Add(StoryRules.Begin(level));
            while (queue.Count > 0)
            {
                long key = queue.Dequeue();
                next[key] = new List<long>();
                foreach (StoryMove move in StoryRules.Moves(level, seen[key]))
                {
                    if (move.Kind == StoryMoveKind.Wait) continue;
                    StoryFacts after = seen[key].Clone();
                    StoryRules.Apply(level, after, move);
                    next[key].Add(Add(after));
                }
            }
            var back = new Dictionary<long, List<long>>();
            foreach (KeyValuePair<long, List<long>> from in next) foreach (long to in from.Value) { if (!back.TryGetValue(to, out List<long> list)) back[to] = list = new List<long>(); list.Add(from.Key); }
            HashSet<long> Reaches(IEnumerable<long> targets)
            {
                var ok = new HashSet<long>(targets);
                var go = new Queue<long>(ok);
                while (go.Count > 0) if (back.TryGetValue(go.Dequeue(), out List<long> list)) foreach (long k in list) if (ok.Add(k)) go.Enqueue(k);
                return ok;
            }
            Assert.That(Reaches(seen.Where(s => StoryRules.Ending(level, s.Value) != null).Select(s => s.Key)).Count, Is.EqualTo(seen.Count), "an ending can still be reached");
            Assert.That(Reaches(seen.Where(s => s.Value.Area == "moor").Select(s => s.Key)).Count, Is.EqualTo(seen.Count), "and the start walked back to");
            TestContext.Out.WriteLine(seen.Count + " states");
        }

        // ---- the men in it

        private static StoryRun Night(string tide, out StoryStage stage)
        {
            stage = new StoryStage(StoryFiles.Tables, LevelOnce.Value, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Dressed(LevelPresets.Preset(StoryFiles.Tables, "forgerTobin"), "scotsFolk", 0, null), 1);
            StoryRun run = StoryRun.Begin(LevelOnce.Value, stage);
            if (StoryClock.Tide(LevelOnce.Value, run.Facts) != tide) { StoryClock.Pass(run.Facts, 1); stage.Make(run.Facts, null, 0); }
            Assert.That(stage.WaterLevel, Is.EqualTo(stage.Place.Water.Levels[tide]));
            foreach (StoryMind mind in stage.Minds.Minds) mind.State = "dead";      // (nobody comes: the water alone)
            return run;
        }

        private static void Put(StoryStage stage, Fighter man, double east, double north)
        {
            double[] at = StorySpace.Ground(east, north);
            Fighters.PlaceOnFloor(man, at[0], at[1], Terrain.FloorAt(stage.World.Arena.Terrain, at[0], at[1]), 0);
        }

        private static void Advance(StoryRun run, double seconds) => Hacs.Sim.Engine.Sim.Advance(run.Stage.World, seconds, run.Stage.Thinker(run, null));

        // (a depth on the haven's beach at high water: 4.4 at z -35 down to 0.15 at -59)
        private static double North(double deep) => -35 - (4.4 - (3.5 - deep)) / ((4.4 - 0.15) / 24);

        [Test]
        public void TheDeeperHeStandsTheSlowerHisLegsAndHisStepIsTheWaters()
        {
            StoryRun run = Night("high", out StoryStage stage);
            Fighter me = stage.World.Fighters[0];
            double dry = 0, was = 2;
            foreach (double deep in new[] { -0.3, 0.3, 0.6, 1.0, 1.3 })
            {
                Put(stage, me, -40, North(deep));
                Advance(run, 0.3);
                double foot = me.Body.Gear.Foot;
                if (deep < 0) dry = foot;
                TestContext.Out.WriteLine(deep + " m: footwork " + (foot / dry).ToString("0.00") + ", a run is heard at " + stage.Minds.Step(3, true, 0, me).ToString("0.0") + " m, on " + stage.Minds.GroundOf(me));
                Assert.That(foot, Is.LessThan(was));
                was = foot;
                Assert.That(stage.Minds.GroundOf(me), Is.EqualTo(deep < 0 ? "shingle" : "water"));
            }
            Put(stage, me, -40, -34);
            Advance(run, 0.3);
            Assert.That(me.Body.Gear.Foot, Is.EqualTo(dry).Within(1e-9), "and out of it his legs are his own again");
            Assert.That(me.Wading, Is.Null);
        }

        [Test]
        public void AManInHarnessGoesDownAndAFisherKeepsHisHeadUpAWhile()
        {
            StoryRun run = Night("high", out StoryStage stage);
            Fighter me = stage.World.Fighters[0], pike = stage.Man("pend-1"), wet = stage.Man("gate-1");
            TestContext.Out.WriteLine("kit: the fisher " + StageWade.Carried(me).ToString("0.0") + " kg, the pikeman " + StageWade.Carried(pike).ToString("0.0") + ", the musketeer " + StageWade.Carried(wet).ToString("0.0"));
            Assert.That(StageWade.Floats(me), Is.True);
            Assert.That(StageWade.Floats(wet), Is.True);
            Assert.That(StageWade.Floats(pike), Is.False);
            Put(stage, me, -45, North(2.6));
            Put(stage, pike, -30, North(1.9));
            Put(stage, wet, -20, North(1.1));
            Advance(run, 5);
            Assert.That(stage.Wade.Swimming, Has.Member(me.Id));
            double Over(int part) => me.X[part * 3 + 1] - stage.WaterLevel.Value;
            TestContext.Out.WriteLine("the swimmer: head " + Over(P.Head).ToString("0.00") + ", neck " + Over(P.Neck).ToString("0.00") + ", hips " + Over(P.Pelvis).ToString("0.00") + " m over the water, over a bottom " + Depth("high", new[] { me.X[P.Pelvis * 3], Terrain.FloorAt(stage.World.Arena.Terrain, me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]), me.X[P.Pelvis * 3 + 2] }).ToString("0.00") + " m down");
            Assert.That(Over(P.Head), Is.InRange(0.02, 0.45), "his head is out of the water");
            Assert.That(Over(P.Pelvis), Is.LessThan(-0.2), "and his hips are in it");
            // A slow stroke: the hands go wide and come together again, near the water's face.
            double widest = 0, closest = 9, highest = -9, lowest = 9;
            for (int k = 0; k < 30; k++)
            {
                Advance(run, 0.1);
                double wide = Math.Sqrt(Math.Pow(me.X[P.LHand * 3] - me.X[P.RHand * 3], 2) + Math.Pow(me.X[P.LHand * 3 + 2] - me.X[P.RHand * 3 + 2], 2));
                widest = Math.Max(widest, wide); closest = Math.Min(closest, wide);
                highest = Math.Max(highest, Over(P.LHand)); lowest = Math.Min(lowest, Over(P.LHand));
            }
            TestContext.Out.WriteLine("the swimmer's hands: " + closest.ToString("0.00") + " to " + widest.ToString("0.00") + " m apart, " + lowest.ToString("0.00") + " to " + highest.ToString("0.00") + " m over the water");
            Assert.That(widest - closest, Is.GreaterThan(0.35), "his arms stroke");
            Assert.That(highest, Is.GreaterThan(-0.03), "and his hands come to the surface");
            Assert.That(stage.Wade.Swimming, Has.No.Member(pike.Id));
            Assert.That(me.Stamina, Is.LessThan(1));
            Assert.That(stage.Wade.Wet, Has.Member(wet.Id), "to the chest: his powder is under");
            Assert.That(((IStage)stage).Damp(stage.World, wet)?.Misfire, Is.EqualTo(1));
            Assert.That(((IStage)stage).Damp(stage.World, stage.Man("gate-2")), Is.Null, "a dry man's gun is the world's");
            Assert.That(pike.State, Is.Not.EqualTo("out"));
            Advance(run, 27);
            Assert.That(pike.State, Is.EqualTo("out"), "drowned under his iron");
            Assert.That(me.State, Is.Not.EqualTo("out"));
            double spent = 32;
            while (me.State != "out" && spent < 150) { Advance(run, 5); spent += 5; }
            TestContext.Out.WriteLine("the fisher out of his depth: " + (me.State == "out" ? "lost after " + spent + " s" : "still up after " + spent + " s, stamina " + me.Stamina.ToString("0.00")));
            Assert.That(me.State, Is.EqualTo("out"), "nobody stays out there for ever");
            Assert.That(run.Down, Is.True);
        }

        [Test]
        public void ForAManCutOffOnALedgeTheSeaTurnsAndHeIsTold()
        {
            StoryRun run = Night("high", out StoryStage stage);
            DataNode ledge = Proof["ledges"][1];
            double[] at = Point(ledge["at"]);
            Fighters.PlaceOnFloor(stage.World.Fighters[0], at[0], at[1], ledge["top"].Number(), 0);
            Advance(run, stage.Place.Water.After - 5);
            Assert.That(stage.WaterLevel, Is.EqualTo(3.5), "he waits a while");
            int told = run.Told.Count;
            Advance(run, 15);
            Assert.That(run.Told.Skip(told).Any(t => t.Word == "say.ebb"), Is.True);
            Assert.That(stage.WaterLevel, Is.LessThan(3.4), "and sees it fall");
            Advance(run, 85);
            Assert.That(stage.WaterLevel, Is.Zero, "to the ebb: the foot is walked again");
            Assert.That(stage.World.Fighters[0].State, Is.EqualTo("up"));
        }

        [Test]
        public void TheSeaFollowsTheClock()
        {
            StoryRun run = Night("low", out StoryStage stage);
            StoryClock.Pass(run.Facts, 1);
            Advance(run, 10);
            Assert.That(stage.WaterLevel, Is.EqualTo(10 * stage.Place.Water.Rise).Within(0.01), "in play it creeps");
            stage.Make(run.Facts, stage.FireAt("cave"), 1);
            Assert.That(stage.WaterLevel, Is.EqualTo(3.5), "with a new bout it is there");
            Assert.That(stage.FireAt("cave")[1], Is.EqualTo(5).Within(0.01), "the cave's fire is on its shelf, not on its roof");
            Assert.That(stage.FireAt("crypt")[1], Is.LessThan(46), "and the undercroft's under the chapel's floor");
        }
    }
}
