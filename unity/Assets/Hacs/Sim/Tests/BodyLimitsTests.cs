using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Shape;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man's limbs stay out of his own trunk and his joints within their ranges, whatever state he is in (Body/BodyVolume.cs, Body/Anatomy.cs,
    /// Solver.KeepLimbsOutOfTrunk, Pose's ArmClearOfTrunk; measured by Physics/BodyFaults.cs). The owner's still, 2026-12-23: a Ming officer's right
    /// upper arm in his ribs, the forearm out of the far side of his chest, both hands on a pole.
    /// </summary>
    public class BodyLimitsTests
    {
        private static World Duel(string scene, int seed, out ControlPlay play, out SimHost sim) => BodyDumpBench.Started(scene, seed, out play, out sim);

        // A point of the trunk's own measure, in the world.
        private static void Put(Fighter man, in SpineFrame f, int index, double u, double across, double fore, double[] into = null)
        {
            f.Outward(u, across, fore, out double x, out double y, out double z);
            double[] to = into ?? man.X;
            to[index * 3] = f.Px + f.Ux * u * f.Length + x;
            to[index * 3 + 1] = f.Py + f.Uy * u * f.Length + y;
            to[index * 3 + 2] = f.Pz + f.Uz * u * f.Length + z;
        }

        private static Fighter Standing(out World world)
        {
            world = Duel("mingDangpa:mingEliteInfantry", 1, out _, out _);
            return world.Fighters[0];
        }

        [Test]
        public void AForearmThroughTheRibsIsSeenThoughBothItsEndsAreClear()
        {
            Fighter man = Standing(out World world);
            Assert.That(SpineFrame.From(man.X, out SpineFrame f));
            BodyVolume volume = BodyVolume.Of(man.Body);
            volume.Section(0.5, true, out double wide, out double deep);
            // The right elbow behind his back, the right hand before his chest on his left: the owner's still.
            Put(man, f, P.RElbow, 0.5, -wide * 0.6, -(deep + 0.12));
            Put(man, f, P.RHand, 0.5, wide * 0.6, deep + 0.12);
            Assert.That(BodyFaults.Measure(world, man, out BodyFault fault));
            Assert.That(fault.ArmInTrunk, Is.GreaterThan(0.08), "the forearm's skin is deep under the trunk's");
            // (what the old test asked of each end: outside a round tube of the trunk's muscle and half an arm)
            double round = man.Body.Segments["trunk"].MuscleRadius + 0.5 * man.Body.Segments["lUpperArm"].SkinRadius;
            foreach (int end in new[] { P.RElbow, P.RHand })
            {
                f.Local(man.X[end * 3], man.X[end * 3 + 1], man.X[end * 3 + 2], out _, out double across, out double fore);
                Assert.That(Math.Sqrt(across * across + fore * fore), Is.GreaterThan(round), "each end alone is clear: points saw nothing");
            }
        }

        [Test]
        public void ABoneInTheTrunkIsPutOutAtOnce_OnTheSideItCameFrom_AndNoSpeedIsMade()
        {
            Fighter man = Standing(out World world);
            Assert.That(SpineFrame.From(man.X, out SpineFrame f));
            BodyVolume volume = BodyVolume.Of(man.Body);
            volume.Section(0.45, true, out double wide, out double deep);
            // Before: the right forearm across the belly, in front and clear. Now: come through to behind the spine in one substep.
            Array.Copy(man.X, man.Prev, man.X.Length);
            double clear = deep + volume.Forearm + 0.03;
            Put(man, f, P.RElbow, 0.45, -(wide + 0.1), clear, man.Prev);
            Put(man, f, P.RHand, 0.45, wide * 0.5, clear, man.Prev);
            Put(man, f, P.RElbow, 0.45, -(wide + 0.1), -0.02);
            Put(man, f, P.RHand, 0.45, wide * 0.5, -0.02);
            double[] momentum = Momentum(man);
            double energy = Energy(man);
            Solver.KeepLimbsOutOfTrunk(man);
            Assert.That(BodyFaults.Measure(world, man, out BodyFault fault));
            Assert.That(fault.ArmInTrunk, Is.LessThan(0.012), "out in one substep (the upper arm and the forearm share the elbow: a little may be left for the next)");
            Assert.That(SpineFrame.From(man.X, out SpineFrame after));
            after.Local((man.X[P.RElbow * 3] + man.X[P.RHand * 3]) / 2, (man.X[P.RElbow * 3 + 1] + man.X[P.RHand * 3 + 1]) / 2, (man.X[P.RElbow * 3 + 2] + man.X[P.RHand * 3 + 2]) / 2, out _, out _, out double fore);
            Assert.That(fore, Is.GreaterThan(0), "before him, where it came from: not out of his back");
            double[] now = Momentum(man);
            for (int axis = 0; axis < 3; axis++) Assert.That(now[axis], Is.EqualTo(momentum[axis]).Within(1e-9), "the bone and the trunk are moved against each other: his momentum is his");
            Assert.That(Energy(man), Is.LessThanOrEqualTo(energy + 1e-12), "a contact only takes speed away");
        }

        [Test]
        public void AClearBodyIsLeftAlone()
        {
            Fighter man = Standing(out _);
            // (Without his helmet, which his guard may lie against by a tenth of a millimetre: Body/HeadPiece.cs.)
            BodyVolume.Of(man.Body).Piece = null;
            double[] x = (double[])man.X.Clone(), prev = (double[])man.Prev.Clone();
            Solver.KeepLimbsOutOfTrunk(man);
            Assert.That(man.X, Is.EqualTo(x));
            Assert.That(man.Prev, Is.EqualTo(prev));
        }

        // How far (m) the chest's section reaches under a flat floor at 0 (the duel's).
        private static double ChestUnderFloor(Fighter man)
        {
            BodyVolume volume = BodyVolume.Of(man.Body);
            if (!SpineFrame.From(man.X, out SpineFrame f)) return 0;
            const double u = 0.66;
            volume.Section(u, false, out double wide, out double deep);
            f.Outward(u, 1, 0, out _, out double leftDown, out _);
            f.Outward(u, 0, 1, out _, out double foreDown, out _);
            double centre = f.Py + f.Uy * u * f.Length;
            return Math.Sqrt(wide * wide * leftDown * leftDown + deep * deep * foreDown * foreDown) - centre;
        }

        private static double[] Momentum(Fighter man)
        {
            var sum = new double[3];
            for (int i = 0; i < P.Count; i++) for (int axis = 0; axis < 3; axis++) sum[axis] += (man.X[i * 3 + axis] - man.Prev[i * 3 + axis]) / man.InvMass[i];
            return sum;
        }

        private static double Energy(Fighter man)
        {
            double sum = 0;
            for (int i = 0; i < P.Count; i++) for (int axis = 0; axis < 3; axis++) sum += Math.Pow(man.X[i * 3 + axis] - man.Prev[i * 3 + axis], 2) / man.InvMass[i];
            return sum;
        }

        [Test]
        public void TheTrunkTheSolverHoldsIsTheTrunkThatIsDrawn()
        {
            // The engine may not name the game's shape (the levels' rule), so its section is made from the body's own numbers: held here to the drawn one.
            foreach (string scene in new[] { "mingDangpa:mingEliteInfantry", "sumo:taichi", "plate:tosei" })
            {
                World world = Duel(scene, 1, out _, out _);
                foreach (Fighter man in world.Fighters)
                {
                    BodyVolume volume = BodyVolume.Of(man.Body);
                    ShapeBody shape = HrplBody.ShapeOf(man.Body);
                    ShapeSegment trunk = shape.Segment("trunk");
                    double R = trunk.MuscleRadius, fat = Math.Max(0, trunk.SkinRadius - R);
                    double hipHalf = shape.Length("hipSpan") / 2 + shape.Segment("lThigh").MuscleRadius * 0.85, neckR = shape.Length("headRadius") * (0.44 + 0.12 * shape.NeckIndex);
                    TrunkProfiles drawn = Sculpt.TrunkProfilesOf(shape, Sculpt.Traits(shape), R, neckR, hipHalf, Sculpt.RulesProfile);
                    foreach (double u in new[] { 0.05, 0.2, 0.3, 0.45, 0.6, 0.7, 0.8 })
                    {
                        volume.Section(u, false, out double wide, out double deep);
                        string where = scene + " man " + man.Id + " at " + u;
                        Assert.That(wide - volume.Worn, Is.EqualTo(drawn.LeanWidth(u) + fat * drawn.FatWidth(u)).Within(0.025), where + ": half width");
                        Assert.That(deep - volume.Worn, Is.EqualTo(drawn.LeanDepth(u) + fat * drawn.FatDepth(u)).Within(0.025), where + ": half depth");
                    }
                }
            }
        }

        [Test]
        public void ADuelWithPolesKeepsArmsOutOfTrunks_StandingAndLying()
        {
            // The owner's case: two-handed poles. Thresholds are the measure's own, with room: a share of man-samples, not a result of the fight.
            long standing = 0, standingDeep = 0, lying = 0, lyingDeep = 0, folded = 0, sunk = 0;
            foreach (int seed in new[] { 1, 2 })
            {
                World world = Duel("mingDangpa:mingEliteInfantry", seed, out ControlPlay play, out SimHost sim);
                for (int step = 0; step < 60 * 40; step++)
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    if (step % 6 != 0) continue;
                    foreach (Fighter man in world.Fighters)
                    {
                        if (!BodyFaults.Measure(world, man, out BodyFault fault)) continue;
                        if (man.State == FighterStates.Up) { standing++; if (fault.ArmInTrunk > 0.03) standingDeep++; }
                        else if (Solver.IsLimp(man)) { lying++; if (fault.ArmInTrunk > 0.03 || fault.LegInTrunk > 0.03) lyingDeep++; if (fault.ElbowFold > 0.1 || fault.KneeFold > 0.1) folded++; if (ChestUnderFloor(man) > 0.01) sunk++; }
                    }
                }
            }
            Assert.That(standing, Is.GreaterThan(300));
            Assert.That(standingDeep / (double)standing, Is.LessThan(0.01), "standing: an arm over 3 cm in the trunk, of " + standing);
            if (lying > 50)
            {
                Assert.That(lyingDeep / (double)lying, Is.LessThan(0.03), "lying: a limb over 3 cm in the trunk, of " + lying);
                Assert.That(folded / (double)lying, Is.LessThan(0.03), "lying: an elbow or knee folded past what it folds, of " + lying);
                Assert.That(sunk / (double)lying, Is.LessThan(0.03), "lying: his chest over 1 cm under the floor (the trunk lies on it by its own shape), of " + lying);
            }
        }
    }
}
