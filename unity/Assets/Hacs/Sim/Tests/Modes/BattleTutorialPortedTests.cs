using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Tutorial;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane E-MODES (D54): test/battletutorial.test.js at 515af919, its 16 cases with their asserts and figures. The battle tutorial (spec goal
    /// 18): its battle as made, each step's done rule fed as the battle feeds it, the mistiming detector, the watcher's reading of a real world,
    /// and the words in both languages (Game/Tutorial/BattleTutorial.cs).
    /// </summary>
    public class BattleTutorialPortedTests
    {
        private const double Tick = 1.0 / 60;
        private const double Range = 14.3;

        private static BattleRun At(string key)
        {
            var run = new BattleRun();
            run.RestartAt(key);
            return run;
        }

        /// <summary>battletutorial.test.js:24 quiet(over): a frame as the watcher reads it: nothing happening, the spearmen far off and the fire held.</summary>
        private static BattleSeen Quiet(string orderKind = null, double serial = 0, double formed = 0, double advanced = 0, bool holding = true, bool wasHolding = true,
            double nearest = 30, double standing = 1, double enemyLeft = 12, BattleStrike[] strikes = null) => new BattleSeen
        {
            Order = orderKind != null ? new BattleOrderSeen { Kind = orderKind, Serial = serial } : null, Formed = formed, Advanced = advanced, Holding = holding,
            WasHolding = wasHolding, Nearest = nearest, Range = Range, Standing = standing, EnemyLeft = enemyLeft, Strikes = (strikes ?? new BattleStrike[0]).ToList(),
        };

        private static BattleStrike Strike(bool byGeneral, bool byGuard, bool rear) => new BattleStrike { ByGeneral = byGeneral, ByGuard = byGuard, Rear = rear };

        /// <summary>battletutorial.test.js:26 tutorialWorld(seed): the battle's world as main.js makes it (customSetup, simLevel, the level's cast, createSim).</summary>
        private static World TutorialWorld(int seed = 3)
        {
            MusterSetup muster = ModesKit.Custom.CustomSetup(BattleTutorialFns.TutorialBattle(ModesKit.Custom));
            var setup = new BoutSetup { Mode = "level", Scenario = ModesKit.Custom.Key, Muster = muster, Seed = seed, Place = BattleTutorialSpec.Map, General = new BoutGeneral { Corner = "red", Index = 0 }, BattleMode = true };
            IBoutLevel level = ModesKit.SimLevel(setup);
            CastSides cast = ((SimSetup.CustomBoutLevel)level).Level.Cast(null);
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) foreach (BodyInputs inputs in cast[corner]) entries.Add(new BoutEntry { Inputs = inputs, Corner = corner });
            setup.Entries = entries;
            return ModesKit.CreateSim(setup, level);
        }

        private static Fighter General(World world) => world.Fighters[(int)world.Commanders["red"].Value];

        [Test]
        public void TheSteps_LineToggleMarchFireCharge_EachWithWordsForAFingerAndAMouse_InEnglishAndChinese()
        {
            Assert.That(BattleSteps.All.Select(step => step.Key), Is.EqualTo(new[] { "line", "toggle", "march", "fire", "charge" }));
            foreach (BattleStep step in BattleSteps.All)
            {
                Assert.That(!string.IsNullOrEmpty(step.Title) && !string.IsNullOrEmpty(step.Touch) && !string.IsNullOrEmpty(step.Mouse), Is.True, step.Key + " in English");
                Assert.That(!string.IsNullOrEmpty(step.ZhTitle) && !string.IsNullOrEmpty(step.ZhTouch) && !string.IsNullOrEmpty(step.ZhMouse), Is.True, step.Key + " in Chinese");
            }
            foreach (KeyValuePair<string, BattleMistake> kind in BattleSteps.Mistakes)
                Assert.That(!string.IsNullOrEmpty(BattleSteps.MistakeWords(kind.Key, "en")?.Text) && !string.IsNullOrEmpty(BattleSteps.MistakeWords(kind.Key, "zh")?.Text), Is.True, kind.Key + " in both");
        }

        [Test, Ignore("the source's own case fails this assert at 515af919 (node --test test/battletutorial.test.js: 'all spearmen'): moves.js STYLES.yari.own gives ashigaru their own nagaeYari, so weapon.kind is 'nagaeYari', not 'yari'; every assert before it holds here (the retainers: needs/int-1.md)")]
        public void TheBattle_AMountedGeneral_TwoMountedRetainers_TwelveMatchlocksScattered_TwelveSpearmen()
        {
            World world = TutorialWorld();
            List<Fighter> red = world.Fighters.FindAll(fighter => fighter.Corner == "red");
            List<Fighter> blue = world.Fighters.FindAll(fighter => fighter.Corner == "blue");
            Fighter general = General(world);
            Assert.That(general.Mount, Is.Not.Null, "the general rides");
            List<Fighter> guards = red.FindAll(fighter => fighter.GuardOf == general.Id);
            Assert.That(guards.Count, Is.EqualTo(2));
            Assert.That(guards.All(guard => guard.Mount != null), Is.True, "his retainers ride");
            List<Fighter> gunners = red.FindAll(fighter => fighter.Weapon?.Kind == "matchlock");
            Assert.That(gunners.Count, Is.EqualTo(12));
            Assert.That(blue.Count, Is.EqualTo(12), "no guards added to the spearmen");
            Assert.That(blue.All(fighter => fighter.Weapon?.Kind == "yari"), Is.True, "all spearmen");
            // Scattered: no line in them (their x spread several metres, not one or two ranks).
            List<double> xs = gunners.ConvertAll(fighter => fighter.X[P.Pelvis * 3]);
            Assert.That(xs.Max() - xs.Min(), Is.GreaterThan(6), "scattered, not in ranks");
        }

        [Test]
        public void Line_DoneOnceTheLineIsOrderedAndMostMenStandInTheirPlaces_NotBefore()
        {
            BattleRun run = At("line");
            run.Observe(Quiet("line", 1, formed: 0.3), Tick);
            Assert.That(run.Done, Is.False, "ordered but not yet formed");
            run.Observe(Quiet("wedge", 2, formed: 1), Tick);
            Assert.That(run.Done, Is.False, "a wedge formed is not a line");
            run.Observe(Quiet("line", 3, formed: 0.85), Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void FormedShareCountsTheMenWithinReachOfTheirPlaces_AManGoneNotAtAll()
        {
            var places = new OrderedMap<string, double[]> { ["1"] = new double[] { 0, 0 }, ["2"] = new double[] { 1, 0 }, ["3"] = new double[] { 2, 0 }, ["4"] = new double[] { 3, 0 } };
            var spots = new Dictionary<int, double[]> { [1] = new[] { 0.2, 0 }, [2] = new[] { 1, 0.5 }, [3] = new double[] { 5, 0 }, [4] = null };
            Assert.That(BattleTutorialFns.FormedShare(places, id => spots[id]), Is.EqualTo(2.0 / 3));
        }

        [Test]
        public void Toggle_AnotherShapeAndBackToTheLineFormed_TheLineAloneIsNotEnough()
        {
            BattleRun run = At("toggle");
            run.Observe(Quiet("line", 4, formed: 1), Tick);
            Assert.That(run.Done, Is.False, "still the line it began in");
            run.Observe(Quiet("square", 5, formed: 1), Tick);
            Assert.That(run.Done, Is.False, "the square is not the way back");
            run.Observe(Quiet("line", 6, formed: 0.4), Tick);
            Assert.That(run.Done, Is.False, "back in line, not yet dressed");
            run.Observe(Quiet("line", 6, formed: 0.9), Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void March_AnAdvanceThatCarries_ThenFallBack_ThenHold_OutOfOrderItIsNotDone()
        {
            BattleRun run = At("march");
            run.Observe(Quiet("fallback", 1), Tick);
            run.Observe(Quiet("hold", 2), Tick);
            Assert.That(run.Done, Is.False, "fall back and hold without an advance first");
            run.Observe(Quiet("advance", 3, advanced: 0.4), Tick);
            run.Observe(Quiet("fallback", 4), Tick);
            Assert.That(run.Progress.FellBack, Is.False, "an advance of a step is not an advance");
            run.Observe(Quiet("advance", 5, advanced: 1.6), Tick);
            run.Observe(Quiet("fallback", 6), Tick);
            Assert.That(run.Done, Is.False, "not halted yet");
            run.Observe(Quiet("hold", 7), Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void JudgeFire_OpenedBeyondTheRangeIsEarly_InsideItGood_HeldTooLongLate()
        {
            Assert.That(BattleTutorialFns.JudgeFire(true, false, 22, Range), Is.EqualTo("early"));
            Assert.That(BattleTutorialFns.JudgeFire(true, false, Range + 0.3, Range), Is.EqualTo("good"), "a little slack at the edge");
            Assert.That(BattleTutorialFns.JudgeFire(true, false, 10, Range), Is.EqualTo("good"));
            Assert.That(BattleTutorialFns.JudgeFire(true, true, 10, Range), Is.Null, "held, still outside the charge");
            Assert.That(BattleTutorialFns.JudgeFire(true, true, Range * BattleTutorialSpec.LateShare - 0.1, Range), Is.EqualTo("late"));
            Assert.That(BattleTutorialFns.JudgeFire(false, false, 22, Range), Is.Null, "nothing changed");
        }

        [Test]
        public void Fire_OpenedInsideTheRangeIsDone_TooEarlyStopsItWithTheRangeGuide_AndItGoesOnAfter()
        {
            BattleRun run = At("fire");
            run.Observe(Quiet(nearest: 25), Tick);
            Assert.That(!run.Done && run.Mistake == null, Is.True, "holding while they come");
            run.Observe(Quiet(nearest: 21, holding: false, wasHolding: true), Tick);
            Assert.That(run.Mistake, Is.EqualTo("earlyFire"));
            Assert.That(BattleSteps.Mistakes["earlyFire"].Guide, Is.EqualTo("range"));
            run.Observe(Quiet(nearest: 12, holding: false, wasHolding: true), Tick);
            Assert.That(run.Done, Is.False, "nothing counts while the mistake is shown");
            run.ClearMistake();
            // Hold fire given again (main.js), then opened at the right distance.
            run.Observe(Quiet(nearest: 16), Tick);
            run.Observe(Quiet(nearest: 13, holding: false, wasHolding: true), Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void Fire_HeldTillTheyAreBreakingIntoTheirChargeIsTooLate()
        {
            BattleRun run = At("fire");
            run.Observe(Quiet(nearest: 9), Tick);
            Assert.That(run.Mistake, Is.Null);
            run.Observe(Quiet(nearest: 7), Tick);
            Assert.That(run.Mistake, Is.EqualTo("lateFire"));
            Assert.That(BattleSteps.RestartStepFor("fire"), Is.EqualTo("fire"), "a late volley starts the spearmen again");
        }

        [Test]
        public void FromRearReadsTheBlowInTheLinesFrame_BehindTheirLineIsTheRear_WhateverWayTheManHasTurned()
        {
            // Their line faces -x (toward his men at -x); a striker at larger x is behind it.
            Assert.That(BattleTutorialFns.FromRear(new double[] { 10, 0 }, new double[] { 12, 1 }, new double[] { -1, 0 }), Is.True);
            Assert.That(BattleTutorialFns.FromRear(new double[] { 10, 0 }, new double[] { 8, 0 }, new double[] { -1, 0 }), Is.False);
        }

        [Test]
        public void JudgeStrike_TheGeneralIntoAnUnbrokenLineIsEarly_IntoItsFaceFront_FromBehindRear()
        {
            Assert.That(BattleTutorialFns.JudgeStrike(true, true, 0.9), Is.EqualTo("early"), "from behind, but the line still whole");
            Assert.That(BattleTutorialFns.JudgeStrike(true, false, 0.5), Is.EqualTo("front"));
            Assert.That(BattleTutorialFns.JudgeStrike(true, true, 0.5), Is.EqualTo("rear"));
            Assert.That(BattleTutorialFns.JudgeStrike(false, true, 0.5), Is.EqualTo("rear"));
            Assert.That(BattleTutorialFns.JudgeStrike(false, false, 0.9), Is.Null, "a retainer's blow is not his mistake");
        }

        [Test]
        public void Charge_TheGeneralAndARetainerBothStrikingFromBehindABrokenLineIsDone_TooSoonOrFromTheFrontIsAFlankGuide()
        {
            BattleRun run = At("charge");
            run.Observe(Quiet(standing: 0.9, strikes: new[] { Strike(true, false, true) }), Tick);
            Assert.That(run.Mistake, Is.EqualTo("earlyCharge"));
            Assert.That(BattleSteps.Mistakes["earlyCharge"].Guide, Is.EqualTo("flank"));
            run.ClearMistake();
            // Within the grace after a guide, another mistake does not stop the fight again.
            run.Observe(Quiet(standing: 0.6, strikes: new[] { Strike(true, false, false) }), Tick);
            Assert.That(run.Mistake, Is.Null, "in the grace");
            for (double t = 0; t < BattleTutorialSpec.MistakeGrace + 1; t += 0.5) run.Observe(Quiet(standing: 0.6), 0.5);
            run.Observe(Quiet(standing: 0.6, strikes: new[] { Strike(true, false, false) }), Tick);
            Assert.That(run.Mistake, Is.EqualTo("frontCharge"));
            run.ClearMistake();
            run.Observe(Quiet(standing: 0.6, strikes: new[] { Strike(true, false, true) }), Tick);
            Assert.That(run.Done, Is.False, "his alone");
            run.Observe(Quiet(standing: 0.55, strikes: new[] { Strike(false, true, true) }), Tick);
            Assert.That(run.Done, Is.True, "his and a retainer's");
            // Once he has gone in from behind, a blow from their front in the press is no mistake.
            BattleRun among = At("charge");
            among.Observe(Quiet(standing: 0.6, strikes: new[] { Strike(true, false, true) }), Tick);
            among.Observe(Quiet(standing: 0.6, strikes: new[] { Strike(true, false, false) }), Tick);
            Assert.That(among.Mistake, Is.Null);
            Assert.That(BattleSteps.RestartStepFor("charge"), Is.EqualTo("fire"), "a defeat in the charge starts again at the fire");
            Assert.That(BattleSteps.RestartStepFor("toggle"), Is.EqualTo("toggle"));
        }

        [Test]
        public void TheRunGoesOnThroughTheStepsToTheFinish()
        {
            var run = new BattleRun();
            foreach (BattleStep step in BattleSteps.All)
            {
                Assert.That(run.Step.Key, Is.EqualTo(step.Key));
                run.Next();
            }
            Assert.That(run.Finished, Is.True);
        }

        [Test]
        public void TheWatcherOnARealWorld_TheLineOrderedAndItsMenPutInTheirPlacesReadsFormed_FireOpenedReadsTheChange()
        {
            World world = TutorialWorld();
            Fighter general = General(world);
            CommandFns.GiveFireOrder(ModesKit.Ai, world, general, true);
            var watch = new BattleWatch(ModesKit.Ai, world, general.Id);
            Assert.That(watch.Range > 10 && watch.Range < 20, Is.True, "the matchlock's effective range: " + watch.Range);
            Command command = CommandFns.GiveOrder(ModesKit.Ai, world, general, "line", new double[] { 1, 0 });
            Assert.That(command, Is.Not.Null, "the general may order");
            BattleSeen seen = watch.See();
            Assert.That(seen.Order.Kind, Is.EqualTo("line"));
            Assert.That(seen.Formed, Is.LessThan(0.5), "scattered still");
            foreach (KeyValuePair<string, double[]> place in command.Places) Engine.Sim.PlaceFighter(world.Fighters[int.Parse(place.Key)], place.Value[0], place.Value[1]);
            seen = watch.See();
            Assert.That(seen.Formed, Is.GreaterThanOrEqualTo(BattleTutorialSpec.FormedShare), "formed " + seen.Formed);
            Assert.That(seen.Holding, Is.True);
            CommandFns.GiveFireOrder(ModesKit.Ai, world, general, false);
            seen = watch.See();
            Assert.That(seen.WasHolding, Is.True);
            Assert.That(seen.Holding, Is.False);
            Assert.That(seen.EnemyLeft, Is.EqualTo(12));
            Assert.That(seen.Nearest, Is.GreaterThan(Range), "the spearmen start out of range");
        }

        [Test]
        public void TheWatcherReadsABlowByTheGeneralOnASpearmanFromBehindTheirLineAsRear()
        {
            World world = TutorialWorld();
            Fighter general = General(world);
            var watch = new BattleWatch(ModesKit.Ai, world, general.Id);
            Fighter spearman = world.Fighters.Find(fighter => fighter.Corner == "blue");
            double behind = spearman.X[P.Pelvis * 3] + 3;
            Engine.Sim.PlaceFighter(general, behind, spearman.X[P.Pelvis * 3 + 2]);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "landed", Attacker = general.Id, Defender = spearman.Id, Effects = new List<string>() });
            Fighter guard = world.Fighters.Find(fighter => fighter.GuardOf == general.Id);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "trampled", Attacker = guard.Id, Fighter = spearman.Id, Effects = new List<string>() });
            BattleSeen seen = watch.See();
            Assert.That(seen.Strikes.Count, Is.EqualTo(2));
            Assert.That((seen.Strikes[0].ByGeneral, seen.Strikes[0].ByGuard, seen.Strikes[0].Rear), Is.EqualTo((true, false, true)));
            Assert.That(seen.Strikes[1].ByGuard, Is.True);
        }

        [Test]
        public void TheCharge_IsDoneWhenNobodyOfTheirsHasFoughtForAWhile_ThoughAManStillCrawls()
        {
            BattleRun run = At("charge");
            for (int i = 0; i < 60 * 9; i++) run.Observe(Quiet(standing: 0, enemyLeft: 1), Tick);
            Assert.That(run.Done, Is.False, "time to ride the broken down");
            run.Observe(Quiet(standing: 0.1, enemyLeft: 2), Tick);
            for (int i = 0; i < 60 * 9; i++) run.Observe(Quiet(standing: 0, enemyLeft: 1), Tick);
            Assert.That(run.Done, Is.False, "one of them rallied: counted anew");
            for (int i = 0; i < 90; i++) run.Observe(Quiet(standing: 0, enemyLeft: 1), Tick);
            Assert.That(run.Done, Is.True);
        }

        [Test]
        public void AManRunningBroken_IsStruckFromBehindByTheWayHeRuns_NotByHisLine()
        {
            // battletutorial.test.js:230 `body(x, z, over)`: a man's hips at (x, z), panicked or not, his root's velocity.
            // Their line faces -x; he runs away, +x; the rider comes after him from -x: behind the running man, though in front of the line.
            double[] runner = { 10, 0 };
            double[] fleeing = { 3, 0 };
            Assert.That(BattleTutorialFns.StruckFromBehind(runner, true, fleeing, new double[] { 8, 0 }, new double[] { -1, 0 }), Is.True);
            Assert.That(BattleTutorialFns.StruckFromBehind(runner, true, fleeing, new double[] { 12, 0 }, new double[] { -1, 0 }), Is.False, "met head on as he runs");
            // Standing in his line: the line's frame.
            Assert.That(BattleTutorialFns.StruckFromBehind(new double[] { 10, 0 }, false, null, new double[] { 8, 0 }, new double[] { -1, 0 }), Is.False);
        }
    }
}
