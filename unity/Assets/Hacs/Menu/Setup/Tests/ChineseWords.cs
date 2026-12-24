using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hacs.Game.Modes;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>What the Chinese tests share: a word put in Chinese as the screens put it, kept by its English where Latin words are left in it; <see cref="NothingLeft"/> names them all.</summary>
    public abstract class ChineseWords
    {
        protected static readonly Lazy<Strings> Zh = new Lazy<Strings>(() => Strings.FromJson(SetupFixture.ReadMenuData("ui-strings.json"), SetupFixture.ReadMenuData("names.json"), Lang.Zh));
        protected static readonly Lazy<RosterNotes> Notes = new Lazy<RosterNotes>(() => RosterNotes.FromJson(SetupFixture.ReadMenuData("roster-notes.json")));

        // Two Latin letters together are a word left in English. Units of measure, and the names makers give their guns and machines, are written so in Chinese too.
        private static readonly Regex Latin = new Regex("[A-Za-z\u00C0-\u024F]{2,}|\\bc\\.");
        private static readonly Regex Allowed = new Regex(@"(?<![A-Za-z])(kg|cm|mm|PPP|MMA|UFC|AR-15|Go2|Spot|Vision 60|SPUR|Kirbisity|Esc|F\d+|Tab|Shift|Ctrl|Alt|Enter|Xbox|PlayStation|KO|VS|vs|BMI|GDP|JSON|English)(?![A-Za-z])");

        protected readonly SortedDictionary<string, string> _left = new SortedDictionary<string, string>(StringComparer.Ordinal);

        [SetUp]
        public void Clear() => _left.Clear();

        protected void Shown(string where, string text, string english = null)
        {
            if (string.IsNullOrEmpty(text)) { if (!string.IsNullOrEmpty(english)) _left[english] = where + ": empty"; return; }
            if (Latin.IsMatch(Allowed.Replace(text, ""))) _left[english ?? text] = where;
        }

        protected void Name(string where, string english) { if (!string.IsNullOrEmpty(english)) Shown(where, Zh.Value.Name(english), english); }

        protected void Word(string where, string key)
        {
            string text = Zh.Value.T(key);
            Shown(where, text == key ? "NO STRING " + key : text, "[ui] " + key);
        }

        protected void Pair(string where, Localized? pair) { if (pair.HasValue) Shown(where, pair.Value.Pick(Lang.Zh), pair.Value.En); }

        protected void Filters<T>(string where, RosterView<T> view) where T : RosterEntry
        {
            foreach (RosterFilter filter in view.Filters)
            {
                Word(where + " filter", filter.LabelKey);
                foreach (RosterOption option in filter.Options) { if (option.UiKey != null) Word(where + " filter", option.UiKey); else Name(where + " filter", option.Name); }
            }
        }

        protected void NothingLeft() =>
            Assert.That(_left, Is.Empty, _left.Count + " left in English:\n" + string.Join("\n", _left.Select(pair => pair.Value + "\t" + pair.Key.Replace("\n", " / "))) + "\n");
    }
}
