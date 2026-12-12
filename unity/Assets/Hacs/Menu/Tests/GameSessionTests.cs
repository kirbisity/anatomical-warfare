using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// Lane B4c: the run of the game from the menu through a mode and back (GameSession), the requests of every mode and the start packets they make
    /// (GameRequest: the host's `entry`), and the hand-over to the live scene (LiveLaunch).
    /// </summary>
    public sealed class GameSessionTests
    {
        private static IEnumerable<TestCaseData> Requests()
        {
            yield return new TestCaseData(GameRequest.Battle("port")).SetName("Run(battle)");
            yield return new TestCaseData(GameRequest.Custom()).SetName("Run(custom)");
            yield return new TestCaseData(GameRequest.Versus("plate", "tosei", "colosseum")).SetName("Run(versus)");
            yield return new TestCaseData(GameRequest.Sandbox(new[] { "murmillo" }, new[] { "retiarius" })).SetName("Run(sandbox)");
            yield return new TestCaseData(GameRequest.Bench("plate")).SetName("Run(bench)");
            yield return new TestCaseData(GameRequest.Tutorial()).SetName("Run(tutorial)");
            yield return new TestCaseData(GameRequest.OfDuel(Duels.Find("duel-colosseum"), 0)).SetName("Run(duel)");
        }

        [TestCaseSource(nameof(Requests))]
        public void EachModeRunsFromTheMenuThroughLoadingToItsEndAndBackToTheMenu(GameRequest request)
        {
            var session = new GameSession();
            var phases = new List<GamePhase>();
            session.Changed += phases.Add;
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Menu));
            Assert.That(session.Begin(request, out string refusal), Is.True, refusal);
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Loading));
            Assert.That(session.Request, Is.SameAs(request));
            Assert.That(session.Begin(GameRequest.Battle("port"), out refusal), Is.False, "one run at a time");
            session.End("too soon");
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Loading), "no end before the first frame");
            session.Loaded();
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Playing));
            session.End("red wins");
            session.End("seen twice");
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Ended));
            Assert.That(session.Outcome, Is.EqualTo("red wins"));
            session.BackToMenu();
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Menu));
            Assert.That(session.Request, Is.Null);
            Assert.That(phases, Is.EqualTo(new[] { GamePhase.Loading, GamePhase.Playing, GamePhase.Ended, GamePhase.Menu }));
            Assert.That(session.Runs, Is.EqualTo(1));
            Assert.That(session.Ended, Is.EqualTo(1));
            Assert.That(session.Begin(request, out refusal), Is.True, "and the next run begins from the menu");
        }

        [Test]
        public void LeavingMidRunReturnsToTheMenuFromAnyPhase()
        {
            var session = new GameSession();
            session.Begin(GameRequest.Versus("plate", "tosei"), out _);
            session.BackToMenu();
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Menu), "from loading");
            session.Begin(GameRequest.Versus("plate", "tosei"), out _);
            session.Loaded();
            session.BackToMenu();
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Menu), "from playing");
            Assert.That(session.Ended, Is.EqualTo(0));
        }

        [TestCase(GameModeKeys.Story, "story"), TestCase(GameModeKeys.LastGate, "Last Stand Squad")]
        public void TheModesOnHoldAreRefusedByName(string mode, string named)
        {
            var session = new GameSession();
            Assert.That(session.Begin(new GameRequest { Mode = mode }, out string refusal), Is.False);
            Assert.That(refusal, Does.Contain(named));
            Assert.That(refusal, Does.Contain("on hold"));
            Assert.That(session.Phase, Is.EqualTo(GamePhase.Menu));
            Assert.That(session.Begin(new GameRequest { Mode = "chess" }, out refusal), Is.False);
            Assert.That(refusal, Does.Contain("no 'chess' mode"));
        }

        [Test]
        public void EachRequestWritesTheEntryTheHostReads()
        {
            Assert.That(GameRequest.Battle("port").EntryJson(), Is.EqualTo("{\"mode\":\"battle\",\"key\":\"port\"}"));
            Assert.That(GameRequest.Custom().EntryJson(), Is.EqualTo("{\"mode\":\"custom\"}"));
            Assert.That(GameRequest.Custom("{\"map\":\"field\"}").EntryJson(), Is.EqualTo("{\"mode\":\"custom\",\"battle\":{\"map\":\"field\"}}"));
            Assert.That(GameRequest.Versus("plate", "tosei", "colosseum").EntryJson(), Is.EqualTo("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"],\"place\":\"colosseum\"}"));
            Assert.That(GameRequest.Sandbox(new[] { "murmillo", "secutor" }, new[] { "retiarius" }).EntryJson(), Is.EqualTo("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"]}"));
            Assert.That(GameRequest.Bench("plate").EntryJson(), Is.EqualTo("{\"mode\":\"bench\",\"key\":\"plate\"}"));
            Assert.That(GameRequest.Tutorial("battle").EntryJson(), Is.EqualTo("{\"mode\":\"tutorial\",\"key\":\"battle\"}"));
            Assert.That(GameRequest.OfDuel(Duels.Find("duel-sengoku"), 0).EntryJson(), Is.Null, "a named duel is no entry");
            Assert.Throws<System.FormatException>(() => GameRequest.Custom("[1]").EntryJson(), "a battle file is an object");
        }

        [Test]
        public void TheStartPacketIsTheNamedFightsAsBeforeOrTheEntrys()
        {
            // (a named duel's start is byte for byte what LiveWatch wrote before: the recorded sessions are such starts)
            Assert.That(GameRequest.StartJson("duel-sengoku", 7, 0), Is.EqualTo("{\"fight\":\"duel-sengoku\",\"seed\":7,\"command\":{\"player\":0}}"));
            Assert.That(GameRequest.StartJson("duel-colosseum", 152, -1), Is.EqualTo("{\"fight\":\"duel-colosseum\",\"seed\":152}"));
            string entry = GameRequest.Battle("port").FightOrEntry;
            Assert.That(GameRequest.StartJson(entry, 3, 1), Is.EqualTo("{\"entry\":{\"mode\":\"battle\",\"key\":\"port\"},\"seed\":3,\"playAs\":1}"));
            Assert.That(GameRequest.OfDuel(Duels.Find("duel-sengoku"), 0).FightOrEntry, Is.EqualTo("duel-sengoku"));
        }

        [Test]
        public void TheHandOverCarriesTheRequestToTheLiveScene()
        {
            Duel handed = LiveLaunch.Request(GameRequest.Bench("plate", seed: 4));
            Assert.That(LiveLaunch.Pending, Is.True);
            Duel taken = LiveLaunch.Take(out int playAs);
            Assert.That(taken, Is.SameAs(handed));
            Assert.That(taken.Fight, Is.EqualTo("{\"mode\":\"bench\",\"key\":\"plate\"}"));
            Assert.That(taken.Seed, Is.EqualTo(4));
            Assert.That(playAs, Is.EqualTo(0));
            Assert.That(LiveLaunch.Pending, Is.False);
        }

        [Test]
        public void TheSessionAndItsRequestArePlainDataThatRoundTrips()
        {
            var session = new GameSession();
            GameRequest request = GameRequest.Custom("{\"map\":\"field\",\"sides\":{\"red\":{\"men\":[{\"unit\":\"plate\",\"x\":1.5}]}},\"lead\":null,\"on\":true}", seed: 9);
            request.Title = "A \"quoted\" title";
            session.Begin(request, out _);
            session.Loaded();
            session.End("blue wins (knockout)");
            string json = session.ToJson();
            GameSession back = GameSession.FromJson(json);
            Assert.That(back.Phase, Is.EqualTo(GamePhase.Ended));
            Assert.That(back.Outcome, Is.EqualTo("blue wins (knockout)"));
            Assert.That(back.Runs, Is.EqualTo(1));
            Assert.That(back.Ended, Is.EqualTo(1));
            Assert.That(back.Request.ToJson(), Is.EqualTo(request.ToJson()));
            Assert.That(back.ToJson(), Is.EqualTo(json));
            Assert.That(back.Request.EntryJson(), Is.EqualTo(request.EntryJson()));
            Assert.That(GameSession.FromJson(new GameSession().ToJson()).Phase, Is.EqualTo(GamePhase.Menu));
        }
    }
}
