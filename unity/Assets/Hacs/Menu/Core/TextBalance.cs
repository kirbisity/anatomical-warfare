using System;
using System.Collections.Generic;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>
    /// `text-wrap: balance` as the page's browser computes it (the Chromium algorithm for a short block): wrap greedily at the available width to find the number of
    /// lines, then narrow the width as far as keeps that number, and wrap greedily at the narrowest. The lines come out of equal length as far as the words allow.
    /// Break opportunities: at the spaces between words, and between any two Chinese, Japanese or Korean characters (never before a closing mark, nor after an
    /// opening one). The text's width is a function the caller gives (a label's measure, with its letter-spacing), so this stays pure and is tested.
    /// </summary>
    public static class TextBalance
    {
        /// <summary>The lines of <paramref name="text"/> greedily wrapped within <paramref name="width"/> (at least one unit to a line).</summary>
        public static List<string> Greedy(string text, Func<string, float> measure, float width)
        {
            var units = Units(text);
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach ((string unit, bool spaceBefore) in units)
            {
                if (line.Length == 0) { line.Append(unit); continue; }
                string joined = line + (spaceBefore ? " " : "") + unit;
                if (measure(joined) <= width) line.Clear().Append(joined);
                else { lines.Add(line.ToString()); line.Clear().Append(unit); }
            }
            if (line.Length > 0) lines.Add(line.ToString());
            return lines;
        }

        /// <summary>The lines balanced: the same number as the greedy wrap at <paramref name="width"/>, at the narrowest width that keeps it.</summary>
        public static List<string> Lines(string text, Func<string, float> measure, float width)
        {
            List<string> greedy = Greedy(text, measure, width);
            if (greedy.Count <= 1) return greedy;
            float low = 0f, high = width;   // the widest line of the greedy wrap fits `high`; search the narrowest that gives the same count
            for (int i = 0; i < 24; i++)
            {
                float middle = (low + high) / 2f;
                if (Greedy(text, measure, middle).Count <= greedy.Count) high = middle; else low = middle;
            }
            return Greedy(text, measure, high);
        }

        /// <summary>The text with its balanced lines joined by line feeds.</summary>
        public static string Balanced(string text, Func<string, float> measure, float width) => string.Join("\n", Lines(text, measure, width));

        // The text as units that can be set on a line: a word, or one CJK character; a closing mark clings to what comes before it, an opening one to what follows.
        private static List<(string Text, bool SpaceBefore)> Units(string text)
        {
            var units = new List<(string, bool)>();
            var word = new StringBuilder();
            bool space = false;
            void Flush()
            {
                if (word.Length == 0) return;
                units.Add((word.ToString(), space));
                word.Clear();
                space = false;
            }
            foreach (char c in text)
            {
                if (c == ' ' || c == '\n') { Flush(); space = true; continue; }
                bool pendingOpening = word.Length > 0 && IsOpening(word[word.Length - 1]);
                if (IsClosing(c))
                {
                    if (word.Length > 0) word.Append(c);
                    else if (units.Count > 0 && !space) units[units.Count - 1] = (units[units.Count - 1].Item1 + c, units[units.Count - 1].Item2);
                    else { word.Append(c); Flush(); }
                    if (word.Length > 0 && IsCjk(c)) Flush();
                }
                else if (IsOpening(c)) { Flush(); word.Append(c); }
                else if (IsCjk(c)) { if (!pendingOpening) Flush(); word.Append(c); Flush(); }
                else
                {
                    if (word.Length > 0 && IsCjk(word[word.Length - 1]) && !pendingOpening) Flush();
                    word.Append(c);
                }
            }
            Flush();
            return units;
        }

        private static bool IsCjk(char c) =>
            (c >= 0x2E80 && c <= 0x9FFF) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFF00 && c <= 0xFFEF) || (c >= 0x3000 && c <= 0x303F) || (c >= 0xAC00 && c <= 0xD7AF);

        private static bool IsClosing(char c) => "，。、；：！？）》」』】〕”’".IndexOf(c) >= 0;

        private static bool IsOpening(char c) => "（《「『【〔“‘".IndexOf(c) >= 0;
    }
}
