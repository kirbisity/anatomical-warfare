using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// The castle's keys as they are used: the player walks on his own legs and the watch looks and listens all the while. The ring taken at the Sergeant's back, the bowl carried to the man in
    /// the iron, the Gate that goes up for the coat after a bell, the hidden doors behind their signs, and the cards that say what was done.
    /// </summary>
    public class StoryKeysTests
    {
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;

        private static StoryRun Night(out StoryStage stage)
        {
            stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            return StoryRun.Begin(Level, stage);
        }

        [Test]
        public void NobodyRestsWhileHeIsHuntedAndWhatTheDeadCarriedIsNotLost()
        {
            StoryRun run = Night(out StoryStage stage);
            StorySpot fire = stage.Place.Spots.Find(s => s.Kind == "rest" && s.Id == "moor");
            Fighters.PlaceOnFloor(stage.World.Fighters[0], fire.At[0] + 0.8, fire.At[1], 48, 0);
            Advance(run, 0.3);
            Assert.That(run.Context()?.Kind, Is.EqualTo(StoryMoveKind.Rest));
            stage.Minds.Rise(stage.World, "gate-1");
            Assert.That(run.Context()?.Kind, Is.Not.EqualTo(StoryMoveKind.Rest));
            // The Sergeant thrown off the rock: after a waking he lies at his post with his keys.
            run = Night(out stage);
            run.Facts.Dead.Add("sergeant");
            double[] off = StorySpace.Ground(150, 90);
            run.Facts.Fell["sergeant"] = new[] { off[0], -3, off[1] };
            run.Die();
            double[] post = stage.Place.Men.Find(m => m.Id == "sergeant").Post;
            Assert.That(Math.Abs(stage.Man("sergeant").X[P.Pelvis * 3] - post[0]) + Math.Abs(stage.Man("sergeant").X[P.Pelvis * 3 + 2] - post[2]), Is.LessThan(1.5));
            // A save whose room is no more.
            string save = run.Save().Replace("\"area\": \"" + run.Facts.Area + "\"", "\"area\": \"no_such_room\"");
            Assert.That(save, Does.Contain("no_such_room"));
            Assert.That(StoryRun.Load(Level, save, stage).Facts.Area, Is.EqualTo(Level.Settings.Start));
        }

        [Test]
        public void AManWhoRunsUpToTheShutGateIsHeardBehindItAndOneWhoComesQuietlyIsNot()
        {
            // (the gate's men stand five metres behind it; a wall would halve his step, and it did: he ran up, stood in the Fiddle Head's light and nobody came)
            foreach (bool runs in new[] { true, false })
            {
                StoryRun run = Night(out StoryStage stage);
                Fighter me = stage.World.Fighters[0];
                Put(run, 21, 22.9, 0);
                Advance(run, 0.3);
                if (runs) me.RunMode = true;
                Walk(run, 27.2, 0, runs ? 1 : 0.5, runs ? 8 : 25, () => me.X[P.Pelvis * 3] >= StorySpace.Ground(26.8, 0)[0]);
                Advance(run, 1);
                bool roused = new[] { "gate-1", "gate-2", "gate-corporal" }.Any(id => stage.Minds.Of(id).State == "search" || stage.Minds.Of(id).State == "alert");
                TestContext.Out.WriteLine((runs ? "run: " : "quiet: ") + string.Join(" | ", stage.Minds.Log));
                Assert.That(roused, Is.EqualTo(runs), runs ? "a run up the gate's stair is heard through the gate" : "a quiet step is not");
            }
        }

        [Test]
        public void OnTheHillTheTwoStandAsMenWhoWaitAndTheCaptainSaysWhatHeWantsAndWhatHeFears()
        {
            StoryRun run = Night(out StoryStage stage);
            Assert.That(run.Told.Where(t => t.Id == "start").Select(t => t.Word), Is.EqualTo(new[] { "say.begin", "say.begin_fear" }));
            Advance(run, 6);
            Fighter me = stage.World.Fighters[0], captain = stage.World.Fighters[stage.Minds.Of("captain").Fighter];
            TestContext.Out.WriteLine("at ease: he " + Hacs.Game.StageCalm.AtEase(me).ToString("0.00") + ", the captain " + Hacs.Game.StageCalm.AtEase(captain).ToString("0.00"));
            Assert.That(Hacs.Game.StageCalm.AtEase(captain), Is.GreaterThan(0.9), "the captain stands at ease beside him");
            Assert.That(Hacs.Game.StageCalm.AtEase(me), Is.GreaterThan(0.9), "nobody is after him: he stands as a man who waits, not on his guard");
        }

        [Test]
        public void APlaceWithWaterAndNoTideListedStillSaysWhereAFallenManIsComeTo()
        {
            // (a level of its own: the shared one keeps its tides for every other test)
            StoryLevel level = StoryLevel.Load(StoryFiles.Content, "dunnottar");
            var stage = new StoryStage(StoryFiles.Tables, level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage);
            Assert.That(stage.Place.Water, Is.Not.Null, "the place has water");
            double[] off = StorySpace.Ground(150, 90);
            Assert.That(stage.Reached(new[] { off[0], -3, off[1] }), Is.False, "under the tide at its lowest, or off the rock: nobody comes there");
            level.Tides.Clear();
            Assert.DoesNotThrow(() => stage.Reached(new[] { off[0], -3, off[1] }));
            double[] post = stage.Place.Men.Find(m => m.Id == "sergeant").Post;
            Assert.That(stage.Reached(new[] { post[0], post[1], post[2] }), Is.True, "a man who fell at his post is come to");
        }

        [Test]
        public void NobodyIsStoodThroughAnotherAsTheNightBegins()
        {
            StoryRun run = Night(out StoryStage stage);
            var men = stage.World.Fighters;
            var close = new List<string>();
            for (int i = 0; i < men.Count; i++)
                for (int j = i + 1; j < men.Count; j++)
                {
                    double dx = men[i].X[P.Pelvis * 3] - men[j].X[P.Pelvis * 3], dy = men[i].X[P.Pelvis * 3 + 1] - men[j].X[P.Pelvis * 3 + 1], dz = men[i].X[P.Pelvis * 3 + 2] - men[j].X[P.Pelvis * 3 + 2];
                    if (Math.Abs(dy) < 1.2 && Math.Sqrt(dx * dx + dz * dz) < 0.5) close.Add(i + " and " + j + " at " + men[i].X[P.Pelvis * 3].ToString("0.0") + ", " + men[i].X[P.Pelvis * 3 + 2].ToString("0.0"));
                }
            Assert.That(close, Is.Empty, "two men in one place stagger apart and drop what they hold");
            Advance(run, 4);
            var shaken = new List<string>();
            for (int i = 0; i < men.Count; i++) if (men[i].Stagger > 0.01) shaken.Add(i + " staggers");
            Assert.That(shaken, Is.Empty, "nobody has touched anybody yet");
        }

        private static void Advance(StoryRun run, double seconds) => Hacs.Sim.Engine.Sim.Advance(run.Stage.World, seconds, run.Stage.Thinker(run, null));

        private static void Put(StoryRun run, double east, double floor, double north, double yaw = 0)
        {
            double[] at = StorySpace.Ground(east, north);
            Fighters.PlaceOnFloor(run.Stage.World.Fighters[0], at[0], at[1], Terrain.FloorAt(run.Stage.World.Arena.Terrain, at[0], at[1], floor + 0.5), yaw);
        }

        // On his own legs to a point of the plan at a share of a full walk (0.5: the quiet step), until `there` says so or the time is over. True where it did.
        private static bool Walk(StoryRun run, double east, double north, double pace, double seconds, Func<bool> there)
        {
            Fighter me = run.Stage.World.Fighters[0];
            double[] to = StorySpace.Ground(east, north);
            for (double t = 0; t < seconds; t += 0.1)
            {
                if (there()) { me.GoTo = null; me.Move = 0; return true; }
                me.Driven = true; me.Walking = true; me.Move = pace; me.GoTo = new[] { to[0], 0, to[1] };
                Advance(run, 0.1);
            }
            TestContext.Out.WriteLine(string.Join(" | ", run.Stage.Minds.Log));
            me.GoTo = null; me.Move = 0;
            return there();
        }

        private static double Apart(Fighter a, Fighter b) => Math.Sqrt(Math.Pow(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], 2) + Math.Pow(a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2], 2));

        [Test]
        public void TheRingIsTakenAtTheSergeantsBackByAQuietStepAndNotByAWalk()
        {
            // (he looks west; the player comes from the range's east wall behind him)
            StoryRun run = Night(out StoryStage stage);
            Fighter he = stage.Man("sergeant"), me = stage.World.Fighters[0];
            Put(run, 220.3, 45, 20.3, Math.PI);
            Advance(run, 0.5);
            bool Offered() => run.Context()?.Kind == StoryMoveKind.Take && run.Context().Id == "ring";
            bool taken = Walk(run, 217.5, 20, 0.5, 20, Offered);
            TestContext.Out.WriteLine("quiet: " + Apart(me, he).ToString("0.00") + " m off, the Sergeant " + stage.Minds.Of("sergeant").State + ", heard at " + stage.Minds.Noise(stage.World, stage.Minds.Signs(stage.World, run.Facts)).ToString("0.00") + " m");
            Assert.That(taken, Is.True);
            Assert.That(stage.Minds.Of("sergeant").State, Is.EqualTo("post"));
            run.Do(run.Context());
            Assert.That(run.Facts.Held, Does.Contain("ring"));
            Assert.That(run.Told.Any(t => t.Word == "item.ring.why"), Is.True, "and he is told what it is for");

            run = Night(out stage);
            he = stage.Man("sergeant");
            Put(run, 220.3, 45, 20.3, Math.PI);
            Advance(run, 0.5);
            Walk(run, 217.5, 20, 1, 8, () => stage.Minds.Of("sergeant").State != "post");
            Assert.That(stage.Minds.Of("sergeant").State, Is.Not.EqualTo("post"), "a walk he hears");
        }

        [Test]
        public void TheBowlPassesHimBareheadedAndInTheBonnet([Values(false, true)] bool coat)
        {
            StoryRun run = Night(out StoryStage stage);
            run.Facts.Held.Add("bowl");
            if (coat) { run.Facts.Held.Add("coat"); stage.Took("coat", run.Facts); }
            run.Facts.Marks.Add("steel_up");
            Assert.That(stage.Minds.Signs(stage.World, run.Facts).BareHead, Is.True);
            Put(run, 201.6, 10, 28);
            Advance(run, 0.5);
            Walk(run, 199.6, 28, 0.5, 6, () => stage.Minds.Of("brother").State != "post");
            Advance(run, 2);
            TestContext.Out.WriteLine("at " + Apart(stage.World.Fighters[0], stage.Man("brother")).ToString("0.0") + " m: " + stage.Minds.Of("brother").State);
            Assert.That(stage.Minds.Of("brother").State, Is.EqualTo("post"));
            run.Facts.Held.Remove("bowl");
            Advance(run, 1);
            Assert.That(stage.Minds.Of("brother").State, Is.EqualTo("alert"), "with nothing in his hands he rises");
        }

        [Test]
        public void TheGateGoesUpForTheCoatAfterABellAndShutsBehindIt()
        {
            StoryRun run = Night(out StoryStage stage);
            StoryDoor gate = stage.Place.Doors.Find(d => d.Link == "fiddle-gate");
            double[] at = StorySpace.Plan(gate.At[0], gate.At[1]);
            bool Open() => StoryRules.StandsOpen(Level, Level.Links.Find(l => l.Key == "fiddle-gate"), run.Facts);
            run.Facts.Held.Add("coat");
            run.Facts.Marks.Add("steel_up");
            stage.Took("coat", run.Facts);
            Put(run, at[0] - 3.5, gate.Bottom, at[1]);
            Advance(run, 1);
            Assert.That(run.Facts.Area, Is.EqualTo("fiddle"));
            Assert.That(run.Context()?.Kind, Is.Not.EqualTo(StoryMoveKind.Walk), "his own hand does nothing");
            Assert.That(Open(), Is.False, "no bell has rung since he came");
            Put(run, at[0] - 1.6, gate.Bottom, at[1]);
            Advance(run, 0.2);
            Assert.That(run.Told.Any(t => t.Word == "say.let_in"), Is.True, "he is told when it opens");
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            Assert.That(run.Told.Any(t => t.Word == "bell." + StoryScore.Strokes(StoryClock.BellOfDay(Level, run.Facts))), Is.True, "the strokes are told");
            run.Facts.Marks.Add("steel_up");
            Put(run, at[0] - 9, gate.Bottom, at[1]);
            Advance(run, 0.5);
            Assert.That(Open(), Is.False, "nobody stands before it");
            Assert.That(Walk(run, at[0] - 3.5, at[1], 0.8, 15, Open), Is.True, "the watch lets him in");
            Assert.That(Walk(run, at[0] + 1.5, at[1], 0.8, 15, () => run.Facts.Area == "gate"), Is.True, "and he walks through");
            // (past the men at the brazier, who let him in, and the corporal on his round, and on up the pend)
            Assert.That(new[] { "gate-corporal", "gate-1", "gate-2" }.All(id => stage.Minds.Of(id).Expected), Is.True, "they know whom they let in");
            Assert.That(Walk(run, at[0] + 8.2, at[1], 0.8, 14, () => stage.World.Fighters[0].X[P.Pelvis * 3] > gate.At[0] + 7.6), Is.True);
            Assert.That(Open(), Is.False, "it shuts behind him");
            Assert.That(Walk(run, at[0] + 20, at[1], 0.8, 20, () => run.Facts.Area == "pends"), Is.True);
            Assert.That(new[] { "gate-corporal", "gate-1", "gate-2" }.Select(id => stage.Minds.Of(id).State), Has.None.EqualTo("alert").And.None.EqualTo("search"), "by their light and within their reach");
            Assert.That(stage.Minds.Of("pend-1").Expected, Is.False, "the men up the pend did not");
            stage.Minds.Rise(stage.World, "gate-1");
            Assert.That(stage.Minds.Of("gate-1").Expected, Is.False, "and it is over with the first wrong thing");
            // And the time after a bell runs out.
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            run.Facts.Marks.Add("steel_up");
            stage.World.Time += 301;
            Put(run, at[0] - 3.5, gate.Bottom, at[1]);
            Advance(run, 0.5);
            Assert.That(Open(), Is.False);
        }

        [Test]
        public void ASaveOfAnotherStateOfThePlaceWakesAtTheLastFireWithWhatHeHas([Values("a man more", "a man fewer", "a stone more")] string change)
        {
            StoryRun run = Night(out StoryStage stage);
            run.Facts.Held.Add("ring");
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            string save = run.Save();
            Assert.That(StoryRun.Load(Level, save, stage).Stage.World.Fighters.Count, Is.EqualTo(stage.Place.Men.Count + 1), "the same place: as it was");
            StoryPlace other = StoryPlace.Load(StoryFiles.Content, "dunnottar");
            if (change == "a man more") other.Men.Add(new StoryMan { Id = "new-man", Preset = other.Men[0].Preset, Area = other.Men[0].Area, Post = (double[])other.Men[0].Post.Clone() });
            else if (change == "a man fewer") other.Men.RemoveAt(0);
            else other.Ground.Add(new SectionTerrain { Kind = "slab", At = new[] { -120.0, 20 }, Size = new[] { 2.0, 2 }, Yaw = 0, Top = 48.4, Bottom = 47 });
            var stands = new StoryStage(StoryFiles.Tables, Level, other, StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            StoryRun back = StoryRun.Load(Level, save, stands);
            Assert.That(back.Facts.Held, Does.Contain("ring"));
            Assert.That(back.Facts.Area, Is.EqualTo("moor"));
            Assert.That(back.Remade, Is.True, "and he is told");
            Assert.That(stands.World.Fighters.Count, Is.EqualTo(other.Men.Count + 1));
            for (int i = 0; i < other.Men.Count; i++)
                Assert.That(Math.Abs(stands.World.Fighters[i + 1].X[P.Pelvis * 3] - other.Men[i].Post[0]), Is.LessThan(1.5), other.Men[i].Id + " has his own body");
            Advance(back, 0.5);
            Assert.That(StoryRun.Load(Level, back.LastSave, stands).Facts.Held, Does.Contain("ring"), "and it is saved as it is now");
        }

        [Test]
        public void TheHeldMenLetOutGoToTheKitchenAndDrawTheWatchAfterThem()
        {
            StoryRun run = Night(out StoryStage stage);
            string[] held = Enumerable.Range(1, 6).Select(i => "held-" + i).ToArray();
            Put(run, 218, 44, 31);
            Advance(run, 0.3);
            Assert.That(run.Context()?.Id, Is.Not.EqualTo("let_out"), "without the keys he can do nothing for them");
            run.Facts.Held.Add("ring");
            Assert.That(run.Context()?.Id, Is.EqualTo("let_out"));
            Assert.That(StoryRules.Moves(Level, run.Facts).Exists(m => m.Id == "let_out"), Is.False, "the story does not hang on it");
            run.Do(run.Context());
            Assert.That(run.Told.Any(t => t.Word == "say.let_out"), Is.True);
            // (he is out of the way himself, down the trapdoor)
            Fighters.PlaceOnFloor(stage.World.Fighters[0], StorySpace.Ground(212.5, 29.2)[0], StorySpace.Ground(212.5, 29.2)[1], 39, 0);
            bool cost = false, drawn = false;
            int there = 0;
            double seconds = 0;
            for (; seconds < 150 && there < 6; seconds += 1)
            {
                Advance(run, 1);
                cost |= new[] { "sergeant", "ropes-end", "brewhouse-1" }.Any(id => stage.Minds.Of(id).State == "search");
                Fighter sergeant = stage.Man("sergeant");
                drawn |= stage.Place.AreaAt(sergeant.X[P.Pelvis * 3], sergeant.X[P.Pelvis * 3 + 2], sergeant.X[P.Pelvis * 3 + 1] - 0.9) == "kitchen" || StorySpace.Plan(sergeant.X[P.Pelvis * 3], sergeant.X[P.Pelvis * 3 + 2])[1] > 34;
                there = held.Count(id => { Fighter man = stage.Man(id); return stage.Place.AreaAt(man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2], man.X[P.Pelvis * 3 + 1] - 0.9) == "kitchen"; });
                if (seconds == 30)
                {
                    // (saved on his way, he goes on from where he is)
                    StoryMind was = stage.Minds.Of("held-1");
                    Assert.That(was.Leg, Is.GreaterThan(1));
                    var place = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
                    StoryRun loaded = StoryRun.Load(Level, run.Save(), place);
                    Assert.That(loaded.Remade, Is.False);
                    Assert.That(place.Minds.Of("held-1").State + place.Minds.Of("held-1").Leg, Is.EqualTo("goes" + was.Leg));
                    Advance(loaded, 6);
                    Assert.That(place.Minds.Of("held-1").Leg, Is.GreaterThanOrEqualTo(was.Leg));
                    Assert.That(place.Minds.Of("held-1").State, Is.EqualTo("goes"));
                }
                if (seconds % 10 < 0.5) TestContext.Out.WriteLine(seconds + " s: " + there + " in the kitchen; " + string.Join(" ", held.Select(id => { double[] at = StorySpace.Plan(stage.Man(id).X[P.Pelvis * 3], stage.Man(id).X[P.Pelvis * 3 + 2]); return at[0].ToString("0.0") + "," + at[1].ToString("0.0"); })) + "; the Sergeant " + stage.Minds.Of("sergeant").State);
            }
            TestContext.Out.WriteLine("in the kitchen after " + seconds + " s: " + there + "; " + string.Join(" | ", stage.Minds.Log.Take(30)));
            Assert.That(there, Is.EqualTo(6));
            Assert.That(cost, Is.True, "the watch hears it");
            Assert.That(drawn, Is.True, "and goes after them, away from the long cellar");
            Assert.That(stage.Minds.AnyAlert(), Is.False);
            // They stay there: after a rest, and in a save.
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            foreach (string id in held) Assert.That(stage.Place.Men.Find(m => m.Id == id).Area, Is.EqualTo("kitchen"), id);
            Advance(run, 2);
            foreach (string id in held) Assert.That(stage.Man(id).State, Is.EqualTo("up"), id);
            StoryRun other = Night(out StoryStage fresh);
            Assert.That(fresh.Place.Men.Find(m => m.Id == "held-1").Area, Is.EqualTo("whigs"), "another night begins with them held");
        }

        [Test]
        public void MenLetGoWhoCannotGetOnAreHeardNoMore()
        {
            StoryRun run = Night(out StoryStage stage);
            string[] held = Enumerable.Range(1, 6).Select(i => "held-" + i).ToArray();
            Put(run, 218, 44, 31);
            Advance(run, 0.3);
            run.Facts.Held.Add("ring");
            run.Do(run.Context());
            Fighters.PlaceOnFloor(stage.World.Fighters[0], StorySpace.Ground(212.5, 29.2)[0], StorySpace.Ground(212.5, 29.2)[1], 39, 0);
            string[] watch = { "sergeant", "ropes-end", "brewhouse-1" };
            for (int t = 0; t < 60 && !watch.Any(id => stage.Minds.Of(id).State == "search"); t++) Advance(run, 1);
            Assert.That(watch.Any(id => stage.Minds.Of(id).State == "search"), Is.True);
            // (a shut gate, a body in a doorway: they are kept on the spot they stand on)
            var at = held.ToDictionary(id => id, id => { double[] x = stage.Man(id).X; return new[] { x[P.Pelvis * 3], x[P.Pelvis * 3 + 2], x[P.Pelvis * 3 + 1] }; });
            for (double t = 0; t < stage.Minds.Config.Search + 20; t += 0.5)
            {
                foreach (string id in held)
                {
                    Fighter man = stage.Man(id);
                    if (System.Math.Abs(man.X[P.Pelvis * 3] - at[id][0]) + System.Math.Abs(man.X[P.Pelvis * 3 + 2] - at[id][1]) > 0.3)
                        Fighters.PlaceOnFloor(man, at[id][0], at[id][1], at[id][2] - 0.9, man.Yaw);
                }
                Advance(run, 0.5);
            }
            Assert.That(held.Any(id => stage.Minds.Of(id).State == "goes"), Is.True, "they would still go");
            foreach (string id in watch) Assert.That(stage.Minds.Of(id).State, Is.Not.EqualTo("search"), id + " is not called again and again: " + string.Join(" | ", stage.Minds.Log.Skip(System.Math.Max(0, stage.Minds.Log.Count - 12))));
        }

        [Test]
        public void WhoRestsInTheUndercroftHearsTheRoundComeAndIsFoundIfHeStays()
        {
            StoryRun run = Night(out StoryStage stage);
            run.Facts.Area = "crypt";
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "crypt" });
            StoryMind man = stage.Minds.Of("under-1");
            double heard = -1, light = -1, found = -1;
            for (double t = 0; t < 150 && found < 0; t += 0.25)
            {
                Advance(run, 0.25);
                if (heard < 0 && stage.Minds.Steps(stage.World).Exists(s => s.Id == "under-1")) heard = t;
                if (light < 0 && Apart(stage.World.Fighters[0], stage.Man("under-1")) < man.Lantern[0]) light = t;
                if (man.State == "alert") found = t;
            }
            TestContext.Out.WriteLine("heard at " + heard + " s, his light there at " + light + " s, found at " + found + " s: " + string.Join(" | ", stage.Minds.Log));
            Assert.That(found, Is.GreaterThan(25), "time to be gone");
            Assert.That(heard, Is.InRange(0, found - 4), "he is heard before he sees");
        }

        [Test]
        public void TheMusterAgreesWithWhoStandsOnTheRock()
        {
            // (its text: 43 of the commission, eleven since, six struck out)
            Assert.That(StoryPlace.Load(StoryFiles.Content, "dunnottar").Men.Count(m => m.Kind == "guard"), Is.EqualTo(43 + 11 - 6));
        }

        [Test]
        public void AHiddenDoorIsFoundByItsSignAlone()
        {
            var facts = new StoryFacts();
            int checked_ = 0;
            foreach (StoryLink link in Level.Links.Where(l => l.Hidden && l.OpensFrom != null))
            {
                Assert.That(link.Sign, Is.Not.Null, link.Key + " has a sign");
                Assert.That(Level.Looks.Exists(l => l.Id == link.Sign), Is.True, link.Sign);
                Assert.That(new[] { link.A, link.B }, Does.Contain(link.SignAt));
                Assert.That(link.OpensFrom == StoryLink.EitherSide || link.OpensFrom == link.SignAt, Is.True, link.Key + " opens where its sign is");
                facts.Area = link.SignAt;
                Assert.That(StoryRules.Offered(link, facts), Is.False);
                facts.Marks.Add("seen." + link.Sign);
                Assert.That(StoryRules.Offered(link, facts), Is.True);
                checked_++;
            }
            Assert.That(checked_, Is.EqualTo(5));
            // The hidden ways with no sign of their own are openings that are walked, with nothing in them: the hand is offered none of them, from either side, nor the trap from under it.
            foreach (StoryLink link in Level.Links.Where(l => l.Hidden))
                foreach (string side in new[] { link.A, link.B })
                {
                    if (link.Sign != null && (link.SignAt == side || link.OpensFrom == StoryLink.EitherSide)) continue;
                    foreach (string tide in Level.Tides)
                    {
                        var bare = new StoryFacts { Area = side };
                        if (StoryClock.Tide(Level, bare) != tide) StoryClock.Pass(bare, 1);
                        StoryMove offered = StoryRules.Context(Level, bare, move => move.Kind == StoryMoveKind.Walk);
                        Assert.That(offered == null || offered.Link.Key != link.Key, Is.True, link.Key + " from " + side);
                    }
                }
            StoryRun run = Night(out StoryStage stage);
            StorySpot slab = stage.Place.Spots.Find(s => s.Kind == "open" && s.Id == "chapel-crypt" && s.Area == "chapel");
            void Stand(StorySpot spot) { Fighters.PlaceOnFloor(stage.World.Fighters[0], spot.At[0], spot.At[1], 47, 0); Advance(run, 0.3); }
            Stand(slab);
            Assert.That(run.Context()?.Kind, Is.Not.EqualTo(StoryMoveKind.Walk), "nothing says there is a door");
            Stand(stage.Place.Spots.Find(s => s.Kind == "look" && s.Id == "crosses"));
            Assert.That(run.Context()?.Kind, Is.EqualTo(StoryMoveKind.Look));
            run.Do(run.Context());
            Stand(slab);
            Assert.That(run.Context()?.Kind, Is.EqualTo(StoryMoveKind.Walk));
        }

        [Test]
        public void TheCardsReadWhoWasKilledAndWhomHeLost()
        {
            StoryEnding none = Level.Ends.Find(e => e.Id == "notrace"), branks = Level.Ends.Find(e => e.Id == "branks");
            string[] Card(StoryEnding end, StoryFacts facts) => end.Card.Where(c => c.Told(facts, "low")).Select(c => c.Word).ToArray();
            var facts = new StoryFacts();
            Assert.That(Card(none, facts), Does.Contain("card.nobody").And.Not.Contain("card.buried"));
            facts.Marks.Add("killed.gate-1");
            Assert.That(Card(none, facts), Does.Contain("card.buried").And.Not.Contain("card.nobody"));
            facts = new StoryFacts();
            facts.Marks.Add("did.free");
            Assert.That(Card(branks, facts), Does.Contain("card.lost").And.Not.Contain("card.knew_not"));
            // The marks come from the night itself.
            StoryRun run = Night(out StoryStage stage);
            foreach (string id in new[] { "gate-1", "cook" }) { stage.Man(id).LastHitBy = 0; stage.Man(id).State = "out"; }
            Advance(run, 0.1);
            Assert.That(run.Facts.Marks, Does.Contain("killed.gate-1").And.Contain("serves.cook"));
            Assert.That(run.Facts.Marks, Does.Not.Contain("killed.cook"));
        }
    }
}
