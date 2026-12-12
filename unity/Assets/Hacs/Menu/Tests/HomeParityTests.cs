using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The home screen's rules of D9: text-wrap balance, the embers, reduced motion, the language the game opens in.</summary>
    public class HomeParityTests
    {
        private static float Ten(string text) => text.Length * 10f;   // a monospaced face, ten pixels a character

        [Test]
        public void ALineThatFitsStaysOneLine()
        {
            Assert.That(TextBalance.Balanced("one two three", Ten, 200f), Is.EqualTo("one two three"));
        }

        [Test]
        public void BalancedLinesKeepTheGreedyCountAtTheNarrowestWidth()
        {
            // greedy at 100px: "aa bb cc" (80) / "dd ee" (50). The narrowest width that still gives two lines is 80; at 70 it takes three.
            Assert.That(TextBalance.Greedy("aa bb cc dd ee", Ten, 100f), Is.EqualTo(new[] { "aa bb cc", "dd ee" }));
            Assert.That(TextBalance.Greedy("aa bb cc dd ee", Ten, 70f).Count, Is.EqualTo(3));
            Assert.That(TextBalance.Lines("aa bb cc dd ee", Ten, 100f), Is.EqualTo(new[] { "aa bb cc", "dd ee" }));
        }

        [Test]
        public void ALongFirstWordIsNotSplitAndTheLastLineIsNotAnOrphan()
        {
            // "aaaa bbbb cccc dddd eeee" at 120px: greedy "aaaa bbbb cccc" (140 > 120) -> "aaaa bbbb"(90) / "cccc dddd"(90) / "eeee"(40): 3 lines.
            // balanced at the narrowest width that keeps three lines: 90, which is where it already is. At 200px greedy is 2 lines, "aaaa bbbb cccc"/"dddd eeee":
            // the narrowest width with two lines is 140, the same split; the browser's balance is the greedy wrap at that width.
            Assert.That(TextBalance.Lines("aaaa bbbb cccc dddd eeee", Ten, 120f), Is.EqualTo(new[] { "aaaa bbbb", "cccc dddd", "eeee" }));
            Assert.That(TextBalance.Lines("aaaa bbbb cccc dddd eeee", Ten, 200f), Is.EqualTo(new[] { "aaaa bbbb cccc", "dddd eeee" }));
            // a case where the greedy wrap leaves a short last line: balance pulls a word down to it
            Assert.That(TextBalance.Greedy("aaaa bbbb cccc dddd", Ten, 140f), Is.EqualTo(new[] { "aaaa bbbb cccc", "dddd" }));
            Assert.That(TextBalance.Lines("aaaa bbbb cccc dddd", Ten, 140f), Is.EqualTo(new[] { "aaaa bbbb", "cccc dddd" }));
        }

        [Test]
        public void TheBalancedWrapIsTheBestTwoLineSplit()
        {
            string[] words = { "the", "last", "stand", "of", "the", "northern", "gate" };
            string text = string.Join(" ", words);
            float best = float.MaxValue;
            for (int i = 1; i < words.Length; i++)
                best = Math.Min(best, Math.Max(Ten(string.Join(" ", words.Take(i))), Ten(string.Join(" ", words.Skip(i)))));
            List<string> lines = TextBalance.Lines(text, Ten, Ten(text) - 10f);
            Assert.That(lines.Count, Is.EqualTo(2));
            Assert.That(lines.Max(Ten), Is.EqualTo(best));
        }

        [Test]
        public void ChineseBreaksBetweenAnyTwoCharactersButNotBeforeAClosingMark()
        {
            var lines = TextBalance.Greedy("历史精确战斗模拟器，开始", Ten, 60f);
            Assert.That(lines.Count, Is.GreaterThan(1));
            foreach (string line in lines) Assert.That(line.Length * 10f, Is.LessThanOrEqualTo(70f), "a closing mark may hang one over");
            Assert.That(lines.Any(l => l.StartsWith("，")), Is.False);
            Assert.That(string.Concat(lines), Is.EqualTo("历史精确战斗模拟器，开始"));
        }

        [Test]
        public void TheEmbersAreThePagesOwnNumbers()
        {
            Assert.That(Embers.Count, Is.EqualTo(14));
            // index 0: left 11%, rise 11 s, delay 0, sway -14 px (even: left), size 2; index 1: left 48%, rise 18 s, delay -2.3 s, sway +19, size 3
            Assert.That(Embers.LeftPercent(0), Is.EqualTo(11f));
            Assert.That(Embers.RiseSeconds(0), Is.EqualTo(11f));
            Assert.That(Embers.DelaySeconds(0), Is.EqualTo(0f));
            Assert.That(Embers.SwayPixels(0), Is.EqualTo(-14f));
            Assert.That(Embers.SizePixels(0), Is.EqualTo(2f));
            Assert.That(Embers.LeftPercent(1), Is.EqualTo(48f));
            Assert.That(Embers.RiseSeconds(1), Is.EqualTo(18f));
            Assert.That(Embers.DelaySeconds(1), Is.EqualTo(-2.3f).Within(1e-6));
            Assert.That(Embers.SwayPixels(1), Is.EqualTo(19f));
            Assert.That(Embers.SizePixels(1), Is.EqualTo(3f));
            // every ember sits inside the page and has the pace the page's formula gives
            for (int i = 0; i < Embers.Count; i++)
            {
                Assert.That(Embers.LeftPercent(i), Is.InRange(0f, 99f));
                Assert.That(Embers.RiseSeconds(i), Is.InRange(11f, 19f));
                Assert.That(Embers.DelaySeconds(i), Is.InRange(-13f, 0f));
                Assert.That(Math.Abs(Embers.SwayPixels(i)), Is.InRange(14f, 35f));
            }
        }

        [Test]
        public void AnEmberFadesInRisesAndOut()
        {
            // ember 0 starts at the foot at t=0 (no delay): invisible, then 0.75 at 12% of 11 s, 0.3 at 75%, gone at the top; it has risen 72vh by then
            EmberState start = Embers.At(0, 0f, 1000f);
            Assert.That(start.Alpha, Is.EqualTo(0f).Within(1e-6));
            Assert.That(start.Rise, Is.EqualTo(0f).Within(1e-3));
            Assert.That(Embers.At(0, 0.12f * 11f, 1000f).Alpha, Is.EqualTo(0.75f).Within(1e-5));
            Assert.That(Embers.At(0, 0.75f * 11f, 1000f).Alpha, Is.EqualTo(0.3f).Within(1e-5));
            EmberState late = Embers.At(0, 0.999f * 11f, 1000f);
            Assert.That(late.Alpha, Is.EqualTo(0f).Within(0.01f));
            Assert.That(late.Rise, Is.EqualTo(720f).Within(1f));
            Assert.That(late.Sway, Is.EqualTo(-14f).Within(0.1f));
            // it loops
            Assert.That(Embers.At(0, 11f + 3f, 1000f).Rise, Is.EqualTo(Embers.At(0, 3f, 1000f).Rise).Within(1e-3));
            // a negative delay: ember 1 is 2.3 s into its 18 s rise at t=0
            Assert.That(Embers.At(1, 0f, 1000f).Rise, Is.EqualTo(2.3f / 18f * 720f).Within(0.01f));
        }

        [Test]
        public void ReducedMotionFollowsTheSettingAndForAutoTheSystem()
        {
            Assert.That(Motion.IsReduced(MotionSetting.Auto, true), Is.True);
            Assert.That(Motion.IsReduced(MotionSetting.Auto, false), Is.False);
            Assert.That(Motion.IsReduced(MotionSetting.Reduced, false), Is.True);
            Assert.That(Motion.IsReduced(MotionSetting.Full, true), Is.False);
            Assert.That(Motion.Next(Motion.Next(Motion.Next(MotionSetting.Auto))), Is.EqualTo(MotionSetting.Auto));
            Assert.That(Motion.FromStored(7), Is.EqualTo(MotionSetting.Auto));
            Assert.That(Motion.FromStored((int)MotionSetting.Full), Is.EqualTo(MotionSetting.Full));
        }

        [Test]
        public void AStillPosterIsInFullAtOnceAtRestAndGoneWhenTheNextComes()
        {
            var pace = new BackdropPace(9f, 2.4f, 16f);
            SlideState still = BackdropTimeline.Still(0.001f, -1f);
            Assert.That(still.Alpha, Is.EqualTo(1f));
            Assert.That(still.Scale, Is.EqualTo(1.1f));
            Assert.That(still.X, Is.EqualTo(0f));
            Assert.That(still.Y, Is.EqualTo(0f));
            Assert.That(BackdropTimeline.Still(5f, 0f).Alpha, Is.EqualTo(0f));
            // the moving one at the same age is still fading in and drifting
            Assert.That(BackdropTimeline.Slide(1, 0.5f, -1f, pace).Alpha, Is.LessThan(1f));
        }

        [Test]
        public void TheTitleGradientRunsFromPaleGoldThroughGoldToDeepGold()
        {
            var top = GoldGradient.At(0f);
            Assert.That(new[] { top.R, top.G, top.B }, Is.EqualTo(new float[] { 0xfb, 0xe7, 0xab }));
            var middle = GoldGradient.At(0.42f);
            Assert.That(new[] { middle.R, middle.G, middle.B }, Is.EqualTo(new float[] { 0xe3, 0xbd, 0x63 }));
            var end = GoldGradient.At(1f);
            Assert.That(new[] { end.R, end.G, end.B }, Is.EqualTo(new float[] { 0xb8, 0x89, 0x2f }));
            var halfway = GoldGradient.At(0.21f);   // half of the first span
            Assert.That(halfway.R, Is.EqualTo((0xfb + 0xe3) / 2f).Within(1e-3));
            // two lines share one gradient: the second line's first band is where the first line's last ends
            var lastOfFirst = GoldGradient.Band(0, 2, GradientTitle_Bands - 1, GradientTitle_Bands);
            var firstOfSecond = GoldGradient.Band(1, 2, 0, GradientTitle_Bands);
            Assert.That(Math.Abs(lastOfFirst.G - firstOfSecond.G), Is.LessThan(8f), "no jump at the join of the lines");
        }

        private const int GradientTitle_Bands = 14;

        [Test]
        public void TheTitleLookIsThePagesBySizeLanguageAndWindow()
        {
            Assert.That(HomeLayout.TitleSize(1600, 900, Lang.En), Is.EqualTo(HomeLayout.TitleSize(1600, 900)));
            Assert.That(HomeLayout.TitleSize(1600, 900, Lang.Zh), Is.EqualTo(98f), "clamp(42px, 6.6vw, 98px) at 1600 is 105.6, so 98");
            Assert.That(HomeLayout.TitleSize(700, 900, Lang.Zh), Is.EqualTo(46.2f).Within(1e-3), "Chinese keeps its size on a phone (L2132 out-ranks L2214)");
            Assert.That(HomeLayout.TitleLineHeight(1600, 900, Lang.En), Is.EqualTo(1f));
            Assert.That(HomeLayout.TitleLineHeight(700, 900, Lang.En), Is.EqualTo(1.02f));
            Assert.That(HomeLayout.TitleLineHeight(1600, 900, Lang.Zh), Is.EqualTo(1.1f));
            Assert.That(HomeLayout.TitleTracking(Lang.En), Is.EqualTo(0.045f));
            Assert.That(HomeLayout.TitleTracking(Lang.Zh), Is.EqualTo(0.12f));
            Assert.That(HomeLayout.TitleIndent(Lang.Zh), Is.EqualTo(0.12f));
            Assert.That(HomeLayout.TitleIndent(Lang.En), Is.EqualTo(0f));
        }

        [Test]
        public void TheGameOpensInTheStoredLanguageElseTheSystemsChinese()
        {
            Assert.That(LangChoice.Initial("en", "Chinese"), Is.EqualTo(Lang.En));
            Assert.That(LangChoice.Initial("zh", "English"), Is.EqualTo(Lang.Zh));
            Assert.That(LangChoice.Initial(null, "ChineseSimplified"), Is.EqualTo(Lang.Zh));
            Assert.That(LangChoice.Initial("", "English"), Is.EqualTo(Lang.En));
            Assert.That(LangChoice.ToStored(Lang.Zh), Is.EqualTo("zh"));
        }

        [Test]
        public void TheChineseStringsOfTheHomeScreenAreThere()
        {
            Strings zh = TestData.LoadStrings(Lang.Zh);
            foreach (string key in new[] { "game.title", "menu.home.lede", "menu.home.story.title", "menu.home.battle.title", "menu.home.versus.title", "menu.home.settings", "settings.language", "common.back" })
            {
                string text = zh.T(key);
                Assert.That(text, Is.Not.EqualTo(key), key);
                Assert.That(text.Any(c => c >= 0x4E00 && c <= 0x9FFF), Is.True, key + " has Chinese: " + text);
            }
        }
    }
}
