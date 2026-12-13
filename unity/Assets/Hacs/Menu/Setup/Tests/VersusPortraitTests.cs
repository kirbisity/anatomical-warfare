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
    }
}
