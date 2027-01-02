using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// A coast's sea as its waves find it, reckoned once (pure; PlaceSea makes a texture of it, Water.shader and Shore.shader read that): over a square of
    /// ground, the floor's depth under the still water, the time a wave from the open sea takes to reach each point, and the way it travels there. A wave
    /// goes at the speed its depth allows (the square root of g times the depth, held between <see cref="Slow"/> and <see cref="Fast"/>), so the times
    /// bend round a headland and crowd together on a shelf by themselves: a crest is a line of one time. Where a crest is now, how long ago the last one
    /// passed a point (the age of the foam it left there) and when the next strikes a rock all come from the one number, with no simulation at run time.
    /// On land the time is nearly that of the water before it (it runs on from the shore fast, and never back into the sea: no wave crosses a
    /// headland): the swash on a beach begins when the crest is at the water's edge before it.
    /// The numbers are by eye against the owner's films of a grey sea on rock (private, not in the repo) and the reference set, unchecked.
    /// </summary>
    public sealed class SeaMap
    {
        /// <summary>The slowest and the fastest a wave goes here (m/s): the open sea's swell is far faster, but its crests would stand a hundred metres apart.</summary>
        public const double Slow = 1.6, Fast = 9.0, OnLand = 12.0;
        /// <summary>The period the crests' spacing is reckoned for (s): they stand this many seconds of travel apart, whatever the wind's own period is now.</summary>
        public const float Spacing = 8f;
        /// <summary>The biggest wave's height in a calm and what a storm adds (m).</summary>
        public const float HeightCalm = 0.1f, HeightStorm = 1.9f;

        /// <summary>The biggest wave's height (m) under a wind of 0 (calm) to 1 (storm).</summary>
        public static float Height(float wind) { float w = Math.Min(1f, Math.Max(0f, wind)); return HeightCalm + HeightStorm * w * w; }

        /// <summary>Each wave's share of the biggest wave's height (HacsFoam.hlsl SeaShare: the same numbers): unequal, every fourth or fifth a big one.</summary>
        public static float Share(double wave)
        {
            double big = 0.5 + 0.5 * Math.Sin(wave * 1.37 + 0.4);
            big *= big; big *= big;
            return (float)(0.5 + 0.22 * Math.Sin(wave * 2.4 + 1.3) + 0.45 * big);
        }

        public readonly int N;
        public readonly float CentreX, CentreZ, Size;
        /// <summary>Row by row from the least z, each row from the least x: seconds of travel, metres of depth (under 0: land), and the travel time's rise
        /// across the ground (s/m: its way is the wave's, its length one over the wave's speed).</summary>
        public readonly float[] Time, Depth, RiseX, RiseZ;
        /// <summary>The way the swell comes in (unit x, z): toward the land from the open sea, leaning with the wind asked for.</summary>
        public readonly double InX, InZ;

        /// <summary>
        /// The map of <paramref name="n"/> by n points over <paramref name="size"/> m about a centre: <paramref name="depth"/> is the floor's depth under the
        /// still water at (x, z); the swell comes in from the open sea toward the land (from the sea's middle to the land's), leaning half with the wind's
        /// way (<paramref name="wayX"/>, <paramref name="wayZ"/>) as long as that does not turn it back out to sea.
        /// </summary>
        public SeaMap(Func<double, double, double> depth, float centreX, float centreZ, float size, int n, double wayX, double wayZ)
        {
            N = n; CentreX = centreX; CentreZ = centreZ; Size = size;
            Time = new float[n * n]; Depth = new float[n * n]; RiseX = new float[n * n]; RiseZ = new float[n * n];
            double cell = size / (double)n, length = Math.Sqrt(wayX * wayX + wayZ * wayZ);
            if (length < 1e-9) { wayX = 0; wayZ = 1; length = 1; }
            wayX /= length; wayZ /= length;
            var speed = new double[n * n];
            var time = new double[n * n];
            double seaX = 0, seaZ = 0, landX = 0, landZ = 0;
            int seas = 0, lands = 0;
            for (int j = 0, k = 0; j < n; j++)
                for (int i = 0; i < n; i++, k++)
                {
                    double x = (i + 0.5) * cell - size / 2.0, z = (j + 0.5) * cell - size / 2.0, d = depth(centreX + x, centreZ + z);
                    Depth[k] = (float)d;
                    speed[k] = d > 0.02 ? Math.Min(Fast, Math.Max(Slow, Math.Sqrt(9.8 * d))) : OnLand;
                    time[k] = double.PositiveInfinity;
                    if (d > 0.02) { seaX += x; seaZ += z; seas++; } else { landX += x; landZ += z; lands++; }
                }
            // (toward the land: a swell turns to the shore whatever the wind; the wind leans it)
            if (seas > 0 && lands > 0)
            {
                double inX = landX / lands - seaX / seas, inZ = landZ / lands - seaZ / seas, far = Math.Sqrt(inX * inX + inZ * inZ);
                if (far > size * 0.02)
                {
                    inX /= far; inZ /= far;
                    double leanX = inX + 0.5 * wayX, leanZ = inZ + 0.5 * wayZ, lean = Math.Sqrt(leanX * leanX + leanZ * leanZ);
                    wayX = leanX / lean; wayZ = leanZ / lean;
                }
            }
            InX = wayX; InZ = wayZ;
            // the open sea's edge: a plane wave comes in along the way; then the least time to every point (Dijkstra, steps to the sixteen nearest)
            var heap = new Heap(n * n);
            for (int j = 0, k = 0; j < n; j++)
                for (int i = 0; i < n; i++, k++)
                {
                    if (i != 0 && j != 0 && i != n - 1 && j != n - 1 || Depth[k] <= 0.02f) continue;
                    double x = (i + 0.5) * cell - size / 2.0, z = (j + 0.5) * cell - size / 2.0;
                    time[k] = (x * wayX + z * wayZ + size) / Fast;
                    heap.Push(time[k], k);
                }
            // (a place with no sea at its edges: from its middle outward, so that it has a map at all)
            if (heap.Count == 0) { int k = n / 2 * n + n / 2; time[k] = 0; heap.Push(0, k); }
            while (heap.Count > 0)
            {
                heap.Pop(out double t0, out int at);
                if (t0 > time[at]) continue;
                int i0 = at % n, j0 = at / n;
                for (int s = 0; s < Steps.Length; s += 2)
                {
                    int i1 = i0 + Steps[s], j1 = j0 + Steps[s + 1];
                    if (i1 < 0 || j1 < 0 || i1 >= n || j1 >= n) continue;
                    int to = j1 * n + i1;
                    // (off the land no wave comes)
                    if (Depth[at] <= 0.02f && Depth[to] > 0.02f) continue;
                    double t1 = t0 + Math.Sqrt(Steps[s] * Steps[s] + Steps[s + 1] * Steps[s + 1]) * cell * 2.0 / (speed[at] + speed[to]);
                    if (t1 < time[to]) { time[to] = t1; heap.Push(t1, to); }
                }
            }
            // smoothed a little (a crest is drawn from it between its points), then the way it grows
            var smooth = new double[n * n];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        double sum = 0, weight = 0;
                        for (int dj = -1; dj <= 1; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                int a = i + di, b = j + dj;
                                if (a < 0 || b < 0 || a >= n || b >= n || double.IsInfinity(time[b * n + a])) continue;
                                double w = (di == 0 ? 2 : 1) * (dj == 0 ? 2 : 1);
                                sum += time[b * n + a] * w; weight += w;
                            }
                        smooth[j * n + i] = weight > 0 ? sum / weight : 0;
                    }
                Array.Copy(smooth, time, time.Length);
            }
            for (int j = 0, k = 0; j < n; j++)
                for (int i = 0; i < n; i++, k++)
                {
                    int i0 = Math.Max(0, i - 1), i1 = Math.Min(n - 1, i + 1), j0 = Math.Max(0, j - 1), j1 = Math.Min(n - 1, j + 1);
                    Time[k] = (float)time[k];
                    RiseX[k] = (float)((time[j * n + i1] - time[j * n + i0]) / ((i1 - i0) * cell));
                    RiseZ[k] = (float)((time[j1 * n + i] - time[j0 * n + i]) / ((j1 - j0) * cell));
                }
        }

        // (to the sixteen nearest: the eight about a point and the eight knight's moves, so a crest is not eight-sided)
        private static readonly int[] Steps = { 1, 0, -1, 0, 0, 1, 0, -1, 1, 1, 1, -1, -1, 1, -1, -1, 2, 1, 2, -1, -2, 1, -2, -1, 1, 2, 1, -2, -1, 2, -1, -2 };

        /// <summary>The seconds of travel to (x, z), between the map's points; the nearest edge's beyond it.</summary>
        public float TimeAt(float x, float z)
        {
            float u = Math.Min(N - 1.001f, Math.Max(0f, (x - CentreX + Size / 2f) / Size * N - 0.5f)), v = Math.Min(N - 1.001f, Math.Max(0f, (z - CentreZ + Size / 2f) / Size * N - 0.5f));
            int i = (int)u, j = (int)v;
            float fu = u - i, fv = v - j;
            float a = Time[j * N + i], b = Time[j * N + i + 1], c = Time[(j + 1) * N + i], d = Time[(j + 1) * N + i + 1];
            return a + (b - a) * fu + (c - a) * fv + (a - b - c + d) * fu * fv;
        }

        /// <summary>
        /// The depth under a sea at <paramref name="level"/> over a coast's <paramref name="ground"/>, and over a story's own <paramref name="floor"/> where it has one (null: none;
        /// NaN: none there): whichever of the two is higher. With a floor, land stands no more than a man over the water: between a cliff's point and the sea's the map's
        /// depth runs in a straight line, and off a high one it was land for metres out.
        /// </summary>
        public static Func<double, double, double> Depths(Func<double, double, double> ground, Func<double, double, double> floor, double level)
        {
            if (floor == null) return (x, z) => level - ground(x, z);
            return (x, z) =>
            {
                double g = ground(x, z), own = floor(x, z);
                return Math.Max(-1.8, level - (double.IsNaN(own) ? g : Math.Max(own, g)));
            };
        }

        /// <summary>The floor's depth (m; under 0: land) at the map's point nearest (x, z); the nearest edge's beyond it.</summary>
        public float DepthAt(float x, float z) => Depth[Near(x, z)];

        /// <summary>The way a wave goes at (x, z) (unit x, z): that of the map's nearest point; nought where the map has none.</summary>
        public (float X, float Z) WayAt(float x, float z)
        {
            int k = Near(x, z);
            float length = (float)Math.Sqrt(RiseX[k] * RiseX[k] + RiseZ[k] * RiseZ[k]);
            return length < 1e-5f ? (0f, 0f) : (RiseX[k] / length, RiseZ[k] / length);
        }

        private int Near(float x, float z) => Cell(z - CentreZ) * N + Cell(x - CentreX);
        private int Cell(float off) => Math.Min(N - 1, Math.Max(0, (int)((off + Size / 2f) / Size * N)));

        /// <summary>Whether a wave <paramref name="tall"/> m high breaks in water <paramref name="depth"/> m deep, 0..1 (HacsFoam.hlsl SeaBroken: the same numbers).</summary>
        public static float Broken(double tall, double depth)
        {
            double deep = Math.Max(depth, 0.02), shoal = Math.Min(1.5, Math.Max(1, Math.Pow(2.5 * Math.Max(tall, 0.05) / deep, 0.25)));
            double t = Math.Min(1, Math.Max(0, (tall * shoal - 0.8 * deep + 0.08) / 0.16));
            return (float)(t * t * (3 - 2 * t));
        }

        /// <summary>How far through its wave a point is at the shore's <paramref name="clock"/> (periods gone by): the whole part names the wave, the rest is how long ago its crest passed, as a share of a period.</summary>
        public float Phase(float clock, float x, float z) => clock - TimeAt(x, z) / Spacing;

        /// <summary>Whether a crest came to (x, z) between two clocks, and that wave's share of the biggest wave's height.</summary>
        public bool Arrives(float before, float now, float x, float z, out float share)
        {
            float a = Phase(before, x, z), b = Phase(now, x, z);
            double wave = Math.Floor(b);
            share = Share(wave);
            return b > a && wave > Math.Floor(a);
        }

        private sealed class Heap
        {
            private double[] _key; private int[] _value;
            public int Count;
            public Heap(int room) { _key = new double[room]; _value = new int[room]; }
            public void Push(double key, int value)
            {
                if (Count == _key.Length) { Array.Resize(ref _key, Count * 2); Array.Resize(ref _value, Count * 2); }
                int at = Count++;
                while (at > 0)
                {
                    int up = (at - 1) / 2;
                    if (_key[up] <= key) break;
                    _key[at] = _key[up]; _value[at] = _value[up]; at = up;
                }
                _key[at] = key; _value[at] = value;
            }
            public void Pop(out double key, out int value)
            {
                key = _key[0]; value = _value[0];
                double last = _key[--Count]; int held = _value[Count];
                int at = 0;
                while (true)
                {
                    int child = at * 2 + 1;
                    if (child >= Count) break;
                    if (child + 1 < Count && _key[child + 1] < _key[child]) child++;
                    if (_key[child] >= last) break;
                    _key[at] = _key[child]; _value[at] = _value[child]; at = child;
                }
                _key[at] = last; _value[at] = held;
            }
        }
    }
}
