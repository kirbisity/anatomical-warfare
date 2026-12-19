using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The side pick on the sheet: a custom battle fought as red, as blue or watched, and what the host makes of each.</summary>
    public class SidePickSheetTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static MusterSheet Sheet()
        {
            SetupDesk desk = SetupDesk.Over(Content);
            MusterSheet sheet = desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
            foreach (string corner in new[] { "red", "blue" })
            {
                sheet.Clear(corner);
                SideZone zone = sheet.Zone(corner);
                string unit = sheet.Units(corner)[0].Key;
                for (int i = 0; i < 3; i++) Assert.That(sheet.Add(corner, unit, (zone.MinX + zone.MaxX) / 2, -3 + 2 * i), Is.True, corner);
            }
            return sheet;
        }

        private static GameBout Bout(GameRequest request) =>
            GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);

        private static string CornerOf(GameBout bout, int id)
        {
            foreach (Fighter f in bout.World.Fighters) if (f.Id == id) return f.Corner;
            return null;
        }

        [Test]
        public void PlayingRedBlueOrWatching_IsTheRequestsSide_AndTheHostPlaysThatSideOrNone()
        {
            MusterSheet sheet = Sheet();
            Assert.That(sheet.Watching, Is.False);

            sheet.PlayAs = 0;
            GameRequest red = sheet.Request(5);
            Assert.That(red.PlayAs, Is.EqualTo(0));
            GameBout redBout = Bout(red);
            Assert.That(CornerOf(redBout, redBout.PlayerOf(red.PlayAs)), Is.EqualTo("red"));

            sheet.PlayAs = 1;
            GameRequest blue = sheet.Request(5);
            Assert.That(blue.PlayAs, Is.EqualTo(1));
            GameBout blueBout = Bout(blue);
            Assert.That(CornerOf(blueBout, blueBout.PlayerOf(blue.PlayAs)), Is.EqualTo("blue"));

            sheet.PlayAs = MusterSheet.Watch;
            Assert.That(sheet.Watching, Is.True);
            GameRequest watch = sheet.Request(5);
            Assert.That(watch.PlayAs, Is.EqualTo(-1));
            Assert.That(Bout(watch).PlayerOf(watch.PlayAs), Is.EqualTo(-1), "nobody is the player's");
            Assert.That(sheet.Save(), Is.Not.Empty, "a sheet watched still saves");
        }
    }
}
