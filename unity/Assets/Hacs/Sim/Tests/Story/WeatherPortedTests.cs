// test/weather.test.js (slice B3-S2), its six cases: the same levels, assertions and tolerances, over the source's data (SCENARIOS, WEATHER_MIST: the
// generated ScenariosTables; PLACE_ARENAS: PlaceArenas). What a case reads that no C# table holds yet (env/config.js PLACE_ENV's weather, sun, variants and
// ENV_WEATHER; props/jiangnan.js JIANGNAN_PLAN; props/edomansion.js EDO_MANSION_PLAN: the places' presentation data, lane L0 / the places) it names: the
// assertions that do not read it run first, then the case is Inconclusive naming what is missing.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class WeatherPortedTests
    {
        private static readonly Lazy<DataNode> Scenarios = new Lazy<DataNode>(() => ScenariosTables.Load().Tables["SCENARIOS"]);
        private static readonly Lazy<DataNode> Mist = new Lazy<DataNode>(() => ScenariosTables.Load().Tables["WEATHER_MIST"]);

        private static DataNode Level(string id) => Scenarios.Value[id];

        private static bool Present(DataNode node, string key) => node.Has(key) && !node[key].IsNull;

        private const string NoPlaceEnv = "waits on the places' presentation data (env/config.js PLACE_ENV weather, sun and variants, ENV_WEATHER: no C# table; lane L0 / the places)";

        /// <summary>:5 the misty levels are the two wokou levels, the rebellion, Sekigahara, Sarhu ..., Pyongyang, in its own town, is not fogged.</summary>
        [Test]
        public void TheMistyLevelsAreTheTwoWokouLevelsTheRebellionSekigaharaSarhuMohiAndNanjingCantonAndSanyuanliPaviaAndPier9PyongyangInItsOwnTownIsNotFogged()
        {
            var misty = new List<string>();
            foreach (var entry in Scenarios.Value.Members) // js-for-of
            {
                DataNode weather = Present(entry.Value, "weather") ? entry.Value["weather"] : null;
                if (weather != null && weather.IsObject && Present(weather, "fog")) misty.Add(entry.Key);
            }
            misty.Sort(StringComparer.Ordinal);
            Assert.That(misty, Is.EqualTo(new[] { "byeokjegwan", "canton", "mohi", "nagashino", "nanjing", "pavia", "port", "qiJiguang", "rebellion", "sanyuanli", "sarhu", "sekigahara", "shiroyama", "wokou" }));
            // Pier 9's fog is a night fog: dim and warm (the sodium light in it), and the lamps glow.
            DataNode sea = Level("port")["weather"];
            double colour = sea["colour"].Number();
            double r = ((long)colour >> 16) & 255, g = ((long)colour >> 8) & 255, b = (long)colour & 255;
            Assert.That(r >= g && g >= b && r < 80, Is.True, "dim warm grey");
            Assert.That(sea["halos"].Bool(), Is.True);
            // (Fought in the town's gate square since 2026-11-20, under the place's own weathers: places/pyongyang.js.)
            Assert.That(Level("pyongyang")["scene"].Text(), Is.EqualTo("pyongyangtown"));
            Assert.That(Present(Level("pyongyang"), "weather"), Is.False);
        }

        /// <summary>:21 the Forty-seven Rōnin are fought in Kira's mansion: its own snowy moonlit night, the floor clear of its walls, the two gates where the two bands start.</summary>
        [Test]
        public void TheFortySevenRoninAreFoughtInKirasMansionItsOwnSnowyMoonlitNightTheFloorClearOfItsWallsTheTwoGatesWhereTheTwoBandsStart()
        {
            DataNode level = Level("ronin47");
            Assert.That(level["scene"].Text(), Is.EqualTo("edoMansion"));
            // (No weather of the level's own: a dim or coloured one would turn the open air off; the place brings its night.)
            Assert.That(Present(level, "weather"), Is.False);
            Arena floor = new PlaceArenas(ArenaSizeTables.Load(name => SimFiles.Read("Data", name))).Of("edoMansion");
            Assert.That(level["arena"]["halfX"].Number() <= floor.HalfX && level["arena"]["halfZ"].Number() <= floor.HalfZ, Is.True);
            Assert.Inconclusive("waits on env/config.js PLACE_ENV.edoMansion (weather 'snow', weatherHere fall and grade) and props/edomansion.js EDO_MANSION_PLAN (nagaya, hall, lanterns, pines, gate): no C# tables (lane L0 / the places)");
        }

        /// <summary>:35 the mist is light and its far edge leaves the sky inside the camera's reach.</summary>
        [Test]
        public void TheMistIsLightAndItsFarEdgeLeavesTheSkyInsideTheCamerasReach()
        {
            foreach (var entry in Mist.Value.Members) // js-for-of
            {
                string id = entry.Key;
                double near = entry.Value[0].Number(), far = entry.Value[1].Number();
                Assert.That(near >= 0 && near < far, Is.True, id + ": near " + near + " before far " + far);
                // The camera's far plane comes in to just past the fog's far edge: the sky dome (radius 40) and the photograph (30) must stay inside it.
                Assert.That(far, Is.GreaterThanOrEqualTo(45), id + ": fog far " + far + " m");
                // Light: the far edge of the level's own fighting floor is at most half fogged from its centre.
                DataNode arena = Level(id)["arena"];
                double edge = JsMath.Hypot(arena["halfX"].Number(), arena["halfZ"].Number());
                Assert.That((edge - near) / (far - near), Is.LessThanOrEqualTo(0.5), id + ": " + Math.Round((edge - near) / (far - near) * 100) + "% at the floor's corner");
            }
        }

        /// <summary>:50 the wokou levels are fought in the water town, the floor clear of the houses, the canal and the bridge.</summary>
        [Test]
        public void TheWokouLevelsAreFoughtInTheWaterTownTheFloorClearOfTheHousesTheCanalAndTheBridge()
        {
            foreach (string id in new[] { "wokou", "qiJiguang" }) Assert.That(Level(id)["scene"].Text(), Is.EqualTo("jiangnan"));
            Assert.Inconclusive("waits on props/jiangnan.js JIANGNAN_PLAN (canal, west, east, north): no C# table (lane L0 / the places)");
        }

        /// <summary>:62 the Hun River (story chapter 8) is fought in the open field's own evening: no weather of its own, the place's clear day with the sun 7 degrees up.</summary>
        [Test]
        public void TheHunRiverIsFoughtInTheOpenFieldsOwnEveningNoWeatherOfItsOwnThePlacesClearDayWithTheSun7DegreesUp()
        {
            StoryBattle hunriver = StoryBattleFixture.Battle("hunriver");
            StorySetup setup = hunriver.Setup(StoryBattleFixture.Life(hunriver, "officer"), 1);
            Assert.That(StoryJs.Get(setup.View, "scene").Text, Is.EqualTo("sarhu"));
            Assert.That(StoryJs.Get(setup.View, "weather").Kind, Is.EqualTo(JsKind.Null), "no mist for the smoke: the open air shows the place's own day");
            Assert.Inconclusive(NoPlaceEnv + ": PLACE_ENV.sarhu.weather 'clear', sun.elevation 7");
        }

        /// <summary>:72 a level may name an open-air weather (rain, snow) and a place variant on its weather; Agincourt is its own grey wet place.</summary>
        [Test]
        public void ALevelMayNameAnOpenAirWeatherRainSnowAndAPlaceVariantOnItsWeatherAgincourtIsItsOwnGreyWetPlace()
        {
            Assert.That(Level("sanyuanli")["weather"]["env"].Text(), Is.EqualTo("rain"));
            Assert.That(Level("agincourt")["scene"].Text(), Is.EqualTo("agincourt"));
            Assert.That(Level("tumu")["scene"].Text(), Is.EqualTo("mobei"));
            Assert.Inconclusive(NoPlaceEnv + ": ENV_WEATHER.rain, PLACE_ENV variants (drift, trees, sun) and PLACE_ENV.agincourt");
        }
    }
}
