using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The side pick before a battle card starts (main.js askSide), the loading card's lines (levelLoadInfo) and the parked Sekigahara row (gone).</summary>
    public class SidePickTests
    {
        [Test]
        public void TheThreeAnswersAreTheRequestsPlayAs()
        {
            Assert.That(SidePick.Choices, Is.EqualTo(new[] { SideChoice.Red, SideChoice.Blue, SideChoice.Watch }));
            Assert.That(SidePick.PlayAs(SideChoice.Red), Is.EqualTo(0));
            Assert.That(SidePick.PlayAs(SideChoice.Blue), Is.EqualTo(1));
            Assert.That(SidePick.PlayAs(SideChoice.Watch), Is.EqualTo(-1));
            foreach (SideChoice choice in SidePick.Choices) Assert.That(SidePick.Of(SidePick.PlayAs(choice)), Is.EqualTo(choice));
        }

        [Test]
        public void TheAnswerIsCarriedToTheRequestAndItsRematch()
        {
            foreach (SideChoice choice in SidePick.Choices)
            {
                GameRequest request = SidePick.Apply(GameRequest.Battle("agincourt"), choice);
                Assert.That(request.PlayAs, Is.EqualTo(SidePick.PlayAs(choice)));
                Assert.That(request.Rematch(9).PlayAs, Is.EqualTo(SidePick.PlayAs(choice)), "Again keeps the side");
                Assert.That(GameRequest.FromJson(request.ToJson()).PlayAs, Is.EqualTo(SidePick.PlayAs(choice)));
            }
        }

        [Test]
        public void EveryAnswerHasWordsInBothLanguages()
        {
            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
            {
                Strings strings = TestData.LoadStrings(lang);
                foreach (SideChoice choice in SidePick.Choices)
                    Assert.That(strings.T(SidePick.WordKey(choice)), Is.Not.EqualTo(SidePick.WordKey(choice)).And.Not.Empty, lang + " " + choice);
                Assert.That(strings.T("fight.pickSide"), Is.Not.EqualTo("fight.pickSide"));
                Assert.That(strings.T("menu.home.parked"), Is.Not.EqualTo("menu.home.parked"));
            }
        }

        [Test]
        public void TheLoadingCardCarriesTheBattlesPlaceAndBlurb_AndKeepsThemForARematch()
        {
            MenuCatalog catalog = TestData.Catalog();
            Battle battle = catalog.Battles["agincourt"];
            Strings strings = TestData.LoadStrings(Lang.En);
            GameRequest request = GameRequest.Battle("agincourt");
            LoadInfo.ForBattle(request, battle, strings);
            Assert.That(request.Kicker, Is.EqualTo(battle.Place).And.Not.Empty);
            Assert.That(request.Line, Is.EqualTo(battle.Blurb.Pick(Lang.En)).And.Not.Empty);

            GameRequest again = request.Rematch(2);
            Assert.That(again.Kicker, Is.EqualTo(request.Kicker));
            Assert.That(again.Line, Is.EqualTo(request.Line));
            Assert.That(request.EntryJson(), Does.Not.Contain("kicker"), "the host's entry does not carry the words");

            LoadInfo.ForBattle(request = GameRequest.Battle("agincourt"), null, strings);
            Assert.That(request.Kicker, Is.Null);
        }

        [Test]
        public void SekigaharaIsNoStaleDuelRowAndOnlyTheLiveDuelsAreListed()
        {
            foreach (Duel duel in Duels.All) Assert.That(duel.Live, Is.True, duel.Key);
            Assert.That(Duels.Find("sekigahara"), Is.Null);
            Assert.That(Duels.All.Count, Is.EqualTo(2));
        }

        [Test]
        public void TheStoryAndTheLastStandAreOnHold()
        {
            Assert.That(GameModeKeys.OnHold(GameModeKeys.Story), Is.True);
            Assert.That(GameModeKeys.OnHold(GameModeKeys.LastGate), Is.True);
        }
    }
}
