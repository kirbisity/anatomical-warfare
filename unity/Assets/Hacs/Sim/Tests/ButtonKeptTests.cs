using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The port's own (duel-feel): a button pressed while the played man's body is in a blow is not lost. A blow asked for during a stroke is made
    /// when the stroke is over (the web forgot it 0.35 s after the press); of several presses the last is made; the guard pressed in a stroke's
    /// wind-up gives the stroke up, pressed later it comes up as the stroke ends; a button still down is not forgotten.
    /// </summary>
    public class ButtonKeptTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Bout
        {
            public World World;
            public ControlOrders Orders = new ControlOrders();
            public Fighter Me;
            public Action<double> Step;
        }

        /// <summary>A samurai played; the other man stands off and does nothing. His blows here are asked for at places in the air away from that man, so that nothing is hit and nobody falls.</summary>
        private static Bout Stood()
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["samurai"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            var bout = new Bout { World = world, Me = world.Fighters[0] };
            ControlPlay k = Play.Fresh();
            var still = new OrderedSet<double> { 0, 1 };
            bout.Step = seconds => Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, still);
                ControlFns.DirectFighter(k, current, current.Fighters[0], bout.Orders, dt);
            });
            bout.Step(1);
            return bout;
        }

        /// <summary>A blow asked for at the air, a step from him on the side away from the other man, `across` m to one side; the place it was asked at.</summary>
        private static double[] Ask(Bout b, double across)
        {
            Fighter him = b.World.Fighters[1];
            double ax = b.Me.X[P.Pelvis * 3] - him.X[P.Pelvis * 3], az = b.Me.X[P.Pelvis * 3 + 2] - him.X[P.Pelvis * 3 + 2];
            double length = Math.Max(1e-6, Math.Sqrt(ax * ax + az * az));
            ax /= length; az /= length;
            double[] at = { b.Me.X[P.Pelvis * 3] + ax * 0.9 - az * across, b.Me.X[P.Pelvis * 3 + 1] + 0.3, b.Me.X[P.Pelvis * 3 + 2] + az * 0.9 + ax * across };
            b.Orders.Requests.Add(new ControlRequest { Point = at, Strength = "quick", At = b.World.Time });
            return at;
        }

        /// <summary>Steps until his first stroke is past its wind-up by `into` s of the move's own clock (or 2 s have gone).</summary>
        private static void Into(Bout b, double into)
        {
            for (int i = 0; i < 120 && !(b.Me.Punch != null && b.Me.Punch.T >= into); i++) b.Step(1.0 / 60);
            Assert.That(b.Me.Punch, Is.Not.Null, "the first blow is going");
        }

        [Test]
        public void ABlowAskedForEarlyInABlowIsMadeWhenTheBlowIsOver()
        {
            Bout b = Stood();
            Ask(b, 0);
            Into(b, 0.05);
            double first = b.Me.Stats.Thrown;
            double[] second = Ask(b, 0.3);
            double asked = b.World.Time;
            // (The web's 0.35 s from the press is long gone before a stroke of 0.55 to 0.72 s and what carries him on after it are over.)
            for (int i = 0; i < 240 && b.Me.Stats.Thrown == first; i++) b.Step(1.0 / 60);
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(first + 1), "the second blow is made");
            Assert.That(b.World.Time - asked, Is.GreaterThan(Play.C.Control.BufferSeconds), "and later than the web kept a press");
            Assert.That(b.Me.OrderComboAt, Is.SameAs(second), "the blow that was asked for");
            Assert.That(b.Orders.Requests, Is.Empty);
        }

        [Test]
        public void OfSeveralPressesDuringABlowTheLastIsMade()
        {
            Bout b = Stood();
            Ask(b, 0);
            Into(b, 0.05);
            double first = b.Me.Stats.Thrown;
            Ask(b, 0.3);
            b.Step(0.1);
            double[] last = Ask(b, -0.3);
            for (int i = 0; i < 240 && b.Me.Stats.Thrown == first; i++) b.Step(1.0 / 60);
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(first + 1));
            Assert.That(b.Me.OrderComboAt, Is.SameAs(last), "the last one pressed");
            b.Step(3);
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(first + 1), "and the one before it is forgotten: one press, one blow");
        }

        [Test]
        public void ABlowAskedForIsStillForgottenWhenHisBodyWasFreeAndItCouldNotBeMade()
        {
            Bout b = Stood();
            // (Nothing holds him; a request older than the buffer is dropped as before.)
            Ask(b, 0);
            b.Orders.Requests[0].At = b.World.Time - 1;
            double before = b.Me.Stats.Thrown;
            b.Step(0.5);
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(before));
            Assert.That(b.Orders.Requests, Is.Empty);
        }

        [Test]
        public void AButtonStillDownIsNotForgotten()
        {
            Bout b = Stood();
            Ask(b, 0);
            b.Orders.Requests[0].At = b.World.Time - 1;
            b.Orders.Requests[0].Held = true;
            double before = b.Me.Stats.Thrown;
            b.Step(0.1);
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(before + 1));
        }

        [Test]
        public void TheGuardPressedInAStrokesWindUpGivesTheStrokeUp()
        {
            Bout b = Stood();
            Ask(b, 0);
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch, Is.Not.Null);
            Assert.That(b.Me.Punch.T, Is.LessThan(b.Me.Punch.Spec.Windup ?? 0), "still winding up");
            b.Orders.Guard = true;
            b.Step(2.0 / 60);
            Assert.That(b.Me.Punch, Is.Null, "the stroke is given up");
            Assert.That(Deflect.Guarding(b.Me), Is.True, "and the guard is up");
        }

        [Test]
        public void TheGuardPressedLaterInAStrokeAndLetGoComesUpAsTheStrokeEnds()
        {
            Bout b = Stood();
            Ask(b, 0);
            Into(b, 0.32);
            b.Orders.Guard = true;
            b.Step(1.0 / 60);
            b.Orders.Guard = false;
            Assert.That(b.Me.Punch, Is.Not.Null, "past the wind-up the stroke goes on");
            bool raised = false;
            for (int i = 0; i < 240 && !raised; i++)
            {
                b.Step(1.0 / 60);
                raised = b.Me.Punch == null && Deflect.Guarding(b.Me);
            }
            Assert.That(raised, Is.True, "the guard comes up when the stroke is over, though the button is up again");
            b.Step(1.5);
            Assert.That(Deflect.Guarding(b.Me), Is.False, "for a block's own time only");
        }

        [Test]
        public void ABlowAskedForAfterTheGuardForgetsTheGuardOwed()
        {
            Bout b = Stood();
            Ask(b, 0);
            Into(b, 0.32);
            double first = b.Me.Stats.Thrown;
            b.Orders.Guard = true;
            b.Step(1.0 / 60);
            b.Orders.Guard = false;
            b.Step(2.0 / 60);
            Ask(b, 0.3);
            bool guarded = false;
            for (int i = 0; i < 240 && b.Me.Stats.Thrown == first; i++)
            {
                b.Step(1.0 / 60);
                guarded |= b.Me.Punch == null && Deflect.Guarding(b.Me);
            }
            Assert.That(b.Me.Stats.Thrown, Is.EqualTo(first + 1), "the blow pressed last is made");
            Assert.That(guarded, Is.False, "and no guard came between");
        }
    
        [Test]
        public void ABlowsKeyHeldAsTheWindowLosesTheFocusIsNotMadeOnComingBack()
        {
            World world = Hacs.Sim.Tests.Bench.BodyDumpBench.Started("ronin:ronin", 1, out ControlPlay play, out Hacs.Game.Host.SimHost sim);
            sim.Command.Player = 0;
            // (A man played has his stick, sim.js: here it is at rest; and his lock on the other man.)
            sim.Command.Autopilot = false;
            sim.Command.Stick = new Hacs.Game.SimStick { Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Throttle = 0 };
            sim.Orders.Orders.Lock = (int)world.Fighters[1].Id;
            sim.Command.StandStill = "blue";
            Fighter me = world.Fighters[0];
            void Step(double seconds)
            {
                for (int i = 0; i < (int)Math.Round(seconds * 60); i++) Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
            }
            string key = Hacs.Game.Host.HostPad.ClickKey("body", 0);
            sim.Pad.Key(new Hacs.Game.Host.PadKey { Key = key, Down = true, T = world.Time });
            Assert.That(sim.Orders.Orders.Requests.Count, Is.EqualTo(1), "the key asks for a blow");
            Assert.That(sim.Orders.Orders.Requests[0].Held, Is.True, "held while the key is down");
            Step(0.1);
            double thrown = me.Stats.Thrown;
            // (The same key again in the blow, and kept down: the blow asked for waits for the first to be over.)
            sim.Pad.Key(new Hacs.Game.Host.PadKey { Key = key, Down = false, T = world.Time });
            sim.Pad.Key(new Hacs.Game.Host.PadKey { Key = key, Down = true, T = world.Time });
            Assert.That(sim.Orders.Orders.Requests.Count, Is.EqualTo(1), "asked for again, in the blow");
            sim.Pad.Blur();
            Assert.That(sim.Orders.Orders.Requests.Count, Is.EqualTo(0), "the focus lost: forgotten");
            Step(3);
            Assert.That(me.Stats.Thrown, Is.EqualTo(thrown), "and no blow of his own is made when the first is over");
        }
    }
}
