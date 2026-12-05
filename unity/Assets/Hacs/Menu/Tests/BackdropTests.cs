using System.Linq;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The backdrop's data (posters.json) and motion (menubackdrop.js, boxer.css .mb-slide), at the core's boundary.</summary>
    public class BackdropTests
    {
        private static readonly BackdropPace Pace = new BackdropPace(9f, 2.4f, 16f);

        private static Posters Load() => Posters.FromJson(TestData.Read("posters.json"));

        [Test]
        public void PaceIsTheSourcesNotTyped()
        {
            BackdropPace pace = Load().Pace;
            Assert.That(pace.Hold, Is.EqualTo(9f));
            Assert.That(pace.Fade, Is.EqualTo(2.4f));
            Assert.That(pace.Drift, Is.EqualTo(16f));
        }

        // MENU_POSTERS of src/menubackdrop.js L15-21, in its order (the export checks posters.json against it).
        [TestCase("home", "agincourt carrhae catalaunian cerignola legion mobei sekigahara sarhu pyongyang cajamarca rhodes zeelandia rebellion dunnottar")]
        [TestCase("battles", "agincourt carrhae catalaunian cerignola sekigahara cajamarca mobei rhodes zeelandia pyongyang sarhu legion")]
        [TestCase("duels", "legion carrhae mobei qiJiguang wokou rebellion pride subway port")]
        [TestCase("gate", "dunnottar zeelandia rhodes cajamarca")]
        [TestCase("story", "sarhu pyongyang wokou qiJiguang mobei")]
        public void EveryGroupIsTheSourcesAndEveryPosterHasItsFile(string group, string keys)
        {
            Posters posters = Load();
            Assert.That(posters.Group(group), Is.EqualTo(keys.Split(' ')));
            foreach (string key in posters.Group(group)) Assert.That(posters.File(key), Is.EqualTo(key + ".png"), key);
        }

        [Test]
        public void AGroupNotListedTakesHome()
        {
            Posters posters = Load();
            Assert.That(posters.Group("settings-screen"), Is.EqualTo(posters.Group("home")));
            Assert.That(posters.Group(null), Is.EqualTo(posters.Group("home")));
            Assert.That(posters.File("nope"), Is.Null);
        }

        [Test]
        public void EaseInOutIsTheCssCurve()
        {
            Assert.That(BackdropTimeline.EaseInOut(0f), Is.EqualTo(0f));
            Assert.That(BackdropTimeline.EaseInOut(1f), Is.EqualTo(1f));
            Assert.That(BackdropTimeline.EaseInOut(0.5f), Is.EqualTo(0.5f).Within(1e-4));
            // cubic-bezier(0.42, 0, 0.58, 1) at x = 0.25 is about 0.129 (slow start), and symmetric
            Assert.That(BackdropTimeline.EaseInOut(0.25f), Is.EqualTo(0.1291f).Within(2e-3));
            Assert.That(BackdropTimeline.EaseInOut(0.75f), Is.EqualTo(1f - BackdropTimeline.EaseInOut(0.25f)).Within(1e-4));
            Assert.That(BackdropTimeline.EaseInOut(-1f), Is.EqualTo(0f));
            Assert.That(BackdropTimeline.EaseInOut(2f), Is.EqualTo(1f));
        }

        [Test]
        public void AFrontPosterFadesInOverFadeThenHolds()
        {
            Assert.That(BackdropTimeline.Slide(1, 0f, -1f, Pace).Alpha, Is.EqualTo(0f));
            Assert.That(BackdropTimeline.Slide(1, 1.2f, -1f, Pace).Alpha, Is.EqualTo(0.5f).Within(1e-3));
            Assert.That(BackdropTimeline.Slide(1, 2.4f, -1f, Pace).Alpha, Is.EqualTo(1f));
            Assert.That(BackdropTimeline.Slide(1, 8.9f, -1f, Pace).Alpha, Is.EqualTo(1f));
        }

        [Test]
        public void ThePosterBehindFadesOutOverFadeFromTheMomentTheNextComesInFront()
        {
            // the first poster, replaced at 9 s: still full when it is replaced, half at 1.2 s after, gone at 2.4 s after
            Assert.That(BackdropTimeline.Slide(1, 9f, 0f, Pace).Alpha, Is.EqualTo(1f));
            Assert.That(BackdropTimeline.Slide(1, 10.2f, 1.2f, Pace).Alpha, Is.EqualTo(0.5f).Within(1e-3));
            Assert.That(BackdropTimeline.Slide(1, 11.4f, 2.4f, Pace).Alpha, Is.EqualTo(0f));
        }

        [Test]
        public void DriftRunsDriftSecondsLinearlyThenHolds()
        {
            SlideState start = BackdropTimeline.Slide(1, 0f, -1f, Pace);
            Assert.That(start.Scale, Is.EqualTo(1.08f).Within(1e-5));
            SlideState half = BackdropTimeline.Slide(1, 8f, -1f, Pace);
            Assert.That(half.Scale, Is.EqualTo(1.14f).Within(1e-5));
            SlideState end = BackdropTimeline.Slide(1, 16f, -1f, Pace);
            Assert.That(end.Scale, Is.EqualTo(1.2f).Within(1e-5));
            Assert.That(BackdropTimeline.Slide(1, 40f, -1f, Pace).Scale, Is.EqualTo(1.2f).Within(1e-5));
            // the poster behind keeps drifting while it fades out (the drift outlasts the hold)
            Assert.That(BackdropTimeline.Slide(1, 11f, 2f, Pace).Scale, Is.GreaterThan(BackdropTimeline.Slide(1, 9f, 0f, Pace).Scale));
        }

        [Test]
        public void TheWayDependsOnTheTurnAndCyclesThroughFour()
        {
            // turn 1 is ways[1] = [2, 1, -3, -1]; turn 4 is ways[0] = [-2, -1, 3, 1]; turn 5 is turn 1's again
            SlideState one = BackdropTimeline.Slide(1, 0f, -1f, Pace);
            Assert.That((one.X, one.Y), Is.EqualTo((2f, 1f)));
            SlideState oneEnd = BackdropTimeline.Slide(1, 16f, -1f, Pace);
            Assert.That((oneEnd.X, oneEnd.Y), Is.EqualTo((-3f, -1f)));
            SlideState four = BackdropTimeline.Slide(4, 0f, -1f, Pace);
            Assert.That((four.X, four.Y), Is.EqualTo((-2f, -1f)));
            Assert.That(BackdropTimeline.Slide(5, 0f, -1f, Pace).X, Is.EqualTo(one.X));
            Assert.That(Enumerable.Range(1, 4).Select(t => BackdropTimeline.Slide(t, 0f, -1f, Pace).X).Distinct().Count(), Is.EqualTo(4));
        }
    }
}
