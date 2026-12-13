using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// A custom battle's choice of general for each side (MusterSheet.SetGeneral): it rides on the request's battle file as the man who `leads`, and the
    /// bout the host makes of the request has him as his side's commander, the man played where it is his side's.
    /// </summary>
    public class CustomGeneralTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static SetupDesk Desk => SetupDesk.Over(Content);

        private const int Men = 4;

        // A sheet with four men a side, in a row across each zone.
        private static MusterSheet Sheet()
        {
            SetupDesk desk = Desk;
            MusterSheet sheet = desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
            foreach (string corner in new[] { "red", "blue" })
            {
                sheet.Clear(corner);
                SideZone zone = sheet.Zone(corner);
                string unit = sheet.Units(corner)[0].Key;
                for (int i = 0; i < Men; i++) Assert.That(sheet.Add(corner, unit, (zone.MinX + zone.MaxX) / 2, -3 + 2 * i), Is.True, corner);
            }
            return sheet;
        }

        private static GameBout Bout(MusterSheet sheet)
        {
            GameRequest request = sheet.Request(seed: 3);
            return GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
        }

        private static List<Fighter> Of(GameBout bout, string corner)
        {
            var list = new List<Fighter>();
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == corner) list.Add(f);
            return list;
        }

        private static int CommanderIndex(GameBout bout, string corner)
        {
            List<Fighter> side = Of(bout, corner);
            double? id = bout.World.Commanders[corner];
            for (int i = 0; i < side.Count; i++) if (id == side[i].Id) return i;
            return -1;
        }

        [Test]
        public void TheChoice_IsReadBack_TakenBack_AndLostWithTheManWhoWasChosen()
        {
            MusterSheet sheet = Sheet();
            Assert.That(sheet.General("red"), Is.EqualTo(-1), "none chosen to begin with");
            Assert.That(sheet.SetGeneral("red", 2), Is.True);
            Assert.That(sheet.General("red"), Is.EqualTo(2));
            Assert.That(sheet.SetGeneral("red", Men), Is.False, "no such man");
            Assert.That(sheet.General("red"), Is.EqualTo(2), "a refused choice leaves the last");
            SideZone zone = sheet.Zone("red");
            Assert.That(sheet.Remove("red", (zone.MinX + zone.MaxX) / 2, -3, 0.5), Is.True, "the first man goes: the others move up");
            Assert.That(sheet.General("red"), Is.EqualTo(1), "he is the same man");
            Assert.That(sheet.SetGeneral("red", -1), Is.True);
            Assert.That(sheet.General("red"), Is.EqualTo(-1));
            Assert.That(sheet.SetGeneral("blue", 0), Is.True);
            sheet.Clear("blue");
            Assert.That(sheet.General("blue"), Is.EqualTo(-1), "a side cleared has no general");
        }

        [Test]
        public void ABattleCardsSheet_TakesNoChoice()
        {
            MusterSheet card = Desk.Battle("agincourt");
            Assert.That(card.SetGeneral("red", 0), Is.False);
            Assert.That(card.General("red"), Is.EqualTo(-1));
        }

        [Test]
        public void TheSidePlayedGeneral_IsTheManPlayed_AndHisSidesCommander()
        {
            MusterSheet sheet = Sheet();
            sheet.SetGeneral("red", 2);
            GameBout bout = Bout(sheet);
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("red"));
            Assert.That(bout.Setup.General.Index, Is.EqualTo(2));
            Assert.That(CommanderIndex(bout, "red"), Is.EqualTo(2));

            sheet.PlayAs = 1;
            sheet.SetGeneral("blue", 3);
            bout = Bout(sheet);
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("blue"));
            Assert.That(bout.Setup.General.Index, Is.EqualTo(3));
            Assert.That(CommanderIndex(bout, "blue"), Is.EqualTo(3));
        }

        [Test]
        public void TheOtherSidesGeneral_IsItsCommander_WhereverHeStands_AndNoneChosenLeavesTheSidesOwn()
        {
            MusterSheet sheet = Sheet();
            GameBout own = Bout(sheet);
            int ownBlue = CommanderIndex(own, "blue");

            // choose a blue man other than the one it would have had of itself
            int chosen = ownBlue == 2 ? 1 : 2;
            sheet.SetGeneral("blue", chosen);
            GameBout bout = Bout(sheet);
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("red"), "red is still the side played");
            Assert.That(CommanderIndex(bout, "blue"), Is.EqualTo(chosen), "the man chosen leads the side the player does not play");
        }
    }
}
