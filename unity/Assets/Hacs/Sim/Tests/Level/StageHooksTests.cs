// Slice B3-S: the IStage seam (Engine/IStage.cs, Engine/Stage.Hooks.cs). With no stage every read is the source's with no stage (so the seam
// changes nothing for a world that has none); a stage with no hooks bound is refused by every read the same way (NotPorted, naming
// StageHooks.BindHooks: the level's code is not bound, as it is not ported, the lead 2026-12-12); a bound stage is asked, each read as the
// source reads its function or value. And PLAN-B3 risk 3: a recorded level world (the respawn
// case's record, Tests/Probes~/b3-s) loads with its stage's functions held (JsFunction.Held) and no hooks, refuses until they are bound
// again, is asked once bound, and saves to its own bytes whether bound or not (the hooks are not a key of the source's stage).
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StageHooksTests
    {
        private static readonly Tables T = HorsesFixture.T;

        /// <summary>A stand-in level: each read answers what it is set to, and counts its asks.</summary>
        private sealed class StandIn : IStage
        {
            public bool Routs;
            public double[] EscapeTo;
            public bool Holds;
            public bool Allows;
            public CfgWorldDamp DampIs;
            public double? Water;
            public int Asked;

            public bool Rout(World world, Fighter fighter, Fighter opponent)
            {
                Asked++;
                return Routs;
            }

            public double[] Escape(World world, Fighter fighter, Fighter opponent)
            {
                Asked++;
                return EscapeTo;
            }

            public bool HasMayTarget(World world, Fighter fighter)
            {
                Asked++;
                return Holds;
            }

            public bool MayTarget(World world, Fighter fighter, Fighter other)
            {
                Asked++;
                return Allows;
            }

            public CfgWorldDamp Damp(World world, Fighter fighter)
            {
                Asked++;
                return DampIs;
            }

            public bool Roof;

            public bool Covered(World world, Fighter fighter)
            {
                Asked++;
                return Roof;
            }

            public double? WaterUnder(World world, double x, double y, double z)
            {
                Asked++;
                return Water;
            }
        }

        private static World Duel()
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["sumo"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 3, KitLevel = _ => 0 });
        }

        [Test]
        public void WithNoStageEveryReadIsTheSourcesWithNone()
        {
            World world = Duel();
            Assert.That(world.Stage, Is.Null);
            Fighter a = world.Fighters[0];
            Fighter b = world.Fighters[1];
            Assert.That(StageHooks.HooksBound(world), Is.False);
            Assert.That(StageHooks.AskRout(world, a, b), Is.False, "world.stage?.rout?.(...) ?? false");
            Assert.That(StageHooks.AskEscape(world, a, b), Is.Null, "world.stage?.escape?.(...)");
            Assert.That(StageHooks.AskHasMayTarget(world, a), Is.False, "no man holds a mayTarget");
            Assert.That(StageHooks.AskMayTarget(world, a, b), Is.True, "!fighter.mayTarget || ...");
            Assert.That(StageHooks.AskWaterUnder(world, 0, 0, 0), Is.Null, "no stage water");
            Assert.Throws<InvalidOperationException>(() => StageHooks.AskDamp(world, a), "ranged.js:891 reads world.stage.damp only on a stage");
            Assert.Throws<InvalidOperationException>(() => StageHooks.BindHooks(world, new StandIn()), "no stage to bind to");
        }

        /// <summary>An unbound stage, with its functions or without, is refused by every ask the same way: NotPorted, naming BindHooks.</summary>
        [Test]
        public void AnUnboundStageIsRefusedTheSameWayByEveryAsk()
        {
            Stage[] stages = { new Stage(), new Stage { Rout = JsFunction.Held, Escape = JsFunction.Held } };
            for (int s = 0; s < stages.Length; s++)
            {
                World world = Duel();
                world.Stage = stages[s];
                Fighter a = world.Fighters[0];
                Fighter b = world.Fighters[1];
                string[] refusals =
                {
                    Assert.Throws<NotPortedException>(() => StageHooks.AskRout(world, a, b)).Message,
                    Assert.Throws<NotPortedException>(() => StageHooks.AskEscape(world, a, b)).Message,
                    Assert.Throws<NotPortedException>(() => StageHooks.AskHasMayTarget(world, a)).Message,
                    Assert.Throws<NotPortedException>(() => StageHooks.AskMayTarget(world, a, b)).Message,
                    Assert.Throws<NotPortedException>(() => StageHooks.AskDamp(world, a)).Message,
                    Assert.Throws<NotPortedException>(() => StageHooks.AskWaterUnder(world, 0, 0, 0)).Message,
                };
                for (int i = 0; i < refusals.Length; i++) Assert.That(refusals[i], Does.Contain("StageHooks.BindHooks"), "stage " + s + ", ask " + i + ": the refusal says what to do");
            }
        }

        [Test]
        public void ABoundStageIsAskedAsTheSourceAsksItsFunctions()
        {
            World world = Duel();
            world.Stage = new Stage { Rout = JsFunction.Held, Escape = JsFunction.Held };
            Fighter a = world.Fighters[0];
            Fighter b = world.Fighters[1];
            var hooks = new StandIn { Routs = true, EscapeTo = new double[] { 4, 0, -2 }, Holds = false, Allows = false, DampIs = T.Config.World.Damp, Water = 0.7 };
            StageHooks.BindHooks(world, hooks);
            Assert.That(StageHooks.HooksBound(world), Is.True);
            Assert.That(StageHooks.AskRout(world, a, b), Is.True);
            Assert.That(StageHooks.AskEscape(world, a, b), Is.EqualTo(new double[] { 4, 0, -2 }));
            Assert.That(StageHooks.AskDamp(world, a), Is.SameAs(T.Config.World.Damp));
            // The rain: whether he is covered is asked only when it falls.
            int dry = hooks.Asked;
            world.Rules = new Rules();
            Assert.That(StageHooks.RainedOn(world, a), Is.False);
            Assert.That(hooks.Asked, Is.EqualTo(dry));
            world.Rules.Rain = true;
            Assert.That(StageHooks.RainedOn(world, a), Is.True);
            hooks.Roof = true;
            Assert.That(StageHooks.RainedOn(world, a), Is.False);
            Assert.That(StageHooks.AskWaterUnder(world, 1, 0, 1), Is.EqualTo(0.7));
            // ai.js:1898 `(!fighter.mayTarget || fighter.mayTarget(other))`: one who holds none may fight anyone; one who holds one, as it says.
            Assert.That(StageHooks.AskMayTarget(world, a, b), Is.True, "holds none");
            hooks.Holds = true;
            Assert.That(StageHooks.AskHasMayTarget(world, a), Is.True);
            Assert.That(StageHooks.AskMayTarget(world, a, b), Is.False, "holds one that forbids");
            hooks.Allows = true;
            Assert.That(StageHooks.AskMayTarget(world, a, b), Is.True, "holds one that allows");
            // (A bound stage with neither function is not asked for them: `?.`. So a level's maker sets Rout and Escape to JsFunction.Held.)
            world.Stage.Rout = null;
            world.Stage.Escape = null;
            int asked = hooks.Asked;
            Assert.That(StageHooks.AskRout(world, a, b), Is.False);
            Assert.That(StageHooks.AskEscape(world, a, b), Is.Null);
            Assert.That(hooks.Asked, Is.EqualTo(asked));
        }
    }
}
