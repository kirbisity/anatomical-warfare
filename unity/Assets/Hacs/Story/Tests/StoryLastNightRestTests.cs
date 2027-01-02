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
        // The counts of how often a careful man comes through take many minutes a case: whole only when asked for (the environment's HACS_COUNT = 1); in the suite one or two nights of each, to see that they are walked at all.
        private static bool Counting => Environment.GetEnvironmentVariable("HACS_COUNT") == "1";
        /// <summary>Who of the two is counted (HACS_ME = daughter; the father where nothing is said).</summary>
        private static string Counted => Environment.GetEnvironmentVariable("HACS_ME") ?? "father";

        private sealed class Point { public double[] At; public bool Low, Close; public string Plan; public double Floor; }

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
                while (Next < points.Count && far < (Tread(points, Next) || points[Next].Close ? 0.18 : points[Next].Low ? 0.35 : 0.5)) { Next++; Left = double.NaN; if (Next < points.Count) far = StoryMinds.Flat(me, points[Next].At); }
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

        // Every man of the watch for ten minutes with nobody about: none of them walks against anything on his round.
        [Test]
        public void NobodyIsHeldUpOnHisRound([Values(1u, 2u, 3u)] uint seed)
        {
            StoryRun run = Night("father", seed, false, out StoryStage stage, out StoryLevel _);
            List<string> held = HeldUp.Of(run, stage, 600);
            string times = string.Join("\n  ", stage.Minds.Searches.Select(s => "TIMES " + s.Pair.Id + ": " + string.Join(", ", s.Log.Where(l => l.Contains(" talk ")).Select(l => { string[] q = l.Trim().Split(' '); return q[0] + " " + q[q.Length - 1]; }))));
            TestContext.Out.WriteLine(times);
            var skipped = stage.Minds.Searches.SelectMany(s => s.Log.Where(l => l.Contains("stuck")).Select(l => s.Pair.Id + ": " + l)).ToList();
            TestContext.Out.WriteLine("held: night " + seed + ": " + held.Count + " times, " + skipped.Count + " stops given up; reached " + string.Join(" ", stage.Minds.Searches.Select(s => s.Pair.Id + " " + s.At + "/" + s.Stops.Count))
                + "\n  " + string.Join("\n  ", held.Concat(skipped)));
            skipped.RemoveAll(s => stage.Minds.Log.Exists(l => l.Contains(">alert")) && s.StartsWith("a:"));     // (the pair that has found the player in his bed, as it does after the first five minutes)
            Assert.That(skipped, Is.Empty, "no stop is given up");
            Assert.That(held, Is.Empty);
            // (and they have their eyes: the pair that comes back into the house with its torch after the first five minutes finds him who still lies there)
            string found = stage.Minds.Log.FirstOrDefault(l => l.Contains(">alert"));
            TestContext.Out.WriteLine("found: night " + seed + ": " + (found ?? "nobody finds him in ten minutes"));
            Assert.That(found, Is.Not.Null);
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
        // The stretches of the night, from one place to rest to the next (whoever dies wakes at the last): where each begins (null: his bed) and the legs of the proven ways that make it.
        private static (string Fire, List<Point> Points) Stretch(DataFolder content, string name)
        {
            List<Point> Join(params List<Point>[] parts) => parts.SelectMany(p => p).ToList();
            var gate = new List<Point> { new Point { At = StorySpace.Ground(39, 41.7), Plan = "39,41.7" } };
            switch (name)
            {
                case "bed to cellar": return (null, Join(Legs(content, "slow", 0, ToTheDrain), Legs(content, "houses", 0, 1), Legs(content, "cellar", 0, 1)));
                case "cellar to pavilion, houses": return ("hide1", Join(Legs(content, "cellar", 1, 1), Legs(content, "houses", 3, 21)));
                case "cellar to pavilion, lanes": return ("hide1", Join(Legs(content, "cellar", 1, 1), gate, Legs(content, "lanes", 1, 6), Legs(content, "houses", 21, 3)));
                case "cellar to pavilion, roof": return ("hide1", Join(Legs(content, "cellar", 1, 1), gate, Legs(content, "roof", 1, 12), Legs(content, "houses", 21, 3)));
                case "pavilion to far bank": return ("hide2", Legs(content, "houses", 22, 99));
                default: return (null, Join(Legs(content, "slow", 0, ToTheDrain), Legs(content, "wall")));
            }
        }

        // How often a careful man comes through, by three nights (each its own courses of the pairs) and five times of setting out: as the black lifts, a little later, as the pair comes back, and two when it has gone. He is right about four times in five; always is dull, less than half unfair.
        // ears: he hears steps and plates as the player's screen does (StoryMinds.Steps: the same loudness, way, walls and edge), how loud and no more: not who, nor where. Without: a player with the sound low.
        [Test]
        public void ACarefulManComesThroughAStretchAboutFourTimesInFive([Values("bed to cellar", "cellar to pavilion, houses", "cellar to pavilion, lanes", "cellar to pavilion, roof", "pavilion to far bank", "bed to far bank by the wall")] string name, [Values(true, false)] bool ears, [Values(true, false)] bool waits)
        {
            if (ears && !waits) Assert.Ignore("the man who never waits does not listen either");
            string part = Environment.GetEnvironmentVariable("HACS_PART"), only = Environment.GetEnvironmentVariable("HACS_WHO");
            if (only != null && only != (!waits ? "never" : ears ? "patient" : "deaf")) Assert.Ignore("another's run");
            int through = 0, of = 0, dull = 0, most = 0, second = 0, third = 0, hunts = 0, away = 0;
            var lines = new List<string>();
            // (47 s after the beginning, with the pair at the gate, nobody comes out of the house: that is the first five minutes' own test, not this one)
            foreach (uint seed in Counting ? new[] { 1u, 2u, 3u } : new[] { 1u })
                foreach (double from in Environment.GetEnvironmentVariable("HACS_FROM") is string own ? own.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : !Counting ? new[] { 30.0 } : name.StartsWith("bed") ? new[] { 13.0, 30, 110, 140 } : new[] { 5.0, 30, 60, 90 })
                {
                    // (a long stretch in two runs, by the times of setting out)
                    if (part == "1" && from > 30 || part == "2" && from <= 30) continue;
                    var one = Careful(name, seed, from, ears, waits: waits);
                    of++;
                    hunts += one.Seen; away += one.Away;
                    if (one.Through) through++;
                    // (and up to twice more, as the game has it: the next night after a death, its courses others, and he creeps the last twenty metres before the spot where he died)
                    else
                        for (int more = 1; more <= 2; more++)
                        {
                            var again = Careful(name, seed + (uint)more, from, ears, one.Died, waits: waits);
                            hunts += again.Seen; away += again.Away;
                            most = Math.Max(most, again.Most);
                            one.Tale += "\n     AGAIN: " + again.Tale;
                            one.Died = again.Died;
                            if (!again.Through) continue;
                            if (more == 1) second++; else third++;
                            break;
                        }
                    if (!one.Quiet) dull++;
                    most = Math.Max(most, one.Most);
                    lines.Add("night " + seed + " from " + from.ToString("0") + " s: " + one.Tale);
                }
            TestContext.Out.WriteLine("share: " + name + (part == null ? "" : " (part " + part + ")") + (!waits ? " NEVER WAITS" : ears ? "" : " DEAF TO STEPS") + ": " + through + " of " + of + " at the first try, " + (through + second) + " by the second, " + (through + second + third) + " by the third; seen " + hunts + " times and got away " + away + "; most men within 40 m " + most + "\n  " + string.Join("\n  ", lines));
            if (!ears || !Counting) return;
            Assert.That(most, Is.LessThanOrEqualTo(18), "never more than eighteen men within forty metres");
            Assert.That(through / (double)of, Is.GreaterThanOrEqualTo(0.5), "a careful man comes through more often than not");
        }

        // The first five minutes alone: from the bed to the lane beyond the town's wall, unseen.
        [Test]
        public void ACarefulManLeavesTheHouseUnseen([Values(true, false)] bool ears)
        {
            // Two men. The one who hears is the patient man who makes no mistake: the first house teaches the night, and he may nearly always get out; but there is no moment to begin at which care never
            // helps. The one who is deaf to steps stands for the player as he is: his count is told and has no bound; it says whether the house is dull.
            int through = 0, of = 0;
            var lines = new List<string>();
            var never = new List<double>();
            foreach (double from in Counting ? new[] { 5.0, 13, 30, 47, 60, 75, 95, 110, 140 } : new[] { 30.0, 110 })
            {
                int here = 0;
                foreach (uint seed in Counting ? new[] { 1u, 2u, 3u, 4u, 5u, 6u, 7u } : new[] { 1u, 5u })
                {
                    var one = Careful("bed to far bank by the wall", seed, from, ears, null, 41);
                    of++;
                    if (one.Through) { through++; here++; }
                    lines.Add("night " + seed + " from " + from.ToString("0") + " s: " + one.Tale);
                }
                TestContext.Out.WriteLine("share: from " + from + " s" + (ears ? "" : " DEAF") + ": " + here + " of " + (Counting ? 7 : 2));
                if (here == 0) never.Add(from);
            }
            TestContext.Out.WriteLine("share: THE HOUSE, " + (ears ? "THE PATIENT MAN" : "DEAF TO STEPS") + ": " + through + " of " + of + "\n  " + string.Join("\n  ", lines));
            if (ears) Assert.That(never, Is.Empty, "no moment to begin at which care never helps");
        }

        // The man of the burnt-down fire on his errand behind the yard: for a man who lies in either dark corner of the lane, when he first hears of him, how long that is before he comes by, and whether he is
        // come upon; and whoever lies in one of the other dark places when he goes by is not found by him.
        [Test]
        public void WhoComesOnAnErrandIsHeardLongBeforeHeComes([Values(1u, 2u, 3u, 4u, 5u, 6u, 7u)] uint seed)
        {
            // (plan, floor; the two corners, then where a man can go from them: over the rubble into the yard's corner, into the drain, the lane's blind end; and his bed)
            var places = new (string Name, double X, double Z, double Floor)[] { ("corner", 18.9, 32.8, 0.0), ("drain mouth", 24.0, 34.6, 0.0), ("yard", 16.9, 30.6, 0.0), ("in the drain", 24.0, 38.6, 0.02), ("blind end", 14.6, 35.2, 0.0), ("bed", 20.75, 28.7, 0.85) };
            foreach (var place in places)
            {
                StoryRun run = Night("father", seed, false, out StoryStage stage, out StoryLevel _);
                // (he alone: nobody else finds the man or wakes him)
                foreach (StoryMind other in stage.Minds.Minds) if (other.Id != "tracker") { stage.World.Fighters[other.Fighter].Dormant = true; }
                World world = stage.World;
                Fighter me = world.Fighters[0], he = stage.Man("tracker");
                if (place.Name != "bed")
                {
                    double[] at = StorySpace.Ground(place.X, place.Z);
                    Fighters.PlaceOnFloor(me, at[0], at[1], place.Floor, 0);
                    me.CrawlChosen = true;
                    IntentFns.StartCrawl(world, me, "goes down", keep: true);
                }
                if (seed == 1) Assert.That(stage.Minds.Searches.Find(s => s.Pair.Id == "errand").Stops.TrueForAll(s => StorySpace.Plan(s.At[0], s.At[1])[1] < 21), Is.True, "on the game's first night (StoryHost: seed 1, no death) he turns back half way");
                double word = double.NaN, steps = double.NaN, close = double.NaN, nearest = 99, nearestAt = 0;
                double facing = me.Yaw;
                Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
                Hacs.Sim.Engine.Sim.Advance(world, 320, (w, dt) =>
                {
                    think(w, dt);
                    me.Move = 0; me.GoTo = null;
                    double far = StoryMinds.Flat(he, new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] });
                    StorySearch search = stage.Minds.Searches.Find(s => s.Pair.Id == "errand");
                    if (!(search.At > 1)) return;
                    if (double.IsNaN(word) && stage.Minds.Heard(w, 1.5).Exists(s => s.Fighter == he.Id)) word = w.Time;
                    if (double.IsNaN(steps) && stage.Minds.Steps(w).Exists(s => s.Fighter == he.Id)) steps = w.Time;
                    if (far < 5 && double.IsNaN(close)) close = w.Time;
                    if (far < nearest) { nearest = far; nearestAt = w.Time; }
                });
                string log = string.Join(" | ", stage.Minds.Log.Where(l => l.Contains("tracker") && !l.StartsWith("4.") && !l.Contains("calmed down") && !l.Contains("back to the search")).Take(4));
                TestContext.Out.WriteLine("errand: night " + seed + ", he lies in " + place.Name + ": a word heard at " + word.ToString("0") + " s, steps at " + steps.ToString("0") + " s, within five metres at " + close.ToString("0") + " s, nearest " + nearest.ToString("0.0") + " m at "
                    + nearestAt.ToString("0") + " s; " + (log == "" ? "never knows of him" : log) + "; the man ends at " + Where(he));
                if (!double.IsNaN(close) && place.Name != "bed") Assert.That(close - (double.IsNaN(steps) ? word : Math.Min(double.IsNaN(word) ? steps : word, steps)), Is.GreaterThan(8), "heard in time to go to another dark place");
                if (place.Name == "bed" || place.Name == "yard" || place.Name == "in the drain") Assert.That(stage.Minds.Log.Exists(l => l.Contains("tracker") && (l.Contains(">alert") || l.Contains("startled"))), Is.False, "he is not found in " + place.Name);
            }
        }


        // Pair c, its houses done, goes to the fire on the market street and stays; who lies in the cellar hears by then that it is gone; a cry from the quarter brings it back to where it came from, and then it goes to the fire
        // again. In a night begun again from the cellar likewise, and sooner.
        [Test]
        public void ThePairThatHasDoneItsHousesGoesToTheFireAndComesBackForACry([Values(1u, 2u, 3u)] uint seed, [Values(false, true)] bool rested)
        {
            StoryRun run = Night("father", seed, false, out StoryStage stage, out StoryLevel _);
            if (rested)
            {
                run.Facts.Fire = "hide1"; run.Facts.Area = "hide1"; run.Facts.Deaths = (int)seed;
                stage.Make(run.Facts, stage.FireAt("hide1"), (int)seed * 7919);
            }
            World world = stage.World;
            Fighter me = world.Fighters[0], c1 = stage.Man("c1"), c2 = stage.Man("c2");
            foreach (StoryMind other in stage.Minds.Minds) if (other.Id != "c1" && other.Id != "c2") world.Fighters[other.Fighter].Dormant = true;
            // (he lies in the cellar, where they do not look)
            double[] cellar = StorySpace.Ground(47.4, 48.6), yard = StorySpace.Ground(42.0, 48.0), fire = StorySpace.Ground(64, 74);
            StorySearch search = stage.Minds.Searches.Find(s => s.Pair.Id == "c");
            Think think = stage.Thinker(run, null);
            double done = double.NaN, last = 0;
            var where = new List<string>();
            int knew = 0;
            int words = 0, heard = 0, number = -1;
            Hacs.Sim.Engine.Sim.Advance(world, 900, (w, dt) =>
            {
                think(w, dt);
                me.Move = 0;
                if (!rested && w.Time < 1) { Fighters.PlaceOnFloor(me, cellar[0], cellar[1], 0, 0); }
                if (double.IsNaN(done) && search.Done) done = w.Time;
                if (search.Log.Count > knew) { for (int i = knew; i < search.Log.Count; i++) if (search.Log[i].Contains("stuck") && where.Count < 4) where.Add(search.Log[i] + " (c1 " + Where(c1) + " " + c1.State + ", c2 " + Where(c2) + " " + c2.State + ", to " + string.Join(",", StorySpace.Plan(search.Stops[Math.Max(0, search.At - 1)].At[0], search.Stops[Math.Max(0, search.At - 1)].At[1]).Select(v => v.ToString("0.0"))) + ")"); knew = search.Log.Count; }
                if (double.IsNaN(done)) return;
                StorySound word = stage.Minds.Sounds.Last.FindLast(s => s.Kind == "talk" && (s.Fighter == c1.Id || s.Fighter == c2.Id));
                if (word == null || word.Id == number) return;
                number = word.Id; words++; last = w.Time;
                if (stage.Minds.Heard(w, 0.5).Exists(s => s.Id == word.Id)) heard++;
            });
            double off1 = StoryMinds.Flat(c1, fire), off2 = StoryMinds.Flat(c2, fire);
            string log = string.Join(" | ", stage.Minds.Log.Where(l => l.Contains(" c1 ") || l.Contains(" c2 ")).Take(6));
            // (a cry in the yard, as his own is)
            double cry = world.Time, near = 99, back = double.NaN;
            stage.Minds.Sound(world, yard[0], yard[1], 0, StoryScream.Calls, "heard a scream");
            stage.Minds.Cried(world, yard[0], yard[1]);
            Hacs.Sim.Engine.Sim.Advance(world, 240, (w, dt) =>
            {
                think(w, dt); me.Move = 0;
                near = Math.Min(near, StoryMinds.Flat(c1, yard));
                if (double.IsNaN(back) && near < 6 && StoryMinds.Flat(c1, fire) < 5) back = w.Time - cry;
            });
            TestContext.Out.WriteLine("fire: night " + seed + (rested ? " rested" : "") + ": houses done and at the fire at " + done.ToString("0") + " s, " + off1.ToString("0.0") + " and " + off2.ToString("0.0") + " m from it; " + words + " words till 900 s, heard in the cellar " + heard + "; a cry from the yard brings them to "
                + near.ToString("0.0") + " m of it, back at the fire after " + back.ToString("0") + " s; " + log + "\n   " + string.Join(" | ", search.Log.Where(l => l.Contains("stuck") || l.Contains(" talk ")).TakeLast(8)) + "; c1 at " + Where(c1) + " c2 at " + Where(c2) + (where.Count == 0 ? "" : "\n   STUCK FIRST: " + string.Join(" | ", where)));
            Assert.That(done, Is.LessThan(rested ? 420 : 650));
            Assert.That(off1, Is.LessThan(4.5)); Assert.That(off2, Is.LessThan(4.5));
            Assert.That(words, Is.GreaterThan(5));
            Assert.That(near, Is.LessThan(6), "the cry brings them");
            Assert.That(back, Is.Not.NaN, "and then they are at the fire again");
        }

        // Where the careful man stood stuck in the counts: put there, a player who pushes the stick any way, on his feet or creeping, gets out of it. (Sixteen directions, eight seconds each.)
        [Test]
        public void NobodyIsCaughtWhereTheWalkerWas([Values("father", "daughter")] string who)
        {
            var spots = new (string Name, double X, double Z, double Floor)[]
            {
                ("beside the flight, north", 48.0, 43.8, 0), ("beside the flight, east", 48.8, 44.6, 0), ("on the cellar's second step", 48.8, 47.3, 0.26), ("the cellar's foot", 49.4, 47.1, 0), ("under the cellar's lid", 48.2, 48.3, 0),
                ("on the cellar's top steps", 48.9, 48.8, 0.78), ("the kitchen's hatch", 18.7, 29.6, 0), ("the kitchen", 19.7, 29.2, 0), ("the kitchen, north", 19.7, 27.6, 0), ("before the drain", 24.5, 35.9, 0),
                // (where the proof of lastnight-3 stood wedged with the key held, and lastnight-2's)
                ("beside the door step", 21.3, 25.1, 0), ("before the door step", 21.9, 24.8, 0), ("under the slid roof", 23.0, 25.25, 0),
            };
            var caught = new List<string>();
            var dead = new List<string>();
            foreach (var spot in spots)
            {
                var all = new List<string>();
                double best = 0;
                foreach (bool creeps in new[] { false, true })
                    for (int k = 0; k < 16; k++)
                    {
                        // (each a night of its own: whoever is pushed about for minutes in one world is spent and stirs no more)
                        StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel _);
                        World world = stage.World;
                        Fighter me = world.Fighters[0];
                        Think think = stage.Thinker(run, null);
                        double[] at = StorySpace.Ground(spot.X, spot.Z);
                        double turn = k * Math.PI / 8, cos = Math.Cos(turn), sin = Math.Sin(turn);
                        if (me.Crawling == true) { me.Crawling = false; me.CrawlChosen = false; }
                        Fighters.PlaceOnFloor(me, at[0], at[1], spot.Floor, turn);
                        me.State = "up"; me.RootVelocity = new double[] { 0, 0 };
                        bool low = creeps;
                        // (under a roof he cannot stand: laid down first, as a waking does)
                        me.Crawling = true; bool under = Hacs.Sim.Physics.Roots.LowOver(world, me); me.Crawling = false;
                        if (under && !creeps) continue;
                        // (laid clear of every wall and step: the nearest place, and whichever way he can lie there, with a hand's breadth round head, hips and feet)
                        double headX = cos, headZ = -sin;
                        if (low)
                        {
                            double[] free = null;
                            for (int r = 0; r < 12 && free == null; r++)
                                for (int a = 0; a < (r == 0 ? 1 : 16) && free == null; a++)
                                    for (int lie = 0; lie < 16 && free == null; lie++)
                                    {
                                        double x = at[0] + Math.Cos(a * Math.PI / 8) * r * 0.15, z = at[1] + Math.Sin(a * Math.PI / 8) * r * 0.15, hx = Math.Cos(lie * Math.PI / 8), hz = Math.Sin(lie * Math.PI / 8);
                                        bool clear = true;
                                        foreach (double along in new[] { -1.0, -0.5, 0, 0.5, 0.95 })
                                        {
                                            double px = x + hx * along, pz = z + hz * along, floor = Terrain.FloorAt(world.Arena.Terrain, px, pz, spot.Floor + 0.5);
                                            if (Math.Abs(floor - spot.Floor) > 0.12) { clear = false; break; }
                                            for (int d = 0; d < 8 && clear; d++) if (Terrain.RayBlocked(world.Arena.Terrain, new[] { px, pz }, new[] { px + Math.Cos(d * Math.PI / 4) * 0.35, pz + Math.Sin(d * Math.PI / 4) * 0.35 }, spot.Floor + 0.25, spot.Floor + 0.25)) clear = false;
                                            if (!clear) break;
                                        }
                                        if (clear) { free = new[] { x, z }; headX = hx; headZ = hz; }
                                    }
                            if (free == null) { all.Add("c" + (int)(k * 22.5) + ":no room"); continue; }
                            at = free;
                        }
                        if (low) { Hacs.Game.StageBed.Lay(world, me, new[] { at[0], spot.Floor, at[1] }, new[] { headX, headZ }, 1); me.State = "up"; me.MotorScale = 1; me.DownTimer = 0; me.TriedRise = false; me.StillFor = 0; me.CrawlChosen = true; IntentFns.StartCrawl(world, me, "goes down", keep: true); }
                        double far = 0;
                        Hacs.Sim.Engine.Sim.Advance(world, 8, (w, dt) =>
                        {
                            think(w, dt);
                            me.GoTo = new[] { me.X[P.Pelvis * 3] + cos * 3, 0, me.X[P.Pelvis * 3 + 2] - sin * 3 }; me.Move = 1; me.Walking = true;
                            far = Math.Max(far, StoryMinds.Flat(me, at));
                        });
                        best = Math.Max(best, far);
                        all.Add((creeps ? "c" : "w") + (int)(k * 22.5) + ":" + far.ToString("0.0") + "@" + string.Join(",", StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]).Select(v => v.ToString("0.0"))) + "/" + (me.Lift ?? 0).ToString("0.0") + (me.State == "up" ? "" : me.State));
                        if (me.State == "out") dead.Add(who + " " + spot.Name + (creeps ? " creeping " : " standing ") + (int)(k * 22.5) + " from " + string.Join(",", StorySpace.Plan(at[0], at[1]).Select(v => v.ToString("0.00"))) + ": " + Last(world));
                    }
                TestContext.Out.WriteLine("caught: " + who + ", " + spot.Name + " (" + spot.X + "," + spot.Z + "): the farthest " + best.ToString("0.0") + " m\n   " + string.Join(" ", all));
                // (on a stair nobody can be laid clear of the steps: there is nothing to say of it here; the ways through the cellar go over them)
                if (best < 1.5 && !all.TrueForAll(a => a.EndsWith("no room") || a.StartsWith("w"))) caught.Add(spot.Name);
            }
            foreach (string d in dead) TestContext.Out.WriteLine("DEAD: " + d);
            Assert.That(caught, Is.Empty, "a way out of each");
            Assert.That(dead, Is.Empty, "no wall kills a man who creeps against it");
        }

        // How high he stands, and how high the ground is at a point near there: the bank under the wall and the ice lie at other heights than the town.
        private static double Up(Fighter f) => f.Lift ?? 0;
        private static double On(World w, double[] at, double near) { double floor = Terrain.FloorAt(w.Arena.Terrain, at[0], at[1], near + 1); return double.IsNaN(floor) || double.IsInfinity(floor) ? near : floor; }

        // On how many of eight sides a wall stands within three metres of a man who lies there.
        private static int Walls(World w, double[] at, double floor)
        {
            int walls = 0;
            for (int k = 0; k < 8; k++) if (Terrain.RayBlocked(w.Arena.Terrain, at, new[] { at[0] + Math.Cos(k * Math.PI / 4) * 3, at[1] + Math.Sin(k * Math.PI / 4) * 3 }, floor + 0.5, floor + 0.5)) walls++;
            return walls;
        }

        // The best nook near by and the way to it: from here, or from a point of his way behind or before him, two steps and more off to the side of it; null: none better than the open.
        private static List<Point> Nook(World w, Fighter me, List<Point> points, int next, Func<double, double, double, bool> dark)
        {
            List<Point> best = null;
            double most = 0;
            foreach (int way in new[] { -1, 1 })
            {
                var path = new List<Point>();
                var at = new Point { At = new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, Floor = me.Lift ?? 0 };
                double gone = 0;
                for (int i = way < 0 ? next - 1 : next; ; i += way)
                {
                    for (int k = -1; k < 48; k++)
                    {
                        double r = k < 0 ? 0 : 0.8 * (1 + k / 12), turn = k * Math.PI / 6, x = at.At[0] + Math.Cos(turn) * r, z = at.At[1] + Math.Sin(turn) * r;
                        double floor = Terrain.FloorAt(w.Arena.Terrain, x, z, at.Floor + 0.5);
                        if (double.IsNaN(floor) || double.IsInfinity(floor) || Math.Abs(floor - at.Floor) > 0.25 || gone + r > 6) continue;
                        // (room for his shoulders on the straight way there)
                        if (k >= 0 && (Terrain.RayBlocked(w.Arena.Terrain, at.At, new[] { x, z }, at.Floor + 0.6, floor + 0.6)
                            || new[] { 0, Math.PI / 2, Math.PI, Math.PI * 1.5 }.Any(a => Terrain.RayBlocked(w.Arena.Terrain, new[] { x, z }, new[] { x + Math.Cos(a) * 0.4, z + Math.Sin(a) * 0.4 }, floor + 0.6, floor + 0.6)))) continue;
                        if (!dark(x, z, floor + 0.5)) continue;
                        int walls = Walls(w, new[] { x, z }, floor);
                        double worth = walls - (gone + r) * 0.3;
                        if (walls < 5 || worth <= most) continue;
                        most = worth;
                        best = path.Concat(new[] { new Point { At = new[] { x, z }, Floor = floor, Low = true, Close = true, Plan = "a nook at " + string.Join(",", StorySpace.Plan(x, z).Select(v => v.ToString("0.0"))) + ", " + walls + " walls" } }).ToList();
                    }
                    if (i < 0 || i >= points.Count) break;
                    gone += Math.Sqrt(Math.Pow(points[i].At[0] - at.At[0], 2) + Math.Pow(points[i].At[1] - at.At[1], 2));
                    if (gone > 6) break;
                    at = points[i];
                    path.Add(at);
                }
            }
            return best;
        }

        // Whoever died wakes where he rested, and lies there until he moves: nothing pushes him out of it, for the father and for the daughter.
        [Test]
        public void WhoWakesAtAHidingPlaceStaysInIt([Values("hide1", "hide2")] string rest, [Values("father", "daughter")] string who)
        {
            StoryRun run = Night(who, 1, false, out StoryStage stage, out StoryLevel _);
            run.Facts.Fire = rest; run.Facts.Area = rest; run.Facts.Deaths = 1;
            double[] at = stage.FireAt(rest);
            stage.Make(run.Facts, at, 7919);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            double next = 0, off = 0, high = 0;
            Hacs.Sim.Engine.Sim.Advance(world, 20, (w, dt) =>
            {
                think(w, dt);
                me.Move = 0;
                off = Math.Max(off, StoryMinds.Flat(me, new[] { at[0], at[2] }));
                high = Math.Max(high, me.X[P.Pelvis * 3 + 1] - at[1]);
                if (w.Time < next) return;
                next = w.Time + (w.Time < 2 ? 0.25 : 5);
                TestContext.Out.WriteLine("wake: " + rest + " " + who + " " + w.Time.ToString("0.00") + " s " + Where(me) + " " + me.State + (me.Crawling == true ? " down" : " on his feet"));
            });
            TestContext.Out.WriteLine("wake: " + rest + " " + who + ": put at " + string.Join(",", StorySpace.Plan(at[0], at[2]).Select(v => v.ToString("0.00"))) + " floor " + at[1].ToString("0.00") + ", at most " + off.ToString("0.00") + " m from it in 20 s, his hips at most " + high.ToString("0.00") + " m over its floor; health " + (me.State == "up" ? "up" : Last(world)));
            Assert.That(off, Is.LessThan(0.8), "he stays where he woke");
            Assert.That(high, Is.LessThan(0.9), "and under its roof, not on top of it");
            Assert.That(me.State, Is.EqualTo("up"));
        }

        // ---- Who has learnt the night ---------------------------------------------------------------------------------------------------------

        // A player who has been there before knows when who goes by. The night is run once with him lying in the cellar, and for every second and every metre of his way (and every place to hide beside it) it is
        // noted whether a man there would be seen or heard: walking, and lying still. From that table it is worked out when to go and when to wait; then the same night is walked by it, with the watch as it is. No plan: the night
        // has no opening there, whoever is patient. A plan that fails: what the watch does because of him (his prints, his steps) is the reason.
        private sealed class Spot { public double[] At, Via; public double Floor; public bool Low, Hide, Hole; public int Base, Point; }

        // Whoever lies down in the snow beside his way gets up again: for how long he may lie there, and what is left of his legs by then.
        [Test]
        public void WhoLiesInTheSnowGetsUpAgain([Values("father", "daughter")] string who, [Values(20, 60, 120, 240, 480)] int seconds)
        {
            StoryRun run = Night(who, 1, true, out StoryStage stage, out StoryLevel _);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Think think = stage.Thinker(run, (w, dt) => { });
            double[] at = StorySpace.Ground(33.0, 84.0);
            if (me.Crawling == true) { me.Crawling = false; me.CrawlChosen = false; }
            Fighters.PlaceOnFloor(me, at[0], at[1], 0, 0);
            me.State = "up"; me.RootVelocity = new double[] { 0, 0 };
            var tale = new List<string>();
            string Now() => world.Time.ToString("0") + "s " + me.State + (me.Crawling == true ? " creeping" : "") + " stand " + Hacs.Sim.Physics.Rising.RiseMargins(world, me).Stand.ToString("0.00") + " cold " + Hacs.Sim.Physics.Afflictions.ColdStrength(me).ToString("0.00") + " legs " + Hacs.Sim.Physics.Afflictions.ColdLegs(me).ToString("0.00") + (me.Rise != null && Hacs.Sim.Physics.Rising.RiseMargins(world, me, me.Rise.Strength ?? 1, me.Rise.Lead) is var m ? " " + me.Rise.Stage + " " + me.Rise.T.ToString("0.0") + " of " + me.Rise.Seconds.ToString("0.0") + ", push " + m.Push.ToString("0.00") + " step " + m.Step.ToString("0.00") + " kneel " + m.Kneel.ToString("0.00") + (m.Braced ? " braced" : "") + " hips " + me.X[P.Pelvis * 3 + 1].ToString("0.00") + " best " + (me.Rise.Best ?? 0).ToString("0.00") + " motor " + me.MotorScale.ToString("0.00") : "");
            tale.Add(Now());
            me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(world, me, "goes down", keep: true);
            for (int s = 0; s < seconds; s++) { Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) => { think(w, dt); me.Move = 0; me.GoTo = null; }); if (s % 20 == 19) tale.Add(Now()); }
            double from = world.Time;
            bool up = false;
            for (int s = 0; s < 30 && !up; s++) { Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) => { think(w, dt); me.Move = 0; if (me.Crawling == true) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me); }); up = me.State == "up" && me.Crawling != true; tale.Add(Now()); }
            TestContext.Out.WriteLine("snow: " + who + " " + seconds + " s: " + (up ? "up in " + (world.Time - from).ToString("0") + " s" : "STAYS DOWN") + "; " + string.Join("; ", tale));
            Assert.That(up, Is.True, string.Join("\n", tale));
        }

        private static (StoryRun Run, StoryStage Stage, StoryLevel Level) Woken(string rest, uint seed, string who = "father")
        {
            StoryRun run = Night(who, seed, false, out StoryStage stage, out StoryLevel level);
            if (rest != null)
            {
                run.Facts.Fire = rest;
                run.Facts.Area = rest;
                run.Facts.Deaths = (int)seed;
                stage.Make(run.Facts, stage.FireAt(rest), (int)seed * 7919);
            }
            return (run, stage, level);
        }

        [Test]
        public void WhoHasLearntTheNightComesThrough([Values("cellar to pavilion, houses", "cellar to pavilion, lanes")] string name, [Values(2u, 3u, 4u)] uint seed)
        {
            if (!Counting && (seed != 2 || !name.EndsWith("houses"))) Assert.Ignore("counted only when asked for");
            const int Span = 1000;
            DataFolder content = DataFolder.Content();
            // (the night first: whoever reads the ways before the place has said which way south lies has them mirrored, the first test of a run)
            StoryPlace.Load(content, "lastnight");
            (string rest, List<Point> legs) = Stretch(content, name);
            double[] starts = Environment.GetEnvironmentVariable("HACS_FROM") is string own ? own.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new[] { 400.0, 620 };
            (StoryRun run, StoryStage stage, StoryLevel level) = Woken(rest, seed, Counted);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            TerrainData land = world.Arena.Terrain;
            int first = 0;   // (the cellar's foot of the steps: he creeps to it from where he lies)
            List<Spot> spots = Spots(content, land, legs, first, false, out int way, out List<double[]> between);
            int all = spots.Count;
            foreach (double[] b in between) spots.Add(new Spot { At = b, Floor = 0, Base = -2, Point = -1 });
            int looked = spots.Count, from = (int)starts.Min(), till = (int)starts.Max() + Span;
            var walk = new bool[looked, till + 8];
            var lie = new bool[looked, till + 8];
            var who = new Dictionary<(int, int), string>();
            var then_ = new Dictionary<(int, int), double[]>();
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            for (int second = 0; second < till; second++)
            {
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) => { think(w, dt); me.Move = 0; me.GoTo = null; });
                int t = second + 1;
                for (int f = 1; f < world.Fighters.Count; f++) then_[(f, t)] = new[] { world.Fighters[f].X[P.Pelvis * 3], world.Fighters[f].X[P.Pelvis * 3 + 2] };
                if (t < from) continue;
                for (int i = 0; i < looked; i++)
                {
                    Spot s = spots[i];
                    double lit = stage.Minds.LitAt(world, level, s.At[0], s.At[1], s.Floor + 0.8);
                    for (int f = 1; f < world.Fighters.Count; f++)
                    {
                        Fighter man = world.Fighters[f];
                        if (stage.Place.Men[f - 1].LiesDead || man.State == "out" || man.Dormant == true) continue;
                        double apart = StoryMinds.Flat(man, s.At);
                        if (apart > (lit > 0.3 ? 18 : 11)) continue;
                        bool behind = Terrain.RayBlocked(land, new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] }, s.At, man.X[P.Head * 3 + 1], s.Floor + (s.Low ? 0.4 : 1.4)), low = Terrain.RayBlocked(land, new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] }, s.At, man.X[P.Head * 3 + 1], s.Floor + 0.4);
                        // (he may turn his head: whoever is near needs no cone)
                        double to = Math.Atan2(-(s.At[1] - man.X[P.Pelvis * 3 + 2]), s.At[0] - man.X[P.Pelvis * 3]) - man.Yaw;
                        bool faces = Math.Cos(to) > 0.4 || apart < 2.5;
                        bool seen = !behind && faces && apart < (lit > 0.3 ? 18 : s.Low ? 4 : 11), heard = apart < (behind ? 4.5 : 5.5);
                        if (!walk[i, t] && (seen || heard)) { walk[i, t] = true; who[(i, t)] = stage.Place.Men[f - 1].Id; }
                        if (!low && faces && apart < (lit > 0.3 ? 12 : 3.5) || apart < 1.6) lie[i, t] = true;
                    }
                }
            }
            // (can he still come through from there, at that second; a second's grace before and three after)
            int grace = 4;
            bool Walks(int i, int t) { for (int d = -grace / 2; d <= grace; d++) if (t + d >= from && t + d < till + 8 && walk[i, t + d]) return false; return true; }
            bool Between(int h, int t) { int b = all + h - way; for (int d = -1; d <= Side(h) + 1; d++) if (t + d >= from && t + d < till + 8 && walk[b, t + d]) return false; return true; }
            bool Lies(int i, int t) { for (int d = -1; d <= 1; d++) if (t + d >= from && lie[i, t + d]) return false; return true; }
            bool[,] can = null;
            int Side(int i) => 4 + (int)Math.Ceiling((spots[i].Via == null ? Apart(spots[i].At, spots[spots[i].Base].At) : Apart(spots[i].At, spots[i].Via) + Apart(spots[i].Via, spots[spots[i].Base].At)) / 0.8);
            void Reckon()
            {
            can = new bool[all, till + 8];
            for (int t = till; t >= from; t--)
                for (int i = 0; i < all; i++)
                {
                    bool ok = i == way - 1;
                    if (!ok && t < till)
                    {
                        if (spots[i].Hide) ok = Lies(i, t) && can[i, t + 1] || t + Side(i) <= till && can[spots[i].Base, t + Side(i)] && Walks(spots[i].Base, t + Side(i)) && Between(i, t);
                        else
                        {
                            ok = Walks(i + 1, t + 1) && can[i + 1, t + 1] || (spots[i].Low || spots[i].Point <= first + 1 ? Lies(i, t) : Walks(i, t)) && can[i, t + 1];
                            for (int h = way; h < all && !ok; h++) if (spots[h].Base == i && t + Side(h) <= till && Lies(h, t + Side(h)) && can[h, t + Side(h)] && Between(h, t)) ok = true;
                        }
                    }
                    can[i, t] = ok;
                }
            }
            foreach (double start in starts)
            {
                // (he has the night's measure: with as many seconds to spare as it gives him at all)
                foreach (int spare in new[] { 16, 12, 9, 6, 4, 2 }) { grace = spare; Reckon(); if (can[0, (int)start]) break; }
                int s0 = (int)start, last = Enumerable.Range(s0, Span).Where(t => can[0, t]).DefaultIfEmpty(-1).Last();
                // (how far anybody comes at all, and who shuts it there)
                int reach = 0;
                string shut = "";
                if (last < 0)
                {
                    var at = new bool[all]; at[0] = true;
                    for (int t = s0; t < s0 + Span && t < till; t++)
                    {
                        var then = new bool[all];
                        for (int i = 0; i < way; i++) if (at[i]) { foreach (int j in new[] { i - 1, i, i + 1 }) if (j >= 0 && j < way && Walks(j, t + 1)) then[j] = true; if (spots[i].Low && Lies(i, t + 1)) then[i] = true; for (int h = way; h < all; h++) if (spots[h].Base == i && Lies(h, t + 1)) then[h] = true; }
                        for (int h = way; h < all; h++) if (at[h]) { if (Lies(h, t + 1)) then[h] = true; if (Walks(spots[h].Base, t + 1)) then[spots[h].Base] = true; }
                        then[0] = true; at = then;
                        for (int i = reach + 1; i < way; i++) if (at[i]) reach = i;
                    }
                    shut = string.Join(" ", Enumerable.Range(s0, Span).Where(t => t < till && reach + 1 < way && who.ContainsKey((reach + 1, t))).GroupBy(t => who[(reach + 1, t)]).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key + ":" + g.Count() + "s"));
                }
                string tale = last < 0 ? "NO OPENING: nobody comes past " + string.Join(",", StorySpace.Plan(spots[reach].At[0], spots[reach].At[1]).Select(v => v.ToString("0.0"))) + " (" + reach + " of " + way + "), shut by " + shut : Walked(name, rest, seed, s0, legs, first, spots, way, can, Walks, Lies, Side, till, then_, Between);
                // (and he who has not learnt it but watches: from one cover to the next, and only when nobody he sees or hears comes into that stretch in the next half minute. He reckons no further than that.)
                grace = 3;
                // (what he has learnt by then, and no more: which places are looked into, by a light going by or by their going there)
                var gone = Enumerable.Range(0, all).Where(h => h >= way && Enumerable.Range(from, till - from).Count(t => lie[h, t]) > 6 || h >= way && Walls(world, spots[h].At, spots[h].Floor) < 5).ToHashSet();
                int Cover(int i) { for (int j = i + 1; j < way; j++) if (spots[j].Low && spots[j].Floor < 0.3 && j - i > 2 || stage.Place.Covered.Exists(c => c.Holds(spots[j].At[0], spots[j].At[1], spots[j].Floor + 0.5)) && (j + 1 >= way || !stage.Place.Covered.Exists(c => c.Holds(spots[j + 1].At[0], spots[j + 1].At[1], spots[j + 1].Floor + 0.5)))) return j; return way - 1; }
                const int Ahead = 30;
                bool Clears(int i, int t, out int hide, out int end)
                {
                    hide = -1; end = i;
                    int cover = Cover(i);
                    for (int j = i + 1; j <= cover; j++)
                    {
                        if (t + j - i >= till || j - i <= Ahead && !Walks(j, t + j - i)) return false;
                        end = j;
                        if (j - i < 5 || j == cover) continue;
                        for (int h = way; h < all; h++)
                            if (!gone.Contains(h) && spots[h].Base == j && t + j - i + Side(h) + 8 < till && Between(h, t + j - i) && Enumerable.Range(0, 8).All(d => Lies(h, t + j - i + Side(h) + d))) { hide = h; return true; }
                    }
                    return true;
                }
                TestContext.Out.WriteLine("watches: " + name.Substring(20) + " night " + seed + " from " + start + ": " + Watched(rest, seed, s0, legs, first, spots, way, Clears, Side, till, Between));
                TestContext.Out.WriteLine("learnt: to spare " + grace + " s: " + name.Substring(20) + " night " + seed + " from " + start + ": " + tale);
            }
        }

        // The way in steps of a second, and after it (from `way` on) the places to hide beside it; `between`: the ground he crosses on his feet to each of those.
        private static List<Spot> Spots(DataFolder content, TerrainData land, List<Point> legs, int first, bool holes, out int way, out List<double[]> between)
        {
            // (the way by seconds: a metre of it on his feet, a third creeping)
            var spots = new List<Spot>();
            for (int i = first; i < legs.Count; i++)
            {
                Point to = legs[i], was = i > first ? legs[i - 1] : null;
                double far = was == null ? 0 : Math.Sqrt(Math.Pow(to.At[0] - was.At[0], 2) + Math.Pow(to.At[1] - was.At[1], 2)), step = to.Low ? 0.35 : Math.Abs(was?.Floor - to.Floor ?? 0) > 0.1 ? 0.5 : 0.85;
                int parts = Math.Max(1, (int)Math.Ceiling(far / step));
                for (int k = 1; k <= parts; k++)
                    spots.Add(new Spot { At = was == null ? to.At : new[] { was.At[0] + (to.At[0] - was.At[0]) * k / parts, was.At[1] + (to.At[1] - was.At[1]) * k / parts }, Floor = k * 2 > parts || was == null ? to.Floor : was.Floor, Low = to.Low, Base = -1, Point = i });
            }
            int ways = way = spots.Count;
            // (beside it: he walks there, he does not first creep through a hole)
            bool Sees(double[] p, double[] q) => !Terrain.RayBlocked(land, p, q, 0.4, 0.4) && !Terrain.RayBlocked(land, p, q, 1.5, 1.5);
            var betweens = between = new List<double[]>();
            void Hide(double[] at, double floor, bool round = false)
            {
                int near = Enumerable.Range(0, ways).Where(i => Math.Abs(spots[i].Floor - floor) < 0.3 && Apart(spots[i].At, at) < 6 && Sees(spots[i].At, at)).OrderBy(i => Apart(spots[i].At, at)).Cast<int?>().FirstOrDefault() ?? -1;
                double[] via = null;
                if (near < 0 && round)
                {
                    // (round the thing by its end)
                    double least = 9;
                    for (int k = 0; k < 16; k++)
                    {
                        var end = new[] { at[0] + Math.Cos(k * Math.PI / 8) * 2.4, at[1] + Math.Sin(k * Math.PI / 8) * 2.4 };
                        if (!Sees(end, at) || Math.Abs(Terrain.FloorAt(land, end[0], end[1], floor + 0.5) - floor) > 0.2) continue;
                        for (int i = 0; i < ways; i++)
                            if (Math.Abs(spots[i].Floor - floor) < 0.3 && Apart(spots[i].At, end) + 2.4 < least && Sees(spots[i].At, end)) { least = Apart(spots[i].At, end) + 2.4; near = i; via = end; }
                    }
                }
                // (or through a low hole, creeping)
                bool hole = false;
                if (near < 0 && holes)
                {
                    int by = Enumerable.Range(0, ways).Where(i => Math.Abs(spots[i].Floor - floor) < 0.3 && Apart(spots[i].At, at) < 6 && !Terrain.RayBlocked(land, spots[i].At, at, 0.4, 0.4)).OrderBy(i => Apart(spots[i].At, at)).Cast<int?>().FirstOrDefault() ?? -1;
                    double far = by < 0 ? 0 : Apart(spots[by].At, at);
                    if (far > 2.2) { hole = true; near = by; via = new[] { at[0] + (spots[by].At[0] - at[0]) * 2.1 / far, at[1] + (spots[by].At[1] - at[1]) * 2.1 / far }; }
                }
                if (near < 0) return;
                spots.Add(new Spot { At = at, Via = via, Hole = hole, Floor = floor, Low = true, Hide = true, Base = near, Point = -1 });
                // (and the ground between, where he is on his feet as he goes in and comes out)
                betweens.Add(via ?? new[] { at[0] * 0.65 + spots[near].At[0] * 0.35, at[1] * 0.65 + spots[near].At[1] * 0.35 });
            }
            DataNode ground = content.Parse("stories/lastnight/place-ground.json");
            foreach (DataNode h in ground["hides"].Items) Hide(StorySpace.Ground(h["at"][0].Number(), h["at"][1].Number()), h["y"][0].Number());
            foreach (DataNode s in ground["ground"].Items)
                if (s["id"].Text().EndsWith("-cart") || s["id"].Text().EndsWith("-shed") || s["id"].Text().EndsWith("-stack") || s["id"].Text().EndsWith("-front"))
                    for (int side = 0; side < 4; side++)
                    {
                        double[] at = StorySpace.Ground(s["at"][0].Number() + (side == 0 ? 1 : side == 1 ? -1 : 0) * (s["size"][0].Number() / 2 + 0.5), s["at"][1].Number() + (side == 2 ? 1 : side == 3 ? -1 : 0) * (s["size"][1].Number() / 2 + 0.5));
                        if (Terrain.FloorAt(land, at[0], at[1], 1) < 0.3) Hide(at, Terrain.FloorAt(land, at[0], at[1], 1), true);
                    }
            return spots;
        }

        // ---- The newcomer -------------------------------------------------------------------------------------------------------------------

        // Between the two: he knows nothing of the night. He goes by the men he sees and hears now (the game's own sight and hearing for the player), carried on as they go for nine seconds and no further. He waits in
        // cover till it has been quiet for a while, and out in the open he makes for the nearest thing he could lie behind when somebody's way crosses his. After a death he has learnt one thing: not to lie there again.
        [Test]
        public void ANewcomerComesThrough([Values("cellar to pavilion, houses", "cellar to pavilion, lanes")] string name, [Values("father", "daughter")] string who, [Values(2u, 5u, 8u)] uint seed)
        {
            if (!Counting && (seed != 2 || !name.EndsWith("houses") || who != "father")) Assert.Ignore("counted only when asked for");
            StoryPlace.Load(DataFolder.Content(), "lastnight");
            double[] starts = Environment.GetEnvironmentVariable("HACS_FROM") is string own ? own.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new[] { 450.0 };
            foreach (double start in starts)
            {
                var shut = new List<double[]>();
                for (uint more = 0; more < 3; more++)
                {
                    string tale = Newcomer(name, who, seed + more, (int)start, shut);
                    TestContext.Out.WriteLine("newcomer: " + name.Substring(20) + " " + who + " night " + seed + " from " + start + " try " + (more + 1) + ": " + tale);
                    if (tale.StartsWith("THROUGH")) break;
                }
            }
        }

        private static string Newcomer(string name, string who, uint seed, int start, List<double[]> shut)
        {
            const int Ahead = 9;
            DataFolder content = DataFolder.Content();
            (string rest, List<Point> legs) = Stretch(content, name);
            (StoryRun run, StoryStage stage, StoryLevel level) = Woken(rest, seed, who);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            TerrainData land = world.Arena.Terrain;
            List<Spot> spots = Spots(content, land, legs, 0, true, out int way, out List<double[]> _);
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            var walker = new Walker { Next = 0 };
            int men = world.Fighters.Count, at = 0, end = 0, hide = -1, waits = 0, again = 0, tried = 0, till = start + 1000;
            var was = new double[men][];
            var pace = new double[men][];
            var known = new double[men];
            for (int i = 0; i < men; i++) known[i] = -99;
            double near = -99;
            bool round = false;
            string doing = "waits", lost = null;
            var tale = new List<string>();
            double[] Mine() => new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
            bool Under(double[] p, double floor) => stage.Place.Covered.Exists(c => c.Holds(p[0], p[1], floor + 0.5));
            bool Free(double[] p, double[] q) => !Terrain.RayBlocked(land, p, q, 0.4, 0.4) && !Terrain.RayBlocked(land, p, q, 1.5, 1.5);
            // (would a man he knows of have him there, k seconds on, if each goes on as he goes)
            bool Bad(double[] p, double floor, int k, bool flat)
            {
                double lit = stage.Minds.LitAt(world, level, p[0], p[1], floor + 0.8);
                for (int i = 1; i < men; i++)
                {
                    if (world.Time - known[i] > 4) continue;
                    Fighter man = world.Fighters[i];
                    double[] there = { man.X[P.Pelvis * 3] + pace[i][0] * k, man.X[P.Pelvis * 3 + 2] + pace[i][1] * k };
                    double apart = Apart(there, p), speed = Math.Sqrt(pace[i][0] * pace[i][0] + pace[i][1] * pace[i][1]);
                    bool lamp = stage.Place.Men[i - 1].Lantern != null;
                    double fx = speed > 0.2 ? pace[i][0] / speed : Math.Cos(man.Yaw), fz = speed > 0.2 ? pace[i][1] / speed : -Math.Sin(man.Yaw);
                    bool faces = apart < 3.5 || ((p[0] - there[0]) * fx + (p[1] - there[1]) * fz) / apart > 0.2;
                    bool free = !Terrain.RayBlocked(land, there, p, man.X[P.Head * 3 + 1], floor + (flat ? 0.4 : 1.4));
                    if (flat ? apart < 1.6 || free && faces && apart < (lamp || lit > 0.3 ? 8 : 3.5) : apart < 5 || free && faces && apart < (lamp || lit > 0.3 ? 16 : 11)) return true;
                }
                return false;
            }
            int Cover(int i) { for (int j = i + 1; j < way; j++) if (spots[j].Low && spots[j].Floor < 0.3 && j - i > 2 || Under(spots[j].At, spots[j].Floor) && (j + 1 >= way || !Under(spots[j + 1].At, spots[j + 1].Floor))) return j; return way - 1; }
            bool Clears(int i, int later) { for (int k = 1; k <= Ahead && i + k < way; k++) if (Bad(spots[i + k].At, spots[i + k].Floor, k + later, false)) return false; return true; }
            int Nearest(double[] mine)
            {
                int best = -1;
                double least = 9;
                for (int h = way; h < spots.Count; h++)
                {
                    Spot s = spots[h];
                    double far = Apart(mine, s.At);
                    bool straight = Free(mine, s.At);
                    if (s.Hole) straight = false;
                    if (!straight && s.Via != null && Free(mine, s.Via)) far = Apart(mine, s.Via) + Apart(s.Via, s.At); else if (!straight) continue;
                    if (far >= least || Math.Abs(s.Floor - (me.Lift ?? 0)) > 0.4 || shut.Exists(x => Apart(x, s.At) < 1) || Walls(world, s.At, s.Floor) < 5) continue;
                    int there = (int)Math.Ceiling(far / 0.9) + 2;
                    if (Enumerable.Range(0, 4).Any(d => Bad(s.At, s.Floor, Math.Min(Ahead + 3, there + d * 2), true))) continue;
                    best = h; least = far;
                }
                return best;
            }
            for (int second = 0; second < till && me.State != "out" && at < way - 1 && walker.Next < legs.Count; second++)
            {
                // (whom he sees, whose light he sees, whose steps and voice he hears: the game's own measures of it)
                double[] mine = Mine();
                List<int> sight = stage.Minds.InSight(world, level);
                var heard = new HashSet<int>(stage.Minds.Steps(world).Where(s => s.Near > 0.02).Select(s => s.Fighter));
                foreach (StorySound s in stage.Minds.Heard(world, 1.5)) if (s.Fighter > 0 && s.Near > 0.02 && Apart(mine, new[] { s.X, s.Z }) < 20) heard.Add(s.Fighter);
                for (int i = 1; i < men; i++)
                {
                    Fighter man = world.Fighters[i];
                    double[] now = { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };
                    pace[i] = was[i] == null ? new double[2] : pace[i] == null ? new double[2] : new[] { pace[i][0] * 0.4 + (now[0] - was[i][0]) * 0.6, pace[i][1] * 0.4 + (now[1] - was[i][1]) * 0.6 };
                    was[i] = now;
                    if (stage.Place.Men[i - 1].LiesDead || man.State == "out") continue;
                    double far = Apart(mine, now);
                    bool lamp = stage.Place.Men[i - 1].Lantern != null && far < 40 && !Terrain.RayBlocked(land, mine, now, me.X[P.Head * 3 + 1], man.X[P.Head * 3 + 1]);
                    if (sight.Contains(i) || lamp || heard.Contains(i)) { known[i] = world.Time; if (far < 16 && Math.Sqrt(pace[i][0] * pace[i][0] + pace[i][1] * pace[i][1]) > 0.2) near = world.Time; }
                }
                if (doing == "walks")
                {
                    for (int i = at, until = Math.Min(way - 1, at + 6); i <= until; i++) if (spots[i].Point <= walker.Next && Apart(mine, spots[i].At) < Apart(mine, spots[at].At) + 0.05) at = i;
                    if (at >= 14 && !Clears(at, 0))
                    {
                        hide = Nearest(mine);
                        if (hide >= 0) { doing = "hides"; round = !spots[hide].Hole && Free(mine, spots[hide].At); tale.Add(second + "s@" + at + " hides " + string.Join(",", StorySpace.Plan(spots[hide].At[0], spots[hide].At[1]).Select(v => v.ToString("0")))); }
                        else if (!Bad(mine, me.Lift ?? 0, 2, true) && !Bad(mine, me.Lift ?? 0, 6, true)) { doing = "waits"; tale.Add(second + "s@" + at + " lies down"); }
                    }
                    else if (at >= end) doing = "waits";
                }
                else if (second >= start && doing == "waits")
                {
                    if (at < 14) { doing = "walks"; end = 14; }
                    else if (world.Time - near > 8 && Clears(at, 0)) { doing = "walks"; end = Cover(at); tale.Add(second + "s@" + at + " goes"); }
                    else waits++;
                    // (he lies in the open and it comes on toward him: then elsewhere, if there is anywhere)
                    if (doing == "waits" && at >= 14 && !Under(mine, me.Lift ?? 0) && Bad(mine, me.Lift ?? 0, 5, true) && Nearest(mine) is int other && other >= 0) { hide = other; doing = "hides"; round = !spots[hide].Hole && Free(mine, spots[hide].At); tale.Add(second + "s@" + at + " hides after all"); }
                }
                else if (doing == "lies") { if (world.Time - near > 8 && Clears(spots[hide].Base, 6)) { doing = "comes"; round = !spots[hide].Hole && Free(mine, spots[spots[hide].Base].At); } else waits++; }
                tried = doing == "hides" || doing == "comes" ? tried + 1 : 0;
                if (tried > (spots[Math.Max(0, hide)].Hole ? 70 : 25)) { shut.Add(spots[hide].At); at = spots[hide].Base; doing = "waits"; tried = 0; }
                if (walker.Stuck != null && again++ < 8)
                {
                    for (int k = 0; k < 4; k++) { double turned = (again * 3 + k * 2) * Math.PI / 4; Hacs.Sim.Engine.Sim.Advance(world, 2, (w, dt) => { think(w, dt); me.Move = 1; me.Walking = true; me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(turned) * 3, 0, me.X[P.Pelvis * 3 + 2] + Math.Sin(turned) * 3 }; }); second += 2; }
                    walker.Stuck = null; walker.Left = double.NaN; walker.Nearer = world.Time;
                }
                if (walker.Stuck != null) break;
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    if (doing == "walks") { walker.Step(w, dt, me, legs, true); return; }
                    walker.Nearer = w.Time; walker.Left = double.NaN;
                    if (doing == "waits" || doing == "lies")
                    {
                        if (me.Crawling != true && me.State == "up" && (me.Lift ?? 0) < 0.3) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                        me.Move = 0; me.GoTo = null; return;
                    }
                    double[] goal = doing == "hides" ? spots[hide].At : spots[spots[hide].Base].At;
                    if (!round && spots[hide].Via != null) { if (Apart(Mine(), spots[hide].Via) < 0.6) round = true; else goal = spots[hide].Via; }
                    double far = Apart(Mine(), goal);
                    // (through the hole on his hands and knees; else on his feet till he is at it, and down)
                    bool creeps = spots[hide].Hole && (doing == "hides" ? round : !round) || far < 1.2 && world.Time - near < 2;
                    if (creeps && me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                    else if (!creeps && me.Crawling == true && far > 0.9 && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    if (goal != spots[hide].Via && far < (doing == "hides" ? 0.35 : 0.6)) { if (doing == "comes") { at = spots[hide].Base; doing = "waits"; } else doing = "lies"; return; }
                    me.Walking = true; me.Move = 1; me.GoTo = new[] { goal[0], 0, goal[1] };
                });
                if (lost == null && stage.Minds.Log.LastOrDefault(l => l.Contains(">alert")) is string saw)
                {
                    lost = saw + " at " + Where(me) + " " + doing;
                    if (doing == "lies") shut.Add(spots[hide].At); else if (doing == "waits" && at >= 14) shut.Add(Mine());
                }
            }
            return ((at >= way - 1 || walker.Next >= legs.Count) && me.State == "up" ? "THROUGH" : "caught") + " at " + world.Time.ToString("0") + " s, " + at + " of " + way + ", at " + Where(me) + ", " + me.State + ", waited " + waits + " s" + (lost != null ? "; " + lost : "") + (walker.Stuck != null ? " STUCK " + walker.Stuck : "") + " | " + string.Join(" ", tale.Skip(Math.Max(0, tale.Count - 6)));
        }

        private delegate bool Clear_(int from, int t, out int hide, out int end);

        private static string Watched(string rest, uint seed, int start, List<Point> legs, int first, List<Spot> spots, int way, Clear_ clears, Func<int, int> side, int till, Func<int, int, bool> between)
        {
            (StoryRun run, StoryStage stage, StoryLevel level) = Woken(rest, seed, Counted);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            var walker = new Walker { Next = first };
            int at = 0, end = 0, hide = -1, waits = 0, again = 0;
            bool round = false;
            int tried = 0;
            var shut = new HashSet<int>();
            string doing = "waits", lost = null;
            var tale = new List<string>();
            for (int second = 0; second < till && me.State != "out" && at < way - 1 && walker.Next < legs.Count; second++)
            {
                int t = second;
                double[] mine = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
                if (doing == "walks") for (int i = at, until = Math.Min(way - 1, at + 6); i <= until; i++) if (spots[i].Point <= walker.Next && Apart(mine, spots[i].At) < Apart(mine, spots[at].At) + 0.05) at = i;
                if (t >= start && doing == "waits")
                {
                    // (the first steps out of the cellar are under its roof: they are always his)
                    if (at < 14 || clears(at, t, out hide, out end) && !shut.Contains(hide)) { doing = "walks"; if (at < 14) { end = Math.Min(way - 1, 14); hide = -1; } tale.Add(t + "s@" + at + ">" + end + (hide >= 0 ? "h" : "")); } else waits++;
                }
                else if (doing == "walks" && at >= end) doing = hide >= 0 ? "hides" : "waits";
                // (he does not get in there, whatever it looked like: back, and not again)
                tried = doing == "hides" ? tried + 1 : 0;
                if (tried > 25) { shut.Add(hide); doing = "comes"; round = false; tale.Add("NOT IN " + string.Join(",", StorySpace.Plan(spots[hide].At[0], spots[hide].At[1]).Select(v => v.ToString("0.0")))); }
                else if (doing == "lies") { if (between(hide, t) && clears(spots[hide].Base, t + side(hide), out int then, out int on)) { doing = "comes"; tale.Add(t + "s out"); } else waits++; }
                if (walker.Stuck != null && again++ < 8)
                {
                    for (int k = 0; k < 4; k++) { double turned = (again * 3 + k * 2) * Math.PI / 4; Hacs.Sim.Engine.Sim.Advance(world, 2, (w, dt) => { think(w, dt); me.Move = 1; me.Walking = true; me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(turned) * 3, 0, me.X[P.Pelvis * 3 + 2] + Math.Sin(turned) * 3 }; }); second += 2; }
                    walker.Stuck = null; walker.Left = double.NaN; walker.Nearer = world.Time;
                }
                if (walker.Stuck != null) break;
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    if (doing == "walks") { walker.Step(w, dt, me, legs, true); return; }
                    walker.Nearer = w.Time; walker.Left = double.NaN;
                    if (doing == "waits" || doing == "lies")
                    {
                        if (me.Crawling != true && me.State == "up" && spots[at].Floor < 0.3) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                        me.Move = 0; me.GoTo = null; return;
                    }
                    Spot goal = doing == "hides" ? spots[hide] : spots[spots[hide].Base];
                    if (spots[hide].Via != null && !round) { if (Apart(new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, spots[hide].Via) < 0.6) round = true; else goal = new Spot { At = spots[hide].Via }; }
                    double far = Apart(new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, goal.At);
                    if (me.Crawling == true && far > 0.9 && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    if (far < (doing == "hides" ? 0.35 : 0.6)) { if (goal.At == spots[hide].Via) return; round = false; if (doing == "comes") { at = spots[hide].Base; doing = "waits"; } else doing = "lies"; return; }
                    me.Walking = true; me.Move = 1; me.GoTo = new[] { goal.At[0], 0, goal.At[1] };
                });
                if (lost == null && stage.Minds.Log.LastOrDefault(l => l.Contains(">alert")) is string saw) lost = saw + " at " + Where(me) + " " + doing;
            }
            return ((at >= way - 1 || walker.Next >= legs.Count) && me.State == "up" ? "THROUGH" : "caught") + " at " + world.Time.ToString("0") + " s, " + at + " of " + way + ", at " + Where(me) + ", " + me.State + ", waited " + waits + " s" + (lost != null ? "; " + lost : "") + (walker.Stuck != null ? " STUCK " + walker.Stuck : "") + " | " + string.Join(" ", tale.Skip(Math.Max(0, tale.Count - 9)));
        }

        private static double Apart(double[] p, double[] q) => Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]));

        private static string Walked(string name, string rest, uint seed, int start, List<Point> legs, int first, List<Spot> spots, int way, bool[,] can, Func<int, int, bool> walks, Func<int, int, bool> lies, Func<int, int> side, int till, Dictionary<(int, int), double[]> was, Func<int, int, bool> between)
        {
            (StoryRun run, StoryStage stage, StoryLevel level) = Woken(rest, seed, Counted);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            int at = 0, hid = -1, waits = 0, off = 0, again = 0;
            double stuck = 0;
            var walker = new Walker { Next = first };
            bool back = false;
            string round = null;
            string lost = null, woke = Where(me) + " yaw " + me.Yaw.ToString("0.0");
            var tale = new List<string>();
            for (int second = 0; second < till && me.State != "out" && at < way - 1 && stuck < 30; second++)
            {
                int t = second;
                // (each second anew, from where he in fact is; on his feet and hands as the walker of every other way goes)
                bool go = false;
                if (t >= start && hid < 0)
                {
                    double[] mine = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
                    for (int i = at, until = Math.Min(way - 1, at + 6); i <= until; i++) if (spots[i].Point <= walker.Next && Apart(mine, spots[i].At) < Apart(mine, spots[at].At) + 0.05) at = i;
                    if (walker.Next >= legs.Count) { at = way - 1; break; }
                    if (walks(at + 1, t + 1) && can[at + 1, t + 1]) go = true;
                    else if (!(can[at, t + 1] && (spots[at].Low || spots[at].Point <= first + 1 ? lies(at, t) : walks(at, t))) || !can[at, Math.Min(till, t + 6)])
                        for (int h = way; h < spots.Count; h++) if (spots[h].Hide && Math.Abs(spots[h].Base - at) <= 1 && t + side(h) <= till && lies(h, t + side(h)) && can[h, t + side(h)] && between(h, t)) { hid = h; back = false; tale.Add(t + " s behind something at " + string.Join(",", StorySpace.Plan(spots[h].At[0], spots[h].At[1]).Select(v => v.ToString("0.0")))); break; }
                    if (!go && hid < 0) { waits++; if (!can[at, Math.Min(till, t + 1)]) { off++; go = true; } }
                    // (wedged against the cellar's steps: he wriggles, as anybody does, back and to either side, and goes on from where he then is)
                    if (walker.Stuck != null && at < 12 && again++ < 6)
                    {
                        for (int k = 0; k < 4; k++) { double turned = (again * 3 + k * 2) * Math.PI / 4; Hacs.Sim.Engine.Sim.Advance(world, 2, (w, dt) => { think(w, dt); me.Move = 1; me.Walking = true; me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(turned) * 3, 0, me.X[P.Pelvis * 3 + 2] + Math.Sin(turned) * 3 }; }); second += 2; }
                        walker.Stuck = null; walker.Next = Enumerable.Range(0, 8).OrderBy(i => Apart(new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, legs[i].At) + Math.Abs(legs[i].Floor - (me.Lift ?? 0)) * 2).First(); walker.Left = double.NaN; walker.Nearer = world.Time; }
                    stuck = walker.Stuck != null ? 30 : 0;
                }
                else if (hid >= 0 && !back && t + side(hid) <= till && between(hid, t) && can[spots[hid].Base, t + side(hid)] && walks(spots[hid].Base, t + side(hid)) && !(lies(hid, t) && can[hid, Math.Min(till, t + 1)] && !Enumerable.Range(1, 12).All(d => walks(spots[hid].Base, Math.Min(till, t + side(hid) + d))))) back = true;
                Spot goal = hid < 0 ? null : back ? spots[spots[hid].Base] : spots[hid];
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    if (w.Time < start) { me.Move = 0; me.GoTo = null; walker.Nearer = w.Time; return; }
                    if (goal == null) { walker.Step(w, dt, me, legs, go); return; }
                    Spot hidden = spots[hid];
                    if (hidden.Via != null && round != back + "" + hid) { if (Apart(new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, hidden.Via) < 0.6) round = back + "" + hid; else { walker.Nearer = w.Time; walker.Left = double.NaN; if (me.Crawling == true) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me); me.Walking = true; me.Move = 1; me.GoTo = new[] { hidden.Via[0], 0, hidden.Via[1] }; return; } }
                    double far = Apart(new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, goal.At);
                    walker.Nearer = w.Time; walker.Left = double.NaN;
                    if (!back && far < 0.9) { if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); } }
                    else if (me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    if (back && far < 0.5) { at = spots[hid].Base; hid = -1; back = false; goal = null; return; }
                    if (!back && far < 0.35) { me.Move = 0; me.GoTo = null; return; }
                    me.Walking = true; me.Move = 1; me.GoTo = new[] { goal.At[0], 0, goal.At[1] };
                });
                if (lost == null && stage.Minds.Log.LastOrDefault(l => l.Contains(">alert")) is string saw) 
                {
                    int f = stage.Place.Men.FindIndex(m => saw.Contains(" " + m.Id + " ")) + 1, now = (int)Math.Round(world.Time);
                    double[] mine = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
                    lost = saw + " at " + Where(me) + ", " + Apart(mine, new[] { world.Fighters[f].X[P.Pelvis * 3], world.Fighters[f].X[P.Pelvis * 3 + 2] }).ToString("0.0") + " m off; in the night as learnt " + (was.ContainsKey((f, now)) ? Apart(mine, was[(f, now)]).ToString("0.0") : "?") + " m; plan: walk " + walks(at, t) + "/" + walks(at, t + 1) + " spot " + string.Join(",", StorySpace.Plan(spots[at].At[0], spots[at].At[1]).Select(v => v.ToString("0.0")));
                }
            }
            // (wedged: is he caught there, whichever way he tries, or is it the walker?)
            if (walker.Stuck != null)
            {
                string tries = "";
                for (int k = 0; k < 8; k++)
                {
                    double[] was_ = { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] };
                    double cos = Math.Cos(k * Math.PI / 4), sin = Math.Sin(k * Math.PI / 4);
                    Hacs.Sim.Engine.Sim.Advance(world, 5, (w, dt) => { think(w, dt); me.Move = 1; me.Walking = true; me.GoTo = new[] { me.X[P.Pelvis * 3] + cos * 3, 0, me.X[P.Pelvis * 3 + 2] + sin * 3 }; });
                    tries += " " + k * 45 + ":" + Apart(was_, new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }).ToString("0.0");
                }
                walker.Stuck += "; tried" + tries + ", now " + Where(me) + " " + me.State + " low " + me.CrawlRest.ToString("0.0") + " legs broken " + Hacs.Sim.Physics.IntentFns.LegBroken(world, me) + " " + Last(world);
            }
            bool through = at >= way - 1 && me.State == "up";
            return (through ? "THROUGH" : "caught") + " woke " + woke + " at " + world.Time.ToString("0") + " s, " + at + " of " + way + ", at " + Where(me) + ", " + me.State + ", waited " + waits + " s, off his plan " + off + " s, chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00") + (lost != null ? "; " + lost : "") + (walker.Stuck != null ? " STUCK " + walker.Stuck : "") + " | " + string.Join(" | ", tale.Take(8));
        }

        // One careful man on one way: he acts on what he sees and hears from where he is, a breath after he notices it. He hides from whom he sees coming, chooses again when that place lies in the man's sight, goes
        // on before him where there is none, and lies still for whom he only hears. He may choose badly.
        private static (bool Through, bool Quiet, int Most, string Tale, double[] Died, int Seen, int Away) Careful(string name, uint seed, double from, bool ears, double[] died = null, double until = double.NaN, bool waits = true)
        {
            string who = Counted;
            StoryRun run = Night(who, seed, false, out StoryStage stage, out StoryLevel level);
            DataFolder content = DataFolder.Content();
            (string rest, List<Point> legs) = Stretch(content, name);
            // (a long straight leg by steps of four metres: he decides anew at each, as a man does)
            var points = new List<Point>();
            foreach (Point p in legs)
            {
                Point was = points.Count > 0 ? points[points.Count - 1] : null;
                double far = was == null ? 0 : Math.Sqrt(Math.Pow(p.At[0] - was.At[0], 2) + Math.Pow(p.At[1] - was.At[1], 2));
                for (int k = 1, parts = was != null && Math.Abs(was.Floor - p.Floor) < 0.05 && StorySpace.Plan(p.At[0], p.At[1])[1] < 180 ? (int)Math.Ceiling(far / 4) : 1; k < parts; k++)
                    points.Add(new Point { At = new[] { was.At[0] + (p.At[0] - was.At[0]) * k / parts, was.At[1] + (p.At[1] - was.At[1]) * k / parts }, Low = p.Low, Floor = p.Floor, Plan = "on the way to " + p.Plan });
                points.Add(p);
            }
            if (rest != null)
            {
                // (as whoever died wakes there: the night made anew round him, the pairs at their next course)
                run.Facts.Fire = rest;
                run.Facts.Area = rest;
                run.Facts.Deaths = (int)seed;
                stage.Make(run.Facts, stage.FireAt(rest), (int)seed * 7919);
            }
            if (Environment.GetEnvironmentVariable("HACS_READS") is string reads) foreach (StoryMind m in stage.Minds.Minds) if (m.Tracker != null) m.Tracker.Reads = double.Parse(reads, System.Globalization.CultureInfo.InvariantCulture);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var walker = new Walker();
            // (woken at a fire: from the point of the way nearest to where he lies)
            if (rest != null) walker.Next = Enumerable.Range(0, Math.Min(12, points.Count)).OrderBy(i => StoryMinds.Flat(me, points[i].At) + Math.Abs(points[i].Floor - (me.Lift ?? 0)) * 2).First();
            Walker back = null, returner = null;
            List<Point> backWay = null, returning = null;
            Point cameFrom = null;
            // (the place's hiding places, as the ground's file has them: where a man lies in each)
            var hides = new List<Point>();
            foreach (DataNode h in content.Parse("stories/lastnight/place-ground.json")["hides"].Items)
                hides.Add(new Point { At = StorySpace.Ground(h["at"][0].Number(), h["at"][1].Number()), Floor = h["y"][0].Number(), Low = true, Close = true, Plan = h["id"].Text() + " (" + h["kind"].Text() + ")" });
            // (and what stands in a yard as high as a man's knee and more: a cart, a shed, a well, a heap of wood. He lies down behind it, on whichever side)
            foreach (DataNode s in content.Parse("stories/lastnight/place-ground.json")["ground"].Items)
            {
                string id = s["id"].Text();
                if (!new[] { "-cart", "-shed", "-well", "-wood", "-boat", "-jarterrace" }.Any(k => id.Contains(k)) || s["top"].Number() < 0.7 || s["bottom"].Number() > 0.5) continue;
                for (int side = 0; side < 4; side++)
                {
                    double x = s["at"][0].Number() + (side == 0 ? 1 : side == 1 ? -1 : 0) * (s["size"][0].Number() / 2 + 0.55), z = s["at"][1].Number() + (side == 2 ? 1 : side == 3 ? -1 : 0) * (s["size"][1].Number() / 2 + 0.55);
                    double[] at = StorySpace.Ground(x, z);
                    double floor = Terrain.FloorAt(stage.World.Arena.Terrain, at[0], at[1], 1);
                    if (double.IsNaN(floor) || double.IsInfinity(floor) || floor > 0.4) continue;
                    hides.Add(new Point { At = at, Floor = floor, Low = true, Close = true, Plan = "behind " + id + " at " + x.ToString("0.0") + "," + z.ToString("0.0") });
                }
            }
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
            const double Breath = 0.7;
            double nearAt = -99;
            var bed = new Point { At = new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }, Low = true, Close = true, Floor = 0.85, Plan = "his bed" };
            Walker toBed = null;
            // (off his way he goes back as he came, step by step: his own trail since he left it, without its loops)
            var crumbs = new List<Point>();
            List<Point> Back() { var home = Enumerable.Reverse(crumbs).ToList(); if (home.Count > 0) home[home.Count - 1].Close = true; return home; }
            void Leaves() { if (cameFrom != null) return; cameFrom = new Point { At = new[] { X(me), Z(me) }, Floor = me.X[P.Pelvis * 3 + 1] - (me.Crawling == true ? 0.4 : 0.85), Low = me.Crawling == true, Plan = "where he left his way" }; crumbs.Clear(); crumbs.Add(cameFrom); }
            double[][] roams = null;
            double[] hole = null, gate = null, gateBeside = null, gatePassed = null, gateAt = null;
            bool listenGate = false;
            double nookAt = -99, crossing = 0, loudAt = -99, listenFrom = -1;
            // (how long it must have been quiet before he comes out: a pair that only stands and listens, or is in the next room, is not gone)
            // (and the one who never waits: up and on as soon as he sees nobody any more)
            double Quiet = waits ? 15 : 1;
            int slips = 0;
            int home = 0;
            double[] noticed = null, sawAt = null;
            double choseAt = -9, onUntil = -9;
            // Whether he gets along these points before that man is at any place of them: he at `mine` m/s, the other straight at it at `his`, with so many metres left between them.
            bool First(IEnumerable<double[]> way, Fighter f, double mine, double his, double left)
            {
                double fx = f.X[P.Pelvis * 3], fz = f.X[P.Pelvis * 3 + 2], gone = 0;
                double[] was = { world.Fighters[0].X[P.Pelvis * 3], world.Fighters[0].X[P.Pelvis * 3 + 2] };
                foreach (double[] to in way)
                {
                    double leg = Math.Sqrt((to[0] - was[0]) * (to[0] - was[0]) + (to[1] - was[1]) * (to[1] - was[1]));
                    for (double s = 1; s < leg + 1; s += 1)
                    {
                        double k = leg < 0.01 ? 1 : Math.Min(1, s / leg), x = was[0] + (to[0] - was[0]) * k, z = was[1] + (to[1] - was[1]) * k;
                        double his_ = Math.Sqrt((x - fx) * (x - fx) + (z - fz) * (z - fz)) - his * (gone + leg * k) / mine;
                        if (his_ < left) return false;
                    }
                    gone += leg; was = to;
                }
                return true;
            }
            // He keeps to trodden snow where some lies on his way: a step of his way over open ground is moved up to two and a half metres aside when his print shows on less of it there.
            int trod = -1, moved = 0;
            void Treads(World w)
            {
                if (trod == walker.Next || walker.Next + 1 >= points.Count) return;
                trod = walker.Next;
                Point to = points[trod], then = points[trod + 1];
                if (to.Low || to.Close || !to.Plan.StartsWith("on the way", StringComparison.Ordinal) || Math.Abs(to.Floor - (me.Lift ?? 0)) > 0.3) return;
                double ax = X(me), az = Z(me), dx = then.At[0] - ax, dz = then.At[1] - az, leg = Math.Sqrt(dx * dx + dz * dz);
                if (leg < 1) return;
                double Shows(double[] a, double[] b)
                {
                    double far = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1])), sum = 0;
                    for (double s = 0; s < far; s += 0.5) if (stage.Minds.Prints.Tells(w, a[0] + (b[0] - a[0]) * s / far, a[1] + (b[1] - a[1]) * s / far, to.Floor + 0.9)) sum += 0.5;
                    return sum + far * 0.3;
                }
                bool Free(double[] a, double[] b)
                {
                    double far = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));
                    if (far < 0.1) return true;
                    double sx = -(b[1] - a[1]) / far * 0.35, sz = (b[0] - a[0]) / far * 0.35;
                    foreach (double side in new[] { -1.0, 1 })
                        if (Terrain.RayBlocked(w.Arena.Terrain, new[] { a[0] + sx * side, a[1] + sz * side }, new[] { b[0] + sx * side, b[1] + sz * side }, to.Floor + 0.5, to.Floor + 0.5)) return false;
                    for (double s = 0.3; s < far; s += 0.3)
                        if (!(Math.Abs(Terrain.FloorAt(w.Arena.Terrain, a[0] + (b[0] - a[0]) * s / far, a[1] + (b[1] - a[1]) * s / far, to.Floor + 0.5) - to.Floor) < 0.25)) return false;
                    return true;
                }
                var here = new[] { ax, az };
                double[] best = null;
                double least = Shows(here, to.At) + Shows(to.At, then.At) - 0.5;
                for (double off = -2.5; off <= 2.5; off += 0.5)
                {
                    var at = new[] { to.At[0] - dz / leg * off, to.At[1] + dx / leg * off };
                    double shows = Shows(here, at) + Shows(at, then.At);
                    if (shows >= least || !Free(here, at) || !Free(at, then.At)) continue;
                    least = shows; best = at;
                }
                if (best == null) return;
                moved++;
                points[trod] = new Point { At = best, Floor = to.Floor, Low = to.Low, Plan = to.Plan + " on trodden snow" };
            }
            // The points between where he is on his way and another of them, in the order he goes.
            IEnumerable<double[]> Along(int next, int to)
            {
                if (to >= next) for (int i = next; i <= to; i++) yield return points[i].At;
                else for (int i = next - 1; i >= to; i--) yield return points[i].At;
            }
            // (seen: he runs. `turn`: which way along the way he knows, back or on)
            int hunts = 0, away = 0, turn = 0, run_ = -1;
            double huntedAt = -9, turnedAt = -9, huntFrom = -1;
            (double At, double Loud, bool Stops) ear = (0, 0, false);
            double still = -1, calm = 0, loudest = 0;
            var listened = new List<string>();
            var hunted = new List<string>();
            double X(Fighter f) => f.X[P.Pelvis * 3];
            double Z(Fighter f) => f.X[P.Pelvis * 3 + 2];
            for (int second = 0; second < 3000 && walker.Next < points.Count && (walker.Stuck == null || slips < 6) && blocked == null && me.State != "out" && run.Ended == null && !(StorySpace.Plan(X(me), Z(me))[1] > until); second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    int n = w.Fighters.Count;
                    // (the last of the night, every two seconds: himself and whoever is within 25 m, for whoever asks how he was seen)
                    if (w.Time - lastAt >= 2)
                    {
                        lastAt = w.Time;
                        string Of(int i)
                        {
                            Fighter f = w.Fighters[i];
                            double px = X(f), pz = Z(f), looks = Math.Atan2(-(Z(me) - pz), X(me) - px) - f.Yaw;
                            return stage.Place.Men[i - 1].Id + " " + string.Join(",", StorySpace.Plan(px, pz).Select(v => v.ToString("0"))) + " " + StoryMinds.Flat(f, new[] { X(me), Z(me) }).ToString("0") + "m " + (Math.Abs(Math.Atan2(Math.Sin(looks), Math.Cos(looks))) * 180 / Math.PI).ToString("0") + "deg"
                                + (Terrain.RayBlocked(w.Arena.Terrain, new[] { px, pz }, new[] { X(me), Z(me) }, Up(f) + 1.5, me.X[P.Pelvis * 3 + 1] + 0.3) ? "" : " OPEN");
                        }
                        last.Add(w.Time.ToString("0") + " s at " + Where(me) + (me.Crawling == true ? " low" : "") + (hidAt >= 0 ? " HID" : "") + " quiet " + (w.Time - loudAt).ToString("0") + (listenFrom > 0 ? " WAITS" : "") + (crossing > 0 ? " CROSSES" : "") + (still >= 0 ? " STILL" : "") + (cameFrom != null ? " OFF" : "") + " to " + walker.Next + " lit " + stage.Minds.LitOn(w, level, me).ToString("0.00") + ": "
                            + string.Join("; ", Enumerable.Range(1, n - 1).Where(i => !stage.Place.Men[i - 1].LiesDead && StoryMinds.Flat(w.Fighters[i], new[] { X(me), Z(me) }) < 25).Select(Of)));
                        if (last.Count > 30) last.RemoveAt(0);
                    }
                    if (past == null) { past = new double[n][]; toward = new double[n]; heardAt = new double[n]; noticed = new double[n]; sawAt = new double[n]; for (int i = 0; i < n; i++) { heardAt[i] = -100; noticed[i] = -1; sawAt[i] = -100; } }
                    List<StorySound> sounds = stage.Minds.Heard(w, 1.5);
                    List<int> sight = stage.Minds.InSight(w, level);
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
                    if (cameFrom != null)
                    {
                        int was = crumbs.FindIndex(c => StoryMinds.Flat(me, c.At) < 0.3);
                        if (was >= 0) crumbs.RemoveRange(was + 1, crumbs.Count - was - 1);
                        else if (StoryMinds.Flat(me, crumbs[crumbs.Count - 1].At) > 0.45) crumbs.Add(new Point { At = new[] { X(me), Z(me) }, Floor = me.X[P.Pelvis * 3 + 1] - (me.Crawling == true ? 0.4 : 0.85), Low = me.Crawling == true, Plan = "his own trail" });
                    }
                    // (slipped off a stair or past a corner and getting no farther: to the nearest point of his way that he can walk to on the ground he stands on, and on from there. A player gets out of every such
                    // place: NobodyIsCaughtWhereTheWalkerWas)
                    if (walker.Stuck != null && slips < 6)
                    {
                        slips++;
                        int foot = -1;
                        double least = 9;
                        for (int i = Math.Max(0, walker.Next - 12); i < Math.Min(points.Count, walker.Next + 3); i++)
                        {
                            double off_ = StoryMinds.Flat(me, points[i].At) + (i == walker.Next ? 3 : 0);
                            if (off_ >= least || off_ < 0.2 || Math.Abs(points[i].Floor - (me.Lift ?? 0)) > 0.35 || Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, points[i].At, (me.Lift ?? 0) + 0.5, points[i].Floor + 0.5)) continue;
                            least = off_; foot = i;
                        }
                        // (none straight before him, beside a stair he slid off say: round it, by one place he can walk to)
                        double[] mid = null;
                        if (foot < 0)
                        {
                            double floor0 = me.Lift ?? 0;
                            least = 12;
                            bool Open(double[] a, double[] b)
                            {
                                double far = Math.Max(0.01, Math.Sqrt(Math.Pow(b[0] - a[0], 2) + Math.Pow(b[1] - a[1], 2))), sx = -(b[1] - a[1]) / far * 0.35, sz = (b[0] - a[0]) / far * 0.35;
                                foreach (double side in new[] { -1.0, 0, 1 })
                                    if (Terrain.RayBlocked(w.Arena.Terrain, new[] { a[0] + sx * side, a[1] + sz * side }, new[] { b[0] + sx * side, b[1] + sz * side }, floor0 + 0.5, floor0 + 0.5)) return false;
                                return true;
                            }
                            for (int k = 0; k < 48; k++)
                            {
                                double r = 1 + k / 16, turned = k % 16 * Math.PI / 8;
                                var there = new[] { X(me) + Math.Cos(turned) * r, Z(me) + Math.Sin(turned) * r };
                                if (!Open(new[] { X(me), Z(me) }, there) || Math.Abs(On(w, there, floor0) - floor0) > 0.3) continue;
                                for (int i = Math.Max(0, walker.Next - 12); i < Math.Min(points.Count, walker.Next + 9); i++)
                                {
                                    double all = r + Math.Sqrt(Math.Pow(points[i].At[0] - there[0], 2) + Math.Pow(points[i].At[1] - there[1], 2));
                                    if (all >= least || Math.Abs(points[i].Floor - floor0) > 0.35 || !Open(there, points[i].At)) continue;
                                    least = all; foot = i; mid = there;
                                }
                            }
                            if (mid != null) points.Insert(foot, new Point { At = mid, Floor = floor0, Plan = "round what he slid off" });
                        }
                        if (foot >= 0) { walker.Stuck = null; walker.Next = foot; walker.Left = double.NaN; walker.Nearer = w.Time; }
                        else slips = 6;
                    }
                    // (whom he only hears, and who is inside a house he is not in himself, or is going away: a voice through a wall, or growing fainter. He takes note and goes on)
                    bool Harmless(int i)
                    {
                        if (toward != null && toward[i] < -0.2) return true;
                        Fighter f = w.Fighters[i];
                        return stage.Place.Covered.Exists(c => c.Holds(X(f), Z(f), (f.Lift ?? 0) + 1) && !c.Holds(X(me), Z(me), c.Y == null ? 0 : (c.Y[0] + c.Y[1]) / 2));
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
                        bool free = !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, new[] { X(me), Z(me) }, Up(f) + 1.5, me.X[P.Pelvis * 3 + 1] + 0.3);
                        bool moves = Math.Abs(toward[i]) > 0.2 || (past[i] != null && Math.Sqrt(Math.Pow(X(f) - past[i][0], 2) + Math.Pow(Z(f) - past[i][1], 2)) > 0.2);
                        // (a light he does not see himself he sees on what it lights: the ground three and six metres round its bearer, where that is open both to the light and to him)
                        bool glow = false;
                        if (light && !free)
                            for (int k = 0; k < 16 && !glow; k++)
                            {
                                double r = k < 8 ? 3 : 6, turn = k * Math.PI / 4;
                                double[] lit = { X(f) + Math.Cos(turn) * r, Z(f) + Math.Sin(turn) * r };
                                glow = !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, lit, Up(f) + 1.5, On(w, lit, Up(f)) + 0.3) && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, lit, me.X[P.Pelvis * 3 + 1] + 0.3, On(w, lit, Up(f)) + 0.3);
                            }
                        if (sounds.Exists(o => o.Fighter == i)) heardAt[i] = w.Time;
                        // (a man against the sky: in the picture he reads at once at 14 m, hat and spear (lane A's still of the wall's sentry, 12-25); against a wall or the ground the game's own 8 m)
                        double breast = f.X[P.Pelvis * 3 + 1] + 0.4, eyes = me.X[P.Head * 3 + 1];
                        bool sky = free && far <= 14 && breast > eyes && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, new[] { X(f) + (X(f) - X(me)) / Math.Max(0.1, far) * 30, Z(f) + (Z(f) - Z(me)) / Math.Max(0.1, far) * 30 }, breast, breast + (breast - eyes) / Math.Max(0.1, far) * 30);
                        bool seen = sight.Contains(i) || glow || sky, heard = w.Time - heardAt[i] < 3;
                        // (known: seen for a breath and more, and not lost for three seconds)
                        if (seen) { if (w.Time - sawAt[i] > 3) noticed[i] = w.Time; sawAt[i] = w.Time; }
                        bool known = w.Time - sawAt[i] < 3 && w.Time - noticed[i] >= Breath;
                        if (!known && !heard) continue;
                        if (!known && Harmless(i)) continue;
                        // (a man on the wall's walk overhead does not come his way)
                        bool level0 = Math.Abs(f.X[P.Pelvis * 3 + 1] - me.X[P.Pelvis * 3 + 1]) < 2.5 || points[Math.Min(points.Count - 1, walker.Next)].Floor > 2;
                        anybody = true;
                        if (moves && far <= 15) stirring = true;
                        // (and a man who stands and listens has not gone: whom he knows of within ten metres, seen or heard in the last eight seconds, keeps him where he is)
                        if (level0 && far <= 10) stirring = true;
                        if (level0 && far <= 10) nearAt = w.Time;
                        if (known && toward[i] > 0.4 && far < comerFar && level0) { comer = i; comerFar = far; }
                    }
                    if (near > most) { most = near; mostAt = w.Time; mostWhere = Where(me); }
                    if (anybody) { if (w.Time - lastSeenAnybody >= 40 && lastSeenAnybody > from) quiet.Add(lastSeenAnybody.ToString("0") + "-" + w.Time.ToString("0")); lastSeenAnybody = w.Time; }
                    if (walker.Next >= points.Count || run.Ended != null) return;
                    if (w.Time < from) { me.Move = 0; walker.Nearer = w.Time; return; }

                    // seen: he runs, by the way he knows, back or on, whichever sooner brings a wall between him and who comes nearest, and some way further; then he goes down in the dark and is still
                    StoryMind hunter = null;
                    double hunterFar = double.MaxValue;
                    foreach (StoryMind mind in stage.Minds.Minds)
                    {
                        if (mind.State != "alert" || w.Fighters[mind.Fighter].State != "up") continue;
                        double far = StoryMinds.Flat(w.Fighters[mind.Fighter], new[] { X(me), Z(me) });
                        if (far < hunterFar) { hunter = mind; hunterFar = far; }
                    }
                    if (hunter != null)
                    {
                        if (huntFrom < 0) { huntFrom = w.Time; hunts++; turn = 0; hunted.Add(w.Time.ToString("0") + " s " + hunter.Id + " at " + hunterFar.ToString("0") + " m"); }
                        huntedAt = w.Time;
                        hidAt = -1; back = null; backWay = null; refuge = -1; returner = null; still = -1;
                        if (w.Time - huntFrom < Breath) { me.Move = 0; return; }
                        Fighter f = w.Fighters[hunter.Fighter];
                        if (turn == 0 || (w.Time - turnedAt > 3 && hunterFar < 6))
                        {
                            // (which way: the first point on each side with a wall before it, by how far it is and whether the way there leads past him)
                            int best = 0, at = walker.Next;
                            double least = double.MaxValue;
                            foreach (int side in new[] { -1, 1 })
                            {
                                double[] was = { X(me), Z(me) };
                                double length = 0;
                                for (int i = side < 0 ? walker.Next - 1 : walker.Next; i >= 0 && i < points.Count && length < 40; i += side)
                                {
                                    length += Math.Sqrt(Math.Pow(points[i].At[0] - was[0], 2) + Math.Pow(points[i].At[1] - was[1], 2));
                                    was = points[i].At;
                                    if (!First(Along(walker.Next, i), f, 4, 5, 1.5)) break;
                                    if (Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, was, Up(f) + 1.5, points[i].Floor + 1)) { if (length < least) { least = length; best = side; at = i; } break; }
                                }
                            }
                            if (best == 0)
                            {
                                // (no wall he comes to in time: whichever way leads away from him)
                                double on = walker.Next < points.Count ? StoryMinds.Flat(f, points[Math.Min(points.Count - 1, walker.Next + 1)].At) : 0, off__ = walker.Next > 1 ? StoryMinds.Flat(f, points[walker.Next - 2].At) : 0;
                                best = on >= off__ ? 1 : -1;
                            }
                            turn = best; turnedAt = w.Time;
                            run_ = turn < 0 ? walker.Next - 1 : walker.Next;
                        }
                        while (run_ >= 0 && run_ < points.Count && StoryMinds.Flat(me, points[run_].At) < (points[run_].Low ? 0.4 : 0.8)) run_ += turn;
                        if (run_ < 0 || run_ >= points.Count) { turn = -turn; run_ = Math.Max(0, Math.Min(points.Count - 1, run_)); }
                        walker.Next = Math.Max(0, Math.Min(points.Count - 1, turn < 0 ? run_ + 1 : run_));
                        walker.Left = double.NaN; walker.Nearer = w.Time;
                        Point goal = points[run_];
                        if (goal.Low && me.Crawling != true && StoryMinds.Flat(me, goal.At) < 2) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                        else if (!goal.Low && me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                        me.GoTo = new[] { goal.At[0], 0, goal.At[1] };
                        me.Move = 1; me.Walking = false; me.Running = true; me.RunMode = true;
                        return;
                    }
                    if (huntFrom >= 0)
                    {
                        // (out of their sight: on for four seconds more, then flat and still till nobody has stirred near him for a while; after half a minute of it he has got away)
                        if (w.Time - huntedAt < 4 && run_ >= 0 && run_ < points.Count)
                        {
                            while (run_ > 0 && run_ < points.Count - 1 && StoryMinds.Flat(me, points[run_].At) < 0.8) run_ += turn;
                            walker.Next = Math.Max(0, Math.Min(points.Count - 1, turn < 0 ? run_ + 1 : run_));
                            me.GoTo = new[] { points[run_].At[0], 0, points[run_].At[1] };
                            me.Move = 1; me.Walking = false; me.Running = true; me.RunMode = true;
                            return;
                        }
                        me.Running = false; me.RunMode = false; me.Walking = true;
                        if (w.Time - huntedAt < 30)
                        {
                            if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                            me.Move = 0; me.GoTo = null; walker.Nearer = w.Time;
                            return;
                        }
                        away++;
                        hunted[hunted.Count - 1] += ", away after " + (huntedAt - huntFrom).ToString("0") + " s";
                        huntFrom = -1; turn = 0; run_ = -1; walker.Left = double.NaN; walker.Nearer = w.Time;
                    }
                    // he lies hidden, or is on his way back to where he will
                    if (hidAt >= 0 && comer >= 0 && w.Time - choseAt > 2 && comerFar > 4
                        && (stage.Place.Men[comer - 1].Lantern != null || stage.Minds.LitOn(w, level, me) > 0.1 || (comerFar < 7 && me.Crawling != true))
                        && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(w.Fighters[comer]), Z(w.Fighters[comer]) }, new[] { X(me), Z(me) }, Up(w.Fighters[comer]) + 1.5, me.X[P.Pelvis * 3 + 1] + 0.3))
                    {
                        // (his place is in the sight of a man with a light, or he himself is lit or upright: another. Flat in the dark he may as well stay)
                        rhythm.Add(hidAt.ToString("0") + " s: " + (w.Time - hidAt).ToString("0") + " s at " + hidWhere + ", in sight of " + hidFrom);
                        if (refuge >= 0) walker.Next = refuge >= walker.Next ? Math.Min(points.Count - 1, back != null && back.Next >= backWay.Count ? refuge + 1 : walker.Next + Math.Max(0, (back?.Next ?? 0) - home)) : back != null && back.Next < backWay.Count ? Math.Max(refuge + 1, walker.Next - Math.Max(0, back.Next - home)) : refuge + 1;
                        if (refuge == -2 && cameFrom != null) { returning = Back(); returner = new Walker(); }
                        hidAt = -1; back = null; backWay = null; refuge = -1; clearFor = 0;
                    }
                    if (hidAt >= 0)
                    {
                        bool there = back == null || back.Next >= backWay.Count || back.Stuck != null;
                        // (down already and the man near: he creeps there, he does not stand up before him)
                        if (!there) { back.Step(w, dt, me, backWay, true, me.Crawling == true && comer >= 0 && comerFar < 14 && !Walker.Tread(backWay, back.Next)); }
                        else
                        {
                            if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                            me.Move = 0; me.GoTo = null;
                        }
                        clearFor = comer < 0 && !stirring && w.Time - nearAt > (waits ? 8 : 1) ? clearFor + dt : 0;
                        if (clearFor >= Quiet)
                        {
                            rhythm.Add(hidAt.ToString("0") + " s: " + (w.Time - hidAt).ToString("0") + " s at " + hidWhere + " for " + hidFrom);
                            if (refuge >= 0) walker.Next = refuge >= walker.Next ? Math.Min(points.Count - 1, back != null && back.Next >= backWay.Count ? refuge + 1 : walker.Next + Math.Max(0, (back?.Next ?? 0) - home)) : back != null && back.Next < backWay.Count ? Math.Max(refuge + 1, walker.Next - Math.Max(0, back.Next - home)) : refuge + 1;
                            if (refuge == -2 && cameFrom != null) { returning = Back(); returner = new Walker(); }
                            walker.Left = double.NaN; walker.Nearer = w.Time;
                            hidAt = -1; back = null; backWay = null; refuge = -1; clearFor = 0;
                        }
                        else if (w.Time - hidAt > 300) blocked = "hidden at " + Where(me) + " from " + hidFrom + " for 300 s, and it does not pass";
                        return;
                    }
                    if (comer >= 0 && w.Time >= onUntil)
                    {
                        Fighter f = w.Fighters[comer];
                        choseAt = w.Time;
                        refuge = -1;
                        // (out of that man's sight where he is now, and where he will be if he goes on as he goes, till a wall: nobody lies down in the gap of a wall another walks along)
                        bool Hidden(double[] at, double floor)
                        {
                            var here = new[] { X(f), Z(f) };
                            for (int k = 0; k <= 16; k++)
                            {
                                double[] there = { here[0] + Math.Cos(f.Yaw) * k, here[1] - Math.Sin(f.Yaw) * k };
                                if (k > 0 && Terrain.RayBlocked(w.Arena.Terrain, here, there, Up(f) + 1.0, Up(f) + 1.0)) break;
                                if (!Terrain.RayBlocked(w.Arena.Terrain, there, at, Up(f) + 1.5, floor + 0.5)) return false;
                            }
                            return true;
                        }
                        double nearest = double.MaxValue;
                        foreach (int i in Enumerable.Range(Math.Max(0, walker.Next - 40), Math.Min(points.Count, walker.Next + 10) - Math.Max(0, walker.Next - 40)))
                        {
                            Point at = points[i];
                            double off_ = StoryMinds.Flat(me, at.At);
                            if (off_ >= nearest || !First(Along(walker.Next, i), f, at.Low ? 0.4 : 1.2, 0.8, 3)) continue;
                            if (StoryMinds.Flat(f, at.At) < 5) continue;
                            if (stage.Minds.LitAt(w, level, at.At[0], at.At[1], at.Floor + 0.5) > 0.3) continue;
                            if (!Hidden(at.At, at.Floor)) continue;
                            refuge = i; nearest = off_;
                        }
                        hidAt = w.Time; hidFrom = stage.Place.Men[comer - 1].Id + " at " + comerFar.ToString("0") + " m"; clearFor = 0;
                        // (a cellar, the underside of a hall, a dark corner of a yard within 12 m that he can walk straight to on his own level, out of that man's sight: nearer than the way back)
                        double best = refuge >= 0 ? StoryMinds.Flat(me, points[refuge].At) : double.MaxValue;
                        Point off = null;
                        foreach (Point hide in hides)
                        {
                            double far = StoryMinds.Flat(me, hide.At);
                            if (far > 12 || far >= best || Math.Abs(hide.Floor - (me.Lift ?? 0)) > 0.5 || StoryMinds.Flat(f, hide.At) < 5) continue;
                            if (stage.Minds.LitAt(w, level, hide.At[0], hide.At[1], hide.Floor + 0.5) > 0.3) continue;
                            if (Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, hide.At, 0.4, hide.Floor + 0.4)) continue;
                            if (!Hidden(hide.At, hide.Floor)) continue;
                            if (!First(new[] { hide.At }, f, 1.2, 0.8, 3)) continue;
                            best = far; off = hide;
                        }
                        // (a place under a roof near by, out of the line of its door, before anything that is hidden only as that man stands now)
                        Point inside = hides.Where(h => StoryMinds.Flat(me, h.At) < 7 && StoryMinds.Flat(me, h.At) > 0.4 && Math.Abs(h.Floor - (me.Lift ?? 0)) < 0.5 && stage.Place.Covered.Exists(c => c.Holds(h.At[0], h.At[1], h.Floor + 0.5))
                            && StoryMinds.Flat(f, h.At) > 5 && Clear(h.At) && First(new[] { h.At }, f, 0.5, 0.9, 3)).OrderBy(h => StoryMinds.Flat(me, h.At)).FirstOrDefault();
                        bool Clear(double[] to_) => !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, to_, 0.4, 0.4) || hole != null && StoryMinds.Flat(me, hole) < 1.6 && !Terrain.RayBlocked(w.Arena.Terrain, hole, to_, 0.4, 0.4);
                        // (of several places behind a thing the one with most about it: between a cart and the wall, not at its open end, where whoever has gone by has him before him)
                        double[] round = null;
                        bool Free2(double[] a, double[] b) => !Terrain.RayBlocked(w.Arena.Terrain, a, b, 0.4, 0.4);
                        // (into it by its open end, round the thing it lies behind)
                        double[] End(Point h)
                        {
                            var here = new[] { X(me), Z(me) };
                            for (int k = 0; k < 16; k++)
                            {
                                double turned = k * Math.PI / 8, r = 1.9;
                                var end = new[] { h.At[0] + Math.Cos(turned) * r, h.At[1] + Math.Sin(turned) * r };
                                if (Free2(here, end) && Free2(end, h.At) && Walls(w, end, h.Floor) < 7) return end;
                            }
                            return null;
                        }
                        if (me.Lift < 0.3 && !Covers0(me))
                        {
                            Point best_ = hides.Where(h => StoryMinds.Flat(me, h.At) < 12 && Math.Abs(h.Floor - (me.Lift ?? 0)) < 0.5 && StoryMinds.Flat(f, h.At) > 5 && First(new[] { h.At }, f, 1.0, 0.9, 3) && (Free2(new[] { X(me), Z(me) }, h.At) || End(h) != null)
                                && Walls(w, h.At, h.Floor) >= 5).OrderByDescending(h => Walls(w, h.At, h.Floor) - 0.3 * StoryMinds.Flat(me, h.At)).FirstOrDefault();
                            if (best_ != null) { off = best_; if (!Free2(new[] { X(me), Z(me) }, off.At)) round = End(off); }
                        }
                        bool Covers0(Fighter man) => stage.Place.Covered.Exists(c => c.Holds(X(man), Z(man), (man.Lift ?? 0) + 0.5));
                        if (inside != null) { off = inside; }
                        if (off != null)
                        {
                            // (there, and afterwards back to where he left his way)
                            backWay = new List<Point> { off };
                            if (round != null && off != inside) backWay.Insert(0, new Point { At = round, Floor = off.Floor, Close = true, Plan = "round to it" });
                            if (off == inside && Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, off.At, 0.4, 0.4)) backWay.Insert(0, new Point { At = hole, Floor = off.Floor, Low = true, Close = true, Plan = "back through the hole" });
                            back = new Walker();
                            Leaves();
                            refuge = -2;
                            hidWhere = off.Plan;
                        }
                        else if (refuge >= 0)
                        {
                            backWay = cameFrom != null ? Back() : new List<Point>();
                            home = backWay.Count;
                            cameFrom = null; returner = null; returning = null;
                            if (refuge >= walker.Next) for (int i = walker.Next; i < refuge; i++) backWay.Add(points[i]);
                            else for (int i = walker.Next - 1; i > refuge; i--) backWay.Add(points[i]);
                            // (into the dark place itself, not to within half a metre of it)
                            backWay.Add(new Point { At = points[refuge].At, Floor = points[refuge].Floor, Plan = points[refuge].Plan, Low = true, Close = true });
                            back = new Walker();
                            hidWhere = points[refuge].Plan;
                        }
                        else if (comerFar > 4 && StoryMinds.Flat(f, points[walker.Next].At) > comerFar + 0.5)
                        {
                            // (nowhere to hide, and his way leads away from the man: on)
                            rhythm.Add(w.Time.ToString("0") + " s: on before " + hidFrom);
                            hidAt = -1; onUntil = w.Time + 4; walker.Left = double.NaN; walker.Nearer = w.Time;
                        }
                        else { back = null; backWay = null; hidWhere = Where(me) + " (no dark place behind him: where he is)"; }
                        if (hidAt >= 0) return;
                    }
                    // (the patient man in the open, and a voice near by or steps that grow: he does not wait for them where he stands. He looks about him for a nook within some six metres, on his way or beside it,
                    // walled on most sides, and goes and lies in it. Where the man comes from he does not know, nor that he comes here.)
                    // (at the edge of his cover, before open ground: he listens till neither voice nor step has come near for a while, and then goes over without a stop, for lying down out there is the worst of it)
                    bool Covers(double[] p_, double floor_) => stage.Place.Covered.Exists(c_ => c_.Holds(p_[0], p_[1], floor_ + 0.5));
                    double over = 0;
                    bool leaves = false;
                    {
                        double[] spot = { X(me), Z(me) };
                        bool under = points[walker.Next].Low;
                        int j = walker.Next;
                        for (; j < points.Count && over < 30; j++)
                        {
                            over += Math.Sqrt(Math.Pow(points[j].At[0] - spot[0], 2) + Math.Pow(points[j].At[1] - spot[1], 2));
                            spot = points[j].At;
                            if (j > walker.Next && over > 5 && (points[j].Low || Covers(spot, points[j].Floor))) break;
                        }
                        leaves = points[walker.Next].Low && walker.Next + 1 < points.Count && !points[walker.Next + 1].Low && points[walker.Next].Floor < 0.3;
                        if (leaves) crossing = -1; else if (crossing < 0 && !under && over < 30) crossing = w.Time;
                        else if (under && crossing > 0) crossing = 0;
                    }
                    // (and at a gate, with a wall on either side and the open lane before him: he waits beside it, inside, as at a hole)
                    gate = null;
                    if (!leaves && me.Lift < 0.3 && walker.Next < points.Count && points[walker.Next].Floor < 0.3)
                    {
                        double gx = points[walker.Next].At[0] - X(me), gz = points[walker.Next].At[1] - Z(me), gl = Math.Sqrt(gx * gx + gz * gz);
                        if (gl > 0.3)
                        {
                            gx /= gl; gz /= gl;
                            for (double on = 0.6; on <= 2.2 && gate == null; on += 0.4)
                            {
                                double[] mid = { X(me) + gx * on, Z(me) + gz * on };
                                bool Side(double by) => Terrain.RayBlocked(w.Arena.Terrain, mid, new[] { mid[0] - gz * by, mid[1] + gx * by }, 1.2, 1.2);
                                // (the wall there, and none a step and a half before or behind it: a gate, not a passage)
                                double[] before = { mid[0] - gx * 1.3, mid[1] - gz * 1.3 }, after = { mid[0] + gx * 1.3, mid[1] + gz * 1.3 };
                                bool Open(double[] p_, double by) => !Terrain.RayBlocked(w.Arena.Terrain, p_, new[] { p_[0] - gz * by, p_[1] + gx * by }, 1.2, 1.2);
                                if (Side(1.9) && Side(-1.9) && Open(after, 1.9) && Open(after, -1.9) && (Open(before, 1.9) || Open(before, -1.9)) && (gatePassed == null || Math.Abs(mid[0] - gatePassed[0]) + Math.Abs(mid[1] - gatePassed[1]) > 4))
                                {
                                    gate = mid;
                                    double by = Open(before, 1.9) ? 1.6 : -1.6;
                                    gateBeside = new[] { before[0] - gz * by, before[1] + gx * by };
                                }
                            }
                        }
                    }
                    double talk = 0, tread = 0;
                    // (by where it comes from he knows who it is: the men at the market fire talk all night and do not come; whoever goes about, and is not yet gone, he counts)
                    roams ??= new double[n][];
                    for (int i = 1; i < n; i++)
                        if (roams[i] == null || StoryMinds.Flat(w.Fighters[i], new[] { roams[i][0], roams[i][1] }) > 2) roams[i] = new[] { X(w.Fighters[i]), Z(w.Fighters[i]), w.Time };
                    // (near only: the men at the market fire talk all night, sixteen metres off, and do not come. And whatever else they make: mats thrown over, a spear put in, in the yard across the lane. Who is still at it there has not gone)
                    foreach (StorySound o in sounds) if (o.Fighter > 0 && o.Fighter < n && (w.Time - roams[o.Fighter][2] < 30 || o.Kind != "talk" && Math.Sqrt(Math.Pow(o.X - X(me), 2) + Math.Pow(o.Z - Z(me), 2)) < 7) && Math.Sqrt(Math.Pow(o.X - X(me), 2) + Math.Pow(o.Z - Z(me), 2)) < 22) talk = Math.Max(talk, 25 + 20 * Math.Log10(Math.Max(1e-3, o.Reach / Math.Max(1, Math.Sqrt(Math.Pow(o.X - X(me), 2) + Math.Pow(o.Z - Z(me), 2))))));
                    foreach (StoryStep step in stage.Minds.Steps(w)) tread = Math.Max(tread, 25 - 20 * Math.Log10(Math.Max(1e-3, 1 - step.Near)));
                    if (talk > 22 || tread > 25.5 || comer >= 0 || Enumerable.Range(1, n - 1).Any(i => stage.Place.Men[i - 1].Lantern != null && toward[i] > 0.2 && w.Time - sawAt[i] < 3 && StoryMinds.Flat(w.Fighters[i], new[] { X(me), Z(me) }) < 28)) loudAt = w.Time;
                    if (waits && ears && (gate != null || listenGate || leaves && !(walker.Next > 0 && points[walker.Next - 1].Low)) && cameFrom == null && hidAt < 0 && w.Time - loudAt < 14 && (listenFrom < 0 || w.Time - listenFrom < 400))
                    {
                        if (listenFrom < 0) listenFrom = w.Time;
                        if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                        // (not in the hole itself, where whoever passes outside has him in his light: in what lies beside it, two steps off)
                        Point beside = hides.Where(h => StoryMinds.Flat(me, h.At) < 2.5 && Math.Abs(h.Floor - (me.Lift ?? 0)) < 0.3 && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(me), Z(me) }, h.At, 0.4, 0.4)).OrderBy(h => StoryMinds.Flat(me, h.At)).FirstOrDefault();
                        if (!leaves) { if (!listenGate) { listenGate = true; gateAt = gate; } beside = new Point { At = gateBeside }; }
                        if (beside != null && StoryMinds.Flat(me, beside.At) > 0.35) { me.GoTo = new[] { beside.At[0], 0, beside.At[1] }; me.Move = 1; me.Walking = true; }
                        else { me.Move = 0; me.GoTo = null; }
                        walker.Nearer = w.Time; walker.Left = double.NaN;
                        return;
                    }
                    if (listenGate) { listenGate = false; gatePassed = gateAt; listenFrom = -1; }
                    if (!leaves) listenFrom = -1;
                    // (and out in the open he never lies down for a voice or a step alone: only for a light or a man he sees)
                    bool goesOver = waits && comer < 0 && (crossing > 0 || !Covers(new[] { X(me), Z(me) }, me.Lift ?? 0));
                    if (ears && comer < 0 && !goesOver && still < 0 && w.Time >= onUntil && w.Time - nookAt > 3)
                    {
                        double voice = 0;
                        foreach (StorySound o in sounds) if (o.Kind == "talk" && !(o.Fighter > 0 && o.Fighter < n && Harmless(o.Fighter))) voice = Math.Max(voice, 25 + 20 * Math.Log10(Math.Max(1e-3, o.Reach / Math.Max(1, Math.Sqrt(Math.Pow(o.X - X(me), 2) + Math.Pow(o.Z - Z(me), 2))))));
                        bool steps = ear.Stops && w.Time - ear.At < 2;
                        // (by this hour he has learnt that there is always somebody talking: a voice in the next yard, some ten metres off in the open, sends him to a nook, one two houses away does not)
                        if ((voice > 43 || steps) && Walls(w, new[] { X(me), Z(me) }, me.Lift ?? 0) < 5)
                        {
                            nookAt = w.Time;
                            List<Point> nook = Nook(w, me, points, walker.Next, (x, z, y) => stage.Minds.LitAt(w, level, x, z, y) <= 0.3);
                            if (nook != null)
                            {
                                Leaves();
                                backWay = nook; back = new Walker(); refuge = -2;
                                hidAt = w.Time; choseAt = w.Time; clearFor = 0; hidFrom = voice > 43 ? "a voice" : "steps"; hidWhere = nook[nook.Count - 1].Plan;
                                return;
                            }
                        }
                    }
                    // (whom he only hears he lies still for; from whom he sees coming he goes away, above)
                    if (ears && comer < 0 && !goesOver)
                    {
                        // (near: as loud as a man in plates some six or seven metres off; louder: by half a decibel in two seconds, a man at a walk coming on from the edge of hearing)
                        double loud = 0;
                        foreach (StoryStep step in stage.Minds.Steps(w)) if (!(step.Fighter > 0 && step.Fighter < n && Harmless(step.Fighter))) loud = Math.Max(loud, 25 - 20 * Math.Log10(Math.Max(1e-3, 1 - step.Near)));
                        if (w.Time - ear.At >= 2) ear = (w.Time, loud, loud > 25.5 && loud > ear.Loud + 0.5 || loud > 34);
                        // (his bed is two steps behind him, and he knows how dark it is there: he does not lie down where he happens to stand)
                        if (ear.Stops && still < 0 && StoryMinds.Flat(me, bed.At) > 0.35 && StoryMinds.Flat(me, bed.At) < 2.5 && me.X[P.Pelvis * 3 + 1] > 1 && cameFrom == null) { toBed = new Walker(); walker.Next = Math.Min(walker.Next, 1); }
                        if (ear.Stops) { still = still < 0 ? w.Time : still; calm = 0; loudest = Math.Max(loudest, loud); }
                        else if (still >= 0) calm += dt;
                        if (still >= 0 && (calm >= 5 || w.Time - still > 120))
                        {
                            listened.Add(still.ToString("0") + " s: " + (w.Time - still).ToString("0") + " s, to " + loudest.ToString("0") + " dB, at " + Where(me));
                            still = -1; calm = 0; loudest = 0; ear = (w.Time, loud, false); walker.Left = double.NaN; walker.Nearer = w.Time;
                        }
                        if (still >= 0 && toBed != null && toBed.Next < 1 && toBed.Stuck == null) { toBed.Step(w, dt, me, new List<Point> { bed }, true, true); walker.Nearer = w.Time; return; }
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
                    if (points[walker.Next].Low && walker.Next > 0) hole = points[walker.Next - 1].At;
                    Treads(w);
                    Point to = points[walker.Next];
                    string sees = stage.Minds.WouldSee(w, level, run.Facts, to.At[0], to.At[1], to.Floor);
                    // (only by whom he knows of)
                    if (sees != null)
                    {
                        int by = stage.Place.Men.FindIndex(m => sees.StartsWith(m.Id + " ", StringComparison.Ordinal)) + 1;
                        if (by > 0 && !(w.Time - sawAt[by] < 3 && w.Time - noticed[by] >= Breath)) sees = null;
                    }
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
                        if (!stage.Place.Men[i - 1].LiesDead && w.Fighters[i].State != "out" && (w.Time - sawAt[i] < 3 || w.Time - heardAt[i] < 3))
                            close = StoryMinds.Flat(w.Fighters[i], new[] { X(me), Z(me) }) < 11 || StoryMinds.Flat(w.Fighters[i], to.At) < 11;
                    if (died != null && StoryMinds.Flat(me, died) < 20) close = true;
                    // (before a man who comes after him he walks while there is room, for creeping he is caught up with)
                    if (w.Time < onUntil && comerFar > 8) close = false;
                    if (close) crept += dt;
                    walker.Step(w, dt, me, points, true, close && !Walker.Tread(points, walker.Next));
                    facing = me.Yaw;
                });
            if (world.Time - lastSeenAnybody >= 40) quiet.Add(lastSeenAnybody.ToString("0") + "-" + world.Time.ToString("0"));
            bool seenByThem = stage.Minds.Log.Exists(l => l.Contains(">alert"));
            bool through = (!seenByThem || double.IsNaN(until)) && blocked == null && walker.Stuck == null && me.State == "up" && (run.Ended?.Id == who || walker.Next >= points.Count || StorySpace.Plan(X(me), Z(me))[1] > until);
            string tale = (through ? "THROUGH" : "caught") + ", " + walker.Next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s at " + Where(me) + ", " + me.State + ", most men " + most + " at " + mostAt.ToString("0") + " s, crept " + crept.ToString("0")
                + " s, chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00") + (walker.Stuck != null ? ", STUCK " + walker.Stuck : "") + (blocked != null ? ", BLOCKED " + blocked : "") + (hidAt >= 0 ? ", hidden from " + hidFrom + " since " + hidAt.ToString("0") + " s at " + hidWhere : "")
                + "\n     " + (rhythm.Count == 0 ? "no wait" : string.Join(" | ", rhythm)) + "\n     alone for 40 s and more: " + (quiet.Count == 0 ? "never" : string.Join(", ", quiet))
                + (hunted.Count == 0 ? "" : "\n     HUNTED: " + string.Join(" | ", hunted))
                + (listened.Count == 0 ? "" : "\n     lay still for steps: " + string.Join(" | ", listened));
            tale += "\n     moved to trodden snow " + moved + " times; tracker: " + string.Join(" | ", stage.Minds.Log.Where(l => l.Contains("the prints")).Take(12));
            if (!through) tale += "\n     " + string.Join(" | ", stage.Minds.Log.Where(l => l.Contains(">alert") || l.Contains("on the prints")).Take(4)) + "\n       " + string.Join("\n       ", last.Skip(Math.Max(0, last.Count - 30))) + (me.State == "up" ? "" : "\n     " + Last(world));
            return (through, quiet.Count > 0, most, tale, new[] { X(me), Z(me) }, hunts, away);
        }
    }
}
