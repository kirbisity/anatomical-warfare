using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The player's keys and the camera's view, as the keys form of a tick carries them to the sidecar (slice LS4; unity/Tools~/live/PROTOCOL.md,
    /// pad.mjs makes them the page's command, orders and actions): `{ "play": { "player": id | null }, "view": { "eye": [x, z], "at": [x, z],
    /// "half": h }, "keys": [{ "key", "down", "t" }], "blur": true }`, in JS axes. A key comes once on its press and once on its letting go (no
    /// repeats); its time is the player's clock, on which the page times a tap of the guard and the run's throttle. What a tick in flight could not
    /// carry waits for the next (<see cref="Json"/> then <see cref="Sent"/> once <see cref="LiveSim.Tick"/> took it). No UnityEngine: the doubles
    /// are written so that JSON.parse reads back the very same ones.
    /// </summary>
    public sealed class LiveKeys
    {
        private struct KeyEvent { public string Key; public bool Down; public double T; }

        private readonly List<KeyEvent> _pending = new List<KeyEvent>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly StringBuilder _json = new StringBuilder(256);
        private bool _hasView, _blur, _hasPlay;
        private double _eyeX, _eyeZ, _atX, _atZ, _half;
        private int? _play;

        /// <summary>The keys held now (page names).</summary>
        public IReadOnlyCollection<string> Held => _held;
        /// <summary>Key events not yet sent.</summary>
        public int Pending => _pending.Count;
        /// <summary>The time of the oldest key event not yet sent (NaN if none): the bench's input-to-frame latency starts there.</summary>
        public double OldestPending => _pending.Count > 0 ? _pending[0].T : double.NaN;

        /// <summary>A key pressed (its page name: KeyboardEvent.key lower-cased) at <paramref name="t"/>; a key already held is not pressed again.</summary>
        public void Press(string key, double t)
        {
            if (_held.Add(key)) _pending.Add(new KeyEvent { Key = key, Down = true, T = t });
        }

        /// <summary>A held key let go at <paramref name="t"/>.</summary>
        public void Release(string key, double t)
        {
            if (_held.Remove(key)) _pending.Add(new KeyEvent { Key = key, Down = false, T = t });
        }

        /// <summary>The window lost the focus: every key let go as the page's blur lets them go (the sidecar's pad does it, from <c>blur</c>).</summary>
        public void Blur()
        {
            _held.Clear();
            _blur = true;
        }

        /// <summary>Watch (null) or Play (the man's id) switched mid-bout.</summary>
        public void Play(int? player)
        {
            _play = player;
            _hasPlay = true;
        }

        /// <summary>The camera's view now, in JS axes (Unity's z negated): where it stands and what it looks at on the floor, half the picture's width (rad).</summary>
        public void View(double eyeX, double eyeZ, double atX, double atZ, double half)
        {
            _eyeX = eyeX; _eyeZ = eyeZ; _atX = atX; _atZ = atZ; _half = half;
            _hasView = true;
        }

        /// <summary>The tick's JSON now (null if it has nothing to say). Kept until <see cref="Sent"/>.</summary>
        public string Json()
        {
            if (!_hasView && !_hasPlay && !_blur && _pending.Count == 0) return null;
            StringBuilder j = _json.Clear().Append('{');
            bool first = true;
            if (_hasPlay)
            {
                j.Append("\"play\":{\"player\":").Append(_play.HasValue ? _play.Value.ToString(CultureInfo.InvariantCulture) : "null").Append('}');
                first = false;
            }
            if (_hasView)
            {
                if (!first) j.Append(',');
                j.Append("\"view\":{\"eye\":[");
                Number(j, _eyeX).Append(',');
                Number(j, _eyeZ).Append("],\"at\":[");
                Number(j, _atX).Append(',');
                Number(j, _atZ).Append("],\"half\":");
                Number(j, _half).Append('}');
                first = false;
            }
            if (_pending.Count > 0)
            {
                if (!first) j.Append(',');
                j.Append("\"keys\":[");
                for (int i = 0; i < _pending.Count; i++)
                {
                    if (i > 0) j.Append(',');
                    j.Append("{\"key\":");
                    Text(j, _pending[i].Key).Append(",\"down\":").Append(_pending[i].Down ? "true" : "false").Append(",\"t\":");
                    Number(j, _pending[i].T).Append('}');
                }
                j.Append(']');
                first = false;
            }
            if (_blur)
            {
                if (!first) j.Append(',');
                j.Append("\"blur\":true");
            }
            return j.Append('}').ToString();
        }

        /// <summary>The JSON went out with a tick: its keys, its blur and its switch are spent (the view is sent again with every tick).</summary>
        public void Sent()
        {
            _pending.Clear();
            _blur = false;
            _hasPlay = false;
        }

        /// <summary>A new bout: nothing held, nothing owed.</summary>
        public void Clear()
        {
            _pending.Clear();
            _held.Clear();
            _blur = false;
            _hasPlay = false;
            _hasView = false;
        }

        // (G17 reads back as the same double in every runtime; JSON has no NaN or infinity: null, which the pad takes as none)
        private static StringBuilder Number(StringBuilder j, double v) =>
            double.IsNaN(v) || double.IsInfinity(v) ? j.Append("null") : j.Append(v.ToString("G17", CultureInfo.InvariantCulture));

        private static StringBuilder Text(StringBuilder j, string s)
        {
            j.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') j.Append('\\').Append(c);
                else if (c < 0x20) j.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else j.Append(c);
            }
            return j.Append('"');
        }
    }
}
