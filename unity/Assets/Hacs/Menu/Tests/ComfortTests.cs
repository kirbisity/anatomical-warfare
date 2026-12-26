using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The brightness and the softer flashes (Comfort): what a step adds, what the test picture shows, what a wrong word does.</summary>
    public sealed class ComfortTests
    {
        [TearDown]
        public void AsItWas()
        {
            Comfort.Take(PrefKeys.Brightness, "");
            Comfort.Take(PrefKeys.SoftFlashes, "");
        }

        [Test]
        public void TheMiddleStepLeavesThePictureAsMade_TheOthersEvenlyAbout()
        {
            Assert.That(DisplaySettings.Brightness.Fallback, Is.EqualTo("4"));
            Assert.That(Comfort.StopsOf("4"), Is.EqualTo(0));
            Assert.That(Comfort.StopsOf("7"), Is.EqualTo(-Comfort.StopsOf("1")).Within(1e-12));
            foreach (string unknown in new[] { "", null, "0", "8", "bright" }) Assert.That(Comfort.StopsOf(unknown), Is.EqualTo(0), unknown);
        }

        [Test]
        public void ASettingIsTakenByItsKey_AndAnotherLetBy()
        {
            Comfort.Take(PrefKeys.Brightness, "6");
            Comfort.Take(PrefKeys.SoftFlashes, "on");
            Comfort.Take(PrefKeys.Quality, "low");
            Assert.That(Comfort.Stops, Is.EqualTo(0.6).Within(1e-12));
            Assert.That(Comfort.Flash, Is.EqualTo(Comfort.SoftFlash));
            Comfort.Take(PrefKeys.SoftFlashes, "off");
            Assert.That(Comfort.Flash, Is.EqualTo(1));
        }

        [Test]
        public void TheMarks_OnePlain_OneBarely_OneNot_AndEachBrighterWithTheStep()
        {
            Assert.That(Comfort.Shown(0, "4") * 255, Is.GreaterThan(30));
            Assert.That(Comfort.Shown(1, "4") * 255, Is.InRange(8, 14));
            Assert.That(Comfort.Shown(2, "4") * 255, Is.LessThan(3));
            for (int mark = 0; mark < Comfort.Marks.Length; mark++)
                for (int step = Comfort.Darkest; step < Comfort.Brightest; step++)
                    Assert.That(Comfort.Shown(mark, (step + 1).ToString()), Is.GreaterThan(Comfort.Shown(mark, step.ToString())));
        }
    }
}
