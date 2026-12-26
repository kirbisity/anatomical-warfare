using System;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The repo's own tests of the leaf body modules (C4a), ported with their cases, assertions and tolerances: test/hairage.test.js (4, aging.js) whole; test/maiming.test.js
    /// 'the bleeding is by the vessel and fast' (whole: it builds its men by hand) and the pure assertions of two others, named below; the data check of armourkinds.js. The rest
    /// need modules not yet ported and are DEFERRED, listed at the foot of this comment:
    ///   test/aging.test.js (5 tests; body.js buildBody, physics.js createWorld, handling.js, weapons.js) and the 'hero is aged by the chapter's year' test of test/story-life.test.js (story/life.js);
    ///   test/physiology.test.js (4 tests: 'every reference profile settles ...', 'fat is an outcome ...', 'the calorie slider spans BMI 10 to 100 ...', 'the extremes still build a body ...': body.js buildBody, tools/physiology.js);
    ///   test/maiming.test.js: 'a limb off is not death', 'the bleeding runs on', 'the weapon hand off', 'the off hand off', 'a leg off drops him', 'a limb ruined by the edge ...', 'the tally', 'a machine cut about'
    ///   (physics.js createWorld/cutOff/advance/breakJoint, ai.js, battletally.js), and the world halves of 'the shock' and 'the man played keeps playing' (their pure halves are below);
    ///   test/coverage.test.js (10 tests: body.js buildBody, outfits.js OUTFITS, physics.js protectionAt; coverageOf itself is checked against the JS on every kind in LeafBodyGoldenTests);
    ///   the nine other test files that import physiology.js only to build a body for another module's test (basebody, blunt, cutguard, gun, lastgate, runstance, stancefit, starved, styles: all call buildBody).
    /// </summary>
    public class LeafBodyPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // ---- test/hairage.test.js ------------------------------------------------------------------------------------------------------------------

        [Test]
        public void NoGreyBeforeTheMidThirtiesHalfGreyAtFiftyWhiteByTheEighties()
        {
            Assert.That(Aging.GreyShare(T, 25), Is.EqualTo(0));
            Assert.That(Aging.GreyShare(T, 34), Is.EqualTo(0));
            Assert.That(Math.Abs(Aging.GreyShare(T, 50) - 0.5), Is.LessThan(0.03));
            Assert.That(Aging.GreyShare(T, 80), Is.EqualTo(1));
            Assert.That(Aging.GreyShare(T, 100), Is.EqualTo(1));
        }

        [Test]
        public void TheGreyShareRisesWithAge()
        {
            double last = -1;
            for (int age = 18; age <= 100; age += 1)
            {
                double share = Aging.GreyShare(T, age);
                Assert.That(share, Is.GreaterThanOrEqualTo(last));
                last = share;
            }
        }

        private static double Lightness(string hex)
        {
            double sum = 0;
            int[] starts = { 1, 3, 5 };
            for (int i = 0; i < starts.Length; i++) sum += Convert.ToInt32(hex.Substring(starts[i], 2), 16);
            return sum;
        }

        [Test]
        public void DarkHairGreysTowardWhiteGreyWithAgeAndYoungHairIsUnchanged()
        {
            string black = "#120d0a";
            Assert.That(Aging.GreyedHair(T, black, 30), Is.EqualTo(black));
            Assert.That(Lightness(Aging.GreyedHair(T, black, 45)), Is.GreaterThan(Lightness(black)));
            Assert.That(Lightness(Aging.GreyedHair(T, black, 65)), Is.GreaterThan(Lightness(Aging.GreyedHair(T, black, 45))));
            Assert.That(Aging.GreyedHair(T, black, 80), Is.EqualTo("#d6d4ce"));
        }

        [Test]
        public void AColourThatIsNotAHexStringIsLeftAlone()
        {
            Assert.That(Aging.GreyedHair(T, "red", 70), Is.EqualTo("red"));
        }

        // ---- test/maiming.test.js ------------------------------------------------------------------------------------------------------------------

        // physics.js collapseAt() = BLADES.collapseAt * BODY.toughness; deathAt() = collapseAt() * MAIMING.deathOver: BLADES is in the content pack (tables/weapons.json, K-PACK), BODY in Sim/Data.
        private static double CollapseAt() =>
            Data.Parse(DataFolder.Content().Read(WeaponsTables.File), WeaponsTables.Root)["tables"]["BLADES"]["collapseAt"].Number()
            * Data.Parse(SimFiles.Read("Data", "body.json"), "body.json")["tables"]["BODY"]["toughness"].Number();

        private static double DeathAt() => CollapseAt() * T.LeafBody.Maiming.DeathOver;

        private static MaimFighter Man(double mass) => new MaimFighter { Body = new MaimBody { BodyMassKg = mass } };

        /// <summary>Seconds for a man of this weight to bleed to `share` of his blood from one vessel opened at `level`.</summary>
        private static double SecondsTo(string level, double share, bool clamped = false, bool ruin = false)
        {
            MaimFighter man = Man(75);
            Maiming.OpenArtery(T, man, level, () => clamped ? 0 : 0.999, ruin);
            double lost = 0;
            for (double t = 0; t < 1800; t += 0.5)
            {
                if (lost >= share) return t;
                lost += Maiming.StepVessels(T, man, 0.5);
            }
            return double.PositiveInfinity;
        }

        [Test]
        public void TheBleedingIsByTheVesselAndFastAnArmOffEmptiesA75KgManInAboutSevenAndAHalfSecondsTheThighSoonerTheHandLater()
        {
            double collapse = CollapseAt();
            double hip = SecondsTo("hip", collapse);
            double knee = SecondsTo("knee", collapse);
            double shoulder = SecondsTo("shoulder", collapse);
            double elbow = SecondsTo("elbow", collapse);
            double wrist = SecondsTo("wrist", collapse);
            Assert.That(shoulder >= 6.5 && shoulder <= 8.5, "the arm at the shoulder: collapse in " + shoulder + " s");
            Assert.That(elbow >= 7 && elbow <= 9, "the forearm off: " + elbow + " s");
            Assert.That(hip < knee && knee < shoulder && shoulder < elbow && elbow < wrist, "hip " + hip + " < knee " + knee + " < shoulder " + shoulder + " < elbow " + elbow + " < hand " + wrist);
            Assert.That(wrist <= 12, "the hand: " + wrist + " s");
            // Clamped (the cut artery drawn back in spasm), it bleeds far less.
            Assert.That(SecondsTo("shoulder", collapse, clamped: true), Is.GreaterThan(2 * shoulder));
            // Death comes later than collapse.
            Assert.That(SecondsTo("hip", DeathAt()), Is.GreaterThan(hip + 3));
            // A lighter man has less blood to lose.
            Assert.That(Maiming.BloodMl(T, Man(55)), Is.LessThan(Maiming.BloodMl(T, Man(80))));
        }

        // The pure assertions of 'the shock: fear at once, by how much of him is gone, less for the trained' (the rest of it is a fight in a world).
        [Test]
        public void TheShockGrowsWithHowMuchOfHimIsGoneAndIsLessForTheTrained()
        {
            var man = new MaimFighter { Body = new MaimBody() };
            Assert.That(Maiming.ShockOf(T, man, "hip") > Maiming.ShockOf(T, man, "shoulder") && Maiming.ShockOf(T, man, "shoulder") > Maiming.ShockOf(T, man, "wrist"));
            var veteran = new MaimFighter { Body = new MaimBody { Skill = 0.85 } };
            var levy = new MaimFighter { Body = new MaimBody { Skill = 0.1 } };
            Assert.That(Maiming.ShockOf(T, veteran, "shoulder"), Is.LessThan(Maiming.ShockOf(T, levy, "shoulder")));
        }

        // The last assertion of 'the man played keeps playing', which is a hand-built pair of men.
        [Test]
        public void TheManPlayedIsStunnedTheLessWithAdrenalineInHim()
        {
            MaimFighter calm = new MaimFighter { Body = new MaimBody { Courage = 0.2 }, Adrenaline = 0 };
            MaimFighter surging = new MaimFighter { Body = new MaimBody { Courage = 0.2 }, Adrenaline = 0.8 };
            Assert.That(Maiming.PlayerStun(T, surging, 1), Is.LessThan(Maiming.PlayerStun(T, calm, 1)));
        }

        // ---- armourkinds.js: the data check ----------------------------------------------------------------------------------------------------------

        // armourkinds.js has no test of its own in the repo; it is covered by tools/exportdata.js --check, which holds data/armourkinds.json to the live ARMOR_KINDS. Ported: the
        // Sim/Data file holds the live table (every leaf by its bits, every key in order: LeafBodyGoldenTests.EveryTableLeafIsTheJsValueBitForBit...), is the table the manifest
        // describes, and its kinds are the ones coverage.js and outfits.js name.
        [Test]
        public void TheArmourKindsDataFileIsTheTableTheManifestDescribes()
        {
            DataNode manifest = Data.Parse(SimFiles.Read("Data", "manifest.json"), "manifest.json")["files"]["armourkinds.json"];
            Assert.That(manifest["source"].Text(), Is.EqualTo("src/armourkinds.js"));
            Assert.That(manifest["tables"].Count, Is.EqualTo(1));
            Assert.That(manifest["tables"][0].Text(), Is.EqualTo("ARMOR_KINDS"));
            string text = SimFiles.Read("Data", "armourkinds.json");
            Assert.That(System.Text.Encoding.UTF8.GetByteCount(text.Replace("\r\n", "\n")), Is.EqualTo(manifest["bytes"].Int()), "the file's size is the manifest's");
            // (94 of the page's and the Story's; ten more of the European foot and the knights, 12-25)
            Assert.That(T.LeafBody.ArmorKinds.Count, Is.EqualTo(104));
            Assert.That(T.LeafBody.ArmorKinds.Kind("toseiDo"), Is.Not.Null);
            Assert.That(T.LeafBody.ArmorKinds.Kind("nonesuch"), Is.Null);
        }

        // ---- physiology.js: what its doc says of REFERENCE_PROFILES (an addition to the repo's tests) -------------------------------------------------

        // "The tests settle a body for each (inputs found from its weight and body fat)": inputsForProfile then settleComposition lands on the profile's weight and fat
        // (for the medium frame; the large frame's sumo and the BMI-10 floor of the anorexic need their frames and are the buildBody tests', deferred).
        [Test]
        public void AProfilesInputsSettleAtItsWeightAndBodyFat()
        {
            foreach (ReferenceProfile profile in T.LeafBody.ReferenceProfiles) // js-for-of
            {
                if (profile.Key == "sumo") continue;
                BodyInputs inputs = Physiology.InputsForProfile(T, profile);
                SettledBody body = Physiology.SettleComposition(T, inputs);
                if (profile.Key == "anorexia")
                {
                    Assert.That(body.Capped, Is.EqualTo("min"), "held to BMI 10");
                    Assert.That(body.Bmi, Is.EqualTo(T.LeafBody.Physiology.Bmi.Min).Within(1e-9));
                    continue;
                }
                Assert.That(body.Capped, Is.Null, profile.Key);
                Assert.That(body.Weight, Is.EqualTo(profile.Weight).Within(0.5), profile.Key + " weight");
                Assert.That(body.BodyFat, Is.EqualTo(profile.BodyFat).Within(0.005), profile.Key + " body fat");
            }
        }
    }
}
