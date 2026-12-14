using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// (round 24, the per-frame garbage) System.Random's numbers for a seed, from one instance seeded again for each event (<see cref="Reset"/>), not a
    /// new System.Random (and its 56-int table) for each blow, splash and puff. The algorithm is System.Random's own (Knuth's subtractive generator, as
    /// .NET Framework and Mono have it), so every effect throws the same particles as before; FxGarbageTests checks it against System.Random.
    /// </summary>
    public sealed class SeedRandom
    {
        private const int Big = int.MaxValue, Seed = 161803398;
        private readonly int[] _table = new int[56];
        private int _next, _nextP;

        public SeedRandom(int seed = 0) => Reset(seed);

        /// <summary>Seeded again, as <c>new System.Random(seed)</c> is; this instance back, for <c>var rng = _rng.Reset(seed)</c>.</summary>
        public SeedRandom Reset(int seed)
        {
            int[] t = _table;
            int subtraction = seed == int.MinValue ? int.MaxValue : Math.Abs(seed);
            int mj = Seed - subtraction;
            t[55] = mj;
            int mk = 1;
            for (int i = 1; i < 55; i++)
            {
                int ii = 21 * i % 55;
                t[ii] = mk;
                mk = mj - mk;
                if (mk < 0) mk += Big;
                mj = t[ii];
            }
            for (int k = 1; k < 5; k++)
                for (int i = 1; i < 56; i++)
                {
                    t[i] -= t[1 + (i + 30) % 55];
                    if (t[i] < 0) t[i] += Big;
                }
            _next = 0;
            _nextP = 21;
            return this;
        }

        private int Sample()
        {
            int next = _next, nextP = _nextP;
            if (++next >= 56) next = 1;
            if (++nextP >= 56) nextP = 1;
            int value = _table[next] - _table[nextP];
            if (value == Big) value--;
            if (value < 0) value += Big;
            _table[next] = value;
            _next = next;
            _nextP = nextP;
            return value;
        }

        /// <summary>System.Random.NextDouble.</summary>
        public double NextDouble() => Sample() * (1.0 / Big);

        /// <summary>(float)NextDouble(): the effects' R().</summary>
        public float F() => (float)NextDouble();
    }
}
