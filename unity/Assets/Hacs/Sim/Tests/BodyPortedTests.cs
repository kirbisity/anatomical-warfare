using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The repo's own tests of buildBody, normaliseInputs and desiredPose (C6b.3) that need nothing more than what is ported, with their cases,
    /// assertions and tolerances:
    ///   test/aging.test.js :16, :27, :37, :59 whole and the pure half of :44 (its createWorld half is C7's);
    ///   test/physiology.test.js :49, :60 (deferred by C4a for buildBody); test/specials.test.js :10, :25; test/beasts.test.js :19;
    ///   test/futureunits.test.js :14, :30; test/helmet.test.js :7; test/outfits.test.js :33 (deferred by C6b.2); test/tournament.test.js :67;
    ///   test/loadout.test.js :15 (deferred by C6b.1 and C6b.2: here through buildBody and normaliseInputs themselves);
    ///   test/deflectreward.test.js :41; test/sim.test.js :23, :38; test/stancefit.test.js :29 (deferred by C4b for desiredPose).
    /// Not ported: the rest of those files, which need createWorld, advance, throwPunch, thinkAll (C7, C8) or tools/physiology.js; sim.test.js
    /// :52's fighterFile (body.js:1377: not ported, nothing in the simulation calls it); runcorner.test.js :218's unleaned (a world's run).
    /// `{ ...PRESETS.x, k: v }` is BodyInputs.JsWith (a shallow copy; structuredClone's deep one is the same here: buildBody writes only into
    /// its own normalised copy).
    /// </summary>
    public class BodyPortedTests
    {
        private static Tables T => BodyFixture.T;
        private static Moves M => BodyFixture.M;

        private static BodyModel Build(BodyInputs raw) => BodyFixture.Build(raw);
        private static BodyInputs Preset(string key) => T.Body.Presets[key];
        private static BodyInputs With(BodyInputs a, params (string Key, object Value)[] changes) => BodyInputs.JsWith(a, changes);
        private static BodyOutfit Kit(string kind, double design) => BodyOutfit.JsLiteral(("kind", kind), ("design", design));
        private static Handling HandlingOf(BodyModel body, string weapon) => HandlingFns.HandlingOf(new HandlingTable(), body, HandlingSpec.Of(T.Weapons.Weapons[weapon]));

        // ---- test/aging.test.js --------------------------------------------------------------------------------------------------------------

        /// <summary>bodyAt(age, { sex, exercise, bodyFat }): a body of this age, sex and training at a set body fat (calories found to hold it).</summary>
        private static BodyModel BodyAt(double age, string sex = "male", double exercise = 0.5, double? bodyFat = null)
        {
            BodyInputs inputs = With(Preset("contender") ?? Preset("heavy"), ("sex", sex), ("age", age), ("exercise", exercise), ("bodyFat", bodyFat ?? (sex == "male" ? 0.16 : 0.24)));
            inputs.JsDelete("calories");
            return Build(inputs);
        }

        private static double Strength(BodyModel body) => body.StrikeForce[P.RHand];

        [Test]
        public void StrengthOverALifetimePeaksAt25To30ThenTheBenchmarksSedentaryAgainstTrained()
        {
            var cases = new[] { (0.1, new[] { 0.85, 0.9 }, new[] { 0.6, 0.7 }, new[] { 0.25, 0.4 }), (0.9, new[] { 0.95, 1.0 }, new[] { 0.8, 0.86 }, new[] { 0.55, 0.7 }) };
            for (int c = 0; c < cases.Length; c++)
            {
                (double exercise, double[] at50, double[] at70, double[] at90) = cases[c];
                double peak = Strength(BodyAt(30, exercise: exercise));
                double Share(double age) => Strength(BodyAt(age, exercise: exercise)) / peak;
                Assert.That(Share(18) < 0.95 && Share(25) > 0.98, Is.True, "exercise " + exercise + ": still growing at 18");
                var bands = new[] { (50.0, at50), (70.0, at70), (90.0, at90) };
                for (int b = 0; b < bands.Length; b++)
                {
                    (double age, double[] band) = bands[b];
                    Assert.That(Share(age) > band[0] - 0.02 && Share(age) < band[1] + 0.02, Is.True, "exercise " + exercise + ", age " + age + ": " + Share(age) + " of peak");
                }
            }
        }

        [Test]
        public void BoneAWomanLosesItFastAtMenopauseAManSlowlyStarvingAgesTheBodyEarlyFatWearsTheJoints()
        {
            double Drop(string sex, double from, double to) => BodyAt(from, sex).TScore.Value - BodyAt(to, sex).TScore.Value;
            Assert.That(Drop("female", 48, 58) > 2 * Drop("male", 48, 58), Is.True, "menopause");
            BodyModel fed = BodyAt(40, bodyFat: 0.16);
            BodyModel starved = BodyAt(40, bodyFat: 0.04);
            Assert.That(Strength(starved) / starved.MuscleKg.Value < Strength(fed) / fed.MuscleKg.Value, Is.True, "starved muscle is weaker per kilo");
            Assert.That(BodyAt(50, bodyFat: 0.42).Joints < BodyAt(50, bodyFat: 0.18).Joints, Is.True, "obesity wears the joints");
            Assert.That(BodyAt(85, exercise: 0.1).Stoop > BodyAt(40).Stoop, Is.True, "the old back stoops");
        }

        [Test]
        public void OldAgeSlowsTheBodyTheHandsAndTheStep()
        {
            BodyModel young = BodyAt(28);
            BodyModel old = BodyAt(85, exercise: 0.2);
            Assert.That(old.TopSpeed[P.RHand] < young.TopSpeed[P.RHand] * 0.85, Is.True, "hands slower");
            Assert.That(old.Joints < 0.7, Is.True, "joints worn (" + old.Joints + ")");
        }

        [Test]
        public void HandlingAWeaponIsStrengthAFrailBodyCannotWieldTheKanaboOrDrawAWarBowAStrongOneSwingsItFaster()
        {
            BodyModel frail = BodyAt(90, "female", 0.1);
            Assert.That(HandlingOf(frail, "kanabo").CanHold, Is.False, "the kanabo is too heavy for her");
            Assert.That(HandlingOf(frail, "bow").CanHold, Is.False, "she cannot draw the bow half way");
            Assert.That(HandlingOf(frail, "knife").CanHold, Is.True, "a knife she can hold");
            BodyModel strong = Build(Preset("kanabo"));
            BodyModel weak = Build(With(Preset("revolver"), ("exercise", 0.1)));
            Assert.That(HandlingOf(strong, "kanabo").Speed > 1.1 && HandlingOf(weak, "kanabo").Speed < 0.8, Is.True, "a heavy club: brisk in strong hands, slow in weak");
            Assert.That(Math.Abs(HandlingOf(strong, "knife").Speed - HandlingOf(weak, "knife").Speed) < 0.1, Is.True, "a knife: much the same in any hand");
            // (The source's last three lines, a world given the kanabo to wield, are createWorld's: C7.)
        }

        [Test]
        public void ABowTooHeavyForAManIsDrawnOnlyPartWayTheArrowFliesSlowerAndTheDrawTakesLonger()
        {
            BodyModel weaker = Build(With(Preset("revolver"), ("age", 70.0), ("exercise", 0.3)));
            BodyModel archer = Build(Preset("bow"));
            Handling partial = HandlingOf(weaker, "bow");
            Handling full = HandlingOf(archer, "bow");
            Assert.That(partial.Draw < 1 && partial.Draw >= 0.5, Is.True, "she draws the plain bow " + partial.Draw);
            Assert.That(full.Draw, Is.EqualTo(1), "the archer draws his own bow full");
            Assert.That(partial.DrawTime > full.DrawTime, Is.True, "and slower");
        }

        // ---- test/physiology.test.js -----------------------------------------------------------------------------------------------------------

        private static BodyInputs Base() => BodyInputs.JsLiteral(("sex", "male"), ("heightCm", 180.0), ("frame", "medium"), ("age", 28.0));

        [Test]
        public void TheCalorieSliderSpansBmi10To100AndNothingSettlesOutsideIt()
        {
            PhysiologyTable physiology = T.LeafBody.Physiology;
            foreach (string sex in new[] { "male", "female" }) // js-for-of
            {
                BodyInputs inputs = With(Base(), ("sex", sex), ("exercise", 0.3));
                double[] range = Physiology.CalorieRange(T, inputs, T.Body.Frames["medium"].Lean);
                double low = range[0], high = range[1];
                double Bmi(double calories) => Build(With(inputs, ("calories", calories))).Composition.Bmi;
                Assert.That(Math.Abs(Bmi(low) - physiology.Bmi.Min) < 0.3, Is.True, sex + " lowest BMI " + Bmi(low));
                Assert.That(Math.Abs(Bmi(high) - physiology.Bmi.Max) < 2, Is.True, sex + " highest BMI " + Bmi(high));
                Assert.That(Bmi(low * 0.5) >= physiology.Bmi.Min - 0.01 && Bmi(high * 2) <= physiology.Bmi.Max + 0.01, Is.True, "clamped beyond the ends");
            }
        }

        [Test]
        public void TheExtremesStillBuildABodyThePhysicsCanRun()
        {
            foreach (string sex in new[] { "male", "female" }) // js-for-of
            {
                BodyInputs inputs = With(Base(), ("sex", sex), ("exercise", 0.3));
                double[] range = Physiology.CalorieRange(T, inputs, T.Body.Frames["medium"].Lean);
                for (int c = 0; c < range.Length; c++)
                {
                    BodyModel body = Build(With(inputs, ("calories", range[c])));
                    for (int m = 0; m < body.Masses.Length; m++)
                        Assert.That(!double.IsNaN(body.Masses[m]) && !double.IsInfinity(body.Masses[m]) && body.Masses[m] > 0, Is.True, sex + " at " + range[c] + " kcal");
                    Assert.That(body.MuscleKg > 0 && body.FatKg > 0, Is.True);
                }
            }
        }

        // ---- test/specials.test.js -------------------------------------------------------------------------------------------------------------

        [Test]
        public void AFixedBuildIsItsGivenMassFedOrNotTheRobotsAndTheGorilla()
        {
            Assert.That(Js.Round(Build(Preset("humanoid")).MassKg.Value), Is.EqualTo(70));
            Assert.That(Js.Round(Build(Preset("combatBot")).MassKg.Value), Is.EqualTo(152));
            Assert.That(Js.Round(Build(With(Preset("humanoid"), ("calories", 1200.0))).MassKg.Value), Is.EqualTo(70), "no diet moves it");
            BodyModel gorilla = Build(Preset("gorilla"));
            Assert.That(Js.Round(gorilla.MassKg.Value), Is.EqualTo(230));
            Assert.That(gorilla.HeightM, Is.EqualTo(1.8));
            BodyModel heavy = Build(Preset("heavy"));
            Assert.That(gorilla.Reach > heavy.Reach, Is.True, "an ape reaches further than a heavyweight");
            Assert.That(gorilla.StrikeForce[7] > 2.5 * heavy.StrikeForce[7], Is.True, "and hits far harder");
            double man = Build(Preset("street")).StrikeForce[7];
            Assert.That(gorilla.StrikeForce[7] > 5 * man && gorilla.StrikeForce[7] < 7 * man, Is.True, "about six times an ordinary man in the arms");
            double bot = Build(Preset("combatBot")).StrikeForce[7];
            Assert.That(bot > 1.5 * heavy.StrikeForce[7], Is.True, "the combat bot's actuators: past a heavyweight's arms");
        }

        [Test]
        public void TheRobotsAreRigidNoFleshToGiveAnywhere()
        {
            foreach (string key in new[] { "humanoid", "combatBot" }) // js-for-of
            {
                foreach (KeyValuePair<string, Segment> segment in Build(Preset(key)).Segments) // js-for-of
                    Assert.That(segment.Value.FleshFirmness, Is.EqualTo(1), key + " " + segment.Key);
            }
        }

        // ---- test/beasts.test.js ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void ThePrimatesAreTheSizeAndWeightGivenAChimpanzeeAboutTwiceAManInTheArmsAndAMacaqueFarWeaker()
        {
            double man = Build(Preset("street")).StrikeForce[P.RHand];
            BodyModel macaque = Build(Preset("macaque")), baboon = Build(Preset("baboon")), chimp = Build(Preset("chimp"));
            Assert.That(new[] { Js.Round(macaque.MassKg.Value), Js.Round(baboon.MassKg.Value), Js.Round(chimp.MassKg.Value) }, Is.EqualTo(new double[] { 9, 30, 55 }));
            Assert.That(macaque.HeightM < 0.65 && chimp.HeightM == 1.2, Is.True);
            Assert.That(chimp.StrikeForce[P.RHand] > 1.8 * man && chimp.StrikeForce[P.RHand] < 2.6 * man, Is.True, "a chimpanzee ~2x a man");
            Assert.That(macaque.StrikeForce[P.RHand] < man, Is.True, "a macaque less than a man");
            // A small brain takes a harder jolt (Holbourn, Ommaya): the smaller, the more.
            Assert.That(macaque.Chin > baboon.Chin && baboon.Chin > chimp.Chin, Is.True);
        }

        // ---- test/futureunits.test.js ----------------------------------------------------------------------------------------------------------

        private static double ForcePerKg(BodyModel body, int joint) => body.MotorForce[joint] / body.MassKg.Value;

        [Test]
        public void TheMiniHumanoidIsTheG1QuickerPerKilogramThanTheH1AndSofterHitting()
        {
            BodyModel g1 = Build(Preset("miniHumanoid"));
            BodyModel h1 = Build(Preset("humanoid"));
            Assert.That(g1.HeightM, Is.EqualTo(1.32));
            Assert.That(g1.MassKg, Is.EqualTo(35));
            Assert.That(g1.FatKg, Is.EqualTo(0));
            Assert.That(g1.Inputs.Build.Rigid, Is.True);
            Assert.That(g1.Gear.Machine, Is.True);
            double knee = g1.MotorForce[P.LKnee] / h1.MotorForce[P.LKnee];
            Assert.That(knee > 0.55 && knee < 0.75, Is.True, "knee " + knee + " of the H-1's");
            Assert.That(ForcePerKg(g1, P.LKnee) > 1.2 * ForcePerKg(h1, P.LKnee), Is.True, "more force per kilogram: quick to start and to rise");
            Assert.That(g1.StrikeForce[P.LHand] < 0.6 * h1.StrikeForce[P.LHand], Is.True, "small arm motors: a soft punch");
            Assert.That(g1.LimbKg.LArm < 0.5 * h1.LimbKg.LArm, Is.True, "little mass behind the arm");
        }

        [Test]
        public void TheExoskeletonIsASoldierInTheArmouredFrameHisOwnBodyTheFramesMassAndMotorsOnTop()
        {
            BodyModel man = Build(With(Preset("exoArmoured"), ("outfit", Kit("casual", 1))));
            BodyModel exo = Build(Preset("exoArmoured"));
            Assert.That(exo.StatureM, Is.EqualTo(1.8));
            Assert.That(Math.Abs(exo.HeightM.Value - 1.8 * 0.99) < 1e-9, Is.True);
            Assert.That(Math.Abs(exo.BodyMassKg.Value - man.BodyMassKg.Value) < 1e-9, Is.True, "the man inside is unchanged");
            Assert.That(Math.Abs(exo.BodyMassKg.Value - 83) < 2, Is.True, "operator " + exo.BodyMassKg + " kg");
            Assert.That(Math.Abs(exo.GearKg.Value - (100 + 35 * 0.55) * exo.BodyMassKg.Value / 83) < 1e-6, Is.True, "frame " + exo.GearKg + " kg");
            Assert.That(exo.Gear.Machine, Is.False, "a man inside: he fears and bleeds");
            Assert.That(Math.Abs(exo.MotorForce[P.LKnee] - 2.4 * man.MotorForce[P.LKnee]) < 1e-6, Is.True);
            Assert.That(Math.Abs(exo.StrikeForce[P.RHand] - 4 * man.StrikeForce[P.RHand]) < 1e-6, Is.True);
            Assert.That(exo.LimbKg.RArm > 2 * man.LimbKg.RArm, Is.True, "the frame's steel arm is behind his blows");
            Assert.That(exo.TopSpeed[P.RHand] < man.TopSpeed[P.RHand], Is.True, "rate-limited joints: slower limbs than the man alone");
            Assert.That(exo.Gear.Protection.Cut > man.Gear.Protection.Cut, Is.True);
        }

        // ---- test/helmet.test.js ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void AHelmetIsPartOfTheHeadABlowMustMoveItsMassOnTheHeadABareHeadUnchanged()
        {
            BodyModel helmeted = Build(Preset("knight"));
            BodyModel bare = Build(With(Preset("knight"), ("outfit", Kit("boxing", 0))));
            Assert.That(helmeted.Gear.Helmet.Mass > 2, Is.True, "the knight wears a helmet of some kilos");
            Assert.That(Math.Abs(helmeted.HeadEffectiveMass.Value - bare.HeadEffectiveMass.Value - helmeted.Gear.Helmet.Mass) < 1e-9, Is.True);
            Assert.That(bare.Gear.Helmet.Mass, Is.EqualTo(0));
            TableMap<HelmetSpec> helmets = T.Outfits.Helmets;
            for (int i = 0; i < helmets.Count; i++)
            {
                HelmetSpec helmet = helmets.ValueAt(i);
                Assert.That(helmet.Padding >= 0 && helmet.Padding <= 1 && helmet.Curve >= 0 && helmet.Curve <= 1 && helmet.Mass >= 0, Is.True, helmets.KeyAt(i));
            }
        }

        // ---- test/outfits.test.js --------------------------------------------------------------------------------------------------------------

        private static BodyInputs Wearing(string preset, string kind) => With(Preset(preset), ("outfit", Kit(kind, 0)));

        [Test]
        public void ArmourIsRealWeightRiotGearAdds11PercentPlate30Point4AndTheManInsideIsTheSameMan()
        {
            BodyModel plain = Build(Wearing("heavy", "casual"));
            BodyModel swat = Build(Wearing("heavy", "swat"));
            BodyModel knight = Build(Wearing("heavy", "knight"));
            Assert.That(Math.Abs(swat.MassKg.Value / plain.MassKg.Value - 1.11) < 0.01, Is.True);
            // (the Gothic harness of about 1480 weighed piece by piece, 12-25: 22.8 kg with its sallet on a man of 75; the web gave every knight 27.5 percent)
            Assert.That(Math.Abs(knight.MassKg.Value / plain.MassKg.Value - 1.304) < 0.01, Is.True);
            Assert.That(knight.BodyMassKg, Is.EqualTo(plain.MassKg));
            double sum = 0;
            for (int i = 0; i < knight.Masses.Length; i++) sum += knight.Masses[i];
            Assert.That(Math.Abs(sum - knight.MassKg.Value - 2 * 0.3) < 1, Is.True, "spread over the particles");
        }

        // ---- test/tournament.test.js -----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheHelmCostsTheManInItAQuarterOfHisSkillAHerosOneTo075AKitsOrHisOwnLikewise()
        {
            Assert.That(Preset("maximilian").Hero, Is.EqualTo(true));
            Assert.That(Build(Preset("maximilian")).Skill, Is.EqualTo(0.75));
            Assert.That(Math.Abs(Build(With(Preset("maximilian"), ("skill", 0.8))).Skill.Value - 0.6) < 1e-9, Is.True);
            Assert.That(Build(With(Preset("maximilian"), ("outfit", Kit("knight", 0)))).Skill, Is.EqualTo(1), "out of it, his own");
            // (A knight's kit trains him to 0.75 since the skill tiers, OUTFITS.knight.skill; it was the ordinary 0.5.)
            Assert.That(Build(Preset("knight")).Skill, Is.EqualTo(T.Outfits.Outfits["knight"].Skill));
        }

        // ---- test/loadout.test.js --------------------------------------------------------------------------------------------------------------

        private static string Second(string preset) => Build(Bodies.NormaliseInputs(T, Preset(preset))).Gear.Sidearm;

        [Test]
        public void TheSecondByTheFirstTheHammerKnightALongswordTheKanaboAndTheOdachiSamuraiAKatanaASwordsmanHisShortBlade()
        {
            Assert.That(Second("warhammer"), Is.EqualTo("longsword"));
            Assert.That(Second("knight"), Is.EqualTo("dagger"));
            Assert.That(Second("kanabo"), Is.EqualTo("katana"));
            Assert.That(Second("odachi"), Is.EqualTo("katana"));
            Assert.That(Second("samurai"), Is.EqualTo("wakizashi"));
            Assert.That(Second("naginata"), Is.EqualTo("katana"));
            Assert.That(Second("longbow"), Is.EqualTo("shortSword"));
            // The ashigaru his wakizashi alone (the katana a samurai's); the Ming garrison man nothing.
            Assert.That(Second("yari"), Is.EqualTo("wakizashi"));
            Assert.That(Array.IndexOf(Loadout.SecondOptions(T, M, Bodies.NormaliseInputs(T, Preset("yari"))), "katana"), Is.LessThan(0));
            Assert.That(Second("mingSpear"), Is.Null);
            // The arena's men carry nothing at the belt.
            Assert.That(Second("maximus"), Is.Null);
        }

        // ---- test/deflectreward.test.js --------------------------------------------------------------------------------------------------------

        [Test]
        public void EverySamuraiWearsTheSakayakiAWomanInTheArmourAndOtherMenKeepTheirOwnHair()
        {
            foreach (string kind in new[] { "samurai", "samuraiTosei", "oyoroi" }) // js-for-of
            {
                Assert.That(Bodies.NormaliseInputs(T, With(Preset("contender"), ("sex", "male"), ("outfit", Kit(kind, 0)))).Look.HairStyle, Is.EqualTo("sakayaki"), kind);
                Assert.That(Bodies.NormaliseInputs(T, With(Preset("contender"), ("sex", "female"), ("outfit", Kit(kind, 0)))).Look.HairStyle, Is.Not.EqualTo("sakayaki"), kind + ": a woman");
            }
            Assert.That(Bodies.NormaliseInputs(T, Preset("kanabo")).Look.HairStyle, Is.EqualTo("sakayaki"));
            Assert.That(Bodies.NormaliseInputs(T, Preset("knight")).Look.HairStyle, Is.Not.EqualTo("sakayaki"));
        }

        // ---- test/sim.test.js ------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheBodyFollowsItsInputsTrainingBuildsMuscleAndForceHeightBuildsReachAgeTakesBoth()
        {
            BodyInputs base_ = BodyInputs.JsLiteral(("sex", "male"), ("heightCm", 180.0), ("frame", "medium"), ("age", 27.0), ("training", 0.5), ("bodyFat", 0.16));
            BodyModel trained = Build(With(base_, ("training", 1.0)));
            BodyModel untrained = Build(With(base_, ("training", 0.0)));
            Assert.That(trained.MuscleKg > untrained.MuscleKg * 1.15, Is.True);
            Assert.That(trained.MotorForce[P.RHand] > untrained.MotorForce[P.RHand], Is.True);
            Assert.That(Build(With(base_, ("heightCm", 195.0))).Reach > Build(With(base_, ("heightCm", 170.0))).Reach + 0.05, Is.True);
            BodyModel old = Build(With(base_, ("age", 55.0)));
            BodyModel young = Build(base_);
            Assert.That(old.MuscleQuality < young.MuscleQuality && old.Chin < young.Chin && old.BoneDensity < young.BoneDensity, Is.True);
            BodyModel fat = Build(With(base_, ("bodyFat", 0.35)));
            Assert.That(fat.FatKg > young.FatKg * 2 && fat.Segments["trunk"].FleshFirmness < young.Segments["trunk"].FleshFirmness, Is.True);
            Assert.That(Build(With(base_, ("frame", "large"))).BoneKg > Build(With(base_, ("frame", "small"))).BoneKg, Is.True);
        }

        [Test]
        public void EveryBodyPartHasBoneInsideMuscleInsideSkinAndTheParticlesCarryTheWholeMass()
        {
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int p = 0; p < presets.Count; p++)
            {
                BodyInputs preset = presets.ValueAt(p);
                BodyModel body = Build(preset);
                for (int s = 0; s < T.Body.Segments.Count; s++)
                {
                    string key = T.Body.Segments.KeyAt(s);
                    Segment segment = body.Segments[key];
                    Assert.That(segment.BoneRadius < segment.MuscleRadius && segment.MuscleRadius <= segment.SkinRadius, Is.True, preset.Name + " " + key);
                }
                double total = 0;
                for (int i = 0; i < body.Masses.Length; i++) total += body.Masses[i];
                // Armour's weight is on the particles it hangs on (a machine's or a powered frame's in proportion, gloves and all).
                double all = body.Load != null ? body.BodyMassKg.Value + 0.68 + body.GearKg.Value : (body.BodyMassKg.Value + 0.68) * (1 + body.Gear.ExtraMass);
                Assert.That(Math.Abs(total - all) < 0.01, Is.True, "body plus two gloves, plus armour: " + preset.Name);
            }
        }

        // ---- test/stancefit.test.js ------------------------------------------------------------------------------------------------------------

        [Test]
        public void AStancesWeightMovesTheHipsOverOneFootAndItsOwnGuardPlacesTheFists()
        {
            BodyModel young = Build(Preset("taekwondo"));
            PoseStance stance = PoseStance.Of(M.Styles["boxing"].Stance);
            double Hips(double weight) => Pose.DesiredPose(T, young, PoseIntent.OfStance(stance.With(weight)))[P.Pelvis][0];
            Assert.That(Hips(0.4) > Hips(0) + 0.03 && Hips(-0.4) < Hips(0) - 0.03, Is.True);
            PoseStance taekwondo = PoseStance.Of(M.Styles["taekwondo"].Stance);
            List<double[]> guard = Pose.DesiredPose(T, young, PoseIntent.OfStance(taekwondo));
            List<double[]> plain = Pose.DesiredPose(T, young, PoseIntent.OfStance(taekwondo.With(noGuard: true)));
            Assert.That(guard[P.LHand][0] - guard[P.LShoulder][0] > plain[P.LHand][0] - plain[P.LShoulder][0], Is.True, "the lead fist further out");
        }
    }
}
