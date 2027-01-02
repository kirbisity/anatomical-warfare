using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The live HUD's and tutorial card's words: both languages everywhere, and a word for every order the host takes.</summary>
    public class HudWordsTests
    {
        [Test]
        public void EveryWord_HasBothLanguages_AndTheyDiffer()
        {
            int count = 0;
            foreach (string key in HudWords.Keys)
            {
                var both = HudWords.Both(key);
                Assert.That(both.En, Is.Not.Empty, key);
                Assert.That(both.Zh, Is.Not.Empty, key);
                Assert.That(both.Zh, Is.Not.EqualTo(both.En), key);
                count++;
            }
            Assert.That(count, Is.GreaterThan(30));
        }

        [Test]
        public void ABareHandedMansPause_SaysSo()
        {
            Assert.That(HudWords.Of(Lang.En, "story.steelNone"), Is.EqualTo("Your hands are bare. You have no weapon."));
            Assert.That(HudWords.Of(Lang.Zh, "story.steelNone"), Is.EqualTo("你手无寸铁。"));
        }

        [Test]
        public void TheDuelsResultLine_IsTheWebsInBothLanguages()
        {
            Assert.That(HudWords.Wins(Lang.En, "severed", "Maximus"), Is.EqualTo("Cut down — Maximus wins"));
            Assert.That(HudWords.Wins(Lang.Zh, "severed", "Maximus"), Is.EqualTo("斩杀——Maximus 胜"));
            Assert.That(HudWords.Wins(Lang.Zh, "bledOut", "X"), Is.EqualTo("流血而亡——X 胜"));
            Assert.That(HudWords.Wins(Lang.En, "nonsense", "X"), Is.EqualTo("KO — X wins"), "an unknown ending reads as a KO");
            Assert.That(HudWords.Of(Lang.En, "rematch"), Is.EqualTo("Rematch"));
            Assert.That(HudWords.Of(Lang.Zh, "rematch"), Is.EqualTo("再战一场"));
            Assert.That(HudWords.Of(Lang.Zh, "restart"), Is.EqualTo("重来"));
        }

        [Test]
        public void TheFightHudsOwnWords_AreTheWebsInBothLanguages()
        {
            Assert.That(HudWords.Of(Lang.Zh, "pause"), Is.EqualTo("暂停"));
            Assert.That(HudWords.Of(Lang.Zh, "kd.down"), Is.EqualTo("倒地"));
            Assert.That(HudWords.Of(Lang.En, "kd.count").Replace("{n}", "2"), Is.EqualTo("KD 2"));
            Assert.That(HudWords.Of(Lang.Zh, "playRed"), Is.EqualTo("操作红方"));
        }

        [Test]
        public void EveryOrderTheHostTakes_HasAWordInBoth_ExceptTheTwoPlacedSquadsOnes()
        {
            // HostSpec.CommandOrderKind's kinds (this assembly does not see the sim; the HUD's own loop is the one that reads HostSpec)
            foreach (string kind in new[] { "rally", "advance", "fallback", "charge", "hold", "free", "line", "wedge", "square", "crescent" })
            {
                Assert.That(HudWords.Order(Lang.En, kind), Is.Not.EqualTo(kind), kind);
                Assert.That(HudWords.Order(Lang.Zh, kind), Does.Not.Match("^[A-Za-z]"), kind);
            }
            Assert.That(HudWords.Order(Lang.En, "rally"), Is.EqualTo("To me"));
        }

        [Test]
        public void AnUnknownKey_ComesBackAsItself_AndAnUnknownOrderCapitalised()
        {
            Assert.That(HudWords.Of(Lang.Zh, "nonsense"), Is.EqualTo("nonsense"));
            Assert.That(HudWords.Order(Lang.En, "flank"), Is.EqualTo("Flank"));
        }

        [Test]
        public void TheRestOfTheFightHud_HasTheWebsWords_AndTheLogReadsAnEventInBoth()
        {
            Assert.That(HudWords.Of(Lang.En, "conclude"), Is.EqualTo("Conclude battle"));
            Assert.That(HudWords.Of(Lang.Zh, "conclude"), Is.EqualTo("结束战斗"));
            Assert.That(HudWords.Of(Lang.Zh, "camera.frameAll"), Is.EqualTo("全景"));
            Assert.That(HudWords.Of(Lang.En, "camera.following").Replace("{name}", "Brutus"), Is.EqualTo("Following Brutus"));
            Assert.That(HudLog.Line(Lang.En, "landed", "Ann", "Bo", "head"), Is.EqualTo("Ann hits Bo · head"));
            Assert.That(HudLog.Line(Lang.Zh, "staggered", "Ann", null, null), Is.EqualTo("Ann 踉跄"));
            Assert.That(HudLog.Line(Lang.En, "glance", "Ann", "Bo", null), Is.Null, "the web's log is silent on a glance");
        }
    }
}
