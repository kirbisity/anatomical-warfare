using Hacs.Viewer.Showcase.Colosseum;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>The Colosseum's gladiator kit goes on gladiators only: a knight or a samurai fought there in Deadliest Warrior keeps his own armour.</summary>
    public class GladiatorKitRoleTests
    {
        private static FighterInfo Man(string name, string kind)
        {
            DressValue Text(string s) => new DressValue(DressKind.String) { Text = s };
            DressValue Obj(string[] k, DressValue[] v) => new DressValue(DressKind.Object) { Keys = k, Items = v };
            var dress = kind == null ? null : new DressInputs { Inputs = Obj(new[] { "outfit" }, new[] { Obj(new[] { "kind" }, new[] { Text(kind) }) }) };
            return new FighterInfo { Name = name, Style = "", Dress = dress };
        }

        [Test]
        public void ADuelOfKnightAndSamurai_IsNotDressedAsGladiators()
        {
            Assert.AreEqual(GladiatorKit.None, GladiatorKit.RoleOf(Man("Sir Hugh", "knight"), 0, 2));
            Assert.AreEqual(GladiatorKit.None, GladiatorKit.RoleOf(Man("Takeda", "samuraiTosei"), 1, 2));
        }

        [Test]
        public void TheGladiatorsOutfits_AreTheirKits()
        {
            Assert.AreEqual(GladiatorKit.Murmillo, GladiatorKit.RoleOf(Man("Verus", "murmillo"), 1, 2));
            Assert.AreEqual(GladiatorKit.Retiarius, GladiatorKit.RoleOf(Man("Kalendio", "retiarius"), 0, 2));
        }

        [Test]
        public void ARecordWithoutOutfits_KeepsTheDuelsOrder()
        {
            Assert.AreEqual(GladiatorKit.Murmillo, GladiatorKit.RoleOf(Man("A", null), 0, 2));
            Assert.AreEqual(GladiatorKit.Retiarius, GladiatorKit.RoleOf(Man("B", null), 1, 2));
            Assert.AreEqual(GladiatorKit.None, GladiatorKit.RoleOf(Man("C", null), 0, 5));
        }
    }
}
