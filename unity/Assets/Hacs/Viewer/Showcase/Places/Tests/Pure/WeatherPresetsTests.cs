using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Viewer.Env;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The one weather's presets (owner, 2026-12-18: one weather system, each battle and place picks a preset of it). A custom battle's weather key
    // (level.Data["weather"]["town"]["name"], custombattle.js customLevel :303) picks its ground's preset; a missing or unknown key is the place's default.
    // No Unity: runs in dotnet (unity/dotnet-places) and in the editor. The content's side (the keys a ground offers) is Sim's CustomBattleTests'.
    public class WeatherPresetsTests
    {
        // custombattle.js customPyongyang().weathers and customCanalTown().weathers, the content's default first; each to the open air's weather it is drawn under
        private static readonly (string place, string key, string weather)[] Table =
        {
            ("pyongyang", "snow", "siegesnow"), ("pyongyang", "dawn", "siegedawn"), ("pyongyang", "morning", "siegemorning"), ("pyongyang", "late", "siegelate"),
            ("pyongyang", "overcast", "siegeovercast"), ("pyongyang", "hazy", "siegesnowhazy"), ("pyongyang", "bare", "clear"),
            ("canaltown", "damp", "canalmist"), ("canaltown", "rain", "canalshowers"), ("canaltown", "dry", "canalcloudy"),
        };

        private static IEnumerable<object[]> Rows()
        {
            foreach ((string place, string key, string weather) in Table) yield return new object[] { place, key, weather };
        }

        // a level's data as customLevel writes it: { ..., weather: { town: { name: key } } }
        private static LevelPlain LevelWith(string key) =>
            LevelPlain.Object(("scene", LevelPlain.Of("pyongyang")), ("weather", LevelPlain.Object(("town", LevelPlain.Object(("name", LevelPlain.Of(key)))))));

        [TestCaseSource(nameof(Rows))]
        public void EachCustomWeatherKeyInTheLevelsDataPicksItsGroundsPreset(string place, string key, string weather)
        {
            LevelPlain data = LevelWith(key);
            Assert.That(WeatherPresets.KeyOf(data), Is.EqualTo(key));
            WeatherPreset p = WeatherPresets.ForLevel(place, data);
            Assert.That(p, Is.Not.Null, place + "/" + key);
            Assert.That(p.Key, Is.EqualTo(place + "/" + key));
            Assert.That(p.Name, Is.EqualTo(key));
            Assert.That(p.Weather, Is.Not.Null);
            Assert.That(p.Weather.Name, Is.EqualTo(weather));
            Assert.That(p.Overlay, Is.False, "a custom battle's weather is drawn through the open air");
            Assert.That(p.Ground, Is.Not.Null, "the town kit's ground for the key (PYONGYANG_WEATHER, CANAL_TOWN_WEATHER)");
            Assert.That(p.Ground.Name, Is.EqualTo(key));
        }

        [TestCaseSource(nameof(Rows))]
        public void EachPresetResolvesThroughTheOneWeatherAndMovesTheFamilysLook(string place, string key, string weather)
        {
            ResolvedLook r = PlaceLookResolver.ResolvePreset(place, WeatherPresets.For(place, key));
            Assert.That(r.Preset, Is.Not.Null);
            Assert.That(r.Data.Open, Is.True, "drawn in the open air");
            Assert.That(r.Data.WeatherName, Is.EqualTo(weather));
            Assert.That(r.DeltasFromData, Is.True, "the pick moves the family's look");
            Assert.That(r.IsRoot, Is.False);
            foreach (double x in new[] { r.Data.SunAzimuth, r.Data.SunElevation, r.Data.Visibility, r.Data.HazeHeight, r.Data.MeterStops, r.Deltas.SunGain, r.Deltas.FogGain, r.Deltas.SunElevation, r.Deltas.Ev })
                Assert.That(double.IsNaN(x) || double.IsInfinity(x), Is.False, place + "/" + key + ": a value is not a number");
            Assert.That(r.Data.FallKind, Is.EqualTo(r.Data.Weather.FallKind));
        }

        [Test]
        public void TheKeysThatDifferShowDifferently()
        {
            PlaceData Of(string key) => PlaceLookResolver.ResolvePreset("pyongyang", WeatherPresets.For("pyongyang", key)).Data;
            // the hours: PY_HOURS' sun (dawn low in the south-east, late low in the south-west, morning high)
            Assert.That(Of("dawn").SunElevation, Is.EqualTo(WeatherPresets.PySunAt(WeatherPresets.PyDawn).elevation).Within(1e-9));
            Assert.That(Of("late").SunElevation, Is.EqualTo(WeatherPresets.PySunAt(WeatherPresets.PyLate).elevation).Within(1e-9));
            Assert.That(Of("morning").SunElevation, Is.GreaterThan(Of("dawn").SunElevation + 15));
            Assert.That(Math.Abs(PlaceLookResolver.Turn(Of("late").SunAzimuth - Of("dawn").SunAzimuth)), Is.GreaterThan(90));
            // what falls: showers on the snow keys; none on the clear morning or the bare ground; the bare ground without snow lying
            foreach (string key in new[] { "snow", "morning", "late", "overcast", "hazy", "heavysnow" }) Assert.That(Of(key).FallKind, Is.EqualTo("snow"), key);
            Assert.That(Of("dawn").FallKind, Is.Null);
            Assert.That(Of("bare").FallKind, Is.Null);
            Assert.That(Of("bare").Snow, Is.EqualTo(0));
            Assert.That(Of("snow").Snow, Is.GreaterThan(0.5));
            // the haze: the hazy sky's 14 km against the clear morning's 35 km and the showers' 1.8 km
            Assert.That(Of("snow").Visibility, Is.LessThan(Of("hazy").Visibility));
            Assert.That(Of("hazy").Visibility, Is.LessThan(Of("morning").Visibility));
            // the canal town: showers fall as rain
            Assert.That(PlaceLookResolver.ResolvePreset("canaltown", WeatherPresets.For("canaltown", "rain")).Data.FallKind, Is.EqualTo("rain"));
        }

        [Test]
        public void TheAirIsThereInTheSunAndThickerInTheWetAndNeverThinsAPlacesOwn()
        {
            double Taken(string weather, double metres) => 1 - Math.Exp(-WeatherPresets.AirLeast(weather) * metres);
            Assert.That(Taken("clear", 50), Is.LessThan(0.08), "a sunny day's men at 50 m read clearly");
            Assert.That(Taken("clear", 300), Is.InRange(0.25, 0.4), "the tree line visibly paler");
            Assert.That(Taken("clear", 1500), Is.GreaterThan(0.75), "the far ridges nearly the sky's");
            Assert.That(WeatherPresets.AirCool("clear"), Is.GreaterThan(0.5), "white-blue under the sun");
            Assert.That(WeatherPresets.AirCool("dust"), Is.EqualTo(0), "the desert keeps its own");
            double[] hue = WeatherPresets.AirCoolHue;
            Assert.That(0.2126 * hue[0] + 0.7152 * hue[1] + 0.0722 * hue[2], Is.EqualTo(1).Within(2e-3), "a hue, not a gain: the exposure is not moved");
            Assert.That(WeatherPresets.AirLeast("rain"), Is.GreaterThan(WeatherPresets.AirLeast("overcast")));
            Assert.That(WeatherPresets.AirLeast("overcast"), Is.GreaterThan(WeatherPresets.AirLeast("clear")));
            Assert.That(WeatherPresets.AirLeast("a weather unknown"), Is.GreaterThan(0));
            Assert.That(WeatherPresets.AirMissing("clear", 0.01), Is.EqualTo(0), "a tuned mist kept as it is");
            Assert.That(WeatherPresets.AirMissing("clear", 0), Is.EqualTo(WeatherPresets.AirLeast("clear")).Within(1e-12));
            Assert.That(WeatherPresets.AirMissing("clear", 0, 0), Is.EqualTo(0), "the knob at 0: the air as it was");
        }

        [Test]
        public void AMissingOrUnknownKeyIsThePlacesDefault()
        {
            var cases = new List<LevelPlain>
            {
                null,
                LevelPlain.Object(),
                LevelPlain.Object(("weather", LevelPlain.Null)),
                LevelPlain.Object(("weather", LevelPlain.Of("snow"))),
                LevelPlain.Object(("weather", LevelPlain.Object(("town", LevelPlain.Of(3))))),
                LevelPlain.Object(("weather", LevelPlain.Object(("town", LevelPlain.Object(("name", LevelPlain.Of(4))))))),
                LevelWith("monsoon"),
                LevelWith(""),
            };
            foreach (LevelPlain data in cases)
                Assert.That(WeatherPresets.ForLevel("pyongyang", data), Is.SameAs(WeatherPresets.Default("pyongyang")), data?.Json() ?? "null");
            // a ground without weathers of its own keeps its own, whatever the key
            Assert.That(WeatherPresets.ForLevel("field", LevelWith("snow")), Is.SameAs(WeatherPresets.Default("field")));
            Assert.That(WeatherPresets.Keys("field"), Is.Empty);
            // the default is the place under its own weather: its look as before presets
            ResolvedLook own = PlaceLookResolver.Resolve("pyongyang"), picked = PlaceLookResolver.ResolvePreset("pyongyang", WeatherPresets.ForLevel("pyongyang", LevelWith("monsoon")));
            Assert.That(picked.Data.Open, Is.EqualTo(own.Data.Open));
            Assert.That(picked.Data.SunElevation, Is.EqualTo(own.Data.SunElevation));
            Assert.That(picked.DeltasFromData, Is.EqualTo(own.DeltasFromData));
        }

        [Test]
        public void TheTownAndTheWallsShareTheirPresetsAndEveryKeyOfTheContentIsHeld()
        {
            var keys = new List<string>(WeatherPresets.Keys("pyongyang"));
            foreach ((string place, string key, string _) in Table) if (place == "pyongyang") Assert.That(keys, Does.Contain(key));
            Assert.That(keys, Does.Contain("night"), "the Last Night's");
            Assert.That(WeatherPresets.For("pyongyangtown", "dawn").Weather, Is.SameAs(WeatherPresets.For("pyongyang", "dawn").Weather));
            Assert.That(WeatherPresets.For("pyongyangtown", "dawn").Place, Is.EqualTo("pyongyangtown"));
        }

        [Test]
        public void PySunAtIsTheSourcesRuleForTheTownsDay()
        {
            (double az, double el) = WeatherPresets.PySunAt(WeatherPresets.PyHour);
            Assert.That(az, Is.EqualTo(PlaceLevels.PySunAzimuth).Within(1e-12));
            Assert.That(el, Is.EqualTo(PlaceLevels.PySunElevation).Within(1e-12));
        }

        [Test]
        public void TheLastNightAndTheStormArePresetsOfTheOneWeatherAndKeepTheirLooks()
        {
            WeatherPreset night = WeatherPresets.For("pyongyangtown", "night");
            // (12-22, the owner's call: day and night are settings of one place: the night is no overlay on the town's day but the open air's own, under the shared blue hour)
            Assert.That(night.Night && !night.Overlay, Is.True);
            Assert.That(night.Air, Is.SameAs(WeatherPresets.PyongyangAir));
            Assert.That(night.Weather, Is.SameAs(PlaceLevels.PyNight));
            ResolvedLook r = PlaceLookResolver.ResolveMode("pyongyangNight");
            Assert.That(r.Preset, Is.Not.Null);
            Assert.That(r.Preset.Name, Is.EqualTo("night"));
            Assert.That(r.Data.Night && r.Data.Source == PlaceSource.OpenAir, Is.True);
            Assert.That(PlaceWeatherLook.For(r.Key, r.Data.WeatherName, r.OwnWeather, false, r.Data.Night).Name, Is.EqualTo("siegenight"));   // (final: Pyongyang's own night finish, a copy of the blue hour's)
            WeatherPreset storm = WeatherPresets.Storm("dunnottar", null);
            Assert.That(storm.Name, Is.EqualTo(PlaceLevels.DefaultStageLook));
            Assert.That(WeatherPresets.Storm("field", null), Is.Null);
            PlaceData d = PlaceLookResolver.Resolve("dunnottar").Data;
            Assert.That(d.Source, Is.EqualTo(PlaceSource.Storm));
            Assert.That(d.Visibility, Is.EqualTo(storm.Weather.Visibility.Value));
            Assert.That(d.Wet, Is.EqualTo(PlaceLevels.StageLook(PlaceLevels.DefaultStageLook).Wet));
        }

        /// <summary>
        /// A wet gloom closes the sky (EnvAir.LidOf): the canal town's damp and rain (cover 0.42 and 0.6 in the source, the clear blue between their clouds) are
        /// under a grey lid, their sun veiled; its dry day, the clear and the mist (wet but bright), and the overcast and rain whose cover closes them already,
        /// are as the source has them.
        /// </summary>
        [Test]
        public void AWetGloomClosesTheSkyAndADryOrClosedOneIsAsTheSourceHasIt()
        {
            foreach (string key in new[] { "damp", "rain" })
            {
                EnvWeather w = WeatherPresets.For("canaltown", key).Weather;
                Assert.That(EnvAir.LidOf(w.Cover.Value, w), Is.EqualTo(1).Within(1e-9), key + ": a grey lid");
                Assert.That(EnvAir.SunThrough(w.Cover.Value, w), Is.LessThan(0.5 * w.Sun), key + ": the sun veiled");
            }
            EnvWeather dry = WeatherPresets.For("canaltown", "dry").Weather;
            Assert.That(EnvAir.LidOf(dry.Cover.Value, dry), Is.EqualTo(0), "dry: the source's broken sky");
            Assert.That(EnvAir.SunThrough(dry.Cover.Value, dry), Is.EqualTo(dry.Sun));
            foreach (string name in new[] { "clear", "mist", "cloudy", "overcast", "rain" })
            {
                EnvWeather w = EnvLookup.Weather(name);
                double cover = w.Cover ?? 0;
                Assert.That(EnvAir.LidOf(cover, w), Is.EqualTo(Math.Min(1, Math.Max(0, (cover - 0.7) / 0.3))).Within(1e-12), name + ": the cover's lid");
                Assert.That(EnvAir.SunThrough(cover, w), Is.EqualTo(w.Sun), name + ": the sun as the source has it");
            }
        }
    }
}
