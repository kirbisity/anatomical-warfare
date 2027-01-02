// The story played by the game's own host (Game/Host/LiveHost.cs), as the screen will have it: a start that names the stage, ticks with the
// battle's own controls, the card published through the link, the context press, a rest and a death each beginning the bout again, a
// save loaded by a start. No Unity: the host is the simulation's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryHostTests
    {
        private sealed class Played
        {
            public LiveHost Host;
            public StoryGame Game;
            public StoryWire Link = new StoryWire();
            public readonly List<string> Errors = new List<string>();
            public int Readies, Frames;
            public double Now;
        }

        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => File.ReadAllText(Path.Combine(StoryFiles.SimRoot, "Data", name)),
                path => File.ReadAllText(Path.Combine(StoryFiles.Assets, "..", "..", "assets", path))));

        private static string Quote(string text) => StoryFacts.Quote(text);

        private static Played Start(string story, string save = null, StoryWire link = null)
        {
            var played = new Played();
            if (link != null) played.Link = link;
            LiveHostData data = HostData.Value;
            played.Game = new StoryGame(data.T, StoryFiles.Content, played.Link);
            data.Stage = played.Game;
            played.Host = new LiveHost(data, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) played.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
                if (kind == LivePackets.Ready) played.Readies += 1;
                if (kind == LivePackets.Frame) played.Frames += 1;
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"stage\":{\"story\":" + Quote(story) + ",\"save\":" + (save == null ? "null" : Quote(save)) + "},\"seed\":3}");
            played.Host.Receive(LivePackets.Start, start, start.Length);
            return played;
        }

        private static void Tick(Played played, int ticks, string keys = null, bool paused = false)
        {
            var o = new HrplWriter(256);
            // (paused: the viewer sends its ticks still, of no seconds)
            double dt = paused ? 0 : HostSpec.MostSteps * SimStep.Step;
            for (int i = 0; i < ticks; i++)
            {
                byte[] json = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-30,0],\"at\":[-26,0],\"half\":0.6}" + (i == 0 && keys != null ? "," + keys : "") + "}");
                o.Reset();
                o.F64(dt); o.F64(1); o.F64(played.Now); o.U8(0); o.Bytes(json);
                played.Now += dt;
                byte[] payload = o.Done();
                played.Host.Receive(LivePackets.Tick, payload, payload.Length);
            }
        }

        private static void Put(Played played, double x, double z) => Fighters.PlaceOnFloor(played.Game.Run.Stage.World.Fighters[0], x, z, 0, 0);

        [Test]
        public void TheHostStartsAStageItsGameMakesAndStepsItWithThePlayerPlayed()
        {
            Played played = Start("yard");
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Readies, Is.EqualTo(1));
            StoryView view = played.Link.Current;
            Assert.That(view.Story, Is.EqualTo("yard"));
            Assert.That(view.Area, Is.EqualTo("lane"));
            Assert.That(view.Bouts, Is.EqualTo(1));
            Assert.That(view.Save, Is.Not.Null, "a run begins with a save");
            World world = played.Game.Run.Stage.World;
            double before = world.Time;
            Tick(played, 10);
            Assert.That(played.Errors, Is.Empty);
            Assert.That(world.Time, Is.EqualTo(before + 1.0).Within(1e-6), "sixty steps");
            Assert.That(played.Frames, Is.GreaterThanOrEqualTo(60));
            Assert.That(world.Fighters[0].Player, Is.True, "the man the stage names is the player's");
            Assert.That(world.Fighters[0].State, Is.EqualTo("up"));
            Assert.That(world.Verdict, Is.Null, "nobody judges a stage as a battle");
            for (int i = 1; i < world.Fighters.Count; i++) Assert.That(world.Fighters[i].State, Is.EqualTo("up"), "man " + i);
            Assert.That(played.Game.Run.Stage.Minds.Minds.TrueForAll(m => m.State == "post" || m.State == "patrol"), Is.True, "the watch keeps its posts while he stands in the dark lane");
        }

        [Test]
        public void ThePauseSaysOfHisSteelWhatIsTrueOfHim()
        {
            foreach ((string story, bool armed) in new[] { ("dunnottar", true), ("lastnight", false) })
            {
                Played played = Start(story);
                Tick(played, 2);
                StoryView view = played.Link.Current;
                Fighter me = played.Game.Run.Stage.World.Fighters[0];
                Assert.That(view.Armed, Is.EqualTo(armed), story + ": held " + me.Weapon?.Held);
                Assert.That(view.SteelWord, Is.EqualTo(!armed ? "story.steelNone" : view.Steel ? "story.steelDrawn" : "story.steelUp"), story);
            }
            Assert.That(new StoryView { Armed = true, Steel = true }.SteelWord, Is.EqualTo("story.steelDrawn"));
            Assert.That(new StoryView { Armed = true }.SteelWord, Is.EqualTo("story.steelUp"));
            Assert.That(new StoryView { Steel = true }.SteelWord, Is.EqualTo("story.steelNone"), "bare hands, whatever his walk");
        }

        [Test]
        public void TheLastNightAsksWhoGoesAndBeginsAnewWithThatOneLyingInTheDark()
        {
            Played played = Start("lastnight");
            Tick(played, 2);
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Link.Current.Choose, Is.EqualTo(new[] { "father", "daughter" }), "a card asks");
            played.Link.RequestWho("nobody of that name");
            Tick(played, 2);
            Assert.That(played.Link.Current.Choose, Is.Not.Null, "an answer that is none leaves it asking");
            played.Link.RequestWho("daughter");
            Tick(played, 2);
            StoryView view = played.Link.Current;
            Assert.That(played.Errors, Is.Empty);
            Assert.That(view.Choose, Is.Null);
            Assert.That(view.Who, Is.EqualTo("daughter"));
            Assert.That(view.Bouts, Is.EqualTo(2), "the night is made anew");
            Assert.That(view.Dark, Is.EqualTo(1), "black");
            Fighter me = played.Game.Run.Stage.World.Fighters[0];
            Assert.That(me.Crawling, Is.True, "lying on the floor");
            Assert.That(played.Game.Run.Facts.Flags, Does.Contain("is_daughter"));
            Tick(played, 45);
            Assert.That(played.Link.Current.Cry, Is.Not.Null, "the other runs, and is heard");
            Assert.That(Array.Exists(played.Link.Current.Sounds, s => s.Kind == "scream") || played.Link.Current.Cry.Number >= 1, Is.True);
            played.Link.Hold = true;
            Tick(played, 100);
            view = played.Link.Current;
            Assert.That(view.Dark, Is.EqualTo(0), "the black has lifted");
            Assert.That(view.Holding, Is.True, "she holds her breath");
            Assert.That(view.Air, Is.LessThan(0.9));
            // Killed, she lies a while; then the night begins again from the floor of the room, as her, black, and nobody asks.
            played.Game.WakeAfter = 0.5;
            played.Link.Hold = false;
            World night = played.Game.Run.Stage.World;
            Hacs.Sim.Physics.Wounding.KnockOut(night, night.Fighters[0], new SimEvent { Time = night.Time, Kind = "cold", Attacker = -1, Effects = new List<string>() }, "froze to death", "killed");
            Tick(played, 2);
            Assert.That(played.Link.Current.Down, Is.True);
            Assert.That(played.Link.Current.Cause, Is.EqualTo("cold"), "and the screen can say what it was");
            Tick(played, 6);
            view = played.Link.Current;
            Assert.That(played.Errors, Is.Empty);
            Assert.That(view.Down, Is.False);
            Assert.That(view.Deaths, Is.EqualTo(1));
            Assert.That(view.Who, Is.EqualTo("daughter"));
            Assert.That(view.Choose, Is.Null);
            Assert.That(view.Dark, Is.GreaterThan(0.9), "black again");
            me = played.Game.Run.Stage.World.Fighters[0];
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(me.Crawling, Is.True, "on the floor again");
            Tick(played, 45);
            Assert.That(played.Link.Current.Cry, Is.Not.Null, "and the other runs again");
            view = played.Link.Current;
            // A save keeps who it is.
            string save = view.Save;
            Played again = Start("lastnight", save);
            Tick(again, 2);
            Assert.That(again.Errors, Is.Empty);
            Assert.That(again.Link.Current.Who, Is.EqualTo("daughter"));
            Assert.That(again.Link.Current.Choose, Is.Null, "nobody is asked twice");
            // Left in the middle of the night, by the pause: taken up again as her. (Asked on the card or in the black, nothing is kept.)
            Tick(again, 150);
            again.Link.RequestLeft();
            Tick(again, 2);
            string left = again.Link.Current.Left;
            Assert.That(left, Is.Not.Null, "the night as it stands");
            Played after = Start("lastnight", left);
            Tick(after, 2);
            Assert.That(after.Errors, Is.Empty);
            Assert.That(after.Link.Current.Who, Is.EqualTo("daughter"));
            Assert.That(after.Link.Current.Choose, Is.Null);
            Played fresh = Start("lastnight");
            fresh.Link.RequestLeft();
            Tick(fresh, 2);
            Assert.That(fresh.Link.Current.Left, Is.Null, "nobody chosen: nothing to keep");
        }

        [Test]
        public void AStartThatNamesAStageIsRefusedWithoutAGameAndBattlesNeverSeeOne()
        {
            LiveHostData data = HostData.Value;
            data.Stage = null;
            var errors = new List<string>();
            var host = new LiveHost(data, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]); });
            byte[] start = Encoding.UTF8.GetBytes("{\"stage\":{\"story\":\"yard\"},\"seed\":3}");
            host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Has.Count.EqualTo(1));
            Assert.That(errors[0], Does.Contain("no stage game"));
        }

        [Test]
        public void TheContextPressDoesTheOneThingAtHandAndTheCardSaysIt()
        {
            Played played = Start("yard");
            Tick(played, 1);
            Assert.That(played.Link.Current.Prompt, Is.Null, "nothing within reach at the start");
            StorySpot coat = played.Game.Run.Stage.Place.Spots.Find(s => s.Kind == "take" && s.Id == "coat");
            Put(played, coat.At[0] + 0.5, coat.At[1]);
            Tick(played, 1);
            Assert.That(played.Link.Current.Prompt, Is.EqualTo(new[] { "act.take", "item.coat" }));
            played.Link.RequestAct();
            Tick(played, 1);
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Game.Run.Facts.Held, Does.Contain("coat"));
            Assert.That(played.Link.Current.Prompt, Is.Not.EqualTo(new[] { "act.take", "item.coat" }));
        }

        /// <summary>Leave keeps the night exactly as it stands: asked for as the pause opens, it is answered while the fight is held.</summary>
        [Test]
        public void LeaveKeepsTheNightAsItStands_AnsweredWhileThePauseHoldsTheFight()
        {
            Played played = Start("yard");
            StorySpot coat = played.Game.Run.Stage.Place.Spots.Find(s => s.Kind == "take" && s.Id == "coat");
            Put(played, coat.At[0] + 0.5, coat.At[1]);
            Tick(played, 1);
            played.Link.RequestAct();
            Tick(played, 2);
            double held = played.Game.Run.Stage.World.Time;
            int asked = played.Link.Current.LeftAsked;
            played.Link.RequestLeft();
            Tick(played, 2, null, true);
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Game.Run.Stage.World.Time, Is.EqualTo(held), "the fight is held");
            Assert.That(played.Link.Current.LeftAsked, Is.EqualTo(asked + 1));
            string left = played.Link.Current.Left;
            Assert.That(left, Is.Not.Null);
            double[] stood = (double[])played.Game.Run.Stage.World.Fighters[0].X.Clone();

            Played back = Start("yard", left);
            Assert.That(back.Errors, Is.Empty);
            Assert.That(back.Game.Run.Facts.Held, Does.Contain("coat"), "what he carried");
            Assert.That(back.Game.Run.Stage.World.Fighters[0].X, Is.EqualTo(stood), "where he stood");
        }

        /// <summary>
        /// The chain a player plays: begin, pause, leave for the menu, a battle, back, Continue. One wire all the while, as the game has one: the night kept on the disk is the one he left, and
        /// the new night's first instant is not kept over it for a leaving asked of the night before.
        /// </summary>
        [TestCase("yard")]
        [TestCase("dunnottar")]
        [TestCase("lastnight")]
        public void BeginPauseLeaveABattleBackAndContinue(string story)
        {
            string folder = Path.Combine(Path.GetTempPath(), "hacs-story-chain-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "story-" + story + ".json");
                var wire = new StoryWire();
                Played played = Start(story, null, wire);
                Tick(played, 3);
                if (wire.Current.Choose != null)
                {
                    // (a story that asks who goes: answered, and the black of its opening lain through, breath held; nothing is kept before)
                    wire.RequestWho(wire.Current.Choose[wire.Current.Choose.Length - 1]);
                    Tick(played, 2);
                    wire.Hold = true;
                    for (int i = 0; i < 40 && wire.Current.Dark > 0; i++) Tick(played, 10);
                    wire.Hold = false;
                    Assert.That(wire.Current.Dark, Is.EqualTo(0), "the black has lifted");
                }
                Assert.That(played.Errors, Is.Empty);
                StorySaveFile.Write(path, wire.Current.Save, StoryRun.Reads);        // (the beginning's save, as the screen keeps it)
                wire.RequestLeft();                                                  // the pause opens
                Tick(played, 2, null, true);
                string left = wire.Current.Left;
                Assert.That(left, Is.Not.Null, "nobody is after him: the night is kept as it stands");
                StorySaveFile.Write(path, left, StoryRun.Reads);
                double[] stood = (double[])played.Game.Run.Stage.World.Fighters[0].X.Clone();
                double time = played.Game.Run.Stage.World.Time;

                // The menu, and a battle: the wire says nothing and no stage game stands (StoryHost's Menu branch).
                wire.Publish(null);
                HostData.Value.Stage = null;
                Assert.That(wire.Current, Is.Null);

                // Back, and Continue: the file's night on the same wire.
                StoryKept kept = StorySaveFile.Read(path, StoryRun.Reads);
                Assert.That(kept.Text, Is.EqualTo(left));
                Played back = Start(story, kept.Text, wire);
                Assert.That(back.Errors, Is.Empty);
                Assert.That(back.Game.Run.Stage.World.Fighters[0].X, Is.EqualTo(stood), "where he stood");
                Assert.That(back.Game.Run.Stage.World.Time, Is.EqualTo(time));
                Assert.That(wire.Current.Lost, Is.False);
                Assert.That(wire.Current.Left, Is.Null, "nothing was asked of this night yet");
                Assert.That(wire.Current.LeftAsked, Is.EqualTo(wire.LeftsAsked), "the screen sees no new answer to keep");
                Tick(back, 2);
                Assert.That(back.Errors, Is.Empty);
                Assert.That(wire.Current.Left, Is.Null);

                // A second leaving is asked and answered as the first was.
                wire.RequestLeft();
                Tick(back, 1, null, true);
                Assert.That(wire.Current.Left, Is.Not.Null);
                Assert.That(wire.Current.LeftAsked, Is.EqualTo(wire.LeftsAsked));
            }
            finally { Directory.Delete(folder, true); HostData.Value.Stage = null; }
        }

        /// <summary>The last fire is never overwritten by the kept night: it rides inside it, and is the save the screen has again as soon as the kept night is loaded, so that night is used once.</summary>
        [Test]
        public void TheLastFireIsNeverOverwrittenByTheKeptNight_WhichIsUsedOnce()
        {
            Played played = Start("yard");
            string fire = played.Link.Current.Save;
            StorySpot coat = played.Game.Run.Stage.Place.Spots.Find(s => s.Kind == "take" && s.Id == "coat");
            Put(played, coat.At[0] + 0.5, coat.At[1]);
            Tick(played, 1);
            played.Link.RequestAct();
            Tick(played, 2);
            played.Link.RequestLeft();
            Tick(played, 1, null, true);
            Assert.That(played.Link.Current.Save, Is.EqualTo(fire), "leaving is no fire");

            Played back = Start("yard", played.Link.Current.Left);
            StoryView view = back.Link.Current;
            Assert.That(view.Saves, Is.EqualTo(1), "the screen writes it down");
            Assert.That(view.Save, Is.EqualTo(fire), "the last fire's, not the night just used");
            Played again = Start("yard", view.Save);
            Assert.That(again.Game.Run.Facts.Held, Does.Not.Contain("coat"), "back to the last fire is before the coat");
        }

        [Test]
        public void ARestBeginsTheBoutAgainRoundTheFireAndSaves()
        {
            Played played = Start("yard");
            StorySpot fire = played.Game.Run.Stage.Place.Spots.Find(s => s.Kind == "rest" && s.Id == "lane");
            Put(played, fire.At[0] + 0.8, fire.At[1]);
            Tick(played, 1);
            // (The coat lies by the lane's fire too: the order of the level's context decides; press until the rest is done.)
            int saves = played.Link.Current.Saves;
            World before = played.Game.Run.Stage.World;
            for (int i = 0; i < 4 && played.Readies == 1; i++)
            {
                played.Link.RequestAct();
                Tick(played, 1);
            }
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Readies, Is.EqualTo(2), "the bout begun again");
            Assert.That(played.Game.Run.Stage.World, Is.Not.SameAs(before));
            StoryView view = played.Link.Current;
            Assert.That(view.Bouts, Is.EqualTo(2));
            Assert.That(view.Saves, Is.GreaterThan(saves));
            Assert.That(view.Bell, Is.EqualTo(1), "a bell on");
            Assert.That(played.Game.Run.Facts.Fire, Is.EqualTo("lane"));
            Tick(played, 5);
            Assert.That(played.Errors, Is.Empty, "and it goes on");
            Assert.That(played.Game.Run.Stage.World.Time, Is.GreaterThan(0.4));
        }

        [Test]
        public void ADeathWakesAtTheLastFireAfterAWhile()
        {
            Played played = Start("yard");
            Tick(played, 2);
            played.Game.WakeAfter = 0.5;
            World before = played.Game.Run.Stage.World;
            before.Fighters[0].State = "out";
            Tick(played, 2);
            Assert.That(played.Link.Current.Down, Is.True);
            Assert.That(played.Readies, Is.EqualTo(1), "he lies a while");
            Tick(played, 6);
            Assert.That(played.Errors, Is.Empty);
            Assert.That(played.Readies, Is.EqualTo(2));
            StoryView view = played.Link.Current;
            Assert.That(view.Down, Is.False);
            Assert.That(view.Deaths, Is.EqualTo(1));
            Assert.That(played.Game.Run.Stage.World.Fighters[0].State, Is.EqualTo("up"));
            Assert.That(Array.Exists(view.Told, t => t.Type == "death"), Is.True);
        }

        [Test]
        public void ASaveStartsWhereItWasMade()
        {
            Played first = Start("yard");
            StorySpot coat = first.Game.Run.Stage.Place.Spots.Find(s => s.Kind == "take" && s.Id == "coat");
            Put(first, coat.At[0] + 0.5, coat.At[1]);
            Tick(first, 1);
            first.Link.RequestAct();
            Tick(first, 3);
            string save = first.Game.Run.Save();
            double[] at = (double[])first.Game.Run.Stage.World.Fighters[0].X.Clone();
            Played second = Start("yard", save);
            Assert.That(second.Errors, Is.Empty);
            Assert.That(second.Game.Run.Facts.Same(first.Game.Run.Facts), Is.True);
            Assert.That(second.Game.Run.Facts.Held, Does.Contain("coat"));
            Assert.That(second.Game.Run.Stage.World.Fighters[0].X, Is.EqualTo(at));
            Tick(second, 5);
            Assert.That(second.Errors, Is.Empty, "a loaded world is stepped by the host as a made one");
        }

        [Test]
        public void DunnottarsFirstNightStartsOnTheBlackHillAndIsStepped()
        {
            Played played = Start("dunnottar");
            Assert.That(played.Errors, Is.Empty);
            StoryView view = played.Link.Current;
            Assert.That(view.Area, Is.EqualTo("moor"));
            Assert.That(view.Told[0].Word, Is.EqualTo("say.begin"));
            Assert.That(view.Open, Has.No.Member("fiddle-gate"), "the gate is shut: open are " + string.Join(", ", view.Open));
            TestContext.Out.WriteLine("open at the start: " + string.Join(", ", view.Open));
            Tick(played, 10);
            Assert.That(played.Errors, Is.Empty);
            World world = played.Game.Run.Stage.World;
            Assert.That(world.Fighters.Count, Is.EqualTo(68));
            Assert.That(world.Rules.Rain, Is.True, "the night's rain is the world's rule: wet powder by the simulation's own chances");
            Assert.That(played.Game.Run.Stage.Place.Men.FindAll(m => m.Preset == "dunnottarMatchlock").Count, Is.EqualTo(19), "the gunners are back at the gate and the loops");
            Assert.That(world.Fighters[0].X[P.Pelvis * 3 + 1], Is.EqualTo(48 + 0.95).Within(0.35), "he stands on the hill");
            for (int i = 1; i < world.Fighters.Count; i++) Assert.That(world.Fighters[i].State, Is.EqualTo(played.Game.Run.Stage.Place.Men[i - 1].LiesDead ? "out" : played.Game.Run.Stage.Place.Men[i - 1].Sleeps ? "down" : "up"), "man " + i);
        }

        // He dies with the key held, wakes in his bed, and the player lets it go and presses it anew: he sets out.
        [Test]
        public void AfterADeathAKeyPressedAnewTakesHimOutOfHisBed()
        {
            Played played = Start("lastnight");
            Tick(played, 2);
            played.Link.RequestWho("father");
            Tick(played, 150);
            Fighter Me() => played.Game.Run.Stage.World.Fighters[0];
            double X() => Me().X[P.Pelvis * 3];
            double x = X();
            Tick(played, 60, "\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":0}]");
            TestContext.Out.WriteLine("press: the first time " + (X() - x).ToString("0.00") + " m");
            Assert.That(X() - x, Is.GreaterThan(0.4), "the first press takes him out of his bed");
            played.Game.WakeAfter = 0.5;
            World night = played.Game.Run.Stage.World;
            Hacs.Sim.Physics.Wounding.KnockOut(night, night.Fighters[0], new SimEvent { Time = night.Time, Kind = "cold", Attacker = -1, Effects = new List<string>() }, "froze to death", "killed");
            Tick(played, 10);
            Assert.That(played.Link.Current.Deaths, Is.EqualTo(1));
            x = X();
            Tick(played, 150);
            TestContext.Out.WriteLine("press: the key still held from before the death " + (X() - x).ToString("0.00") + " m");
            Tick(played, 5, "\"keys\":[{\"key\":\"w\",\"down\":false,\"t\":0}]");
            x = X();
            Tick(played, 60, "\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":0}]");
            TestContext.Out.WriteLine("press: pressed anew " + (X() - x).ToString("0.00") + " m, " + Me().State + (Me().Crawling == true ? " creeping" : ""));
            Assert.That(played.Errors, Is.Empty);
            Assert.That(Math.Abs(X() - x), Is.GreaterThan(0.4), "pressed anew it takes him out again");
        }

        [Test]
        public void TheKeysWalkHim()
        {
            Played played = Start("yard");
            Tick(played, 2);
            Fighter me = played.Game.Run.Stage.World.Fighters[0];
            double x = me.X[P.Pelvis * 3];
            // (the page's keys: "w" held, the camera looking east)
            Tick(played, 20, "\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":0}]");
            Assert.That(played.Errors, Is.Empty);
            Assert.That(me.Walking, Is.True, "a stage begins in walk mode");
            Assert.That(me.X[P.Pelvis * 3] - x, Is.GreaterThan(1.0), "two seconds of W took him east");
        }
    }
}
