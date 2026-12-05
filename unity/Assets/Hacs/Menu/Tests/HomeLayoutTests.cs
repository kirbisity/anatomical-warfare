using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The CSS media queries and clamp() sizes of the home screen, checked against what the source's page computes in a browser at three sizes.</summary>
    public class HomeLayoutTests
    {
        [TestCase(1600f, 900f, false, false, false)]
        [TestCase(1600f, 700f, false, true, false)]
        [TestCase(700f, 900f, true, false, false)]
        [TestCase(760f, 900f, true, false, false)]   // max-width: 760px holds at 760
        [TestCase(761f, 760f, false, true, false)]   // min-width: 761px and max-height: 760px
        [TestCase(761f, 761f, false, false, false)]
        [TestCase(760f, 700f, true, false, false)]   // a phone on its side is Narrow, not Short
        [TestCase(1000f, 480f, false, true, true)]
        [TestCase(1000f, 481f, false, true, false)]
        public void BreakpointsMirrorTheMediaQueries(float width, float height, bool narrow, bool shortWindow, bool veryShort)
        {
            Assert.That(Breakpoints.Narrow(width, height), Is.EqualTo(narrow));
            Assert.That(Breakpoints.Short(width, height), Is.EqualTo(shortWindow));
            Assert.That(Breakpoints.VeryShort(width, height), Is.EqualTo(veryShort));
        }

        [Test]
        public void SizesAreWhatTheSourceComputesAt1600x900()
        {
            Assert.That(HomeLayout.TitleSize(1600f, 900f), Is.EqualTo(80f));
            Assert.That(HomeLayout.LedeSize(1600f, 900f), Is.EqualTo(25f));
            Assert.That(HomeLayout.ScreenGap(1600f, 900f), Is.EqualTo(27f).Within(1e-3));
            Assert.That(HomeLayout.TitlePaddingX(1600f, 900f), Is.EqualTo(54f));
        }

        [Test]
        public void SizesAreWhatTheSourceComputesAtAShortWindow()
        {
            Assert.That(HomeLayout.TitleSize(1600f, 700f), Is.EqualTo(58.8f).Within(1e-3));
            Assert.That(HomeLayout.ScreenGap(1600f, 700f), Is.EqualTo(21f).Within(1e-3));
            Assert.That(HomeLayout.TitleSize(1600f, 1000f), Is.EqualTo(80f));
            Assert.That(HomeLayout.TitleSize(1000f, 400f), Is.EqualTo(34f));
        }

        [Test]
        public void SizesAreWhatTheSourceComputesOnAPhone()
        {
            Assert.That(HomeLayout.TitleSize(700f, 900f), Is.EqualTo(40f));
            Assert.That(HomeLayout.TitleSize(320f, 640f), Is.EqualTo(30.08f).Within(1e-3));
            Assert.That(HomeLayout.TitleSize(300f, 640f), Is.EqualTo(30f));
            Assert.That(HomeLayout.LedeSize(700f, 900f), Is.EqualTo(15f));
            Assert.That(HomeLayout.ScreenGap(700f, 900f), Is.EqualTo(12f));
            Assert.That(HomeLayout.TitlePaddingX(700f, 900f), Is.EqualTo(14f));
            Assert.That(HomeLayout.TitleCornerLength(700f, 900f), Is.EqualTo(18f));
            Assert.That(HomeLayout.TitleCornerLength(1600f, 900f), Is.EqualTo(26f));
        }

        [Test]
        public void SizesAreClamped()
        {
            Assert.That(HomeLayout.TitleSize(800f, 900f), Is.EqualTo(42.4f).Within(1e-3));
            Assert.That(HomeLayout.TitleSize(10000f, 5000f), Is.EqualTo(80f));
            Assert.That(HomeLayout.ScreenGap(1600f, 100f), Is.EqualTo(14f));
            Assert.That(HomeLayout.ScreenGap(1600f, 2000f), Is.EqualTo(28f));
        }

        [Test]
        public void PlatesAreNumberedInRomanOrIdeographs()
        {
            Assert.That(new[] { HomeLayout.Numeral(0, Lang.En), HomeLayout.Numeral(1, Lang.En), HomeLayout.Numeral(2, Lang.En), HomeLayout.Numeral(3, Lang.En) },
                Is.EqualTo(new[] { "I", "II", "III", "IV" }));
            Assert.That(HomeLayout.Numeral(2, Lang.Zh), Is.EqualTo("三"));
        }

        [Test]
        public void TheTitleBreaksAtTheSpaceNearestTheMiddle()
        {
            Assert.That(HomeLayout.Balanced("HISTORICALLY ACCURATE COMBAT SIMULATOR"), Is.EqualTo("HISTORICALLY ACCURATE\nCOMBAT SIMULATOR"));
            Assert.That(HomeLayout.Balanced("历史精确格斗模拟器"), Is.EqualTo("历史精确格斗模拟器"));
            Assert.That(HomeLayout.Balanced("One"), Is.EqualTo("One"));
        }

        [Test]
        public void TheRealTitleBalancesAsTheSourceDoes()
        {
            string title = TestData.LoadStrings(Lang.En).T("game.title").ToUpperInvariant();
            Assert.That(HomeLayout.Balanced(title), Is.EqualTo("HISTORICALLY ACCURATE\nCOMBAT SIMULATOR"));
        }
    }
}
