namespace Hacs.Menu
{
    /// <summary>Why a duel ended, in one line, from the wound the sim's events name (WoundReading): "Bled out 14 seconds after a cut to the left thigh."</summary>
    public static class DuelWhy
    {
        /// <summary><paramref name="how"/>: cut, thrust or blow; <paramref name="part"/>: the capsule struck; <paramref name="seconds"/>: from the wound to his fall; <paramref name="bleeding"/>: how many of his wounds bled. Empty for a part with no word.</summary>
        public static string Line(Lang lang, string how, string part, bool bledOut, double seconds, int bleeding)
        {
            string where = HudWords.Of(lang, "part.at." + part), what = HudWords.Of(lang, "wound." + how);
            if (where == "part.at." + part || what == "wound." + how) return "";
            string key = !bledOut ? "duel.ended" : bleeding > 1 ? "duel.bledMany" : "duel.bled";
            int s = (int)System.Math.Round(seconds);
            if (key == "duel.bled" && s < 1) key = "duel.bledAtOnce";
            string line = HudWords.Of(lang, key).Replace("{what}", what).Replace("{where}", where).Replace("{s}", HudNames.Count(s, lang)).Replace("{n}", HudNames.Count(bleeding, lang));
            if (lang == Lang.En && s == 1) line = line.Replace("one seconds", "one second");
            return HudNames.Capital(line);
        }
    }
}
