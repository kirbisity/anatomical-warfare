using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public class StringsTests
    {
        private const string Ui = @"{
          ""a.plain"": { ""en"": ""Plain"", ""zh"": ""朴素"" },
          ""a.vars"": { ""en"": ""Level {level} · {region}"", ""zh"": ""第{level}关 · {region}"" },
          ""a.nozh"": { ""en"": ""Only English {n}"", ""zh"": """" },
          ""a.odd"": { ""en"": ""{} {a-b} {open {x} {x"", ""zh"": """" }
        }";

        private const string Names = @"{
          ""Hattin"": ""哈丁"",
          ""Knights Templar — mail and helm"": ""圣殿骑士——锁子甲、桶盔""
        }";

        private static Strings Make(Lang lang) => Strings.FromJson(Ui, Names, lang);

        private static IReadOnlyDictionary<string, string> V(params string[] pairs)
        {
            var map = new Dictionary<string, string>();
            for (int i = 0; i < pairs.Length; i += 2) map[pairs[i]] = pairs[i + 1];
            return map;
        }

        [Test]
        public void TReadsTheLanguageInForce()
        {
            var s = Make(Lang.En);
            Assert.That(s.T("a.plain"), Is.EqualTo("Plain"));
            s.SetLang(Lang.Zh);
            Assert.That(s.T("a.plain"), Is.EqualTo("朴素"));
        }

        [Test]
        public void TFillsPlaceholdersFromVars()
        {
            var s = Make(Lang.En);
            Assert.That(s.T("a.vars", V("level", "3", "region", "Asia")), Is.EqualTo("Level 3 · Asia"));
            s.SetLang(Lang.Zh);
            Assert.That(s.T("a.vars", V("level", "3", "region", "亚洲")), Is.EqualTo("第3关 · 亚洲"));
        }

        [Test]
        public void ATemplateKeepsAPlaceholderItHasNoVarFor()
        {
            var s = Make(Lang.En);
            Assert.That(s.T("a.vars", V("level", "3")), Is.EqualTo("Level 3 · {region}"));
            Assert.That(s.T("a.vars"), Is.EqualTo("Level {level} · {region}"), "no vars: the template as it is");
            Assert.That(s.T("a.vars", V()), Is.EqualTo("Level {level} · {region}"));
        }

        [Test]
        public void OnlyWellFormedPlaceholdersAreFilled()
        {
            var s = Make(Lang.En);
            Assert.That(s.T("a.odd", V("a-b", "X", "x", "Y")), Is.EqualTo("{} {a-b} {open Y {x"));
        }

        [Test]
        public void AnUnknownKeyComesBackAsTheKey()
        {
            var s = Make(Lang.Zh);
            Assert.That(s.T("no.such.key"), Is.EqualTo("no.such.key"));
            Assert.That(s.T("no.such.key", V("x", "1")), Is.EqualTo("no.such.key"));
            Assert.That(s.T(""), Is.EqualTo(""));
        }

        [Test]
        public void ChineseFallsBackToEnglishWhenEmpty()
        {
            var s = Make(Lang.Zh);
            Assert.That(s.T("a.nozh", V("n", "2")), Is.EqualTo("Only English 2"));
        }

        [Test]
        public void NameIsEnglishInEnglishAndChineseInChinese()
        {
            var s = Make(Lang.En);
            Assert.That(s.Name("Hattin"), Is.EqualTo("Hattin"));
            s.SetLang(Lang.Zh);
            Assert.That(s.Name("Hattin"), Is.EqualTo("哈丁"));
            Assert.That(s.Name("Unlisted"), Is.EqualTo("Unlisted"), "no Chinese: the English as it is");
            Assert.That(s.Name(null), Is.EqualTo(""));
        }

        [Test]
        public void NameOfALocalizedPairIsPickedAsItIs()
        {
            var s = Make(Lang.En);
            var hide = new Localized("Hide", "躲藏");
            Assert.That(s.Name(hide), Is.EqualTo("Hide"));
            s.SetLang(Lang.Zh);
            Assert.That(s.Name(hide), Is.EqualTo("躲藏"));
            Assert.That(s.Name(new Localized("Hattin", "")), Is.EqualTo("Hattin"), "empty zh: the English, not the names table");
        }

        [Test]
        public void NameFindsAKitsTailPastItsDash()
        {
            var s = Make(Lang.Zh);
            Assert.That(s.Name("mail and helm"), Is.EqualTo("锁子甲、桶盔"));
            s.SetLang(Lang.En);
            Assert.That(s.Name("mail and helm"), Is.EqualTo("mail and helm"));
        }

        [Test]
        public void SetLangFiresLangChangedOnlyOnAChange()
        {
            var s = Make(Lang.En);
            int fired = 0;
            s.LangChanged += () => fired++;
            s.SetLang(Lang.En);
            Assert.That(fired, Is.EqualTo(0));
            s.SetLang(Lang.Zh);
            Assert.That(fired, Is.EqualTo(1));
            Assert.That(s.Lang, Is.EqualTo(Lang.Zh));
            s.SetLang(Lang.Zh);
            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void TheRealExportReadsBack()
        {
            var en = TestData.LoadStrings(Lang.En);
            var zh = TestData.LoadStrings(Lang.Zh);
            Assert.That(en.T("menu.home.battle.title"), Is.EqualTo("Battle Mode"));
            Assert.That(zh.T("menu.home.battle.title"), Is.EqualTo("战役模式"));
            Assert.That(en.T("menu.gate.level", V("level", "2", "region", "Japan")), Is.EqualTo("Level 2 · Japan"));
            Assert.That(zh.T("menu.gate.level", V("level", "2", "region", "日本")), Is.EqualTo("第2关 · 日本"));
            Assert.That(zh.Name("Qi Jiguang's army"), Is.EqualTo("戚家军"));
            Assert.That(en.Name("Qi Jiguang's army"), Is.EqualTo("Qi Jiguang's army"));
        }

        [Test]
        public void BadJsonFailsLoudly()
        {
            Assert.Throws<FormatException>(() => Strings.FromJson("{", "{}", Lang.En));
            Assert.Throws<FormatException>(() => Strings.FromJson("[]", "{}", Lang.En));
            Assert.Throws<FormatException>(() => Strings.FromJson("{}", "{\"a\": 1}", Lang.En));
        }
    }
}
