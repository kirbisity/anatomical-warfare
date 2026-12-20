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
