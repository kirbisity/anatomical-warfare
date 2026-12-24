using System;

namespace Hacs.Menu
{
    /// <summary>
    /// Battle Mode, the man played falls and the player wakes as another (main.js keepHandOff): his death is seen for <see cref="Faint"/> s, the picture closing to dark, then he is
    /// the nearest man of his side still on his feet, and the picture comes back over <see cref="Wake"/> s. Each later death the same. With nobody left the fight goes on without
    /// him. Pure: the times are the caller's (they stand still while the fight is paused), the man to wake as is the sim's (battlegeneral.js handOffTarget).
    /// </summary>
    public sealed class HandOff
    {
        public const double Faint = 5, Wake = 0.6;

        private double _at = double.NaN, _woke = double.NaN, _from;
        private int _fell = -1;

        /// <summary>He is falling: no order or blow of his counts.</summary>
        public bool Falling => !double.IsNaN(_at) && double.IsNaN(_woke);

        /// <summary>The man woken as last (-1: nobody was left; -2: no fall yet).</summary>
        public int To { get; private set; } = -2;

        public void Clear()
        {
            _at = _woke = double.NaN;
            _from = 0;
            _fell = -1;
            To = -2;
        }

        /// <summary>
        /// One frame at <paramref name="now"/>: <paramref name="player"/> the man played, <paramref name="gone"/> whether he is out of the fight, <paramref name="next"/> whom he
        /// may wake as now (-1: nobody). True on the frame he wakes, <see cref="To"/> then saying who as.
        /// </summary>
        public bool Step(double now, int player, bool gone, int next)
        {
            if (!Falling)
            {
                // (the man woken as is read a tick or two later than he is asked for: the old man's own state is not a new death; any other man's is, one the player took himself too)
                if (!gone && player == _fell) _fell = -1;
                if (!gone || player == _fell) return false;
                _fell = player;
                _from = Dark(now);
                _at = now;
                _woke = double.NaN;
                return false;
            }
            if (now - _at < Faint) return false;
            _woke = now;
            To = next;
            return true;
        }

        /// <summary>How dark the picture is, 0 to 1.</summary>
        public double Dark(double now)
        {
            if (double.IsNaN(_at)) return 0;
            if (double.IsNaN(_woke))
            {
                double share = Math.Max(0, Math.Min(1, (now - _at) / Faint));
                return _from + (1 - _from) * share * share * (3 - 2 * share);
            }
            return Math.Max(0, 1 - (now - _woke) / Wake);
        }
    }

    /// <summary>
    /// The hints at the edge of the screen: what can be done now and is not yet learnt. An action done <see cref="Learnt"/> times is not told again, unless it is a chance of the
    /// moment (a finish, a horse to mount, an art ready), which always is.
    /// </summary>
    public sealed class HintBook
    {
        public const int Learnt = 3;
        /// <summary>At most this many at once.</summary>
        public const int Most = 3;

        private readonly System.Collections.Generic.Dictionary<string, int> _done = new System.Collections.Generic.Dictionary<string, int>();

        public bool Knows(string id) => _done.TryGetValue(id, out int n) && n >= Learnt;

        /// <summary>The action was done; true when that taught it (the caller saves then).</summary>
        public bool Did(string id)
        {
            _done.TryGetValue(id, out int n);
            if (n >= Learnt) return false;
            _done[id] = n + 1;
            return true;
        }

        public string Save()
        {
            var text = new System.Text.StringBuilder();
            foreach (var each in _done) text.Append(text.Length > 0 ? "|" : "").Append(each.Key).Append('=').Append(each.Value);
            return text.ToString();
        }

        public static HintBook Load(string saved)
        {
            var book = new HintBook();
            if (string.IsNullOrEmpty(saved)) return book;
            foreach (string each in saved.Split('|'))
            {
                int at = each.IndexOf('=');
                if (at > 0 && int.TryParse(each.Substring(at + 1), out int n)) book._done[each.Substring(0, at)] = Math.Max(0, Math.Min(Learnt, n));
            }
            return book;
        }

        /// <summary>Which of the hints offered now are shown, in their order: chances first as given, then the unlearnt, <see cref="Most"/> at most.</summary>
        public System.Collections.Generic.List<string> Pick(System.Collections.Generic.IEnumerable<string> chances, System.Collections.Generic.IEnumerable<string> lessons)
        {
            var shown = new System.Collections.Generic.List<string>();
            foreach (string id in chances) if (shown.Count < Most && !shown.Contains(id)) shown.Add(id);
            foreach (string id in lessons) if (shown.Count < Most && !shown.Contains(id) && !Knows(id)) shown.Add(id);
            return shown;
        }
    }
}
