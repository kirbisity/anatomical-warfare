using System;
using System.Globalization;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The start packet's JSON for a bout at a seed with a side played (PROTOCOL.md start), written by the live watch: a named fight's
    /// `{ fight, seed, command? }` or a game entry's `{ entry, seed, playAs }` (lane B4c; Hacs.Game.Host.LiveHost reads both). An entry is
    /// the menu's request as JSON (GameRequest.FightOrEntry); the Viewer writes it as given, so it needs nothing of the Menu.
    /// </summary>
    public static class LiveStart
    {
        public static string Json(string fightOrEntry, int seed, int playAs)
        {
            string s = seed.ToString(CultureInfo.InvariantCulture), p = playAs.ToString(CultureInfo.InvariantCulture);
            // (a stage's own game, the story's: `{"stage":{...}}` as the request has it, the seed put in; the man it names is played)
            if (fightOrEntry != null && fightOrEntry.StartsWith("{\"stage\":", StringComparison.Ordinal) && fightOrEntry.EndsWith("}", StringComparison.Ordinal))
                return fightOrEntry.Substring(0, fightOrEntry.Length - 1) + ",\"seed\":" + s + "}";
            if (fightOrEntry != null && fightOrEntry.StartsWith("{", StringComparison.Ordinal)) return "{\"entry\":" + fightOrEntry + ",\"seed\":" + s + ",\"playAs\":" + p + "}";
            return playAs >= 0 ? "{\"fight\":" + Quote(fightOrEntry) + ",\"seed\":" + s + ",\"command\":{\"player\":" + p + "}}" : "{\"fight\":" + Quote(fightOrEntry) + ",\"seed\":" + s + "}";
        }

        private static string Quote(string s)
        {
            if (s == null) return "null";
            var o = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': o.Append("\\\""); break;
                    case '\\': o.Append("\\\\"); break;
                    case '\n': o.Append("\\n"); break;
                    case '\r': o.Append("\\r"); break;
                    case '\t': o.Append("\\t"); break;
                    default:
                        if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else o.Append(c);
                        break;
                }
            }
            return o.Append('"').ToString();
        }
    }
}
