using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The man played as the last few answers left him, each at its frame, read at any frame between (lane smooth-near): the follow camera follows
    /// him where he is drawn (<see cref="LiveSmooth"/>'s playhead), not where the newest answer has him, so the camera and the man it follows move
    /// together and smoothly whatever the sim's answer rate. His places, walk and the foe's place are blended; his facing the short way round;
    /// his flags and words are the earlier answer's. A fixed ring of copies: nothing is allocated once it is full.
    /// </summary>
    public sealed class PlayerTrail
    {
        public const int Size = 16;
        private readonly LivePlayer[] _ring = new LivePlayer[Size];
        private readonly double[] _frame = new double[Size];
        private int _count, _next;
        private readonly LivePlayer _drawn = new LivePlayer();

        public int Count => _count;

        public void Clear()
        {
            _count = 0;
            _next = 0;
        }

        /// <summary>The man as an answer left him, at its newest frame (an older or the same frame than the last kept replaces from there).</summary>
        public void Add(double frame, LivePlayer me)
        {
            if (me == null) return;
            while (_count > 0 && _frame[Index(_count - 1)] >= frame) { _count--; _next = (_next + Size - 1) % Size; }
            LivePlayer into = _ring[_next] ??= new LivePlayer();
            Copy(me, into);
            _frame[_next] = frame;
            _next = (_next + 1) % Size;
            if (_count < Size) _count++;
        }

        /// <summary>The man at <paramref name="frame"/> (null: none kept). Before the oldest kept: the oldest; past the newest: the newest.</summary>
        public LivePlayer At(double frame)
        {
            if (_count == 0) return null;
            int last = Index(_count - 1);
            if (frame >= _frame[last]) return _ring[last];
            int first = Index(0);
            if (frame <= _frame[first]) return _ring[first];
            for (int k = _count - 2; k >= 0; k--)
            {
                int a = Index(k), b = Index(k + 1);
                if (_frame[a] > frame) continue;
                LivePlayer from = _ring[a], to = _ring[b];
                if (from.Fighter != to.Fighter) return to;
                double share = (frame - _frame[a]) / Math.Max(1e-9, _frame[b] - _frame[a]);
                Blend(from, to, share, _drawn);
                return _drawn;
            }
            return _ring[first];
        }

        private int Index(int k) => (_next - _count + k + 2 * Size) % Size;

        private static void Copy(LivePlayer a, LivePlayer o)
        {
            o.Fighter = a.Fighter; o.Flags = a.Flags; o.More = a.More; o.Action = a.Action;
            o.MeX = a.MeX; o.MeY = a.MeY; o.MeZ = a.MeZ; o.Facing = a.Facing; o.VelocityX = a.VelocityX; o.VelocityZ = a.VelocityZ;
            o.IntentX = a.IntentX; o.IntentZ = a.IntentZ; o.FoeX = a.FoeX; o.FoeY = a.FoeY; o.FoeZ = a.FoeZ;
        }

        /// <summary><paramref name="a"/> to <paramref name="b"/> by <paramref name="s"/> into <paramref name="o"/>.</summary>
        public static void Blend(LivePlayer a, LivePlayer b, double s, LivePlayer o)
        {
            Copy(a, o);
            o.MeX = Mix(a.MeX, b.MeX, s); o.MeY = Mix(a.MeY, b.MeY, s); o.MeZ = Mix(a.MeZ, b.MeZ, s);
            o.VelocityX = Mix(a.VelocityX, b.VelocityX, s); o.VelocityZ = Mix(a.VelocityZ, b.VelocityZ, s);
            double turn = b.Facing - a.Facing;
            if (!double.IsNaN(turn))
            {
                turn = Math.IEEERemainder(turn, 2 * Math.PI);
                o.Facing = a.Facing + turn * s;
            }
            if (a.HasFoe && b.HasFoe) { o.FoeX = Mix(a.FoeX, b.FoeX, s); o.FoeY = Mix(a.FoeY, b.FoeY, s); o.FoeZ = Mix(a.FoeZ, b.FoeZ, s); }
            if (a.HasIntent && b.HasIntent) { o.IntentX = Mix(a.IntentX, b.IntentX, s); o.IntentZ = Mix(a.IntentZ, b.IntentZ, s); }
        }

        private static double Mix(double a, double b, double s) => double.IsNaN(a) || double.IsNaN(b) ? (s < 0.5 ? a : b) : a + (b - a) * s;
    }
}
