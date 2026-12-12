// The source's own tests of slice C7.5a's modules (rising.js, diveroll.js, grappling.js, quadruped.js, afflictions.js), ported with
// their cases and assertions, where they can run without what is not ported yet. The rest build a world (physics.js createWorld,
// C7.1) and fight it (advance/step) or run another module, so they wait for those slices:
//   test/riseandrun.test.js (night-r2 515af919's lines) :27, :102, :130, :145, :155 (tools/getting-up.js riseAlone, tools/gait.js runTrial:
//     createWorld, advance); :122's second half (riseMargins of a knight in harness and out of it: createWorld; riseMargins also reaches
//     limbShares, C7.2). night-r2's three: :52 (the starving rise: riseAlone of levelPreset('pyFather') and levelPreset('pyDaughter'),
//     levelmode/presets.js LEVEL_PRESETS, the owner's fighter codes, which the port does not hold: HacsPack's NoTableYet); :65's daughter
//     half (her shoved falls, her break speed, her side of "one rule for every body": levelPreset('pyDaughter')), its sumo and average man
//     below; :93 (riseAlone of levelPreset('demonOdachi') and levelPreset('forger') against the times main 37c54d48 measured).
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
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);

        /// <summary>
        /// test/riseandrun.test.js:122 'getting up: each stage is slower the nearer the limbs are to their limit, and armour is weight
        /// to lift': its stagePace assertions (the knight's riseMargins wait for createWorld).
        /// </summary>
        [Test]
        public void GettingUpEachStageIsSlowerTheNearerTheLimbsAreToTheirLimit()
        {
            Assert.That(Rising.StagePace(T, 3), Is.EqualTo(1));
            Assert.That(Rising.StagePace(T, 1.2) > Rising.StagePace(T, 1.4) && Rising.StagePace(T, 1.4) > 1, Is.True);
        }

        /// <summary>
        /// test/riseandrun.test.js:65 'a fall breaks an arm by the load behind the landing, not its speed alone: a 30 kg body's elbows hold
        /// where a heavy man's would give' (night-r2): its sumo and its average man, each made by createWorld([inputs, PRESETS.light],
        /// { seed: 1 }) (one man a side: whoever leads it, kitLevel picks him): the sumo's break speed (physics.js landingBreakSpeed) under
        /// three quarters of his bone's alone and over 6 m/s, and the rule one for both, to 1e-9 (the speed over the bone, times the root
        /// of the mass). The daughter's half waits for levelPreset('pyDaughter') (the header).
        /// </summary>
        [Test]
        public void AFallBreaksAnArmByTheLoadBehindTheLanding()
        {
            (double Speed, double Bone, double Kg) BreaksAt(string preset)
            {
                var entries = new System.Collections.Generic.List<WorldEntry> { new WorldEntry { Inputs = Hacs.Sim.Body.BodyInputsClone.Of(T.Body.Presets[preset]) }, new WorldEntry { Inputs = Hacs.Sim.Body.BodyInputsClone.Of(T.Body.Presets["light"]) } };
                Fighter man = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 })).Fighters[0];
                return (GroundContact.LandingBreakSpeed(T, man), System.Math.Max(0.4, man.Body.Bone.Impact), man.Body.MassKg.Value);
            }
            var sumo = BreaksAt("sumo");
            var average = BreaksAt("passive");
            Assert.That(sumo.Speed < T.Config.World.Impact.FractureSpeed * sumo.Bone * 0.75 && sumo.Speed > 6, Is.True, "the sumo's " + sumo.Speed + " m/s");
            double PerBone((double Speed, double Bone, double Kg) body) => (body.Speed / body.Bone) * System.Math.Sqrt(body.Kg);
            Assert.That(System.Math.Abs(PerBone(sumo) / PerBone(average) - 1) < 1e-9, Is.True, "one rule for every body (the sumo's and the average man's)");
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
