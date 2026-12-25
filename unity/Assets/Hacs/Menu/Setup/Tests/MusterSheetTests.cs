using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The battle setup (MusterSheet): what it starts from, what its calls do to a side's men and cost, and that its Fight request (the muster, or the
    /// custom battle's file) starts a battle whose men stand where the sheet put them, both for a battle card and for a custom battle.
    /// </summary>
    public class MusterSheetTests
    {
        private const string Battle = "agincourt";
        private static GameContent Content => SetupFixture.Content;

        private static SetupDesk Desk => SetupDesk.Over(Content);

        private static List<Fighter> Of(GameBout bout, string corner)
        {
            var list = new List<Fighter>();
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == corner) list.Add(f);
            return list;
        }

        // ---- a battle card's setup ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void ABattlesSheet_StartsFromTheCardsArmies_InsideEachSidesZone_AndPricesThem()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            Assert.That(sheet.IsCustom, Is.False);
            foreach (string corner in new[] { "red", "blue" })
            {
                IReadOnlyList<PlacedMan> men = sheet.Men(corner);
                SideZone zone = sheet.Zone(corner);
                Assert.That(men.Count, Is.GreaterThan(0), corner + " has an army to begin with");
                Assert.That(sheet.Count(corner), Is.EqualTo(men.Count));
                foreach (PlacedMan man in men)
                {
                    Assert.That(man.X, Is.InRange(zone.MinX - 0.01, zone.MaxX + 0.01), corner);
                    Assert.That(man.Z, Is.InRange(zone.MinZ - 0.01, zone.MaxZ + 0.01), corner);
                }
                Assert.That(sheet.Cost(corner).Total, Is.GreaterThan(0), corner);
                Assert.That(sheet.Cost(corner).Men, Is.EqualTo(men.Count));
            }
            Assert.That(sheet.HalfX, Is.GreaterThan(0));
            Assert.That(sheet.CanFight);
        }

        [Test]
        public void PlacingAMan_AddsHimAndHisCost_AndOutsideTheZoneIsRefused()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            sheet.Clear("red");
            Assert.That(sheet.Count("red"), Is.EqualTo(0));
            Assert.That(sheet.Cost("red").Total, Is.EqualTo(0));
            Assert.That(sheet.CanFight, Is.False, "a side with no men cannot fight");

            SideZone zone = sheet.Zone("red");
            UnitOption unit = sheet.Units("red")[0];
            double x = (zone.MinX + zone.MaxX) / 2, z = (zone.MinZ + zone.MaxZ) / 2;
            Assert.That(sheet.Add("red", unit.Key, x, z), Is.True);
            Assert.That(sheet.Count("red"), Is.EqualTo(1));
            Assert.That(sheet.Cost("red").Total, Is.GreaterThan(0));
            Assert.That(sheet.Add("red", unit.Key, sheet.Zone("blue").MaxX, z), Is.False, "the other side's ground is no place for him");
            Assert.That(sheet.Count("red"), Is.EqualTo(1));
            Assert.That(sheet.Add("red", unit.Key, x, z + 2), Is.True);
            double two = sheet.Cost("red").Total;
            Assert.That(sheet.Remove("red", x, z + 2, 0.5), Is.True);
            Assert.That(sheet.Cost("red").Total, Is.LessThan(two));
            Assert.That(sheet.Remove("red", x + 50, z, 0.5), Is.False, "none near enough");
            Assert.That(() => sheet.Add("red", "no.such.unit", x, z), Throws.ArgumentException);
        }

        [Test]
        public void ABoxDragged_FillsTheZoneWithMen_ResetPutsTheSideBack_AndAFormationKeepsTheMen()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            int before = sheet.Count("red");
            SideZone zone = sheet.Zone("red");
            sheet.Clear("red");
            UnitOption unit = sheet.Units("red")[0];
            int put = sheet.Fill("red", unit.Key, zone.MinX, zone.MinZ, zone.MinX + 8, zone.MinZ + 8);
            Assert.That(put, Is.GreaterThan(1));
            Assert.That(sheet.Count("red"), Is.EqualTo(put));
            foreach (PlacedMan man in sheet.Men("red")) Assert.That(man.X, Is.InRange(zone.MinX - 0.01, zone.MaxX + 0.01));

            foreach (FormationOption formation in sheet.Formations)
            {
                sheet.DrawUp("red", formation.Key);
                Assert.That(sheet.Count("red"), Is.EqualTo(put), formation.Key);
            }
            sheet.Reset("red");
            Assert.That(sheet.Count("red"), Is.EqualTo(before));
        }

        [Test]
        public void TheCaps_StopMoreMenThanTheLevelHolds()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            SideZone zone = sheet.Zone("red");
            sheet.Clear("red");
            Assert.That(sheet.Room("red"), Is.LessThanOrEqualTo(sheet.SideCap));
            int room = sheet.Room("red");
            int put = sheet.Fill("red", sheet.Units("red")[0].Key, zone.MinX, zone.MinZ, zone.MaxX, zone.MaxZ);
            Assert.That(put, Is.LessThanOrEqualTo(room));
            Assert.That(sheet.Count("red"), Is.LessThanOrEqualTo(sheet.SideCap));
        }

        [Test]
        public void FightOnABattle_StartsItWithTheMenWhereTheSheetPutThem()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            foreach (string corner in new[] { "red", "blue" }) sheet.Clear(corner);
            for (int i = 0; i < 3; i++)
            {
                SideZone red = sheet.Zone("red"), blue = sheet.Zone("blue");
                Assert.That(sheet.Add("red", sheet.Units("red")[0].Key, (red.MinX + red.MaxX) / 2, -6 + 6 * i), Is.True);
                Assert.That(sheet.Add("blue", sheet.Units("blue")[0].Key, (blue.MinX + blue.MaxX) / 2, -6 + 6 * i), Is.True);
            }
            sheet.PlayAs = 1;
            GameRequest request = sheet.Request(seed: 3);
            Assert.That(request.Mode, Is.EqualTo(GameModeKeys.Battle));
            Assert.That(request.Key, Is.EqualTo(Battle));
            Assert.That(request.PlayAs, Is.EqualTo(1));
            Assert.That(request.MusterJson, Is.EqualTo(sheet.Save()));

            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            List<Fighter> red2 = Of(bout, "red"), blue2 = Of(bout, "blue");
            Assert.That(red2.Count, Is.EqualTo(3));
            Assert.That(blue2.Count, Is.EqualTo(3));
            IReadOnlyList<PlacedMan> placed = sheet.Men("red");
            for (int i = 0; i < 3; i++)
            {
                Assert.That(red2[i].X[P.Pelvis * 3], Is.EqualTo(placed[i].X).Within(1.0), "red man " + i);
                Assert.That(SimSpace.Plan(red2[i].X[P.Pelvis * 3 + 2]), Is.EqualTo(placed[i].Z).Within(1.0), "red man " + i);
            }
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("blue"), "the side asked for is played");
        }

        [Test]
        public void ASheetWithAnEmptySide_WillNotFight()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            sheet.Clear("blue");
            Assert.That(() => sheet.Request(), Throws.InvalidOperationException);
        }

        [Test]
        public void TheCostOfASheetsSide_IsTheArmyCostOfItsMen()
        {
            MusterSheet sheet = Desk.Battle(Battle);
            SideZone zone = sheet.Zone("red");
            sheet.Clear("red");
            UnitOption unit = sheet.Units("red")[0];
            sheet.Add("red", unit.Key, zone.MinX + 2, 0);
            sheet.Add("red", unit.Key, zone.MinX + 2, 3);
            GameBout bout = GameEntries.Create(GameEntry.Parse(sheet.Request().EntryJson()), 1, Content, null, 0);
            Assert.That(sheet.Cost("red").Total, Is.EqualTo(2 * unit.Cost).Within(2 * unit.Cost * 0.5), "two men of a unit cost about twice one (each man varies a little)");
            Assert.That(Of(bout, "red").Count, Is.EqualTo(2));
        }

        // ---- a custom battle's setup ---------------------------------------------------------------------------------------------------------------

        private static MusterSheet CustomSheet()
        {
            SetupDesk desk = Desk;
            return desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
        }

        [Test]
        public void ACustomSheet_HasTheGroundsFactionsUnits_AndMenToBeginWith()
        {
            MusterSheet sheet = CustomSheet();
            Assert.That(sheet.IsCustom);
            foreach (string corner in new[] { "red", "blue" })
            {
                Assert.That(sheet.Units(corner).Count, Is.GreaterThan(0), corner);
                Assert.That(sheet.Count(corner), Is.GreaterThan(0), corner);
                Assert.That(sheet.Cost(corner).Total, Is.GreaterThan(0), corner);
            }
            Assert.That(Desk.MapLabel(Desk.Grounds[0]), Is.Not.Empty);
        }

        [Test]
        public void FightOnACustomBattle_StartsItWithTheMenAsPlaced_AndTheSidePlayed()
        {
            MusterSheet sheet = CustomSheet();
            SideZone zone = sheet.Zone("red");
            sheet.Clear("red");
            sheet.Clear("blue");
            UnitOption redUnit = sheet.Units("red")[0], blueUnit = sheet.Units("blue")[0];
            double x = (zone.MinX + zone.MaxX) / 2;
            Assert.That(sheet.Add("red", redUnit.Key, x, -2), Is.True);
            Assert.That(sheet.Add("red", redUnit.Key, x, 2), Is.True);
            SideZone far = sheet.Zone("blue");
            Assert.That(sheet.Add("blue", blueUnit.Key, (far.MinX + far.MaxX) / 2, 0), Is.True);
            sheet.PlayAs = 1;

            GameRequest request = sheet.Request(seed: 2);
            Assert.That(request.Mode, Is.EqualTo(GameModeKeys.Custom));
            Assert.That(request.BattleJson, Is.Not.Null);
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            Assert.That(Of(bout, "red").Count, Is.EqualTo(2));
            Assert.That(Of(bout, "blue").Count, Is.EqualTo(1));
            Assert.That(SimSpace.Plan(Of(bout, "red")[0].X[P.Pelvis * 3 + 2]), Is.EqualTo(-2).Within(1.0));
            Assert.That(SimSpace.Plan(Of(bout, "red")[1].X[P.Pelvis * 3 + 2]), Is.EqualTo(2).Within(1.0));
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("blue"));
        }

        [Test]
        public void EveryGround_OpensASheetWithZonesOnItsFloor()
        {
            SetupDesk desk = Desk;
            Assert.That(desk.Grounds.Count, Is.GreaterThan(0));
            foreach (string map in desk.Grounds)
            {
                MusterSheet sheet = desk.Custom(map, desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
                SideZone red = sheet.Zone("red"), blue = sheet.Zone("blue");
                Assert.That(red.MaxX, Is.LessThanOrEqualTo(sheet.HalfX + 0.01), map);
                Assert.That(blue.MaxZ, Is.LessThanOrEqualTo(sheet.HalfZ + 0.01), map);
                Assert.That(sheet.CanFight, map);
            }
        }
    }
}
