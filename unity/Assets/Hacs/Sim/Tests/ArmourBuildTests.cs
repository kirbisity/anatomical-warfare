using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>What a kit weighs place by place (tables/armourbuild.json): the whole is the kit's own weight for every kit and design, and it is on the parts it hangs on.</summary>
    public class ArmourBuildTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly MemoTables Memo = new MemoTables();

        internal static BodyInputs Man(string kind, double design) =>
            BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design))));

        [Test]
        public void EveryKitsPlacesSumToItsWeight()
        {
            for (int k = 0; k < T.Outfits.Outfits.Count; k++)
            {
                OutfitSpec spec = T.Outfits.Outfits.ValueAt(k);
                for (int d = 0; d < spec.Designs.Length; d++)
                {
                    string at = T.Outfits.Outfits.KeyAt(k) + "/" + d;
                    BodyInputs man = Man(T.Outfits.Outfits.KeyAt(k), d);
                    GearTraits gear = Outfits.GearTraits(T, T.Moves, Memo, man);
                    WornLoad load = Outfits.WornLoadOf(T, Memo, man, gear);
                    if (gear.ExtraMass == 0 || gear.Machine || gear.Assist != null)
                    {
                        Assert.That(load, Is.Null, at);
                        continue;
                    }
                    double sum = load.Carried;
                    foreach (double share in load.Share) // js-for-of
                    {
                        Assert.That(share, Is.GreaterThanOrEqualTo(0), at);
                        sum += share;
                    }
                    Assert.That(sum, Is.EqualTo(gear.ExtraMass).Within(1e-12), at);
                    var particles = new double[P.Count];
                    load.AddTo(particles);
                    double hung = 0;
                    foreach (double share in particles) hung += share; // js-for-of
                    Assert.That(hung, Is.EqualTo(gear.ExtraMass).Within(1e-12), at + " on the particles");
                    string armour = spec.Designs[d].Armor?.Kind;
                    if (armour != null) Assert.That(T.ArmourBuild.Has(armour), Is.True, armour + " has no build");
                }
            }
        }

        /// <summary>
        /// The Ming and the Qing of one wardrobe (the owner, 12-25): what a man of each tier weighs is his parts and his helmet, no figure of its own; and where a part of it lies there is a
        /// piece drawn over the place, and nowhere else.
        /// </summary>
        [TestCase("mingGarrison", 0)]
        [TestCase("mingBrigandine", 0)]
        [TestCase("mingBrigandine", 1)]
        [TestCase("mingBrigandine", 2)]
        [TestCase("mingBrigandine", 3)]
        [TestCase("mingBrigandine", 4)]
        [TestCase("mingEliteInfantry", 0)]
        [TestCase("mingElite", 0)]
        [TestCase("greenStandard", 5)]
        [TestCase("bannerArmour", 0)]
        [TestCase("bayara", 0)]
        [TestCase("footman", 0)]
        [TestCase("footman", 1)]
        [TestCase("footman", 2)]
        [TestCase("footman", 3)]
        [TestCase("footman", 4)]
        [TestCase("footman", 6)]
        [TestCase("footman", 9)]
        [TestCase("footman", 10)]
        [TestCase("knight", 0)]
        [TestCase("knight", 1)]
        [TestCase("knight", 2)]
        [TestCase("knight", 3)]
        [TestCase("knight", 10)]
        [TestCase("knight", 15)]
        [TestCase("archer", 0)]
        [TestCase("archer", 3)]
        [TestCase("archer", 5)]
        [TestCase("levy", 0)]
        [TestCase("ashigaru", 0)]
        [TestCase("ashigaru", 5)]
        public void AWardrobesManIsTheSumOfHisParts(string kit, double design)
        {
            BodyInputs man = Man(kit, design);
            GearTraits gear = Outfits.GearTraits(T, T.Moves, Memo, man);
            string kind = gear.Cover.Armor;
            ArmourBuild build = T.ArmourBuild.Of(kind);
            double kg = gear.Helmet.Mass;
            for (int i = 0; i < ArmourPlace.Count; i++) kg += build.KgAt(i);
            Assert.That((gear.ExtraMass - (gear.Under?.ExtraMass ?? 0)) * ArmourBuildRef, Is.EqualTo(kg).Within(0.15), "his parts and his helmet, kg");
            ArmourCover cover = Coverage.CoverageOf(T, kind);
            foreach ((int place, string part) in new[] { (ArmourPlace.Trunk, "trunk"), (ArmourPlace.UpperArm, "upperArm"), (ArmourPlace.Hips, "thigh"), (ArmourPlace.Shank, "shank") }) // js-for-of
                if (build.At(place)?.BackingMm > 0) Assert.That(Coverage.CoveredShare(T, cover, part, true), Is.GreaterThan(0.2), kind + ": " + part + " covered");
            Assert.That(build.At(ArmourPlace.UpperArm) == null, Is.EqualTo(Coverage.CoveredShare(T, cover, "upperArm", true) == 0), kind + ": the upper arm");
        }

        private static double ArmourBuildRef => T.ArmourBuild.RefBodyKg;

        /// <summary>Tier over tier: each part's place asks more of a point than the tier under it, and the Bayara's sleeves less than the Ming guard's iron arms.</summary>
        [Test]
        public void EachTierStopsMoreThanTheOneUnderIt()
        {
            double Asks(string kind, int place) => T.ArmourBuild.Of(kind).At(place)?.PointJoules("iron") ?? 0;
            string[] tiers = { "mingVest", "mingBrigandine", "mingEliteInfantry", "mingElite" };
            for (int i = 1; i < tiers.Length; i++)
                foreach (int place in new[] { ArmourPlace.Trunk, ArmourPlace.Shoulder, ArmourPlace.UpperArm }) // js-for-of
                    Assert.That(Asks(tiers[i], place), Is.GreaterThanOrEqualTo(Asks(tiers[i - 1], place) - 1e-9), tiers[i] + " over " + tiers[i - 1] + ": " + ArmourPlace.Name(place));
            Assert.That(Asks("mingVest", ArmourPlace.Trunk), Is.GreaterThan(0));
            Assert.That(Asks("mingBrigandine", ArmourPlace.Neck), Is.Zero, "a scarf stops nothing");
            Assert.That(Asks("mingEliteInfantry", ArmourPlace.Neck), Is.GreaterThan(0));
            foreach (int place in new[] { ArmourPlace.UpperArm, ArmourPlace.Forearm }) // js-for-of
                Assert.That(Asks("bayaraCoat", place), Is.LessThan(Asks("mingElite", place)));
            // (cloth, plates and wadding all round the upper arm weigh more than lames down its outside)
            Assert.That(T.ArmourBuild.Of("bayaraCoat").KgAt(ArmourPlace.UpperArm), Is.GreaterThan(T.ArmourBuild.Of("mingElite").KgAt(ArmourPlace.UpperArm)));
            Assert.That(T.ArmourBuild.Of("bannerCoat").At(ArmourPlace.Forearm), Is.Null, "a banner's man has bare forearms (the owner's list, 12-25)");
        }

        [Test]
        public void ArmourIsWhereTheKitHasIt()
        {
            WornLoad Load(string kind, double design)
            {
                BodyInputs man = Man(kind, design);
                return Outfits.WornLoadOf(T, Memo, man, Outfits.GearTraits(T, T.Moves, Memo, man));
            }
            WornLoad regular = Load("mingBrigandine", 0), knight = Load("knight", 0);
            Assert.That(regular.Share[ArmourPlace.Shank] + regular.Share[ArmourPlace.Foot] + regular.Share[ArmourPlace.Forearm], Is.Zero, "a short-sleeved coat has no greaves nor arm guards");
            Assert.That(knight.Share[ArmourPlace.Shank], Is.GreaterThan(0));
            WornLoad gladiator = Load("murmillo", 0);
            var hung = new double[P.Count];
            gladiator.AddTo(hung);
            Assert.That(hung[P.LFoot], Is.GreaterThan(0).And.GreaterThan(hung[P.RFoot]), "one greave, on the left");
            Assert.That(hung[P.RHand], Is.GreaterThan(hung[P.LHand]), "one sleeve, on the right");
        }

        [Test]
        public void ABareHeadAndBareArmsWeighNothing()
        {
            BodyInputs man = Man("samuraiTosei", 0);
            man.Outfit = BodyOutfit.JsWith(man.Outfit, ("bareHead", (bool?)true), ("bareArms", (bool?)true));
            WornLoad load = Outfits.WornLoadOf(T, Memo, man, Outfits.GearTraits(T, T.Moves, Memo, man));
            Assert.That(load.Share[ArmourPlace.Head], Is.Zero);
            Assert.That(load.Share[ArmourPlace.Forearm] + load.Share[ArmourPlace.Shoulder], Is.Zero);
            Assert.That(load.Share[ArmourPlace.Trunk], Is.GreaterThan(0));
        }
    }
}
