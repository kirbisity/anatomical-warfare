using System;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The versus screen's side and place (VersusStage): each rides on the request to the host's bout (PlayAs, place), and a rematch is the same
    /// fight with the next seed. Each is run from Request() to the bout, as CustomGeneralTests does.
    /// </summary>
    public class VersusStageTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static GameBout Bout(GameRequest request) =>
            GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);

        private static GameRequest Made(VersusStage stage, int seed = 5)
        {
            VersusFighters view = VersusFighters.Of(Content);
            return stage.Request(view, FighterPick.Roster(view.IndexOf("plate")), FighterPick.Roster(view.IndexOf("tosei")), seed);
        }

        [Test]
        public void ADefaultStage_IsTheColosseum_PlayingRed()
        {
            var stage = new VersusStage();
            Assert.That(stage.Place, Is.EqualTo("colosseum"));
            Assert.That(stage.PlayAs, Is.EqualTo(0));
            Assert.That(stage.PlaceIndex, Is.GreaterThanOrEqualTo(0));
            foreach (string place in VersusStage.PlaceKeys) Assert.That(SetupFixture.Content.Sandbox.Places, Does.Contain(place), "a duel's place is one the sandbox offers");
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        public void TheSidePlayed_ReachesTheBout(int side)
        {
            var stage = new VersusStage();
            stage.SetPlayAs(side);
            GameRequest request = Made(stage);
            Assert.That(request.PlayAs, Is.EqualTo(side));
            Assert.That(GameRequest.FromJson(request.ToJson()).PlayAs, Is.EqualTo(side));
            GameBout bout = Bout(request);
            int player = bout.PlayerOf(request.PlayAs);
            if (side < 0) { Assert.That(player, Is.EqualTo(-1), "watching: nobody is played"); return; }
            Assert.That(player, Is.GreaterThanOrEqualTo(0));
            foreach (var f in bout.World.Fighters)
                if (f.Id == player) Assert.That(f.Corner, Is.EqualTo(side == 1 ? "blue" : "red"));
        }

        [Test]
        public void TheSidePlayed_AlsoRidesTheLiveHandOver()
        {
            var stage = new VersusStage();
            stage.SetPlayAs(-1);
            LiveLaunch.Request(Made(stage));
            Assert.That(LiveLaunch.Take(out int playAs), Is.Not.Null);
            Assert.That(playAs, Is.EqualTo(-1));
            stage.SetPlayAs(1);
            LiveLaunch.Request(Made(stage));
            LiveLaunch.Take(out playAs);
            Assert.That(playAs, Is.EqualTo(1));
        }

        [Test]
        public void EveryPlaceTheStageOffers_ReachesTheBout()
        {
            foreach (string place in VersusStage.PlaceKeys)
            {
                var stage = new VersusStage();
                stage.SetPlace(place);
                GameRequest request = Made(stage);
                Assert.That(request.Place, Is.EqualTo(place));
                GameBout bout = Bout(GameRequest.FromJson(request.ToJson()));
                Assert.That(bout.Place, Is.EqualTo(place));
                Assert.That(bout.World.Fighters.Count, Is.EqualTo(2), place);
            }
        }

        [Test]
        public void TheWeatherAndHour_AreThePlaceChosens_AndAnotherPlaceForgetsThem()
        {
            var stage = new VersusStage();
            stage.Weather = "snow";
            Assert.That(stage.WeatherAsked, Is.Null, "no place chosen: the fighters' own");
            stage.SetPlace("pyongyang");
            stage.Weather = "snow";
            stage.Hour = "late";
            Assert.That((stage.WeatherAsked, stage.HourAsked), Is.EqualTo(("snow", "late")));
            Assert.That(Made(stage).FaceOff, Is.EqualTo(VersusStage.FaceOff));
            stage.SetPlace("canaltown");
            Assert.That((stage.WeatherAsked, stage.HourAsked), Is.EqualTo(((string)null, (string)null)));
        }

        [Test]
        public void APlaceTheStageDoesNotOffer_IsRefused()
        {
            var stage = new VersusStage();
            Assert.Throws<ArgumentException>(() => stage.SetPlace("moon"));
            Assert.Throws<ArgumentOutOfRangeException>(() => stage.SetPlace(VersusStage.PlaceKeys.Count));
            Assert.Throws<ArgumentOutOfRangeException>(() => stage.SetPlayAs(2));
            Assert.That(stage.Place, Is.EqualTo("colosseum"));
        }

        [Test]
        public void ASavedFighterToo_FightsInTheChosenPlaceAndSide()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var stage = new VersusStage();
            stage.SetPlace("meadow");
            stage.SetPlayAs(1);
            GameRequest request = stage.Request(view, FighterPick.Kept(view.Saved(view.IndexOf("plate"))), FighterPick.Roster(view.IndexOf("tosei")), 3);
            Assert.That(request.FightersJson, Is.Not.Null);
            GameBout bout = Bout(request);
            Assert.That(bout.Place, Is.EqualTo("meadow"));
            Assert.That(request.PlayAs, Is.EqualTo(1));
            Assert.That(bout.World.Fighters.Count, Is.EqualTo(2));
        }

        [Test]
        public void TheStage_KeepsTheLastPicks_ForTheReturn()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var stage = new VersusStage();
            Assert.That(stage.Red, Is.Null);
            FighterPick red = FighterPick.Roster(view.IndexOf("plate")), blue = FighterPick.Roster(view.IndexOf("tosei"));
            stage.Request(view, red, blue, 1);
            Assert.That(stage.Red, Is.SameAs(red));
            Assert.That(stage.Blue, Is.SameAs(blue));
        }

        [Test]
        public void ARematch_IsTheSameFightWithTheNextSeed()
        {
            var stage = new VersusStage();
            stage.SetPlace("town");
            stage.SetPlayAs(-1);
            GameRequest first = Made(stage, 41);
            LiveLaunch.Request(first);
            LiveLaunch.Take(out _);
            GameRequest again = LiveLaunch.Rematch();
            Assert.That(again, Is.Not.Null);
            Assert.That(again, Is.Not.SameAs(first));
            Assert.That(again.Seed, Is.EqualTo(42));
            Assert.That(first.Seed, Is.EqualTo(41), "the first request is not changed");
            Assert.That(again.Place, Is.EqualTo("town"));
            Assert.That(again.PlayAs, Is.EqualTo(-1));
            Assert.That(again.Red, Is.EqualTo(first.Red));
            Assert.That(again.Blue, Is.EqualTo(first.Blue));
            Assert.That(again.Title, Is.EqualTo(first.Title));
            Assert.That(again.Rematch(41).ToJson(), Is.EqualTo(first.ToJson()), "only the dice differ");

            // handed over for the live scene to take, and a second rematch runs the seed after
            Assert.That(LiveLaunch.Take(out int playAs), Is.Not.Null);
            Assert.That(playAs, Is.EqualTo(-1));
            LiveLaunch.Request(again);
            LiveLaunch.Take(out _);
            Assert.That(LiveLaunch.Rematch().Seed, Is.EqualTo(43));
            LiveLaunch.Take(out _);

            GameBout bout = Bout(again);
            Assert.That(bout.Place, Is.EqualTo("town"));
            Assert.That(bout.World.Fighters.Count, Is.EqualTo(2));
        }

        [Test]
        public void ARematchOfASavedFighterBout_KeepsHisInputs()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var stage = new VersusStage();
            GameRequest first = stage.Request(view, FighterPick.Kept(view.Saved(view.IndexOf("plate"))), FighterPick.Roster(view.IndexOf("tosei")), 7);
            GameRequest again = first.Rematch(8);
            Assert.That(again.FightersJson, Is.EqualTo(first.FightersJson));
            Assert.That(Bout(again).World.Fighters.Count, Is.EqualTo(2));
        }
    }
}
