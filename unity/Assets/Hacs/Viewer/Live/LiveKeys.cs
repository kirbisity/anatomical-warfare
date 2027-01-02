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
        private bool _hasView, _blur, _hasPlay, _hasStick, _stickOn, _conclude;
        private double _stickDx, _stickDy, _stickAmount;
        private double _eyeX, _eyeZ, _atX, _atZ, _half;
        private int? _play;
        private int _proofFell = -1;

        /// <summary>For the proof's walks alone: the man put out of the fight at the next tick (HostTick.ProofFell).</summary>
        public void ProofFell(int man) => _proofFell = man;

        /// <summary>For the proof's walks alone: while true every tick says that the field has been quiet its minute (HostTick.ProofStill).</summary>
        public bool ProofStill;
        private bool _wake;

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

        /// <summary>
        /// A named action asked (touch): sent as the key the pad answers it under (<see cref="Hacs.Game.Host.FightKeys.KeyOf"/>). The keyboard presses
        /// its own key names through <see cref="Press"/>, which go out unchanged; <see cref="Hacs.Game.Host.FightKeys.ActionOf"/> says what each means.
        /// </summary>
        public void PressAction(Hacs.Game.Host.FightAction action, double t)
        {
            string key = Hacs.Game.Host.FightKeys.KeyOf(action);
            if (key != null) Press(key, t);
        }

        /// <summary>The Conclude button: a defeat standing called is made the verdict now. Sent once with the next tick as `"actions":[{"kind":"conclude"}]` (SimStep's conclude).</summary>
        public void Conclude() => _conclude = true;

        /// <summary>A held action let go at <paramref name="t"/>.</summary>
        public void ReleaseAction(Hacs.Game.Host.FightAction action, double t)
        {
            string key = Hacs.Game.Host.FightKeys.KeyOf(action);
            if (key != null) Release(key, t);
        }

        /// <summary>
        /// The touch stick's throw now (touch.js: the stick event's dx, dy on the screen, right and down, and amount 0..1), sent with the next tick as
        /// `"stick": { "dx", "dy", "amount" }`; the sim makes it the floor way of the camera's axes (HostPad.Touch). The latest throw before a tick wins.
        /// An amount of 0 or less is the same as <see cref="StickEnd"/>.
        /// </summary>
        public void Stick(double dx, double dy, double amount)
        {
            if (!(amount > 0)) { StickEnd(); return; }
            _stickDx = dx; _stickDy = dy; _stickAmount = amount;
            _stickOn = true;
            _hasStick = true;
        }

        /// <summary>The stick let go (touch.js stickEnd): sent as `"stick": null`.</summary>
        public void StickEnd()
        {
            _stickOn = false;
            _hasStick = true;
        }

        /// <summary>The window lost the focus: every key let go as the page's blur lets them go (the sidecar's pad does it, from <c>blur</c>).</summary>
        public void Blur()
        {
            _held.Clear();
            _blur = true;
        }

        /// <summary>Watch (null) or Play (the man's id) switched mid-bout.</summary>
        /// <param name="wake">The man played fell and the player wakes as this one: his side keeps its orders.</param>
        public void Play(int? player, bool wake = false)
        {
            _play = player;
            _wake = wake;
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
            if (!_hasView && !_hasPlay && !_blur && !_hasStick && !_conclude && _proofFell < 0 && !ProofStill && _pending.Count == 0) return null;
            StringBuilder j = _json.Clear().Append('{');
            bool first = true;
            if (_hasPlay)
            {
                j.Append("\"play\":{\"player\":").Append(_play.HasValue ? _play.Value.ToString(CultureInfo.InvariantCulture) : "null").Append(_wake ? ",\"wake\":true}" : "}");
                first = false;
            }
            if (_proofFell >= 0)
            {
                if (!first) j.Append(',');
                j.Append("\"proofFell\":").Append(_proofFell.ToString(CultureInfo.InvariantCulture));
                _proofFell = -1;
                first = false;
            }
            if (ProofStill)
            {
                if (!first) j.Append(',');
                j.Append("\"proofStill\":true");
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
            if (_hasStick)
            {
                if (!first) j.Append(',');
                j.Append("\"stick\":");
                if (_stickOn)
                {
                    j.Append("{\"dx\":");
                    Number(j, _stickDx).Append(",\"dy\":");
                    Number(j, _stickDy).Append(",\"amount\":");
                    Number(j, _stickAmount).Append('}');
                }
                else j.Append("null");
                first = false;
            }
            if (_conclude)
            {
                if (!first) j.Append(',');
                j.Append("\"actions\":[{\"kind\":\"conclude\"}]");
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
            _conclude = false;
            _hasPlay = false;
            _hasStick = false;
        }

        /// <summary>Watch or Play switched: the keys held are let go here without a word (the sidecar's pad clears its own, main.js segmented('#modes')).</summary>
        public void Forget() => _held.Clear();

        /// <summary>A new bout: nothing held, nothing owed.</summary>
        public void Clear()
        {
            _pending.Clear();
            _held.Clear();
            ProofStill = false;
            _blur = false;
            _conclude = false;
            _hasPlay = false;
            _hasView = false;
            _hasStick = false;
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

    /// <summary>
    /// Keys pressed by a script, not a hand (the clip, the tests): each press at its time from the bout's opening, held so long. The times put on
    /// the keys are the script's own (the opening's clock plus them), as live-check.mjs's scripted session times them.
    /// </summary>
    public sealed class LiveKeyScript
    {
        public struct Press { public double At, Hold; public string Key; }
        public readonly List<Press> Presses = new List<Press>();
        private int[] _state = new int[0];

        /// <summary>The script of live-check.mjs's scripted session (KNIGHT_CLOSES): the knight walks in, locks on, guards, strikes, steps out, runs, strikes again.</summary>
        public static LiveKeyScript KnightCloses()
        {
            var s = new LiveKeyScript();
            double[] at = { 0.3, 1.6, 2.5, 3.5, 4.0, 4.6, 5.2, 5.8, 6.3, 6.35, 7.8, 8.3, 8.9, 9.5, 10.5, 11.4, 11.8 };
            string[] key = { "w", "tab", "t", "j", "k", "u", "e", "t", "w", "shift", "j", "l", "k", "a", "t", "m", "j" };
            double[] hold = { 2.1, 0.08, 0.8, 0.07, 0.07, 0.08, 0.07, 0.1, 1.3, 1.0, 0.07, 0.08, 0.07, 0.8, 0.7, 0.07, 0.07 };
            for (int i = 0; i < at.Length; i++) s.Presses.Add(new Press { At = at[i], Key = key[i], Hold = hold[i] });
            return s;
        }

        /// <summary>From the start again (a new bout).</summary>
        public void Rewind() => _state = new int[Presses.Count];

        /// <summary>The script's presses and lettings go due by <paramref name="now"/>, the bout having opened at <paramref name="opened"/>.</summary>
        public void Feed(LiveKeys keys, double opened, double now)
        {
            if (_state.Length != Presses.Count) Rewind();
            // (in the script's order of time: a press and a letting go both due come in their own order)
            for (;;)
            {
                int next = -1;
                double soonest = double.PositiveInfinity;
                for (int i = 0; i < Presses.Count; i++)
                {
                    if (_state[i] == 2) continue;
                    double t = opened + Presses[i].At + (_state[i] == 1 ? Presses[i].Hold : 0);
                    if (t <= now && t < soonest) { soonest = t; next = i; }
                }
                if (next < 0) return;
                if (_state[next] == 0) keys.Press(Presses[next].Key, soonest);
                else keys.Release(Presses[next].Key, soonest);
                _state[next]++;
            }
        }

        /// <summary>The script's length (s): its last letting go.</summary>
        public double Seconds
        {
            get { double end = 0; foreach (Press p in Presses) end = System.Math.Max(end, p.At + p.Hold); return end; }
        }
    }
}
