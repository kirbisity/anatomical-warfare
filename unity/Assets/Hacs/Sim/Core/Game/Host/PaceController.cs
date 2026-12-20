// Lane pace (owner 2026-12-14: AI level of detail in watched battles, results may change): the live host's pace level, picked from the clock.
// A large battle that cannot keep real time sheds a level (the far men cheaper: Content/Detail/PaceTables.cs); one with headroom takes a level
// back. Only the clock decides, so only a live run with a clock adapts: clock-free (a proof's run, the twin) never does, nor a duel or a small
// fight (no level is ever shed while the share of real time kept holds), nor a battle that keeps real time at the level it is at.
//
// What it reads, each tick: the game seconds the tick was asked for (its dt times its speed: slow motion asks for less), the game seconds it
// stepped, the wall ms the host's clock says passed since the tick before began (the share of real time kept: stepped / asked, as the wall
// went), and the wall ms the tick itself took (the load: its ms over the stepped ms; under 1 the sim could keep up, with room to spare the
// further under). The share kept low for ShedSeconds sheds a level; the load low enough that the level richer would keep up too, for
// RichSeconds, takes one back. Each level's load is remembered as measured (forgotten after ForgetSeconds), so a level the battle cannot
// afford is not taken back only to be shed again: the hysteresis.
using Hacs.Content;

namespace Hacs.Game.Host
{
    public sealed class PaceController
    {
        private readonly PaceTables _t;
        private readonly double[] _loadAt;
        private readonly double[] _loadSeenAt;
        private double _kept = 1, _load;
        private bool _primed;
        private double _lowFor, _richFor;
        private double _lastWall = double.NaN;

        public PaceController(PaceTables tables)
        {
            _t = tables;
            _loadAt = new double[tables.Levels.Length];
            _loadSeenAt = new double[tables.Levels.Length];
            for (int i = 0; i < _loadAt.Length; i++) _loadAt[i] = double.NaN;
        }

        /// <summary>The level in force (0: the simulation as it is).</summary>
        public int Level { get; private set; }
        /// <summary>The smoothed share of real time kept, and the smoothed load (the sim's ms per ms of game time stepped).</summary>
        public double Kept => _kept;
        public double Load => _load;
        /// <summary>Levels shed and taken back since the bout began.</summary>
        public int Sheds { get; private set; }
        public int Raises { get; private set; }

        /// <summary>
        /// One tick's measure. <paramref name="wallNow"/> the host's clock (ms) as the tick began, <paramref name="tickMs"/> the ms it took,
        /// <paramref name="asked"/> the game seconds it was asked for, <paramref name="stepped"/> those it stepped. <paramref name="large"/>: the
        /// battle is large (the levels act on nothing else); a small one is held at 0. Returns the level for the next tick.
        /// </summary>
        public int Measure(double wallNow, double tickMs, double asked, double stepped, bool large)
        {
            double wallMs = double.IsNaN(_lastWall) ? double.NaN : wallNow - _lastWall;
            _lastWall = wallNow;
            if (!large)
            {
                Level = 0;
                _lowFor = 0;
                _richFor = 0;
                return Level;
            }
            // (a paused or nearly paused tick, the first, or a clock that does not move: no measure)
            if (asked < _t.LeastAsked || !(wallMs > 0) || !(tickMs >= 0)) return Level;
            double kept = stepped / asked;
            if (kept > 1) kept = 1;
            double load = stepped > 0 ? tickMs / (stepped * 1000) : _load;
            if (!_primed)
            {
                _kept = kept;
                _load = load;
                _primed = true;
            }
            else
            {
                _kept += (kept - _kept) * _t.Smoothing;
                _load += (load - _load) * _t.Smoothing;
            }
            double seconds = wallMs / 1000;
            _loadAt[Level] = _load;
            _loadSeenAt[Level] = wallNow;
            // Shed: the share kept low for long enough, and a level left to shed.
            _lowFor = _kept < _t.KeepShare ? _lowFor + seconds : 0;
            if (_lowFor >= _t.ShedSeconds && Level < _t.Deepest)
            {
                Level += 1;
                Sheds += 1;
                _lowFor = 0;
                _richFor = 0;
                return Level;
            }
            // Take back: the level richer, by its last measure (or by the cost this level saved, never measured), would keep up with room.
            if (Level > 0)
            {
                double richer = RicherLoad(wallNow);
                _richFor = _kept >= _t.KeepShare && richer < _t.RichLoad ? _richFor + seconds : 0;
                if (_richFor >= _t.RichSeconds)
                {
                    Level -= 1;
                    Raises += 1;
                    _richFor = 0;
                    _lowFor = 0;
                }
            }
            return Level;
        }

        /// <summary>The load the level richer than this one is expected to have: as last measured there, unless forgotten; then the load now.</summary>
        private double RicherLoad(double wallNow)
        {
            int richer = Level - 1;
            double known = _loadAt[richer];
            if (!double.IsNaN(known) && wallNow - _loadSeenAt[richer] <= _t.ForgetSeconds * 1000) return known;
            // (forgotten or never measured: measured again by going there, while the load here leaves room for it)
            return _load * _t.RicherCost;
        }
    }
}
