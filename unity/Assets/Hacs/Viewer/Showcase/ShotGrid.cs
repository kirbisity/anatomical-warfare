using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Round 18: a battle's men by where they stand, for the shots (ShowcaseDirector.PlaceShot): a level grid over the men's own extent, built once a frame
    /// from their pelvises with no allocation after the first (arrays grown only when the battle has more men), asked for the men about a point, in a box,
    /// and for the nearest pair of foes. The viewer's own: nothing of the sim's AI.
    /// </summary>
    public sealed class ShotGrid
    {
        /// <summary>The most cells a side.</summary>
        public const int Side = 64;
        /// <summary>The least cell (m).</summary>
        public const float LeastCell = 4f;

        private readonly int[] _head = new int[Side * Side];
        private int[] _next = new int[0];
        /// <summary>Each man mounted (at the start: his horse), red (corner 0), out.</summary>
        public bool[] Mounted = new bool[0], Red = new bool[0], Out = new bool[0];
        /// <summary>The men the last <see cref="Around"/> or <see cref="Box"/> found (the first <see cref="FoundCount"/>).</summary>
        public int[] Found = new int[0];
        public int FoundCount { get; private set; }
        private float[] _x = new float[0], _z = new float[0];
        private float _x0, _z0, _cell = LeastCell;
        private int _cols, _rows, _men;

        public void Build(FrameBuffer frame, IFrameSource source)
        {
            int n = frame.FighterCount;
            if (_next.Length < n)
            {
                _next = new int[n]; Mounted = new bool[n]; Red = new bool[n]; Out = new bool[n]; Found = new int[n]; _x = new float[n]; _z = new float[n];
            }
            _men = n;
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = frame.Particle(i, P.Pelvis);
                _x[i] = p.x; _z[i] = p.z;
                if (p.x < x0) x0 = p.x; if (p.x > x1) x1 = p.x; if (p.z < z0) z0 = p.z; if (p.z > z1) z1 = p.z;
                FighterInfo f = source.Fighter(i);
                Mounted[i] = f.Horse != null; Red[i] = f.Corner == 0;
                Out[i] = FrameFlags.State(frame.Flags[i]) == FrameFlags.Out;
            }
            _cell = Mathf.Max(LeastCell, Mathf.Max(x1 - x0, z1 - z0) / (Side - 1));
            _x0 = x0; _z0 = z0;
            _cols = Mathf.Min(Side, (int)((x1 - x0) / _cell) + 1);
            _rows = Mathf.Min(Side, (int)((z1 - z0) / _cell) + 1);
            for (int c = 0; c < _cols * _rows; c++) _head[c] = -1;
            for (int i = 0; i < n; i++)
            {
                int c = Cell(_x[i], _z[i]);
                _next[i] = _head[c]; _head[c] = i;
            }
        }

        private int Col(float x) => Mathf.Clamp((int)((x - _x0) / _cell), 0, _cols - 1);
        private int Row(float z) => Mathf.Clamp((int)((z - _z0) / _cell), 0, _rows - 1);
        private int Cell(float x, float z) => Row(z) * _cols + Col(x);

        /// <summary>The men in the cells over the box (a superset of those inside it) into <see cref="Found"/>.</summary>
        public void Box(float xa, float za, float xb, float zb)
        {
            FoundCount = 0;
            if (_men == 0 || xb < _x0 - _cell || zb < _z0 - _cell || xa > _x0 + _cols * _cell + _cell || za > _z0 + _rows * _cell + _cell) return;
            int c0 = Col(xa), c1 = Col(xb), r0 = Row(za), r1 = Row(zb);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    for (int i = _head[r * _cols + c]; i >= 0; i = _next[i]) Found[FoundCount++] = i;
        }

        /// <summary>The men in the cells within <paramref name="reach"/> of (x, z).</summary>
        public void Around(float x, float z, float reach) => Box(x - reach, z - reach, x + reach, z + reach);

        /// <summary>The nearest red man and foe of his, neither out, within <paramref name="reach"/> of each other (level m; -1 and float.MaxValue where none).</summary>
        public float NearestFoes(FrameBuffer frame, float reach, out int a, out int b)
        {
            a = -1; b = -1;
            float best = reach * reach;
            int span = Mathf.CeilToInt(reach / _cell);
            for (int i = 0; i < _men; i++)
            {
                if (!Red[i] || Out[i]) continue;
                int ci = Col(_x[i]), ri = Row(_z[i]);
                for (int r = Mathf.Max(0, ri - span); r <= Mathf.Min(_rows - 1, ri + span); r++)
                    for (int c = Mathf.Max(0, ci - span); c <= Mathf.Min(_cols - 1, ci + span); c++)
                        for (int j = _head[r * _cols + c]; j >= 0; j = _next[j])
                        {
                            if (Red[j] || Out[j]) continue;
                            float dx = _x[j] - _x[i], dz = _z[j] - _z[i], d = dx * dx + dz * dz;
                            if (d < best) { best = d; a = i; b = j; }
                        }
            }
            return a >= 0 ? Mathf.Sqrt(best) : float.MaxValue;
        }

        /// <summary>The farthest any man not out stands from <paramref name="at"/> within <paramref name="reach"/> (level m; 0 where none).</summary>
        public float ReachAbout(FrameBuffer frame, Vector3 at, float reach)
        {
            float most = 0f;
            Around(at.x, at.z, reach);
            for (int k = 0; k < FoundCount; k++)
            {
                int i = Found[k];
                if (Out[i]) continue;
                float dx = _x[i] - at.x, dz = _z[i] - at.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < reach && d > most) most = d;
            }
            return most;
        }
    }
}
