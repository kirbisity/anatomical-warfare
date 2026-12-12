// The source's own tests that wait on levelmode/presets.js levelPreset (slice B3-T: LevelPresets.Preset), ported with their cases and
// assertions:
//   test/riseandrun.test.js:65 (night-r2 515af919) 'a fall breaks an arm by the load behind the landing, not its speed alone': its daughter's
//     half (her shoved falls, her break speed, her side of "one rule for every body"). Its sumo and average man are DownUpPortedTests'
//     AFallBreaksAnArmByTheLoadBehindTheLanding; the average man is made here again as the source's assertion pairs her with him.
// Not here: riseandrun.test.js:52 and :93 (riseAlone, tools/getting-up.js, which the port does not hold).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class LevelPresetPortedTests
    {
        private static readonly Tables T = Hacs.Sim.Engine.Tables.Load(name => SimFiles.Read("Data", name));

        private static readonly WorldContent HacsContent = WorldContent.Load(T);

        /// <summary>
        /// createWorld([inputs, PRESETS.light], { seed }), with createWorld's content as the JS's imports it (armycost.js:253 kitLevel, which
        /// sidegeneral.js defaultGeneralIndex asks of each side's men; env/config.js PLACE_ENV): WorldContent.Given.
        /// </summary>
        private static World Duel(BodyInputs inputs, uint seed)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = inputs }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]) } };
            return Engine.Sim.CreateWorld(T, entries, HacsContent.Given(new WorldOptions { Seed = seed }));
        }

        /// <summary>
        /// test/riseandrun.test.js:65 'a fall breaks an arm by the load behind the landing, not its speed alone: a 30 kg body's elbows hold
        /// where a heavy man's would give': the daughter's falls that broke both her elbows before (riseAlone's shove, seeds 1 and 3) now hold;
        /// her break speed over 4.6 m/s; and her break speed over her bone, times the root of her mass, the average man's to 1e-9.
        /// </summary>
        [Test]
        public void AFallBreaksAnArmByTheLoadBehindTheLandingTheDaughtersHalf()
        {
            foreach (int seed in new[] { 1, 3 }) // js-for-of
            {
                World world = Duel(LevelPresets.Preset(T, "pyDaughter"), (uint)(700 + seed));
                Fighter her = world.Fighters[0];
                Engine.Sim.PlaceFighter(world.Fighters[1], 4);
                Engine.Sim.Advance(world, 0.5);
                double mass = 0;
                foreach (double part in her.Body.Masses) mass += part; // js-for-of
                Knocks.DeliverImpulse(T, new Impulse
                {
                    Fighter = her,
                    Shares = new List<double[]> { new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 0.5 }, new double[] { P.RShoulder, 0.5 }, new double[] { P.Pelvis, 0.3 } },
                    Direction = new[] { JsMath.Cos(seed * 2.4), 0.1, JsMath.Sin(seed * 2.4) },
                    ImpulseValue = mass * 3.5,
                });
                Engine.Sim.Advance(world, 3);
                bool fell = false;
                foreach (SimEvent e in world.Events) if (e.Kind == "fell" && e.Fighter == her.Id) fell = true; // js-for-of
                Assert.That(fell, Is.True, "she fell");
                Assert.That(her.Broken, Is.Empty, "seed " + seed + ": her elbows hold");
            }
            (double Speed, double Bone, double Kg) BreaksAt(BodyInputs inputs)
            {
                Fighter man = Duel(inputs, 1).Fighters[0];
                return (GroundContact.LandingBreakSpeed(T, man), System.Math.Max(0.4, man.Body.Bone.Impact), man.Body.MassKg.Value);
            }
            var daughter = BreaksAt(LevelPresets.Preset(T, "pyDaughter"));
            Assert.That(daughter.Speed > 4.6, Is.True, "the daughter's " + daughter.Speed + " m/s");
            var average = BreaksAt(BodyInputsClone.Of(T.Body.Presets["passive"]));
            double PerBone((double Speed, double Bone, double Kg) body) => (body.Speed / body.Bone) * System.Math.Sqrt(body.Kg);
            Assert.That(System.Math.Abs(PerBone(daughter) / PerBone(average) - 1) < 1e-9, Is.True, "one rule for every body (the daughter's and the average man's)");
        }
    }
}
