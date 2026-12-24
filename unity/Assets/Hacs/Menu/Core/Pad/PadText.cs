using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>A line written with the pad: the letters on the screen's keyboard, a capital at the start of each word by itself, a length it does not pass.</summary>
    public sealed class PadText
    {
        public static readonly IReadOnlyList<string> Rows = new[] { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm-.," };

        private bool? _shift;

        public PadText(string text, int most = 0) { Most = most > 0 ? most : 400; Text = Fit(text); }

        public string Text { get; private set; }
        public int Most { get; }

        /// <summary>The next letter is a capital: asked for, or it begins a word.</summary>
        public bool Capital => _shift ?? (Text.Length == 0 || Text[Text.Length - 1] == ' ');

        public void Shift() => _shift = !Capital;

        /// <summary>The key's letter as it would be written now.</summary>
        public char Shown(char key) => Capital ? char.ToUpperInvariant(key) : key;

        /// <summary>Writes a key's letter; false where there is no room, or a space would begin the line or follow another.</summary>
        public bool Type(char key)
        {
            if (Text.Length >= Most) return false;
            if (key == ' ' && (Text.Length == 0 || Text[Text.Length - 1] == ' ')) return false;
            Text += Shown(key);
            _shift = null;
            return true;
        }

        public void Delete()
        {
            if (Text.Length > 0) Text = Text.Substring(0, Text.Length - (Text.Length > 1 && char.IsLowSurrogate(Text[Text.Length - 1]) ? 2 : 1));
            _shift = null;
        }

        public void Put(string text) { Text = Fit(text); _shift = null; }

        private string Fit(string text) => string.IsNullOrEmpty(text) ? "" : text.Length <= Most ? text : text.Substring(0, Most);
    }

    /// <summary>Names to take a fighter's from, where typing one is a chore: a first name with a by-name, or a whole name of the East.</summary>
    public static class PadNames
    {
        private static readonly string[] First =
        {
            "Wulfric", "Aldous", "Edric", "Hugh", "Conrad", "Götz", "Lorenzo", "Diego", "Matthias", "Bohemond", "Baldwin", "Yusuf", "Tariq", "Bayezid", "Orhan", "Batu", "Arslan", "Gaius", "Titus", "Leif", "Sigurd", "Ragnar",
        };
        private static readonly string[] Last = { "the Tall", "the Quiet", "Iron-Hand", "of the Marsh", "the Younger", "Half-Ear", "the Lame", "Red-Cloak", "the Patient", "of the Ford", "Broken-Nose", "the Grey" };
        private static readonly string[] Whole = { "Miyamoto Genji", "Sasaki Kojiro", "Ueda Hanzo", "Okada Jubei", "Li Hu", "Zhang Yong", "Zhao Fei", "Wang Biao", "Luo Meng" };

        /// <summary>One by the dice (two numbers from 0 to 1).</summary>
        public static string Draw(double a, double b)
        {
            int at = At(a, First.Length + Whole.Length);
            return at < First.Length ? First[at] + " " + Last[At(b, Last.Length)] : Whole[at - First.Length];
        }

        private static int At(double dice, int n) => Math.Min(n - 1, (int)(Math.Max(0, dice) * n));
    }
}
