// The Last Night from the sixth minute to the end (Tools~/story/lastnight_rest.py): its three ways walked by the body itself from the bed, through the drain, over the bank and the ice to the
// far bank, where the story ends; the cellar gone into and left again; the one other ending; no dead end in the graph; the stretch after the pavilion with nobody and no sound in it; and the
// ways walked carefully among the whole watch, counting how many men are near.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryLastNightRestTests
    {
        private sealed class Point { public double[] At; public bool Low; public string Plan; public double Floor; }

        // (The play's slow way from the bed to the drain's mouth, where the three ways part: the first five minutes flow into the rest.)
        private const int ToTheDrain = 3;

        private static List<Point> Legs(DataFolder content, string way, int from = 0, int count = int.MaxValue)
        {
            var points = new List<Point>();
            DataNode legs = content.Parse("stories/lastnight/ways.json")["ways"][way];
            for (int i = from; i < legs.Count && i < from + count; i++)
                foreach (DataNode p in legs[i]["points"].Items)
                    points.Add(new Point { At = StorySpace.Ground(p[0].Number(), p[1].Number()), Low = p[3].Number() > 0, Floor = p[2].Number(), Plan = p[0].Number() + "," + p[1].Number() + " floor " + p[2].Number() });
            return points;
        }

        private static StoryRun Night(string who, uint seed, bool alone, out StoryStage stage, out StoryLevel level)
        {
            DataFolder content = DataFolder.Content();
            level = StoryLevel.Load(content, "lastnight");
            string preset = level.Settings.Players.Find(p => p.Id == who).Preset;
            level.Settings.Player = preset;
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            if (alone) { place.Men.Clear(); place.Searches.Clear(); place.Opening = null; }
            stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), seed);
            return StoryRun.Begin(level, stage, who);
        }

        private static string Where(Fighter me) => string.Join(",", StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]).Select(v => v.ToString("0.0"))) + " hips " + me.X[P.Pelvis * 3 + 1].ToString("0.00");

        // One step of the walker: toward the next point, creeping where the way says. Returns what stops him for good (null: nothing).
        private sealed class Walker
        {
            public int Next;
            public double Creeping, Nearer, Left = double.NaN;
            public string Stuck;

            // (a tread of a stair: the point lies on another floor than the one before it, a step away; he must stand on it, not pass by it)
            internal static bool Tread(List<Point> points, int i) => i > 0 && Math.Abs(points[i].Floor - points[i - 1].Floor) > 0.1 && Math.Abs(points[i].Floor - points[i - 1].Floor) < 0.45 && Math.Sqrt(Math.Pow(points[i].At[0] - points[i - 1].At[0], 2) + Math.Pow(points[i].At[1] - points[i - 1].At[1], 2)) < 1.0;

            public void Step(World w, double dt, Fighter me, List<Point> points, bool go, bool creep = false)
            {
                if (Next >= points.Count || Stuck != null) { me.Move = 0; me.GoTo = null; return; }
                double far = StoryMinds.Flat(me, points[Next].At);
                while (Next < points.Count && far < (Tread(points, Next) ? 0.18 : points[Next].Low ? 0.35 : 0.5)) { Next++; Left = double.NaN; if (Next < points.Count) far = StoryMinds.Flat(me, points[Next].At); }
                if (Next >= points.Count) { me.Move = 0; me.GoTo = null; return; }
                if (!go) { me.Move = 0; me.GoTo = null; Nearer = w.Time; return; }
                if (!(far > Left - 0.1)) { Left = far; Nearer = w.Time; }
                else if (w.Time - Nearer > 25) { Stuck = "before point " + Next + " (" + points[Next].Plan + (points[Next].Low ? ", creeping" : "") + "), at " + Where(me) + " " + me.State + (me.Crawling == true ? " crawling" : ""); return; }
                bool low = points[Next].Low || creep;
                if (low && me.Crawling != true) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                else if (!low && me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                if (me.Crawling == true) Creeping += dt;
                me.Walking = true;
                me.GoTo = new[] { points[Next].At[0], 0, points[Next].At[1] };
                me.Move = 1;
            }
        }

        private static string Last(World world) => string.Join(" | ", world.Events.Skip(Math.Max(0, world.Events.Count - 8)).Select(e => e.Time.ToString("0.0") + " " + e.Kind + " " + string.Join("/", e.Effects ?? new List<string>())));

        [Test]
        public void EveryWayIsWalkedFromTheBedOverTheIceToItsEnding([Values("wall", "houses", "lanes", "roof")] string name, [Values("father", "daughter")] string who)
        {
            StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            List<Point> points = Legs(content, "slow", 0, ToTheDrain);
            int joined = points.Count;
            points.AddRange(Legs(content, name));
            Assert.That(Math.Sqrt(Math.Pow(points[joined - 1].At[0] - points[joined].At[0], 2) + Math.Pow(points[joined - 1].At[1] - points[joined].At[1], 2)), Is.LessThan(0.6), "the way begins where the first five minutes' way through the drain comes out");
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var walker = new Walker();
            var areas = new List<string>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Think think = stage.Thinker(run, null);
            double chill = 0, warmed = 0, chillIn = 0, coals = 0;
            for (int second = 0; second < 4200 && walker.Next < points.Count && walker.Stuck == null && me.State != "out" && run.Ended == null; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    if (clock.Elapsed.TotalSeconds > 400) Assert.Fail("over 400 s of real time at " + w.Time.ToString("0") + " s of the night, at " + Where(me));
                    think(w, dt);
                    if (areas.Count == 0 || areas[areas.Count - 1] != run.Facts.Area) areas.Add(run.Facts.Area);
                    chill = Math.Max(chill, stage.Minds.Breath?.Chill ?? 0);
                    // (on the one warm floor he stays until the cold has left him, as anybody would: the houses' way is long and mostly crept)
                    double cold = stage.Minds.Breath?.Chill ?? 0;
                    double[] plan = StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]);
                    bool byCoals = Math.Sqrt(Math.Pow(plan[0] - 44.9, 2) + Math.Pow(plan[1] - 47.6, 2)) < 0.8 && me.X[P.Pelvis * 3 + 1] > 1.5 && cold > 0.2 && coals < 600;
                    if (byCoals) coals += dt;
                    bool warming = byCoals || run.Facts.Area == "untouched" && cold > 0.3 && warmed < 600 && plan[1] < 87.4;
                    if (warming && !byCoals) { if (warmed == 0) chillIn = cold; warmed += dt; }
                    walker.Step(w, dt, me, points, run.Ended == null && !warming);
                });
            TestContext.Out.WriteLine("way: " + name + " " + who + ": warmed " + coals.ToString("0") + " s in the room over the coals and " + warmed.ToString("0") + " s on the warm floor from chill " + chillIn.ToString("0.00"));
            TestContext.Out.WriteLine("way: " + name + " " + who + ": " + walker.Next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s, creeping " + walker.Creeping.ToString("0") + " s, " + me.State + ", most chill " + chill.ToString("0.00")
                + ", through " + string.Join(" > ", areas) + ", ended " + (run.Ended?.Id ?? "not") + (walker.Stuck != null ? ", STUCK " + walker.Stuck : "") + (me.State == "up" ? "" : "; " + Last(world)));
            Assert.That(walker.Stuck, Is.Null);
            Assert.That(me.State, Is.Not.EqualTo("out"));
            Assert.That(run.Ended?.Id, Is.EqualTo(who), "over the ice the story ends, as the one who went");
        }

        // A way's points walked until `until` says so or they are done; the walker's last word.
        private static Walker Walk(StoryRun run, StoryStage stage, List<Point> points, Func<bool> until, int seconds = 900)
        {
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var walker = new Walker();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Think think = stage.Thinker(run, null);
            for (int second = 0; second < seconds && walker.Next < points.Count && walker.Stuck == null && me.State != "out" && run.Ended == null && !until(); second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    if (clock.Elapsed.TotalSeconds > 300) Assert.Fail("over 300 s of real time at " + w.Time.ToString("0") + " s of the night, at " + Where(me));
                    think(w, dt);
                    walker.Step(w, dt, me, points, run.Ended == null && !until());
                });
            return walker;
        }

        [Test]
        public void TheCellarIsGoneIntoRestedInAndLeftAgain([Values("father", "daughter")] string who)
        {
            StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            List<Point> points = Legs(content, "slow", 0, ToTheDrain);
            points.AddRange(Legs(content, "houses", 0, 1));
            points.AddRange(Legs(content, "cellar", 0, 1));
            Fighter me = stage.World.Fighters[0];
            Walker walker = Walk(run, stage, points, () => false);
            TestContext.Out.WriteLine("cellar: " + who + " in: " + walker.Next + " of " + points.Count + " points in " + stage.World.Time.ToString("0") + " s, in " + run.Facts.Area + ", " + me.State + (walker.Stuck != null ? ", STUCK " + walker.Stuck : ""));
            Assert.That(walker.Stuck, Is.Null);
            Assert.That(run.Facts.Area, Is.EqualTo("hide1"));
            Assert.That(run.Context()?.Kind, Is.EqualTo(StoryMoveKind.Rest), "the cellar is a place to rest");
            run.Do(run.Context());
            Assert.That(run.Facts.Fire, Is.EqualTo("hide1"));
            // (the rest has made the world anew round him: out by the same way, from where he wakes)
            me = stage.World.Fighters[0];
            List<Point> back = Legs(content, "cellar", 1, 1);
            Walker out_ = Walk(run, stage, back, () => false);
            TestContext.Out.WriteLine("cellar: " + who + " out: " + out_.Next + " of " + back.Count + " points in " + stage.World.Time.ToString("0") + " s, in " + run.Facts.Area + ", " + me.State + " at " + Where(me) + (out_.Stuck != null ? ", STUCK " + out_.Stuck : ""));
            Assert.That(out_.Stuck, Is.Null, "no hiding place without a way back");
            Assert.That(out_.Next, Is.EqualTo(back.Count));
        }

        [Test]
        public void WhoLiesDownOnTheWarmFloorSleeps([Values("father", "daughter")] string who)
        {
            StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            List<Point> points = Legs(content, "slow", 0, ToTheDrain);
            points.AddRange(Legs(content, "houses"));
            Fighter me = stage.World.Fighters[0];
            double air = double.NaN;
            Walker walker = Walk(run, stage, points, () => run.Facts.Area == "untouched" && run.Context()?.Kind == StoryMoveKind.Act, 1500);
            air = stage.World.Climate?.Air ?? double.NaN;
            TestContext.Out.WriteLine("warm floor: " + who + ": in " + run.Facts.Area + " after " + stage.World.Time.ToString("0") + " s at " + Where(me) + ", air " + air.ToString("0") + ", offered " + (run.Context()?.ToString() ?? "nothing") + (walker.Stuck != null ? ", STUCK " + walker.Stuck : ""));
            Assert.That(run.Facts.Area, Is.EqualTo("untouched"));
            Assert.That(air, Is.GreaterThan(20), "the one warm floor of the quarter");
            Assert.That(run.Context()?.Id, Is.EqualTo("lie"));
            run.Do(run.Context());
            Assert.That(run.Ended?.Id, Is.EqualTo("slept"));
            Assert.That(run.Card(), Does.Contain("card.slept." + who).And.Contain("card.slept.2").And.Not.Contain("card.slept." + (who == "father" ? "daughter" : "father")));
            Assert.That(level.Settings.EndingsRight, Does.Not.Contain("slept"));
        }

        [Test]
        public void TheGraphHasNoDeadEndAndEveryEndingItsWay()
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            Assert.That(place.Check(level), Is.Empty);
            // (plain breadth first over the links, both ways)
            HashSet<string> Reach(string start)
            {
                var seen = new HashSet<string> { start };
                var todo = new Queue<string>(); todo.Enqueue(start);
                while (todo.Count > 0)
                {
                    string at = todo.Dequeue();
                    foreach (StoryLink link in level.LinksAt(at)) { string to = link.Other(at); if (to != null && seen.Add(to)) todo.Enqueue(to); }
                }
                return seen;
            }
            HashSet<string> all = Reach(level.Settings.Start);
            foreach (StoryArea area in level.Areas)
            {
                Assert.That(all, Does.Contain(area.Id), area.Id + " is reached from the start");
                Assert.That(Reach(area.Id), Does.Contain("far"), "from " + area.Id + " the far bank is reached: no dead end");
            }
            foreach (StoryEnding end in level.Ends)
            {
                foreach (string at in end.At) Assert.That(all, Does.Contain(at));
                foreach (string flag in end.Needs.Flags)
                    Assert.That(level.Settings.Players.Exists(p => p.Flag == flag) || level.Actions.Exists(a => a.Sets == flag && all.Contains(a.At)) || level.Triggers.Exists(t => t.Sets.Contains(flag)), Is.True, "the ending " + end.Id + " asks " + flag + ", and something sets it");
            }
            // every deed, look and resting place has its spot, in its own area
            foreach (StoryAction deed in level.Actions) Assert.That(place.Spots.Exists(s => s.Kind == "act" && s.Id == deed.Id && place.AreaAt(s.At[0], s.At[1], (s.Y ?? 0) + 0.1) == deed.At), Is.True, "the deed " + deed.Id + " has a spot in " + deed.At);
            foreach (StoryLook look in level.Looks) Assert.That(place.Spots.Exists(s => s.Kind == "look" && s.Id == look.Id && place.AreaAt(s.At[0], s.At[1], (s.Y ?? 0) + 0.1) == s.Area), Is.True, "the look " + look.Id + " has a spot, in the area it names");
            StoryWords words = StoryWords.Load(content, "lastnight");
            foreach (StoryLook look in level.Looks) foreach (string key in new[] { "look." + look.Id, "look." + look.Id + ".name" }) Assert.That(words.Has(key), Is.True, key);
            foreach (StoryEnding end in level.Ends) foreach (StoryCard line in end.Card) Assert.That(words.Has(line.Word), Is.True, line.Word);
        }

        // The stretch after the pavilion (the alley, the gap, the bank's rise: z 118 to 158 of the plan): no man stands or walks in it, no search comes into it, no sound of the place reaches it.
        [Test]
        public void AfterThePavilionThereIsNobodyAndNoSound()
        {
            DataFolder content = DataFolder.Content();
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            const double z0 = 118, z1 = 158, x0 = -20, x1 = 60;
            bool Inside(double[] plan) => plan[1] >= z0 && plan[1] <= z1 && plan[0] >= x0 && plan[0] <= x1;
            var faults = new List<string>();
            foreach (StoryMan man in place.Men)
            {
                if (man.LiesDead) continue;
                if (Inside(StorySpace.Plan(man.Post[0], man.Post[2]))) faults.Add(man.Id + " stands in it");
                if (man.Patrol != null) foreach (double[] p in man.Patrol) if (Inside(StorySpace.Plan(p[0], p[1]))) { faults.Add(man.Id + " walks through it"); break; }
            }
            foreach (StoryHouse house in place.Searched)
                foreach (StoryStop stop in house.Stops) if (Inside(StorySpace.Plan(stop.At[0], stop.At[1]))) { faults.Add("the house " + house.Id + " is searched in it"); break; }
            foreach (StorySearchers pair in place.Searches)
                foreach (DataNode course in pair.Courses)
                    for (int i = 0; i < course.Count; i++)
                        if (course[i].IsArray && Inside(new[] { course[i][0].Number(), course[i][1].Number() })) { faults.Add("the pair " + pair.Id + " walks through it"); i = course.Count; }
            foreach (StoryAir air in place.Air)
            {
                double[] at = StorySpace.Plan(air.At[0], air.At[1]);
                double dz = at[1] < z0 ? z0 - at[1] : at[1] > z1 ? at[1] - z1 : 0, dx = at[0] < x0 ? x0 - at[0] : at[0] > x1 ? at[0] - x1 : 0;
                if (Math.Sqrt(dx * dx + dz * dz) < air.Reach - 0.05) faults.Add("the " + air.Kind + " at " + at[0].ToString("0") + "," + at[1].ToString("0") + " is heard in it");
            }
            foreach (StoryLight light in place.Lights)
            {
                double[] at = StorySpace.Plan(light.At[0], light.At[1]);
                if (at[1] > z0 - light.Reach && at[1] < z1 + light.Reach && at[0] > x0 && at[0] < x1 && light.Show == "watchfire") faults.Add("a watch fire's light at " + at[0].ToString("0") + "," + at[1].ToString("0") + " falls into it");
            }
            Assert.That(faults, Is.Empty, string.Join("; ", faults));
        }

        // A careful man among the whole watch: before each point he asks, by the watch's own rule, whether anybody would make him out there, and waits until nobody would. He is never seen, nobody
        // waits where he cannot be passed, and never are more than twelve men within forty metres of him.
        [Test, Category("long")]
        public void ACarefulManComesThroughAmongTheWatch([Values("wall", "houses", "lanes", "roof")] string name, [Values(1u)] uint seed)
        {
            const string who = "father";
            StoryRun run = Night(who, seed, false, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            List<Point> points = Legs(content, "slow", 0, ToTheDrain);
            points.AddRange(Legs(content, name));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var walker = new Walker();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            int most = 0;
            double mostAt = 0, waited = 0, waitedMost = 0, facing = me.Yaw, crept = 0;
            string mostWhere = null, held = null, blocked = null;
            var waits = new List<string>();
            // (he gets up when the black has lifted, as in the play's own test of the drain)
            const double from = 13;
            for (int second = 0; second < 2400 && walker.Next < points.Count && walker.Stuck == null && blocked == null && me.State != "out" && run.Ended == null; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    if (clock.Elapsed.TotalSeconds > 900) Assert.Fail("over 900 s of real time at " + w.Time.ToString("0") + " s of the night, at " + Where(me));
                    think(w, dt);
                    int near = 0;
                    for (int i = 1; i < w.Fighters.Count; i++)
                        if (!stage.Place.Men[i - 1].LiesDead && w.Fighters[i].State != "out" && StoryMinds.Flat(w.Fighters[i], new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }) <= 40) near++;
                    if (near > most) { most = near; mostAt = w.Time; mostWhere = Where(me); }
                    if (walker.Next >= points.Count || run.Ended != null) return;
                    Point to = points[walker.Next];
                    string sees = w.Time < from ? "the black has not lifted" : stage.Minds.WouldSee(w, level, run.Facts, to.At[0], to.At[1], to.Floor);
                    if (sees != null)
                    {
                        if (held == null) held = sees;
                        waited += dt;
                        if (waited > 240) blocked = "before point " + walker.Next + " (" + to.Plan + ") for 240 s: " + sees;
                        me.Move = 0;
                        me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                        walker.Nearer = w.Time;
                        return;
                    }
                    if (waited > 3) waits.Add(w.Time.ToString("0") + " s: waited " + waited.ToString("0") + " s before " + to.Plan + " (" + held + ")");
                    waitedMost = Math.Max(waitedMost, waited); waited = 0; held = null;
                    // (a man on his feet is made out in the dark at ten metres, one who creeps at two: with anybody of the watch within eleven of him or of his next point, he creeps)
                    bool close = false;
                    for (int i = 1; i < w.Fighters.Count && !close; i++)
                        if (!stage.Place.Men[i - 1].LiesDead && w.Fighters[i].State != "out")
                            close = StoryMinds.Flat(w.Fighters[i], new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }) < 11 || StoryMinds.Flat(w.Fighters[i], to.At) < 11;
                    if (close) crept += dt;
                    walker.Step(w, dt, me, points, true, close && !Walker.Tread(points, walker.Next));
                    facing = me.Yaw;
                });
            bool seen = stage.Minds.Log.Exists(l => l.Contains(">alert"));
            TestContext.Out.WriteLine("careful: " + name + " " + seed + ": " + walker.Next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s, " + me.State + ", ended " + (run.Ended?.Id ?? "not") + (seen ? ", SEEN" : ", unseen")
                + ", most men within 40 m: " + most + " (at " + mostAt.ToString("0") + " s, " + mostWhere + "), longest wait " + waitedMost.ToString("0") + " s, crept for the watch " + crept.ToString("0") + " s, chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00") + (walker.Stuck != null ? ", STUCK " + walker.Stuck : "") + (blocked != null ? ", BLOCKED " + blocked : "")
                + "\n  " + string.Join("\n  ", waits) + "\n  " + string.Join("\n  ", stage.Minds.Log.Where(l => l.Contains("alert") || l.Contains("prints")).Take(12)) + (me.State == "up" ? "" : "\n  " + Last(world)));
            Assert.That(most, Is.LessThanOrEqualTo(12), "never more than twelve men within forty metres");
            Assert.That(blocked, Is.Null, "nobody waits where he cannot be passed");
            Assert.That(walker.Stuck, Is.Null);
            Assert.That(seen, Is.False);
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(run.Ended?.Id, Is.EqualTo(who));
        }
    }
}
