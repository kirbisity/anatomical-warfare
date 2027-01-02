using System;
using System.Linq;
using Hacs.Prefs;
using Hacs.Viewer.Env;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>A place, an hour and a weather are three settings (PlaceHours): every pair resolves on every place that offers them, the place itself never forks, and Pyongyang, day and night, stands under the open air.</summary>
    public sealed class PlaceHoursTests
    {
        private static readonly string[] Offered = PlaceLevels.Keys.Where(k => !PlaceAlias.IsOld(k) && PlaceHours.Offers(k)).ToArray();

        private static ResolvedLook At(string place, string hour, string weather) => PlaceLookResolver.ResolvePreset(place, PlaceHours.Compose(place, hour, weather, PlaceLookResolver.Resolve(place).Data.Weather));
        private static PlaceWeatherLook Finish(ResolvedLook r) => PlaceHours.Lamped(PlaceWeatherLook.For(r.Key, r.Data.WeatherName, r.OwnWeather, r.Planned == PlaceFamilies.Dust, r.Data.Night), r);

        [Test]
        public void EveryOfferedPlaceHourAndWeatherResolves()
        {
            Assert.That(Offered.Length, Is.GreaterThan(18));
            int resolved = 0;
            foreach (string place in Offered)
                foreach (string hour in PlaceHours.Hours.Append(null))
                    foreach (string weather in PlaceHours.Weathers.Concat(WeatherPresets.Keys(place)).Append(null).Distinct())
                    {
                        if (hour == null && weather == null) continue;
                        string what = place + " " + hour + " " + weather;
                        ResolvedLook r = At(place, hour, weather);
                        Assert.That(r.Preset, Is.Not.Null, what);
                        Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir), what);
                        Assert.That(r.Data.Open, what);
                        foreach (double v in new[] { r.Data.SunAzimuth, r.Data.SunElevation, r.Data.Visibility, r.Data.MeterStops, r.Deltas.SunGain, r.Deltas.FogGain, r.Data.Ev })
                            Assert.That(double.IsNaN(v) || double.IsInfinity(v), Is.False, what);
                        Assert.That(r.Data.SunElevation, Is.InRange(1, 86), what);
                        if (hour != null) Assert.That(r.Data.Night, Is.EqualTo(hour == "night"), what);
                        // (12-25: the storm by night has a finish of its own at every place, PlaceWeatherLook.StormNight; every other pair as before)
                        if (r.Data.Night) Assert.That(Finish(r).Name, Is.EqualTo(r.Data.WeatherName == "rainstorm" ? PlaceWeatherLook.StormNight.Name : weather == "heavysnow" ? "snowfallnight" : place == "canaltown" ? "townnight" : System.Array.IndexOf(PlaceWeatherLook.Coasts, place) >= 0 ? "coastnight" : KoreaTown.Has(place) ? "siegenight" : System.Array.IndexOf(PlaceWeatherLook.WetMornings, place) >= 0 ? "moonfield" : "night"), what + ": the one blue hour, but for Pyongyang's siege night (final: black and warm, its far mountains dark) and the canal town's own lamplit night (12-22: under the snow towns' it was black) and the coasts' harbour night (12-23: the town's, its torches down on pale stone) and Agincourt's by the moon alone (12-24)");
                        resolved++;
                    }
            TestContext.WriteLine(Offered.Length + " places, " + resolved + " pairs");
        }

        [Test]
        public void TheSunCrossesTheSkyThroughTheDayAndTheWeatherDoesNotMoveIt()
        {
            foreach (string place in Offered)
            {
                double[] height = PlaceHours.Hours.Where(h => h != "night").Select(h => At(place, h, "clear").Data.SunElevation).ToArray();
                Assert.That(height[0], Is.LessThan(height[1]), place);
                Assert.That(height[1], Is.LessThan(height[2]), place);
                Assert.That(height[2], Is.GreaterThan(height[3]), place);
                Assert.That(height[3], Is.GreaterThan(height[4]), place);
                // (from the east round to the west, always the same way)
                double turned = 0;
                double[] way = PlaceHours.Hours.Where(h => h != "night").Select(h => At(place, h, "clear").Data.SunAzimuth).ToArray();
                for (int i = 1; i < way.Length; i++) { double step = PlaceLookResolver.Turn(way[i] - way[i - 1]); Assert.That(step, Is.GreaterThan(0), place + " " + i); turned += step; }
                Assert.That(turned, Is.InRange(90, 240), place);
                foreach (string weather in PlaceHours.Weathers) Assert.That(At(place, "late", weather).Data.SunElevation, Is.EqualTo(height[3]).Within(1e-9), place + " " + weather);
            }
        }

        [Test]
        public void AnHourAloneKeepsTheWeatherABattleIsFoughtIn()
        {
            foreach (LevelEntry level in PlaceLevels.Levels.Where(l => PlaceHours.Offers(l.Scene)))
            {
                PlaceData own = PlaceLookResolver.ResolveLevel(level.Key).Data;
                WeatherPreset at = PlaceHours.Compose(level.Scene, "late", null, own.Weather);
                Assert.That(at.Weather.Visibility, Is.EqualTo(own.Night ? at.Weather.Visibility : own.Weather.Visibility), level.Key);
                Assert.That(at.Weather.Wet, Is.EqualTo(own.Night ? at.Weather.Wet : own.Weather.Wet), level.Key);
            }
        }

        [Test]
        public void NothingAskedOrNothingKnownIsNoPreset()
        {
            Assert.That(PlaceHours.Compose("meadow", null, null), Is.Null);
            Assert.That(PlaceHours.Compose("meadow", "teatime", "frogs"), Is.Null);
            foreach (string hall in new[] { "ring", "subway", "stadium", "port", null }) { Assert.That(PlaceHours.Offers(hall), Is.False); Assert.That(PlaceHours.Compose(hall, "night", "snow"), Is.Null); }
        }

        [Test]
        public void TheCommandLinesHourAndWeatherAreRead()
        {
            try
            {
                Assert.That(PlaceHours.ReadArgs(new[] { "x", "-hacsHour", "night", "-hacsWeather", "snow" }), Is.Null);
                Assert.That(PlaceHours.Hour, Is.EqualTo("night"));
                Assert.That(PlaceHours.Weather, Is.EqualTo("snow"));
                PlaceHours.Hour = null;
                Assert.That(PlaceHours.ReadArgs(new[] { "-hacsHour", "teatime" }), Is.EqualTo("teatime"));
                Assert.That(PlaceHours.Hour, Is.Null);
            }
            finally { PlaceHours.Hour = PlaceHours.Weather = null; }
        }

        [Test]
        public void TheMenuOffersTheShowcasesHoursOnTheGroundsTheyWorkOn()
        {
            Assert.That(BattleSky.Hours, Is.EqualTo(PlaceHours.Hours));
            foreach (string ground in BattleSky.Grounds) Assert.That(PlaceHours.Offers(ground), ground);
            Assert.That(BattleSky.Pick("pyongyang", "night"));
            Assert.That(BattleSky.HourFor("pyongyang"), Is.EqualTo("night"));
            Assert.That(BattleSky.HourFor("meadow"), Is.Null, "another ground's hour is not this one's");
            Assert.That(BattleSky.Pick("subway", "night"), Is.False);
            Assert.That(BattleSky.Pick("pyongyang", null));
            Assert.That(BattleSky.HourFor("pyongyang"), Is.Null);
        }

        [TestCase("pyongyang")]
        [TestCase("pyongyangtown")]
        public void PyongyangStandsUnderTheOpenAirDayAndNight(string place)
        {
            ResolvedLook day = PlaceLookResolver.Resolve(place);
            Assert.That(day.Data.Source, Is.EqualTo(PlaceSource.OpenAir));
            Assert.That(day.Data.WeatherName, Is.EqualTo("siegesnow"));
            Assert.That(day.Data.FallKind, Is.EqualTo("snow"));
            Assert.That(day.Data.SunElevation, Is.EqualTo(PlaceLevels.PySunElevation).Within(1e-6));
            Assert.That(day.PageSky);
            Assert.That(Finish(day), Is.SameAs(PlaceWeatherLook.SiegeDay));
            // (12-24: the low sun a player picks has its own finish; the other days keep the siege day's)
            Assert.That(Finish(PlaceLookResolver.ResolvePreset(place, WeatherPresets.For(place, "late"))), Is.SameAs(PlaceWeatherLook.SiegeLate));
            Assert.That(Finish(PlaceLookResolver.ResolvePreset(place, WeatherPresets.For(place, "morning"))), Is.SameAs(PlaceWeatherLook.SiegeDay));
            ResolvedLook night = PlaceLookResolver.ResolvePreset(place, WeatherPresets.For(place, "night"));
            Assert.That(night.Preset.Overlay, Is.False);
            Assert.That(night.Data.Night);
            Assert.That(Finish(night).Name, Is.EqualTo("siegenight"));   // (final: the blue hour taken down to black and warm: PlaceWeatherLook.SiegeNight)
            Assert.That(WeatherPresets.Keys(place).All(k => PlaceLookResolver.ResolvePreset(place, WeatherPresets.For(place, k)).Data.Source == PlaceSource.OpenAir));
        }

        [Test]
        public void TheLampsFollowTheHour()
        {
            double Lit(string hour) => PlaceHours.Lit(At("pyongyang", hour, "snow").Data);
            Assert.That(Lit("noon"), Is.EqualTo(0));
            Assert.That(Lit("dusk"), Is.GreaterThan(0.3));
            Assert.That(Lit("night"), Is.GreaterThan(Lit("dusk")));
            Assert.That(Finish(At("edoMansion", "noon", null)).Glow, Is.LessThan(0.1f), "the mansion's paper is not lit at noon");
            Assert.That(Finish(At("edoMansion", "noon", null)).Lamps, Is.EqualTo(0f));
            ResolvedLook edo = PlaceLookResolver.Resolve("edoMansion");
            PlaceWeatherLook own = PlaceWeatherLook.For("edoMansion", edo.Data.WeatherName, edo.OwnWeather, false, true);
            Assert.That(PlaceHours.Lamped(own, edo), Is.SameAs(own), "with no hour asked the mansion's night is as it was");
        }

        private static PlaceHours.HourLight Light(string place, string hour, string weather = null)
        {
            ResolvedLook own = PlaceLookResolver.Resolve(place);
            if (hour == null && weather == null) return own.Hour;
            return PlaceHours.LightFor(place, hour, weather, own, PlaceLookResolver.ResolvePreset(place, PlaceHours.Compose(place, hour, weather, own.Data.Weather)));
        }

        // (final, the shared hours) An asked dusk drew a yellow sheet at Tumu and on the meadow, a late afternoon near white: the sky was drawn many times over its day's
        // while the key held the ground at the day's brightness. On every place that offers an hour: its own hour and a weather alone move nothing; a low sun is darker
        // than a high one, in the day's order; the sky on the screen never stands over SkyMost of its tuned day's, and at dusk under it.
        [Test]
        public void EveryHourIsDarkerAsItsSunIsLowerAndItsSkyIsHeld()
        {
            foreach (string place in Offered)
            {
                foreach (string weather in new[] { null, "clear", "overcast", "storm", "rain", "mist" })
                {
                    PlaceHours.HourLight none = Light(place, null, weather);
                    Assert.That(new[] { none.Stops, none.Dome, none.Map }, Is.EqualTo(new[] { 0.0, 1.0, 1.0 }), place + " at its own hour under " + weather);
                    // (an asked night: lifted only under the shared night finish on a ground darker than the snow it was tuned on, never a place's own night finish)
                    PlaceHours.HourLight night = Light(place, "night", weather);
                    Assert.That(new[] { night.Dome, night.Map }, Is.EqualTo(new[] { 1.0, 1.0 }), place + " by night");
                    Assert.That(night.Stops == 0 || night.Stops >= PlaceHours.NightFrom && night.Stops <= PlaceHours.NightMost, place + " by night under " + weather + ": " + night.Stops);
                    if (PlaceWeatherLook.Nights.ContainsKey(place) || place == PlaceHours.NightTunedAt && weather == null) Assert.That(night.Stops, Is.EqualTo(0.0), place + " by night: its finish is its own");
                    // (the ground the men stand on, as the page shows it: no hour takes it under GroundLeast, or under its tuned day's where that is lower)
                    double tuned = PlaceHours.Shown(PlaceHours.TunedFor(place, weather, PlaceLookResolver.Resolve(place)));
                    foreach (string hour in new[] { "dawn", "morning", "noon", "late", "dusk" })
                        Assert.That(tuned * Math.Pow(2, Light(place, hour, weather).Stops), Is.GreaterThanOrEqualTo(Math.Min(PlaceHours.GroundLeast, tuned) - 1e-9), place + " at " + hour + " under " + weather + ": the men's ground");
                    PlaceHours.HourLight dawn = Light(place, "dawn", weather), morning = Light(place, "morning", weather), noon = Light(place, "noon", weather), late = Light(place, "late", weather), dusk = Light(place, "dusk", weather);
                    string what = place + " under " + weather;
                    foreach (PlaceHours.HourLight h in new[] { dawn, morning, noon, late, dusk })
                    {
                        Assert.That(h.Stops, Is.InRange(PlaceHours.StopsLeast, PlaceHours.StopsMost), what);
                        Assert.That(h.Dome, Is.InRange(0.0, 4.0), what);
                        Assert.That(h.SkyAsked * h.Dome, Is.GreaterThanOrEqualTo(PlaceHours.SkyLeast - 1e-9), what);
                        Assert.That(h.SkyAsked * h.Dome, Is.LessThanOrEqualTo(PlaceHours.SkyMost + 1e-9), what + ": the sky on the screen over its tuned day's");
                        Assert.That(h.Map, Is.InRange(0.02, 2.5), what);
                    }
                    if (tuned > PlaceHours.GroundLeast * 1.3) Assert.That(dusk.Stops, Is.LessThan(-0.3), what + ": dusk darker than its day");
                    Assert.That(dusk.Stops, Is.LessThan(dawn.Stops + 1e-9).And.LessThan(late.Stops + 1e-9), what + ": dusk the darkest");
                    Assert.That(dawn.Stops, Is.LessThan(late.Stops + 1e-9), what + ": dawn (6 degrees) under the late afternoon (15)");
                    Assert.That(late.Stops, Is.LessThan(morning.Stops + 1e-9), what);
                    Assert.That(morning.Stops, Is.LessThan(noon.Stops + 1e-9), what);
                    if (dusk.Stops < -0.5) Assert.That(dusk.SkyAsked * dusk.Dome, Is.LessThan(1.1), what + ": the dusk's sky under the day's");
                    if (dawn.Stops < -0.5) Assert.That(dawn.SkyAsked * dawn.Dome, Is.LessThan(1.1), what + ": the dawn's sky");
                }
            }
        }

        [Test]
        public void AnAskedNightOnBareGroundIsLiftedAndASnowNightIsNot()
        {
            Assert.That(Light("mobei", "night").Stops, Is.InRange(0.8, PlaceHours.NightMost), "Tumu's steppe");
            Assert.That(Light("meadow", "night").Stops, Is.InRange(0.8, PlaceHours.NightMost), "the meadow's grass");
            Assert.That(Light("edoMansion", "night").Stops, Is.EqualTo(0.0), "the mansion's snow, where the night was tuned");
            Assert.That(Light("pyongyang", "night").Stops, Is.EqualTo(0.0), "Pyongyang's own night");
            Assert.That(PlaceLookResolver.Resolve("edoMansion").Hour.Stops, Is.EqualTo(0.0), "a battle's own night");
            Assert.That(PlaceHours.Dark(PlaceLookResolver.Resolve("meadow").Data), Is.GreaterThan(0.5), "the meadow's storm deck is a dark sky");
            Assert.That(Light("meadow", "dusk").Stops, Is.GreaterThan(-1.25), "the meadow's dusk under its deck");
            Assert.That(Light("meadow", "dusk").SkyAsked * Light("meadow", "dusk").Dome, Is.GreaterThan(0.65));
        }

        [Test]
        public void SnowDayIsNoOtherPlacesByDefault()
        {
            foreach (string key in PlaceLevels.Keys.Where(k => !k.StartsWith("pyongyang", StringComparison.Ordinal)))
                Assert.That(PlaceWeatherLook.SnowDays, Does.Not.Contain(PlaceLookResolver.Resolve(key).Data.WeatherName), key);
            foreach (LevelEntry level in PlaceLevels.Levels.Where(l => !l.Scene.StartsWith("pyongyang", StringComparison.Ordinal)))
                Assert.That(PlaceWeatherLook.SnowDays, Does.Not.Contain(PlaceLookResolver.ResolveLevel(level.Key).Data.WeatherName), level.Key);
        }
    }
}
