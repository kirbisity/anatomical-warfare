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
            Walk(run, at[0] + 5.5, at[1] - 3, 0.8, 8, () => !Open());
            Assert.That(Open(), Is.False, "it shuts behind him");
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
