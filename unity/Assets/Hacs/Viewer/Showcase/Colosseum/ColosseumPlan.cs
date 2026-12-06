using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The amphitheatre's numbers (slice C1, the second flagship). The sand, the podium, the treads and the storey are the page's own (props/arenasize.js COLOSSEUM,
    /// render.js buildColosseum, props/arena.js arenaColosseum and its ARENA_* constants). What is the showcase's own (D30: the graphics are free) is said so: the page
    /// turns its arcades outward, where no camera of the fight sees them, and seats the whole bowl; the user's references look up from the sand at arcades in tiers,
    /// the upper ones open to the sky, so here the cavea is two bands of seats, each backed by an arcade, the top one open, and the awning's opening is the look's.
    /// Everything is in the ellipse's own measure: a point of the plan is (s * Rx * cos t, y, s * Rz * sin t), s the share of the sand's half-axes (1 at the podium).
    /// </summary>
    [Serializable]
    public sealed class ColosseumPlan
    {
        // ---- the page's
        /// <summary>The sand's half-axes inside the podium wall (m): arenasize.js COLOSSEUM rx, rz.</summary>
        public float Rx = 22f, Rz = 13f;
        /// <summary>The podium wall (render.js buildColosseum podiumHeight), its balustrade (arena.js: 0.85 m, the inscribed face) and the marble deck behind it (+0.2 m).</summary>
        public float Podium = 3.2f, Balustrade = 0.85f, Deck = 0.2f;
        /// <summary>The treads: each <see cref="Step"/> of the ellipse deep and <see cref="Rise"/> m over the one below, the first at <see cref="FirstTread"/> of the ellipse (arena.js treadIn, treadY).</summary>
        public float Step = 0.04f, Rise = 0.62f, FirstTread = 1.04f;
        /// <summary>The page's rows (22) and bays round its outer wall (80): kept for the record; the bowl below stands fewer of each nearer the sand.</summary>
        public int PageTiers = 22, PageBays = 80;
        /// <summary>A storey of the arcade (arena.js ARENA_STOREY, ARENA_ARCH the opening's half width, ARENA_IMPOST where the arch springs, ARENA_ENTABLATURE its top).</summary>
        public float Storey = 6.2f, Arch = 1.1f, Impost = 3.7f, Entablature = 5.4f;
        /// <summary>The gates through the podium (arena.js): the great ones on the long axis 2.2 m wide and 2.6 high, the lesser 1.3 by 2.0; the wall 0.6 m thick, the passage 2.6 m deep.</summary>
        public float GateBig = 2.2f, GateBigHigh = 2.6f, GateSmall = 1.3f, GateSmallHigh = 2.0f, WallDepth = 0.6f, Passage = 2.6f;

        // ---- the showcase's own
        /// <summary>The lower band of seats (rows) on the podium, and the upper band on the first arcade.</summary>
        public int LowerRows = 9, UpperRows = 5;
        /// <summary>Bays of each inner arcade (the page's awning has 40 widths: one a bay).</summary>
        public int Bays = 40;
        /// <summary>The lower arcade: a shorter storey (m), its arch's half width, spring and top; how deep its gallery is behind (m).</summary>
        public float LowStorey = 5.2f, LowArch = 1.0f, LowImpost = 3.1f, LowEntablature = 4.5f, Gallery = 2.6f;
        /// <summary>The wall above the top arcade: its height (m), and the masts standing over it.</summary>
        public float Attic = 2.4f, Mast = 3.6f;
        /// <summary>The awning: its widths, the share of each bay of them that is sky, the ellipse's share its inner ring hangs over (the page: 40, 0.3, 1.3), its sag (m).</summary>
        public int Sails = 40;
        public float SailGap = 0.3f, Oculus = 1.3f, SailSag = 0.7f;

        // ---- derived: where each part stands
        public float TreadIn(int row) => FirstTread + row * Step;
        public float DeckY => Podium + Deck;
        public float LowerY(int row) => DeckY + row * Rise;
        /// <summary>The lower arcade's foot: the walk behind the last lower row, a tread deep.</summary>
        public float LowWallS => TreadIn(LowerRows) + Step * 0.5f;
        public float LowWallY => LowerY(LowerRows - 1);
        public float UpperS0 => LowWallS + 0.02f;
        public float UpperY0 => LowWallY + LowStorey;
        public float UpperIn(int row) => UpperS0 + row * Step;
        public float UpperY(int row) => UpperY0 + row * Rise;
        public float TopWallS => UpperIn(UpperRows) + Step * 0.5f;
        public float TopWallY => UpperY(UpperRows - 1);
        public float AtticY => TopWallY + Storey;
        public float RimY => AtticY + Attic;
        public float MastY => RimY + Mast;
        /// <summary>The outermost the building goes (the top arcade's gallery behind it).</summary>
        public float OuterS => TopWallS + 0.1f;

        // ---- the ellipse

        public Vector3 At(float s, float t, float y) => new Vector3(s * Rx * Mathf.Cos(t), y, s * Rz * Mathf.Sin(t));
        /// <summary>The unit way out of the ellipse at t (level), and along it (t rising).</summary>
        public Vector3 Out(float s, float t)
        {
            var n = new Vector3(Rz * Mathf.Cos(t), 0f, Rx * Mathf.Sin(t));
            return n.normalized;
        }
        public Vector3 Along(float s, float t) => new Vector3(-Rx * Mathf.Sin(t), 0f, Rz * Mathf.Cos(t)).normalized;
        /// <summary>The share of the ellipse a point of the ground is at (1 on the podium's line) and its angle.</summary>
        public float ShareOf(float x, float z) => Mathf.Sqrt(x * x / (Rx * Rx) + z * z / (Rz * Rz));
        public float AngleOf(float x, float z) => Mathf.Atan2(z / Rz, x / Rx);
    }

    /// <summary>The ellipse at one share by its length: the angle a given way round it (m), for bays and seats of equal width (arena.js arenaEllipsePath).</summary>
    public sealed class EllipsePath
    {
        private readonly float[] _length;
        private readonly int _n;
        public readonly float A, B, Length;

        public EllipsePath(float a, float b, int samples = 2048)
        {
            A = a; B = b; _n = samples;
            _length = new float[samples + 1];
            float px = a, pz = 0f;
            for (int i = 1; i <= samples; i++)
            {
                float t = i / (float)samples * Mathf.PI * 2f;
                float x = a * Mathf.Cos(t), z = b * Mathf.Sin(t);
                _length[i] = _length[i - 1] + Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                px = x; pz = z;
            }
            Length = _length[samples];
        }

        /// <summary>The angle at <paramref name="u"/> m round from t = 0 (any u: it wraps).</summary>
        public float AngleAt(float u)
        {
            float turns = Mathf.Floor(u / Length);
            float w = u - turns * Length;
            int lo = 0, hi = _n;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (_length[mid] <= w) lo = mid; else hi = mid; }
            float span = _length[hi] - _length[lo];
            float f = span > 1e-6f ? (w - _length[lo]) / span : 0f;
            return (turns + (lo + f) / _n) * Mathf.PI * 2f;
        }

        /// <summary>How far round (m) the angle t is.</summary>
        public float LengthAt(float t)
        {
            float turn = t / (Mathf.PI * 2f);
            float turns = Mathf.Floor(turn);
            float at = (turn - turns) * _n;
            int lo = Mathf.Min(_n - 1, Mathf.FloorToInt(at));
            return turns * Length + Mathf.Lerp(_length[lo], _length[lo + 1], at - lo);
        }
    }
}
