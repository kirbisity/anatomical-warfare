using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Tutorial;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane E-MODES (D54: the port's own tests are the proof): test/tutorial.test.js at 515af919, its 14 cases with their asserts. The yard
    /// tutorial rebuilt (spec goal 17): the run's order, each new step's done rule fed as the yard feeds it, words in both languages, and the start
    /// again from the knight (Game/Tutorial/YardTutorial.cs).
    /// </summary>
    public class TutorialPortedTests
    {
        private static readonly string[] Keys = TutorialSteps.All.Select(step => step.Key).ToArray();
        private const double Tick = 1.0 / 60;

        private static TutorialRun At(string key)
        {
            var run = new TutorialRun();
            run.RestartAt(key);
            return run;
        }

        [Test]
        public void TheRunOrder_TheBasicsEvadeJumpAndRunTheBowTheBrawlTheArmourTheKnightLast()
        {
            Assert.That(Keys, Is.EqualTo(new[] { "look", "move", "lock", "strike", "combo", "shove", "guard", "evade", "pickUp", "unlock", "jumpRun", "bow", "shoot", "sidearm", "brawl", "armour", "deflect", "bigDeflect", "execute" }));
            Assert.That(Keys, Has.No.Member("crawl"), "the crawl is gone");
            Assert.That(TutorialSpec.RestartFrom, Is.EqualTo("deflect"), "a death starts again at the knight");
        }

        [Test]
        public void EveryStepHasItsWordsForAFingerAndForAMouse_InEnglishAndInChinese()
        {
            foreach (TutorialStep step in TutorialSteps.All)
            {
                Assert.That(!string.IsNullOrEmpty(step.Title) && !string.IsNullOrEmpty(step.Touch) && !string.IsNullOrEmpty(step.Mouse), Is.True, step.Key + " in English");
                Assert.That(!string.IsNullOrEmpty(step.ZhTitle) && !string.IsNullOrEmpty(step.ZhTouch) && !string.IsNullOrEmpty(step.ZhMouse), Is.True, step.Key + " in Chinese");
            }
        }

        [Test]
        public void TheYardStagesWhatTheNewStepsNeedAsEachBegins()
        {
            var stage = TutorialSteps.All.Where(step => step.Stage != null).ToDictionary(step => step.Key, step => step.Stage);
            Assert.That(stage["evade"], Is.EqualTo("swing"), "Edric swings, to be evaded");
            Assert.That(stage["bow"], Is.EqualTo("bow"), "the bow laid out");
            Assert.That(stage["brawl"], Is.EqualTo("brawl"));
            Assert.That(stage["armour"], Is.EqualTo("armour"), "the harness on its stand");
            Assert.That(stage["deflect"], Is.EqualTo("knight"), "the knight comes on");
            Assert.That(stage.ContainsKey("bigDeflect"), Is.False, "the knight is not staged again");
        }

        [Test]
        public void Evade_AStepOutAndAForwardRollBoth()
        {
            TutorialRun run = At("evade");
            run.Observe(new YardSeen { Evaded = 1, Locked = true, Armed = true }, Tick);
            Assert.That(run.Done, Is.False, "a step out, no roll yet");
            run.Observe(new YardSeen { Rolled = 1, Locked = true, Armed = true }, Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void JumpAndRun_AFewMetresAtTheRunAndAJumpLanded()
        {
            TutorialRun run = At("jumpRun");
            run.Observe(new YardSeen { Landed = 1 }, Tick);
            Assert.That(run.Done, Is.False, "a jump, no run");
            run.Observe(new YardSeen { Ran = TutorialSpec.RunFor / 2 }, Tick);
            Assert.That(run.Done, Is.False);
            run.Observe(new YardSeen { Ran = TutorialSpec.RunFor / 2 }, Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void TheBow_TakenUp_Shot_OneInHimOrSixLoosed_TheSidearmDrawn()
        {
            TutorialRun bow = At("bow");
            bow.Observe(new YardSeen { Bow = false, Armed = true }, Tick);
            Assert.That(bow.Done, Is.False, "the sword is not the bow");
            bow.Observe(new YardSeen { Bow = true, Armed = true }, Tick);
            Assert.That(bow.Done, Is.True);
            Assert.That(bow.Next().Key, Is.EqualTo("shoot"));
            bow.Observe(new YardSeen { Bow = true, Loosed = 3 }, Tick);
            Assert.That(bow.Done, Is.False, "three loosed, none in him: not yet");
            bow.Observe(new YardSeen { Bow = true, Loosed = 2 }, Tick);
            Assert.That(bow.Done, Is.False, "five loosed, none in him");
            bow.Observe(new YardSeen { Bow = true, Loosed = 1 }, Tick);
            Assert.That(bow.Done, Is.True, "six loosed: on, no dead end");
            TutorialRun hit = At("shoot");
            hit.Observe(new YardSeen { Bow = true, Loosed = 1, ArrowHits = 1 }, Tick);
            Assert.That(hit.Done, Is.True, "one into him");
            Assert.That(hit.Next().Key, Is.EqualTo("sidearm"));
            hit.Observe(new YardSeen { Sidearm = false, Bow = true }, Tick);
            Assert.That(hit.Done, Is.False);
            hit.Observe(new YardSeen { Sidearm = true, Armed = true }, Tick);
            Assert.That(hit.Done, Is.True, "the bow slung, the sidearm out");
        }

        [Test]
        public void Brawl_TheWeaponLetFallThenTwoBlowsBareHanded_BlowsWithItInHandDoNotCount()
        {
            TutorialRun run = At("brawl");
            run.Observe(new YardSeen { Unarmed = false, Armed = true, Hits = 3 }, Tick);
            Assert.That(run.Done, Is.False, "cuts with the short sword");
            run.Observe(new YardSeen { Unarmed = true, Hits = 1 }, Tick);
            Assert.That(run.Done, Is.False);
            run.Observe(new YardSeen { Unarmed = true, Hits = 1 }, Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void Armour_DoneWhenTheHarnessIsOnHim()
        {
            TutorialRun run = At("armour");
            run.Observe(new YardSeen { Armoured = false, Unarmed = true }, Tick);
            Assert.That(run.Done, Is.False);
            run.Observe(new YardSeen { Armoured = true, Armed = true }, Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void TheKnight_OneDeflect_ThenTheBigDeflect_ThenHisDeathByTheExecutionEndsTheYard()
        {
            TutorialRun run = At("deflect");
            run.Observe(new YardSeen { Deflected = 0, Armoured = true }, Tick);
            Assert.That(run.Done, Is.False);
            run.Observe(new YardSeen { Deflected = 1, Armoured = true }, Tick);
            Assert.That(run.Done, Is.True, "the small deflect is one step: done after one");
            Assert.That(run.Next().Key, Is.EqualTo("bigDeflect"));
            run.Observe(new YardSeen { Deflected = 1, BigDeflected = 0 }, Tick);
            Assert.That(run.Done, Is.False, "a plain deflect is not the big one");
            run.Observe(new YardSeen { Deflected = 1, BigDeflected = 1 }, Tick);
            Assert.That(run.Done, Is.True);
            Assert.That(run.Next().Key, Is.EqualTo("execute"));
            run.Observe(new YardSeen { Executed = true, FoeOut = false }, Tick);
            Assert.That(run.Done, Is.False, "he lived through it: the step stays");
            run.Observe(new YardSeen { Executed = false, FoeOut = true }, Tick);
            Assert.That(run.Done, Is.False, "dead some other way is not the execution");
            run.Observe(new YardSeen { Executed = true, FoeOut = true }, Tick);
            Assert.That(run.Done, Is.True);
            Assert.That(run.Next(), Is.Null);
            Assert.That(run.Finished, Is.True, "the tutorial complete");
        }

        [Test]
        public void ADeathInTheKnightsStepsStartsTheRunAgainAtHisFirst_FromNothing()
        {
            TutorialRun run = At("execute");
            run.Observe(new YardSeen { Executed = true }, Tick);
            Assert.That(run.RestartAt(TutorialSpec.RestartFrom).Key, Is.EqualTo("deflect"));
            Assert.That(run.Index, Is.EqualTo(System.Array.IndexOf(Keys, "deflect")));
            Assert.That(run.Progress.Deflected, Is.EqualTo(0));
            Assert.That(run.Done, Is.False);
            Assert.That(run.RestartAt("nowhere"), Is.Null, "no such step: nothing");
        }

        [Test]
        public void ABigDeflectFirstThenTheExecution_TheFinaleIsDoneWhicheverKnightStepHeDiesIn()
        {
            foreach (string key in new[] { "deflect", "bigDeflect" })
            {
                TutorialRun run = At(key);
                run.Observe(new YardSeen { Deflected = 1, BigDeflected = 1, Executed = true, FoeOut = true }, Tick);
                Assert.That(run.Step.Key, Is.EqualTo("execute"), "from " + key + ", on to the last step");
                Assert.That(run.Done, Is.True, "and done at once");
                run.Next();
                Assert.That(run.Finished, Is.True, "the tutorial complete");
            }
            TutorialRun early = At("armour");
            early.Observe(new YardSeen { Executed = true, FoeOut = true, Armoured = false }, Tick);
            Assert.That(early.Step.Key, Is.EqualTo("armour"), "not before the knight's steps");
        }

        /// <summary>One frame's state for the watch (tutorial.test.js watchFor's `state(t)`).</summary>
        private sealed class Frame
        {
            public double[] Blows;
            public bool FoeOut, FoeUp, PlayerOut;
        }

        /// <summary>tutorial.test.js:150 watchFor: a knight watch fed frame by frame (60 a second) from `start` s for `seconds`; the verdicts seen.</summary>
        private static List<string> WatchFor(KnightWatch watch, double start, double seconds, System.Func<double, Frame> state)
        {
            var seen = new List<string>();
            for (double t = start; t < start + seconds; t += 1.0 / 60)
            {
                Frame f = state(t);
                string verdict = watch.See(t, f.Blows, f.FoeOut, f.FoeUp, f.PlayerOut);
                if (verdict != null) seen.Add(verdict);
            }
            return seen;
        }

        [Test]
        public void TheKnightWatch_DeadOfTheExecutionsBlow_CountedAStepBeforeOrAfterHisGoingOut_IsExecuted()
        {
            var after = new KnightWatch();
            Assert.That(WatchFor(after, 0, 0.5, t => new Frame { Blows = t == 0 ? new double[] { 0 } : new double[0], FoeOut = t > 0.05, FoeUp = t <= 0.05 }).Take(1), Is.EqualTo(new[] { "executed" }));
            // Out a frame before the blow is counted home: the yard waits out the grace, then it is the execution's.
            var before = new KnightWatch();
            var seen = new List<string> { before.See(1, foeOut: true), before.See(1 + 1.0 / 60, new[] { 1 + 1.0 / 60 }, foeOut: true) };
            Assert.That(seen, Is.EqualTo(new string[] { null, "executed" }));
            // Down from the blow and out a while later, never on his feet between: still the execution's.
            var slow = new KnightWatch();
            slow.See(2, new double[] { 2 }, foeUp: true);
            Assert.That(slow.See(2.1, foeUp: false), Is.Null);
            Assert.That(slow.See(4, foeOut: true), Is.EqualTo("executed"));
        }

        [Test]
        public void TheKnightWatch_AnExecutionHeLivesThrough_ThenKilledOtherwise_IsNotCredited_TheYardBeginsAgain()
        {
            var watch = new KnightWatch();
            watch.See(0, new double[] { 0 }, foeUp: true);
            // On his feet after the blow, past the grace: forgotten.
            Assert.That(WatchFor(watch, 0.02, 2, t => new Frame { FoeUp = true }), Is.Empty);
            // Cut down by an ordinary blow later: no execution's blow near it, and after the grace, the restart.
            List<string> verdicts = WatchFor(watch, 5, 1, t => new Frame { FoeOut = true });
            Assert.That(verdicts[0], Is.EqualTo("restart"));
            Assert.That(verdicts, Has.No.Member("executed"));
        }

        [Test]
        public void TheKnightWatch_ThePlayerDeadIsARestartAtOnce_NothingWhileBothStand()
        {
            var watch = new KnightWatch();
            Assert.That(watch.See(0, foeUp: true), Is.Null);
            Assert.That(watch.See(0.1, playerOut: true, foeUp: true), Is.EqualTo("restart"));
            var killed = new KnightWatch();
            Assert.That(killed.See(3, foeOut: true), Is.Null, "the grace waited out first");
            Assert.That(killed.See(3 + TutorialSpec.ExecutionGrace + 0.01, foeOut: true), Is.EqualTo("restart"));
        }
    }
}
