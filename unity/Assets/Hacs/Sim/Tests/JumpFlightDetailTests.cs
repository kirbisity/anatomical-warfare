using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// SRC-1 (PARITY D49 draft): a man in a jump's flight is not a pose. In a fight of tier 4 (more than WORLD.tiers.coarse = 32 men) a
    /// standing man with no enemy within WORLD.tiers.engageRange is a proxy (IntentFns.ChooseDetail, physics.js:5956); a man who jumps
    /// there was a proxy again the step after take-off, and poseProxy eased his hips to the stance JumpStance sets from the hips themselves
    /// (lift = y - desired + tuck): the hips rose ~3.2 m/s with no gravity until `jump.t > 3` ended the flight 6 m up (legion, seed 1,
    /// step 1897: man 9, the same in the JS at 515af919). The fix (ChooseDetail keeps a man whose `Jump` is set in Full) makes the first
    /// test pass; the second shows the fixed branch's behaviour already, through KeepFull (the hook ChooseDetail reads).
    /// </summary>
    public class JumpFlightDetailTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        /// <summary>36 men in two lines far apart: tier 4, nobody within 3 m of an enemy, so each standing man is a proxy. Man 0 jumps.</summary>
        private static World BigFight()
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 36; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = i % 2 == 0 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 120, HalfZ = 120 } });
            for (int i = 0; i < world.Fighters.Count; i++) Engine.Sim.PlaceFighter(world.Fighters[i], (i % 2 == 0 ? -50 : 50) + (i % 3) * 6, (i / 2 - 9) * 10);
            return world;
        }

        /// <summary>The highest his hips go in 3.2 s from the take-off, and the second his jump was over (-1: not by then).</summary>
        private static void Jump(bool keepJumper, out double top, out double over)
        {
            World world = BigFight();
            Fighter man = world.Fighters[0];
            for (int i = 0; i < 30; i++) Engine.Sim.Step(world, 1.0 / 60);
            Assert.That(IntentFns.FightTier(world), Is.EqualTo(4), "a fight of tier 4");
            Assert.That(Feet.StartJump(world, man), Is.True, "he jumps");
            top = 0;
            over = -1;
            for (int i = 0; i < 192; i++)
            {
                if (keepJumper)
                {
                    world.KeepFull = new OrderedSet<double>();
                    foreach (Fighter f in world.Fighters) if (f.Jump != null) world.KeepFull.Add(f.Id);
                }
                Engine.Sim.Step(world, 1.0 / 60);
                if (man.X[P.Pelvis * 3 + 1] > top) top = man.X[P.Pelvis * 3 + 1];
                if (over < 0 && man.Jump == null) over = (i + 1) / 60.0;
            }
        }

        [Test, Ignore("SRC-1: fails until IntentFns.ChooseDetail keeps a man in a jump in Full (PARITY D49); remove this attribute with the fix")]
        public void AManInAJumpIsNotPosedHisFlightIsTheBodysOwn()
        {
            Jump(false, out double top, out double over);
            Assert.That(top, Is.LessThan(2.0), "his hips went up to " + top + " m");
            Assert.That(over, Is.GreaterThan(0).And.LessThan(2.0), "his jump was over at " + over + " s");
        }

        [Test]
        public void KeptInFullTheSameJumpIsUnderTwoMetresAndOverWithinTwoSeconds()
        {
            Jump(true, out double top, out double over);
            Assert.That(top, Is.LessThan(2.0), "his hips went up to " + top + " m");
            Assert.That(over, Is.GreaterThan(0).And.LessThan(2.0), "his jump was over at " + over + " s");
        }
    }
}
