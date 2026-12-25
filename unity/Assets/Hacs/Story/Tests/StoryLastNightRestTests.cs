// The Last Night from the sixth minute to the end (Tools~/story/lastnight_rest.py): its three ways walked by the body itself from the bed, through the drain, over the bank and the ice to the
// far bank, where the story ends; the cellar gone into and left again; the one other ending; no dead end in the graph; the stretch after the pavilion with nobody and no sound in it; and the
// ways walked carefully among the whole watch, counting how many men are near.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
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
            Think think = stage.Thinker(run, null);
            for (int second = 0; second < seconds && walker.Next < points.Count && walker.Stuck == null && me.State != "out" && run.Ended == null && !until(); second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    walker.Step(w, dt, me, points, run.Ended == null && !until());
                });
            return walker;
        }

        // Every pair's course for ten minutes with nobody about: none of them is held up on it.
        [Test]
        public void NoSearcherIsHeldUpOnHisRound([Values(1u, 2u, 3u)] uint seed)
        {
            StoryRun run = Night("father", seed, false, out StoryStage stage, out StoryLevel _);
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            Fighter me = stage.World.Fighters[0];
            double facing = me.Yaw;
            var where = new Dictionary<string, List<string>>();
            double next = 0;
            Hacs.Sim.Engine.Sim.Advance(stage.World, 600, (w, dt) =>
            {
                me.Move = 0;
                me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                think(w, dt);
                if (w.Time < next) return;
                next = w.Time + 5;
                for (int i = 0; i < stage.Place.Men.Count; i++)
                {
                    string id = stage.Place.Men[i].Id;
                    if (!stage.Minds.Searches.Exists(s => s.Pair.Men.Contains(id))) continue;
                    if (!where.TryGetValue(id, out List<string> list)) where[id] = list = new List<string>();
                    list.Add(w.Time.ToString("0") + ":" + Where(w.Fighters[i + 1]).Replace(" hips ", "/"));
                }
            });
            var held = new List<string>();
            foreach (StorySearch search in stage.Minds.Searches)
                for (int k = 0; k < search.Log.Count; k++)
                    if (search.Log[k].Contains("stuck")) held.Add(search.Pair.Id + ": " + search.Log[k] + "\n     after " + (k > 0 ? search.Log[k - 1] : "nothing") + "\n     " + string.Join("\n     ", search.Pair.Men.Select(m => m + " " + string.Join(" ", where[m].Where(p => { double at = double.Parse(p.Split(':')[0]); double to = double.Parse(search.Log[k].Trim().Split(' ')[0]); return at > to - 45 && at < to + 6; })))));
            TestContext.Out.WriteLine("held: " + seed + ": " + held.Count + "\n  " + string.Join("\n  ", held));
            Assert.That(held, Is.Empty);
        }

        // From the bed through the gap in the burnt partition to the coals, and back. The beam that has come down in it hangs 1.2 m over the floor: creeping he goes under it both ways; on his feet he
        // bends as low as he can, and it stops him, unhurt.
        [Test]
        public void TheWayToTheCoalsIsOpen([Values("father", "daughter")] string who, [Values(false, true)] bool creeping)
        {
            StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel _);
            Fighter me = stage.World.Fighters[0];
            Point At(double x, double z) => new Point { At = StorySpace.Ground(x, z), Low = creeping, Floor = 0.85, Plan = x + "," + z };
            var points = new List<Point> { At(21.9, 28.0), At(22.7, 28.3), At(24.0, 28.4) };
            Walker into = Walk(run, stage, points, () => false, 120);
            double inAt = stage.World.Time, stoops = me.Stoops, air = stage.World.Climate.Air;
            string there = Where(me) + (me.Crawling == true ? " creeping" : " on his feet");
            // (he turns round there and goes back)
            Walker back = into.Stuck != null ? into : Walk(run, stage, new List<Point> { At(22.7, 28.3), At(21.9, 28.0) }, () => false, 120);
            TestContext.Out.WriteLine("coals: " + who + (creeping ? " creeping" : " upright") + ": in after " + inAt.ToString("0") + " s, " + there + ", stooping " + stoops.ToString("0.00") + ", air " + air.ToString("0") + "; back after " + stage.World.Time.ToString("0") + " s, " + Where(me) + " " + me.State
                + (into.Stuck != null ? ", STUCK going in " + into.Stuck : back.Stuck != null ? ", STUCK coming out " + back.Stuck : "") + "; " + Last(stage.World));
            double stooped = 0;
            if (!creeping)
            {
                // (he goes on pushing: after two seconds the key is shown him, StoryView.TooLow)
                Think think = stage.Thinker(run, null);
                Hacs.Sim.Engine.Sim.Advance(stage.World, 4, (w, dt) => { think(w, dt); me.Move = 1; me.Walking = true; me.GoTo = new[] { points[2].At[0], 0, points[2].At[1] }; stooped = Math.Max(stooped, stage.Minds.Stooped); });
            }
            if (!creeping) { Assert.That(into.Stuck, Is.Not.Null, "the beam is too low for a man on his feet"); Assert.That(stoops, Is.GreaterThan(0.5)); Assert.That(stooped, Is.GreaterThan(2), "and the key is shown him"); Assert.That(me.State, Is.EqualTo("up")); return; }
            Assert.That(into.Stuck, Is.Null, "in");
            Assert.That(into.Next, Is.EqualTo(3), "in, in time");
            Assert.That(air, Is.GreaterThan(7), "it is warmer there");
            Assert.That(back.Stuck, Is.Null, "and out");
            Assert.That(back.Next, Is.EqualTo(2), "and out, in time");
            Assert.That(me.State, Is.EqualTo("up"));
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

        // A man who looks and listens, among the whole watch. He knows nothing of the rounds: only what he can see and hear, by the watch's own measures turned round (a light is seen as
        // far as its ray is free, a man without one at ten metres, steps are heard at eight). When a man or a torch comes his way within 25 m he goes back along his way to the nearest
        // dark place out of that man's sight, lies still until it has passed and is out of hearing, and goes on. Before each point he asks whether anybody would make him out there, and
        // near a man he creeps. He is never seen; where he waits, and how long, is the night's rhythm (printed, one line a way); and between two waits there is at least one stretch of
        // 40 s with nobody in sight or hearing. Never more than 18 men within 40 m (the frame's bound).
        [Test, Category("long")]
        public void AManWhoLooksAndListensComesThrough([Values("wall", "houses", "lanes", "roof")] string name, [Values(1u)] uint seed, [Values(true, false)] bool ears)
        {
            // (ears: he hears steps and plates as the player's screen does (StoryMinds.Steps: the same loudness, way, walls and edge), how loud and no more: not who, nor where. While what he hears grows
            // louder, or is close, he lies still where he is; when it has fallen off for five seconds he goes on. Without: a player with the sound low; told, and no verdict.)
            const string who = "father";
            StoryRun run = Night(who, seed, false, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            List<Point> points = Legs(content, "slow", 0, ToTheDrain);
            points.AddRange(Legs(content, name));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var walker = new Walker();
            Walker back = null, returner = null;
            List<Point> backWay = null, returning = null;
            Point cameFrom = null;
            // (the place's hiding places, as the ground's file has them: where a man lies in each)
            var hides = new List<Point>();
            foreach (DataNode h in content.Parse("stories/lastnight/place-ground.json")["hides"].Items)
                hides.Add(new Point { At = StorySpace.Ground(h["at"][0].Number(), h["at"][1].Number()), Floor = h["y"][0].Number(), Low = true, Plan = h["id"].Text() + " (" + h["kind"].Text() + ")" });
            int refuge = -1;
            var last = new List<string>();
            double lastAt = -9;
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            int most = 0;
            double mostAt = 0, waited = 0, facing = me.Yaw, crept = 0, hidAt = -1, clearFor = 0, quietFrom = 0, pastAt = -1, lastSeenAnybody = 0;
            string mostWhere = null, held = null, blocked = null, hidFrom = null, hidWhere = null;
            var rhythm = new List<string>();
            var quiet = new List<string>();
            double[][] past = null;
            double[] toward = null, heardAt = null;
            const double from = 13;
            (double At, double Loud, bool Stops) ear = (0, 0, false);
            double still = -1, calm = 0, loudest = 0;
            var listened = new List<string>();
            double X(Fighter f) => f.X[P.Pelvis * 3];
            double Z(Fighter f) => f.X[P.Pelvis * 3 + 2];
            for (int second = 0; second < 3000 && walker.Next < points.Count && walker.Stuck == null && blocked == null && me.State != "out" && run.Ended == null; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    int n = w.Fighters.Count;
                    // (the last of the night, every two seconds: himself and whoever is within 25 m, for whoever asks how he was seen)
                    if (w.Time - lastAt >= 2 && !stage.Minds.Log.Exists(l => l.Contains(">alert")))
                    {
                        lastAt = w.Time;
                        string Of(int i)
                        {
                            Fighter f = w.Fighters[i];
                            double px = X(f), pz = Z(f), looks = Math.Atan2(-(Z(me) - pz), X(me) - px) - f.Yaw;
                            return stage.Place.Men[i - 1].Id + " " + string.Join(",", StorySpace.Plan(px, pz).Select(v => v.ToString("0"))) + " " + StoryMinds.Flat(f, new[] { X(me), Z(me) }).ToString("0") + "m " + (Math.Abs(Math.Atan2(Math.Sin(looks), Math.Cos(looks))) * 180 / Math.PI).ToString("0") + "deg"
                                + (Terrain.RayBlocked(w.Arena.Terrain, new[] { px, pz }, new[] { X(me), Z(me) }, 1.5, me.X[P.Pelvis * 3 + 1] + 0.3) ? "" : " OPEN");
                        }
                        last.Add(w.Time.ToString("0") + " s at " + Where(me) + (me.Crawling == true ? " low" : "") + (hidAt >= 0 ? " HID" : "") + " to " + walker.Next + " lit " + stage.Minds.LitOn(w, level, me).ToString("0.00") + ": "
                            + string.Join("; ", Enumerable.Range(1, n - 1).Where(i => !stage.Place.Men[i - 1].LiesDead && StoryMinds.Flat(w.Fighters[i], new[] { X(me), Z(me) }) < 25).Select(Of)));
                        if (last.Count > 30) last.RemoveAt(0);
                    }
                    if (past == null) { past = new double[n][]; toward = new double[n]; heardAt = new double[n]; for (int i = 0; i < n; i++) heardAt[i] = -100; }
                    List<StorySound> sounds = stage.Minds.Heard(w, 1.5);
                    if (w.Time - pastAt >= 1)
                    {
                        for (int i = 1; i < n; i++)
                        {
                            double[] was = past[i] ?? new[] { X(w.Fighters[i]), Z(w.Fighters[i]) };
                            double dx = X(me) - was[0], dz = Z(me) - was[1], far0 = Math.Sqrt(dx * dx + dz * dz);
                            // (how fast he comes toward where the man is now, m/s, by his own steps)
                            toward[i] = far0 < 0.01 ? 0 : ((X(w.Fighters[i]) - was[0]) * dx + (Z(w.Fighters[i]) - was[1]) * dz) / far0 / Math.Max(0.5, w.Time - pastAt);
                            past[i] = new[] { X(w.Fighters[i]), Z(w.Fighters[i]) };
                        }
                        pastAt = w.Time;
                    }
                    int near = 0, comer = -1;
                    bool anybody = false, stirring = false;
                    double comerFar = double.MaxValue;
                    for (int i = 1; i < n; i++)
                    {
                        StoryMan man = stage.Place.Men[i - 1];
                        Fighter f = w.Fighters[i];
                        if (man.LiesDead || f.State == "out") continue;
                        double far = StoryMinds.Flat(f, new[] { X(me), Z(me) });
                        if (far <= 40) near++;
                        if (far > 35) continue;
                        bool light = Flame.LitTorch(f) != null || man.Lantern != null;
                        bool free = !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, new[] { X(me), Z(me) }, 1.5, me.X[P.Pelvis * 3 + 1] + 0.3);
                        bool moves = Math.Abs(toward[i]) > 0.2 || (past[i] != null && Math.Sqrt(Math.Pow(X(f) - past[i][0], 2) + Math.Pow(Z(f) - past[i][1], 2)) > 0.2);
                        // (a light he does not see himself he sees on what it lights: the ground three and six metres round its bearer, where that is open both to the light and to him)
                        bool glow = false;
                        if (light && !free)
                            for (int k = 0; k < 16 && !glow; k++)
                            {
                                double r = k < 8 ? 3 : 6, turn = k * Math.PI / 4;
                                double[] lit = { X(f) + Math.Cos(turn) * r, Z(f) + Math.Sin(turn) * r };
                                glow = !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, lit, 1.5, 0.3) && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, lit, me.X[P.Pelvis * 3 + 1] + 0.3, 0.3);
                            }
                        if (sounds.Exists(o => o.Fighter == i)) heardAt[i] = w.Time;
                        bool seen = free && (light || far <= 10) || glow, heard = w.Time - heardAt[i] < 3;
                        if (!seen && !heard) continue;
                        // (a man on the wall's walk overhead does not come his way; and from the one who follows his prints no lying still helps: from him he goes on)
                        bool level0 = Math.Abs(f.X[P.Pelvis * 3 + 1] - me.X[P.Pelvis * 3 + 1]) < 2.5 || points[Math.Min(points.Count - 1, walker.Next)].Floor > 2;
                        anybody = true;
                        if (moves && far <= 15) stirring = true;
                        if (toward[i] > 0.4 && far < comerFar && level0 && man.Tracks == null) { comer = i; comerFar = far; }
                    }
                    if (near > most) { most = near; mostAt = w.Time; mostWhere = Where(me); }
                    if (anybody) { if (w.Time - lastSeenAnybody >= 40 && lastSeenAnybody > from) quiet.Add(lastSeenAnybody.ToString("0") + "-" + w.Time.ToString("0")); lastSeenAnybody = w.Time; }
                    if (walker.Next >= points.Count || run.Ended != null) return;
                    if (w.Time < from) { me.Move = 0; walker.Nearer = w.Time; return; }

                    // he lies hidden, or is on his way back to where he will
                    if (hidAt >= 0)
                    {
                        bool there = back == null || back.Next >= backWay.Count || back.Stuck != null;
                        if (!there) { back.Step(w, dt, me, backWay, true); }
                        else
                        {
                            if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                            me.Move = 0; me.GoTo = null;
                        }
                        clearFor = comer < 0 && !stirring ? clearFor + dt : 0;
                        if (clearFor >= 5)
                        {
                            rhythm.Add(hidAt.ToString("0") + " s: " + (w.Time - hidAt).ToString("0") + " s at " + hidWhere + " for " + hidFrom);
                            if (refuge >= 0) walker.Next = Math.Min(walker.Next, refuge + 1);
                            if (refuge == -2 && cameFrom != null) { returning = new List<Point> { cameFrom }; returner = new Walker(); }
                            walker.Left = double.NaN; walker.Nearer = w.Time;
                            hidAt = -1; back = null; backWay = null; refuge = -1; clearFor = 0;
                        }
                        else if (w.Time - hidAt > 300) blocked = "hidden at " + Where(me) + " from " + hidFrom + " for 300 s, and it does not pass";
                        return;
                    }
                    if (comer >= 0)
                    {
                        Fighter f = w.Fighters[comer];
                        refuge = -1;
                        for (int i = walker.Next - 1; i >= Math.Max(0, walker.Next - 40); i--)
                        {
                            Point at = points[i];
                            if (StoryMinds.Flat(f, at.At) < 5) continue;
                            if (stage.Minds.LitAt(w, level, at.At[0], at.At[1], at.Floor + 0.5) > 0.3) continue;
                            if (!Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, at.At, 1.5, at.Floor + 0.5)) continue;
                            refuge = i; break;
                        }
                        hidAt = w.Time; hidFrom = stage.Place.Men[comer - 1].Id + " at " + comerFar.ToString("0") + " m"; clearFor = 0;
                        // (a cellar, the underside of a hall, a dark corner of a yard within 12 m that he can walk straight to on his own level, out of that man's sight: nearer than the way back)
                        double best = refuge >= 0 ? StoryMinds.Flat(me, points[refuge].At) : double.MaxValue;
                        Point off = null;
                        foreach (Point hide in hides)
                        {
                            double far = StoryMinds.Flat(me, hide.At);
                            if (far > 12 || far >= best || Math.Abs(hide.Floor - (me.X[P.Pelvis * 3 + 1] - 0.85)) > 0.5 || StoryMinds.Flat(f, hide.At) < 5) continue;
                            if (stage.Minds.LitAt(w, level, hide.At[0], hide.At[1], hide.Floor + 0.5) > 0.3) continue;
                            if (Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, hide.At, 0.4, hide.Floor + 0.4)) continue;
                            if (!Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, hide.At, 1.5, hide.Floor + 0.5)) continue;
                            best = far; off = hide;
                        }
                        if (off != null)
                        {
                            // (there, and afterwards back to where he left his way)
                            backWay = new List<Point> { off };
                            back = new Walker();
                            cameFrom = new Point { At = new[] { X(me), Z(me) }, Floor = off.Floor, Plan = "where he left his way" };
                            refuge = -2;
                            hidWhere = off.Plan;
                        }
                        else if (refuge >= 0)
                        {
                            backWay = new List<Point>();
                            for (int i = walker.Next - 1; i >= refuge; i--) backWay.Add(points[i]);
                            back = new Walker();
                            hidWhere = points[refuge].Plan;
                        }
                        else { back = null; backWay = null; hidWhere = Where(me) + " (no dark place behind him: where he is)"; }
                        return;
                    }
                    if (ears)
                    {
                        // (near: as loud as a man in plates some six or seven metres off; louder: by a decibel in two seconds)
                        double loud = 0;
                        foreach (StoryStep step in stage.Minds.Steps(w)) loud = Math.Max(loud, 25 - 20 * Math.Log10(Math.Max(1e-3, 1 - step.Near)));
                        if (w.Time - ear.At >= 2) ear = (w.Time, loud, loud > 26 && loud > ear.Loud + 1 || loud > 34);
                        if (ear.Stops) { still = still < 0 ? w.Time : still; calm = 0; loudest = Math.Max(loudest, loud); }
                        else if (still >= 0) calm += dt;
                        if (still >= 0 && (calm >= 5 || w.Time - still > 120))
                        {
                            listened.Add(still.ToString("0") + " s: " + (w.Time - still).ToString("0") + " s, to " + loudest.ToString("0") + " dB, at " + Where(me));
                            still = -1; calm = 0; loudest = 0; ear = (w.Time, loud, false); walker.Left = double.NaN; walker.Nearer = w.Time;
                        }
                        if (still >= 0)
                        {
                            if (me.Crawling != true && me.State == "up" && points[walker.Next].Floor < 2) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                            me.Move = 0; me.GoTo = null; walker.Nearer = w.Time;
                            return;
                        }
                    }
                    if (returner != null && comer < 0)
                    {
                        if (returner.Next < returning.Count && returner.Stuck == null) { returner.Step(w, dt, me, returning, true); walker.Nearer = w.Time; return; }
                        returner = null; returning = null; cameFrom = null; walker.Left = double.NaN; walker.Nearer = w.Time;
                    }
                    Point to = points[walker.Next];
                    string sees = stage.Minds.WouldSee(w, level, run.Facts, to.At[0], to.At[1], to.Floor);
                    if (sees != null)
                    {
                        if (held == null) { held = sees; }
                        waited += dt;
                        if (waited > 240) blocked = "before point " + walker.Next + " (" + to.Plan + ") for 240 s: " + sees;
                        me.Move = 0;
                        me.GoTo = new[] { X(me) + Math.Cos(facing) * 3, 0, Z(me) - Math.Sin(facing) * 3 };
                        walker.Nearer = w.Time;
                        return;
                    }
                    if (waited > 3) rhythm.Add((w.Time - waited).ToString("0") + " s: " + waited.ToString("0") + " s standing before " + to.Plan + " (" + held + ")");
                    waited = 0; held = null;
                    bool close = false;
                    for (int i = 1; i < n && !close; i++)
                        if (!stage.Place.Men[i - 1].LiesDead && w.Fighters[i].State != "out")
                            close = StoryMinds.Flat(w.Fighters[i], new[] { X(me), Z(me) }) < 11 || StoryMinds.Flat(w.Fighters[i], to.At) < 11;
                    if (close) crept += dt;
                    walker.Step(w, dt, me, points, true, close && !Walker.Tread(points, walker.Next));
                    facing = me.Yaw;
                });
            if (world.Time - lastSeenAnybody >= 40) quiet.Add(lastSeenAnybody.ToString("0") + "-" + world.Time.ToString("0"));
            bool seenByThem = stage.Minds.Log.Exists(l => l.Contains(">alert"));
            TestContext.Out.WriteLine("listening: " + name + " " + seed + (ears ? "" : " DEAF TO STEPS") + ": " + walker.Next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s, " + me.State + ", ended " + (run.Ended?.Id ?? "not") + (seenByThem ? ", SEEN" : ", unseen")
                + ", most men within 40 m: " + most + " (at " + mostAt.ToString("0") + " s, " + mostWhere + "), crept for the watch " + crept.ToString("0") + " s, chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00")
                + (walker.Stuck != null ? ", STUCK " + walker.Stuck : "") + (blocked != null ? ", BLOCKED " + blocked : "") + (hidAt >= 0 ? ", was hidden from " + hidFrom + " since " + hidAt.ToString("0") + " s" : ""));
            TestContext.Out.WriteLine("rhythm: " + name + ": " + (rhythm.Count == 0 ? "no wait" : string.Join(" | ", rhythm)));
            TestContext.Out.WriteLine("breath: " + name + ": nobody in sight or hearing for 40 s and more: " + (quiet.Count == 0 ? "never" : string.Join(", ", quiet)) + " (s of the night)");
            if (seenByThem || walker.Stuck != null || blocked != null) TestContext.Out.WriteLine("last: " + name + "\n   " + string.Join("\n   ", last));
            TestContext.Out.WriteLine("  " + string.Join("\n  ", stage.Minds.Log.Where(l => l.Contains("alert") || l.Contains("prints")).Take(12)) + (me.State == "up" ? "" : "\n  " + Last(world)));
            if (ears) TestContext.Out.WriteLine("ears: " + name + ": " + (listened.Count == 0 ? "never lay still for a step" : "\n   " + string.Join("\n   ", listened)));
            else return;
            Assert.That(most, Is.LessThanOrEqualTo(18), "never more than eighteen men within forty metres");
            Assert.That(blocked, Is.Null, "nobody waits where he cannot be passed");
            Assert.That(walker.Stuck, Is.Null);
            Assert.That(seenByThem, Is.False);
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(run.Ended?.Id, Is.EqualTo(who));
            Assert.That(quiet, Is.Not.Empty, "he can breathe: a stretch of 40 s with nobody in sight or hearing");
        }
    }
}
