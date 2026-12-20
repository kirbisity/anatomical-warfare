using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>D56 B5: the flagship duels' card words, their start screen's and the loading card's, in English and Chinese from the ui strings.</summary>
    public class DuelWordsTests
    {
        private static bool HasHan(string text)
        {
            foreach (char c in text) if (c >= '\u4e00' && c <= '\u9fff') return true;
            return false;
        }

        [Test]
        public void EachDuelsCardWords_AreTheStringsInEitherLanguage_TheEnglishAsTheDataHasIt()
        {
            Strings en = TestData.LoadStrings(Lang.En), zh = TestData.LoadStrings(Lang.Zh);
            foreach (Duel duel in Duels.All)
            {
                Assert.That(duel.TitleIn(en), Is.EqualTo(duel.Title), duel.Key);
                Assert.That(duel.NoteIn(en), Is.EqualTo(duel.Note), duel.Key);
                Assert.That(duel.KickerIn(en), Is.EqualTo(duel.Kicker), duel.Key);
                foreach (string word in new[] { duel.TitleIn(zh), duel.NoteIn(zh), duel.KickerIn(zh), duel.ManIn(zh, 0), duel.ManIn(zh, 1) })
                    Assert.That(HasHan(word), Is.True, duel.Key + ": '" + word + "' is Chinese");
            }
            foreach (string key in new[] { "duel.watch", "duel.play", "duel.watchNote", "duel.playNote", "load.loading" })
            {
                Assert.That(en.T(key), Is.Not.EqualTo(key), key);
                Assert.That(HasHan(zh.T(key)), Is.True, key);
            }
            var name = new Dictionary<string, string> { ["name"] = "X" };
            Assert.That(en.T("duel.play", name), Is.EqualTo("Play X"));
            Assert.That(zh.T("duel.playNote", name), Does.Contain("X"));
        }

        [Test]
        public void ADuelsLoadingCard_HasItsCardsWords_InTheLanguageInForce()
        {
            Strings zh = TestData.LoadStrings(Lang.Zh);
            Duel duel = Duels.Find("duel-colosseum");
            GameRequest request = GameRequest.OfDuel(duel, 0);
            LoadInfo.ForRun(request, zh);
            Assert.That(request.Title, Is.EqualTo(duel.TitleIn(zh)));
            Assert.That(request.Kicker, Is.EqualTo(duel.KickerIn(zh)));
            Assert.That(request.Line, Is.EqualTo(duel.NoteIn(zh)));
            Assert.That(HasHan(request.Title), Is.True);
            Assert.That(request.EntryJson(), Is.Null, "a named duel is still no entry");
        }
    }
}
