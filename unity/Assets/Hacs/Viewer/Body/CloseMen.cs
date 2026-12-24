using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// Which of a crowd's men are drawn as a duellist is (their outfit at full detail, jointed hands): those who stand tallest on the screen, however many fight, and any the viewer asks for by
    /// name (the man played, the man he is locked on). No UnityEngine here, and nothing allocated a frame.
    /// </summary>
    public sealed class CloseMen
    {
        /// <summary>How many at most, from how tall on the screen (px), how far past a line a man must come back before he changes again, and how long (s) one body fades into the other.</summary>
        public const int Room = 32, UsualMost = 14;
        public const double UsualPx = 170, Hysteresis = 0.15, FadeSeconds = 0.2;
        /// <summary>A man asked for by name counts as this tall.</summary>
        public const double Always = 1e6;

        private readonly int[] _man = new int[Room], _was = new int[Room];
        private readonly double[] _weight = new double[Room];
        private int _wasCount;

        public int Most = UsualMost;
        public double Px = UsualPx;
        public int Count { get; private set; }
        public int this[int k] => _man[k];

        public void Clear() => Count = _wasCount = 0;

        /// <summary>A frame's count begins: tell it every crowd man in view (<see cref="Add"/>).</summary>
        public void Begin()
        {
            Array.Copy(_man, _was, Count);
            _wasCount = Count;
            Count = 0;
        }

        /// <summary>Crowd man <paramref name="man"/> is <paramref name="px"/> tall on the screen.</summary>
        public void Add(int man, double px)
        {
            bool close = Array.IndexOf(_was, man, 0, _wasCount) >= 0;
            int most = Math.Min(Most, Room);
            if (most <= 0 || px < (close ? Px * (1 - Hysteresis) : Px)) return;
            // (a man already close keeps his place against one no taller than he by the margin)
            double weight = close ? px * (1 + Hysteresis) : px;
            int at = Count < most ? Count++ : most;
            for (; at > 0 && _weight[at - 1] < weight; at--)
            {
                if (at == most) continue;
                _weight[at] = _weight[at - 1];
                _man[at] = _man[at - 1];
            }
            if (at == most) return;
            _weight[at] = weight;
            _man[at] = man;
        }

        public bool Has(int man) => Array.IndexOf(_man, man, 0, Count) >= 0;

        /// <summary>How much of the close body is drawn (0 none, 1 all), a frame of <paramref name="dt"/> s on; at once where nothing was there to fade from (<paramref name="cut"/>).</summary>
        public static float Faded(float share, bool close, bool cut, double dt)
        {
            if (cut) return close ? 1f : 0f;
            float step = (float)(Math.Max(0, dt) / FadeSeconds);
            return close ? Math.Min(1f, share + step) : Math.Max(0f, share - step);
        }
    }
}
