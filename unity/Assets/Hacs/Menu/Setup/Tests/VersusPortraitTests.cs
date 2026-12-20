using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>Deadliest Warrior shows each pick's portrait: every warrior of the roster is a man of the portrait sheets, by his own key.</summary>
    public class VersusPortraitTests
    {
        [Test]
        public void EveryWarrior_IsInThePortraitIndex_ByHisKey()
        {
            PortraitIndex index = PortraitIndex.FromJson(SetupFixture.ReadData("../../GameAssets/portraits/index.json"));
            VersusFighters view = VersusFighters.Of(SetupFixture.Content);
            Assert.That(view.Fighters.Count, Is.GreaterThan(10));
            foreach (FighterOption fighter in view.Fighters)
            {
                Assert.That(index.TryCell(fighter.PortraitKey, out PortraitCell cell), Is.True, fighter.Key);
                Assert.That(cell.Large, Is.True, fighter.Key + " (the card sheet is preferred)");
            }
        }

        [Test]
        public void EveryArmourSet_IsInThePortraitIndex_ByItsSetKey()
        {
            PortraitIndex index = PortraitIndex.FromJson(SetupFixture.ReadData("../../GameAssets/portraits/index.json"));
            RosterView<ArmourCard> view = ArmourRosterView.Of(SetupFixture.Content);
            var missing = new System.Collections.Generic.List<string>();
            foreach (ArmourCard card in view.Entries) if (!index.TryCell(card.PortraitKey, out _)) missing.Add(card.PortraitKey);
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        [Test]
        public void EveryArmourSet_HasACardSizePortrait_ForItsPopUp()
        {
            // (the pop-up draws a set 150 px wide: from the small sheet's 64x80 cell it was blown up and soft; GameAssets/portraits/sets.png holds them at 300x380)
            PortraitIndex index = PortraitIndex.FromJson(SetupFixture.ReadData("../../GameAssets/portraits/index.json"), SetupFixture.ReadData("../../GameAssets/portraits/sets.json"));
            RosterView<ArmourCard> view = ArmourRosterView.Of(SetupFixture.Content);
            var soft = new System.Collections.Generic.List<string>();
            foreach (ArmourCard card in view.Entries)
                if (!index.TryCell(card.PortraitKey, out PortraitCell cell) || !cell.Sets || cell.Width != 300 || cell.Height != 380) soft.Add(card.PortraitKey);
            Assert.That(soft, Is.Empty, string.Join(", ", soft));
            // (a set drawn at the small sheet's own size, a compact roster list, keeps the small sheet's cell)
            foreach (ArmourCard card in view.Entries)
            {
                Assert.That(index.TryCell(card.PortraitKey, out PortraitCell small, sets: false), Is.True, card.PortraitKey);
                Assert.That(small.Large, Is.False, card.PortraitKey);
            }
        }

        [Test]
        public void EveryRosterUnit_IsInThePortraitIndex()
        {
            PortraitIndex index = PortraitIndex.FromJson(SetupFixture.ReadData("../../GameAssets/portraits/index.json"));
            RosterView<UnitCard> view = UnitRosterView.Of(SetupFixture.Content, RosterNotes.None);
            var missing = new System.Collections.Generic.List<string>();
            foreach (UnitCard card in view.Entries) if (!index.TryCell(card.PortraitKey, out _)) missing.Add(card.Id + "=" + card.PortraitKey);
            Assert.That(missing, Is.Empty, missing.Count + ": " + string.Join(", ", missing));
        }
    }
}
