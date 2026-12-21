using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // (next18) A weather's finish is shared by every place under that weather; a place tunes only its colour and light over it. No Unity: runs in dotnet
    // (unity/dotnet-places) and in the editor.
    public class PlaceWeatherLookTests
    {
        [Test]
        public void EveryPlaceUnderTheHeavyWeatherSharesTheStormBreak()
        {
            Assert.That(PlaceWeatherLook.For("meadow", "heavy", true), Is.SameAs(PlaceWeatherLook.StormBreak));
            Assert.That(PlaceWeatherLook.For("anyOtherPlace", "heavy", false), Is.SameAs(PlaceWeatherLook.StormBreak));
            Assert.That(PlaceWeatherLook.StormBreak.CloudSize, Is.GreaterThan(0f));
        }

        [Test]
        public void AnOwnWeatherWithoutAFinishGetsTheOwnOneAndABroughtOneNone()
        {
            Assert.That(PlaceWeatherLook.For("agincourt", "overcast", true), Is.SameAs(PlaceWeatherLook.Own));
            Assert.That(PlaceWeatherLook.For("pearlRiver", "overcast", false), Is.Null);
            Assert.That(PlaceWeatherLook.Own.CloudSize, Is.EqualTo(0f));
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
    }
}
