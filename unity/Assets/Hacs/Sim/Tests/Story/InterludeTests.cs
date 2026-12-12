using Hacs.Game.Story;
using Hacs.Sim.Engine;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;
using CollectionAssert = NUnit.Framework.Legacy.CollectionAssert;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/interlude.test.js (slice B3-S3), its five cases. The four that play the night stage (levelmode/level.js createLevelWorld and startFlight: B3-L4a;
    /// STAGES and PYONGYANG_NIGHT: B3-T, B7; presets.js: B3-T) go through InterludePending and end as inconclusive naming the source line; the last, the
    /// interlude's due and passed on a life (life.js: B3-S1), runs.
    /// </summary>
    public class InterludeTests
    {
        private static JsValue S(JsValue v, params string[] path) => StoryLifeTests.S(v, path);

        private static JsValue Night(StoryMachine m)
        {
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Interludes)) if (S(each, "id").Text == "lastNight") return each;
            return JsValue.Undefined;
        }

        [Test]
        public void WhoIsPlayedAndWhoRunsOutAreTheInterludesData() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue def = Night(m);
            var interludes = new StoryInterludes(StoryMachine.T, new InterludePending());
            // (createLevelWorld(PYONGYANG_NIGHT, ...) is B3-L4a's, the stage B7's: the decoy of a world waits on them.)
            Assert.IsNull(interludes.Decoy(null, def, "father"));
        });

        [Test]
        public void TheDecoysFlightIsTheWorldsStep() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            var interludes = new StoryInterludes(StoryMachine.T, new InterludePending());
            Assert.IsNull(interludes.Flight(null, Night(m), "father"));
        });

        [Test]
        public void TheDarkLiftsAShortWayIntoTheFlight() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            var interludes = new StoryInterludes(StoryMachine.T, new InterludePending());
            Assert.IsNull(interludes.Flight(null, Night(m), "daughter"));
        });

        [Test]
        public void TheFirstScreamIsInTheStreet() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            var interludes = new StoryInterludes(StoryMachine.T, new InterludePending());
            Assert.IsNull(interludes.Flight(null, Night(m), "father"));
        });

        [Test]
        public void AnInterludeIsDueOnceALifeBeforeItsChapter()
        {
            var m = new StoryMachine();
            JsValue life = m.Life.NewLife(JsValue.Null);
            JsValue night = Night(m);
            JsValue before = S(night, "before");
            Assert.AreSame(night.Object, StoryLife.InterludeDue(life, before, m.Chapters.Interludes).Object);
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(life, JsValue.Of(before.Number - 1), m.Chapters.Interludes).Kind);
            // (Left on its stage, from the menu: passed for this life, so the chapter is next.)
            StoryLife.InterludePassed(life, S(night, "id"));
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(life, before, m.Chapters.Interludes).Kind);
            // A retry of the chapter is the life as it entered it: still passed.
            m.Life.EnterChapter(life, StoryJs.Obj(("n", before), ("year", JsValue.Of(1593))));
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(m.Life.Retry(life), before, m.Chapters.Interludes).Kind);
            // A new life plays it again.
            Assert.AreSame(night.Object, StoryLife.InterludeDue(m.Life.NewLife(life), before, m.Chapters.Interludes).Object);
        }
    }
}
