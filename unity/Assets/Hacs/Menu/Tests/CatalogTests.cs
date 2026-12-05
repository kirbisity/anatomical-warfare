using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// Ports test/levelmode-menu.test.js L69-100 ('Battle Mode opens on the custom battle and the tutorial, then the wars'):
    /// the data assertions (the DOM ones belong to the Battle Mode screen, S5).
    /// </summary>
    public class CatalogTests
    {
        private static IReadOnlyList<War> Wars() => TestData.Catalog().Wars();

        [Test]
        public void EveryBattleIsInOneWarOnce()
        {
            var catalog = TestData.Catalog();
            var inWars = catalog.Wars().SelectMany(war => war.BattleKeys).ToList();
            inWars.Sort(string.CompareOrdinal);
            var all = catalog.Battles.Keys.ToList();
            all.Sort(string.CompareOrdinal);
            Assert.That(inWars, Is.EqualTo(all));
        }

        [Test]
        public void EveryBattleIsFiledUnderAWar()
        {
            Assert.That(Wars().Any(war => war.Key == "other"), Is.False, "every battle filed under a war");
        }

        [Test]
        public void WokouWithQiJiguangAndSarhuWithNanjing()
        {
            var wars = Wars();
            string WarOf(string key) => wars.First(war => war.BattleKeys.Contains(key)).Key;
            Assert.That(WarOf("wokou"), Is.EqualTo(WarOf("qiJiguang")));
            Assert.That(WarOf("sarhu"), Is.EqualTo(WarOf("nanjing")));
        }

        [Test]
        public void ABattleInNoWarShowsUnderOtherBattles()
        {
            // battleBranches({ ...SCENARIOS, newBattle: {} }): the same catalog with one more battle.
            string json = TestData.Read("catalog.json");
            const string head = "\"battles\": {";
            Assert.That(json.IndexOf(head, StringComparison.Ordinal), Is.GreaterThan(-1));
            string withNew = json.Replace(head, head + "\"newBattle\": {\"title\": \"New\", \"place\": \"Here\", \"hasCast\": false},");
            var wars = MenuCatalog.FromJson(withNew).Wars();
            Assert.That(wars.Last().Key, Is.EqualTo("other"));
            Assert.That(wars.Last().BattleKeys, Is.EqualTo(new[] { "newBattle" }));
            Assert.That(wars.Last().Title.En, Is.EqualTo("Other battles"));
            Assert.That(wars.Last().Years.Pick(Lang.Zh), Is.EqualTo(""));
        }

        [Test]
        public void WarsKeepTheirOrderAndTexts()
        {
            var wars = Wars();
            Assert.That(wars.Select(war => war.Title.En), Is.EqualTo(new[]
            {
                "Rome and its enemies", "Han and the Xiongnu", "The Crusades and the Order of St John", "The Mongol wars",
                "Late medieval Europe", "The conquest of the Americas", "The wokou wars", "Japan's wars", "The fall of the Ming",
                "The Opium War", "Modern and sport",
            }), "one card a war, in order (levelmode-menu.test.js L79's data half)");
            Assert.That(wars[0].Key, Is.EqualTo("rome"));
            Assert.That(wars[0].Title.En, Is.EqualTo("Rome and its enemies"));
            Assert.That(wars[0].Title.Pick(Lang.Zh), Is.EqualTo("罗马与其敌"));
            Assert.That(wars[0].Years.En, Is.EqualTo("53 BC – 451"));
            Assert.That(wars[0].BattleKeys, Is.EqualTo(new[] { "carrhae", "catalaunian", "legion" }));
            Assert.That(wars[0].Emblems, Is.EqualTo(new[] { "romans", "parthians" }));
            Assert.That(wars[0].Poster, Is.Null);
            Assert.That(wars.Single(war => war.Key == "mongols").Poster, Is.EqualTo("map-field"));
        }

        /// <summary>
        /// The cards against the source's own battleBranches(SCENARIOS) (Tests/Golden/wars.json, written by unity/Tools~/export-menu-golden.mjs):
        /// their order, each war's battles (rome: 3, "53 BC – 451", romans and parthians), its years in both languages and its emblems.
        /// </summary>
        [Test]
        public void WarCardsMatchTheSource()
        {
            var golden = Json.Array(Json.Object(Json.Parse(TestData.ReadGolden("wars.json")), "wars.json")["wars"], "wars");
            var wars = Wars();
            Assert.That(wars.Count, Is.EqualTo(golden.Count), "one card per branch the source shows");
            for (int i = 0; i < golden.Count; i++)
            {
                var expect = Json.Object(golden[i], "wars[" + i + "]");
                var years = Json.Object(expect["years"], "years");
                string key = Json.String(expect["key"], "key");
                Assert.That(wars[i].Key, Is.EqualTo(key), "card " + i);
                Assert.That(wars[i].Years.En, Is.EqualTo(Json.String(years["en"], "en")), key + " years");
                Assert.That(wars[i].Years.Zh, Is.EqualTo(Json.String(years["zh"], "zh")), key + " years (zh)");
                Assert.That(wars[i].BattleKeys, Is.EqualTo(Json.Array(expect["battles"], "battles").Cast<string>()), key + " battles");
                Assert.That(wars[i].Emblems, Is.EqualTo(Json.Array(expect["emblems"], "emblems").Cast<string>()), key + " emblems");
            }
            Assert.That(wars[0].BattleKeys.Count, Is.EqualTo(3), "rome has three battles");
        }

        [Test]
        public void BattlesCarryTitlePlaceAndCast()
        {
            var battle = TestData.Catalog().Battles["qiJiguang"];
            Assert.That(battle.Key, Is.EqualTo("qiJiguang"));
            Assert.That(battle.Title, Is.EqualTo("Qi Jiguang's army"));
            Assert.That(battle.Place, Is.EqualTo("Taizhou, Zhejiang · 1561"));
            Assert.That(battle.HasCast, Is.True);
        }

        [Test]
        public void WarsDropBattlesTheCatalogLacks()
        {
            // A war whose battles are all missing is left out; one with some keeps those it has (battleBranches filters by scenarios[key]).
            const string json = @"{
              ""battles"": { ""a"": { ""title"": ""A"", ""place"": ""P"", ""hasCast"": false } },
              ""wars"": [
                { ""key"": ""w1"", ""title"": { ""en"": ""One"", ""zh"": """" }, ""years"": { ""en"": ""1"", ""zh"": """" }, ""blurb"": { ""en"": ""b"", ""zh"": """" }, ""battles"": [""a"", ""gone""], ""emblems"": [] },
                { ""key"": ""w2"", ""title"": { ""en"": ""Two"", ""zh"": """" }, ""years"": { ""en"": ""2"", ""zh"": """" }, ""blurb"": { ""en"": ""b"", ""zh"": """" }, ""battles"": [""gone""], ""emblems"": [] }
              ],
              ""other"": { ""key"": ""other"", ""title"": { ""en"": ""Other"", ""zh"": """" }, ""years"": null, ""blurb"": { ""en"": ""o"", ""zh"": """" }, ""battles"": [], ""emblems"": [""region:nonHistorical""] }
            }";
            var wars = MenuCatalog.FromJson(json).Wars();
            Assert.That(wars.Select(war => war.Key), Is.EqualTo(new[] { "w1" }));
            Assert.That(wars[0].BattleKeys, Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void TheCustomBattleCardIsExported()
        {
            // src/custombattle.js CUSTOM_BATTLE: key 'custom' (L32), title 'Custom Battle' (L33)
            CustomBattle custom = TestData.Catalog().Custom;
            Assert.That(custom.Key, Is.EqualTo("custom"));
            Assert.That(custom.Title, Is.EqualTo("Custom Battle"));
            Assert.That(MenuCatalog.FromJson(@"{ ""battles"": {}, ""wars"": [], ""other"": { ""key"": ""o"", ""title"": { ""en"": """", ""zh"": """" }, ""years"": null, ""blurb"": { ""en"": """", ""zh"": """" }, ""battles"": [], ""emblems"": [] } }").Custom, Is.Null);
        }

        [Test]
        public void MissingFieldsFailLoudly()
        {
            Assert.Throws<FormatException>(() => MenuCatalog.FromJson("{}"));
            Assert.Throws<FormatException>(() => MenuCatalog.FromJson("[]"));
        }
    }
}
