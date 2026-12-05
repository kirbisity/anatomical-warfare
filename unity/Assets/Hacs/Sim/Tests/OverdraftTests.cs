using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/overdraft.test.js: the cases that call overdraft.js alone, with the same assertions: the force scale, depth, wind, the recovery share (its two direct
    /// assertions), the screen (without `pulsedFade`, overdraftview.js, unported), the stamina bar. The player is a bare Fighter flagged `Player`, standing for
    /// `played()`'s duel's red man (whose stamina is all these tests touch).
    /// Deferred (they need createWorld/advance/throwPunch/perform/reviveFighter of physics.js, thinkAll of ai.js, control.js, moves.js, fightui/logic.js, levelmode):
    /// an AI fighter is unchanged; an AI battle never takes stamina below zero; the player is not refused for want of breath; a dodge or a block draws from the player's breath;
    /// he cannot pass the floor (its `drawStamina(me, 10)` line is in DrawingPastTheFloorHoldsTheMan); blows taken wind the player; recovery below zero (the rate part);
    /// the faint; no second faint at once; a man already down; sprinting stops at the winded point; the controls never grey a move; posture; the stagger; reviving a fighter;
    /// the weakness is the muscles'; Level Mode.
    /// </summary>
    public class OverdraftTests
    {
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;
        private static CfgWorldOverdraft Spec => Cfg.World.Overdraft;

        private static Fighter Played() => new Fighter { Player = true };

        private static long Bits(double x) => BitConverter.DoubleToInt64Bits(x);

        [Test]
        public void TheForceScale055AtEmpty025AtTheFloorContinuousAndTheOldLineAboveEmpty()
        {
            Assert.That(Overdraft.FatigueScale(Cfg, 0), Is.EqualTo(0.55));
            Assert.That(Math.Abs(Overdraft.FatigueScale(Cfg, -1) - 0.25) < 1e-12, Is.True);
            Assert.That(Spec.ForceAtFloor, Is.EqualTo(0.25));
            Assert.That(Overdraft.FatigueScale(Cfg, 1), Is.EqualTo(1));
            foreach (double stamina in new[] { 0.1, 0.5, 0.9 }) Assert.That(Overdraft.FatigueScale(Cfg, stamina), Is.EqualTo(0.55 + 0.45 * stamina), "above empty it is the old formula, bit for bit");
            Assert.That(Math.Abs(Overdraft.FatigueScale(Cfg, -1e-9) - Overdraft.FatigueScale(Cfg, 0)) < 1e-8, Is.True, "no jump at empty");
            double last = double.PositiveInfinity;
            for (double stamina = 1; stamina >= -1; stamina -= 0.05)
            {
                Assert.That(Overdraft.FatigueScale(Cfg, stamina) < last + 1e-12, Is.True, "weaker as it falls");
                last = Overdraft.FatigueScale(Cfg, stamina);
            }
            Assert.That(Overdraft.FatigueScale(Cfg, -0.5) > 0.25 && Overdraft.FatigueScale(Cfg, -0.5) < 0.55, Is.True);
        }

        [Test]
        public void Depth0AtEmptyAndAbove1AtTheFloor()
        {
            Assert.That(Overdraft.OverdraftDepth(Cfg, 0.4), Is.EqualTo(0));
            Assert.That(Overdraft.OverdraftDepth(Cfg, 0), Is.EqualTo(0));
            Assert.That(Overdraft.OverdraftDepth(Cfg, -0.25), Is.EqualTo(0.25));
            Assert.That(Overdraft.OverdraftDepth(Cfg, -1), Is.EqualTo(1));
            Assert.That(Overdraft.OverdraftDepth(Cfg, -3), Is.EqualTo(1));
        }

        [Test]
        public void WindABlowTakesABoundedShareOfTheBarAShoveLessAndHitsAloneNeverTakeAManBelowTheWindFloor()
        {
            CfgWorldWind wind = Cfg.World.Wind;
            Func<double, double, bool, double> hit = (start, demand, push) =>
            {
                Fighter me = Played();
                me.Stamina = start;
                Overdraft.TakeWind(Cfg, me, demand, push);
                return me.Stamina;
            };
            Assert.That(Math.Abs(hit(1, 0.02, false) - 0.98) < 0.002, Is.True, "a light blow costs about what it demands");
            Assert.That(hit(1, 5, false) >= 1 - wind.BlowCap - 1e-9, Is.True, "a huge blow takes at most the cap");
            Assert.That(hit(1, 5, true) >= 1 - wind.PushCap - 1e-9 && hit(1, 5, true) > hit(1, 5, false), Is.True, "a huge shove takes less");
            double stamina = 1;
            for (int blow = 0; blow < 40; blow += 1)
            {
                Fighter me = Played();
                me.Stamina = stamina;
                Overdraft.TakeWind(Cfg, me, 5, false);
                stamina = me.Stamina;
            }
            Assert.That(Math.Abs(stamina - wind.Floor) < 1e-9, Is.True, "forty blows leave him at the floor, not empty (" + stamina + ")");
            Assert.That(hit(0.1, 5, false), Is.EqualTo(0.1), "already below the floor from work: a blow takes no more");
        }

        [Test]
        public void RecoveryBelowZeroIsAQuarterOfTheUsualFromZeroOnItIsTheUsual()
        {
            // (Only the two direct assertions of the source's test; the rates are measured by advance().)
            Assert.That(Overdraft.RecoveryShare(Cfg, -0.0001), Is.EqualTo(Spec.RecoveryShare));
            Assert.That(Overdraft.RecoveryShare(Cfg, 0), Is.EqualTo(1));
        }

        [Test]
        public void DrawingPastTheFloorHoldsTheManThereAndMarksHimToFaint()
        {
            // (The line `drawStamina(me, 10)` of 'he cannot pass the floor': from the floor, a draw leaves him at the floor.)
            Fighter me = Played();
            me.Stamina = Spec.Floor;
            Overdraft.DrawStamina(Cfg, me, 10);
            Assert.That(me.Stamina, Is.EqualTo(Spec.Floor));
            Assert.That(me.FaintDue, Is.True);
        }

        [Test]
        public void TheScreenIsAFunctionOfStaminaAloneClearAtEmptyRisingWithTheDepthToBlackAtTheFloor()
        {
            Assert.That(Overdraft.OverdraftScreen(Cfg, 0.6), Is.EqualTo(0));
            Assert.That(Overdraft.OverdraftScreen(Cfg, 0), Is.EqualTo(0));
            Assert.That(Math.Abs(Overdraft.OverdraftScreen(Cfg, -1) - 1) < 1e-12, Is.True);
            double last = 0;
            for (double stamina = 0; stamina >= -1; stamina -= 0.02)
            {
                double strength = Overdraft.OverdraftScreen(Cfg, stamina);
                Assert.That(strength >= last, Is.True, "monotonic at " + stamina);
                last = strength;
            }
            Assert.That(Overdraft.OverdraftScreen(Cfg, -0.2) > 0 && Overdraft.OverdraftScreen(Cfg, -0.2) < Overdraft.OverdraftScreen(Cfg, -0.5), Is.True);
            Assert.That(Overdraft.OverdraftScreen(Cfg, -0.8) > 0.7, Is.True, "near black close to the floor");
            Assert.That(Overdraft.FadeOf(Cfg, new Fighter { Stamina = 1 }), Is.EqualTo(0));
            Assert.That(Overdraft.FadeOf(Cfg, new Fighter { Stamina = 0.5, Blackout = 0.6 }), Is.EqualTo(0.6), "the faint's black counts");
            Assert.That(Overdraft.FadeOf(Cfg, new Fighter { Stamina = -1, Blackout = 0.2 }), Is.EqualTo(1));
            // (The heartbeat's pulsedFade of overdraftview.js is deferred with that module.)
        }

        [Test]
        public void TheStaminaBarTheFillAboveEmptyASecondRedSegmentForTheDepth()
        {
            StaminaBar a = Overdraft.StaminaBarOf(Cfg, 0.6);
            Assert.That(new[] { a.Fill, a.Debt }, Is.EqualTo(new[] { 0.6, 0.0 }));
            StaminaBar b = Overdraft.StaminaBarOf(Cfg, -0.25);
            Assert.That(new[] { b.Fill, b.Debt }, Is.EqualTo(new[] { 0.0, 0.25 }));
            StaminaBar c = Overdraft.StaminaBarOf(Cfg, -1);
            Assert.That(new[] { c.Fill, c.Debt }, Is.EqualTo(new[] { 0.0, 1.0 }));
        }
    }
}
