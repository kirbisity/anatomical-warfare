using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of effort.js, hilt.js, polegrip.js and jump.js that exercise these modules alone (slice C3b), with the same cases and
    /// assertions: test/guards.test.js (3 tests and the first part of a 4th), test/zweihander.test.js (1 test and part of another),
    /// test/jump.test.js (wadeFactor). The rest of those files, and test/evade, stepover, blunt (jumpOf, jumpLanding, the staff), need
    /// createWorld, advance or turnLimit (physics.js): deferred to C7.
    /// </summary>
    public class PhysicsHelpersPortedTests
    {
        private static Tables T => WeaponsFixture.T;
        private static WeaponSpec W(string kind) => T.Weapons.Weapons[kind];

        private static WeaponGuardPart Part(string json) => WeaponGuardPart.Read(Data.Parse("{\"version\": 1, \"tables\": " + json + "}", "part")["tables"], new TableLinks());

        // ---- test/guards.test.js ------------------------------------------------------------------------------------------------------------------

        private static readonly double[] Hand = { 0, 1.2, 0 };
        private static readonly double[] Dir = { 1, 0, 0 };

        // A blade coming down square across the sword's line `out` m ahead of the hand, `side` m to one side of it.
        private static double[][] Across(double outward, double side) => new[] { new[] { outward, 1.6, side }, new[] { outward, 0.8, side } };

        private static GuardCatchResult Catch(WeaponSpec spec, double[][] line, double radius) => Hilt.GuardCatch(spec, Hand, Dir, line[0], line[1], radius);

        [Test]
        public void ABarReaches2OverPiOfItsHalfSpan_SteelOverTheFlatsAddsAsHypot_ADiscItsRadius()
        {
            Assert.That(Math.Abs(Hilt.GuardPartReach(Part("{\"half\": 0.12}")).Value - 0.12 * Hilt.Plane), Is.LessThan(1e-12));
            Assert.That(Math.Abs(Hilt.GuardPartReach(Part("{\"half\": 0.03, \"flat\": 0.04}")).Value - 0.05 * Hilt.Plane), Is.LessThan(1e-12));
            Assert.That(Hilt.GuardPartReach(Part("{\"round\": true, \"radius\": 0.04}")), Is.EqualTo(0.04));
            // The bigger the guard, the further out it catches: a long sword's cross well beyond a jian's small guard or a tsuba.
            double Reach(string name)
            {
                double most = double.NegativeInfinity; // Math.max(...[]) is -Infinity
                List<GuardBar> bars = Hilt.GuardBars(W(name));
                for (int i = 0; i < bars.Count; i++) most = Js.Max(most, bars[i].Reach ?? double.NaN);
                return most;
            }
            Assert.That(Reach("longsword") > 1.5 * Reach("katana") && Reach("katana") > Reach("jian"), Is.True, Reach("longsword") + " " + Reach("katana") + " " + Reach("jian"));
        }

        [Test]
        public void ALongSwordsCrossCatchesABlade8cmToTheSide_ATsubaDoesNotButCatchesOne3cmOffInAnyDirection()
        {
            WeaponSpec longsword = W("longsword");
            WeaponSpec katana = W("katana");
            Assert.That(Catch(longsword, Across(0.04, 0.08), 0.012), Is.Not.Null);
            Assert.That(Catch(katana, Across(0.03, 0.08), 0.012), Is.Null);
            // The disc is round: as far out across the edges as over the flats (the two sides of the blade here).
            Assert.That(Catch(katana, Across(0.03, 0.03), 0.012), Is.Not.Null);
            Assert.That(Hilt.GuardCatch(katana, Hand, Dir, new[] { 0.03, 1.2 + 0.03, -0.4 }, new[] { 0.03, 1.2 + 0.03, 0.4 }, 0.012), Is.Not.Null);
            // Past the guard's reach, or out along the blade, nothing.
            Assert.That(Catch(longsword, Across(0.04, 0.15), 0.012), Is.Null);
            Assert.That(Catch(longsword, Across(0.4, 0.1), 0.012), Is.Null);
        }

        [Test]
        public void ARapiersBarsRoundTheHandShelterItFromACutAtIt_AKatanasTsubaFromOneOnlyCloseBeforeIt()
        {
            // A cut across the back of the sword hand, 2 cm behind the hand's middle and 5 cm out.
            double[] from = { -0.02, 1.25, -0.4 };
            double[] to = { -0.02, 1.25, 0.4 };
            Assert.That(Hilt.GuardShelters(W("rapier"), Hand, Dir, from, to, 0.012), Is.True);
            Assert.That(Hilt.GuardShelters(W("katana"), Hand, Dir, from, to, 0.012), Is.False);
        }

        /// <summary>The first part of guards.test.js "a sword being gathered ... is caught"; the mordhau fought in a world after it is deferred to C7.4.</summary>
        [Test]
        public void ASwordBeingGatheredOrBroughtBackIsSteeredPast_ABlowInItsLivePartOrABladeHeldStillIsCaught()
        {
            Func<MoveSpec, double> liveUntil = spec => spec.ExtendUntil ?? double.NaN;
            FakeStroke Stroke(double t) => new FakeStroke(t, new MoveSpec { Windup = 0.3, ExtendUntil = 0.5 });
            Assert.That(Hilt.GatheredPast(null, liveUntil), Is.False);
            Assert.That(Hilt.GatheredPast(Stroke(0.1), liveUntil), Is.True);
            Assert.That(Hilt.GatheredPast(Stroke(0.4), liveUntil), Is.False);
            Assert.That(Hilt.GatheredPast(Stroke(0.7), liveUntil), Is.True);
        }

        // ---- test/zweihander.test.js --------------------------------------------------------------------------------------------------------------

        /// <summary>zweihander.test.js "about the shoulder it turns as two fifths of a halberd": the weaponInertia part (turnLimit, physics.js, is C7's).</summary>
        [Test]
        public void AboutTheShoulderItTurnsAsTwoFifthsOfAHalberd()
        {
            const double reach = 0.62;
            Assert.That(Effort.WeaponInertia(W("zweihander"), reach) < 0.5 * Effort.WeaponInertia(W("halberd"), reach), Is.True);
            Assert.That(Effort.WeaponInertia(W("zweihander"), reach) > Effort.WeaponInertia(W("longsword"), reach), Is.True);
        }

        [Test]
        public void ItsCrossAndHooksCatchABladeThatPassesTheEdgeNearTheHands_AndNothingFurtherOff()
        {
            WeaponSpec zweihander = W("zweihander");
            List<GuardBar> bars = Hilt.GuardBars(zweihander);
            Assert.That(bars.Count, Is.EqualTo(2));
            Assert.That(Math.Abs(bars[0].Reach.Value - zweihander.CrossGuard["cross"].Half.Value * Hilt.Plane), Is.LessThan(1e-9));
            // A blade coming down square across the line 12 cm out from the hand, 14 cm to the side: past the blade's own line, on the cross.
            GuardCatchResult caught = Hilt.GuardCatch(zweihander, Hand, Dir, new[] { 0.03, 1.6, 0.14 }, new[] { 0.03, 0.8, 0.14 }, 0.012);
            Assert.That(caught != null && caught.Along == zweihander.CrossGuard["cross"].At, Is.True);
            // 40 cm to the side, it passes.
            Assert.That(Hilt.GuardCatch(zweihander, Hand, Dir, new[] { 0.03, 1.6, 0.4 }, new[] { 0.03, 0.8, 0.4 }, 0.012), Is.Null);
            // A weapon without a guard catches nothing.
            Assert.That(Hilt.GuardCatch(W("halberd"), Hand, Dir, new[] { 0.03, 1.6, 0.14 }, new[] { 0.03, 0.8, 0.14 }, 0.012), Is.Null);
        }

        // ---- test/jump.test.js --------------------------------------------------------------------------------------------------------------------

        [Test]
        public void WadeFactorIsSafeOnAnyone_1OutOfTheWater_TheWadingShareInIt_OrTheWadingsOwn()
        {
            Config c = T.Config;
            Assert.That(Jump.WadeFactor(c, null), Is.EqualTo(1));
            Assert.That(Jump.WadeFactor(c, new FakeJumpFighter()), Is.EqualTo(1));
            Assert.That(Jump.WadeFactor(c, new FakeJumpFighter { Wading = new FakeWading() }), Is.EqualTo(c.World.Jump.Wade));
            Assert.That(Jump.WadeFactor(c, new FakeJumpFighter { Wading = new FakeWading { Jump = 0.3 } }), Is.EqualTo(0.3));
        }
    }
}
