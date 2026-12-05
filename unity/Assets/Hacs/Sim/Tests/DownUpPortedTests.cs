// The source's own tests of slice C7.5a's modules (rising.js, diveroll.js, grappling.js, quadruped.js, afflictions.js), ported with
// their cases and assertions, where they can run without what is not ported yet. The rest build a world (physics.js createWorld,
// C7.1) and fight it (advance/step) or run another module, so they wait for those slices:
//   test/riseandrun.test.js:26, :51, :79, :94, :104 (tools/getting-up.js riseAlone, tools/gait.js runTrial: createWorld, advance);
//     :71's second half (riseMargins of a knight in harness and out of it: createWorld; riseMargins also reaches limbShares, C7.2).
//   test/diveroll.test.js:11, :26, :38, :52 (createWorld, advance; diveRollOutlook reaches limbShares, C7.2).
//   test/pins.test.js:8, :15, :22, :42, :59 (createWorld, fought out).
//   test/quadruped.test.js:20 (createWorld's bodies: buildBody is not ported), :33, :53 (advance, startDisplay); :74 is apebody.js.
//   test/afflictions.test.js:47, :58, :70, :77, :85, :91 (createWorld, heat.js stepHeat, audio/log.js readSounds); :99 water.js,
//     :108 audio/cries.js, :116 afflictview.js are other modules'.
// What they check of this slice's functions is in the golden (DownUpGoldenTests) on the probe records' fighters meanwhile.
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class DownUpPortedTests
    {
        private static readonly Tables T = Hacs.Sim.Engine.Tables.Load(name => SimFiles.Read("Data", name));

        /// <summary>
        /// test/riseandrun.test.js:71 'getting up: each stage is slower the nearer the limbs are to their limit, and armour is weight
        /// to lift': its stagePace assertions (the knight's riseMargins wait for createWorld).
        /// </summary>
        [Test]
        public void GettingUpEachStageIsSlowerTheNearerTheLimbsAreToTheirLimit()
        {
            Assert.That(Rising.StagePace(T, 3), Is.EqualTo(1));
            Assert.That(Rising.StagePace(T, 1.2) > Rising.StagePace(T, 1.4) && Rising.StagePace(T, 1.4) > 1, Is.True);
        }

        /// <summary>
        /// test/quadruped.test.js:67 'the bite is the jaws' own: a silverback bites at ~2.5 kN, a man fighting in its style has no
        /// canines to bite with'. The test's duel(PRESETS.gorilla, { ...PRESETS.heavy, style: 'gorilla' }) is createWorld's (not
        /// ported); biteOf reads only the fighter's style and body.inputs, which createFighter takes from the inputs (physics.js:159,
        /// :179; body.js:1118): here the presets' own.
        /// </summary>
        [Test]
        public void TheBiteIsTheJawsOwn()
        {
            var ape = new Fighter { Style = "gorilla", Body = new BodyModel { Inputs = T.Body.Presets["gorilla"] } };
            var man = new Fighter { Style = "gorilla", Body = new BodyModel { Inputs = T.Body.Presets["heavy"] } };
            Assert.That(Grappling.BiteOf(T, ape).ForceN, Is.EqualTo(2500));
            Assert.That(Grappling.BiteOf(T, man), Is.Null);
        }
    }
}
