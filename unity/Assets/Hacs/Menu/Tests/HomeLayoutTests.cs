using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// The CSS media queries and clamp() sizes of the home screen. Each expected value is worked out from the formula in boxer.css
    /// (the line is cited), not measured in a browser.
    /// </summary>
    public class HomeLayoutTests
    {
        [TestCase(1600f, 900f, false, false, false)]
        [TestCase(1600f, 700f, false, true, false)]
        [TestCase(700f, 900f, true, false, false)]
        [TestCase(760f, 900f, true, false, false)]   // max-width: 760px holds at 760
        [TestCase(760.5f, 900f, false, false, false)] // the gap: neither max-width: 760px nor min-width: 761px holds
        [TestCase(760.5f, 700f, false, false, false)]
        [TestCase(761f, 900f, false, false, false)]
        [TestCase(761f, 760f, false, true, false)]   // min-width: 761px and max-height: 760px
        [TestCase(761f, 761f, false, false, false)]
        [TestCase(760f, 700f, true, false, false)]   // a phone on its side is Narrow, not Short
        [TestCase(760f, 400f, true, false, false)]   // and not VeryShort: boxer.css L2514 has min-width: 761px
        [TestCase(760.5f, 400f, false, false, false)]
        [TestCase(761f, 400f, false, true, true)]
        [TestCase(1000f, 460f, false, true, true)]   // max-height: 460px holds at 460
        [TestCase(1000f, 461f, false, true, false)]
        [TestCase(1000f, 480f, false, true, false)]
        public void BreakpointsMirrorTheMediaQueries(float width, float height, bool narrow, bool shortWindow, bool veryShort)
        {
            Assert.That(Breakpoints.Narrow(width, height), Is.EqualTo(narrow));
            Assert.That(Breakpoints.Short(width, height), Is.EqualTo(shortWindow));
            Assert.That(Breakpoints.VeryShort(width, height), Is.EqualTo(veryShort));
        }

        [Test]
        public void SizesOfAWideWindow1600x900()
        {
            Assert.That(HomeLayout.TitleSize(1600f, 900f), Is.EqualTo(80f), "L2129 clamp(38px, 5.3vw, 80px): 84.8 -> 80");
            Assert.That(HomeLayout.LedeSize(1600f, 900f), Is.EqualTo(25f), "L1980 clamp(18px, 1.9vw, 25px): 30.4 -> 25");
            Assert.That(HomeLayout.ScreenGap(1600f, 900f), Is.EqualTo(27f).Within(1e-3), "L279 clamp(14px, 3vh, 28px): 27");
            Assert.That(HomeLayout.TitlePaddingX(1600f, 900f), Is.EqualTo(54f), "L2126 clamp(18px, 4vw, 54px): 64 -> 54");
            Assert.That(HomeLayout.TitleCornerLength(1600f, 900f), Is.EqualTo(26f), "L2126 --corner-len: 26px");
        }

        [Test]
        public void SizesOfAShortWindow1600x700()
        {
            Assert.That(HomeLayout.TitleSize(1600f, 700f), Is.EqualTo(58.8f).Within(1e-3), "L2133 clamp(34px, 8.4vh, 62px): 58.8");
            Assert.That(HomeLayout.ScreenGap(1600f, 700f), Is.EqualTo(21f).Within(1e-3), "L279: 3vh = 21");
            Assert.That(HomeLayout.TitleSize(1600f, 1000f), Is.EqualTo(80f), "not short: L2129");
        }

        [Test]
        public void SizesOfAPhoneOnItsSide1000x400()
        {
            Assert.That(HomeLayout.TitleSize(1000f, 400f), Is.EqualTo(28f), "L2518 clamp(28px, 7vh, 36px): 28");
            Assert.That(HomeLayout.TitleSize(1000f, 460f), Is.EqualTo(32.2f).Within(1e-3), "L2518: 7vh of 460");
            Assert.That(HomeLayout.TitleSize(1000f, 200f), Is.EqualTo(28f), "L2518: 14 -> 28");
            Assert.That(HomeLayout.ScreenGap(1000f, 400f), Is.EqualTo(6f), "L2515 .home gap: 6px");
            Assert.That(HomeLayout.TitleSize(1000f, 461f), Is.EqualTo(38.724f).Within(1e-3), "just above: Short's L2133 8.4vh");
        }

        [Test]
        public void SizesOfAPhone()
        {
            Assert.That(HomeLayout.TitleSize(700f, 900f), Is.EqualTo(40f), "L2214 clamp(30px, 9.4vw, 40px): 65.8 -> 40");
            Assert.That(HomeLayout.TitleSize(320f, 640f), Is.EqualTo(30.08f).Within(1e-3), "L2214: 30.08");
            Assert.That(HomeLayout.TitleSize(300f, 640f), Is.EqualTo(30f), "L2214: 28.2 -> 30");
            Assert.That(HomeLayout.LedeSize(700f, 900f), Is.EqualTo(15f), "L2215 font-size: 15px");
            Assert.That(HomeLayout.ScreenGap(700f, 900f), Is.EqualTo(12f), "L400 .screen gap: 12px");
            Assert.That(HomeLayout.TitlePaddingX(700f, 900f), Is.EqualTo(14f), "L2212 padding: 6px 14px 8px");
            Assert.That(HomeLayout.TitleCornerLength(700f, 900f), Is.EqualTo(18f));
        }

        [Test]
        public void KickersAreTrackedLessOnAPhone()
        {
            Assert.That(HomeLayout.KickerTracking(1600f, 900f), Is.EqualTo(0.14f));
            Assert.That(HomeLayout.KickerTracking(760f, 900f), Is.EqualTo(0.07f), "L2277 letter-spacing: 0.07em at max-width: 760px");
        }

        [Test]
        public void SizesAreClamped()
        {
            Assert.That(HomeLayout.TitleSize(800f, 900f), Is.EqualTo(42.4f).Within(1e-3), "L2129: 5.3vw of 800");
            Assert.That(HomeLayout.TitleSize(10000f, 5000f), Is.EqualTo(80f));
            Assert.That(HomeLayout.ScreenGap(1600f, 466f), Is.EqualTo(14f), "L279: 13.98 -> 14");
            Assert.That(HomeLayout.ScreenGap(1600f, 2000f), Is.EqualTo(28f), "L279: 60 -> 28");
        }

        [Test]
        public void TrackingIsCspaceInPixelsOfTheEmAtTheFontSize()
        {
            Assert.That(Tracking.Apply("TUTORIAL", 0.12f, 13.5f), Is.EqualTo("<cspace=1.62px>TUTORIAL</cspace>"));
            Assert.That(Tracking.Apply("H", 0.5f, 13f), Is.EqualTo("<cspace=6.5px>H</cspace>"));
            Assert.That(Tracking.Apply("x", 0f, 13f), Is.EqualTo("x"));
            Assert.That(Tracking.Apply("x", 0.1f, 0f), Is.EqualTo("x"));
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
