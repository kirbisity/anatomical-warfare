using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Menu
{
    /// <summary>How the battle screen says a name in the room it has, and a small number in words. Pure: the names come translated.</summary>
    public static class HudNames
    {
        /// <summary>A side of several armies as one name ("Edward III &amp; the Prince"), joined as main.js sideName joins them; <paramref name="fallback"/> where it has none.</summary>
        public static string Side(IReadOnlyList<string> names, Lang lang, string fallback)
        {
            if (names == null || names.Count == 0) return fallback;
            string joined = string.Join(lang == Lang.Zh ? "与" : " & ", names);
            return joined.Length == 0 ? fallback : joined;
        }

        /// <summary>
        /// A man's name without its tail: "Zhu Qizhen, the Zhengtong Emperor" is "Zhu Qizhen", "Ivo (the Thatcher)" is "Ivo". A name with no tail is itself. The full name is the
        /// pause screen's: on the battle's plates a cut-off name is never shown.
        /// </summary>
        public static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            int at = name.IndexOfAny(new[] { ',', '，', '(', '（' });
            return at > 1 ? name.Substring(0, at).TrimEnd() : name;
        }

        /// <summary>The size (of <paramref name="full"/>) at which <paramref name="text"/> fits <paramref name="room"/>, not under <paramref name="least"/>. A Chinese character is a whole size wide, a Latin letter about <paramref name="latin"/> of one.</summary>
        public static float Fit(string text, float room, float full, float least, float latin = 0.5f)
        {
            if (string.IsNullOrEmpty(text) || !(room > 0)) return full;
            float units = 0;
            foreach (char c in text) units += c >= '\u2e80' ? 1f : latin;
            return Math.Max(least, Math.Min(full, room / units));
        }

        private static readonly string[] English = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>A count in a sentence: a word to twelve in English, figures past it and in Chinese.</summary>
        public static string Count(int n, Lang lang) => lang == Lang.En && n >= 0 && n < English.Length ? English[n] : n.ToString(CultureInfo.InvariantCulture);

        public static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>The fight's clock, "1:07".</summary>
        public static string Clock(double seconds)
        {
            int s = double.IsNaN(seconds) || seconds < 0 ? 0 : (int)Math.Floor(seconds);
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
