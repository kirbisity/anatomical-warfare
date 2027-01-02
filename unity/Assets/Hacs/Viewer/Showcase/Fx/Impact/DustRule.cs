using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// What raises dust when men fight on the ground (2 January 2027: two men wrestling or one finishing the other were hidden behind it). The page's rule (grounddust.js,
    /// <see cref="ImpactRules"/>) took every part that moved faster than a walk and then stood still, for a footfall, whether it had come down or only stirred where it lay, and each
    /// threw a full, slow puff on the last. Here, for every man who is not running:
    ///   a part comes down only if it was off the ground, and as hard as it fell (<see cref="Landed"/>), not as fast as it was waved about;
    ///   ground gives what is loose on it: a patch that has just been raised gives only what this raises over that (<see cref="Give"/>), and lies still again in a few seconds.
    /// Pure (no Unity); one for a fight's plan, in the order of its frames, so a plan grown equals the whole one. It allocates nothing after it is made.
    /// </summary>
    public sealed class DustRule
    {
        /// <summary>How far clear of the ground a part must have been to come down on it (m); the falls that raise nothing and the most (m/s, downward).</summary>
        public const float Lift = 0.25f, FallSoft = 1.4f, FallHard = 4f;
        /// <summary>A patch of ground (m across), how long it takes to lie still again (s, to a third), and the least worth a puff (strength times weight).</summary>
        public const float Patch = 0.7f, Lies = 3f, Least = 0.06f;
        /// <summary>A man runs from this pace (m/s, his hips over the ground); he is on his feet with his hips this high (m).</summary>
        public const float Runs = 2f, OnFeet = 0.55f;

        private const int Slots = 512;
        private readonly float[] _fall;
        private readonly bool[] _clear;
        private readonly long[] _patch = new long[Slots];
        private readonly float[] _raised = new float[Slots], _when = new float[Slots];

        public DustRule(int parts)
        {
            _fall = new float[parts];
            _clear = new bool[parts];
        }

        /// <summary>
        /// A part read for a frame: <paramref name="over"/> its height over the ground (m), <paramref name="up"/> its speed upward (m/s), <paramref name="low"/> whether it touches. How hard
        /// it came down, 0 to 1, in the frame it lands; else 0.
        /// </summary>
        public float Landed(int part, float over, float up, bool low)
        {
            if (!low)
            {
                if (over > Lift) _clear[part] = true;
                _fall[part] = up > 0f ? 0f : Math.Max(_fall[part], -up);
                return 0f;
            }
            float fall = Math.Max(_fall[part], -up);
            bool came = _clear[part];
            _clear[part] = false;
            _fall[part] = 0f;
            return came ? Math.Max(0f, Math.Min(1f, (fall - FallSoft) / (FallHard - FallSoft))) : 0f;
        }

        /// <summary>
        /// The share (0 to 1) of <paramref name="want"/> (strength times weight) the ground at x, z still gives at <paramref name="seconds"/>, and the patch taken as raised by it.
        /// </summary>
        public float Give(float x, float z, float want, float seconds)
        {
            if (!(want >= Least)) return 0f;
            long cx = (long)Math.Floor(x / Patch), cz = (long)Math.Floor(z / Patch), key = (cx << 32) ^ (cz & 0xffffffffL);
            int at = (int)(((cx * 73856093L) ^ (cz * 19349663L)) & (Slots - 1));
            float had = _patch[at] == key && _when[at] > 0f ? _raised[at] * (float)Math.Exp(-Math.Max(0f, seconds - _when[at]) / Lies) : 0f;
            float gives = want - had;
            if (gives < Least) return 0f;
            _patch[at] = key;
            _raised[at] = want;
            _when[at] = Math.Max(seconds, 1e-6f);
            return gives / want;
        }
    }
}
