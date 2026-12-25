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
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Think think = stage.Thinker(run, null);
            for (int second = 0; second < 1500 && next < points.Count && stuck == null && me.State != "out"; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    if (clock.Elapsed.TotalSeconds > 120) Assert.Fail("over 120 s of real time at " + w.Time.ToString("0") + " s of the night");
                    think(w, dt);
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
            Assert.That(stuck, Is.Null);
            Assert.That(me.State, Is.Not.EqualTo("out"));
            Assert.That(next, Is.EqualTo(points.Count));
        }

        // The way walked with the whole watch in the town, from a time on: how far he came, and how it went.
        private static (int Next, int Of, double Time, string State, bool Seen, string Tale) Among(string name, string who, uint seed, double from, bool runs, Func<double[], bool> until)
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
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            for (int second = 0; second < 600 && !there && next < points.Count && me.State != "out"; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    if (clock.Elapsed.TotalSeconds > 120) Assert.Fail("over 120 s of real time at " + w.Time.ToString("0") + " s of the night");
                    think(w, dt);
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
