using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Hacs.Menu
{
    /// <summary>
    /// The tutorial's words name the web's keys ("Hold T", "Press Tab"); the player may have bound others (<see cref="KeyBook"/>): each name of a key put in as the key that does that
    /// thing now. Words a key's name happens to spell are left alone: only a name in bold by itself or after its verb, or in one of the few phrases listed here, is a key's.
    /// </summary>
    public static class KeyLessons
    {
        // (the web's names of its keys, and the action each does)
        private static readonly (string Name, string Id)[] Names =
        {
            ("Shift", "run"), ("Space", "jump"), ("空格", "jump"), ("Tab", "lock"), ("T", "guard"), ("E", "stepOut"), ("F", "special"), ("G", "formation"), ("Z", "order.line"), ("X", "order.wedge"),
            ("B", "order.square"), ("H", "fire"), (";", "order.crescent"), ("=", "order.original"), (".", "sidearm"), ("5", "order.fallback"), ("6", "order.advance"), ("9", "order.hold"),
        };

        private static readonly Dictionary<string, string> IdOf = Ids();
        private static Dictionary<string, string> Ids()
        {
            var ids = new Dictionary<string, string>();
            foreach ((string name, string id) in Names) ids[name] = id;
            return ids;
        }

        private const string Key = "(?:Shift|Space|空格|Tab|[TEFGZXBH;=.569])";
        // (in bold by itself or after its verb, "T at the very last moment" with it; and "(Shift and W)", "(Tab helps)", "(H is lit)", "press E:" and the Chinese of these)
        private static readonly Regex Bold = new Regex("(?<=<b>(?:Hold |tap |按住 |轻点 )?)" + Key + "(?=(?: at [^<]*)?</b>)");
        private static readonly Regex Phrase = new Regex("(?<=[(（])" + Key + "(?= and W\\)| 加 W）| helps\\)| is lit\\)| 亮着）)|(?<=press |再按 |（按 )" + Key + "(?=:|：| 更方便）)");

        public static string Fill(string text, KeyBook book, Lang lang)
        {
            if (string.IsNullOrEmpty(text) || book == null || !book.Changed) return text;
            string Now(Match m) => KeyBook.Cap(book.KeyOf(IdOf[m.Value]), lang);
            string forward = KeyBook.Cap(book.KeyOf("forward"), lang);
            // (the phrases first: a cap put in by the one is not to be read as a key's name by the other)
            string said = Phrase.Replace(text, m => "\u0001" + Now(m) + "\u0001");
            said = Bold.Replace(said, Now).Replace("\u0001", "");
            return said.Replace("W A S D", Caps(book, lang, "forward", "left", "back", "right")).Replace(" and W)", " and " + forward + ")").Replace(" 加 W）", " 加 " + forward + "）");
        }

        /// <summary>The caps of some actions' keys, one after the other ("J K U Y").</summary>
        public static string Caps(KeyBook book, Lang lang, params string[] ids)
        {
            var text = new StringBuilder();
            foreach (string id in ids) text.Append(text.Length > 0 ? " " : "").Append(KeyBook.Cap(book.KeyOf(id), lang));
            return text.ToString();
        }
    }
}
