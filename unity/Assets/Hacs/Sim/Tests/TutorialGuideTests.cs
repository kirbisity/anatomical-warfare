using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Sim.Engine;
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

            public void Tick(double dt = 0.1, string extra = null, string view = null)
            {
                var w = new HrplWriter(64);
                w.F64(dt);
                w.F64(1);
                w.F64(_clock += dt);
                w.U8(0);
                w.Bytes(Encoding.UTF8.GetBytes("{" + (extra != null ? extra + "," : "") + (view ?? "\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}") + "}"));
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

        // ---- slice u-tut2: what the controls signal, what the yard stages, a death ------------------------------------------------------------

        private static void Skips(Run run, int n)
        {
            for (int i = 0; i < n; i++)
            {
                Link.RequestSkip();
                run.Tick(0.02);
            }
        }

        private static void SkipTo(Run run, string key)
        {
            for (int i = 0; i < TutorialSteps.All.Count && Link.Current.Key != key; i++) Skips(run, 1);
            Assert.That(Link.Current.Key, Is.EqualTo(key));
        }

        /// <summary>Ticks until the card has gone past the step of `key` (a done step shows its tick, then the next).</summary>
        private static bool Passes(Run run, string key, double seconds = 3)
        {
            for (double t = 0; t < seconds && Link.Current.Key == key; t += 0.1) run.Tick();
            return Link.Current.Key != key;
        }

        private static string Num(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        private static string View(double yaw) =>
            "\"view\":{\"eye\":[-5,0],\"at\":[" + Num(-5 + 4 * System.Math.Cos(yaw)) + "," + Num(4 * System.Math.Sin(yaw)) + "],\"half\":0.6}";

        private static string SwingAction(string move) => "\"actions\":[{\"kind\":\"swing\",\"fighter\":0,\"move\":\"" + move + "\",\"zone\":\"head\"}]";

        private static List<string> StrikeMoves(Run run)
        {
            var moves = new List<string>();
            foreach (var move in run.Host.World.Tables.Moves.All) if (move.Value.Kind == "strike") moves.Add(move.Key);
            return moves;
        }

        [Test]
        public void Look_CompletesWhenTheViewIsTurnedFarEnough()
        {
            var run = new Run("yard");
            run.Tick(0.1, null, View(0));
            for (int i = 1; i <= 5; i++) run.Tick(0.1, null, View(i * 0.2));
            Assert.That(Link.Current.Key, Is.EqualTo("look"), "1.0 rad turned: not yet");
            for (int i = 6; i <= 12; i++) run.Tick(0.1, null, View(i * 0.2));
            Assert.That(Passes(run, "look"), Is.True, "past 1.6 rad");
            Assert.That(run.Errors, Is.Empty);
        }

        [Test]
        public void Strike_CompletesOnThreeDifferentBlowsBegun()
        {
            var run = new Run("yard");
            SkipTo(run, "strike");
            List<string> moves = StrikeMoves(run);
            for (int i = 0; i < moves.Count && Link.Current.Key == "strike"; i++)
            {
                run.Tick(0.1, SwingAction(moves[i]));
                for (int k = 0; k < 15; k++) run.Tick(0.1);
            }
            Assert.That(Link.Current.Key, Is.Not.EqualTo("strike"));
            Assert.That(run.Errors, Is.Empty);
        }

        [Test]
        public void Combo_CompletesOnTheSameBlowAskedTwiceQuickly()
        {
            var run = new Run("yard");
            SkipTo(run, "combo");
            string move = StrikeMoves(run)[0];
            run.Tick(0.1, SwingAction(move));
            Assert.That(Link.Current.Key, Is.EqualTo("combo"));
            run.Tick(0.1, SwingAction(move));
            Assert.That(Passes(run, "combo"), Is.True);
        }

        [Test]
        public void Combo_NotOnTheSameBlowAskedLate()
        {
            var run = new Run("yard");
            SkipTo(run, "combo");
            string move = StrikeMoves(run)[0];
            run.Tick(0.1, SwingAction(move));
            for (int i = 0; i < 12; i++) run.Tick(0.1);
            run.Tick(0.1, SwingAction(move));
            Assert.That(Passes(run, "combo", 1), Is.False);
        }

        [Test]
        public void Shove_CompletesOnAPressHeld()
        {
            var run = new Run("yard");
            SkipTo(run, "shove");
            run.Tick(0.1, "\"orders\":{\"holds\":[[0,1,0]]}");
            Assert.That(Passes(run, "shove"), Is.True);
            Assert.That(run.Errors, Is.Empty);
        }

        [Test]
        public void TheYardStagesTheBowTheArmourAndTheKnightAsTheirStepsBegin()
        {
            var run = new Run("yard");
            World world = run.Host.World;
            SkipTo(run, "bow");
            bool laid = false;
            for (int i = 0; i < world.Debris.Count; i++) if (world.Debris[i].Weapon == "yumi" && world.Debris[i].Offered == true) laid = true;
            Assert.That(laid, Is.True, "the bow laid on the sand");
            SkipTo(run, "armour");
            Assert.That(world.KitStands, Is.Not.Null);
            Assert.That(world.KitStands.Count, Is.EqualTo(1), "the harness on its frame");
            Assert.That(YardStage.IsArmoured(world.Fighters[0]), Is.False);
            SkipTo(run, "deflect");
            Assert.That(YardStage.IsArmoured(run.Host.World.Fighters[0]), Is.True, "the trainee put into the harness");
            Assert.That(run.Host.World.Fighters[1].Body.Inputs.Style, Is.EqualTo("longsword"), "the knight swapped in");
            Assert.That(run.Errors, Is.Empty);
        }

        [TestCase("guard")]
        [TestCase("evade")]
        public void EdricSwingsAtTheGuardAndEvadeSteps(string step)
        {
            var run = new Run("yard");
            SkipTo(run, step);
            World world = run.Host.World;
            bool swung = false;
            for (int i = 0; i < 80 && !swung; i++)
            {
                run.Tick(0.1);
                swung = world.Fighters[1].Punch != null;
            }
            Assert.That(swung, Is.True, "the partner swings (and steps in) at the " + step + " step");
            Assert.That(run.Errors, Is.Empty);
        }

        [Test]
        public void EdricStandsStillBeforeTheGuardStep()
        {
            var run = new Run("yard");
            World world = run.Host.World;
            for (int i = 0; i < 40; i++)
            {
                run.Tick(0.1);
                Assert.That(world.Fighters[1].Punch, Is.Null);
            }
        }

        [TestCase("guard", "guard")]
        [TestCase("deflect", "deflect")]
        [TestCase("bigDeflect", "deflect")]
        public void TheTraineesDeathInTheYardBeginsItAgain(string at, string resumes)
        {
            var run = new Run("yard");
            SkipTo(run, at);
            World before = run.Host.World;
            before.Fighters[0].State = "out";
            run.Tick(0.1);
            Assert.That(run.Errors, Is.Empty);
            Assert.That(run.Host.World, Is.Not.SameAs(before), "the yard made anew");
            Assert.That(Link.Current.Key, Is.EqualTo(resumes));
            Assert.That(run.Host.World.Fighters[0].State, Is.EqualTo("up"));
        }

        [Test]
        public void TheKnightsDeathOtherThanByTheExecutionBeginsTheYardAgainAtTheKnight()
        {
            var run = new Run("yard");
            SkipTo(run, "deflect");
            World before = run.Host.World;
            before.Fighters[1].State = "out";
            for (int i = 0; i < 6; i++) run.Tick(0.1);
            Assert.That(run.Host.World, Is.Not.SameAs(before));
            Assert.That(Link.Current.Key, Is.EqualTo("deflect"));
        }

        [Test]
        public void TheBattleBeginsAgainWhenTheGeneralIsOut()
        {
            var run = new Run("battle");
            World before = run.Host.World;
            int general = before.Commanders != null && before.Commanders["red"] != null ? (int)before.Commanders["red"].Value : -1;
            Assert.That(general, Is.GreaterThanOrEqualTo(0));
            before.Fighters[general].State = "out";
            run.Tick(0.1);
            Assert.That(run.Errors, Is.Empty);
            Assert.That(run.Host.World, Is.Not.SameAs(before));
            Assert.That(Link.Current.Part, Is.EqualTo("battle"));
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
