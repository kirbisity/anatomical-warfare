using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The placement screen puts nobody where the battle will not take him: held at the edge of his side's ground, never on another man, on every ground.</summary>
    public class HeldGroundTests
    {
        private static IEnumerable<string> Maps() => SetupFixture.Content.Custom.MapKeys();
        private static MusterSheet Sheet(string map) => MusterSheet.ForCustom(SetupFixture.Content, map, "ming", "japanese");

        private static double Least(IReadOnlyList<PlacedMan> men)
        {
            double least = double.PositiveInfinity;
            for (int i = 0; i < men.Count; i++)
                for (int j = 0; j < i; j++) least = Math.Min(least, Math.Sqrt(Math.Pow(men[i].X - men[j].X, 2) + Math.Pow(men[i].Z - men[j].Z, 2)));
            return least;
        }

        private static void AllStandWell(MusterSheet sheet, string corner, string when)
        {
            SideZone zone = sheet.Zone(corner);
            foreach (PlacedMan man in sheet.Men(corner)) Assert.That(man.X >= zone.MinX - 1e-9 && man.X <= zone.MaxX + 1e-9 && man.Z >= zone.MinZ - 1e-9 && man.Z <= zone.MaxZ + 1e-9, corner + " " + when + ": " + man.X + ", " + man.Z);
            Assert.That(Least(sheet.Men(corner)), Is.GreaterThanOrEqualTo(Muster.BodyWidth - 1e-9), corner + " " + when);
        }

        [TestCaseSource(nameof(Maps))]
        public void NobodyIsPutPastTheEdgeNorOnAnotherMan(string map)
        {
            MusterSheet sheet = Sheet(map);
            foreach (string corner in new[] { "red", "blue" })
            {
                AllStandWell(sheet, corner, "as it opens");
                SideZone zone = sheet.Zone(corner);
                (double x, double z) = sheet.Held(corner, zone.MaxX + 50, zone.MinZ - 50);
                Assert.That(x, Is.EqualTo(zone.MaxX));
                Assert.That(z, Is.EqualTo(zone.MinZ));
                Assert.That(sheet.MoveMan(corner, 0, x, z) && sheet.MoveMan(corner, 1, x, z), Is.True);
                AllStandWell(sheet, corner, "two men dragged to one corner");
                string unit = sheet.Units(corner)[0].Key;
                sheet.Clear(corner);
                Assert.That(sheet.Fill(corner, unit, zone.MinX - 90, zone.MinZ - 90, zone.MinX + 4, zone.MinZ + 4), Is.GreaterThan(0));
                sheet.Fill(corner, unit, zone.MinX, zone.MinZ, zone.MinX + 4, zone.MinZ + 4);
                AllStandWell(sheet, corner, "a block drawn twice over one place");
                foreach (FormationOption shape in sheet.Formations) { sheet.DrawUp(corner, shape.Key); AllStandWell(sheet, corner, shape.Key); }
            }
        }

        [Test]
        public void AFilesMenPastTheirGroundAreShownWhereTheyWillFight()
        {
            CustomBattles custom = SetupFixture.Content.Custom;
            LevelPlain file = custom.FirstBattle(), men = file["sides"]["red"]["men"];
            var far = new List<LevelPlain>();
            for (int i = 0; i < men.Count; i++) far.Add(men[i].With(("at", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(men[i]["at"][0].Number() - 300), men[i]["at"][1] }))));
            file = file.With(("sides", file["sides"].With(("red", file["sides"]["red"].With(("men", LevelPlain.Array(far)))))));
            MusterSheet sheet = MusterSheet.OfCustom(SetupFixture.Content, file);
            AllStandWell(sheet, "red", "from a file");
            IReadOnlyList<PlacedMan> shown = sheet.Men("red");
            for (int i = 1; i < shown.Count; i++) Assert.That(shown[i].X - shown[0].X, Is.EqualTo(men[i]["at"][0].Number() - men[0]["at"][0].Number()).Within(1e-6), "as they were drawn up");
        }
    }
}
