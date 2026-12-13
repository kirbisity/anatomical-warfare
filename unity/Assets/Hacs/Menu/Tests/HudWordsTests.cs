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
    }
}
