namespace Hacs.Menu
{
    /// <summary>
    /// The fight log's lines (index.html #log, main.js logEvent), read plainly from the few events the viewer receives (kind, the two men, a word of what
    /// happened). Pure: the HUD names the men and shows the line; the words are <see cref="HudWords"/>'s, in both languages.
    /// </summary>
    public static class HudLog
    {
        /// <summary>The line for an event, or null where the web's log is silent too or the viewer has too little to say. <paramref name="b"/> is null for no second man.</summary>
        public static string Line(Lang lang, string kind, string a, string b, string text)
        {
            string key;
            switch (kind)
            {
                case "landed": key = "log.landed"; break;
                case "blocked": key = "log.blocked"; break;
                case "parry": key = "log.parry"; break;
                case "deflect": key = "log.deflect"; break;
                case "killed": key = "log.killed"; break;
                case "staggered": key = "log.staggered"; break;
                case "severed": key = "log.severed"; break;
                case "unhorsed": key = "log.unhorsed"; break;
                case "disarmed": key = "log.disarmed"; break;
                case "shieldBroke": case "weaponBroke": key = "log.broke"; break;
                default: return null;
            }
            if (string.IsNullOrEmpty(a) && string.IsNullOrEmpty(b)) return null;
            string x = string.IsNullOrEmpty(text) ? "" : " · " + text;
            if (kind == "killed" && string.IsNullOrEmpty(a)) return null;
            return HudWords.Of(lang, key).Replace("{a}", a ?? "").Replace("{b}", b ?? "?").Replace("{x}", x);
        }
    }
}
