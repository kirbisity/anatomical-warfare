using System;
using System.Collections.Generic;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>One thing a key does in a fight: its name, the word for it, the key it has at first, and the page's key it goes to the fight as (null: the screen's own, an arm or the wheel).</summary>
    public sealed class KeyAction
    {
        internal KeyAction(string id, string word, string first, string sends, string group) { Id = id; Word = word; First = first; Sends = sends; Group = group; }
        public string Id { get; }
        /// <summary>The word's key (HudWords).</summary>
        public string Word { get; }
        public string First { get; }
        public string Sends { get; }
        /// <summary>"move", "fight", "orders" or "arms": the part of the controls' list it stands in.</summary>
        public string Group { get; }
    }

    /// <summary>
    /// Which key does what in a fight: the web's keys at first, each the player's to change. A key pressed is looked up here and goes to the fight as the page's own key
    /// (<see cref="Route"/>), so the fight's input path, its recordings and the tutorial stay as they are whatever the player's keys. Pure: the names are the page's
    /// (KeyboardEvent.key in lower case: "w", " ", "tab", "shift", with "ctrl" and "alt" besides).
    /// </summary>
    public sealed class KeyBook
    {
        private static KeyAction A(string id, string word, string first, string sends, string group) => new KeyAction(id, word, first, sends, group);

        /// <summary>Every action, in the order of the controls' list.</summary>
        public static readonly IReadOnlyList<KeyAction> All = new[]
        {
            A("forward", "key.forward", "w", "w", "move"), A("left", "key.left", "a", "a", "move"), A("back", "key.back", "s", "s", "move"), A("right", "key.right", "d", "d", "move"),
            A("run", "key.run", "shift", "shift", "move"), A("jump", "touch.jump", " ", " ", "move"), A("crawl", "key.crawl", "c", "c", "move"), A("stepOut", "touch.stepOut", "e", "e", "move"),
            A("horse", "key.horse", "/", "/", "move"), A("walk", "key.walk", "v", "v", "move"), A("quiet", "key.quiet", "alt", null, "move"),
            A("guard", "key.guard", "t", "t", "fight"), A("lock", "action.LockOn", "tab", "tab", "fight"), A("special", "key.special", "f", "f", "fight"), A("art", "action.art", "p", "p", "fight"),
            A("sidearm", "touch.sidearm", ".", ".", "fight"),
            A("thrust", "key.thrust", "j", "j", "fight"), A("above", "key.above", "k", "k", "fight"), A("fromRight", "key.fromRight", "u", "u", "fight"), A("fromLeft", "key.fromLeft", "y", "y", "fight"),
            A("kick", "action.Roundhouse", "l", "l", "fight"), A("lowKick", "action.LowKick", "o", "o", "fight"), A("teep", "action.Teep", "i", "i", "fight"), A("knee", "action.Knee", "n", "n", "fight"),
            A("elbow", "action.Elbow", "m", "m", "fight"), A("upElbow", "action.UpElbow", ",", ",", "fight"), A("rush", "action.Rush", "r", "r", "fight"), A("roll", "action.Roll", "q", "q", "fight"),
            A("wheel", "key.wheel", "ctrl", null, "arms"), A("arm1", "order.group.all", "1", null, "arms"), A("arm2", "key.arm2", "2", null, "arms"), A("arm3", "key.arm3", "3", null, "arms"),
            A("arm4", "key.arm4", "4", null, "arms"), A("nextArm", "key.nextArm", "]", "]", "arms"), A("lastArm", "key.lastArm", "[", "[", "arms"),
            A("order.advance", "order.advance", "6", "6", "orders"), A("order.charge", "order.charge", "8", "8", "orders"), A("order.hold", "order.hold", "9", "9", "orders"),
            A("order.fallback", "order.fallback", "5", "5", "orders"), A("order.rally", "order.rally", "7", "7", "orders"), A("order.free", "order.free", "0", "0", "orders"),
            A("formation", "order.formation", "g", null, "orders"), A("order.line", "order.line", "z", "z", "orders"), A("order.wedge", "order.wedge", "x", "x", "orders"),
            A("order.square", "order.square", "b", "b", "orders"), A("order.crescent", "order.crescent", ";", ";", "orders"), A("order.original", "order.original", "=", "=", "orders"),
            A("order.form", "order.places", "-", "-", "orders"), A("fire", "order.holdFire", "h", "h", "orders"), A("finalCharge", "order.finalCharge", "'", "'", "orders"),
        };

        /// <summary>Keys the screen keeps for itself (the pause, the controls, photo mode, the log, Take command): never the player's to give away.</summary>
        public static readonly IReadOnlyList<string> Kept = new[] { "escape", "f1", "f2", "`", "enter" };

        private static readonly Dictionary<string, KeyAction> ById = Index();
        private static Dictionary<string, KeyAction> Index()
        {
            var by = new Dictionary<string, KeyAction>();
            foreach (KeyAction a in All) by.Add(a.Id, a);
            return by;
        }

        private readonly Dictionary<string, string> _own = new Dictionary<string, string>();
        private readonly Dictionary<string, KeyAction> _byKey = new Dictionary<string, KeyAction>();

        public KeyBook() => Lay();

        public static KeyAction Action(string id) => ById.TryGetValue(id, out KeyAction a) ? a : null;

        /// <summary>The key an action has now.</summary>
        public string KeyOf(string id) => _own.TryGetValue(id, out string key) ? key : Action(id)?.First;

        /// <summary>The action a key does now, or null.</summary>
        public KeyAction ActionOf(string key) => key != null && _byKey.TryGetValue(key, out KeyAction a) ? a : null;

        /// <summary>
        /// The page's key a pressed <paramref name="key"/> goes to the fight as, or null (no action, or one of the screen's own). The arrows always move, as on the page, unless given
        /// something else to do.
        /// </summary>
        public string Route(string key)
        {
            KeyAction a = ActionOf(key);
            if (a != null) return a.Sends;
            switch (key) { case "arrowup": case "arrowdown": case "arrowleft": case "arrowright": return key; default: return null; }
        }

        /// <summary>Gives <paramref name="key"/> to an action. Another that had it takes this one's old key, so no action is ever left without one. False for a key the screen keeps.</summary>
        public bool Bind(string id, string key)
        {
            if (Action(id) == null || string.IsNullOrEmpty(key) || ((IList<string>)Kept).Contains(key)) return false;
            string old = KeyOf(id);
            if (old == key) return true;
            KeyAction had = ActionOf(key);
            Put(id, key);
            if (had != null) Put(had.Id, old);
            Lay();
            return true;
        }

        private void Put(string id, string key)
        {
            if (Action(id).First == key) _own.Remove(id);
            else _own[id] = key;
        }

        /// <summary>Every key as it was at first.</summary>
        public void Reset()
        {
            _own.Clear();
            Lay();
        }

        public bool Changed => _own.Count > 0;

        private void Lay()
        {
            _byKey.Clear();
            foreach (KeyAction a in All) _byKey[KeyOf(a.Id)] = a;
        }

        /// <summary>The changed keys as one word for the prefs ("guard=space|jump=t"); empty for none.</summary>
        public string Save()
        {
            var text = new StringBuilder();
            foreach (KeyAction a in All)
                if (_own.TryGetValue(a.Id, out string key)) text.Append(text.Length > 0 ? "|" : "").Append(a.Id).Append('=').Append(key == "|" ? "bar" : key);
            return text.ToString();
        }

        /// <summary>The keys as saved; what cannot be read, names no action or would give one key to two is left as at first.</summary>
        public static KeyBook Load(string saved)
        {
            var book = new KeyBook();
            if (string.IsNullOrEmpty(saved)) return book;
            foreach (string each in saved.Split('|'))
            {
                int at = each.IndexOf('=');
                if (at <= 0 || at == each.Length - 1) continue;
                string id = each.Substring(0, at), key = each.Substring(at + 1);
                if (Action(id) != null && !((IList<string>)Kept).Contains(key)) book._own[id] = key == "bar" ? "|" : key;
            }
            var seen = new HashSet<string>();
            foreach (KeyAction a in All)
                if (!seen.Add(book.KeyOf(a.Id))) { book._own.Clear(); break; }
            book.Lay();
            return book;
        }

        /// <summary>A key as its cap says it: "Space", "Shift", "W", "↑".</summary>
        public static string Cap(string key, Lang lang = Lang.En)
        {
            if (lang == Lang.Zh)
                switch (key)
                {
                    case " ": return "空格";
                    case "arrowup": return "上";
                    case "arrowdown": return "下";
                    case "arrowleft": return "左";
                    case "arrowright": return "右";
                }
            switch (key)
            {
                case null: return "";
                case " ": return "Space";
                case "tab": return "Tab";
                case "shift": return "Shift";
                case "ctrl": return "Ctrl";
                case "alt": return "Alt";
                case "arrowup": return "Up";
                case "arrowdown": return "Down";
                case "arrowleft": return "Left";
                case "arrowright": return "Right";
                default: return key.ToUpperInvariant();
            }
        }
    }
}
