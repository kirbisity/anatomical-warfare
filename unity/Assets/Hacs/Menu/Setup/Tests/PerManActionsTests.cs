using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The setup's per-man actions the map's tap uses (muster move him, remove, make general) and the budget line's numbers.</summary>
    public class PerManActionsTests
    {
        private static SetupDesk Desk => SetupDesk.Over(SetupFixture.Content);

        private static MusterSheet Sheet() => Desk.Custom(Desk.Grounds[0], Desk.Factions.Factions[0].Key, Desk.Factions.Factions[1].Key);

        [Test]
        public void AManIsFoundNearAPoint_AndTakenAwayByHisIndex()
        {
            MusterSheet sheet = Sheet();
            int men = sheet.Count("red");
            Assert.That(men, Is.GreaterThan(1));
            PlacedMan one = sheet.Men("red")[1];
            Assert.That(sheet.ManAt("red", one.X, one.Z, 0.3), Is.GreaterThanOrEqualTo(0));
            Assert.That(sheet.ManAt("red", 1e6, 1e6, 0.3), Is.EqualTo(-1));
            Assert.That(sheet.RemoveAt("red", 1), Is.True);
            Assert.That(sheet.Count("red"), Is.EqualTo(men - 1));
            Assert.That(sheet.RemoveAt("red", 9999), Is.False);
            Assert.That(sheet.IsGenerated("red"), Is.False, "a side taken in hand is no longer the game's to roll");
        }

        [Test]
        public void MovingAMan_KeepsHimInHisSidesGround_AndRefusesAnotherSides()
        {
            MusterSheet sheet = Sheet();
            SideZone red = sheet.Zone("red"), blue = sheet.Zone("blue");
            double x = (red.MinX + red.MaxX) / 2, z = (red.MinZ + red.MaxZ) / 2;
            string unit = sheet.Men("red")[0].Unit;
            int men = sheet.Count("red");
            Assert.That(sheet.MoveMan("red", 0, x, z), Is.True);
            PlacedMan moved = sheet.Men("red")[0];
            Assert.That(moved.X, Is.EqualTo(x).Within(1e-6));
            Assert.That(moved.Unit, Is.EqualTo(unit), "the same man, only elsewhere");
            Assert.That(sheet.Count("red"), Is.EqualTo(men));
            Assert.That(sheet.MoveMan("red", 0, (blue.MinX + blue.MaxX) / 2, (blue.MinZ + blue.MaxZ) / 2), Is.False);
            Assert.That(sheet.OnGround("blue", (blue.MinX + blue.MaxX) / 2, (blue.MinZ + blue.MaxZ) / 2), Is.True);
            Assert.That(sheet.OnGround("red", (blue.MinX + blue.MaxX) / 2, (blue.MinZ + blue.MaxZ) / 2), Is.False);
        }

        [Test]
        public void TheGeneralFollowsTheManNotTheIndex_WhenAnotherIsTakenAway()
        {
            MusterSheet sheet = Sheet();
            Assert.That(sheet.SetGeneral("red", 3), Is.True);
            Assert.That(sheet.General("red"), Is.EqualTo(3));
            sheet.RemoveAt("red", 0);
            Assert.That(sheet.General("red"), Is.EqualTo(2));
        }

        [Test]
        public void TheEnemyBudget_IsThePlayersCostTimesTheScale_AndTheEnemyRolledIsGenerated()
        {
            MusterSheet sheet = Sheet();
            sheet.SetBudgetScale(2);
            Assert.That(sheet.PlayerCorner, Is.EqualTo("red"));
            Assert.That(sheet.EnemyBudget, Is.EqualTo(sheet.Cost("red").Total * 2).Within(1e-6));
            sheet.Roll("blue");
            Assert.That(sheet.IsGenerated("blue"), Is.True);
            sheet.PlayAs = 1;
            Assert.That(sheet.PlayerCorner, Is.EqualTo("blue"));
        }
    }
}
