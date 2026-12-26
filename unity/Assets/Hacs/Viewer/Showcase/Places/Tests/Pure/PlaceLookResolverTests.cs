using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Prefs;
using Hacs.Viewer.Env;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The look preset system's pure half (slice L0): every key, level and mode resolves; each place's sun and haze are the open air's (PLACE_ENV through the
    // JS's own envWeatherOf, envPlaceIn and envAirState, which gen-place-looks.mjs ran into PlaceLevels.g.cs); the three roots resolve to their own looks with
    // nothing moved. No Unity: runs in dotnet (unity/dotnet-places) and in the editor. (The value-for-value check against ShowcaseLooks is PlaceLookApplierTests'.)
    public class PlaceLookResolverTests
    {
        // the tolerance EnvAirTests holds EnvAir.State's scalars to the JS's by (the sun's light on the ground is that state's)
        private const double Scalar = 1e-12;

        private static IEnumerable<string> Keys() => PlaceLevels.Keys.Where(k => !PlaceAlias.IsOld(k));   // (12-22: the source's 29 but the old water town, which is the canal town)

        [Test]
        public void TheKeysAreTheSourcesTwentyNineAndTheTableHasEachOnce()
        {
            Assert.That(PlaceLevels.Keys.Length, Is.EqualTo(29));
            Assert.That(new HashSet<string>(PlaceLevels.Keys).Count, Is.EqualTo(29));
            PlaceTableData table = PlaceTableData.Default();
            Assert.That(new HashSet<string>(table.Rows.Keys), Is.EquivalentTo(Keys()));
            foreach (PlaceTableRow row in table.Rows.Values)
            {
                Assert.That(row.Override.IsIdentity, Is.True, row.Key + ": L0 tunes no place beyond its data");
                Assert.That(PlaceFamilies.IsBuilt(row.Family), Is.True, row.Key + " is drawn by a family with an asset");
                Assert.That(row.Family, Is.EqualTo(PlaceFamilies.StandIn(row.Planned)), row.Key);
            }
        }

        [TestCaseSource(nameof(Keys))]
        public void EveryKeyResolves(string key)
        {
            foreach (PlaceTier tier in new[] { PlaceTier.Pc, PlaceTier.Phone })
            {
                ResolvedLook r = PlaceLookResolver.Resolve(key, tier);
                Assert.That(r, Is.Not.Null);
                Assert.That(r.Key, Is.EqualTo(key));
                Assert.That(r.Tier, Is.EqualTo(tier));
                Assert.That(PlaceFamilies.IsBuilt(r.Family), Is.True);
                Assert.That(r.Root, Is.EqualTo(PlaceFamilies.RootOf(r.Family)));
                Assert.That(r.RootLook, Is.EqualTo(PlaceFamilies.RootLookOf(r.Family)));
                Assert.That(r.Data.Light, Is.SameAs(PlaceLevels.Light(key)), "every place has its PLACE_LIGHT");
                Assert.That(r.Data.Arena, Is.SameAs(PlaceLevels.Arena(key)), "every place has its floor");
                Assert.That(r.Data.Wind, Is.Not.Null);
                Assert.That(r.Data.Visibility > 0 && !double.IsInfinity(r.Data.Visibility), Is.True, "visibility " + r.Data.Visibility);
                Assert.That(r.Data.HazeHeight > 0 && !double.IsInfinity(r.Data.HazeHeight), Is.True, "haze height " + r.Data.HazeHeight);
                Assert.That(double.IsNaN(r.Data.SunAzimuth) || double.IsNaN(r.Data.SunElevation), Is.False);
                Assert.That(r.Deltas.SunTint, Is.Not.Null);
                foreach (double x in new[] { r.Deltas.SunElevation, r.Deltas.SunTurn, r.Deltas.SunGain, r.Deltas.FogGain, r.Deltas.HazeHeightGain, r.Deltas.Ev, r.Deltas.ContrastGain, r.Deltas.SaturationGain, r.Deltas.Warmth, r.Deltas.BloomGain })
                    Assert.That(double.IsNaN(x) || double.IsInfinity(x), Is.False, key + ": a delta is not a number");
                Assert.That(r.Interim, Is.EqualTo(r.Planned != r.Family));
            }
        }

        [Test]
        public void EveryLevelAndModeResolvesOnItsPlace()
        {
            Assert.That(PlaceLevels.Levels.Length, Is.EqualTo(33));
            foreach (LevelEntry e in PlaceLevels.Levels)
            {
                ResolvedLook r = PlaceLookResolver.ResolveLevel(e.Key);
                Assert.That(r, Is.Not.Null, e.Key);
                Assert.That(r.Key, Is.EqualTo(PlaceAlias.Of(e.Scene)));
                Assert.That(r.Level, Is.EqualTo(e.Key));
                // (a level that brings a weather moves even a root's place by its data; one that brings none, Thirty on the field, is the root as it stands)
                Assert.That(r.IsRoot, Is.EqualTo(e.Weather == null && r.Root == e.Scene), e.Key + ": the root only under its own weather");
                Assert.That(PlaceLevels.IsKey(e.Scene), Is.True);
            }
            foreach (ModeEntry e in PlaceLevels.Modes)
            {
                ResolvedLook r = PlaceLookResolver.ResolveMode(e.Key);
                Assert.That(r, Is.Not.Null, e.Key);
                Assert.That(r.Key, Is.EqualTo(e.Place));
            }
            Assert.That(PlaceLookResolver.ResolveLevel("no such level"), Is.Null);
            Assert.That(PlaceLookResolver.ResolveMode("no such mode"), Is.Null);
        }

        [TestCaseSource(nameof(Keys))]
        public void APlacesSunAndHazeAreItsOwnInTheOpenAir(string key)
        {
            ResolvedLook r = PlaceLookResolver.Resolve(key);
            LevelAir js = PlaceLevels.OwnAir(key);
            EnvPlace place = EnvPlaces.Place(key);
            // (12-22, the owner's call: Pyongyang goes through the open air, its own (places/pyongyang.js's, WeatherPresets.PyongyangAir), which the page's tables do not hold)
            if (WeatherPresets.GroundOf(key) == "pyongyang" && WeatherPresets.AirOf(key) is EnvPlace town)
            {
                Assert.That(js, Is.Null, key);
                Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir), key);
                Assert.That(r.Data.SunElevation, Is.EqualTo(PlaceLevels.PySunElevation).Within(1e-6), key + ": PY_SUN");
                Assert.That(PlaceLookResolver.Turn(r.Data.SunAzimuth - PlaceLevels.PySunAzimuth), Is.EqualTo(0).Within(1e-6), key + ": PY_SUN");
                Assert.That(r.Data.Visibility, Is.EqualTo(town.OwnWeather.Visibility), key);
                return;
            }
            if (js == null)
            {
                Assert.That(r.Data.Open, Is.False, key + ": the open air does not draw it");
                Assert.That(place, Is.Null);
                return;
            }
            Assert.That(r.Data.Open, Is.True);
            AssertAir(js, r.Data, key);
            if (place != null)
            {
                // PLACE_ENV's own numbers: under its own weather a place stands on its own description (no day of its own, no variant)
                Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir));
                Assert.That(r.Data.SunElevation, Is.EqualTo(place.Night?.MoonElevation ?? place.SunElevation), key + ": elevation as PLACE_ENV");
                Assert.That(r.Data.SunAzimuth, Is.EqualTo(place.Night?.MoonAzimuth ?? place.SunAzimuth), key + ": azimuth as PLACE_ENV");
                Assert.That(r.Data.Visibility, Is.EqualTo(place.OwnWeather.Visibility ?? place.AirVisibility), key + ": visibility as PLACE_ENV");
                Assert.That(r.Data.HazeHeight, Is.EqualTo(place.OwnWeather.HazeHeight ?? place.AirHazeHeight), key + ": haze height as PLACE_ENV");
                Assert.That(r.Data.WeatherName, Is.EqualTo(place.Weather));
            }
            else
            {
                Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir), key + ": a town kit's own air (12-22: the canal town stands under it, as the water town did)");
            }
        }

        [Test]
        public void ALevelsSunAndHazeAreWhatTheOpenAirMakesOfItsWeather()
        {
            int open = 0;
            foreach (LevelEntry e in PlaceLevels.Levels)
            {
                ResolvedLook r = PlaceLookResolver.ResolveLevel(e.Key);
                if (WeatherPresets.AirOf(PlaceAlias.Of(e.Scene)) != null) { Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir), e.Key); continue; }   // (12-22: Pyongyang's own open air, and the canal town's)
                if (e.Air == null)
                {
                    Assert.That(r.Data.Open, Is.False, e.Key + ": the open air stands aside (the older looks' night, or a place it does not draw)");
                    continue;
                }
                open++;
                AssertAir(e.Air, r.Data, e.Key);
            }
            Assert.That(open, Is.GreaterThan(20), "most levels are drawn by the open air");
            foreach (ModeEntry e in PlaceLevels.Modes)
            {
                ResolvedLook r = PlaceLookResolver.ResolveMode(e.Key);
                if (e.Air != null) AssertAir(e.Air, r.Data, e.Key);
            }
        }

        private static void AssertAir(LevelAir js, PlaceData data, string what)
        {
            Assert.That(data.Open, Is.True, what);
            Assert.That(data.WeatherName, Is.EqualTo(js.Weather), what + ": the weather");
            Assert.That(data.Variant, Is.EqualTo(js.Variant), what + ": the variant");
            Assert.That(data.SunAzimuth, Is.EqualTo(js.SunAzimuth), what + ": the key light's azimuth");
            Assert.That(data.SunElevation, Is.EqualTo(js.SunElevation), what + ": the key light's elevation");
            Assert.That(data.Visibility, Is.EqualTo(js.Visibility), what + ": the visibility");
            Assert.That(data.HazeHeight, Is.EqualTo(js.HazeHeight), what + ": the haze's height");
            // (the port's own departure, 12-20: a wet gloom's lid veils the sun (EnvAir.SunThrough: the canal town's damp); the sun's light scales with its share)
            double veil = data.Weather.Sun > 0 ? EnvAir.SunThrough(data.Cover, data.Weather) / data.Weather.Sun : 1;
            for (int c = 0; c < 3; c++)
                Assert.That(Math.Abs(data.SunColour[c] - js.SunColour[c] * veil), Is.LessThanOrEqualTo(Scalar * Math.Max(1, js.SunColour[c])), what + ": the sun on the ground, channel " + c);
            Assert.That(double.IsNaN(data.MeterStops) || double.IsInfinity(data.MeterStops), Is.False, what + ": the page's meter");
        }

        [Test]
        public void TheRootsResolveToTheirOwnLooksWithNothingMoved()
        {
            var roots = new[] { ("colosseum", PlaceFamilies.Dust, PlaceFamilies.LookDust), ("sengoku", PlaceFamilies.Mist, PlaceFamilies.LookMist), ("field", PlaceFamilies.Field, PlaceFamilies.LookGoldenHour) };
            foreach ((string key, string family, int look) in roots)
            {
                foreach (PlaceTier tier in new[] { PlaceTier.Pc, PlaceTier.Phone })
                {
                    ResolvedLook r = PlaceLookResolver.Resolve(key, tier);
                    Assert.That(r.Family, Is.EqualTo(family), key);
                    Assert.That(r.Planned, Is.EqualTo(family), key);
                    Assert.That(r.Interim, Is.False, key);
                    Assert.That(r.Root, Is.EqualTo(key));
                    Assert.That(r.IsRoot, Is.True, key);
                    Assert.That(r.RootLook, Is.EqualTo(look), key);
                    Assert.That(r.DeltasFromData, Is.False, key);
                    Assert.That(r.Deltas.IsIdentity, Is.True, key + ": the root reproduces itself");
                    Assert.That(r.Override.IsIdentity, Is.True, key);
                }
            }
            // (no place, or one the table lacks: the golden hour, as ShowcaseLooks.ForPlace gave it)
            foreach (string none in new[] { null, "", "no such place" })
            {
                ResolvedLook r = PlaceLookResolver.Resolve(none);
                Assert.That(r.Family, Is.EqualTo(PlaceFamilies.Field));
                Assert.That(r.RootLook, Is.EqualTo(PlaceFamilies.LookGoldenHour));
                Assert.That(r.IsRoot, Is.False);
                Assert.That(r.Deltas.IsIdentity, Is.True, "nothing known of it: nothing moved");
            }
        }

        [Test]
        public void AFamilysPlacesMoveFromTheRootByTheirDataAlone()
        {
            // the Last Gate is the Mist family's: its own mist is 150 m against the wood's 200 m, its sun 9 degrees against 15
            ResolvedLook gate = PlaceLookResolver.Resolve("lastgate");
            ResolvedLook wood = PlaceLookResolver.Resolve("sengoku");
            Assert.That(gate.Family, Is.EqualTo(PlaceFamilies.Mist));
            Assert.That(gate.IsRoot, Is.False);
            Assert.That(gate.DeltasFromData, Is.True);
            Assert.That(gate.Deltas.SunElevation, Is.EqualTo(gate.Data.SunElevation - wood.Data.SunElevation));
            Assert.That(gate.Deltas.FogGain, Is.EqualTo(wood.Data.Visibility / gate.Data.Visibility));
            Assert.That(gate.Deltas.HazeHeightGain, Is.EqualTo(gate.Data.HazeHeight / wood.Data.HazeHeight));
            Assert.That(gate.Deltas.ContrastGain, Is.EqualTo(gate.Data.Contrast / wood.Data.Contrast));
            Assert.That(gate.Deltas.Ev, Is.EqualTo(gate.Data.Ev - wood.Data.Ev));
            Assert.That(gate.Deltas.SunTurn, Is.EqualTo(PlaceLookResolver.Turn(gate.Data.SunAzimuth - wood.Data.SunAzimuth)).Within(1e-12));

            // the sun as the page shows it: its light on the ground after the page's meter (EnvToneMath.Meter, the grade's stops out), the place's over the root's
            var shown = new double[3];
            for (int c = 0; c < 3; c++) shown[c] = gate.Data.SunColour[c] * Math.Pow(2, gate.Data.MeterStops) / (wood.Data.SunColour[c] * Math.Pow(2, wood.Data.MeterStops));
            double most = Math.Max(shown[0], Math.Max(shown[1], shown[2]));
            Assert.That(gate.Deltas.SunGain, Is.EqualTo(most).Within(1e-12));
            for (int c = 0; c < 3; c++) Assert.That(gate.Deltas.SunTint[c], Is.EqualTo(shown[c] / most).Within(1e-12));
            EnvPlace gateDay = EnvPlaces.Day(EnvPlaces.Place("lastgate"), EnvPlaces.Place("lastgate").OwnWeather);
            EnvAirState gateAir = EnvAir.State(gateDay, EnvPlaces.Place("lastgate").OwnWeather);
            EnvTone tone = EnvToneMath.Of(gateAir, EnvPlaces.Place("lastgate").OwnWeather, gateDay);
            double across = EnvToneMath.Meter(tone, gateAir, 1, 0) / tone.Stops;
            Assert.That(PlaceLookResolver.MeterStopsOf(gateAir, EnvPlaces.Place("lastgate").OwnWeather, gateDay), Is.Not.EqualTo(0));
            Assert.That(Math.Abs(gate.Data.MeterStops - Math.Log(across, 2)), Is.LessThan(4), "the mean of the eight ways is near any one of them");

            // the deltas of a place against itself are none (the same arithmetic the root skips)
            Assert.That(PlaceLookResolver.DeltasOf(wood.Data, wood.Data).IsIdentity, Is.True);

            // Sekigahara is the wood under the level's mist (fog [12, 120]): the same family, moved by the thinner air
            ResolvedLook seki = PlaceLookResolver.ResolveLevel("sekigahara");
            Assert.That(seki.Family, Is.EqualTo(PlaceFamilies.Mist));
            Assert.That(seki.IsRoot, Is.False);
            Assert.That(seki.Deltas.FogGain, Is.EqualTo(200 / seki.Data.Visibility));
            Assert.That(seki.Deltas.FogGain, Is.LessThan(1), "the level's mist is thinner than the wood's own");
        }

        [Test]
        public void APlaceTheOpenAirDoesNotDrawKeepsItsFamilysLook()
        {
            foreach (string key in new[] { "ring", "subway", "stadium", "port", "stage", "dunnottar" })
            {
                ResolvedLook r = PlaceLookResolver.Resolve(key);
                Assert.That(r.Data.Open, Is.False, key);
                Assert.That(r.DeltasFromData, Is.False, key);
                Assert.That(r.Deltas.IsIdentity, Is.True, key + ": PLACE_LIGHT is another measure than the open air's");
            }
            // their own light is still carried: the storm's sun
            StageLookEntry storm = PlaceLevels.StageLook(PlaceLevels.DefaultStageLook);
            ResolvedLook dunnottar = PlaceLookResolver.Resolve("dunnottar");
            Assert.That(dunnottar.Data.Source, Is.EqualTo(PlaceSource.Storm));
            Assert.That(dunnottar.Data.SunElevation, Is.EqualTo(storm.SunEl));
            Assert.That(dunnottar.Data.SunAzimuth, Is.EqualTo(storm.SunAz * Math.PI / 180));
            // the Last Night: the town under PY_NIGHT, its key light the moon (12-22: in the open air's own night)
            ResolvedLook night = PlaceLookResolver.ResolveMode("pyongyangNight");
            Assert.That(night.Data.Night, Is.True);
            Assert.That(night.Data.WeatherName, Is.EqualTo("siegenight"));
            Assert.That(night.Data.SunElevation, Is.EqualTo(PlaceLevels.PyNightMoon.Elevation));
            Assert.That(night.Data.Visibility, Is.EqualTo(PlaceLevels.PyNight.Visibility));
            Assert.That(night.Data.FallKind, Is.EqualTo("ash"));
        }

        [Test]
        public void ThePlannedFamiliesNotYetBuiltAreDrawnByTheFieldMarkedInterim()
        {
            var planned = new Dictionary<string, string>
            {
                ["pyongyangtown"] = PlaceFamilies.Snow, ["edoMansion"] = PlaceFamilies.Snow, ["town"] = PlaceFamilies.Town, ["canaltown"] = PlaceFamilies.Town,
                ["coastFort"] = PlaceFamilies.Coast, ["hospitallerFort"] = PlaceFamilies.Coast,
            };
            foreach (KeyValuePair<string, string> kv in planned)
            {
                ResolvedLook r = PlaceLookResolver.Resolve(kv.Key);
                Assert.That(r.Planned, Is.EqualTo(kv.Value), kv.Key);
                Assert.That(r.Family, Is.EqualTo(PlaceFamilies.Field), kv.Key);
                Assert.That(r.Interim, Is.True, kv.Key);
            }
            // (next19: the steppes under the open air's dust are drawn by the Field, planned Dust: PlaceFamilies.DustSteppeByField)
            foreach (string key in new[] { "carrhae", "mobei" }) Assert.That(PlaceLookResolver.Resolve(key).Family, Is.EqualTo(PlaceFamilies.Field), key);
            foreach (string key in new[] { "carrhae", "mobei" }) Assert.That(PlaceLookResolver.Resolve(key).Planned, Is.EqualTo(PlaceFamilies.Dust), key);
            foreach (string key in new[] { "meadow", "agincourt", "sarhu", "pearlRiver", "cerignola", "catalaunian", "plain" }) Assert.That(PlaceLookResolver.Resolve(key).Family, Is.EqualTo(PlaceFamilies.Field), key);
            // (round 5: the electric night places are the Night family's, rooted on the port; the daylight ones once planned Night are the Field's)
            foreach (string key in new[] { "port", "subway", "stadium" })
            {
                ResolvedLook r = PlaceLookResolver.Resolve(key);
                Assert.That(r.Family, Is.EqualTo(PlaceFamilies.Night), key);
                Assert.That(r.Interim, Is.False, key);
                Assert.That(r.RootLook, Is.EqualTo(PlaceFamilies.LookNight), key);
            }
            Assert.That(PlaceLookResolver.Resolve("port").IsRoot, Is.True, "the port is the Night family's root");
            foreach (string key in new[] { "ring", "stage", "dunnottar" }) Assert.That(PlaceLookResolver.Resolve(key).Family, Is.EqualTo(PlaceFamilies.Field), key);
        }

        [Test]
        public void TheSunsYawIsTheOpenAirsAzimuthTurnedAsTheRigTurnsIt()
        {
            // the way (cos a cos e, sin e, sin a cos e) in the JS's axes, z mirrored into Unity's: Quaternion.Euler(e, yaw, 0) * back shines from there
            foreach (double azimuth in new[] { -2.6, -0.4, -2.3, 0.9, 2.75, -0.10995574287564275 })
            {
                double yaw = PlaceLookResolver.YawOf(azimuth) * Math.PI / 180;
                // Unity's forward after a yaw: (sin yaw, 0, cos yaw); the light shines along it, so it comes from minus that: JS (-sin yaw, -(cos yaw)) with z mirrored
                double fromX = -Math.Sin(yaw), fromZjs = Math.Cos(yaw);
                Assert.That(fromX, Is.EqualTo(Math.Cos(azimuth)).Within(1e-12), "x of " + azimuth);
                Assert.That(fromZjs, Is.EqualTo(Math.Sin(azimuth)).Within(1e-12), "z of " + azimuth);
                Assert.That(PlaceLookResolver.YawOf(azimuth), Is.GreaterThanOrEqualTo(0).And.LessThan(360));
            }
            Assert.That(PlaceLookResolver.Turn(2 * Math.PI + 0.1), Is.EqualTo(0.1 * 180 / Math.PI).Within(1e-9));
            Assert.That(PlaceLookResolver.Turn(-Math.PI - 0.1), Is.EqualTo(180 - 0.1 * 180 / Math.PI).Within(1e-9));
        }

        [Test]
        public void TheSunAPlaceIsDrawnWithIsTheRootsDrawnSunMovedByTheData()
        {
            PlaceData wood = PlaceLookResolver.Resolve("sengoku").Data, gate = PlaceLookResolver.Resolve("lastgate").Data;
            // the root against itself: the sun the look draws it with (the open air's lifted by the look's lift; or the look's own)
            PlaceLookResolver.SunFor(true, 16, 0, 0, wood, wood, out double e0, out double y0);
            Assert.That(e0, Is.EqualTo(wood.SunElevation + 16));
            Assert.That(y0, Is.EqualTo(PlaceLookResolver.YawOf(wood.SunAzimuth)).Within(1e-9));
            PlaceLookResolver.SunFor(false, 0, 67, 121, wood, wood, out double e1, out double y1);
            Assert.That(e1, Is.EqualTo(67));
            Assert.That(y1, Is.EqualTo(121).Within(1e-9));
            // another place of the family: the same lift and turn on its own sun
            PlaceLookResolver.SunFor(true, 16, 0, 0, wood, gate, out double e2, out double y2);
            Assert.That(e2, Is.EqualTo(gate.SunElevation + 16));
            Assert.That(y2, Is.EqualTo(PlaceLookResolver.YawOf(gate.SunAzimuth)).Within(1e-9));
            PlaceLookResolver.SunFor(false, 0, 67, 121, wood, gate, out double e3, out double y3);
            Assert.That(e3, Is.EqualTo(67 + gate.SunElevation - wood.SunElevation));
            double turned = (121 + PlaceLookResolver.YawOf(gate.SunAzimuth) - PlaceLookResolver.YawOf(wood.SunAzimuth)) % 360;
            Assert.That(y3, Is.EqualTo(turned < 0 ? turned + 360 : turned).Within(1e-9));
            // never under the horizon nor overhead
            PlaceLookResolver.SunFor(false, 0, 84, 0, gate, wood, out double e4, out _);
            Assert.That(e4, Is.LessThanOrEqualTo(85));
        }

        [Test]
        public void APlaceIsExposedForItsOwnLightOnTheLevelAgainstItsRoots()
        {
            // the sun on the level (strength times the sine of its height, through the cookie's mean) plus the sky from above
            Assert.That(PlaceLookResolver.LevelLight(2, 30, 1, 0.5), Is.EqualTo(1.5).Within(1e-12));
            Assert.That(PlaceLookResolver.LevelLight(2, 30, 0.4, 0.5), Is.EqualTo(0.9).Within(1e-12));
            Assert.That(PlaceLookResolver.LevelLight(2, -5, 1, 0.5), Is.EqualTo(0.5), "a sun under the horizon lights nothing on the level");
            // incident metering: twice the root's light is a stop less, half a stop more; the root's own light none; unknown none
            Assert.That(PlaceLookResolver.KeyEv(1.2, 2.4), Is.EqualTo(-1).Within(1e-12));
            Assert.That(PlaceLookResolver.KeyEv(1.2, 0.6), Is.EqualTo(1).Within(1e-12));
            Assert.That(PlaceLookResolver.KeyEv(1.2, 1.2), Is.EqualTo(0));
            Assert.That(PlaceLookResolver.KeyEv(0, 1.2), Is.EqualTo(0), "the root not measured yet");
            Assert.That(PlaceLookResolver.KeyEv(1.2, 0), Is.EqualTo(0), "no light known here");
        }

        [Test]
        public void TheMensFogFollowsTheHazeButNeverPastThePlacesOwnAir()
        {
            // Koschmieder in Unity's exponential squared: 2% of the light left at the visibility
            double d = PlaceLookResolver.AirFog(380);
            Assert.That(Math.Exp(-(d * 380) * (d * 380)), Is.EqualTo(0.02).Within(1e-4));
            // at the root: its own fog
            Assert.That(PlaceLookResolver.FogFor(0.0019, 1, 1, 18000), Is.EqualTo(0.0019));
            // the wood's fog (under its air's) moves by the ratio alone: the gate's 150 m against the wood's 200 m
            ResolvedLook gate = PlaceLookResolver.Resolve("lastgate");
            Assert.That(PlaceLookResolver.FogFor(0.003, gate.Deltas.FogGain, 1, gate.Data.Visibility), Is.EqualTo(0.003 * gate.Deltas.FogGain).Within(1e-12));
            // the field's fog (17 times its 18 km air's) in the canal town's 380 m mist: the town's own air, not 47 times the field's
            ResolvedLook town = PlaceLookResolver.Resolve("canaltown");
            Assert.That(town.Deltas.FogGain, Is.GreaterThan(40));
            double fog = PlaceLookResolver.FogFor(0.0019, town.Deltas.FogGain, 1, town.Data.Visibility);
            Assert.That(fog, Is.EqualTo(PlaceLookResolver.AirFog(town.Data.Visibility)).Within(1e-12));
            Assert.That(Math.Exp(-(fog * 30) * (fog * 30)), Is.GreaterThan(0.95), "the men 30 m off are not hidden");
            // a clearer place than the root thins it by the ratio
            Assert.That(PlaceLookResolver.FogFor(0.0019, 18000.0 / 60000.0, 1, 60000), Is.EqualTo(0.0019 * 0.3).Within(1e-12));
            // the canopy's mean: the open share at full, the rest at the shade's
            Assert.That(PlaceLookResolver.CanopyMean(0.3, 0.15), Is.EqualTo(0.405).Within(1e-12));
            Assert.That(PlaceLookResolver.CanopyMean(1, 0), Is.EqualTo(1));
        }

        [Test]
        public void ThePhoneTierCapsWhatThePlanSaysAndThePcTierNothing()
        {
            PlaceCaps phone = PlaceCaps.For(PlaceTier.Phone), pc = PlaceCaps.For(PlaceTier.Pc);
            Assert.That(phone.ShadowResolution, Is.EqualTo(4096));
            Assert.That(phone.Cascades, Is.EqualTo(2));
            Assert.That(phone.Msaa, Is.EqualTo(1));
            Assert.That(phone.NoSsao, Is.False, "(its own at half size: ShowcasePhoneRenderer)");
            Assert.That(phone.MarchSteps, Is.EqualTo(24));
            Assert.That(phone.MarchHalf, Is.True);
            Assert.That(phone.GrassShare, Is.EqualTo(0.25f));
            Assert.That(pc.ShadowResolution, Is.EqualTo(0));
            Assert.That(pc.Cascades, Is.EqualTo(0));
            Assert.That(pc.Msaa, Is.EqualTo(0));
            Assert.That(pc.MarchSteps, Is.EqualTo(0));
            Assert.That(pc.NoSsao, Is.False);
            Assert.That(pc.GrassShare, Is.EqualTo(1f));
        }

        [Test]
        public void EveryTierIsLitByTheProbeVolumesWhereTheyAreBakedAndTheBladesThePhoneCaps()
        {
            // (the owner, 12-21: APV on both the PC and the iPhone, tuned back by the caps if the phone asks; the phone's blades to 25 m at a quarter)
            PlaceCaps phone = PlaceCaps.For(PlaceTier.Phone), pc = PlaceCaps.For(PlaceTier.Pc);
            Assert.That(PlaceCaps.ProbesOn(pc, true), Is.True);
            Assert.That(PlaceCaps.ProbesOn(phone, true), Is.True);
            Assert.That(PlaceCaps.ProbesOn(phone, false), Is.False, "(not baked: the global SH)");
            Assert.That(PlaceCaps.ProbesOn(new PlaceCaps { NoProbes = true }, true), Is.False, "(the fall-back switch)");
            Assert.That(PlaceCaps.ProbesOn(default(PlaceCaps), true), Is.True, "(an asset saved before the switch has it on)");
            Assert.That(phone.BladeReach, Is.EqualTo(25f));
            Assert.That(phone.BladeDensity, Is.EqualTo(0.25f));
            Assert.That(pc.BladeReach, Is.EqualTo(0f));
            Assert.That(pc.BladeDensity, Is.EqualTo(0f));
        }

        [Test]
        public void AHazyPlaceIsStoppedDownForItsMistsOwnLightAsThePagesMeterIs()
        {
            // (12-20: the director's key meters the light on the ground; the page's meter also sees a frame full of bright mist (EnvToneMath.Meter's haze))
            ResolvedLook nanjing = PlaceLookResolver.ResolveLevel("nanjing");
            Assert.That(nanjing.Data.HazeStops, Is.LessThan(-0.4), "Nanjing's dawn mist takes the page's exposure down");
            Assert.That(PlaceLookResolver.HazeKeyEv(nanjing.RootData, nanjing.Data), Is.LessThan(-0.4).And.GreaterThan(-0.8));
            ResolvedLook canton = PlaceLookResolver.ResolveLevel("canton");
            Assert.That(Math.Abs(PlaceLookResolver.HazeKeyEv(canton.RootData, canton.Data)), Is.LessThan(0.05), "a clear day is metered as before");
            ResolvedLook field = PlaceLookResolver.Resolve("field");
            Assert.That(PlaceLookResolver.HazeKeyEv(field.RootData, field.Data), Is.EqualTo(0), "a root against itself");
        }

        [Test]
        public void AFamilysMarchTakesNoMoreHazeThanItsRoots()
        {
            ResolvedLook nanjing = PlaceLookResolver.ResolveLevel("nanjing");
            double share = PlaceLookResolver.MarchShare(nanjing.RootData, nanjing.Data);
            Assert.That(share, Is.LessThan(0.1).And.GreaterThan(0), "the field's march at its own clear air's haze, not the mist's");
            Assert.That(nanjing.Data.HazeExtinction * share, Is.EqualTo(nanjing.RootData.HazeExtinction).Within(1e-9));
            ResolvedLook shiroyama = PlaceLookResolver.ResolveLevel("shiroyama");
            Assert.That(PlaceLookResolver.MarchShare(shiroyama.RootData, shiroyama.Data), Is.EqualTo(1), "a mist thinner than the wood's own: the wood's march as tuned");
        }

        [Test]
        public void UnderABattleCardsMistTheMenAreHazedAsThePageHazesThem()
        {
            // the page's FogExp2 for the men agrees with the haze at ENV.air.fogMatch: exp(-(d 40)^2) = exp(-extinction 40)
            double v = 226, d = PlaceLookResolver.WebFog(v);
            Assert.That(Math.Exp(-(d * 40) * (d * 40)), Is.EqualTo(Math.Exp(-Hacs.Viewer.Env.EnvConfig.Air.Koschmieder / v * 40)).Within(1e-12));
            Assert.That(d, Is.GreaterThan(2 * PlaceLookResolver.AirFog(v)), "thicker near than the 2% at the visibility");
            // a battle card's weather is brought, a place's own day is not
            ResolvedLook wokou = PlaceLookResolver.ResolveLevel("wokou");
            Assert.That(wokou.Brought, Is.True);
            Assert.That(PlaceLookResolver.Resolve("canaltown").Brought, Is.False);
            Assert.That(PlaceLookResolver.Resolve("meadow").Brought, Is.False);
            // brought: never thinner than the page's; the place's own day: as its family moves it
            double fog = PlaceLookResolver.FogFor(0.0019, wokou.Deltas.FogGain, 1, wokou.Data.Visibility, true);
            Assert.That(fog, Is.EqualTo(PlaceLookResolver.WebFog(wokou.Data.Visibility)).Within(1e-12));
            Assert.That(PlaceLookResolver.FogFor(0.0019, wokou.Deltas.FogGain, 1, wokou.Data.Visibility), Is.EqualTo(PlaceLookResolver.AirFog(wokou.Data.Visibility)).Within(1e-12));
            Assert.That(PlaceLookResolver.FogFor(0.05, 1, 1, wokou.Data.Visibility, true), Is.EqualTo(0.05), "a family's thicker fog kept");
            // hazed as the page: a battle card's mist thicker than its family's root's; not the places under their own day, nor a mist thinner than the wood's own
            Assert.That(PlaceLookResolver.HazedAsThePage(wokou), Is.True);
            Assert.That(PlaceLookResolver.HazedAsThePage(PlaceLookResolver.ResolveLevel("nanjing")), Is.True);
            Assert.That(PlaceLookResolver.HazedAsThePage(PlaceLookResolver.ResolveLevel("sekigahara")), Is.False);
            Assert.That(PlaceLookResolver.HazedAsThePage(PlaceLookResolver.Resolve("meadow")), Is.False);
            Assert.That(PlaceLookResolver.HazedAsThePage(PlaceLookResolver.Resolve("sengoku")), Is.False);
        }

        [Test]
        public void TheFogFallsAsThePagesHazeDoesAndThinsForAHighEye()
        {
            // (next16) Unity's exponential fog agrees with the page's exponential-squared one at ENV.air.fogMatch, and is far thinner beyond it
            double squared = PlaceLookResolver.WebFog(282), exp = PlaceLookResolver.ExpFog(squared, 2, 26);
            double match = Hacs.Viewer.Env.EnvConfig.Air.FogMatch;
            Assert.That(Math.Exp(-exp * match), Is.EqualTo(Math.Exp(-(squared * match) * (squared * match))).Within(1e-12));
            Assert.That(Math.Exp(-exp * 300), Is.GreaterThan(1000 * Math.Exp(-(squared * 300) * (squared * 300))));
            // the chase camera's few metres: as tuned; from 60 m up a 26 m haze's mean over the sight line: thinner, never thicker
            Assert.That(PlaceLookResolver.ExpFog(squared, PlaceLookResolver.FogEyeFrom, 26), Is.EqualTo(exp).Within(1e-15));
            double high = PlaceLookResolver.ExpFog(squared, 60, 26);
            Assert.That(high, Is.LessThan(exp * 0.5).And.GreaterThan(exp * 0.3));
            Assert.That(PlaceLookResolver.ExpFog(squared, 60, 0), Is.EqualTo(exp), "no haze height known: no thinning");
        }

        [Test]
        public void AnOpenAirPlaceOfTheDustUnderAClearSkyIsTheFieldsNotTheArenasSepia()
        {
            // Tumu: the Gobi steppe under the card's clear sky is drawn by the open air's clear-day family, moved by its own data
            ResolvedLook tumu = PlaceLookResolver.ResolveLevel("tumu");
            Assert.That(tumu.Data.WeatherName, Is.EqualTo("clear"));
            Assert.That(tumu.Family, Is.EqualTo(PlaceFamilies.Field));
            Assert.That(tumu.Planned, Is.EqualTo(PlaceFamilies.Dust));
            Assert.That(tumu.DeltasFromData, Is.True);
            // (next19) under a dust too the open steppe is the Field's (the steppe's finish over it); the switch off, the dust's family as before
            Assert.That(PlaceLookResolver.Resolve("mobei").Family, Is.EqualTo(PlaceFamilies.Field));
            Assert.That(PlaceLookResolver.ResolveLevel("ainJalut").Family, Is.EqualTo(PlaceFamilies.Field));
            Assert.That(PlaceLookResolver.ResolveLevel("hattin").Family, Is.EqualTo(PlaceFamilies.Field));
            Assert.That(PlaceLookResolver.Resolve("carrhae").Family, Is.EqualTo(PlaceFamilies.Field));
            PlaceFamilies.DustSteppeByField = false;
            try
            {
                Assert.That(PlaceLookResolver.Resolve("mobei").Family, Is.EqualTo(PlaceFamilies.Dust));
                Assert.That(PlaceLookResolver.ResolveLevel("hattin").Family, Is.EqualTo(PlaceFamilies.Dust));
                Assert.That(PlaceLookResolver.Resolve("carrhae").Family, Is.EqualTo(PlaceFamilies.Dust));
            }
            finally { PlaceFamilies.DustSteppeByField = true; }
            Assert.That(PlaceLookResolver.Resolve("colosseum").Family, Is.EqualTo(PlaceFamilies.Dust));
            Assert.That(PlaceLookResolver.Resolve("colosseum").IsRoot, Is.True);
            // the rule touches no other family
            Assert.That(PlaceFamilies.DrawnBy(PlaceFamilies.Mist, "sengoku", tumu.Data), Is.EqualTo(PlaceFamilies.Mist));
            Assert.That(PlaceFamilies.DrawnBy(PlaceFamilies.Dust, "colosseum", tumu.Data), Is.EqualTo(PlaceFamilies.Dust));
        }

        [Test]
        public void APlaceUnderItsOwnWeatherDrawsThePagesSky()
        {
            // (next17: the meadow's heavy cloud is not the field's clear day: its sky and light the page's, not the field's golden hour graded by the heavy weather)
            Assert.That(PlaceLookResolver.Resolve("meadow").OwnWeather, Is.True);
            Assert.That(PlaceLookResolver.Resolve("meadow").PageSky, Is.True);
            Assert.That(PlaceLookResolver.Resolve("field").OwnWeather, Is.False);
            Assert.That(PlaceLookResolver.Resolve("plain").OwnWeather, Is.False);
            Assert.That(PlaceLookResolver.Resolve("edoMansion").OwnWeather, Is.False, "a night keeps its own look");
            Assert.That(PlaceLookResolver.Resolve("canaltown").OwnWeather, Is.True, "(12-22) the canal town's damp morning, under the open air now, is not the field's clear day");
        }
    }
}
