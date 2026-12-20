using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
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
