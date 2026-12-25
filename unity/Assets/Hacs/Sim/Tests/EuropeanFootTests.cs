using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Armour;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The European foot's own armour kinds (tables/armourbuild.json `parts`, armourkinds.json, 2026-12-25): every table that is asked by an armour's kind knows them.</summary>
    public class EuropeanFootTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly string[] Kinds = { "footBrigandine", "footBreastplate", "footMail", "footMail1200", "jack", "jackArcher" };

        [Test]
        public void EveryTableKnowsAKind([ValueSource(nameof(Kinds))] string kind)
        {
            Assert.That(T.LeafBody.ArmorKinds.Kind(kind), Is.Not.Null, "where it lies");
            Assert.That(T.ArmourBuild.Of(kind).KgAt(ArmourPlace.Trunk), Is.GreaterThan(0), "what it weighs");
            Assert.That(T.SoundLog.ArmourCovering.ContainsKey(kind), "what a blow on it sounds like");
            Assert.That(T.SoundLog.ArmourCovering[kind], Is.Not.Null);
        }

        [Test]
        public void EveryDesignOfTheFootHasAKindTheTablesKnow([Values("footman", "archer", "levy")] string kit)
        {
            foreach (OutfitDesign design in T.Outfits.Outfits[kit].Designs) // js-for-of
                Assert.That(T.SoundLog.ArmourCovering.ContainsKey(design.Armor.Kind), kit + ": " + design.Label);
        }
    }
}
