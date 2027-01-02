using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // (next18) A weather's finish is shared by every place under that weather; a place tunes only its colour and light over it. No Unity: runs in dotnet
    // (unity/dotnet-places) and in the editor.
    public class PlaceWeatherLookTests
    {
        [Test]
        public void AStormIsAsDarkInTheTownAsOnTheMeadow()
        {
            ResolvedLook Storm(string place) => PlaceLookResolver.ResolvePreset(place, PlaceHours.Compose(place, null, "storm"));
            ResolvedLook meadow = Storm("meadow");
            foreach (string place in new[] { "canaltown", "coastFort", "pearlRiver", "agincourt" })
            {
                ResolvedLook storm = Storm(place);
                Assert.That(storm.Data.WeatherName, Is.EqualTo("rainstorm"), place);
                // (the town's meter, told of dark flags under half a sky, opened the lens 1.1 stops over the meadow's)
                Assert.That(storm.Data.HazeStops, Is.EqualTo(meadow.Data.HazeStops).Within(0.05), place);
                PlaceWeatherLook look = PlaceWeatherLook.For(place, "rainstorm", false);
                Assert.That(look.DeckShade, Is.EqualTo(PlaceWeatherLook.Storm.DeckShade), place + ": the one storm's deck");
                Assert.That(look.CropLight, Is.LessThan(0.5f), place);
            }
            Assert.That(PlaceWeatherLook.For("canaltown", "rainstorm", false), Is.SameAs(PlaceWeatherLook.TownStorm));
            Assert.That(PlaceWeatherLook.CanalDawn.CropLight, Is.EqualTo(1f), "the town's own day as it was");
            // (and only a storm is metered so: the town's showers still are as the town tells it)
            ResolvedLook rain = PlaceLookResolver.ResolvePreset("canaltown", WeatherPresets.For("canaltown", "rain"));
            Assert.That(rain.Data.MeterStops, Is.EqualTo(PlaceLookResolver.MeterStopsOf(Hacs.Viewer.Env.EnvAir.State(rain.Data.Day, rain.Data.Weather), rain.Data.Weather, rain.Data.Day)).Within(1e-9));
        }

        [Test]
        public void EveryPlaceUnderTheHeavyWeatherSharesTheStormBreak()
        {
            // (live2: the meadow tunes its sun's turn and ground over the storm's finish: a tuned copy of it, the finish itself unchanged)
            Assert.That(PlaceWeatherLook.For("meadow", "heavy", true).Name, Is.EqualTo(PlaceWeatherLook.StormBreak.Name));
            Assert.That(PlaceWeatherLook.For("meadow", "heavy", true).SunTurn, Is.EqualTo(160f));
            Assert.That(PlaceWeatherLook.For("anyOtherPlace", "heavy", false), Is.SameAs(PlaceWeatherLook.StormBreak));
            Assert.That(PlaceWeatherLook.StormBreak.CloudSize, Is.GreaterThan(0f));
        }

        [Test]
        public void AnOwnWeatherWithoutAFinishGetsTheOwnOneAndABroughtOneNone()
        {
            // (live6: the own finish with the ground kit laid on it: its grade the own one's)
            PlaceWeatherLook own = PlaceWeatherLook.For("catalaunian", "overcast", true);
            Assert.That(own.Name, Is.EqualTo(PlaceWeatherLook.Own.Name));
            Assert.That(own.Saturation, Is.EqualTo(PlaceWeatherLook.Own.Saturation));
            Assert.That(PlaceWeatherLook.For("pearlRiver", "overcast", false), Is.Null);
            Assert.That(PlaceWeatherLook.Own.CloudSize, Is.EqualTo(0f));
        }

        [Test]
        public void AgincourtsDayIsTheMorningAfterRainMadeAfterTheStormBreakWhichStaysAsItWas()
        {
            // (the meadow's variants: Agincourt's overcast was the own finish's, near black; it picks the morning after rain, a copy of the storm break)
            PlaceWeatherLook agincourt = PlaceWeatherLook.For("agincourt", "overcast", true);
            Assert.That(agincourt, Is.SameAs(PlaceWeatherLook.AfterRain));
            Assert.That(PlaceWeatherLook.For("anyOtherPlace", "afterrain", false), Is.SameAs(PlaceWeatherLook.AfterRain), "by name over any place");
            Assert.That(agincourt, Is.Not.SameAs(PlaceWeatherLook.StormBreak));
            Assert.That(agincourt.SkyMapPath, Is.EqualTo(PlaceWeatherLook.StormBreak.SkyMapPath), "the one photographed deck");
            Assert.That(agincourt.Exposure, Is.GreaterThan(PlaceWeatherLook.Own.Exposure + 0.5f), "light, not the own finish's dusk");
            Assert.That(agincourt.CloudShade, Is.GreaterThan(PlaceWeatherLook.StormBreak.CloudShade), "a thin deck's soft shade");
            Assert.That(agincourt.Flowers, Is.EqualTo(0f));
            Assert.That(PlaceWeatherLook.StormBreak.Flowers, Is.GreaterThan(0f));
            Assert.That(PlaceWeatherLook.For("meadow", "heavy", true).Name, Is.EqualTo("heavy"));
            PlaceWeatherLook moon = PlaceWeatherLook.For("agincourt", "overcast", true, false, true);
            Assert.That(moon, Is.SameAs(PlaceWeatherLook.MoonField), "its night has no snow and no lamps: the moon's own");
            Assert.That(moon.SunGain, Is.GreaterThan(PlaceWeatherLook.BlueHour.SunGain), "by the moon");
            Assert.That(moon.FillGain, Is.EqualTo(PlaceWeatherLook.BlueHour.FillGain), "not by the sky");
        }

        [Test]
        public void TheGroundKitIsLaidOnTheOwnAndSteppeFinishesAndLeavesThemAlone()
        {
            PlaceWeatherLook own = PlaceWeatherLook.WithKitGround(PlaceWeatherLook.Own, true);
            Assert.That(own.Aerial, Is.EqualTo(PlaceWeatherLook.Own.Aerial));
            Assert.That(own.Ao, Is.EqualTo(PlaceWeatherLook.Kit.Ao));
            Assert.That(own.BladeLawn, Is.EqualTo(PlaceWeatherLook.Kit.BladeLawn));
            Assert.That(PlaceWeatherLook.Own.BladeCalm, Is.EqualTo(0f));
            PlaceWeatherLook steppe = PlaceWeatherLook.WithKitGround(PlaceWeatherLook.Steppe, false);
            Assert.That(steppe.BladeCalm, Is.EqualTo(PlaceWeatherLook.Steppe.BladeCalm), "(live10) the steppe's own: its straw glows against the sun");
            Assert.That(steppe.BladeRoot, Is.EqualTo(PlaceWeatherLook.Kit.BladeRoot));
            Assert.That(steppe.Aerial, Is.EqualTo(PlaceWeatherLook.Steppe.Aerial));
            Assert.That(steppe.BladeLawn, Is.EqualTo(0f));
            Assert.That(steppe.BladeGrey, Is.EqualTo(0f));
            Assert.That(steppe.Tussocks, Is.EqualTo(PlaceWeatherLook.Steppe.Tussocks));
        }

        [Test]
        public void APlacesTuneLaysItsColourAndLightOverTheSharedFinishAndLeavesTheFinishAlone()
        {
            PlaceWeatherLook.Tunes["tunedTestPlace"] = new PlaceWeatherLook.Tune { Exposure = 0.25f, Saturation = 5f, Red = 0.9f, Blue = 1.1f };
            try
            {
                PlaceWeatherLook storm = PlaceWeatherLook.StormBreak, tuned = PlaceWeatherLook.For("tunedTestPlace", "heavy", true);
                Assert.That(tuned, Is.Not.SameAs(storm));
                Assert.That(tuned.Exposure, Is.EqualTo(storm.Exposure + 0.25f).Within(1e-6f));
                Assert.That(tuned.Saturation, Is.EqualTo(storm.Saturation + 5f).Within(1e-6f));
                Assert.That(tuned.Red, Is.EqualTo(storm.Red * 0.9f).Within(1e-6f));
                Assert.That(tuned.Blue, Is.EqualTo(storm.Blue * 1.1f).Within(1e-6f));
                Assert.That(tuned.CloudLit, Is.EqualTo(storm.CloudLit));
                Assert.That(tuned.Haze, Is.EqualTo(storm.Haze));
            }
            finally { PlaceWeatherLook.Tunes.Remove("tunedTestPlace"); }
        }

        // (next20) The steppe's warmth is the ground's and its dust's, not the frame's: its sky and men stay neutral.
        [Test]
        public void TheSteppesWarmthIsOnTheGroundAndTheHazeNotTheFrame()
        {
            PlaceWeatherLook steppe = PlaceWeatherLook.Steppe;
            Assert.That(steppe.Red, Is.EqualTo(1f));
            Assert.That(steppe.Blue, Is.EqualTo(1f));
            Assert.That(steppe.GroundRed, Is.GreaterThan(1f));
            Assert.That(steppe.GroundBlue, Is.LessThan(1f));
            // (live11: the far dunes read a pink band where the reference's distance melts into a pale grey-blue: the warmth all on the ground, the dust's haze cool)
            Assert.That(steppe.HazeRed, Is.LessThanOrEqualTo(1f));
            Assert.That(steppe.HazeBlue, Is.GreaterThanOrEqualTo(steppe.HazeRed));
            Assert.That(steppe.Tussocks, Is.GreaterThan(0f), "a dry steppe's grass stands in tussocks");
            Assert.That(steppe.Pebbles, Is.GreaterThan(0f), "and its gravel lies loose");
            Assert.That(PlaceWeatherLook.StormBreak.Tussocks, Is.EqualTo(0f));
        }

        [Test]
        public void APlacesTuneScalesTheGroundsAndHazesWarmthAndCanTakeTheDryGroundAway()
        {
            PlaceWeatherLook.Tunes["tunedTestPlace"] = new PlaceWeatherLook.Tune { GroundRed = 0.9f, GroundBlue = 1.2f, HazeRed = 0.8f, HazeBlue = 1.1f, Dry = 0f };
            try
            {
                PlaceWeatherLook steppe = PlaceWeatherLook.Steppe, tuned = PlaceWeatherLook.For("tunedTestPlace", "steppe", false);
                Assert.That(tuned.GroundRed, Is.EqualTo(steppe.GroundRed * 0.9f).Within(1e-6f));
                Assert.That(tuned.GroundBlue, Is.EqualTo(steppe.GroundBlue * 1.2f).Within(1e-6f));
                Assert.That(tuned.HazeRed, Is.EqualTo(steppe.HazeRed * 0.8f).Within(1e-6f));
                Assert.That(tuned.HazeBlue, Is.EqualTo(steppe.HazeBlue * 1.1f).Within(1e-6f));
                Assert.That(tuned.Tussocks, Is.EqualTo(0f));
                Assert.That(tuned.Pebbles, Is.EqualTo(0f));
                Assert.That(steppe.Tussocks, Is.GreaterThan(0f), "the shared finish is left alone");
            }
            finally { PlaceWeatherLook.Tunes.Remove("tunedTestPlace"); }
        }

        // (live10) The steppe facing its sun: a sun in the sky, a sky that goes blue overhead, straw tussocks; Tumu's sun low, Carrhae's noon kept; a grassland keeps its green.
        [Test]
        public void TheSteppeShowsItsSunAndStrawAndAPlaceTuneSetsItsSunsHeight()
        {
            PlaceWeatherLook steppe = PlaceWeatherLook.Steppe;
            Assert.That(steppe.SunGlow, Is.GreaterThan(0f));
            Assert.That(steppe.SkyHaze, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(steppe.BladeDry, Is.GreaterThan(0.5f));
            Assert.That(steppe.SunHeight, Is.EqualTo(0f), "the shared finish keeps each day's sun");
            Assert.That(PlaceWeatherLook.For("mobei", "clear", false, true).SunHeight, Is.GreaterThan(0f).And.LessThan(25f));
            Assert.That(PlaceWeatherLook.For("carrhae", "dust", false, true).SunHeight, Is.EqualTo(0f));
            PlaceWeatherLook plain = PlaceWeatherLook.For("plain", "clear", false);
            Assert.That(plain.BladeDry, Is.EqualTo(0f));
            Assert.That(plain.GroundLight, Is.EqualTo(1f));
            Assert.That(PlaceWeatherLook.StormBreak.SunGlow, Is.EqualTo(0f));
        }

        // (next20) A night is the blue hour's: its dome re-hued blue from the horizon up, never black, and no frame-wide cast to turn its horizon green.
        [Test]
        public void TheBlueHoursDomeIsBlueAndNeverBlack()
        {
            PlaceWeatherLook night = PlaceWeatherLook.For("anyPlace", "clear", false, night: true);
            Assert.That(night, Is.SameAs(PlaceWeatherLook.BlueHour));
            Assert.That(night.Blue, Is.EqualTo(1f));
            Assert.That(night.NightFloor, Is.GreaterThan(0f));
            foreach (int hex in new[] { night.NightZenith, night.NightHorizon })
            {
                int r = (hex >> 16) & 255, g = (hex >> 8) & 255, b = hex & 255;
                Assert.That(b, Is.GreaterThan(g), "blue over green: " + hex.ToString("x6"));
                Assert.That(g, Is.GreaterThanOrEqualTo(r));
            }
        }

        // (next20) Screen shafts are the storm's alone (off until judged live); no clear weather or night draws them.
        [Test]
        public void NoClearWeatherOrNightDrawsScreenShafts()
        {
            Assert.That(PlaceWeatherLook.StormBreak.ScreenShafts, Is.GreaterThanOrEqualTo(0f));
            Assert.That(PlaceWeatherLook.Steppe.ScreenShafts, Is.EqualTo(0f));
            Assert.That(PlaceWeatherLook.BlueHour.ScreenShafts, Is.EqualTo(0f));
            Assert.That(PlaceWeatherLook.Own.ScreenShafts, Is.EqualTo(0f));
        }
    }
}
