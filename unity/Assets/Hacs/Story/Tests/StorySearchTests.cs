// The search of houses (StorySearch), sight by stance, the chase and the smoke, on a small yard made here: flat snow, one house of two rooms with a raised floor to
// crawl under, a heap of straw and a pit with a lid; a pair with a torch and a spear; a samurai at the far end.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StorySearchTests
    {
        // The house stands x 0 to 10, z 0 to 6, its door in the west wall at z 3; a wall with a way through it at x 5. North of it a raised floor (z 6 to 8, 0.75 m up).
        private const string LevelText = "{\"version\":1,\"kind\":\"story-level\",\"id\":\"snow\",\"settings\":{\"start\":\"yard\",\"start_tide\":\"none\",\"player\":\"pyFather\",\"rest_moves\":[]},\"tides\":[\"none\"],"
            + "\"areas\":[{\"id\":\"yard\",\"lit\":0,\"fire\":true}],\"links\":[],\"minds\":{\"stance\":{\"run\":14,\"walk\":10,\"still\":5,\"crawl\":2},\"chase\":true,\"lamp_walls\":true,\"near\":1.2,\"range\":16,\"search\":8,\"lose\":2,\"patrol_pace\":0.7}}";

        private static string PlaceText(string more = "", string men = Pair) => "{\"version\":1,\"kind\":\"story-place\",\"id\":\"snow\",\"climate\":\"pyongyangNight\",\"ground_chill\":true,\"start\":{\"at\":[-15,0,-12],\"facing\":0},"
            + "\"areas\":{\"yard\":{\"at\":[0,0],\"size\":[80,60]}},\"ground\":["
            + "{\"kind\":\"slab\",\"at\":[0,0],\"size\":[80,60],\"top\":0,\"bottom\":-1,\"id\":\"ground\",\"style\":\"snow\"},"
            + "{\"kind\":\"wall\",\"at\":[0,1.2],\"size\":[0.2,2.4],\"bottom\":0,\"top\":2.4},{\"kind\":\"wall\",\"at\":[0,4.8],\"size\":[0.2,2.4],\"bottom\":0,\"top\":2.4},"
            + "{\"kind\":\"wall\",\"at\":[10,3],\"size\":[0.2,6],\"bottom\":0,\"top\":2.4},{\"kind\":\"wall\",\"at\":[5,0],\"size\":[10,0.2],\"bottom\":0,\"top\":2.4},{\"kind\":\"wall\",\"at\":[5,6],\"size\":[10,0.2],\"bottom\":0,\"top\":2.4},"
            + "{\"kind\":\"wall\",\"at\":[5,1.1],\"size\":[0.2,2.2],\"bottom\":0,\"top\":2.4},{\"kind\":\"wall\",\"at\":[5,4.9],\"size\":[0.2,2.2],\"bottom\":0,\"top\":2.4},"
            + "{\"kind\":\"slab\",\"at\":[5,7],\"size\":[10,2],\"top\":0.75,\"bottom\":0.65,\"id\":\"maru\"}],"
            + "\"searched\":[{\"id\":\"house\",\"in\":[[-3,3],[1.2,3]],\"stops\":["
            + "{\"do\":\"look\",\"at\":[2,3],\"to\":[4,5],\"seconds\":3},{\"do\":\"look\",\"at\":[6.4,3],\"to\":[8.5,1],\"seconds\":3},"
            + "{\"do\":\"spear\",\"at\":[6.4,3.6],\"by\":[7.2,3],\"to\":[9,5],\"y\":0.4,\"seconds\":3},"
            + "{\"do\":\"lift\",\"at\":[7,2.2],\"box\":{\"at\":[9,1],\"size\":[1.6,1.6],\"y\":[-1,1]},\"seconds\":3}],\"out\":[[1.2,3],[-3,3],[-3,9.4]]}],"
            + "\"searches\":[{\"id\":\"A\",\"men\":[\"a1\",\"a2\"],\"courses\":[[\"house\",[-3,16]],[[-3,16],\"house\"]],\"wakes\":{\"yard\":1}}]" + more + ",\"men\":[" + men + "]}";

        private const string Pair = "{\"id\":\"a1\",\"preset\":\"yari\",\"style\":\"torchSword\",\"post\":[-8,0,3],\"facing\":0,\"lantern\":[6,1]},{\"id\":\"a2\",\"preset\":\"yari\",\"post\":[-9.4,0,3],\"facing\":0}";

        private static StoryRun Snow(out StoryStage stage, string more = "", string men = Pair, uint seed = 1000)
        {
            StoryLevel level = StoryLevel.Of(Data.ParseJson(LevelText, "snow-level"));
            StoryPlace place = StoryPlace.Of(Data.ParseJson(PlaceText(more, men), "snow-place"));
            stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), seed);
            return StoryRun.Begin(level, stage);
        }

        private static void ThinkAll(World world, double dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, world, dt, new OrderedSet<double> { 0 });

        private static void Advance(StoryRun run, double seconds, Action each = null)
        {
            Think think = run.Stage.Thinker(run, ThinkAll);
            Hacs.Sim.Engine.Sim.Advance(run.Stage.World, seconds, (world, dt) => { each?.Invoke(); think(world, dt); });
        }

        // The player put at a place and kept there, on his belly or standing.
        private static Action Kept(StoryStage stage, double x, double z, double y, bool low)
        {
            Fighter me = stage.World.Fighters[0];
            Fighters.PlaceOnFloor(me, x, z, y, 0);
            me.Crawling = low;
            return () => { me.Crawling = low; me.Move = 0; me.GoTo = null; };
        }

        private static string Tale(StoryStage stage) => string.Join("\n", stage.Minds.Searches.SelectMany(s => s.Log).Concat(stage.Minds.Log));

        private static bool Caught(StoryStage stage) => stage.Minds.Log.Exists(l => l.Contains(">alert"));

        [Test]
        public void APairTakesTheHouseStopByStopAndGoesOnAndIsHeardBeforeItComes()
        {
            StoryRun run = Snow(out StoryStage stage);
            Action keep = Kept(stage, 8, -9, 0, true);
            double heard = double.NaN, inside = double.NaN;
            Advance(run, 75, () =>
            {
                keep();
                if (double.IsNaN(heard) && stage.Minds.Heard(stage.World).Exists(s => s.Kind == "talk")) heard = stage.World.Time;
                if (double.IsNaN(inside) && stage.Man("a1").X[P.Pelvis * 3] > 0.5) inside = stage.World.Time;
            });
            string tale = Tale(stage);
            TestContext.Out.WriteLine("night: heard at " + heard.ToString("0.0") + ", in the house at " + inside.ToString("0.0") + "\n" + tale);
            foreach (string what in new[] { "talk house", "look house", "spear house", "lift house" }) Assert.That(tale, Does.Contain(what));
            Assert.That(tale, Does.Not.Contain("stuck"));
            Assert.That(Caught(stage), Is.False, "nobody in the house, and a man on his belly in the dark outside is not seen");
            Assert.That(inside - heard, Is.GreaterThan(4), "they talk at the door before they come in");
        }

        [TestCase(9, 1, "lifted the cover off him")]
        [TestCase(9, 5, "the spear found him")]
        public void AManInTheHouseIsFoundByWhatTheyDo(double x, double z, string how)
        {
            // (behind a screen that hides him from the look: only the hand or the spear comes to him)
            string screens = ",\"smoke\":[{\"at\":[9,1],\"size\":[1.9,1.9],\"sight\":0.2},{\"at\":[9,5],\"size\":[1.9,1.9],\"sight\":0.2}]";
            StoryRun run = Snow(out StoryStage stage, screens);
            Advance(run, 60, Kept(stage, x, z, 0, true));
            string tale = Tale(stage);
            Fighter me = stage.World.Fighters[0];
            TestContext.Out.WriteLine("night: he lies at " + me.X[P.Pelvis * 3].ToString("0.0") + ", " + me.X[P.Pelvis * 3 + 1].ToString("0.00") + ", " + me.X[P.Pelvis * 3 + 2].ToString("0.0") + "; the spear at " + stage.Man("a2").X[P.Pelvis * 3].ToString("0.0") + "\n" + tale);
            Assert.That(tale, Does.Contain(how));
        }

        [Test]
        public void TheirLightFindsAManWhoLiesInTheOpenRoom()
        {
            StoryRun run = Snow(out StoryStage stage);
            Advance(run, 45, Kept(stage, 3.8, 4.6, 0, true));
            TestContext.Out.WriteLine("night: " + Tale(stage));
            Assert.That(stage.Minds.Log.Exists(l => l.Contains(">alert saw him")), Is.True);
        }

        [Test]
        public void TheCourseIsTheSeedsAndTheDeathsAndAWakingFindsThemFurtherOn()
        {
            Snow(out StoryStage stage);
            Assert.That(stage.Minds.Searches[0].Course, Is.EqualTo(0));
            StoryRun run = Snow(out stage, seed: 1001);
            Assert.That(stage.Minds.Searches[0].Course, Is.EqualTo(1), "another seed, another course");
            run.Facts.Fire = "yard";
            run.Facts.Deaths = 1;
            stage.Make(run.Facts, new double[] { 0, 0, -12 }, 1);
            Assert.That(stage.Minds.Searches[0].Course, Is.EqualTo(0), "and a death turns it");
            Assert.That(stage.Minds.Searches[0].At, Is.EqualTo(stage.Minds.Searches[0].Places[1]));
        }

        [Test]
        public void ANoiseCallsThemAwayAndTheyTakeTheHouseUpAgain()
        {
            StoryRun run = Snow(out StoryStage stage);
            Action keep = Kept(stage, 20, -20, 0, true);
            Advance(run, 14, keep);
            int at = stage.Minds.Searches[0].At;
            stage.Minds.Sound(stage.World, -3, -4, 0, 30, "a noise");
            Assert.That(stage.Minds.Of("a1").State, Is.EqualTo("search"));
            Advance(run, 30, keep);
            TestContext.Out.WriteLine("night: " + Tale(stage));
            Assert.That(stage.Minds.Of("a1").State, Is.EqualTo("patrol"));
            Assert.That(stage.Minds.Searches[0].At, Is.GreaterThanOrEqualTo(at));
            Assert.That(stage.Minds.Log.Exists(l => l.Contains("back to the search")), Is.True);
        }

        [Test]
        public void TheyStandAndListenByTheNightsSeedAndABreathHeldToTheEndBreaksOut()
        {
            string listens = PlaceText().Replace("\"wakes\":{\"yard\":1}", "\"listens\":[4,12,0.5]");
            string level = LevelText.Replace("\"search\":8", "\"search\":8,\"breath\":true");
            StoryRun Night(uint seed, out StoryStage made)
            {
                StoryLevel snow = StoryLevel.Of(Data.ParseJson(level, "snow-level"));
                made = new StoryStage(StoryFiles.Tables, snow, StoryPlace.Of(Data.ParseJson(listens, "snow-place")), StoryCast.Player(StoryFiles.Tables, snow.Settings), seed);
                return StoryRun.Begin(snow, made);
            }
            string Listenings(StoryStage s) => string.Join(" ", s.Minds.Searches[0].Stops.Select((stop, i) => stop.Do == "listen" ? i + ":" + stop.Seconds.ToString("0.0") : null).Where(x => x != null));
            var nights = new HashSet<string>();
            for (uint seed = 1000; seed < 1012; seed += 2)
            {
                Night(seed, out StoryStage one);
                Night(seed, out StoryStage two);
                nights.Add(Listenings(one));
                Assert.That(Listenings(two), Is.EqualTo(Listenings(one)), "the same night, the same waits");
            }
            TestContext.Out.WriteLine("night: he listens " + string.Join(" | ", nights));
            Assert.That(nights.Count, Is.GreaterThan(2), "other nights, other waits");
            StoryRun run = Night(1000, out StoryStage stage);
            Action keep = Kept(stage, 20, -20, 0, true);
            Advance(run, 1, keep);
            StoryBreath breath = stage.Minds.Breath;
            Assert.That(breath.Reach, Is.InRange(0.7, 2.5));
            double full = breath.Seconds, began = stage.World.Time;
            stage.Minds.HoldsBreath = true;
            Advance(run, 5, keep);
            Assert.That(breath.Held && breath.Reach == 0, Is.True, "held, nothing is heard of it");
            Advance(run, 30, keep);
            bool gasped = stage.Minds.Sounds.Last.Exists(x => x.Kind == "gasp");
            TestContext.Out.WriteLine("night: he holds it " + full.ToString("0") + " s at most; it broke out: " + gasped);
            Assert.That(gasped, Is.True);
        }

        [Test]
        public void ATrackerGoesByThePrintsAndByNothingElse()
        {
            // Prints ten metres east from (-15, -12) and then ten south; whoever made them is far off. The tracker's round crosses where they begin.
            const string tracker = "{\"id\":\"t\",\"preset\":\"yari\",\"post\":[-15,0,-18],\"facing\":0,\"tracks\":0,\"patrol\":[[-15,-18],[-15,-8]]}";
            StoryRun run = Snow(out StoryStage stage, "", Pair + "," + tracker);
            foreach (string other in new[] { "a1", "a2" }) stage.Man(other).State = "out";
            Fighter man = stage.Man("t");
            Action keep = Kept(stage, 35, 25, 0, true);
            List<double[]> prints = stage.Minds.Prints.Prints;
            for (double d = 0; d < 20; d += 0.65) prints.Add(d < 10 ? new[] { -15 + d, -12, d / 1.2 - 60 } : new[] { -5, -22 + d, d / 1.2 - 60 });
            int left = prints.Count;
            double nearest = 99;
            Advance(run, 75, () => { keep(); nearest = Math.Min(nearest, StoryMinds.Flat(man, new[] { prints[left - 1][0], prints[left - 1][1] })); });
            TestContext.Out.WriteLine("night: he tracked to " + nearest.ToString("0.0") + " m of the last print, " + left + " prints; " + string.Join(" | ", stage.Minds.Log));
            Assert.That(nearest, Is.LessThan(1.5), "along the prints, round the corner, to their end");
            Assert.That(stage.Minds.Log.Exists(l => l.Contains("on the prints")), Is.True);
            Assert.That(stage.Minds.Log.Exists(l => l.Contains("lost the prints")), Is.True);
            Assert.That(Caught(stage), Is.False);
        }

        [Test]
        public void WhoGoesBackInHisOwnStepsSendsTheTrackerToTheEndOfTheLineFirst()
        {
            // Twelve metres east and eight back in the same steps, then off the snow. (He finds the line where it begins, early: only its beginning is near his round.)
            const string tracker = "{\"id\":\"t\",\"preset\":\"yari\",\"post\":[-15,0,-18],\"facing\":0,\"tracks\":0,\"patrol\":[[-15,-18],[-15,-8]]}";
            StoryRun run = Snow(out StoryStage stage, "", Pair + "," + tracker);
            foreach (string other in new[] { "a1", "a2" }) stage.Man(other).State = "out";
            Fighter man = stage.Man("t");
            Action keep = Kept(stage, 35, 25, 0, true);
            List<double[]> prints = stage.Minds.Prints.Prints;
            for (double d = 0; d < 20; d += 0.65) prints.Add(new[] { -15 + (d < 12 ? d : 24 - d), -12, d / 1.2 - 60 });
            double turn = 99, ended = double.NaN, turned = double.NaN;
            Advance(run, 110, () =>
            {
                keep();
                double far = StoryMinds.Flat(man, new double[] { -3, -12 });
                turn = Math.Min(turn, far);
                if (far < 2.5 && double.IsNaN(turned)) turned = stage.World.Time;
                if (!double.IsNaN(turned) && double.IsNaN(ended) && StoryMinds.Flat(man, new double[] { -10.7, -12 }) < 1.5) ended = stage.World.Time;
            });
            TestContext.Out.WriteLine("night: doubled back, he came to " + turn.ToString("0.0") + " m of the turn at " + turned.ToString("0") + " s and to where the steps end at " + ended.ToString("0") + " s; " + string.Join(" | ", stage.Minds.Log));
            Assert.That(turn, Is.LessThan(2.5), "to the end of the line");
            Assert.That(ended, Is.GreaterThan(turned), "and back along it");
        }

        [Test]
        public void ThePictureKeepsAPrintInTheSnowOfTheFamilysYardAndNoneOnTheirFloor()
        {
            StoryPlace place = StoryPlace.Load(Hacs.Sim.Foundation.DataFolder.Content(), "lastnight");
            bool Keeps(double x, double z, double y) { double[] at = StorySpace.Ground(x, z); return place.KeepsPrint(at[0], at[1], y); }
            Assert.That(Keeps(20.75, 28.7, 0.85), Is.False, "the family's room");
            Assert.That(Keeps(33, 20, 0), Is.True, "the lane");
            place.Trodden.Add(new StoryBox { At = StorySpace.Ground(33, 20), Size = new double[] { 4, 4 }, Y = new[] { -1.5, 3 } });
            Assert.That(Keeps(33, 20, 0), Is.False, "trodden hard");
        }

        [Test]
        public void ThePlayerLeavesPrintsInTheSnow()
        {
            StoryRun run = Snow(out StoryStage stage, "", Pair + ",{\"id\":\"t\",\"preset\":\"yari\",\"post\":[38,0,28],\"facing\":0,\"tracks\":999}");
            Fighter me = stage.World.Fighters[0];
            Advance(run, 6, () => { me.Move = 1; me.GoTo = new double[] { -15, 0, -28 }; });
            Assert.That(stage.Minds.Prints.Prints.Count, Is.GreaterThan(4));
        }

        [Test]
        public void RunDownHeScreamsAndFallsSilentWhenHeIsLost()
        {
            string level = LevelText.Replace("\"chase\":true", "\"chase\":true,\"screams\":true");
            StoryLevel snow = StoryLevel.Of(Data.ParseJson(level, "snow-level"));
            var stage = new StoryStage(StoryFiles.Tables, snow, StoryPlace.Of(Data.ParseJson(PlaceText(), "snow-place")), StoryCast.Player(StoryFiles.Tables, snow.Settings), 1000);
            StoryRun run = StoryRun.Begin(snow, stage);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            Fighters.PlaceOnFloor(me, -12, 3, 0, Math.PI);
            Advance(run, 4, () => { me.Move = 1; me.Running = true; me.RunMode = true; me.Walking = false; me.GoTo = new double[] { -36, 0, 3 }; });
            TestContext.Out.WriteLine("night: he screams " + (stage.Minds.Scream?.Cry != null) + ", a shout " + stage.Minds.Sounds.Last.Exists(s => s.Kind == "shout") + "; " + string.Join(" | ", stage.Minds.Log.Take(6)));
            Assert.That(Caught(stage), Is.True);
            Assert.That(stage.Minds.Sounds.Last.Exists(s => s.Kind == "scream") && stage.Minds.Sounds.Last.Exists(s => s.Kind == "shout"), Is.True);
            foreach (string id in new[] { "a1", "a2" }) stage.Man(id).State = "out";
            Advance(run, 1, () => { me.Move = 1; me.GoTo = new double[] { -36, 0, 3 }; });
            Assert.That(stage.Minds.Scream.Cry, Is.Null, "nobody after him: he is silent");
        }

        private const string Black = "{\"id\":\"s1\",\"preset\":\"demonOdachi\",\"post\":[20,0,-12],\"facing\":3.14159265}";

        [Test]
        public void HeSeesByHowThePlayerCarriesHimselfAndSmokeHidesHim()
        {
            StoryRun run = Snow(out StoryStage stage, ",\"smoke\":[{\"at\":[0,-20],\"size\":[4,6],\"sight\":3}]", Pair + "," + Black);
            Fighter me = stage.World.Fighters[0], black = stage.Man("s1");
            StoryMind mind = stage.Minds.Of("s1");
            bool Sees(double apart, bool low, double speed, double z = -12)
            {
                Fighters.PlaceOnFloor(black, 5 + apart, z, 0, Math.PI);
                Fighters.PlaceOnFloor(me, 5, z, 0, 0);
                me.Crawling = low;
                stage.Minds.Speed = speed;
                bool sees = stage.Minds.Sees(stage.World, run.Level, stage.Place, run.Facts, mind);
                me.Crawling = false;
                return sees;
            }
            Assert.That(Sees(13, false, 3.2), Is.True, "running at 13 m");
            Assert.That(Sees(13, false, 1.2), Is.False, "walking at 13 m");
            Assert.That(Sees(9, false, 1.2), Is.True, "walking at 9 m");
            Assert.That(Sees(9, false, 0), Is.False, "still at 9 m");
            Assert.That(Sees(4.5, false, 0), Is.True, "still at 4.5 m");
            Assert.That(Sees(4.5, true, 0.4), Is.False, "crawling at 4.5 m");
            Assert.That(Sees(1.8, true, 0.4), Is.True, "crawling at 1.8 m");
            // (out of torchlight he makes out next to nothing in the dark; and more from second to second while he looks: the level's own glare)
            double glare = stage.Minds.Config.Glare;
            stage.Minds.Config.Glare = 0.5;
            mind.Eyes = 0.9;
            Assert.That(Sees(1.8, true, 0.4), Is.False, "crawling at 1.8 m, before one who comes out of torchlight");
            Assert.That(Sees(1.15, true, 0.4), Is.True, "but not at arm's length");
            mind.Eyes = 0.9 * Math.Exp(-30 / StoryMinds.Clears);
            Assert.That(Sees(1.8, true, 0.4), Is.True, "after half a minute of looking he finds him");
            stage.Minds.Config.Glare = glare;
            mind.Eyes = double.NaN;
            // (through 4 m of smoke in which one sees 3)
            Fighters.PlaceOnFloor(black, 3, -20, 0, Math.PI);
            Fighters.PlaceOnFloor(me, -3, -20, 0, 0);
            stage.Minds.Speed = 1.2;
            Assert.That(stage.Minds.Sees(stage.World, run.Level, stage.Place, run.Facts, mind), Is.False, "smoke between them");
        }

        // (From five distances: when the cut falls that ends it is the fight's own, a breath sooner or later.)
        [Test]
        public void SeenInTheOpenHeRunsHimDownAndCutsHimDown()
        {
            int dead = 0;
            foreach (double apart in new[] { 8.0, 8.5, 9.0, 9.5, 10.0 })
            {
                StoryRun run = Snow(out StoryStage stage, "", Pair + "," + Black);
                Fighter me = stage.World.Fighters[0], black = stage.Man("s1");
                Fighters.PlaceOnFloor(black, apart, -12, 0, Math.PI);
                Fighters.PlaceOnFloor(me, 0, -12, 0, Math.PI);
                double fastest = 0, near = double.NaN, down = double.NaN;
                double x = apart, t = 0;
                Advance(run, 40, () =>
                {
                    // (he runs for it, west, at what his body has)
                    if (me.State == "up") { me.GoTo = new double[] { -38, 0, -12 }; me.Move = 1; me.Running = true; me.RunMode = true; me.Walking = false; }
                    World world = stage.World;
                    if (world.Time > t + 0.5) { fastest = Math.Max(fastest, Math.Abs(black.X[P.Pelvis * 3] - x) / (world.Time - t)); x = black.X[P.Pelvis * 3]; t = world.Time; }
                    if (double.IsNaN(near) && Math.Abs(black.X[P.Pelvis * 3] - me.X[P.Pelvis * 3]) < 2.5) near = world.Time;
                    if (double.IsNaN(down) && me.State == "out") down = world.Time;
                });
                TestContext.Out.WriteLine("night: his fastest " + fastest.ToString("0.0") + " m/s, at him after " + near.ToString("0.0") + " s, down after " + down.ToString("0.0") + " s\n" + string.Join("\n", stage.Minds.Log));
                Assert.That(fastest, Is.GreaterThan(3), "a run, not the fight's guarded walk");
                Assert.That(near, Is.LessThan(20));
                if (me.State == "out") dead++;
                else Assert.That(me.State, Is.Not.EqualTo("up"), "nobody who is caught walks away");
            }
            Assert.That(dead, Is.GreaterThanOrEqualTo(4), "being caught is death");
        }

        [Test]
        public void HowLowAFloorThePlayerCrawlsUnder([Values(0.4, 0.5, 0.6, 0.7, 0.85, 1.0, 1.2)] double high, [Values(false)] bool dug, [Values("pyFather", "pyDaughter")] string who)
        {
            string text = "{\"version\":1,\"kind\":\"story-place\",\"id\":\"snow\",\"start\":{\"at\":[-3,0,0],\"facing\":0},\"areas\":{\"yard\":{\"at\":[0,0],\"size\":[40,40]}},\"ground\":["
                + (dug ? "{\"kind\":\"slab\",\"at\":[-11,0],\"size\":[20,40],\"top\":0,\"bottom\":-1,\"style\":\"snow\"},{\"kind\":\"slab\",\"at\":[14,0],\"size\":[20,40],\"top\":0,\"bottom\":-1,\"style\":\"snow\"},{\"kind\":\"slab\",\"at\":[1.5,0],\"size\":[5,40],\"top\":-0.4,\"bottom\":-1},"
                    : "{\"kind\":\"slab\",\"at\":[0,0],\"size\":[40,40],\"top\":0,\"bottom\":-1,\"id\":\"ground\",\"style\":\"snow\"},")
                + "{\"kind\":\"slab\",\"at\":[2,0],\"size\":[4,3],\"top\":" + (high + 0.1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"bottom\":" + high.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"id\":\"maru\"}" + "]}";
            StoryLevel level = StoryLevel.Of(Data.ParseJson(LevelText.Replace("pyFather", who), "snow-level"));
            var stage = new StoryStage(StoryFiles.Tables, level, StoryPlace.Of(Data.ParseJson(text, "low-place")), StoryCast.Player(StoryFiles.Tables, level.Settings), 5);
            StoryRun run = StoryRun.Begin(level, stage);
            Fighter me = stage.World.Fighters[0];
            double top = 0, free = 0, wide = 0, through = double.NaN;
            Advance(run, 60, () =>
            {
                me.Crawling = true;
                me.Walking = false;
                me.GoTo = new double[] { 9, 0, 0 };
                me.Move = 1;
                double x = me.X[P.Pelvis * 3];
                if (x > -2 && x < -1.2) for (int i = 0; i * 3 + 1 < me.X.Length; i++) { free = Math.Max(free, me.X[i * 3 + 1] + me.Radius[i]); wide = Math.Max(wide, Math.Abs(me.X[i * 3 + 2] - me.X[P.Pelvis * 3 + 2]) + me.Radius[i]); }
                if (x > 0.5 && x < 3.5) for (int i = 0; i * 3 + 1 < me.X.Length; i++) top = Math.Max(top, me.X[i * 3 + 1]);
                if (x > 5 && double.IsNaN(through)) through = stage.World.Time;
            });
            TestContext.Out.WriteLine("night: under " + high + (dug ? " and the ground dug out 0.4 from a metre before it, " : ", ") + who + ": x " + me.X[P.Pelvis * 3].ToString("0.0") + ", hips " + me.X[P.Pelvis * 3 + 1].ToString("0.00") + ", by his shape " + Roots.CrawlHeight(stage.World, me, 0).ToString("0.00") + " on his knees and " + Roots.CrawlHeight(stage.World, me, 1).ToString("0.00") + " flat" + ", crawling freely he is " + free.ToString("0.00") + " high and " + (wide * 2).ToString("0.00") + " wide, highest middle under it " + top.ToString("0.00") + ", through after " + through.ToString("0.0") + " s, " + me.State);
            Assert.That(me.State, Is.EqualTo("up"), "a low floor's edge stops him, it does not hurt him");
            if (high >= 0.69) Assert.That(through, Is.LessThan(60), "he creeps through");
            else Assert.That(top, Is.LessThan(high), "and he is not lifted onto it");
        }
    }
}
