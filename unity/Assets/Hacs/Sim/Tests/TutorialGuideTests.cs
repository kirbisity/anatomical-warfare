using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice S10: what the player sees of the tutorial. A tutorial bout's host publishes its card (Link.Current: the step's words, its place
    /// among the steps, its finish) each tick; the card's Skip passes a step, and the steps run out to a finish. The words are the C# tutorial's own
    /// (TutorialSteps, BattleSteps), in English and Chinese.
    /// </summary>
    [NonParallelizable]
    public class TutorialGuideTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private sealed class Run
        {
            public readonly LiveHost Host;
            public readonly List<string> Errors = new List<string>();
            private double _clock;

            public Run(string part)
            {
                Host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
                {
                    if (kind == LivePackets.Error) Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
                });
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"tutorial\",\"key\":\"" + part + "\"},\"seed\":1,\"playAs\":0}");
                Host.Receive(LivePackets.Start, start, start.Length);
            }

            public void Tick(double dt = 0.1)
            {
                var w = new HrplWriter(64);
                w.F64(dt);
                w.F64(1);
                w.F64(_clock += dt);
                w.U8(0);
                w.Bytes(Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}"));
                byte[] payload = w.Done();
                Host.Receive(LivePackets.Tick, payload, payload.Length);
            }
        }

        private static TutorialLink Link => HostData.Value.Tutorial;

        [TearDown]
        public void Clear() => Link.Publish(null);

        [Test]
        public void NoTutorialBout_NoCard()
        {
            Link.Publish(null);
            Assert.That(Link.Current, Is.Null);
        }

        [TestCase("yard")]
        [TestCase("battle")]
        public void ABoutOfEachPart_ShowsItsFirstStepAtOnce(string part)
        {
            var run = new Run(part);
            Assert.That(run.Errors, Is.Empty);
            TutorialView card = Link.Current;
            Assert.That(card, Is.Not.Null);
            Assert.That(card.Part, Is.EqualTo(part));
            Assert.That(card.Index, Is.EqualTo(0));
            Assert.That(card.Finished, Is.False);
            int count = part == "yard" ? TutorialSteps.All.Count : BattleSteps.All.Count;
            Assert.That(card.Count, Is.EqualTo(count));
            Assert.That(card.Key, Is.EqualTo(part == "yard" ? TutorialSteps.All[0].Key : BattleSteps.All[0].Key));
        }

        [Test]
        public void TheYardsCard_CarriesTheStepsWordsInBothLanguagesAndHands()
        {
            var run = new Run("yard");
            TutorialStep step = TutorialSteps.All[0];
            TutorialView card = Link.Current;
            Assert.That(card.TitleIn("en"), Is.EqualTo(step.Words("title", "en")));
            Assert.That(card.TitleIn("zh"), Is.EqualTo(step.Words("title", "zh")));
            Assert.That(card.BodyIn("en", true), Is.EqualTo(step.Words("touch", "en")));
            Assert.That(card.BodyIn("zh", false), Is.EqualTo(step.Words("mouse", "zh")));
            Assert.That(card.TitleIn("zh"), Is.Not.EqualTo(card.TitleIn("en")));
        }

        [Test]
        public void TicksWithNothingDone_LeaveTheStepWhereItIs()
        {
            var run = new Run("yard");
            int serial = Link.Current.Serial;
            for (int i = 0; i < 5; i++) run.Tick();
            Assert.That(run.Errors, Is.Empty);
            Assert.That(Link.Current.Index, Is.EqualTo(0));
            Assert.That(Link.Current.Serial, Is.EqualTo(serial), "an unchanged card keeps its serial");
        }

        [TestCase("yard")]
        [TestCase("battle")]
        public void Skip_PassesEachStepInTurn_ToTheFinish(string part)
        {
            var run = new Run(part);
            int count = Link.Current.Count;
            string last = null;
            for (int i = 0; i < count; i++)
            {
                TutorialView card = Link.Current;
                Assert.That(card.Index, Is.EqualTo(i), "step " + i);
                Assert.That(card.Key, Is.Not.EqualTo(last));
                last = card.Key;
                Link.RequestSkip();
                run.Tick();
            }
            Assert.That(run.Errors, Is.Empty);
            TutorialView done = Link.Current;
            Assert.That(done.Finished, Is.True);
            Assert.That(done.Index, Is.EqualTo(count));
            Assert.That(done.Key, Is.Null);
        }

        [Test]
        public void TheBoutEnding_TakesTheCardDown()
        {
            var run = new Run("yard");
            Assert.That(Link.Current, Is.Not.Null);
            run.Host.Receive(LivePackets.Stop, Array.Empty<byte>(), 0);
            Assert.That(Link.Current, Is.Null);
        }
    }
}
