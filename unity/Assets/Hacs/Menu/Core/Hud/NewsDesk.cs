using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>A line of the battle's news: when it happened, what it says, and how much it matters (3 a general, 2 a break, 1 the rest).</summary>
    public sealed class NewsItem
    {
        public double Time;
        public string Text;
        public int Weight;
    }

    /// <summary>
    /// What a battle's ticker says: not a line a blow but the battle's turns, read from the two sides' figures as they change. Small losses are gathered and said together (at most one
    /// line in <see cref="Every"/> s; a few men in <see cref="Patience"/> s), a general's fall at once. Every figure said is a difference of two readings, never an estimate.
    /// </summary>
    public sealed class NewsDesk
    {
        public const double Every = 2.5, Patience = 7;
        /// <summary>This many men breaking (or killed) at once are news without waiting.</summary>
        public const int Many = 4;

        private readonly List<NewsItem> _log = new List<NewsItem>();
        private SideNumbers _saidLeft, _saidRight;
        private double _last = double.NegativeInfinity, _since = double.NaN;
        private bool _open, _closed;

        /// <summary>Every line so far, oldest first.</summary>
        public IReadOnlyList<NewsItem> Log => _log;
        public NewsItem Latest => _log.Count > 0 ? _log[_log.Count - 1] : null;

        public void Clear()
        {
            _log.Clear();
            _last = double.NegativeInfinity;
            _since = double.NaN;
            _open = _closed = false;
        }

        /// <summary>The figures at <paramref name="time"/>, the sides by name; true where a line was added. Once the day is decided (<paramref name="over"/>) only a general's fall that came with it is
        /// said, and after that nothing until <see cref="Clear"/>: the men who come back then come back to no fight.</summary>
        public bool Read(double time, Lang lang, string left, SideNumbers a, string right, SideNumbers b, bool over = false)
        {
            if (_closed) return false;
            if (!_open || time < _last - 1e-6 && _log.Count > 0) { Clear(); _open = true; _saidLeft = a; _saidRight = b; _last = time - Every; _closed = over; return false; }
            bool said = Fell(time, lang, left, a, ref _saidLeft) | Fell(time, lang, right, b, ref _saidRight);
            if (over) _closed = true;
            if (said || over) return said;
            if (time - _last < Every) return false;
            int broke = Math.Max(a.Broke - _saidLeft.Broke, b.Broke - _saidRight.Broke), dead = Math.Max(a.Dead - _saidLeft.Dead, b.Dead - _saidRight.Dead);
            int rallied = Math.Max(a.Rallied - _saidLeft.Rallied, b.Rallied - _saidRight.Rallied);
            if (broke <= 0 && dead <= 0 && rallied <= 0) { _since = double.NaN; return false; }
            if (double.IsNaN(_since)) _since = time;
            if (broke < Many && dead < Many && time - _since < Patience) return false;
            // (the most of one thing at once is the news; what is not said stays to be said)
            if (broke >= dead && broke >= rallied)
            {
                if (a.Broke - _saidLeft.Broke == broke) { _saidLeft.Broke = a.Broke; return Say(time, lang, "news.broke", left, broke, 2); }
                _saidRight.Broke = b.Broke;
                return Say(time, lang, "news.broke", right, broke, 2);
            }
            if (dead >= rallied)
            {
                if (a.Dead - _saidLeft.Dead == dead) { _saidLeft.Dead = a.Dead; return Say(time, lang, "news.killed", left, dead, 1); }
                _saidRight.Dead = b.Dead;
                return Say(time, lang, "news.killed", right, dead, 1);
            }
            if (a.Rallied - _saidLeft.Rallied == rallied) { _saidLeft.Rallied = a.Rallied; return Say(time, lang, "news.rallied", left, rallied, 1); }
            _saidRight.Rallied = b.Rallied;
            return Say(time, lang, "news.rallied", right, rallied, 1);
        }

        private bool Fell(double time, Lang lang, string side, SideNumbers now, ref SideNumbers said)
        {
            if (!now.HasGeneralFallen || !double.IsNaN(said.GeneralFell)) return false;
            said.GeneralFell = now.GeneralFell;
            Add(time, HudWords.Of(lang, "news.general").Replace("{name}", now.General).Replace("{side}", side), 3);
            return true;
        }

        private bool Say(double time, Lang lang, string key, string side, int n, int weight)
        {
            string line = HudWords.Of(lang, n == 1 && lang == Lang.En ? key + ".one" : key).Replace("{side}", side).Replace("{n}", HudNames.Count(n, lang));
            Add(time, line, weight);
            return true;
        }

        /// <summary>A line of its own (an order given, a duel's blow).</summary>
        public void Add(double time, string text, int weight)
        {
            if (_closed) return;
            _log.Add(new NewsItem { Time = time, Text = text, Weight = weight });
            _last = time;
            _since = double.NaN;
        }
    }
}
