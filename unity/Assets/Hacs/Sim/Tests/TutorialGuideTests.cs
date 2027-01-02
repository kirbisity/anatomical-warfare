using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice S10: what the player sees of the tutorial. A tutorial bout's host publishes its card (Link.Current: the step's words, its place
    /// among the steps, its finish) each tick; the card's Skip passes a step, and the steps run out to a finish. The words are the C# tutorial's own
    /// (TutorialSteps, BattleSteps), in English and Chinese.
    /// </summary>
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

            private readonly string _part;

            /// <summary>The player's Restart: the same entry started again.</summary>
            public void Restart()
            {
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"tutorial\",\"key\":\"" + _part + "\"},\"seed\":1,\"playAs\":0}");
                Host.Receive(LivePackets.Start, start, start.Length);
            }

            public Run(string part)
            {
                _part = part;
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
        public void TheTwoLessons_AreTheYardCutInTwo_AndTheSecondStagesItsOwn()
        {
            var basics = TutorialSteps.Of(TutorialGuide.Basics).Select(s => s.Key).ToArray();
            var arms = TutorialSteps.Of(TutorialGuide.Arms).Select(s => s.Key).ToArray();
            Assert.That(basics, Is.EqualTo(new[] { "look", "move", "lock", "strike", "combo", "shove", "guard", "evade" }));
            Assert.That(basics.Concat(arms), Is.EqualTo(TutorialSteps.All.Select(s => s.Key)));
            var run = new Run(TutorialGuide.Arms);
            Assert.That(Link.Current.Part, Is.EqualTo("arms"));
            Assert.That(Link.Current.Count, Is.EqualTo(arms.Length));
            Assert.That(Link.Current.Key, Is.EqualTo("pickUp"));
            for (int i = 0; i < 5; i++) run.Tick();
            Assert.That(run.Host.World.Fighters.Find(f => f.Corner == "red").Weapon?.Held, Is.Not.True, "his sword is knocked from his hands");
            SkipTo(run, "bow");
            run.Tick();
            Assert.That(run.Host.World.Debris.Exists(d => d.Offered == true), Is.True, "the bow is laid out");
            SkipTo(run, "deflect");
            run.Tick();
            Assert.That(run.Errors, Is.Empty);
            Assert.That(YardStage.IsArmoured(run.Host.World.Fighters.Find(f => f.Corner == "red")), Is.True, "he meets the knight in armour");
        }

        [Test]
        public void TheSecondLesson_WaitsForTheSwordAndForTheLockLetGo()
        {
            var run = new Run(TutorialGuide.Arms);
            // (a tick with no time in it: the sword is still in his hand, and that does not pass for picking it up)
            run.Tick(0);
            Assert.That(Link.Current.Key + " " + Link.Current.Done, Is.EqualTo("pickUp False"));
            for (int i = 0; i < 20; i++) run.Tick();
            Assert.That(Link.Current.Key + " " + Link.Current.Done, Is.EqualTo("pickUp False"), "disarmed, he has it to do");
            Skips(run, 1);
            Assert.That(Link.Current.Key, Is.EqualTo("unlock"));
            for (int i = 0; i < 20; i++) run.Tick();
            Assert.That(Link.Current.Key + " " + Link.Current.Done, Is.EqualTo("unlock False"), "locked on still: a tick, or a turn of the view, does not let go");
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
        [TestCase("basics")]
        [TestCase("arms")]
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
        public void Combo_CompletesOnTheNextBlowAskedQuicklyAtTheSamePlace()
        {
            // (the pad's second press on the same place picks the next move: FightUi.Target's again)
            var run = new Run("yard");
            SkipTo(run, "combo");
            List<string> moves = StrikeMoves(run);
            run.Tick(0.1, SwingAction(moves[0]));
            run.Tick(0.1, SwingAction(moves[1]));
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
        public void Sidearm_TheBowSlungAndTakenUpAgain()
        {
            // (physics.js swapSidearm: both arms threw NotPorted until 12-20, and the yard's sidearm step ended the run)
            var run = new Run("yard");
            SkipTo(run, "sidearm");
            Fighter me = run.Host.World.Fighters[0];
            // (the steps skipped, he never took up the yard's bow: the bow put in his hands as the yard lays it, a yumi)
            if (me.Weapon?.Spec?.Ranged != true) Assert.That(Hacs.Sim.Physics.Hands.DrawForFinisher(run.Host.World, me, "yumi"), Is.Not.Null);
            Assert.That(me.Weapon?.Spec?.Ranged, Is.True, "the trainee holds the bow at the sidearm step");
            string bow = me.Weapon.Kind;
            Assert.That(Hacs.Sim.Physics.Hands.SwapSidearm(run.Host.World, me), Is.True);
            Assert.That(me.Stowed.IsNullish, Is.False);
            Assert.That(me.Weapon.Spec.Ranged, Is.Not.True);
            Assert.That(Passes(run, "sidearm"), Is.True);
            Assert.That(Hacs.Sim.Physics.Hands.SwapSidearm(run.Host.World, me), Is.True);
            Assert.That(me.Stowed.IsNullish, Is.True);
            Assert.That(me.Weapon.Kind, Is.EqualTo(bow));
            Assert.That(run.Errors, Is.Empty);
        }

        /// <summary>
        /// The sword knocked from his hands is taken up at one press, whenever he presses once it lies still: locked on Edric, he walked off to his fists' range, and it lay too far behind him to be
        /// offered.
        /// </summary>
        [Test]
        public void TheSword_IsTakenUpAtOnePress_WheneverHePresses()
        {
            var missed = new List<string>();
            for (int wait = 28; wait <= 200; wait += 12)
            {
                var run = new Run(TutorialGuide.Arms);
                for (int i = 0; i < wait; i++) run.Tick(0.05);
                run.Tick(0.05, "\"orders\":{\"actions\":[\"pickUp\"]}");
                int ticks = 0;
                while (ticks < 80 && Link.Current.Key == "pickUp" && !Link.Current.Done) { run.Tick(0.05); ticks++; }
                Fighter me = run.Host.World.Fighters[0];
                TestContext.WriteLine("pressed after " + (wait * 0.05).ToString("0.0") + " s: " + (ticks < 80 ? "his after " + (ticks * 0.05).ToString("0.0") + " s" : "never"));
                if (ticks >= 80 || me.Weapon?.Held != true) missed.Add((wait * 0.05).ToString("0.0"));
                Assert.That(run.Errors, Is.Empty);
            }
            Assert.That(missed, Is.Empty, "pressed after so many s, the sword was not taken up");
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

        /// <summary>This port's: Edric's lessons bruise. A pupil who only stands there and is struck, a minute long, is never crippled, and at no time without his sword for long.</summary>
        [TestCase("guard")]
        [TestCase("evade")]
        [TestCase("brawl")]
        public void EdricsLessonsBruise_APupilWhoDoesNothingIsNotCrippled(string step)
        {
            var run = new Run("yard");
            SkipTo(run, step);
            World world = run.Host.World;
            double worst = 0, unarmed = 0, longest = 0;
            int blows = 0;
            Punch last = null;
            for (int i = 0; i < 600 && Link.Current.Key == step; i++)
            {
                run.Tick(0.1);
                Assert.That(run.Host.World, Is.SameAs(world), "set up again after " + i / 10.0 + " s, hurt " + worst);
                Fighter pupil = world.Fighters[0];
                worst = Math.Max(worst, Wounding.BodyHarm(world.Tables, pupil));
                longest = Math.Max(longest, unarmed = pupil.Weapon?.Held == true ? 0 : unarmed + 0.1);
                if (world.Fighters[1].Punch is Punch p && !ReferenceEquals(p, last)) { blows++; last = p; }
            }
            TestContext.WriteLine(step + ": " + blows + " blows, hurt at worst " + worst.ToString("F3") + ", unarmed at longest " + longest.ToString("F1") + " s");
            Assert.That(blows, Is.GreaterThan(10));
            Assert.That(worst, Is.LessThan(0.3));
            Assert.That(run.Errors, Is.Empty);
        }

        /// <summary>This port's: a pupil crippled, lying there or without his sword is set up again at his step, whole and armed, and the card says so.</summary>
        [TestCase("evade", "hurt", "evade")]
        [TestCase("evade", "unarmed", "evade")]
        [TestCase("shoot", "unarmed", "shoot")]
        [TestCase("jumpRun", "hurt", "jumpRun")]
        [TestCase("bigDeflect", "hurt", "deflect")]
        public void APupilWhoCannotGoOnIsSetUpAgain(string step, string how, string resumes)
        {
            var run = new Run("yard");
            SkipTo(run, step);
            run.Tick(0.1);
            World before = run.Host.World;
            Fighter pupil = before.Fighters[0];
            if (how == "hurt") pupil.Concussion = 0.9 * Wounding.ConcussionCapacity(before.Tables, pupil);
            else
            {
                pupil.SidearmDrawn = true;   // (no short sword drawn in its place: with that in hand he is armed, and goes on)
                Arms.DropWeapon(before, pupil, "disarmed", new[] { 0, 0.3, 0.6 });
            }
            for (int i = 0; i < 80 && ReferenceEquals(run.Host.World, before); i++) run.Tick(0.1);
            Assert.That(run.Errors, Is.Empty);
            Assert.That(run.Host.World, Is.Not.SameAs(before));
            Assert.That(Link.Current.Key + " " + Link.Current.Fell, Is.EqualTo(resumes + " True"));
            run.Tick(0.1);
            pupil = run.Host.World.Fighters[0];
            Assert.That(Wounding.BodyHarm(run.Host.World.Tables, pupil), Is.LessThan(0.05));
            Assert.That(pupil.Weapon?.Held, Is.True);
        }

        /// <summary>This port's: the sword knocked from his hand on purpose (the special button's step) is his to take up, however long he takes.</summary>
        [Test]
        public void ThePickUpStepIsNotCutShort()
        {
            var run = new Run("yard");
            SkipTo(run, "pickUp");
            World world = run.Host.World;
            for (int i = 0; i < 120; i++) run.Tick(0.1);
            Assert.That(run.Host.World, Is.SameAs(world));
            Assert.That(Link.Current.Key, Is.EqualTo("pickUp"));
        }

        /// <summary>This port's: a restart asked for in the yard begins at the step he is on, and the card says after a fall, only then and only for that step, that a man went down.</summary>
        [Test]
        public void ARestartInTheYard_StaysAtItsStep_AndAFallIsSaid()
        {
            var run = new Run(TutorialGuide.Basics);
            SkipTo(run, "guard");
            run.Restart();
            Assert.That(Link.Current.Key + " " + Link.Current.Fell, Is.EqualTo("guard False"));
            run.Host.World.Fighters[0].State = "out";
            run.Tick(0.1);
            Assert.That(Link.Current.Key + " " + Link.Current.Fell, Is.EqualTo("guard True"));
            Skips(run, 1);
            Assert.That(Link.Current.Key + " " + Link.Current.Fell, Is.EqualTo("evade False"));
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

        // ---- slice u-btut: the battle's staging, each step driven by its input, a restart ---------------------------------------------------

        private static int GeneralOf(Run run) => (int)run.Host.World.Commanders["red"].Value;

        private static string Order(Run run, string kind, string dir = "[1,0]") =>
            "\"actions\":[{\"kind\":\"order\",\"fighter\":" + GeneralOf(run) + ",\"order\":\"" + kind + "\",\"dir\":" + dir + ",\"group\":\"all\"}]";

        private static string FireAction(Run run, bool hold) =>
            "\"actions\":[{\"kind\":\"fire\",\"fighter\":" + GeneralOf(run) + ",\"hold\":" + (hold ? "true" : "false") + "}]";

        private static void TickFor(Run run, double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1) run.Tick(0.1);
        }

        /// <summary>Ticks until the card is on a step other than `key` (done, its tick shown, the next called up), up to `seconds`.</summary>
        private static bool Moves(Run run, string key, double seconds)
        {
            for (double t = 0; t < seconds && Link.Current.Key == key; t += 0.1) run.Tick(0.1);
            return Link.Current.Key != key;
        }

        private static void SkipToBattle(Run run, string key)
        {
            for (int i = 0; i < BattleSteps.All.Count && Link.Current.Key != key; i++) Skips(run, 1);
            Assert.That(Link.Current.Key, Is.EqualTo(key));
        }

        private static double Nearest(World world, int general)
        {
            double least = double.PositiveInfinity;
            foreach (var foe in world.Fighters)
            {
                if (foe.Corner != "blue" || !BattleTutorialFns.StandingUp(foe)) continue;
                foreach (var own in world.Fighters)
                    if (own.Corner == "red" && own.Id != general && own.Mount == null && own.GuardOf == null && own.State != "out")
                    {
                        double[] a = BattleTutorialFns.Spot(foe), b = BattleTutorialFns.Spot(own);
                        double d = System.Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));
                        if (d < least) least = d;
                    }
            }
            return least;
        }

        [Test]
        public void TheBattleBeginsHoldingFire_HisMenHolding_TheSpearmenHoldingTheirLine()
        {
            var run = new Run("battle");
            World world = run.Host.World;
            Assert.That(CommandFns.HoldingFire(world, "red"), Is.True);
            Assert.That(BattleTutorialFns.NewestOrder(world, "red")?.Kind, Is.EqualTo("hold"));
            Assert.That(world.Commands["blue"].Kind, Is.EqualTo("line"));
            TickFor(run, 1);
            Assert.That(Link.Current.Key, Is.EqualTo("line"), "nothing done by itself");
        }

        [Test]
        public void TheLineAndTheShapeStepsComplete_WhenTheirOrdersAreGivenAndTheMenAreInPlace()
        {
            var run = new Run("battle");
            run.Tick(0.1, Order(run, "line"));
            Assert.That(Moves(run, "line", 40), Is.True, "the line formed");
            Assert.That(Link.Current.Key, Is.EqualTo("toggle"));
            run.Tick(0.1, Order(run, "wedge"));
            TickFor(run, 0.5);
            Assert.That(Link.Current.Key, Is.EqualTo("toggle"), "another shape alone is not enough");
            run.Tick(0.1, Order(run, "line"));
            Assert.That(Moves(run, "toggle", 40), Is.True, "and back into the line");
            Assert.That(Link.Current.Key, Is.EqualTo("march"));
            Assert.That(run.Errors, Is.Empty);
        }

        [Test]
        public void TheMarchCompletes_OnAdvanceThenFallBackThenHold()
        {
            var run = new Run("battle");
            SkipToBattle(run, "march");
            Assert.That(BattleTutorialFns.NewestOrder(run.Host.World, "red").Kind, Is.EqualTo("line"), "his line is drawn up for the step");
            run.Tick(0.1, Order(run, "advance"));
            TickFor(run, 4);
            Assert.That(Link.Current.Key, Is.EqualTo("march"));
            run.Tick(0.1, Order(run, "fallback"));
            TickFor(run, 0.5);
            run.Tick(0.1, Order(run, "hold"));
            Assert.That(Moves(run, "march", 3), Is.True);
            Assert.That(Link.Current.Key, Is.EqualTo("fire"));
        }

        [Test]
        public void TheFireStep_SendsTheSpearmenOn_AndCompletesWhenFireIsOpenedAtTheRange()
        {
            var run = new Run("battle");
            SkipToBattle(run, "fire");
            World world = run.Host.World;
            int general = GeneralOf(run);
            Assert.That(CommandFns.HoldingFire(world, "red"), Is.True);
            Assert.That(world.Commands["blue"].Kind, Is.EqualTo("advance"), "the spearmen come on");
            double range = new BattleWatch(HostData.Value.Ai, world, general).Range;
            Assert.That(range, Is.GreaterThan(0));
            double start = Nearest(world, general);
            bool opened = false;
            for (int i = 0; i < 1200 && !opened && Link.Current.Key == "fire"; i++)
            {
                if (Nearest(world, general) <= range * 0.9) { run.Tick(0.05, FireAction(run, false)); opened = true; }
                else run.Tick(0.05);
            }
            Assert.That(opened, Is.True, "they came within the range from " + start + " (range " + range + ")");
            Assert.That(Link.Current.Mistake, Is.Null);
            Assert.That(Moves(run, "fire", 3), Is.True);
            Assert.That(Link.Current.Key, Is.EqualTo("charge"));
        }

        [Test]
        public void FireOpenedTooSoon_IsTheEarlyFireMistake()
        {
            var run = new Run("battle");
            SkipToBattle(run, "fire");
            run.Tick(0.05, FireAction(run, false));
            Assert.That(Link.Current.Mistake, Is.EqualTo("earlyFire"));
        }

        private static void AssertGuide(TutorialView v, string guide)
        {
            Assert.That(v.Guide, Is.EqualTo(guide));
            Assert.That(v.GuideRange, Is.GreaterThan(0));
            foreach (double[] a in new[] { v.GuideShotCentre, v.GuideEnemyCentre, v.GuideEnemyFacing })
            {
                Assert.That(a, Is.Not.Null);
                Assert.That(a.Length, Is.EqualTo(2));
                Assert.That(double.IsFinite(a[0]) && double.IsFinite(a[1]), Is.True);
            }
            Assert.That(v.GuideEnemyFacing[0] * v.GuideEnemyFacing[0] + v.GuideEnemyFacing[1] * v.GuideEnemyFacing[1], Is.EqualTo(1).Within(1e-6));
        }

        [Test]
        public void AMistakeHeld_PublishesItsGuideData_AndClearsItAfter()
        {
            var run = new Run("battle");
            SkipToBattle(run, "fire");
            Assert.That(Link.Current.Guide, Is.Null);
            run.Tick(0.05, FireAction(run, false));
            Assert.That(Link.Current.Mistake, Is.EqualTo("earlyFire"));
            AssertGuide(Link.Current, "range");
            Assert.That(Link.Current.GuideRange, Is.EqualTo(new BattleWatch(HostData.Value.Ai, run.Host.World, GeneralOf(run)).Range));
            Link.RequestDismiss();
            run.Tick(0.05);
            Assert.That(Link.Current.Mistake, Is.Null);
            Assert.That(Link.Current.Guide, Is.Null);
            Assert.That(Link.Current.GuideRange, Is.EqualTo(0));
            Assert.That(Link.Current.GuideShotCentre, Is.Null);
            Assert.That(Link.Current.GuideEnemyCentre, Is.Null);
            Assert.That(Link.Current.GuideEnemyFacing, Is.Null);
        }

        [Test]
        public void TryAgainAfterAnEarlyVolley_PutsTheMistakeAway_AndHoldsTheFireAgain_WithoutRestartingTheBout()
        {
            var run = new Run("battle");
            SkipToBattle(run, "fire");
            run.Tick(0.05, FireAction(run, false));
            Assert.That(Link.Current.Mistake, Is.EqualTo("earlyFire"));
            Assert.That(CommandFns.HoldingFire(run.Host.World, "red"), Is.False, "the volley was opened");
            Link.RequestRetry();
            run.Tick(0.05);
            Assert.That(Link.Current.Mistake, Is.Null);
            Assert.That(CommandFns.HoldingFire(run.Host.World, "red"), Is.True, "the fire is held again");
            Assert.That(Link.Current.Key, Is.EqualTo("fire"), "the same step");
            Assert.That(Link.TakeRetries(), Is.EqualTo(0), "the press was taken");
        }

        [Test]
        public void AnEarlyCharge_PublishesTheFlankGuide_AndClearsItAfter()
        {
            var run = new Run("battle");
            SkipToBattle(run, "charge");
            World world = run.Host.World;
            int general = GeneralOf(run);
            int victim = world.Fighters.FindIndex(f => f.Corner == "blue");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "landed", Attacker = general, Defender = victim, Effects = new List<string>() });
            run.Tick(0.05);
            Assert.That(Link.Current.Mistake, Is.EqualTo("earlyCharge"));
            AssertGuide(Link.Current, "flank");
            Link.RequestDismiss();
            run.Tick(0.05);
            Assert.That(Link.Current.Mistake, Is.Null);
            Assert.That(Link.Current.Guide, Is.Null);
            Assert.That(Link.Current.GuideEnemyCentre, Is.Null);
        }

        [Test]
        public void TheChargeStep_LetsTheGunsGo_AndCompletesWhenTheSpearmenAreBeaten()
        {
            var run = new Run("battle");
            SkipToBattle(run, "charge");
            World world = run.Host.World;
            Assert.That(CommandFns.HoldingFire(world, "red"), Is.False, "skipping the fire step lets the guns go");
            TickFor(run, 0.5);
            Assert.That(Link.Current.Key, Is.EqualTo("charge"));
            foreach (var f in world.Fighters) if (f.Corner == "blue") f.State = "out";
            Assert.That(Moves(run, "charge", 3), Is.True);
            Assert.That(Link.Current.Finished, Is.True);
        }

        [Test]
        public void ARestart_BeginsAgainAtTheStepItWasOn_StepsKept_ItsStagingDoneAnew()
        {
            var run = new Run("battle");
            SkipToBattle(run, "march");
            run.Tick(0.1, Order(run, "advance"));
            TickFor(run, 2);
            World before = run.Host.World;
            run.Restart();
            Assert.That(run.Host.World, Is.Not.SameAs(before));
            Assert.That(Link.Current.Key, Is.EqualTo("march"));
            Assert.That(Link.Current.Index, Is.EqualTo(2));
            Assert.That(BattleTutorialFns.NewestOrder(run.Host.World, "red").Kind, Is.EqualTo("line"));
            Assert.That(run.Errors, Is.Empty);
            // (the fire step: begun again, the spearmen are sent on again)
            SkipToBattle(run, "fire");
            run.Restart();
            Assert.That(Link.Current.Key, Is.EqualTo("fire"));
            Assert.That(run.Host.World.Commands["blue"].Kind, Is.EqualTo("advance"));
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
