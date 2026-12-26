using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// The two faces the stories are told in are files made for them (Tools~/story-fonts.py), the Chinese one cut down to the characters in use. A line written later with a character
    /// the file has not would be drawn in another face without a word: every character of both stories' words, and of the screen's own story lines, is in its face.
    /// </summary>
    public class StoryFontsTests
    {
        private static string Fonts => Path.Combine(StoryFiles.Assets, "Hacs", "Menu", "Fonts");

        // The characters a font file maps (its cmap table: format 4 for the basic plane, 12 for all of it).
        private static HashSet<int> Characters(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            int U16(int at) => (b[at] << 8) | b[at + 1];
            long U32(int at) => ((long)b[at] << 24) | ((long)b[at + 1] << 16) | ((long)b[at + 2] << 8) | b[at + 3];
            int tables = U16(4), cmap = -1;
            for (int i = 0; i < tables; i++)
            {
                int row = 12 + i * 16;
                if (b[row] == 'c' && b[row + 1] == 'm' && b[row + 2] == 'a' && b[row + 3] == 'p') cmap = (int)U32(row + 8);
            }
            Assert.That(cmap, Is.GreaterThan(0), path + " has no cmap");
            var held = new HashSet<int>();
            int subtables = U16(cmap + 2);
            for (int i = 0; i < subtables; i++)
            {
                int at = cmap + (int)U32(cmap + 4 + i * 8 + 4), format = U16(at);
                if (format == 4)
                {
                    int segments = U16(at + 6) / 2, ends = at + 14, starts = ends + segments * 2 + 2, deltas = starts + segments * 2, offsets = deltas + segments * 2;
                    for (int s = 0; s < segments; s++)
                    {
                        int end = U16(ends + s * 2), start = U16(starts + s * 2), delta = U16(deltas + s * 2), offset = U16(offsets + s * 2);
                        for (int c = start; c <= end && c != 0xFFFF; c++)
                        {
                            int glyph = offset == 0 ? (c + delta) & 0xFFFF : U16(offsets + s * 2 + offset + (c - start) * 2);
                            if (glyph != 0) held.Add(c);
                        }
                    }
                }
                else if (format == 12)
                {
                    long groups = U32(at + 12);
                    for (long g = 0; g < groups; g++)
                    {
                        int row = at + 16 + (int)g * 12;
                        for (long c = U32(row); c <= U32(row + 4); c++) held.Add((int)c);
                    }
                }
            }
            return held;
        }

        private static IEnumerable<(string Where, string En, string Zh)> Lines()
        {
            foreach (string story in new[] { "dunnottar", "lastnight" })
                foreach (KeyValuePair<string, DataNode> word in StoryFiles.Content.Parse("stories/" + story + "/words.json")["words"].Members)
                    yield return (story + " " + word.Key, word.Value.Has("en") ? word.Value["en"].Text() : "", word.Value.Has("zh") ? word.Value["zh"].Text() : "");
            // (the menus' strings are a plain object of keys, no pack's head: read as such)
            using System.Text.Json.JsonDocument ui = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(StoryFiles.Assets, "Hacs", "Menu", "Data", "ui-strings.json")));
            foreach (System.Text.Json.JsonProperty word in ui.RootElement.EnumerateObject())
                if (word.Name.StartsWith("story.", StringComparison.Ordinal) && word.Value.ValueKind == System.Text.Json.JsonValueKind.Object)
                    yield return ("ui " + word.Name, word.Value.TryGetProperty("en", out System.Text.Json.JsonElement en) ? en.GetString() : "", word.Value.TryGetProperty("zh", out System.Text.Json.JsonElement zh) ? zh.GetString() : "");
        }

        private static List<string> Missing(HashSet<int> face, Func<(string Where, string En, string Zh), string> text)
        {
            var missing = new SortedDictionary<int, string>();
            foreach ((string Where, string En, string Zh) line in Lines())
            {
                string said = text(line);
                for (int i = 0; i < said.Length; i++)
                {
                    int c = char.ConvertToUtf32(said, i);
                    if (char.IsHighSurrogate(said[i])) i++;
                    if (char.IsWhiteSpace(said, i) || c == '{' || c == '}' || face.Contains(c) || missing.ContainsKey(c)) continue;
                    missing[c] = "U+" + c.ToString("X4") + " '" + char.ConvertFromUtf32(c) + "' in " + line.Where;
                }
            }
            return missing.Values.ToList();
        }

        [Test]
        public void EveryCharacterOfTheStoriesEnglishIsInTheLatinSerif()
        {
            HashSet<int> face = Characters(Path.Combine(Fonts, "cormorantgaramond", "CormorantGaramond-Story.ttf"));
            Assert.That(face.Count, Is.GreaterThan(200));
            Assert.That(Missing(face, line => line.En), Is.Empty);
        }

        [Test]
        public void EveryCharacterOfTheStoriesChineseIsInTheChineseSerif()
        {
            HashSet<int> face = Characters(Path.Combine(Fonts, "notoserifsc", "NotoSerifSC-Story.ttf"));
            Assert.That(face.Count, Is.GreaterThan(2000));
            Assert.That(Missing(face, line => line.Zh), Is.Empty, "run unity/Tools~/story-fonts.py again: it takes the stories' words as they stand");
        }
    }
}
