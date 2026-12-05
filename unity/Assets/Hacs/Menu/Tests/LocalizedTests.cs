using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public class LocalizedTests
    {
        [Test]
        public void PickReadsTheLanguageAsked()
        {
            var text = new Localized("Rome", "罗马");
            Assert.That(text.Pick(Lang.En), Is.EqualTo("Rome"));
            Assert.That(text.Pick(Lang.Zh), Is.EqualTo("罗马"));
        }

        [Test]
        public void ChineseFallsBackToEnglishWhenEmptyOrMissing()
        {
            Assert.That(new Localized("Rome", "").Pick(Lang.Zh), Is.EqualTo("Rome"));
            Assert.That(new Localized("Rome", null).Pick(Lang.Zh), Is.EqualTo("Rome"));
        }

        [Test]
        public void EnglishNeverFallsBackToChinese()
        {
            Assert.That(new Localized("", "罗马").Pick(Lang.En), Is.EqualTo(""));
            Assert.That(new Localized(null, null).Pick(Lang.Zh), Is.EqualTo(""));
            Assert.That(default(Localized).Pick(Lang.Zh), Is.EqualTo(""));
        }
    }
}
