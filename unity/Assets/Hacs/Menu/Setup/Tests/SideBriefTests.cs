using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>What the side pick and the loading card say of a setup: each side's lead, faction and men; a custom battle's ground and line; every other mode's card.</summary>
    public class SideBriefTests
    {
        [Test]
        public void ABattleCardsSidesNameTheirLeadFactionAndMen()
        {
            MusterSheet sheet = SetupDesk.Over(SetupFixture.Content).Battle("agincourt");
            foreach (string corner in new[] { "red", "blue" })
            {
                SideBrief brief = sheet.Brief(corner);
                Assert.That(brief.Count, Is.EqualTo(sheet.Count(corner)), corner);
                Assert.That(brief.Count, Is.GreaterThan(0), corner);
                Assert.That(brief.Lead, Is.Not.Empty, corner);
                Assert.That(brief.Faction, Is.Not.Empty, corner);
            }
            Assert.That(sheet.PlaceName, Is.Null, "a battle card's place is the catalog's");
        }

        [Test]
        public void ACustomBattleHasItsGroundAndLineInBothLanguages()
        {
            SetupDesk desk = SetupDesk.Over(SetupFixture.Content);
            MusterSheet sheet = desk.Custom(desk.Grounds[0], desk.Factions.Factions[0].Key, desk.Factions.Factions[1].Key);
            Assert.That(sheet.PlaceName, Is.Not.Null.And.Not.Empty);
            Assert.That(sheet.Blurb.En, Is.Not.Empty);
            Assert.That(sheet.Blurb.Zh, Is.Not.Empty);
            Assert.That(sheet.Brief("red").Faction, Is.Not.Empty);

            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
            {
                GameRequest request = GameRequest.Custom();
                LoadInfo.ForCustom(request, sheet.PlaceName, sheet.Blurb, Strings.FromJson(SetupFixture.ReadMenuData("ui-strings.json"), SetupFixture.ReadMenuData("names.json"), lang));
                Assert.That(request.Kicker, Is.Not.Empty, lang.ToString());
                Assert.That(request.Line, Is.EqualTo(sheet.Blurb.Pick(lang)), lang.ToString());
            }
        }

        [Test]
        public void TheOtherModesGetTheirLoadingCards_InBothLanguages()
        {
            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
            {
                Strings strings = Strings.FromJson(SetupFixture.ReadMenuData("ui-strings.json"), SetupFixture.ReadMenuData("names.json"), lang);

                GameRequest versus = GameRequest.Versus("plate", "tosei", "colosseum");
                versus.Title = "Plate knight against Tosei samurai";
                LoadInfo.ForRun(versus, strings);
                Assert.That(versus.Kicker, Is.EqualTo(strings.T("menu.home.versus.title")), lang.ToString());
                Assert.That(versus.Title, Is.EqualTo(strings.T("load.versus", new System.Collections.Generic.Dictionary<string, string>
                    { ["red"] = strings.Name("Plate knight"), ["blue"] = strings.Name("Tosei samurai") })), lang.ToString());

                GameRequest sandbox = GameRequest.Sandbox(new[] { "murmillo" }, new[] { "retiarius" });
                LoadInfo.ForRun(sandbox, strings);
                Assert.That(sandbox.Title, Is.EqualTo(strings.T("menu.home.sandbox.title")), lang.ToString());

                GameRequest bench = GameRequest.Bench("murmillo");
                LoadInfo.ForRun(bench, strings);
                Assert.That(bench.Kicker, Is.EqualTo(strings.T("bench.kicker")), lang.ToString());
                Assert.That(bench.Title, Does.Not.StartWith("Test bench"), lang.ToString());

                GameRequest tutorial = GameRequest.Tutorial("battle");
                LoadInfo.ForRun(tutorial, strings);
                Assert.That(tutorial.Title, Is.EqualTo(strings.T("tutorial.battle")), lang.ToString());

                GameRequest again = versus.Rematch(2);
                LoadInfo.ForRun(again, strings);
                Assert.That(again.Title, Is.EqualTo(versus.Title), "a rematch's card is not worded twice");
            }
        }
    }
}
