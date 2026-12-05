using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// The shared screen sizes and the Battle Mode grid. Each expected value is worked out from the boxer.css formula cited, not measured.
    /// </summary>
    public class LevelsLayoutTests
    {
        [Test]
        public void TheBodyIs980WideOrTheScreenLessItsPadding()
        {
            Assert.That(ScreenLayout.BodyWidth(1600f), Is.EqualTo(980f), "L285 min(980px, 100%)");
            Assert.That(ScreenLayout.BodyWidth(700f), Is.EqualTo(668f), "700 - 2 * 16 (L279 padding)");
            Assert.That(ScreenLayout.BodyWidth(1000f), Is.EqualTo(968f));
        }

        [Test]
        public void TheGapBetweenHeadAndBodyFollowsTheHeight()
        {
            Assert.That(ScreenLayout.Gap(1600f, 900f), Is.EqualTo(27f).Within(1e-3), "L279 clamp(14px, 3vh, 28px)");
            Assert.That(ScreenLayout.Gap(1000f, 400f), Is.EqualTo(14f), "12 -> 14");
            Assert.That(ScreenLayout.Gap(700f, 900f), Is.EqualTo(12f), "L400");
            Assert.That(HomeLayout.ScreenGap(1000f, 400f), Is.EqualTo(6f), "the home's own very-short gap, L2515");
            Assert.That(HomeLayout.ScreenGap(1600f, 900f), Is.EqualTo(ScreenLayout.Gap(1600f, 900f)));
        }

        [Test]
        public void TheTitleAndItsRules()
        {
            Assert.That(ScreenLayout.TitleSize(1600f), Is.EqualTo(62f), "L2116 clamp(34px, 5vw, 62px): 80 -> 62");
            Assert.That(ScreenLayout.TitleSize(700f), Is.EqualTo(35f), "5vw of 700");
            Assert.That(ScreenLayout.TitleSize(500f), Is.EqualTo(34f), "25 -> 34");
            Assert.That(ScreenLayout.FlankWidth(1600f, 900f), Is.EqualTo(120f), "L2117 clamp(28px, 8vw, 120px): 128 -> 120");
            Assert.That(ScreenLayout.FlankWidth(1000f, 400f), Is.EqualTo(80f), "8vw of 1000");
            Assert.That(ScreenLayout.FlankWidth(700f, 900f), Is.EqualTo(26f), "L2120");
            Assert.That(ScreenLayout.FlankGap(1600f), Is.EqualTo(22f), "L2118 clamp(10px, 1.6vw, 22px): 25.6 -> 22");
            Assert.That(ScreenLayout.FlankGap(1000f), Is.EqualTo(16f).Within(1e-3), "1.6vw of 1000");
            Assert.That(ScreenLayout.HeadPaddingTop(700f, 900f), Is.EqualTo(40f), "L393");
            Assert.That(ScreenLayout.HeadPaddingTop(1600f, 900f), Is.EqualTo(0f));
        }

        [Test]
        public void TheGridFillsAsManyTwoHundredPixelTracksAsItHolds()
        {
            // L290 repeat(auto-fill, minmax(200px, 1fr)), gap 10: columns = floor((W + 10) / 210), W = the body's width
            Assert.That(LevelsLayout.Columns(1600f, 900f), Is.EqualTo(4), "(980 + 10) / 210 = 4.7");
            Assert.That(LevelsLayout.CardWidth(1600f, 900f), Is.EqualTo(237.5f), "(980 - 3 * 10) / 4");
            Assert.That(LevelsLayout.Columns(1000f, 400f), Is.EqualTo(4), "(968 + 10) / 210 = 4.66");
            Assert.That(LevelsLayout.CardWidth(1000f, 400f), Is.EqualTo(234.5f), "(968 - 30) / 4");
            Assert.That(LevelsLayout.Columns(761f, 900f), Is.EqualTo(3), "(729 + 10) / 210 = 3.5");
            Assert.That(LevelsLayout.Columns(450f, 900f), Is.EqualTo(2), "a phone has two whatever the width, L1308");
            Assert.That(LevelsLayout.Columns(300f, 900f), Is.EqualTo(2));
        }

        [Test]
        public void APhoneHasTwoColumnsAndTighterCards()
        {
            Assert.That(LevelsLayout.CardWidth(700f, 900f), Is.EqualTo(330f), "(668 - 8) / 2");
            Assert.That(LevelsLayout.Gap(700f, 900f), Is.EqualTo(8f), "L1308");
            Assert.That(LevelsLayout.Gap(1600f, 900f), Is.EqualTo(10f), "L290");
            Assert.That(LevelsLayout.CardPadding(700f, 900f), Is.EqualTo(10f), "L1309");
            Assert.That(LevelsLayout.CardPadding(1600f, 900f), Is.EqualTo(14f), "L291");
        }

        [Test]
        public void TrackingOfTheKickersAndTheCountPill()
        {
            Assert.That(LevelsLayout.KickerTracking(1600f, 900f), Is.EqualTo(0.14f), "L1840");
            Assert.That(LevelsLayout.KickerTracking(700f, 900f), Is.EqualTo(0.06f), "L1313");
            Assert.That(LevelsLayout.CountTracking(1600f, 900f), Is.EqualTo(0.1f), "L2667");
            Assert.That(LevelsLayout.CountTracking(700f, 900f), Is.EqualTo(0.06f), "L2670");
        }

        [Test]
        public void TheTutorialSpansTwoColumnsExceptOnAPhone()
        {
            Assert.That(LevelsLayout.TutorialSpan(1600f, 900f), Is.EqualTo(2), "L2643");
            Assert.That(LevelsLayout.TutorialSpan(700f, 900f), Is.EqualTo(1), "L2659");
        }

        [Test]
        public void APictureIsSixteenByNineAcrossTheCardInsideItsBorder()
        {
            Assert.That(LevelsLayout.ThumbHeight(237.5f), Is.EqualTo(235.5f * 9f / 16f).Within(1e-3), "L1303: 235.5 wide");
            Assert.That(LevelsLayout.ThumbHeight(330f), Is.EqualTo(184.5f).Within(1e-3), "L1311: 328 wide, 16:9");
        }
    }
}
