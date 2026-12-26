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
        public void ACarefulManComesThroughAStretchAboutFourTimesInFive([Values("bed to cellar", "cellar to pavilion, houses", "cellar to pavilion, lanes", "cellar to pavilion, roof", "pavilion to far bank", "bed to far bank by the wall")] string name, [Values(true, false)] bool ears)
        {
            int through = 0, of = 0, dull = 0, most = 0, second = 0, hunts = 0, away = 0;
            var lines = new List<string>();
            // (47 s after the beginning, with the pair at the gate, nobody comes out of the house: that is the first five minutes' own test, not this one)
            foreach (uint seed in new[] { 1u, 2u, 3u })
                foreach (double from in name.StartsWith("bed") ? new[] { 13.0, 30, 110, 140 } : new[] { 5.0, 30, 60, 90 })
                {
                    var one = Careful(name, seed, from, ears);
                    of++;
                    hunts += one.Seen; away += one.Away;
                    if (one.Through) through++;
                    // (and once more, by one who has learned: he creeps the last twenty metres before the spot where he died)
                    else
                    {
                        var again = Careful(name, seed, from, ears, one.Died);
                        if (again.Through) second++;
                        hunts += again.Seen; away += again.Away;
                        most = Math.Max(most, again.Most);
                        one.Tale += "\n     AGAIN: " + again.Tale;
                    }
                    if (!one.Quiet) dull++;
                    most = Math.Max(most, one.Most);
                    lines.Add("night " + seed + " from " + from.ToString("0") + " s: " + one.Tale);
                }
            TestContext.Out.WriteLine("share: " + name + (ears ? "" : " DEAF TO STEPS") + ": " + through + " of " + of + " at the first try, " + (through + second) + " by the second; seen " + hunts + " times and got away " + away + "; most men within 40 m " + most + "\n  " + string.Join("\n  ", lines));
            if (!ears) return;
            Assert.That(most, Is.LessThanOrEqualTo(18), "never more than eighteen men within forty metres");
            Assert.That(through / (double)of, Is.GreaterThanOrEqualTo(0.5), "a careful man comes through more often than not");
        }

        // The first five minutes alone: from the bed to the lane beyond the town's wall, unseen.
        [Test]
        public void ACarefulManLeavesTheHouseUnseenAboutFourTimesInFive([Values(true, false)] bool ears)
        {
            int through = 0, of = 0;
            var lines = new List<string>();
            foreach (uint seed in new[] { 1u, 2u, 3u })
                foreach (double from in new[] { 13.0, 30, 47, 110, 140 })
                {
                    var one = Careful("bed to far bank by the wall", seed, from, ears, null, 41);
                    of++;
                    if (one.Through) through++;
                    lines.Add("night " + seed + " from " + from.ToString("0") + " s: " + one.Tale);
                }
            TestContext.Out.WriteLine("share: THE HOUSE" + (ears ? "" : " DEAF TO STEPS") + ": " + through + " of " + of + "\n  " + string.Join("\n  ", lines));
            if (ears) Assert.That(through / (double)of, Is.InRange(0.6, 0.95), "neither unfair nor dull");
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

        // One careful man on one way: he acts on what he sees and hears from where he is, a breath after he notices it. He hides from whom he sees coming, chooses again when that place lies in the man's sight, goes
        // on before him where there is none, and lies still for whom he only hears. He may choose badly.
        private static (bool Through, bool Quiet, int Most, string Tale, double[] Died, int Seen, int Away) Careful(string name, uint seed, double from, bool ears, double[] died = null, double until = double.NaN)
        {
            const string who = "father";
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
            const double Breath = 0.7;
            double nearAt = -99;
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
            for (int second = 0; second < 3000 && walker.Next < points.Count && walker.Stuck == null && blocked == null && me.State != "out" && run.Ended == null && !(StorySpace.Plan(X(me), Z(me))[1] > until); second++)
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
                                + (Terrain.RayBlocked(w.Arena.Terrain, new[] { px, pz }, new[] { X(me), Z(me) }, 1.5, me.X[P.Pelvis * 3 + 1] + 0.3) ? "" : " OPEN");
                        }
                        last.Add(w.Time.ToString("0") + " s at " + Where(me) + (me.Crawling == true ? " low" : "") + (hidAt >= 0 ? " HID" : "") + " to " + walker.Next + " lit " + stage.Minds.LitOn(w, level, me).ToString("0.00") + ": "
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
                        // (a man against the sky: in the picture he reads at once at 14 m, hat and spear (lane A's still of the wall's sentry, 12-25); against a wall or the ground the game's own 8 m)
                        double breast = f.X[P.Pelvis * 3 + 1] + 0.4, eyes = me.X[P.Head * 3 + 1];
                        bool sky = free && far <= 14 && breast > eyes && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, new[] { X(f) + (X(f) - X(me)) / Math.Max(0.1, far) * 30, Z(f) + (Z(f) - Z(me)) / Math.Max(0.1, far) * 30 }, breast, breast + (breast - eyes) / Math.Max(0.1, far) * 30);
                        bool seen = sight.Contains(i) || glow || sky, heard = w.Time - heardAt[i] < 3;
                        // (known: seen for a breath and more, and not lost for three seconds)
                        if (seen) { if (w.Time - sawAt[i] > 3) noticed[i] = w.Time; sawAt[i] = w.Time; }
                        bool known = w.Time - sawAt[i] < 3 && w.Time - noticed[i] >= Breath;
                        if (!known && !heard) continue;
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
                                    if (Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, was, 1.5, points[i].Floor + 1)) { if (length < least) { least = length; best = side; at = i; } break; }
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
                        && !Terrain.RayBlocked(w.Arena.Terrain, new[] { X(w.Fighters[comer]), Z(w.Fighters[comer]) }, new[] { X(me), Z(me) }, 1.5, me.X[P.Pelvis * 3 + 1] + 0.3))
                    {
                        // (his place is in the sight of a man with a light, or he himself is lit or upright: another. Flat in the dark he may as well stay)
                        rhythm.Add(hidAt.ToString("0") + " s: " + (w.Time - hidAt).ToString("0") + " s at " + hidWhere + ", in sight of " + hidFrom);
                        if (refuge >= 0) walker.Next = refuge >= walker.Next ? Math.Min(points.Count - 1, back != null && back.Next >= backWay.Count ? refuge + 1 : walker.Next + (back?.Next ?? 0)) : back != null && back.Next < backWay.Count ? Math.Max(refuge + 1, walker.Next - back.Next) : refuge + 1;
                        if (refuge == -2 && cameFrom != null) { returning = new List<Point> { cameFrom }; returner = new Walker(); }
                        hidAt = -1; back = null; backWay = null; refuge = -1; clearFor = 0;
                    }
                    if (hidAt >= 0)
                    {
                        bool there = back == null || back.Next >= backWay.Count || back.Stuck != null;
                        if (!there) { back.Step(w, dt, me, backWay, true); }
                        else
                        {
                            if (me.Crawling != true && me.State == "up") { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                            me.Move = 0; me.GoTo = null;
                        }
                        clearFor = comer < 0 && !stirring && w.Time - nearAt > 8 ? clearFor + dt : 0;
                        if (clearFor >= 5)
                        {
                            rhythm.Add(hidAt.ToString("0") + " s: " + (w.Time - hidAt).ToString("0") + " s at " + hidWhere + " for " + hidFrom);
                            if (refuge >= 0) walker.Next = refuge >= walker.Next ? Math.Min(points.Count - 1, back != null && back.Next >= backWay.Count ? refuge + 1 : walker.Next + (back?.Next ?? 0)) : back != null && back.Next < backWay.Count ? Math.Max(refuge + 1, walker.Next - back.Next) : refuge + 1;
                            if (refuge == -2 && cameFrom != null) { returning = new List<Point> { cameFrom }; returner = new Walker(); }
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
                        double nearest = double.MaxValue;
                        foreach (int i in Enumerable.Range(Math.Max(0, walker.Next - 40), Math.Min(points.Count, walker.Next + 10) - Math.Max(0, walker.Next - 40)))
                        {
                            Point at = points[i];
                            double off_ = StoryMinds.Flat(me, at.At);
                            if (off_ >= nearest || !First(Along(walker.Next, i), f, at.Low ? 0.4 : 1.2, 0.8, 3)) continue;
                            if (StoryMinds.Flat(f, at.At) < 5) continue;
                            if (stage.Minds.LitAt(w, level, at.At[0], at.At[1], at.Floor + 0.5) > 0.3) continue;
                            if (!Terrain.RayBlocked(w.Arena.Terrain, new[] { X(f), Z(f) }, at.At, 1.5, at.Floor + 0.5)) continue;
                            refuge = i; nearest = off_;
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
                            if (!First(new[] { hide.At }, f, 1.2, 0.8, 3)) continue;
                            best = far; off = hide;
                        }
                        if (off != null)
                        {
                            // (there, and afterwards back to where he left his way)
                            backWay = new List<Point> { off };
                            back = new Walker();
                            if (returner == null || cameFrom == null) cameFrom = new Point { At = new[] { X(me), Z(me) }, Floor = off.Floor, Plan = "where he left his way" };
                            refuge = -2;
                            hidWhere = off.Plan;
                        }
                        else if (refuge >= 0)
                        {
                            backWay = new List<Point>();
                            if (refuge >= walker.Next) for (int i = walker.Next; i <= refuge; i++) backWay.Add(points[i]);
                            else for (int i = walker.Next - 1; i >= refuge; i--) backWay.Add(points[i]);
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
                    // (whom he only hears he lies still for; from whom he sees coming he goes away, above)
                    if (ears && comer < 0)
                    {
                        // (near: as loud as a man in plates some six or seven metres off; louder: by half a decibel in two seconds, a man at a walk coming on from the edge of hearing)
                        double loud = 0;
                        foreach (StoryStep step in stage.Minds.Steps(w)) loud = Math.Max(loud, 25 - 20 * Math.Log10(Math.Max(1e-3, 1 - step.Near)));
                        if (w.Time - ear.At >= 2) ear = (w.Time, loud, loud > 25.5 && loud > ear.Loud + 0.5 || loud > 34);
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
            if (!through) tale += "\n     " + string.Join(" | ", stage.Minds.Log.Where(l => l.Contains(">alert") || l.Contains("on the prints")).Take(4)) + "\n       " + string.Join("\n       ", last.Skip(Math.Max(0, last.Count - 9))) + (me.State == "up" ? "" : "\n     " + Last(world));
            return (through, quiet.Count > 0, most, tale, new[] { X(me), Z(me) }, hunts, away);
        }
    }
}
