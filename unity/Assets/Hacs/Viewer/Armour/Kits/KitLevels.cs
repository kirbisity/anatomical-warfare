using System;

namespace Hacs.Viewer
{
    /// <summary>At which of a kit's three levels each of its wearers is drawn this frame, and whose hung pieces are worked out afresh. No UnityEngine here, and nothing allocated a frame.</summary>
    public sealed class KitLevels
    {
        public const int Near = 0, Crowd = 1, Far = 2;
        /// <summary>From how tall on the screen (px) a crowd man is drawn near, how many of them at most (the tallest), and under how tall he is far.</summary>
        public const double NearPx = 350, FarPx = 80;
        public const int NearMost = 8;
        /// <summary>Under how tall (px) a lead, who keeps bones for every level of his own, goes from the near level to the crowd's.</summary>
        public const double LeadPx = 220;
        /// <summary>How far past a line a man must come back before he changes again.</summary>
        public const double Hysteresis = 0.15;
        /// <summary>How many crowd men's pieces are worked out afresh a frame, the tallest first (half of them); the rest are by turns, every <see cref="RestEvery"/>th time they are posed or as many more as the other half goes round, and between those keep their angles.</summary>
        public const int SolvesMost = 120, RestEvery = 4;
        /// <summary>The near slots in use (a measure may take some away).</summary>
        public static int NearSlots = NearMost;

        private readonly int[] _slots = new int[NearMost];
        private readonly double[] _slotPx = new double[NearMost];
        // the men counted by their height this frame (a bin a quarter octave from 8 px), for the next frame's line
        private readonly int[] _tall = new int[40];
        private double _solvePx;
        private int _every = RestEvery;

        /// <summary>The crowd man in each near slot (-1 none).</summary>
        public int InSlot(int slot) => _slots[slot];

        public KitLevels() { Clear(); }

        public void Clear()
        {
            for (int i = 0; i < NearMost; i++) _slots[i] = -1;
            _solvePx = 0;
            _every = RestEvery;
            Array.Clear(_tall, 0, _tall.Length);
        }

        private int _count;
        private readonly int[] _want = new int[NearMost];

        /// <summary>A frame's count begins: tell it every wearer of the crowd in view (<see cref="Count"/>), then <see cref="Settle"/>.</summary>
        public void Begin()
        {
            _count = 0;
            Array.Clear(_tall, 0, _tall.Length);
        }

        /// <summary>Crowd man <paramref name="man"/> is <paramref name="px"/> tall, and was near (or not) in the last frame.</summary>
        public void Count(int man, double px, bool wasNear)
        {
            _tall[Bin(px)]++;
            if (px < (wasNear ? NearPx * (1 - Hysteresis) : NearPx)) return;
            // (a man already near keeps his slot against one no taller than he by the margin)
            double weight = wasNear ? px * (1 + Hysteresis) : px;
            int at = _count < NearSlots ? _count++ : NearSlots;
            while (at > 0 && _slotPx[at - 1] < weight)
            {
                if (at < NearSlots) { _slotPx[at] = _slotPx[at - 1]; _want[at] = _want[at - 1]; }
                at--;
            }
            if (at == NearSlots) return;
            _slotPx[at] = weight;
            _want[at] = man;
        }

        /// <summary>The near slots given out: a man near before keeps his own.</summary>
        public void Settle()
        {
            for (int slot = 0; slot < NearMost; slot++)
            {
                int at = _slots[slot] < 0 ? -1 : Array.IndexOf(_want, _slots[slot], 0, _count);
                if (at < 0) _slots[slot] = -1;
                else _want[at] = -1;
            }
            for (int i = 0, slot = 0; i < _count; i++)
            {
                if (_want[i] < 0) continue;
                while (_slots[slot] >= 0) slot++;
                _slots[slot] = _want[i];
            }
            int solved = 0, bin = _tall.Length - 1;
            for (; bin >= 0 && solved + _tall[bin] <= SolvesMost / 2; bin--) solved += _tall[bin];
            _solvePx = bin < 0 ? 0 : 8 * Math.Pow(2, (bin + 1) / 4.0);
            int rest = 0;
            for (; bin >= 0; bin--) rest += _tall[bin];
            _every = Math.Max(RestEvery, (rest + SolvesMost / 2 - 1) / (SolvesMost / 2));
        }

        private static int Bin(double px) => px <= 8 ? 0 : Math.Min(39, (int)(4 * Math.Log(px / 8, 2)));

        public int SlotOf(int man) => Array.IndexOf(_slots, man);

        /// <summary>The level of a crowd man who is not in a near slot, from the one he was at.</summary>
        public static int LevelOf(double px, int was) => px < (was == Far ? FarPx * (1 + Hysteresis) : FarPx) ? Far : Crowd;

        /// <summary>The level of a lead, from the one he was at.</summary>
        public static int LeadLevelOf(double px, int was) => px >= (was == Near ? LeadPx : LeadPx * (1 + Hysteresis)) ? Near : LevelOf(px, was);

        /// <summary>Whether a crowd man's pieces keep their angles this time he is posed.</summary>
        public bool Holds(int man, double px, long frame) => px < _solvePx && (frame + man) % _every != 0;
    }
}
