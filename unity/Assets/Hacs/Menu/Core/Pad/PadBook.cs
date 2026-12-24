using System;
using System.Collections.Generic;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>One thing a pad's button does in a fight.</summary>
    public sealed class PadAction
    {
        internal PadAction(string id, string word, PadKey first) { Id = id; Word = word; First = first; }
        public string Id { get; }
        /// <summary>The word's key (HudWords).</summary>
        public string Word { get; }
        public PadKey First { get; }
    }

    /// <summary>
    /// Which of the pad's buttons does what in a fight, each the player's to change; the pause stays on Menu. As <see cref="KeyBook"/> is for the keyboard: a button given to one
    /// action is taken from the other, which gets this one's old button.
    /// </summary>
    public sealed class PadBook
    {
        private static PadAction A(string id, string word, PadKey first) => new PadAction(id, word, first);

        public static readonly IReadOnlyList<PadAction> All = new[]
        {
            A("body", "pad.act.body", PadKey.A), A("fromLeft", "pad.act.left", PadKey.X), A("fromRight", "pad.act.right", PadKey.B), A("head", "pad.act.head", PadKey.Y), A("legs", "pad.act.legs", PadKey.Left),
            A("guard", "key.guard", PadKey.LB), A("stepOut", "touch.stepOut", PadKey.RB), A("run", "key.run", PadKey.RT), A("wheel", "key.wheel", PadKey.LT),
            A("lock", "action.LockOn", PadKey.R3), A("jump", "touch.jump", PadKey.L3), A("crawl", "key.crawl", PadKey.View),
            A("special", "pad.act.special", PadKey.Up), A("art", "action.art", PadKey.Right), A("sidearm", "touch.sidearm", PadKey.Down),
        };

        private static readonly Dictionary<string, PadAction> ById = Index();
        private static Dictionary<string, PadAction> Index()
        {
            var by = new Dictionary<string, PadAction>();
            foreach (PadAction a in All) by.Add(a.Id, a);
            return by;
        }

        private readonly Dictionary<string, PadKey> _own = new Dictionary<string, PadKey>();

        public static PadAction Action(string id) => id != null && ById.TryGetValue(id, out PadAction a) ? a : null;

        /// <summary>The button an action has now (None: no such action).</summary>
        public PadKey KeyOf(string id) => id != null && _own.TryGetValue(id, out PadKey key) ? key : Action(id)?.First ?? PadKey.None;

        public PadAction ActionOf(PadKey key)
        {
            foreach (PadAction a in All) if (KeyOf(a.Id) == key) return a;
            return null;
        }

        /// <summary>Gives a button to an action; false for Menu (the pause's) or no button.</summary>
        public bool Bind(string id, PadKey key)
        {
            if (Action(id) == null || key == PadKey.None || key == PadKey.Menu) return false;
            PadKey old = KeyOf(id);
            if (old == key) return true;
            PadAction had = ActionOf(key);
            Put(id, key);
            if (had != null) Put(had.Id, old);
            return true;
        }

        private void Put(string id, PadKey key) { if (Action(id).First == key) _own.Remove(id); else _own[id] = key; }

        public void Reset() => _own.Clear();
        public bool Changed => _own.Count > 0;

        /// <summary>The changed buttons as one word for the prefs ("guard=RB|stepOut=LB").</summary>
        public string Save()
        {
            var text = new StringBuilder();
            foreach (PadAction a in All) if (_own.TryGetValue(a.Id, out PadKey key)) text.Append(text.Length > 0 ? "|" : "").Append(a.Id).Append('=').Append(key.ToString());
            return text.ToString();
        }

        /// <summary>The buttons as saved; all as at first where the word gives one button to two.</summary>
        public static PadBook Load(string saved)
        {
            var book = new PadBook();
            if (string.IsNullOrEmpty(saved)) return book;
            foreach (string each in saved.Split('|'))
            {
                string[] two = each.Split('=');
                if (two.Length != 2 || Action(two[0]) == null) continue;
                if (Enum.TryParse(two[1], out PadKey key) && Enum.IsDefined(typeof(PadKey), key) && key != PadKey.None && key != PadKey.Menu) book.Put(two[0], key);
            }
            var seen = new HashSet<PadKey>();
            foreach (PadAction a in All) if (!seen.Add(book.KeyOf(a.Id))) { book._own.Clear(); break; }
            return book;
        }
    }

    /// <summary>The pad's own settings: the sticks' dead middle (%), the look's speed (%), up and down turned round. One word in the prefs ("dead=15|look=100|invert=off").</summary>
    public sealed class PadSettings
    {
        public static readonly IReadOnlyList<int> Deads = new[] { 8, 15, 25 }, Looks = new[] { 60, 80, 100, 130, 160 };

        public int Dead = 15, Look = 100;
        public bool Invert;

        public string Save() => "dead=" + Dead + "|look=" + Look + "|invert=" + (Invert ? "on" : "off");

        public static PadSettings Load(string saved)
        {
            var s = new PadSettings();
            foreach (string each in (saved ?? "").Split('|'))
            {
                string[] two = each.Split('=');
                if (two.Length != 2) continue;
                if (two[0] == "invert") s.Invert = two[1] == "on";
                else if (int.TryParse(two[1], out int n))
                {
                    if (two[0] == "dead" && n >= 0 && n <= 40) s.Dead = n;
                    if (two[0] == "look" && n >= 20 && n <= 300) s.Look = n;
                }
            }
            return s;
        }
    }
}
