// The Last Night's ways walked by the body itself, from the bed to the gap over the bank, with nobody else in the town: no wall, hole, step or drop of them stops him or hurts him. The points are
// the tool's (stories/lastnight/ways.json: Tools~/story/make_lastnight_place.py finds them on the solids), each with its floor and whether he creeps to it.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryLastNightWaysTests
    {
        [Test]
        public void EveryWayIsWalkedFromTheBedToTheBank([Values("quick", "slow", "silent")] string name, [Values("father", "daughter")] string who)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            place.Men.Clear(); place.Searches.Clear(); place.Opening = null;
            var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage, who);
            var points = new List<(double[] At, bool Low, string Plan)>();
            foreach (DataNode leg in content.Parse("stories/lastnight/ways.json")["ways"][name].Items)
                foreach (DataNode p in leg["points"].Items)
                    points.Add((StorySpace.Ground(p[0].Number(), p[1].Number()), p[3].Number() > 0, p[0].Number() + "," + p[1].Number() + " floor " + p[2].Number()));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            int next = 0;
            double nearer = 0, left = double.NaN, creeping = 0, warmed = 0;
            string stuck = null, chills = "";
            bool warms = false;
            Think think = stage.Thinker(run, null);
            var eye = new StoryEye(stage.Place);
            var walled = new List<string>();
            int looked = 0, close = 0, through = 0, inside = 0;
            double looks = -9;
            for (int second = 0; second < 1500 && next < points.Count && stuck == null && me.State != "out"; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    // (the camera as the follow camera wants it behind him, StoryLastNight.Eye, and as it is stood: looked at once a second)
                    int hips = P.Pelvis * 3;
                    bool lies = me.Crawling == true || me.State != "up";
                    double cos = Math.Cos(me.Yaw), sin = -Math.Sin(me.Yaw), side = StoryEye.Shoulder, back = StoryEye.Distance * Math.Cos(StoryEye.Pitch);
                    double[] him = { me.X[hips], me.X[hips + 1] + (lies ? StoryEye.LowAboveHips : StoryEye.AboveHips), me.X[hips + 2] };
                    double[] wanted = { him[0] - cos * back + sin * side, him[1] + StoryEye.Distance * Math.Sin(StoryEye.Pitch), him[2] - sin * back - cos * side };
                    eye.Body(me.X, me.Radius);
                    double[] at = eye.Stand(him, wanted, dt);
                    if (w.Time - looks >= 1)
                    {
                        looks = w.Time;
                        looked++;
                        double away = Math.Sqrt((at[0] - him[0]) * (at[0] - him[0]) + (at[1] - him[1]) * (at[1] - him[1]) + (at[2] - him[2]) * (at[2] - him[2]));
                        if (away < 0.3) { close++; walled.Add(w.Time.ToString("0") + " s only " + away.ToString("0.00") + " m from him at " + string.Join(",", StorySpace.Plan(him[0], him[2]).Select(v => v.ToString("0.0"))) + (lies ? " low" : "")); }
                        if (eye.Within(at)) inside++;
                        string solid = eye.Between(him, at);
                        if (solid != null) { through++; walled.Add(w.Time.ToString("0") + " s THROUGH " + solid + " at " + string.Join(",", StorySpace.Plan(him[0], him[2]).Select(v => v.ToString("0.0"))) + (lies ? " low" : "")); }
                    }
                    if (next >= points.Count) return;
                    // (Whoever is cold and comes by coals stays at them until his hands are warm again. The silent way needs it: gone without a stop, the cold takes the daughter's strength to rise at some six minutes, chill 0.8.)
                    double chill = Hacs.Sim.Physics.Afflictions.ChillOf(me);
                    if (w.Climate.Air > 7 && (warms || chill > 0.2) && chill > 0.05) { warms = true; warmed += dt; nearer = w.Time; me.Move = 0; me.GoTo = null; return; }
                    warms = false;
                    double far = StoryMinds.Flat(me, points[next].At);
                    while (next < points.Count && far < (points[next].Low ? 0.35 : 0.5)) { next++; if (next % 5 == 0) chills += " " + next + ":" + chill.ToString("0.00"); left = double.NaN; if (next < points.Count) far = StoryMinds.Flat(me, points[next].At); }
                    if (next >= points.Count) { me.Move = 0; me.GoTo = null; return; }
                    if (!(far > left - 0.1)) { left = far; nearer = w.Time; }
                    else if (w.Time - nearer > 25) stuck = "before point " + next + " (" + points[next].Plan + (points[next].Low ? ", creeping" : "") + "), at " + string.Join(",", StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]).Select(v => v.ToString("0.0"))) + " hips " + me.X[P.Pelvis * 3 + 1].ToString("0.00") + " " + me.State + (me.Crawling == true ? " crawling" : "");
                    bool low = points[next].Low;
                    if (low && me.Crawling != true) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                    else if (!low && me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    if (me.Crawling == true) creeping += dt;
                    me.Walking = true;
                    me.GoTo = new[] { points[next].At[0], 0, points[next].At[1] };
                    me.Move = 1;
                });
            TestContext.Out.WriteLine("way: " + name + " " + who + ": " + next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s, creeping " + creeping.ToString("0") + " s, warming " + warmed.ToString("0") + " s, chill" + chills + ", " + me.State + (stuck != null ? ", STUCK " + stuck : "") + (me.State == "up" ? "" : "; " + string.Join(" | ", world.Events.Skip(Math.Max(0, world.Events.Count - 8)).Select(e => e.Time.ToString("0.0") + " " + e.Kind + " " + string.Join("/", e.Effects ?? new List<string>())))));
            TestContext.Out.WriteLine("eye: " + name + " " + who + ": looked at " + looked + " times, a solid between him and it " + through + " times, nearer than 0.3 m " + close + " times, inside him " + inside + " times" + string.Concat(walled.Take(40).Select(l => "\n  " + l)));
            Assert.That(stuck, Is.Null);
            Assert.That(me.State, Is.Not.EqualTo("out"));
            Assert.That(next, Is.EqualTo(points.Count));
            Assert.That(through, Is.EqualTo(0), "the eye is in the room he is in");
        }

        // The dead corner under the slid roof, by the burnt beam and the fallen eave (about plan 23.0, 25.3): who holds the key from his bed straight along the first picture's view ends wedged in it, on his feet
        // or creeping. The view stays as it was. The eye finds a place out of his body and clothes, or he is not drawn; and never is a solid between.
        [Test]
        public void InADeadCornerTheEyeIsNotInHisClothes([Values("father", "daughter")] string who, [Values("walks", "runs", "creeps")] string how)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            place.Men.Clear(); place.Searches.Clear(); place.Opening = null;
            var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage, who);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Think think = stage.Thinker(run, null);
            StoryEye eye = new StoryEye(stage.Place), blind = new StoryEye(stage.Place), gauge = new StoryEye(stage.Place);
            // (the first picture's view: from his bed to the door, plan 1.1 east and 2.0 north)
            double cos = 1.1 / 2.283, sin = 2.0 / 2.283;
            int without = 0, inside = 0, solids = 0, of = 0, quilts = 0, before = 0;
            double nearest = 9, looks = 0;
            Assert.That(place.Soft.Exists(s => s.Holds(StorySpace.Ground(20.85, 29.5)[0], StorySpace.Ground(20.85, 29.5)[1], 1)), Is.True, "his quilts lie where they are drawn");
            var tale = new List<string>();
            Hacs.Sim.Engine.Sim.Advance(world, 40, (w, dt) =>
            {
                think(w, dt);
                if (how != "creeps" && me.Crawling == true && w.Time > 1 && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                int hips = P.Pelvis * 3;
                me.GoTo = new[] { me.X[hips] + cos * 3, 0, me.X[hips + 2] + sin * 3 }; me.Move = 1; me.Walking = how != "runs"; me.Running = how == "runs"; me.RunMode = how == "runs";
                bool lies = me.Crawling == true || me.State != "up";
                double back = StoryEye.Distance * Math.Cos(StoryEye.Pitch);
                double[] him = { me.X[hips], me.X[hips + 1] + (lies ? StoryEye.LowAboveHips : StoryEye.AboveHips), me.X[hips + 2] };
                double[] wanted = { him[0] - cos * back + sin * StoryEye.Shoulder, him[1] + StoryEye.Distance * Math.Sin(StoryEye.Pitch), him[2] - sin * back - cos * StoryEye.Shoulder };
                eye.Body(me.X, me.Radius); gauge.Body(me.X, me.Radius);
                double[] at = eye.Stand(him, wanted, dt), was = blind.Stand(him, wanted, dt);
                if (w.Time < looks) return;
                looks = w.Time + 0.25;
                of++;
                double gap = gauge.Gap(at);
                nearest = Math.Min(nearest, gap);
                if (gauge.Gap(was) < 0) without++;
                bool within = eye.Within(at);
                if (gap < 0) { inside++; Assert.That(within, Is.True, "in him, and he is drawn"); }
                string solid = eye.Between(him, at);
                if (solid != null) solids++;
                {
                    // (in the picture, across: 41 degrees to either side at 16:9; or so near under the lens that it looks down to him)
                    double tx = him[0] - at[0], tz = him[2] - at[2], away = Math.Sqrt(tx * tx + tz * tz);
                    if (away > 0.4 && (tx * cos + tz * sin) / away < Math.Cos(41 * Math.PI / 180) && !eye.Within(at)) before++;
                }
                if (place.Soft.Exists(s => s.Holds(at[0], at[2], at[1]))) quilts++;
                if (of % 8 == 1) tale.Add(w.Time.ToString("0") + " s: he at " + string.Join(",", StorySpace.Plan(him[0], him[2]).Select(v => v.ToString("0.0"))) + " hips " + me.X[hips + 1].ToString("0.0") + (lies ? " low" : "") + ", breast " + him[1].ToString("0.0") + ", eye " + gap.ToString("0.00") + " m off him at "
                    + string.Join(",", StorySpace.Plan(at[0], at[2]).Select(v => v.ToString("0.0"))) + " height " + at[1].ToString("0.0") + " (minding only the walls: " + gauge.Gap(was).ToString("0.00") + ")" + (within ? " NOT DRAWN" : "") + (solid != null ? " THROUGH " + solid : ""));
            });
            // (and out of it again when he turns, one way after the other round the compass)
            double[] held = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
            double out_ = 0;
            for (int k = 0; k < 8 && out_ < 1.5; k++)
            {
                double away = k * Math.PI / 4;
                Hacs.Sim.Engine.Sim.Advance(world, 6, (w, dt) =>
                {
                    think(w, dt);
                    me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(away) * 3, 0, me.X[P.Pelvis * 3 + 2] + Math.Sin(away) * 3 }; me.Move = 1; me.Walking = true; me.Running = false; me.RunMode = false;
                    out_ = Math.Max(out_, StoryMinds.Flat(me, held));
                });
            }
            tale.Add("then he turns and gets " + out_.ToString("0.0") + " m away");
            TestContext.Out.WriteLine("eye: the dead corner, " + who + " " + how + ": of " + of + " looks in his clothes " + inside + " times (minding only the walls: " + without + "), at the nearest " + nearest.ToString("0.00") + " m, a solid between " + solids + " times, he outside the picture " + before + " times\n  " + string.Join("\n  ", tale));
            Assert.That(out_, Is.GreaterThan(1.5), "he gets out of it");
            Assert.That(solids, Is.EqualTo(0));
            Assert.That(quilts, Is.EqualTo(0), "nor in the quilts");
            Assert.That(before, Is.LessThan(of / 20.0), "he is in the picture");
            if (how != "creeps") Assert.That(inside, Is.LessThan(of / 10.0), "on his feet there is mostly a place out of him");
        }

        // The way walked with the whole watch in the town, from a time on: how far he came, and how it went.
        private static (int Next, int Of, double Time, string State, bool Seen, string Tale) Among(string name, string who, uint seed, double from, bool runs, Func<double[], bool> until, List<string> tale = null)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            var stage = new StoryStage(StoryFiles.Tables, level, StoryPlace.Load(content, "lastnight"), StoryCast.Player(StoryFiles.Tables, level.Settings), seed);
            StoryRun run = StoryRun.Begin(level, stage, who);
            var points = new List<(double[] At, bool Low)>();
            foreach (DataNode leg in content.Parse("stories/lastnight/ways.json")["ways"][name].Items)
                foreach (DataNode p in leg["points"].Items) points.Add((StorySpace.Ground(p[0].Number(), p[1].Number()), p[3].Number() > 0));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            int next = 0;
            bool there = false;
            double facing = me.Yaw;
            NightTale hears = tale == null ? null : new NightTale(stage, level, tale) { Sees = 600 };
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            for (int second = 0; second < 600 && !there && next < points.Count && me.State != "out"; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    if (w.Time >= from) hears?.Look(w);
                    there |= next > 0 && until(StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]));
                    if (w.Time < from || there || next >= points.Count)
                    {
                        me.Move = 0;
                        me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                        return;
                    }
                    double far = StoryMinds.Flat(me, points[next].At);
                    while (next < points.Count && far < (points[next].Low ? 0.35 : 0.5)) { next++; if (next < points.Count) far = StoryMinds.Flat(me, points[next].At); }
                    if (next >= points.Count) return;
                    bool low = points[next].Low;
                    if (low && me.Crawling != true) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                    else if (!low && me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    me.Walking = !runs; me.Running = runs; me.RunMode = runs;
                    me.GoTo = new[] { points[next].At[0], 0, points[next].At[1] };
                    me.Move = 1;
                    facing = me.Yaw;
                });
            double[] at = StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]);
            return (next, points.Count, world.Time, me.State, stage.Minds.Log.Exists(l => l.Contains(">alert")), "at " + at[0].ToString("0.0") + "," + at[1].ToString("0.0") + "; " + string.Join(" | ", stage.Minds.Log.Where(l => l.Contains("alert")).Take(5)));
        }

        [Test]
        public void WhoLeavesWhenThePairHasGoneHearsWhatIsStillAbout([Values("father", "daughter")] string who)
        {
            // After the look over the sill, at 110 s: by the kitchen's low hatch and the back wall into the lanes, at a walk.
            var tale = new List<string>();
            var went = Among("slow", who, 1, 110, false, at => at[1] > 60, tale);
            TestContext.Out.WriteLine("way: gone at 110 s, " + who + ": " + went.State + " after " + went.Time.ToString("0") + " s, point " + went.Next + " of " + went.Of + (went.Seen ? ", SEEN" : ", unseen") + ", " + went.Tale + "\n  " + string.Join("\n  ", tale));
            Assert.That(tale.Count, Is.GreaterThan(0));
        }

        [Test]
        public void WhoGetsUpWhileTheYardIsEmptyIsThroughTheDrainBeforeAnybodySeesHim([Values("father", "daughter")] string who, [Values(1u, 2u, 3u)] uint seed)
        {
            // Up as soon as the black has lifted, by the kitchen's low hatch and the back wall, at a walk; the south side of the town's wall is z 40 and more.
            var went = Among("slow", who, seed, 13, false, at => at[1] > 41);
            TestContext.Out.WriteLine("way: out at once, " + who + " " + seed + ": " + went.State + " after " + went.Time.ToString("0") + " s, point " + went.Next + " of " + went.Of + (went.Seen ? ", SEEN" : ", unseen") + ", " + went.Tale);
            Assert.That(went.State, Is.EqualTo("up"));
            Assert.That(went.Seen, Is.False);
        }

        [Test]
        public void WhoRunsDownTheStreetsDies([Values(1u, 2u, 3u)] uint seed)
        {
            var went = Among("quick", "daughter", seed, 13, true, at => at[1] > 121);
            TestContext.Out.WriteLine("way: running, daughter " + seed + ": " + went.State + " after " + went.Time.ToString("0") + " s, point " + went.Next + " of " + went.Of + ", " + went.Tale);
            Assert.That(went.Seen, Is.True);
            Assert.That(went.State, Is.Not.EqualTo("up"));
        }
    }
}
