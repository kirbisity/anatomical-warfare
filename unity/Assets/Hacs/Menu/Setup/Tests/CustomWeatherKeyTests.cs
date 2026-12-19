using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// (U-WEATHER) The weather a custom battle's player chose rides the bout (GameBout.WeatherKey, then LiveHost.WeatherKey and the viewer's
    /// PlaceLookApplier), in-process only: a bout that is not a custom battle carries none.
    /// </summary>
    public class CustomWeatherKeyTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static GameBout Bout(GameRequest request) => GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);

        [Test]
        public void ACustomBout_CarriesTheWeatherThePlayerChose_EachOfTheGroundsWeathers()
        {
            SetupDesk desk = SetupDesk.Over(Content);
            int tried = 0;
            foreach (string map in desk.Grounds) // js-for-of
            {
                CustomWeathers weathers = desk.WeathersOf(map);
                foreach (WeatherOption option in weathers.Options) // js-for-of
                {
                    MusterSheet sheet = desk.Custom(map, desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key, option.Key, null, null);
                    GameBout bout = Bout(sheet.Request(seed: 3));
                    Assert.That(bout.WeatherKey, Is.EqualTo(option.Key), map);
                    tried++;
                }
            }
            Assert.That(tried, Is.GreaterThan(1), "at least one ground offers weathers");
        }

        [Test]
        public void ABoutThatIsNotACustomBattle_CarriesNoWeatherKey()
        {
            GameBout bout = Bout(SandboxSetup.Of(Content).ToRequest());
            Assert.That(bout.WeatherKey, Is.Null);
        }

        [Test]
        public void ALiveBattleBout_ExposesItsRealPlace_WhileTheRecordedHeaderStaysBlank()
        {
            SetupDesk desk = SetupDesk.Over(Content);
            foreach (string card in new[] { "agincourt", "catalaunian" }) // js-for-of
            {
                GameBout bout = Bout(desk.Battle(card).Request(seed: 3));
                var spec = new Hacs.Game.Frames.HrplSpec { Title = "t", Key = "k", Place = bout.Place, Stride = 1 };
                // (what LiveEncoder keeps as PlaceKey, beside the header it writes)
                Hacs.Sim.Engine.IBoutView view = bout.World;
                string key = Hacs.Game.Frames.HrplHeaderRecords.PlaceKeyOf(spec.Place, view.Arena.Place, view.Arena.Ring);
                Assert.That(key, Is.EqualTo(bout.Place), card);
                Assert.That(key, Is.Not.Empty, card);
                Assert.That(Hacs.Game.Frames.HrplHeaderRecords.Arena(view, spec).Place, Is.Empty, card + ": the header blanks it, the key does not");
            }
        }

        [Test]
        public void ThePlaceKey_IsTheHeadersOwnExpression()
        {
            Assert.That(Hacs.Game.Frames.HrplHeaderRecords.PlaceKeyOf("legion", "field", false), Is.EqualTo("legion"));
            Assert.That(Hacs.Game.Frames.HrplHeaderRecords.PlaceKeyOf(null, "field", false), Is.EqualTo("field"));
            Assert.That(Hacs.Game.Frames.HrplHeaderRecords.PlaceKeyOf(null, null, true), Is.EqualTo("ring"));
            Assert.That(Hacs.Game.Frames.HrplHeaderRecords.PlaceKeyOf(null, null, false), Is.EqualTo(""));
        }

        [Test]
        public void TheKeyIsReadDefensively_NullDataAndMissingStepsAreNull()
        {
            Assert.That(GameEntries.WeatherKeyOf(null), Is.Null);
            Assert.That(GameEntries.WeatherKeyOf(LevelPlain.Object()), Is.Null);
            Assert.That(GameEntries.WeatherKeyOf(LevelPlain.Object(("weather", LevelPlain.Null))), Is.Null);
            LevelPlain town = LevelPlain.Object(("name", LevelPlain.Of("rain")));
            Assert.That(GameEntries.WeatherKeyOf(LevelPlain.Object(("weather", LevelPlain.Object(("town", town))))), Is.EqualTo("rain"));
        }
    }
}
