using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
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
        private static readonly string[] Kinds = { "footBrigandine", "footBreastplate", "footMail", "footMail1200", "jack", "jackArcher", "jackCape", "harness1480", "harness1415", "covered1415" };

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

        /// <summary>The Order's men (footman 5, archer 4) wear what they wore before the foot was remade.</summary>
        [Test]
        public void TheOrdersMenKeepTheirArmour()
        {
            OutfitSpec foot = Outfits.OutfitOf(T, new MemoTables(), ArmourBuildTests.Man("footman", 5)).Spec, archer = Outfits.OutfitOf(T, new MemoTables(), ArmourBuildTests.Man("archer", 4)).Spec;
            Assert.That(foot.ExtraMass, Is.EqualTo(0.135));
            Assert.That(archer.ExtraMass, Is.EqualTo(0.05));
            foreach ((string region, double cut) in new[] { ("UpperArm", 0.7), ("Forearm", 0.7), ("Thigh", 0.45), ("Shank", 0.45) })
                Assert.That(foot.Protection.Regions[region].Cut, Is.EqualTo(cut), region);
        }

        /// <summary>The story's Rodelero wears what she wore before it, and nobody else can be given it.</summary>
        [Test]
        public void TheStorysRodeleroKeepsHerArmour()
        {
            OutfitWorn hers = Outfits.OutfitOf(T, new MemoTables(), LevelPresets.Preset(T, "forger"));
            Assert.That(hers.Look.Armor.Kind, Is.EqualTo("brigandine"));
            Assert.That(hers.Look.LevelOnly, Is.True);
            Assert.That(hers.Spec.ExtraMass, Is.EqualTo(0.12));
            foreach ((string region, double cut) in new[] { ("head", 0.92), ("UpperArm", 0.7), ("Forearm", 0.7), ("Thigh", 0.45), ("Shank", 0.45) })
                Assert.That(hers.Spec.Protection.Regions[region].Cut, Is.EqualTo(cut), region);
        }
    }
}
