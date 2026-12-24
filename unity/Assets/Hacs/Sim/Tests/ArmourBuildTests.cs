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

        [Test]
        public void ArmourIsWhereTheKitHasIt()
        {
            WornLoad Load(string kind, double design)
            {
                BodyInputs man = Man(kind, design);
                return Outfits.WornLoadOf(T, Memo, man, Outfits.GearTraits(T, T.Moves, Memo, man));
            }
            WornLoad regular = Load("mingBrigandine", 0), knight = Load("knight", 0);
            Assert.That(regular.Share[ArmourPlace.Shank] + regular.Share[ArmourPlace.Foot] + regular.Share[ArmourPlace.Forearm], Is.Zero, "a vest has no greaves nor arm guards");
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
