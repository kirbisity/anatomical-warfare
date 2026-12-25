using System.Collections.Generic;

namespace Hacs.Viewer.Showcase
{
    /// <summary>A HUD's words in capitals, each made once: the same few are asked for every frame.</summary>
    internal static class HudCase
    {
        private const int Most = 2048;
        private static readonly Dictionary<string, string> Made = new Dictionary<string, string>();

        public static string Upper(string words)
        {
            if (string.IsNullOrEmpty(words)) return words;
            if (Made.TryGetValue(words, out string upper)) return upper;
            if (Made.Count >= Most) Made.Clear();
            return Made[words] = words.ToUpperInvariant();
        }
    }
}
