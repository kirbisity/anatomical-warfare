using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// What the player does to a man and not to a spot of the floor, in Dunnottar's own ground: the man in the Hole killed in a fight, or unlocked and brought away; the keys at the Sergeant's
    /// belt; steel put up and drawn; doors that say why they do not open; and leaving, which is asked.
    /// </summary>
    public class StoryHandsTests
    {
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;

        private static StoryRun Night(out StoryStage stage)
        {
            stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            return StoryRun.Begin(Level, stage);
        }

        private static void Advance(StoryRun run, double seconds) => Hacs.Sim.Engine.Sim.Advance(run.Stage.World, seconds, run.Stage.Thinker(run, null));

        // The player at so many metres from a man, before his face (0) or behind his back (pi).
        private static void Near(StoryRun run, string id, double apart, double round)
        {
            Fighter man = run.Stage.Man(id), me = run.Stage.World.Fighters[0];
            double way = man.Yaw + round, floor = Terrain.FloorAt(run.Stage.World.Arena.Terrain, man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2], man.X[P.Pelvis * 3 + 1]);
            Fighters.PlaceOnFloor(me, man.X[P.Pelvis * 3] + Math.Cos(way) * apart, man.X[P.Pelvis * 3 + 2] - Math.Sin(way) * apart, floor, way + Math.PI);
        }

        private static void At(StoryRun run, string kind, string id, double y)
        {
            StorySpot spot = run.Stage.Place.Spots.Find(s => s.Kind == kind && s.Id == id);
            Fighters.PlaceOnFloor(run.Stage.World.Fighters[0], spot.At[0] + 0.5, spot.At[1], Terrain.FloorAt(run.Stage.World.Arena.Terrain, spot.At[0] + 0.5, spot.At[1], y), 0);
        }

        [Test]
        public void KilledInAFightHeIsDeadToTheStoryAndTheNightCanBeLeft()
        {
            StoryRun run = Night(out StoryStage stage);
            At(run, "leave", "road", 60);
            Advance(run, 0.1);
            Assert.That(run.Context()?.Kind, Is.Not.EqualTo(StoryMoveKind.Leave), "nobody leaves before it is done");
            Near(run, "brother", 1.6, 0.4);
            Advance(run, 0.1);
            Assert.That(run.Context()?.Id, Is.Not.EqualTo("kill"), "no word offers it");
            Fighter he = stage.Man("brother");
            he.LastHitBy = 0;
            he.State = "out";
            Advance(run, 0.1);
            Assert.That(run.Facts.Flags, Does.Contain("brother_dead"));
            Assert.That(run.Facts.Marks, Does.Contain("by_hand.brother"));
            Assert.That(run.Told.Any(t => t.Word == "say.killed"), Is.True);
            Assert.That(run.Ended, Is.Null);
            At(run, "leave", "road", 60);
            Advance(run, 0.1);
            Assert.That(run.Ended, Is.Null, "coming to the hill ends nothing");
            StoryMove move = run.Context();
            Assert.That(move?.Kind, Is.EqualTo(StoryMoveKind.Leave));
            Assert.That(StoryRun.Load(Level, run.Save()).Ended, Is.Not.Null, "(the graph alone ends where it can)");
            run.Do(move);
            Assert.That(run.Ended?.Id, Is.EqualTo("branks"));
            Assert.That(run.Card(), Is.EqualTo(new[] { "card.alone", "card.knew_not", "card.no_bread", "card.window", "card.may" }));
            run.Facts.Marks.UnionWith(new[] { "seen.his_face", "serves.cook" });
            run.Facts.Deaths = 2;
            Assert.That(run.Card(), Is.EqualTo(new[] { "card.alone", "card.knew", "card.served", "card.no_bread", "card.fell", "card.window", "card.may" }), "told with what he knew, whom he harmed, how often he fell");
        }

        [Test]
        public void EveryThingToLookAtIsFoundOnceWhereItLiesAndIsInTheList()
        {
            StoryRun run = Night(out StoryStage stage);
            var faults = new List<string>();
            foreach (StoryLook look in Level.Looks)
            {
                if (look.Of != null) continue;
                List<StorySpot> spots = stage.Place.Spots.FindAll(s => s.Kind == "look" && s.Id == look.Id);
                if (spots.Count != 1) { faults.Add(look.Id + " has " + spots.Count + " spots"); continue; }
                StorySpot spot = spots[0];
                double floor = Terrain.FloorAt(stage.World.Arena.Terrain, spot.At[0], spot.At[1], (spot.Y ?? 1000) + 0.3);
                if (spot.Y != null && Math.Abs(floor - spot.Y.Value) > 0.12) faults.Add(look.Id + ": the floor there is " + floor.ToString("0.00") + ", not " + spot.Y);
                string area = stage.Place.AreaAt(spot.At[0], spot.At[1], floor);
                if (area != spot.Area) { faults.Add(look.Id + " lies in " + area + ", not in " + spot.Area + " (floor " + floor.ToString("0.00") + ")"); continue; }
                var body = new[] { spot.At[0], spot.At[1] };
                CfgWorldTerrain spec = StoryFiles.Tables.Config.World.Terrain;
                Terrain.PushOut(StoryFiles.Tables.Config, stage.World.Arena.Terrain, body, spec.BodyRadius, floor + spec.Sag, floor + spec.Sag + spec.BodyHeight, spec.StepUp);
                double pushed = Math.Abs(body[0] - spot.At[0]) + Math.Abs(body[1] - spot.At[1]);
                if (pushed > 0.6) faults.Add(look.Id + " lies in the masonry, pushed " + pushed.ToString("0.0") + " m");
                run.Facts.Area = spot.Area;
                Fighters.PlaceOnFloor(stage.World.Fighters[0], body[0], body[1], floor, 0);
                StoryMove move = run.Context();
                for (int k = 0; k < 4 && move != null && move.Kind != StoryMoveKind.Look; k++)
                {
                    // (a door, a coat or a deed at the same place comes first: it is taken off here)
                    if (move.Kind == StoryMoveKind.Rest || move.Kind == StoryMoveKind.Leave) break;
                    StoryRules.Apply(Level, run.Facts, move);
                    run.Facts.Area = spot.Area;
                    move = run.Context();
                }
                if (move == null || move.Kind != StoryMoveKind.Look || move.Id != look.Id) { faults.Add(look.Id + " is not offered: " + move); continue; }
                run.Do(move);
                if (run.Context()?.Kind == StoryMoveKind.Look && run.Context().Id == look.Id) faults.Add(look.Id + " is offered again");
            }
            Assert.That(faults, Is.Empty, string.Join("\n", faults));
            Assert.That(run.Seen().Count, Is.EqualTo(Level.Looks.Count(l => l.Of == null)), "all but what is seen on the man himself");
            stage.Man("brother").State = "out";
            Advance(run, 0.1);
            Near(run, "brother", 1.2, 1);
            Advance(run, 0.05);
            Assert.That(run.Context()?.Id, Is.EqualTo("his_face"));
        }

        [Test]
        public void LeavingTheGameKeepsTheNightAsItStandsAndAFallStillWakesAtTheLastFire()
        {
            StoryRun run = Night(out StoryStage stage);
            At(run, "rest", "kitchen", 46);
            Advance(run, 0.1);
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "kitchen" });
            At(run, "take", "bowl", 46);
            Advance(run, 0.2);
            run.Facts.Held.Add("bowl");
            string left = run.Left();
            Assert.That(left, Is.Not.Null);
            var place = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            StoryRun back = StoryRun.Load(Level, left, place);
            Assert.That(back.Facts.Held, Does.Contain("bowl"));
            Assert.That(back.Stage.World.Fighters[0].X, Is.EqualTo(stage.World.Fighters[0].X), "he stands where he stood");
            Assert.That(back.LastSave, Is.EqualTo(run.LastSave));
            back.Die();
            Assert.That(back.Facts.Held, Does.Not.Contain("bowl"), "the last fire's facts");
            Assert.That(back.Facts.Fire, Is.EqualTo("kitchen"));
            stage.Minds.Of("cook").State = "alert";
            Assert.That(run.Left(), Is.Null, "not while somebody is after him");
        }

        [Test]
        public void TheCoatIsOnHimWhoTookItAndStaysOnThroughARest()
        {
            StoryRun run = Night(out StoryStage stage);
            string Wears() => stage.World.Fighters[0].Body.Inputs.Outfit.Kind;
            Assert.That(Wears(), Is.EqualTo("scotsFolk"));
            At(run, "take", "coat", 6);
            Advance(run, 0.1);
            Assert.That(run.Context()?.Id, Is.EqualTo("coat"), "the coat comes before the man who wore it");
            run.Do(run.Context());
            Assert.That(run.Redrawn, Is.True);
            Assert.That(Wears(), Is.EqualTo("scotsGarrison"));
            Assert.That(stage.World.Fighters[0].Body.Inputs.Look.HairColor, Is.EqualTo(stage.Player.Look.HairColor), "it is still Ewan");
            Advance(run, 1);
            Assert.That(stage.World.Fighters[0].State, Is.EqualTo("up"));
            At(run, "rest", "moor", 60);
            Advance(run, 0.1);
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            Assert.That(Wears(), Is.EqualTo("scotsGarrison"));
        }

        [Test]
        public void ThePeopleOfTheNightAreWhereTheHourHasThem()
        {
            StoryRun run = Night(out StoryStage stage);
            Advance(run, 1);
            string Area(string id) { Fighter f = stage.Man(id); return stage.Place.AreaAt(f.X[P.Pelvis * 3], f.X[P.Pelvis * 3 + 2], f.X[P.Pelvis * 3 + 1] - 0.3); }
            Assert.That(Area("captain"), Is.EqualTo("moor"));
            Assert.That(IntentFns.Hostile(stage.Man("captain"), stage.World.Fighters[0]), Is.False);
            Assert.That(stage.Man("drowned").State, Is.EqualTo("out"));
            Assert.That(run.Facts.Dead, Is.Empty, "nobody has killed him tonight");
            Assert.That(stage.WaterLevel, Is.GreaterThan(3));
            Assert.That(stage.Man("dulse-1").X[P.Pelvis * 3 + 1], Is.GreaterThan(5), "at high water the women are on dry stones");
            Assert.That(Area("reader"), Is.EqualTo("chapel"), "he rings the bell");
            At(run, "rest", "moor", 60);
            Advance(run, 0.1);
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            Advance(run, 1);
            Assert.That(stage.Man("dulse-1").X[P.Pelvis * 3 + 1], Is.LessThan(1.6), "at the ebb they cut");
            Assert.That(stage.WaterLevel, Is.LessThan(0.2));
            Assert.That(Area("reader"), Is.EqualTo("priest"));
            Assert.That(stage.Man("dulse-1").State, Is.EqualTo("up"));
        }

        [Test]
        public void AFallAfterHisDeathDoesNotBringTheStoryBack()
        {
            StoryRun run = Night(out StoryStage stage);
            stage.Man("brother").State = "out";
            Advance(run, 0.1);
            run.Die();
            Assert.That(run.Facts.Dead, Does.Contain("brother"));
            Assert.That(run.Facts.Flags, Does.Contain("brother_dead"), "he stays dead, and the story knows it");
        }

        [Test]
        public void TheRingHangsAtTheSergeantsBelt()
        {
            StoryRun run = Night(out StoryStage stage);
            bool Offered() { StoryMove move = run.Context(); return move != null && move.Kind == StoryMoveKind.Take && move.Id == "ring"; }
            Near(run, "sergeant", 1.0, 0);
            Assert.That(Offered(), Is.False, "not before his face");
            Near(run, "sergeant", 1.0, Math.PI);
            Assert.That(Offered(), Is.True, "from behind, while he has noticed nothing");
            Near(run, "sergeant", 2.2, Math.PI);
            Assert.That(Offered(), Is.False, "not from two steps off");
            Near(run, "sergeant", 1.0, Math.PI);
            stage.Minds.Of("sergeant").State = "alert";
            Assert.That(Offered(), Is.False, "not once he has him");
            stage.Man("sergeant").State = "out";
            Assert.That(Offered(), Is.True, "from his body");
            run.Do(run.Context());
            Assert.That(run.Facts.Held, Does.Contain("ring"));
            Assert.That(Offered(), Is.False);
        }

        [Test]
        public void AtTheFeedingBellTheSergeantIsInTheHole()
        {
            StoryRun run = Night(out StoryStage stage);
            Assert.That(stage.Place.Men.Find(m => m.Id == "sergeant").Area, Is.EqualTo("eastrange"));
            for (int rests = 1; rests <= 4; rests++)
            {
                At(run, "rest", "moor", 60);
                Advance(run, 0.1);
                int told = run.Told.Count;
                run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
                Assert.That(run.Told.Skip(told).Any(t => t.Word == "tide." + StoryClock.Tide(Level, run.Facts)), Is.True, "the turned tide is told");
                bool feeding = new[] { 1, 5 }.Contains(StoryClock.BellOfDay(Level, run.Facts));
                Fighter he = stage.Man("sergeant");
                Assert.That(stage.Place.AreaAt(he.X[P.Pelvis * 3], he.X[P.Pelvis * 3 + 2], he.X[P.Pelvis * 3 + 1] - 0.9), Is.EqualTo(feeding ? "sump" : "eastrange"), "bell " + StoryClock.BellOfDay(Level, run.Facts));
                if (feeding) Assert.That(StoryClock.Tide(Level, run.Facts), Is.EqualTo("low"), "a man who comes by the sea can find him there");
            }
        }

        [Test]
        public void UnlockedHeWearsHisOwnFaceAndComesAlong()
        {
            StoryRun run = Night(out StoryStage stage);
            Fighter he = stage.Man("brother");
            Near(run, "brother", 1.4, Math.PI);
            Assert.That(run.Context()?.Id, Is.Not.EqualTo("free"), "without the key");
            run.Facts.Held.Add("ring");
            stage.Minds.Of("brother").State = "alert";
            Assert.That(run.Context()?.Id, Is.Not.EqualTo("free"), "nobody turns a key in the face of a man who fights");
            stage.Minds.Of("brother").State = "post";
            Assert.That(run.Context()?.Id, Is.EqualTo("free"));
            Assert.That(he.Body.Gear.HeadLocked, Is.True);
            run.Do(run.Context());
            Assert.That(run.Redrawn, Is.True, "the screen is to make him anew");
            Assert.That(run.Facts.Flags, Does.Contain("brother_free"));
            Assert.That(he.Body.Gear.HeadLocked, Is.False, "the branks are off");
            Assert.That(he.Body.Inputs.Look.HairColor, Is.EqualTo(stage.World.Fighters[0].Body.Inputs.Look.HairColor), "he has the player's own hair and face");
            Assert.That(IntentFns.Hostile(he, stage.World.Fighters[0]), Is.False);
            // Up out of the Hole by the drain into the court, the player walks and he comes after.
            Hacs.Sim.Foundation.DataNode walks = StoryFiles.Content.Parse("stories/dunnottar/place-palace.json")["proof"]["walks"];
            var way = new List<double[]>();
            foreach (string key in new[] { "sump-drain", "drain-quad" })
                for (int i = 0; i < walks.Count; i++)
                {
                    if (walks[i]["link"].Text() != key) continue;
                    way.AddRange(StorySeaTests.Points(walks[i]["points"]));
                }
            Assert.That(way.Count, Is.GreaterThan(3));
            foreach (StoryMind mind in stage.Minds.Minds) if (!mind.Follows) mind.State = "dead";
            Fighter me = stage.World.Fighters[0];
            Fighters.PlaceOnFloor(me, way[0][0], way[0][1], Terrain.FloorAt(stage.World.Arena.Terrain, way[0][0], way[0][1], 12), 0);
            int at = 0;
            double seconds = 0, farthest = 0;
            while (at < way.Count && seconds < 240)
            {
                me.Driven = true; me.Walking = true; me.Move = 0.8; me.GoTo = new[] { way[at][0], 0, way[at][1] };
                Advance(run, 0.2);
                seconds += 0.2;
                if (Math.Sqrt(Math.Pow(me.X[P.Pelvis * 3] - way[at][0], 2) + Math.Pow(me.X[P.Pelvis * 3 + 2] - way[at][1], 2)) < 0.5) at++;
                farthest = Math.Max(farthest, Math.Sqrt(Math.Pow(me.X[P.Pelvis * 3] - he.X[P.Pelvis * 3], 2) + Math.Pow(me.X[P.Pelvis * 3 + 1] - he.X[P.Pelvis * 3 + 1], 2) + Math.Pow(me.X[P.Pelvis * 3 + 2] - he.X[P.Pelvis * 3 + 2], 2)));
            }
            me.Move = 0;
            Advance(run, 5);
            double apart = Math.Sqrt(Math.Pow(me.X[P.Pelvis * 3] - he.X[P.Pelvis * 3], 2) + Math.Pow(me.X[P.Pelvis * 3 + 2] - he.X[P.Pelvis * 3 + 2], 2));
            TestContext.Out.WriteLine("John comes along: " + at + " of " + way.Count + " points in " + seconds.ToString("0") + " s, never further than " + farthest.ToString("0.0") + " m, " + apart.ToString("0.0") + " m at the end, in " + run.Facts.Area + ", heights " + me.X[P.Pelvis * 3 + 1].ToString("0.0") + " and " + he.X[P.Pelvis * 3 + 1].ToString("0.0"));
            Assert.That(at, Is.EqualTo(way.Count), "the player's way is walked");
            Assert.That(he.State, Is.EqualTo("up"));
            Assert.That(apart, Is.LessThan(4), "he is with him in the court");
            Assert.That(stage.LeftBehind(run.Facts), Is.Null);
            // A rest and a new world: he sits by the same fire.
            At(run, "rest", "kitchen", 46);
            Advance(run, 0.1);
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "kitchen" });
            he = stage.Man("brother");
            Assert.That(he.Body.Gear.HeadLocked, Is.False);
            Assert.That(stage.LeftBehind(run.Facts), Is.Null, "and is beside him after a rest");
            // And nobody leaves without him.
            Fighters.PlaceOnFloor(he, stage.Place.Men.Find(m => m.Id == "brother").Post[0], stage.Place.Men.Find(m => m.Id == "brother").Post[2], 10, 0);
            At(run, "leave", "road", 60);
            Advance(run, 0.05);
            StoryMove leave = run.Context();
            Assert.That(leave?.Kind, Is.EqualTo(StoryMoveKind.Leave));
            run.Do(leave);
            Assert.That(run.Ended, Is.Null);
            Assert.That(run.Told.Last().Word, Is.EqualTo("say.not_with_you"));
        }

        [Test]
        public void SteelPutUpIsWhatTheCoatAsksAndStaysUpThroughARest()
        {
            StoryRun run = Night(out StoryStage stage);
            Assert.That(stage.Minds.Signs(stage.World, run.Facts).SteelUp, Is.False);
            run.Facts.Marks.Add("steel_up");
            Assert.That(stage.Minds.Signs(stage.World, run.Facts).SteelUp, Is.True);
            At(run, "rest", "moor", 60);
            Advance(run, 0.1);
            run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
            Assert.That(stage.World.Fighters[0].Walking, Is.True, "in the world made after a rest he still has it put up");
            Assert.That(run.Facts.Marks, Does.Contain("steel_up"));
        }

        [Test]
        public void TheWatchStandsAtEaseUntilItHasNoticedHim()
        {
            StoryRun run = Night(out StoryStage stage);
            Advance(run, 4);
            foreach (string id in new[] { "gate-1", "great-1", "great-4" })
            {
                Fighter he = stage.Man(id);
                double up = he.Weapon.Dir[1];
                TestContext.Out.WriteLine(id + " (" + he.Weapon.Kind + ") at ease " + StageCalm.AtEase(he).ToString("0.00") + ", his weapon's rise " + up.ToString("0.00") + ", " + stage.Minds.Of(id).State);
                Assert.That(StageCalm.AtEase(he), Is.GreaterThan(0.9), id + " stands at ease");
                // (a pike is too long to stand upright in the hand: it slopes back over his shoulder)
                if (he.Weapon.Kind == "pike") Assert.That(up > 0.35 && Math.Cos(he.Yaw) * he.Weapon.Dir[0] - Math.Sin(he.Yaw) * he.Weapon.Dir[2] < 0, Is.True, id + " has his pike sloped back");
                else Assert.That(up, Is.GreaterThan(0.8), id + " has his weapon upright by him, not levelled");
            }
            Fighter seen = stage.Man("gate-1");
            Near(run, "gate-1", 5, 0);
            stage.Minds.Rise(stage.World, "gate-1");
            Advance(run, 1.2);
            Assert.That(StageCalm.AtEase(seen), Is.LessThan(0.3), "and is on his guard within a second of noticing");
        }

        [Test]
        public void ADoorThatDoesNotOpenSaysWhyOnceEachTimeHeComesToIt()
        {
            StoryRun run = Night(out StoryStage stage);
            int Said(string word) => run.Told.Count(t => t.Word == word);
            At(run, "open", "eastrange-whigs", 46);
            Advance(run, 1);
            Assert.That(Said("say.locked_key"), Is.EqualTo(1), "it wants a key");
            At(run, "leave", "road", 60);
            Advance(run, 0.2);
            At(run, "open", "eastrange-whigs", 46);
            Advance(run, 0.2);
            Assert.That(Said("say.locked_key"), Is.EqualTo(2));
            run.Facts.Held.Add("ring");
            At(run, "leave", "road", 60);
            Advance(run, 0.2);
            At(run, "open", "eastrange-whigs", 46);
            Advance(run, 0.2);
            Assert.That(Said("say.locked_key"), Is.EqualTo(2), "with the ring it only opens");
            Assert.That(run.Context()?.Kind, Is.EqualTo(StoryMoveKind.Walk));
        }
    }
}
