using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane B4c: the game's ways in. Each mode's entry key (Game/Host/GameEntry.cs), given to the host as the menu's start gives it (`{ entry, seed,
    /// playAs }`), builds its world by the one path and steps live through LiveHost's ticks with no error; the on-hold modes are refused by name;
    /// an entry is plain data (its JSON round-trips) and the world it makes saves and loads through the snapshot codec to the same hash (D56 (3)).
    /// </summary>
    public class GameEntriesTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        /// <summary>One entry of each mode the menu starts (two for the custom battle: the first visit's, and a battle file).</summary>
        private static IEnumerable<TestCaseData> Entries()
        {
            yield return new TestCaseData("{\"mode\":\"battle\",\"key\":\"port\"}", 0).SetName("Entry(battle port)");
            yield return new TestCaseData("{\"mode\":\"battle\",\"key\":\"rebellion\"}", -1).SetName("Entry(battle rebellion, watched)");
            yield return new TestCaseData("{\"mode\":\"custom\"}", 0).SetName("Entry(custom, the first battle)");
            yield return new TestCaseData("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"],\"place\":\"colosseum\"}", 0).SetName("Entry(versus)");
            yield return new TestCaseData("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"],\"place\":\"colosseum\"}", 1).SetName("Entry(sandbox)");
            yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"plate\"}", 0).SetName("Entry(bench)");
            yield return new TestCaseData("{\"mode\":\"tutorial\",\"key\":\"yard\"}", 0).SetName("Entry(tutorial)");
            // (lane INT-1: the bench's other two kinds and the battle tutorial, through Game/Modes' rules)
            yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"knight/sallet\"}", 0).SetName("Entry(bench, armour)");
            yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"katana\"}", 0).SetName("Entry(bench, weapon)");
            yield return new TestCaseData("{\"mode\":\"tutorial\",\"key\":\"battle\"}", 0).SetName("Entry(tutorial, battle)");
        }

        private sealed class Run
        {
            public LiveHost Host;
            public readonly List<string> Errors = new List<string>();
            public int Frames;
        }

        private static Run Start(string entry, double seed, int playAs)
        {
            var run = new Run();
            run.Host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
                if (kind == LivePackets.Frame) run.Frames++;
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":" + seed + ",\"playAs\":" + playAs + "}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            return run;
        }

        /// <summary>A tick of the most steps (LiveHost.WarmUp's): dt, speed 1, the clock, no flags, a camera's view.</summary>
        private static void Tick(Run run, int ticks)
        {
            var o = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            byte[] view = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}");
            for (int i = 0; i < ticks && run.Errors.Count == 0; i++)
            {
                o.Reset();
                o.F64(dt);
                o.F64(1);
                o.F64(i * dt);
                o.U8(0);
                o.Bytes(view);
                byte[] payload = o.Done();
                run.Host.Receive(LivePackets.Tick, payload, payload.Length);
            }
        }

        /// <summary>One tick of the most steps with the player's hands (keys, stick, view) in it.</summary>
        private static void TickWith(Run run, int at, byte[] hands)
        {
            var o = new HrplWriter(256);
            double dt = HostSpec.MostSteps * SimStep.Step;
            o.F64(dt);
            o.F64(1);
            o.F64(at * dt);
            o.U8(0);
            o.Bytes(hands);
            byte[] payload = o.Done();
            run.Host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        /// <summary>Every battle card's key (scenarios.js SCENARIOS), as the menu's Battle Mode starts them.</summary>
        private static IEnumerable<TestCaseData> BattleCards()
        {
            List<string> keys = HostData.Value.Game.Scenarios.Keys();
            for (int i = 0; i < keys.Count; i++) yield return new TestCaseData(keys[i]).SetName("BattleCard(" + keys[i] + ")");
        }

        /// <summary>
        /// Lane B2 (D56): each battle card is started through the host as the menu starts it (watched, so the AI fights both sides) and stepped
        /// 50 ticks (past the setup, into the first moves), with no error packet.
        /// </summary>
        [TestCaseSource(nameof(BattleCards)), Timeout(600000)]
        public void EachBattleCardStartsAndStepsThroughTheHost(string key)
        {
            Run run = Start("{\"mode\":\"battle\",\"key\":\"" + key + "\"}", 3, -1);
            Assert.That(run.Errors, Is.Empty, "the start of " + key);
            Assert.That(run.Host.World, Is.Not.Null, "the bout's world");
            Assert.That(run.Host.World.Fighters.Count, Is.GreaterThanOrEqualTo(2));
            Tick(run, 50);
            Assert.That(run.Errors, Is.Empty, "50 ticks of " + key);
            Assert.That(run.Host.Host.Steps, Is.GreaterThanOrEqualTo(50 * (HostSpec.MostSteps - 1)), "every tick stepped its steps");
            run.Host.Receive(LivePackets.Stop, new byte[0], 0);
        }

        /// <summary>Lane INT-1: the bench and the tutorial are their rules' (Game/Modes): the bout each makes, and none without rules.</summary>
        [Test, Timeout(600000)]
        public void TheBenchAndTheTutorialAreGameModesRules_NoneWithoutThem()
        {
            GameContent content = HostData.Value.Game;
            GameModeRules modes = HostData.Value.Modes;
            GameBout bench = GameEntries.Create(GameEntry.Parse("{\"mode\":\"bench\",\"key\":\"knight/sallet\"}"), 1, content, modes.Of(GameModes.Bench));
            Assert.That(bench.Setup.Posts, Is.InstanceOf<Hacs.Game.Modes.StandPosts>(), "the armour bench stands the gauntlet at its posts");
            Assert.That(bench.World.Fighters.FindAll(f => f.Corner == "blue").Count, Is.EqualTo(4), "the gauntlet's four");
            GameBout yard = GameEntries.Create(GameEntry.Parse("{\"mode\":\"tutorial\"}"), 1, content, modes.Of(GameModes.Tutorial));
            Assert.That(yard.Setup.Mode, Is.EqualTo("tutorial"));
            Assert.That(yard.World.Fighters[0].Body.Inputs.Name, Is.EqualTo("Trainee"), "the yard's trainee");
            GameBout battle = GameEntries.Create(GameEntry.Parse("{\"mode\":\"tutorial\",\"key\":\"battle\"}"), 1, content, modes.Of(GameModes.Tutorial), 0);
            Assert.That(battle.Setup.Mode, Is.EqualTo("level"), "the battle tutorial is fought as a custom battle");
            Fighter general = battle.World.Fighters[(int)battle.World.Commanders["red"].Value];
            Assert.That(battle.World.Fighters.FindAll(f => f.GuardOf == general.Id).Count, Is.EqualTo(2), "his two retainers (randomarmy.js guardRetainer)");
            foreach (string mode in new[] { GameModes.Bench, GameModes.Tutorial })
                Assert.That(() => GameEntries.Create(GameEntry.Parse("{\"mode\":\"" + mode + "\",\"key\":\"plate\"}"), 1, content), Throws.ArgumentException.With.Message.Contains("no rules"), mode);
        }

        /// <summary>main.js `again`: a unit bench's rematch draws a new opponent, never the last (and the same seed asked twice is the same fight).</summary>
        [Test, Timeout(600000)]
        public void TheUnitBench_NeverDrawsTheLastOpponentAgain()
        {
            GameContent content = HostData.Value.Game;
            IGameModeRules rules = HostData.Value.Modes.Of(GameModes.Bench);
            GameEntry entry = GameEntry.Parse("{\"mode\":\"bench\",\"key\":\"plate\"}");
            string last = null;
            for (int seed = 1; seed <= 24; seed++)
            {
                string foe = rules.Match(entry, content, seed).Blue[0].Name;
                Assert.That(foe, Is.Not.EqualTo(last), "seed " + seed);
                Assert.That(rules.Match(entry, content, seed).Blue[0].Name, Is.EqualTo(foe), "the same seed is the same fight");
                last = foe;
            }
        }

        [TestCaseSource(nameof(Entries)), Timeout(600000)]
        public void EachEntryBuildsItsWorldAndStepsLiveWithoutAnError(string entry, int playAs)
        {
            Run run = Start(entry, 3, playAs);
            Assert.That(run.Errors, Is.Empty, "the start");
            Assert.That(run.Host.World, Is.Not.Null, "the bout's world");
            Assert.That(run.Host.Entry.Mode, Is.EqualTo(GameEntry.Parse(entry).Mode));
            Assert.That(run.Host.World.Fighters.Count, Is.GreaterThanOrEqualTo(2));
            Tick(run, 60);
            Assert.That(run.Errors, Is.Empty, "60 ticks of " + HostSpec.MostSteps + " steps");
            Assert.That(run.Host.Host.Steps, Is.GreaterThanOrEqualTo(60 * (HostSpec.MostSteps - 1)), "every tick stepped its steps");
            Assert.That(run.Frames, Is.EqualTo(1 + run.Host.Host.Steps), "a frame each step, and frame 0");
            if (playAs >= 0) Assert.That(run.Host.Host.Command.Player, Is.Not.Null, "the side asked for is played");
            else Assert.That(run.Host.Host.Command.Player, Is.Null, "watched");
            run.Host.Receive(LivePackets.Stop, new byte[0], 0);
            Assert.That(run.Errors, Is.Empty, "the stop");
            Assert.That(run.Host.World, Is.Null, "the bout ended");
        }

        [Test, Timeout(600000)]
        public void ABattleFileIsTheCustomBattleItHolds()
        {
            GameContent content = HostData.Value.Game;
            string file = content.Custom.FirstBattle().Json();
            GameEntry entry = GameEntry.Parse("{\"mode\":\"custom\",\"battle\":" + file + "}");
            GameBout fromFile = GameEntries.Create(entry, 2, content);
            GameBout first = GameEntries.Create(GameEntry.Parse("{\"mode\":\"custom\"}"), 2, content);
            Assert.That(WorldHash.Of(fromFile.World), Is.EqualTo(WorldHash.Of(first.World)), "the first visit's battle, saved as a file and read back, is the same world");
            Run run = Start(entry.Json(), 2, 0);
            Tick(run, 20);
            Assert.That(run.Errors, Is.Empty);
        }

        /// <summary>
        /// D56 C1: the canal town's ground (CUSTOM_BATTLE.maps.canaltown, a getter) is a custom battle the host starts on the wokou court and
        /// steps, the place's first weather its own.
        /// </summary>
        [Test, Timeout(600000)]
        public void ACustomBattleOnTheCanalTownStartsAndStepsThroughTheHost()
        {
            GameContent content = HostData.Value.Game;
            LevelPlain battle = content.Custom.ChangeBattle(content.Custom.FirstBattle(), map: LevelPlain.Of("canaltown"));
            Run run = Start("{\"mode\":\"custom\",\"battle\":" + battle.Json() + "}", 3, -1);
            Assert.That(run.Errors, Is.Empty, "the start");
            Assert.That(run.Host.World, Is.Not.Null, "the bout's world");
            Assert.That(run.Host.World.Fighters.Count, Is.GreaterThanOrEqualTo(2));
            Tick(run, 50);
            Assert.That(run.Errors, Is.Empty, "50 ticks on the canal town");
        }

        /// <summary>
        /// Inside Pyongyang as a custom battle: it is fought on the set battle's own street, its walls and houses solid, by any of the walls' weathers; its men stand on the street, each side in its
        /// half, and it steps.
        /// </summary>
        [Test, Timeout(600000)]
        public void ACustomBattleInsidePyongyangIsFoughtOnTheSetBattlesStreet()
        {
            GameContent content = HostData.Value.Game;
            Assert.That(content.Custom.MapKeys(), Does.Contain(CustomBattles.TownInside));
            Assert.That(content.Custom.CustomWeathersOf(CustomBattles.TownInside).Select(w => w["key"].Text()), Is.EqualTo(content.Custom.CustomWeathersOf("pyongyang").Select(w => w["key"].Text())));
            LevelPlain battle = content.Custom.ChangeBattle(content.Custom.FirstBattle(), map: LevelPlain.Of(CustomBattles.TownInside));
            Run run = Start("{\"mode\":\"custom\",\"battle\":" + battle.Json() + "}", 3, -1);
            Assert.That(run.Errors, Is.Empty, "the start");
            World world = run.Host.World;
            Assert.That(world.Arena.Terrain, Is.Not.Null, "the street's solids");
            // (the simulation stands on the plan turned over in z, SimSpace: solid for solid the set battle's own, and made once)
            TerrainData plan = PlacesPack.FloorOf(content.T, "pyongyang"), floor = world.Arena.Terrain;
            Assert.That(floor.Solids.Select(s => (s.Id, s.Shape, s.Cx, SimSpace.Plan(s.Cz), s.Hu, s.Hv, s.Bottom, s.Top)),
                Is.EqualTo(plan.Solids.Select(s => (s.Id, s.Shape, s.Cx, s.Cz, s.Hu, s.Hv, s.Bottom, s.Top))), "the set battle's own");
            Assert.That(Start("{\"mode\":\"custom\",\"battle\":" + battle.Json() + "}", 4, -1).Host.World.Arena.Terrain, Is.SameAs(floor), "one floor for every bout");
            foreach (Fighter man in world.Fighters)
            {
                Assert.That(man.Corner == "red" ? -man.Root[0] : man.Root[0], Is.InRange(2.5, 26), "in his half");
                Assert.That(PelvisOver(world, man), Is.InRange(0.5, 2.4), "man " + man.Id + " on the ground");
            }
            Tick(run, 50);
            Assert.That(run.Errors, Is.Empty, "50 ticks in the street");
        }

        /// <summary>
        /// A duel opens on every place Deadliest Warrior and the sandbox offer (tables/sandbox.json places) and steps past the first blows: none throws "not ported", each man stands on
        /// the ground drawn there and within the floor.
        /// </summary>
        [TestCaseSource(nameof(DuelPlaces)), Timeout(600000)]
        public void ADuel_OpensAndStepsOnEveryPlaceOffered(string place)
        {
            Run run = Start("{\"mode\":\"versus\",\"red\":[\"mingGuandao\"],\"blue\":[\"ronin\"],\"place\":\"" + place + "\"}", 3, -1);
            Assert.That(run.Errors, Is.Empty, "the start");
            World world = run.Host.World;
            Assert.That(world.Fighters.Count, Is.EqualTo(2));
            foreach (Fighter man in world.Fighters)
            {
                Assert.That(Math.Abs(man.Root[0]), Is.LessThan(world.Arena.HalfX));
                Assert.That(Math.Abs(man.Root[1]), Is.LessThan(world.Arena.HalfZ));
            }
            Tick(run, 120);
            Assert.That(run.Errors, Is.Empty, "120 ticks");
            foreach (Fighter man in world.Fighters) Assert.That(PelvisOver(world, man), Is.InRange(0.1, 1.4), "on the ground, not sunk nor in the air");
        }

        private static IEnumerable<string> DuelPlaces()
        {
            string file = Path.Combine(Repo, "unity", "Assets", "StreamingAssets", "Content", "tables", "sandbox.json");
            return Data.ParseJson(File.ReadAllText(file), "sandbox.json")["tables"]["SANDBOX"]["places"].Items.Select(p => p.Text()).Append(CustomBattles.TownInside);
        }

        private static double PelvisOver(World world, Fighter man)
        {
            int at = P.Pelvis * 3;
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            return man.X[at + 1] - (works != null ? FieldWorks.ReliefAt(works, man.X[at], man.X[at + 2]) : 0);
        }

        /// <summary>Pyongyang's duel is fought where its battles are, before the wall, and the wall is solid: a man put at its foot and pressed into it does not get through.</summary>
        [Test, Timeout(600000)]
        public void ADuelAtPyongyang_StandsBeforeTheWall_AndTheWallIsSolid()
        {
            GameContent content = HostData.Value.Game;
            GameBout duel = GameEntries.Create(GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"mingGuandao\"],\"blue\":[\"ronin\"],\"place\":\"pyongyang\"}"), 3, content);
            Fighter red = duel.World.Fighters[0], blue = duel.World.Fighters[1];
            Assert.That((red.Root[0] + blue.Root[0]) / 2, Is.EqualTo(-33).Within(0.5));
            Assert.That(red.Root[0], Is.LessThan(blue.Root[0]));
            Assert.That(duel.World.Arena.Works.Walls, Is.Not.Empty);
            GridWorks works = FieldWorks.WorksOf(duel.World.Memo, duel.World.Arena);
            foreach (Fighter man in duel.World.Fighters) Assert.That(Math.Abs(man.X[P.LFoot * 3 + 1] - FieldWorks.ReliefAt(works, man.X[P.LFoot * 3], man.X[P.LFoot * 3 + 2])), Is.LessThan(0.3), "his feet on the ground there");
            Run run = Start(duel.Entry.Json(), 3, 0);
            Fighter me = run.Host.World.Fighters[0], foe = run.Host.World.Fighters[1];
            Fighters.PlaceOnFloor(foe, -60, 0, 0, Math.PI);
            Fighters.PlaceOnFloor(me, -0.5, 0, 0, 0);
            byte[] walk = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-6,0],\"at\":[2,0],\"half\":0.6},\"stick\":{\"dx\":0,\"dy\":-1,\"amount\":1}}");
            double most = double.NegativeInfinity;
            for (int i = 0; i < 300; i++)
            {
                TickWith(run, i, walk);
                most = Math.Max(most, me.X[P.Pelvis * 3]);
            }
            Assert.That(run.Errors, Is.Empty);
            Assert.That(most, Is.GreaterThan(-0.4), "he pressed on to it");
            Assert.That(most, Is.LessThan(1.6), "and no farther (the wall's foot is at 1)");
        }

        /// <summary>A duel's opening: for its seconds both stand and nobody strikes, though a man is played; the player's first key ends it.</summary>
        [Test, Timeout(600000)]
        public void ADuelsOpening_HoldsBoth_TillItsTimeOrTheFirstKey()
        {
            const string Entry = "{\"mode\":\"versus\",\"red\":[\"mingGuandao\"],\"blue\":[\"ronin\"],\"place\":\"colosseum\",\"faceOff\":3}";
            Assert.That(GameEntry.Parse(GameEntry.Parse(Entry).Json()).FaceOff, Is.EqualTo(3));
            Run run = Start(Entry, 5, -1);
            World world = run.Host.World;
            double red = world.Fighters[0].Root[0], blue = world.Fighters[1].Root[0];
            while (world.Time < 2.9) Tick(run, 1);
            Assert.That(world.Fighters[0].Root[0], Is.EqualTo(red).Within(0.35));
            Assert.That(world.Fighters[1].Root[0], Is.EqualTo(blue).Within(0.35));
            foreach (SimEvent e in world.Events) Assert.That(e.Kind, Is.Not.EqualTo(EventKinds.Landed).And.Not.EqualTo(EventKinds.Clash));
            double apart = blue - red;
            for (int i = 0; i < 600 && Math.Abs(apart - (world.Fighters[1].Root[0] - world.Fighters[0].Root[0])) < 0.5; i++) Tick(run, 1);
            Assert.That(Math.Abs(apart - (world.Fighters[1].Root[0] - world.Fighters[0].Root[0])), Is.GreaterThanOrEqualTo(0.5), "then they go at each other");
            Run played = Start(Entry, 5, 0);
            Tick(played, 10);
            Assert.That(played.Host.Host.FaceOff, Is.EqualTo(3));
            TickWith(played, 10, Encoding.UTF8.GetBytes("{\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":0.2}]}"));
            Assert.That(played.Host.Host.FaceOff, Is.Zero);
        }

        [TestCase("lastgate"), TestCase("story")]
        public void AModeOnHoldIsRefusedByName(string mode)
        {
            Run run = Start("{\"mode\":\"" + mode + "\"}", 1, -1);
            Assert.That(run.Errors.Count, Is.EqualTo(1));
            Assert.That(run.Errors[0], Does.Contain("on hold"));
            Assert.That(run.Host.World, Is.Null, "no bout");
            Assert.Throws<GameModeOnHoldException>(() => GameEntries.Create(GameEntry.Parse("{\"mode\":\"" + mode + "\"}"), 1, HostData.Value.Game));
        }

        [Test]
        public void AnUnknownModeIsRefused()
        {
            Run run = Start("{\"mode\":\"chess\"}", 1, -1);
            Assert.That(run.Errors.Count, Is.EqualTo(1));
            Assert.That(run.Errors[0], Does.Contain("no game mode 'chess'"));
            Assert.Throws<ArgumentException>(() => GameEntry.Parse("{\"key\":\"port\"}"));
        }

        [Test]
        public void AnEntryIsPlainDataThatRoundTrips()
        {
            string[] texts =
            {
                "{\"mode\":\"battle\",\"key\":\"port\"}",
                "{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"],\"place\":\"colosseum\"}",
                "{\"mode\":\"custom\",\"battle\":{\"map\":\"field\",\"sides\":{\"red\":{\"men\":[]}},\"lead\":null,\"n\":1.5,\"on\":true}}",
                "{\"mode\":\"lastgate\"}",
            };
            foreach (string text in texts) Assert.That(GameEntry.Parse(text).Json(), Is.EqualTo(text));
        }

        [Test, Timeout(600000)]
        public void TheModesEndsAreTheVerdictOrTheirOwnRules()
        {
            Run run = Start("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"]}", 1, -1);
            Assert.That(run.Host.Ended, Is.Null, "a bout just begun goes on");
            IGameModeRules registered = HostData.Value.Modes.Of(GameModes.Tutorial);
            Assert.That(registered, Is.Not.Null, "the tutorial's rules are on every host (Game/Modes ModeRules)");
            HostData.Value.Modes.With(GameModes.Tutorial, new EndsAtOnce());
            try
            {
                Run yard = Start("{\"mode\":\"tutorial\"}", 1, 0);
                Assert.That(yard.Errors, Is.Empty);
                Assert.That(yard.Host.Ended, Is.EqualTo("the yard is done"), "the mode's own rules end it");
                Assert.That(yard.Host.World.Fighters[0].Body.Inputs.Name, Is.EqualTo("Rules' red"), "the bout the rules' match names");
            }
            finally { HostData.Value.Modes.With(GameModes.Tutorial, registered); }
        }

        /// <summary>E-MODES' seam as a fake: its own match (two warriors renamed) and an end at once.</summary>
        private sealed class EndsAtOnce : IGameModeRules
        {
            public GameMatch Match(GameEntry entry, GameContent content, double seed)
            {
                var match = new GameMatch { Place = "colosseum" };
                match.Red.Add(Hacs.Sim.Body.BodyInputs.JsWith(content.Warrior("ronin"), ("name", "Rules' red")));
                match.Blue.Add(content.Warrior("plate"));
                return match;
            }

            public string Ended(World world) => "the yard is done";
        }

        [TestCase("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"]}"), TestCase("{\"mode\":\"battle\",\"key\":\"port\"}"), Timeout(600000)]
        public void TheWorldOfAnEntrySavesAndLoadsToTheSameHash(string entry)
        {
            Run run = Start(entry, 5, 0);
            Tick(run, 10);
            Assert.That(run.Errors, Is.Empty);
            World world = run.Host.World;
            string saved = new SnapshotCodec(HostData.Value.T).Save(world).ToJson();
            World back = new SnapshotCodec(HostData.Value.T).Load(SnapshotDoc.Parse(saved));
            Assert.That(WorldHash.Of(back), Is.EqualTo(WorldHash.Of(world)), "the run's world, saved mid-bout, loads to the same state");
        }
    }
}
