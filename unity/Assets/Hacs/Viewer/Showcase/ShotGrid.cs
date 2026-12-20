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
        /// <summary>Each man down (not out: on the ground, crawling, knocked over).</summary>
        public bool[] Down = new bool[0];
        /// <summary>Round 20: each man's long things as the viewer draws them (a pike's, spear's, lance's or polearm's shaft, a banner's pole): up to two
        /// segments a man, tail xyz and tip xyz (<see cref="Shaft"/>), how many (<see cref="Shafts"/>), and whether each carries a flag's cloth.</summary>
        public float[] Shaft = new float[0];
        public byte[] Shafts = new byte[0];
        public bool[] Cloth = new bool[0];
        /// <summary>Round 20: the longest of the frame's long things (m): how far past a man's cell one may reach.</summary>
        public float LongestShaft { get; private set; }
        /// <summary>Round 20: a weapon this long or longer (m) is a long thing the lens keeps clear of: a spear, pike, lance, polearm or banner, not a sword.</summary>
        public const float LongThing = 1.6f;
        private System.Collections.Generic.IReadOnlyList<WeaponInfo> _kinds;
        private bool[] _long = new bool[0], _flag = new bool[0];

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
                _next = new int[n]; Mounted = new bool[n]; Red = new bool[n]; Out = new bool[n]; Down = new bool[n]; Found = new int[n]; _x = new float[n]; _z = new float[n];
                Shaft = new float[n * 12]; Shafts = new byte[n]; Cloth = new bool[n * 2];
            }
            Kinds(source);
            LongestShaft = 0f;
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
                Down[i] = FrameFlags.State(frame.Flags[i]) == FrameFlags.Down;
                Shafts[i] = 0;
                byte flags = frame.Flags[i];
                if (FrameFlags.HasMain(flags)) Long(frame.Main, frame.MainKind[i], i);
                if (FrameFlags.HasOff(flags)) Long(frame.Off, frame.OffKind[i], i);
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

        /// <summary>Round 20: which of the source's weapons are long things, and which of those fly a flag (by its kind's name: the viewer draws the cloth on it).</summary>
        private void Kinds(IFrameSource source)
        {
            var kinds = source.Weapons;
            if (ReferenceEquals(kinds, _kinds) && _long.Length == (kinds?.Count ?? 0)) return;
            _kinds = kinds;
            int n = kinds?.Count ?? 0;
            _long = new bool[n]; _flag = new bool[n];
            for (int k = 0; k < n; k++)
            {
                WeaponInfo w = kinds[k];
                if (w == null) continue;
                string name = w.Kind ?? "";
                _flag[k] = name.IndexOf("banner", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("standard", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("flag", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("nobori", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("guidon", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("pennon", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || System.Array.IndexOf(Standards, name) >= 0;
                _long[k] = w.Length >= LongThing || _flag[k];
            }
            var said = new System.Text.StringBuilder();
            for (int k = 0; k < n; k++) if (_long[k]) said.Append(' ').Append(kinds[k].Kind).Append(_flag[k] ? " (flag)" : "").Append(' ').Append(kinds[k].Length.ToString("0.0"));
            if (said.Length > 0) Debug.Log("[shotgrid] long things:" + said);
        }

        /// <summary>The standards whose names say no "banner" or "flag" (weapons.js: the kinds with a `flag` look): the Ming command flag, the Ottoman sancak,
        /// the steppe tug, the Mexica pamitl, the Roman vexillum. Their cloth stood in the lens at sarhu and nanjing (the command flag kept only a pole's clearance).</summary>
        public static readonly string[] Standards = { "lingQi", "sancak", "tug", "pamitl", "vexillum" };

        private void Long(float[] segment, byte kind, int i)
        {
            if (kind >= _long.Length || !_long[kind]) return;
            int s = i * 6, at = (i * 2 + Shafts[i]) * 6;
            float dx = segment[s + 3] - segment[s], dy = segment[s + 4] - segment[s + 1], dz = segment[s + 5] - segment[s + 2];
            float length = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 0.5f) return;
            for (int k = 0; k < 6; k++) Shaft[at + k] = segment[s + k];
            Cloth[i * 2 + Shafts[i]] = _flag[kind];
            Shafts[i]++;
            if (length > LongestShaft) LongestShaft = length;
        }

        /// <summary>Round 20: the nearest point to <paramref name="p"/> of man i's long thing <paramref name="j"/>.</summary>
        public Vector3 NearestOnShaft(int i, int j, Vector3 p)
        {
            int at = (i * 2 + j) * 6;
            Vector3 a = new Vector3(Shaft[at], Shaft[at + 1], Shaft[at + 2]), ab = new Vector3(Shaft[at + 3], Shaft[at + 4], Shaft[at + 5]) - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return a + ab * t;
        }

        /// <summary>Round 20: how near (m) man i's long thing <paramref name="j"/> passes to the segment p..q, and where along p..q (0..1).</summary>
        public float ShaftToSegment(int i, int j, Vector3 p, Vector3 q, out float along)
        {
            int at = (i * 2 + j) * 6;
            Vector3 a = new Vector3(Shaft[at], Shaft[at + 1], Shaft[at + 2]), d2 = new Vector3(Shaft[at + 3], Shaft[at + 4], Shaft[at + 5]) - a;
            Vector3 d1 = q - p, r = p - a;
            float aa = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), s, t;
            if (aa < 1e-8f) { along = 0f; return Vector3.Distance(p, NearestOnShaft(i, j, p)); }
            float c = Vector3.Dot(d1, r);
            if (e < 1e-8f) { s = Mathf.Clamp01(-c / aa); t = 0f; }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = aa * e - b * b;
                s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / aa); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / aa); }
            }
            along = s;
            return ((p + d1 * s) - (a + d2 * t)).magnitude;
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

        /// <summary>The nearest red man and foe of his, neither out, within <paramref name="reach"/> of each other (level m; -1 and float.MaxValue where none):
        /// two men on their feet where any are, a man down only where no two on their feet are near (cerignola's end framed two crawling men, the fight off the frame).</summary>
        public float NearestFoes(FrameBuffer frame, float reach, out int a, out int b)
        {
            float found = NearestFoes(reach, false, out a, out b);
            return a >= 0 ? found : NearestFoes(reach, true, out a, out b);
        }

        private float NearestFoes(float reach, bool down, out int a, out int b)
        {
            a = -1; b = -1;
            float best = reach * reach;
            int span = Mathf.CeilToInt(reach / _cell);
            for (int i = 0; i < _men; i++)
            {
                if (!Red[i] || Out[i] || Down[i] && !down) continue;
                int ci = Col(_x[i]), ri = Row(_z[i]);
                for (int r = Mathf.Max(0, ri - span); r <= Mathf.Min(_rows - 1, ri + span); r++)
                    for (int c = Mathf.Max(0, ci - span); c <= Mathf.Min(_cols - 1, ci + span); c++)
                        for (int j = _head[r * _cols + c]; j >= 0; j = _next[j])
                        {
                            if (Red[j] || Out[j] || Down[j] && !down) continue;
                            float dx = _x[j] - _x[i], dz = _z[j] - _z[i], d = dx * dx + dz * dz;
                            if (d < best) { best = d; a = i; b = j; }
                        }
            }
            return a >= 0 ? Mathf.Sqrt(best) : float.MaxValue;
        }

        /// <summary>
        /// Where the fighting is thickest: the man on his feet with the most foes on their feet within <paramref name="reach"/> (and, among equals, the most men),
        /// the mean of the men on their feet within twice that of him, and the farthest of them from it (level m). The wide shot frames this, not the mean of every man
        /// still in: the fled and the stragglers pulled that mean onto empty ground between the groups (catalaunian's end looked at an empty plain from 80 m).
        /// False where no man is on his feet.
        /// </summary>
        public bool Thickest(FrameBuffer frame, float reach, out Vector3 centre, out float spread, out Vector3 red, out Vector3 blue)
        {
            centre = red = blue = Vector3.zero; spread = 0f;
            int best = -1, bestScore = -1;
            float r2 = reach * reach;
            for (int i = 0; i < _men; i++)
            {
                if (Out[i] || Down[i]) continue;
                Around(_x[i], _z[i], reach);
                int score = 0;
                for (int k = 0; k < FoundCount; k++)
                {
                    int j = Found[k];
                    if (j == i || Out[j] || Down[j]) continue;
                    float dx = _x[j] - _x[i], dz = _z[j] - _z[i];
                    if (dx * dx + dz * dz > r2) continue;
                    score += Red[j] != Red[i] ? 64 : 1;
                }
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) return false;
            float bx = _x[best], bz = _z[best], gather = 2f * reach;
            Around(bx, bz, gather);
            int n = 0, nr = 0, nb = 0;
            float cx = 0, cz = 0, cy = 0;
            for (int k = 0; k < FoundCount; k++)
            {
                int j = Found[k];
                if (Out[j] || Down[j]) continue;
                float dx = _x[j] - bx, dz = _z[j] - bz;
                if (dx * dx + dz * dz > gather * gather) continue;
                Vector3 p = frame.Particle(j, P.Pelvis);
                cx += p.x; cy += p.y; cz += p.z; n++;
                if (Red[j]) { red += p; nr++; } else { blue += p; nb++; }
            }
            centre = new Vector3(cx / n, cy / n, cz / n);
            red = nr > 0 ? red / nr : centre;
            blue = nb > 0 ? blue / nb : centre;
            for (int k = 0; k < FoundCount; k++)
            {
                int j = Found[k];
                if (Out[j] || Down[j]) continue;
                float dx = _x[j] - centre.x, dz = _z[j] - centre.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d <= gather + reach && d > spread) spread = d;
            }
            return true;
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
