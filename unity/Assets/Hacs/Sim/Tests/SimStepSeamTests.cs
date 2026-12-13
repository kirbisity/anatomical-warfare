// B-CEN: sim.js thinkStep's two stops turned into what the source does (Game/SimStep.cs), each held by a mechanism test.
// - sim.js:204, a big battle's detail share (detailload.js:107 worldDetailShare): a world with a table duel on (tableduel.js tableOn: a large
//   battle) keeps its own detail load (`world.detailLoad`, made on the first think) and walks it by the last step's counts, so a step load
//   over the budget for `slowSeconds` takes the share down by `by`; a share the page pins wins and leaves the load alone.
// - sim.js:251-258, the training yard's hooks (main.js:1094 BOUT_HOOKS, SimHooks): in the tutorial the partner the yard names thinks nothing
//   (he is held still, simulated in full, and stepped by the yard's yardStep, once a step); no hooks, or no partner, is a plain step (the
//   source's `hooks = {}`); a partner with no step is the source's TypeError. And sim.js:283 `hooks.moved?.()`: the movement keys signal it.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class SimStepSeamTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static World Duel()
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
        }

        private static SimCommand Command(string mode, int? player, params string[] keys) => new SimCommand
        {
            Mode = mode,
            Player = player,
            Stick = new SimStick { Keys = new List<string>(keys), Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Running = false, Throttle = 1 },
        };

        // ---- sim.js:204 worldDetailShare ------------------------------------------------------------------------------------------------

        [Test]
        public void ABigBattleWalksItsOwnDetailLoad_AHeavyLoadTakesTheShareDown_APinnedShareWins()
        {
            World world = Duel();
            world.LargeBattle = true;
            Assert.That(Hacs.Sim.Physics.TableDuelFns.TableOn(world), Is.True, "a large battle: a table duel on");
            ControlPlay k = Play.Fresh();
            ControlOrders orders = ControlFns.NewOrders();
            SimCommand watch = Command("battle", null);
            // The first think: no step's counts yet, the load made as newDetailLoad makes it, the share as it is.
            SimStep.ThinkStep(k, world, watch, orders, SimStep.Step);
            DetailLoadState load = world.DetailLoad;
            Assert.That(load, Is.Not.Null, "world.detailLoad ??= newDetailLoad()");
            Assert.That((load.Share, load.Smoothed, load.SlowFor, load.EasyFor), Is.EqualTo((1.0, (double?)null, 0.0, 0.0)));
            Assert.That(world.DetailShare, Is.EqualTo(1));
            // A hundred men in full a step: 49 ms by the model, over the high tier's 8 ms; after slowSeconds (0.5 s) of it, one step down (0.1).
            var heavy = new StepLoad { Full = 100 };
            int steps = 0;
            while (world.DetailShare == 1 && steps < 120)
            {
                world.StepLoad = heavy;
                SimStep.ThinkStep(k, world, watch, orders, SimStep.Step);
                steps++;
                Assert.That(world.DetailLoad, Is.SameAs(load), "the world's own load, kept step to step");
                Assert.That(world.DetailShare, Is.EqualTo(load.Share), "the share the step takes is the load's");
            }
            Assert.That(world.DetailShare, Is.EqualTo(0.9), "one step down by `by`");
            Assert.That(steps, Is.InRange(30, 31), "after slowSeconds (0.5 s) at 1/60 s a step");
            Assert.That(load.Smoothed, Is.EqualTo(49).Within(1e-9), "the smoothed cost: the model's 0.49 ms a full man");
            // The share the page pins (boxer.detailLoad, a review) wins, and the load is left as it was.
            watch.DetailShare = 0.4;
            SimStep.ThinkStep(k, world, watch, orders, SimStep.Step);
            Assert.That(world.DetailShare, Is.EqualTo(0.4));
            Assert.That(load.Share, Is.EqualTo(0.9));
        }

        [Test]
        public void ADuelWithNoTableDuelMakesNoDetailLoad()
        {
            World world = Duel();
            Assert.That(Hacs.Sim.Physics.TableDuelFns.TableOn(world), Is.False);
            SimStep.ThinkStep(Play.Fresh(), world, Command("fight", 0), ControlFns.NewOrders(), SimStep.Step);
            Assert.That(world.DetailLoad, Is.Null);
            Assert.That(world.DetailShare, Is.Null);
        }

        // ---- sim.js:251 the training yard's hooks -------------------------------------------------------------------------------------

        [Test]
        public void TheYardsPartnerThinksNothing_IsSimulatedInFull_AndIsSteppedByTheYardOnceAStep()
        {
            World world = Duel();
            ControlPlay k = Play.Fresh();
            ControlOrders orders = ControlFns.NewOrders();
            Fighter partner = world.Fighters[1];
            var stepped = new List<Fighter>();
            var hooks = new SimHooks
            {
                YardPartner = w => w.Fighters[1],
                // (The yard's step stands him, as tutorial.js does between its swings: a mark no think of his would leave.)
                YardStep = (w, man) =>
                {
                    Assert.That(w, Is.SameAs(world));
                    stepped.Add(man);
                    man.Move = 0.25;
                    man.Strafe = 0.5;
                },
            };
            for (int i = 0; i < 90; i++)
            {
                SimStep.ThinkStep(k, world, Command("tutorial", 0), orders, SimStep.Step, hooks);
                Assert.That(stepped.Count, Is.EqualTo(i + 1), "yardStep once a step");
                Assert.That(stepped[i], Is.SameAs(partner));
                Assert.That(world.KeepFull.Contains(partner.Id), Is.True, "the partner simulated in full");
                // (Each on its own: Strafe is a double?, and Unity's NUnit 3.5 compares a (double, double?) tuple by its type.)
                Assert.That(partner.Move, Is.EqualTo(0.25), "step " + i + ": no think moved him (he is held still)");
                Assert.That(partner.Strafe, Is.EqualTo(0.5), "step " + i + ": no think moved him (he is held still)");
                Engine.Stepping.Step(world, SimStep.Step, null);
            }
        }

        [Test]
        public void ATutorialStepWithNoHooksOrNoPartnerIsAPlainStep()
        {
            World world = Duel();
            ControlPlay k = Play.Fresh();
            ControlOrders orders = ControlFns.NewOrders();
            Assert.DoesNotThrow(() => SimStep.ThinkStep(k, world, Command("tutorial", 0), orders, SimStep.Step));
            Assert.That(world.KeepFull.Count, Is.EqualTo(1), "only the man played in full");
            var none = new SimHooks { YardPartner = w => null, YardStep = (w, man) => throw new AssertionException("no partner: no yard step") };
            SimStep.ThinkStep(k, world, Command("tutorial", 0), orders, SimStep.Step, none);
            Assert.That(world.KeepFull.Contains(world.Fighters[1].Id), Is.False);
            // Outside the tutorial the yard's hooks are never asked.
            var asked = new SimHooks { YardPartner = w => throw new AssertionException("not the tutorial: no partner asked") };
            SimStep.ThinkStep(k, world, Command("fight", 0), orders, SimStep.Step, asked);
        }

        [Test]
        public void APartnerWithNoYardStepIsTheSourcesTypeError()
        {
            World world = Duel();
            var half = new SimHooks { YardPartner = w => w.Fighters[1] };
            Assert.That(Assert.Throws<InvalidOperationException>(() => SimStep.ThinkStep(Play.Fresh(), world, Command("tutorial", 0), ControlFns.NewOrders(), SimStep.Step, half)).Message,
                Does.Contain("hooks.yardStep is not a function"));
        }

        [Test]
        public void TheMovementKeysSignalMoved_NoKeysDoNot()
        {
            World world = Duel();
            ControlPlay k = Play.Fresh();
            ControlOrders orders = ControlFns.NewOrders();
            int moved = 0;
            var hooks = new SimHooks { Moved = () => moved++ };
            SimStep.ThinkStep(k, world, Command("tutorial", 0), orders, SimStep.Step, hooks);
            Assert.That(moved, Is.EqualTo(0), "no keys held");
            SimStep.ThinkStep(k, world, Command("tutorial", 0, "w"), orders, SimStep.Step, hooks);
            Assert.That(moved, Is.EqualTo(1), "w held: the keys steered him");
            SimStep.ThinkStep(k, world, Command("fight", 0, "a", "d"), orders, SimStep.Step, hooks);
            Assert.That(orders.KeyStick, Is.Null, "a and d cancel out");
            Assert.That(moved, Is.EqualTo(1), "opposite keys: no stick, no signal");
        }
    }
}
