using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>What a plate, its metal, its slope and what lies under it ask of a point (ArmourProof, tables/armourbuild.json), and what each bow brings: the mechanism, not who wins with it.</summary>
    public class ArmourProofTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        [Test]
        public void ThePublishedTestsComeOut()
        {
            // Williams: mild steel is the measure (here by the low-carbon and medium steels either side of it), wrought iron 1.9 mm at 75-80 J.
            Assert.That(ArmourProof.PointJoules(1.9, "iron", 1, 0), Is.EqualTo(77.5).Within(2.5));
            Assert.That(ArmourProof.SheetJoules * Math.Pow(2, ArmourProof.ThickPower), Is.EqualTo(175).Within(10));
            Assert.That(ArmourProof.SheetJoules * Math.Pow(3, ArmourProof.ThickPower), Is.EqualTo(300).Within(25));
            // Riveted mail on a quilted jack: 100 to 120 J.
            Assert.That(ArmourProof.PointJoules(1.2, "mail", 1, 8), Is.InRange(100, 120));
        }

        [Test]
        public void MoreOfAnythingIsNeverLess()
        {
            string[] metals = { "poorIron", "iron", "lowSteel", "steel", "hardenedSteel" };
            for (int m = 0; m < metals.Length; m++)
                for (double mm = 0.8; mm < 3; mm += 0.2)
                {
                    double j = ArmourProof.PointJoules(mm, metals[m], 1, 3);
                    Assert.That(ArmourProof.PointJoules(mm + 0.2, metals[m], 1, 3), Is.GreaterThan(j), "thicker");
                    Assert.That(ArmourProof.PointJoules(mm, metals[m], 1.3, 3), Is.GreaterThan(j), "lapped");
                    Assert.That(ArmourProof.PointJoules(mm, metals[m], 1, 6), Is.GreaterThan(j), "better padded");
                    if (m > 0) Assert.That(j, Is.GreaterThan(ArmourProof.PointJoules(mm, metals[m - 1], 1, 3)), "harder");
                }
            double last = 0;
            for (double cosine = 0; cosine <= 1; cosine += 0.05)
            {
                Assert.That(ArmourProof.Square(cosine), Is.GreaterThanOrEqualTo(last));
                last = ArmourProof.Square(cosine);
            }
            double At(double degrees) => Math.Cos(degrees * Math.PI / 180);
            Assert.That(ArmourProof.Skids(At(45), false, 0), Is.False, "through at 45 degrees (Jones)");
            Assert.That(ArmourProof.Skids(At(60), false, 0.4) && !ArmourProof.Skids(At(60), false, 0.6), Is.True, "sometimes at 60");
            Assert.That(ArmourProof.Skids(At(70.1), false, 1), Is.True, "never at 70");
        }

        [Test]
        public void ThickestWhereItsWeightSaysSo()
        {
            // Area x thickness x lapping x density is the trunk's weight for every kind with a trunk of armour, to a third: the two halves of the table agree.
            foreach (string kind in T.LeafBody.ArmorKinds.Names()) // js-for-of
            {
                ArmourPiece piece = T.ArmourBuild.Has(kind) ? T.ArmourBuild.Of(kind).At(ArmourPlace.Trunk) : null;
                if (piece?.Metal == null || piece.Metal == "leather") continue;
                double mean = (piece.Overlap <= 1 ? 0.8 : 1), cover = piece.Cover ?? 1;
                double kg = 0.5 * ((piece.Metal == "mail" ? 9 * piece.Overlap : piece.Metal == "bronze" ? 8.7 * piece.Mm.Value * piece.Overlap * mean : 7.85 * piece.Mm.Value * piece.Overlap * mean) * cover
                    + (piece.OverMail ? 8.1 : 0) + 0.3 * piece.BackingMm);
                Assert.That(kg / piece.Kg, Is.InRange(0.65, 1.36), kind + ": " + kg.ToString("F1") + " kg by its plates, " + piece.Kg + " by the table");
            }
        }

        [Test]
        public void AHorsesBardingIsReckonedAsAMansArmour()
        {
            // (Thickness, metal, lapping and quilting: estimates, held to the bards' 30-38 kg over some 2.2 m2.)
            foreach ((string kit, string part, double mm, string metal, double overlap, double quilt) in new[] // js-for-of
            {
                ("plate", "head", 1.6, "lowSteel", 1, 6),
                ("plate", "neck", 1.1, "lowSteel", 1.2, 6),
                ("plate", "chest", 1.5, "lowSteel", 1, 8),
                ("plate", "body", 1.4, "lowSteel", 1, 8),
                ("lamellar", "head", 1.2, "iron", 1.7, 8),
                ("lamellar", "neck", 1.2, "iron", 1.7, 8),
                ("lamellar", "chest", 1.2, "iron", 1.7, 8),
                ("lamellar", "body", 1.2, "iron", 1.7, 8),
                ("brigandine", "head", 1.2, "iron", 1.3, 8),
                ("brigandine", "neck", 1.2, "iron", 1.3, 8),
                ("brigandine", "chest", 1.2, "iron", 1.3, 8),
                ("brigandine", "body", 1.2, "iron", 1.3, 8),
                ("mingFront", "head", 1.6, "lowSteel", 1, 6),
                ("mingFront", "neck", 1.2, "lowSteel", 1.1, 6),
                ("mingFront", "chest", 1.4, "lowSteel", 1, 8),
                // (A chanfron of 1415; the trapper, a layer or two of cloth, 2 mm; boiled leather of 6 mm over a pad, no metal.)
                ("chanfron", "head", 1.5, "lowSteel", 1, 6),
                ("chanfron", "chest", 0, null, 1, 2),
                ("peytral", "chest", 6, "leather", 1, 8),
            })
                Assert.That(T.Horses.Barding[kit].Parts[part].Pierce, Is.EqualTo(Weapons.PierceOfPuncture(T, ArmourProof.PointJoules(mm, metal, overlap, quilt))).Within(0.006), kit + " " + part);
        }

        private static Fighter Man(string kind, double design) => Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = ArmourBuildTests.Man(kind, design), Corner = "red" },
            new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 }).Fighters[0];

        internal static double Asks(Fighter man, string key, double along) => Weapons.PunctureOf(T, Arms.ProtectionAt(T, man.Body.Gear, key, along).Pierce);

        [Test]
        public void AnArcherLaysTheNarrowHeadForArmourAndTheBroadOneForCloth()
        {
            var ai = Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name));
            foreach ((string mark, int point) in new[] { ("knight", 0), ("mingBow", 1) }) // js-for-of
            {
                World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["longbow"]), Corner = "red" },
                    new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[mark]), Corner = "blue" } }, new WorldOptions { Seed = 2, KitLevel = _ => 0 });
                double? width = null;
                for (int step = 0; step < 60 * 30 && width == null; step++)
                {
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60);
                    Engine.Sim.Step(world, 1.0 / 60);
                    foreach (Arrow arrow in world.Arrows) if (arrow.Owner == 0) width = arrow.Width; // js-for-of
                }
                Assert.That(width, Is.EqualTo(T.Weapons.Weapons["longbow"].Cast.Points[point].Width), "at " + mark);
            }
        }

        // A bow's energy on a mark this far off, drawn full.
        private static double Brings(string bow, double metres)
        {
            WeaponSpec spec = T.Weapons.Weapons[bow];
            BowCastResult cast = Weapons.BowCast(T, spec);
            var flight = Ranged.ArrowFlight(new ShotMemo(), Ranged.ArrowProjectileOf(T, new ShotMemo(), spec));
            return cast.Joules * Math.Exp(-2 * Ballistics.DragRate(T.Ballistics, flight, cast.Speed) * metres) * T.Weapons.Puncture.Width / spec.Cast.Points[0].Width;
        }

        [Test]
        public void NoWarBowGoesThroughAGoodBreastplateAndEachGoesThroughTheRestOfTheHarness()
        {
            Fighter gothic = Man("knight", 0);
            foreach (string bow in new[] { "longbow", "manchuBow" }) // js-for-of
            {
                // (Even square on, at the bow's own mouth, in the weakest tenth of the plate's scatter.)
                Assert.That(Brings(bow, 0), Is.LessThan(Asks(gothic, "trunk", 0.6) * 0.75), bow + " on a tempered breast");
                Assert.That(Brings(bow, 30), Is.GreaterThan(T.Weapons.Puncture.Joules), bow + " on mail at 30 m");
                Assert.That(Brings(bow, 30), Is.GreaterThan(Asks(Man("knight", 8), "lForearm", 0.5)), bow + " on a thin soft vambrace");
            }
        }
    }
}
