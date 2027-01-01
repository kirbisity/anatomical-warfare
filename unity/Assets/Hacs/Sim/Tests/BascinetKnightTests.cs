using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The late 14th-century knight (knight designs 8 and 9, the set "bascinet"): plate only where his harness had it, by the side a blow lands on (PieceReach), mail or hose elsewhere, in thinner
    /// and softer steel by the same rules as every plate; that no other kit is touched by those rules; and who wears him at Agincourt.
    /// </summary>
    public class BascinetKnightTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static Fighter Standing(double design)
        {
            BodyInputs knight = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("outfit", BodyOutfit.JsLiteral(("kind", "knight"), ("design", design))));
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = knight, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" } };
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0 }).Fighters[0];
        }

        // (what is over a place of him on the side `round` degrees from the way he faces)
        private static GuardOver Met(Fighter man, string key, double along, double round)
        {
            GapTrunkFrame frame = Gaps.TrunkFrame(T, man);
            double angle = round * System.Math.PI / 180;
            double[] normal = V3.Add(V3.Scale(frame.Forward, System.Math.Cos(angle)), V3.Scale(frame.Left, System.Math.Sin(angle)));
            return Arms.ProtectionAt(T, man.Body.Gear, key, along, new StruckSide(T, man, key, normal));
        }

        [TestCase("trunk", 0.6, 0, "steel", TestName = "breast: plate")]
        [TestCase("trunk", 0.45, 80, "steel", TestName = "side of the breastplate: plate")]
        [TestCase("trunk", 0.6, 80, "mail", TestName = "arm-hole of the breastplate: mail")]
        [TestCase("trunk", 0.45, 110, "mail", TestName = "behind the side line: mail")]
        [TestCase("trunk", 0.6, 180, "mail", TestName = "back: mail")]
        [TestCase("trunk", 0.12, 0, "mail", TestName = "belly below the waist: mail")]
        [TestCase("trunk", 0.97, 0, "mail", TestName = "above the breastplate: mail")]
        [TestCase("lUpperArm", 0.5, 90, "steel", TestName = "upper arm: plate")]
        [TestCase("lForearm", 0.5, 90, "steel", TestName = "forearm: plate")]
        [TestCase("lThigh", 0.15, 0, "mail", TestName = "hip under the skirt: mail")]
        [TestCase("lThigh", 0.3, 0, "mail", TestName = "thigh above the cuisse: mail")]
        [TestCase("lThigh", 0.45, 0, "steel", TestName = "cuisse under the skirt: plate")]
        [TestCase("lThigh", 0.7, 0, "steel", TestName = "front of the thigh: plate")]
        [TestCase("lThigh", 0.45, 180, "mail", TestName = "back of the thigh under the skirt: mail")]
        [TestCase("lThigh", 0.7, 180, "bare", TestName = "back of the thigh: hose")]
        [TestCase("lShank", 0.5, 180, "steel", TestName = "calf: plate")]
        [TestCase("lShank", 0.13, 180, "bare", TestName = "top of the calf: hose")]
        public void PlateIsOnlyWhereHisHarnessHasIt(string key, double along, double round, string stuff)
        {
            foreach (double design in new[] { 8.0, 9.0 }) Assert.That(Met(Standing(design), key, along, round).Stuff, Is.EqualTo(stuff), "design " + design);
        }

        [Test]
        public void TheOpenPlacesAreMetNotFoundAndMailIsUnderThemButBehindTheKnee()
        {
            GearTraits gear = Standing(8).Body.Gear, gothic = Standing(0).Body.Gear;
            foreach (string zone in new[] { "armpit", "elbow", "groin", "neck", "knee" })
            {
                Assert.That(Gaps.GapChance(T, gear, zone, "thrust"), Is.EqualTo(1), zone);
                Assert.That(Gaps.GapChance(T, gothic, zone, "thrust"), Is.EqualTo(T.Weapons.Blades.Gaps.Thrust), zone + " of the full plate is still a chink");
            }
            var steel = new WoundGuard { Blunt = 1, Cut = 1, Pierce = 1 };
            Assert.That(Gaps.GapUnder(T, gear, "armpit", steel).Pierce, Is.EqualTo(T.Weapons.Blades.Gaps.Layers["mail"].Pierce));
            Assert.That(Gaps.GapUnder(T, gear, "knee", steel).Pierce, Is.LessThan(T.Weapons.Blades.Gaps.Layers["mail"].Pierce));
        }

        [Test]
        public void HisPlateIsThinnerAndSofterByTheSameRulesAndTheBackDoesNotGlance()
        {
            Fighter late = Standing(8), white = Standing(10), gothic = Standing(0);
            double Joules(Fighter man, string key) => Weapons.PunctureOf(T, Met(man, key, 0.6, 0).Pierce);
            // (The plate itself: under the older breast there is a mail shirt, which stops as much again as the thinner steel gives away.)
            ArmourPiece old = T.ArmourBuild.Of("knightBascinet").At(ArmourPlace.Trunk), newer = T.ArmourBuild.Of("plate").At(ArmourPlace.Trunk);
            Assert.That(ArmourProof.PointJoules(old.Mm.Value, "lowSteel", 1, 0), Is.LessThan(ArmourProof.PointJoules(newer.Mm.Value, "steel", 1, 0)), "1390 against 1415");
            // (and since 12-26 under the white harness of 1415 too, so breast on breast the two come to the same within a hundredth: the plates are held to each other, and the shin, which has no mail under it)
            ArmourPiece breast = T.ArmourBuild.Of("harness1415").At(ArmourPlace.Trunk);
            Assert.That(ArmourProof.PointJoules(breast.Mm.Value, breast.Metal, 1, 0), Is.LessThan(ArmourProof.PointJoules(newer.Mm.Value, gothic.Body.Gear.Metal, 1, 0)), "1415 against 1480");
            Assert.That(Joules(white, "lShank"), Is.LessThan(Joules(gothic, "lShank")), "1415 against 1480, the greave");
            Assert.That(late.Body.Gear.ExtraMass, Is.LessThan(white.Body.Gear.ExtraMass));
            double[] back = V3.Scale(Gaps.TrunkFrame(T, late).Forward, -1);
            Assert.That(Contacts.SurfaceCurve(T, late, "trunk", 0.6, back), Is.EqualTo(0));
            Assert.That(Contacts.SurfaceCurve(T, late, "trunk", 0.6, V3.Scale(back, -1)), Is.EqualTo(late.Body.Gear.Breastplate));
            Assert.That(Contacts.SurfaceCurve(T, gothic, "trunk", 0.6, back), Is.EqualTo(gothic.Body.Gear.Breastplate));
        }

        [Test]
        public void NoOtherKitHasASidedOrThinnedPieceNorAWideGapAndIronIsStillTheMeasure()
        {
            foreach (string kind in T.LeafBody.ArmorKinds.Names()) // js-for-of
            {
                if (kind == "knightBascinet" || kind == "knightJupon" || kind == "harness1480" || kind == "harness1415" || kind == "covered1415") continue;   // (the knights: plate open at the crook, the fork and the back of the thigh)
                ArmourCover cover = Coverage.CoverageOf(T, kind);
                // (the brigandines of the Ming and the Qing wear thinner plates on the arm than on the trunk, 12-25: thinned, on no side)
                bool sleeved = kind == "mingBrigandine" || kind == "mingEliteInfantry" || kind == "bannerCoat" || kind == "bayaraCoat" || kind == "jack";
                // (the archer's jack: 6 mm of linen on the body and 3 on the sleeves, where his figures were given for 12: thinned all over, on no side)
                bool whole = kind == "jackArcher" || kind == "jackCape";
                foreach (List<CoverPiece> pieces in new[] { cover.Trunk, cover.UpperArm, cover.Forearm, cover.Thigh, cover.Shank }) // js-for-of
                    foreach (CoverPiece piece in pieces) // js-for-of
                        if (piece.Reach != null) Assert.That((whole || sleeved && (pieces == cover.UpperArm || pieces == cover.Forearm)) && piece.Reach.Round == null && piece.Reach.Open == null && piece.Reach.Thick <= 1, kind);
            }
            for (int i = 0; i < T.Outfits.Outfits.Count; i++) Assert.That(T.Outfits.Outfits.ValueAt(i).Gaps?.Wide, Is.Null, T.Outfits.Outfits.KeyAt(i));
            Assert.That(T.Outfits.ArmourMetals["iron"].Proof, Is.EqualTo(1));
            Assert.That(T.Outfits.ArmourMetals["hardenedSteel"].Proof, Is.EqualTo(1.8));
            Assert.That(T.Outfits.ArmourMetals["lowSteel"].Proof, Is.GreaterThan(1).And.LessThan(T.Outfits.ArmourMetals["steel"].Proof));
        }

        [Test]
        public void AtAgincourtThreeInFiveFrenchOnFootWearHimAFewTheNewerHarnessInFrontAndAFewAPoorerOneBehind()
        {
            Scenarios levels = OrdersTool.Levels;
            CastSides cast = levels.BattleOf("agincourt").Cast(Rng.Seeded(3));
            var foot = new List<double>();
            var horse = new List<double>();
            foreach (BodyInputs man in cast["red"]) if (man.Outfit.Kind == "knight") (man.Mounted == true ? horse : foot).Add(man.Outfit.Design.Value); // js-for-of
            // (the knight the owner accepted on 24 December, bare and under the jupon, keeps every place he had: the white harness and the covered breast share those of the old full plate alone)
            Assert.That(foot.GetRange(4, 10), Is.EqualTo(new[] { 8.0, 9.0, 8.0, 9.0, 8.0, 9.0, 8.0, 9.0, 8.0, 9.0 }), "ten of 18");
            Assert.That(foot.GetRange(0, 4), Is.EqualTo(new[] { 10.0, 10.0, 11.0, 11.0 }), "the first of the line, who stand in front");
            int poorer = 0;
            foreach (BodyInputs man in cast["red"]) if (man.Outfit.Kind == "footman" && man.Skill == T.Outfits.Outfits["knight"].Skill && man.Outfit.Courage == T.Outfits.Outfits["knight"].Courage) poorer++; // js-for-of
            Assert.That(poorer, Is.EqualTo(4), "a poorer harness, not a poorer man: his skill and heart are the knight's");
            Assert.That(foot.Count, Is.EqualTo(14), "and four in a brigandine or a mail shirt");
            Assert.That(horse, Is.EqualTo(new[] { 10.0, 10.0, 8.0 }));
            var english = new List<double>();
            foreach (BodyInputs man in cast["blue"]) if (man.Outfit.Kind == "knight") english.Add(man.Outfit.Design.Value); // js-for-of
            Assert.That(english, Is.EqualTo(new[] { 10.0, 11.0, 8.0, 9.0, 8.0 }), "the English by the same judgement: two newer in front, three older");
        }
    }
}
