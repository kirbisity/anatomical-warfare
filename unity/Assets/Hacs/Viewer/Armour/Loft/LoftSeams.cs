using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// The joints between a lofted man's pieces closed. A sleeve is a tube whose upper end is open, beside the trunk's piece and not sewn to it; the neck's skin is cut off at the neckline. In the
    /// pose they are built in the edges lie against their neighbours; a raised, crossed or drawn arm, or a bent neck, turns them away, and one looked into the empty sleeve and down the collar.
    /// Here, once a build, each such tube is given an end: a sleeve a cap over the shoulder's joint, the neck a root let down into the chest, both riding from the tube's own bones over to the
    /// trunk's, so that nothing opens whatever the joint does; and the neck's skin at and under the neckline goes with what lies on it there, so it no longer comes through.
    /// </summary>
    public static class LoftSeams
    {
        /// <summary>The switch, on; <c>-hacsNoSeams</c> turns it off.</summary>
        public static bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoSeams") < 0;

        private const double Weld = 0.0005;
        /// <summary>How far (m) over the neckline the neck's skin has come free of what lies on it.</summary>
        private const double Free = 0.045;
        /// <summary>A neck's edge whose farthest point is this many times as far from its line as its nearest is no ring.</summary>
        private const double Ragged = 3;
        // each ring of an end: its share of the rim's radius, how far out along the tube (of the radius), how far over to the trunk's bones
        private static readonly (double Radius, double Out, double Over)[] Cap = { (0.90, 0.24, 0.30), (0.62, 0.42, 0.65), (0.30, 0.50, 0.9), (0, 0.52, 1) };
        private static readonly (double Radius, double Out, double Over)[] Flat = { (0.8, 0, 0.35), (0.4, 0, 0.75), (0, 0, 1) };
        private static readonly (double Radius, double Out, double Over)[] Root = { (0.95, 0.5, 1), (0.8, 1.1, 1), (0, 1.3, 1) };

        private static readonly (double Radius, double Out, double Over)[] Collar = { (0.98, -0.4, 0), (1, 0, 0.05), (0.90, 0.24, 0.30), (0.62, 0.42, 0.65), (0.30, 0.50, 0.9), (0, 0.52, 1) };

        /// <summary>The finished body with its seams closed; <paramref name="frames"/>: the bones it was built on.</summary>
        public static FitFinal Close(FitFinal f, BoneFrame[] frames)
        {
            if (!On || f.Vertices == 0) return f;
            var grown = new Grown(f);
            FollowNeckline(f, frames);
            foreach (List<int> rim in Rims(f, out int[] inner))
            {
                D3 centre = Mean(f, rim), within = Mean(f, inner, rim);
                double radius = 0;
                foreach (int v in rim) radius += D3.Length(D3.Sub(At(f, v), centre));
                radius /= rim.Count;
                if (radius < 0.02 || radius > 0.16) continue;
                if (IsNeck(f, rim, frames, centre, within)) { grown.End(rim, inner, centre, radius, D3.Scale(Way(frames[Rig.Neck]), -1), Root, Rig.Chest, Rig.Chest); continue; }
                int side = SleeveOf(f, rim, frames, centre, within);
                if (side < 0) continue;
                int arm = side == 0 ? Rig.LUpperArm : Rig.RUpperArm;
                D3 way = D3.Scale(Way(frames[arm]), -1);
                if (Slit(f, rim, way, out double from, out double to) && to - from > 0.35 * radius)
                {
                    grown.Plug(rim, inner, way, to, side == 0 ? Rig.LClavicle : Rig.RClavicle, Rig.Chest);
                    continue;
                }
                grown.End(rim, inner, centre, radius, way, f.Regions[rim[0]] == "skin" || Under(f, rim, centre) ? Flat : Cap, side == 0 ? Rig.LClavicle : Rig.RClavicle, Rig.Chest);
            }
            return grown.Done();
        }

        /// <summary>The ends still open at his shoulders and his neck (a test's: none, once closed).</summary>
        public static int Open(FitFinal f, BoneFrame[] frames)
        {
            int open = 0;
            foreach (List<int> rim in Rims(f, out int[] inner))
            {
                D3 centre = Mean(f, rim), within = Mean(f, inner, rim);
                double radius = 0;
                foreach (int v in rim) radius += D3.Length(D3.Sub(At(f, v), centre)) / rim.Count;
                if (radius >= 0.02 && radius <= 0.16 && (IsNeck(f, rim, frames, centre, within) || SleeveOf(f, rim, frames, centre, within) is int side && side >= 0 && !(Slit(f, rim, Way(frames[side == 0 ? Rig.LUpperArm : Rig.RUpperArm]), out double from, out double to) && to - from > 0.35 * radius))) open++;
            }
            return open;
        }

        private static D3 At(FitFinal f, int v) => new D3(f.Positions[v * 3], f.Positions[v * 3 + 1], f.Positions[v * 3 + 2]);
        private static D3 Way(in BoneFrame bone) => D3.Normalize(D3.Sub(bone.End, bone.Origin));

        /// <summary>How far along a way a rim's points lie, from the lowest to the highest: a tube slit down its length has a rim that runs down the slit and up again.</summary>
        private static bool Slit(FitFinal f, List<int> rim, D3 way, out double from, out double to)
        {
            from = double.PositiveInfinity;
            to = double.NegativeInfinity;
            foreach (int v in rim)
            {
                double at = D3.Dot(At(f, v), way);
                from = Math.Min(from, at);
                to = Math.Max(to, at);
            }
            return from < to;
        }

        private static D3 Mean(FitFinal f, List<int> of)
        {
            D3 sum = D3.Zero;
            foreach (int v in of) sum = D3.Add(sum, At(f, v));
            return D3.Scale(sum, 1.0 / of.Count);
        }

        private static D3 Mean(FitFinal f, int[] inner, List<int> rim)
        {
            D3 sum = D3.Zero;
            foreach (int v in rim) sum = D3.Add(sum, At(f, inner[v]));
            return D3.Scale(sum, 1.0 / rim.Count);
        }

        /// <summary>How far (m) a point is from a bone's line.</summary>
        private static double Off(FitFinal f, int v, in BoneFrame bone)
        {
            D3 off = D3.Sub(At(f, v), bone.Origin), way = Way(bone);
            return D3.Length(D3.Sub(off, D3.Scale(way, D3.Dot(off, way))));
        }

        private static double Share(FitFinal f, int v, int bone)
        {
            double share = 0;
            for (int s = v * 4; s < v * 4 + 4; s++) if (f.SkinIndex[s] == bone) share += f.SkinWeight[s];
            return share;
        }

        /// <summary>The open edges of the surface run end to end (its points welded by place), each closed run its points in the order the surface goes round; <paramref name="inner"/>: for a rim's point, one of the surface behind it.</summary>
        private static List<List<int>> Rims(FitFinal f, out int[] inner)
        {
            int n = f.Vertices;
            var of = new int[n];
            var first = new Dictionary<(int, int, int), int>(n);
            for (int v = 0; v < n; v++)
            {
                var key = ((int)Math.Round(f.Positions[v * 3] / Weld), (int)Math.Round(f.Positions[v * 3 + 1] / Weld), (int)Math.Round(f.Positions[v * 3 + 2] / Weld));
                if (!first.TryGetValue(key, out int at)) first[key] = at = v;
                of[v] = at;
            }
            var third = new Dictionary<long, int>(f.Indices.Length);
            long Edge(int a, int b) => ((long)a << 32) | (uint)b;
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = of[f.Indices[t]], b = of[f.Indices[t + 1]], c = of[f.Indices[t + 2]];
                if (a == b || b == c || c == a) continue;
                third[Edge(a, b)] = c; third[Edge(b, c)] = a; third[Edge(c, a)] = b;
            }
            var next = new Dictionary<int, List<int>>();
            inner = new int[n];
            foreach (KeyValuePair<long, int> e in third)
            {
                int a = (int)(e.Key >> 32), b = (int)(e.Key & 0xffffffff);
                if (third.ContainsKey(Edge(b, a))) continue;
                if (!next.TryGetValue(a, out List<int> to)) next[a] = to = new List<int>(1);
                to.Add(b);
                inner[a] = e.Value;
            }
            var rims = new List<List<int>>();
            var starts = new List<int>(next.Keys);
            starts.Sort();
            foreach (int start in starts)
            {
                while (next[start].Count > 0)
                {
                    var run = new List<int>();
                    var place = new Dictionary<int, int>();
                    int at = start;
                    while (true)
                    {
                        // (come back on itself: the run between is a rim of its own)
                        if (place.TryGetValue(at, out int from))
                        {
                            List<int> rim = run.GetRange(from, run.Count - from);
                            if (rim.Count >= 5) rims.Add(rim);
                            foreach (int v in rim) place.Remove(v);
                            run.RemoveRange(from, run.Count - from);
                        }
                        if (!next.TryGetValue(at, out List<int> to) || to.Count == 0) break;
                        place[at] = run.Count;
                        run.Add(at);
                        int went = to[to.Count - 1];
                        to.RemoveAt(to.Count - 1);
                        at = went;
                    }
                }
            }
            return rims;
        }

        /// <summary>The skin's lower edge at the neckline.</summary>
        private static bool IsNeck(FitFinal f, List<int> rim, BoneFrame[] frames, D3 centre, D3 within)
        {
            int skin = 0;
            foreach (int v in rim) if (f.Regions[v] == "skin") skin++;
            if (skin * 2 < rim.Count) return false;
            // (one cut off with some of the chest's or the shoulders' skin on it, an open shirt's, has no ring for an edge, and lies on what is under it)
            double least = double.PositiveInfinity, most = 0;
            foreach (int v in rim)
            {
                double from = Off(f, v, frames[Rig.Neck]);
                least = Math.Min(least, from);
                most = Math.Max(most, from);
            }
            if (most > Ragged * least) return false;
            D3 way = Way(frames[Rig.Neck]), off = D3.Sub(centre, frames[Rig.Neck].Origin);
            double along = D3.Dot(off, way);
            return along > -0.12 && along < 0.06 && D3.Length(D3.Sub(off, D3.Scale(way, along))) < 0.08 && D3.Dot(D3.Sub(within, centre), way) > 0;
        }

        /// <summary>Whose sleeve's upper end a rim is (0 the left arm's, 1 the right's, -1 none): round the arm by its shoulder, the tube going down the arm from it, and carried by the arm in some part.</summary>
        private static int SleeveOf(FitFinal f, List<int> rim, BoneFrame[] frames, D3 centre, D3 within)
        {
            for (int side = 0; side < 2; side++)
            {
                int arm = side == 0 ? Rig.LUpperArm : Rig.RUpperArm;
                D3 way = Way(frames[arm]), off = D3.Sub(centre, frames[arm].Origin);
                double along = D3.Dot(off, way), length = D3.Length(D3.Sub(frames[arm].End, frames[arm].Origin));
                if (along < -0.45 * length || along > 0.4 * length || D3.Length(D3.Sub(off, D3.Scale(way, along))) > 0.09) continue;
                if (D3.Dot(D3.Sub(within, centre), way) < 0.15 * D3.Length(D3.Sub(within, centre))) continue;
                double carried = 0;
                foreach (int v in rim) carried += Share(f, v, arm);
                if (carried / rim.Count < 0.12) continue;
                return side;
            }
            return -1;
        }

        /// <summary>Whether a rim lies under another piece for the most part (a sleeve set into a coat): its end is kept flat then, not to come out through it.</summary>
        private static bool Under(FitFinal f, List<int> rim, D3 centre)
        {
            int under = 0, asked = 0;
            foreach (int v in rim)
            {
                D3 at = At(f, v), way = D3.Normalize(D3.Sub(at, centre)), from = D3.Add(at, D3.Scale(way, 0.002));
                asked++;
                for (int t = 0; t < f.Indices.Length; t += 3)
                {
                    int a = f.Indices[t], b = f.Indices[t + 1], c = f.Indices[t + 2];
                    if (D3.Length(D3.Sub(At(f, a), at)) > 0.15) continue;
                    if (Hits(from, way, At(f, a), At(f, b), At(f, c), 0.05)) { under++; break; }
                }
            }
            return under * 2 > asked;
        }

        internal static bool Hits(D3 from, D3 way, D3 a, D3 b, D3 c, double most)
        {
            D3 e = D3.Sub(b, a), g = D3.Sub(c, a), p = D3.Cross(way, g);
            double det = D3.Dot(e, p);
            if (Math.Abs(det) < 1e-12) return false;
            D3 s = D3.Sub(from, a);
            double u = D3.Dot(s, p) / det;
            if (u < 0 || u > 1) return false;
            D3 q = D3.Cross(s, e);
            double v = D3.Dot(way, q) / det, far = D3.Dot(g, q) / det;
            return v >= 0 && u + v <= 1 && far > 0 && far < most;
        }

        /// <summary>The neck's skin at the neckline and under it carried as what lies on it there, and free of it <see cref="Free"/> higher up.</summary>
        private static void FollowNeckline(FitFinal f, BoneFrame[] frames)
        {
            D3 origin = frames[Rig.Neck].Origin, way = Way(frames[Rig.Neck]), fore = frames[Rig.Neck].X, side = D3.Cross(fore, way);
            const int sectors = 16;
            var top = new double[sectors];
            var on = new int[sectors];
            for (int k = 0; k < sectors; k++) { top[k] = double.NegativeInfinity; on[k] = -1; }
            bool Near(int v, out double along, out int sector, double reach)
            {
                D3 off = D3.Sub(At(f, v), origin);
                along = D3.Dot(off, way);
                D3 across = D3.Sub(off, D3.Scale(way, along));
                sector = ((int)Math.Floor((Math.Atan2(D3.Dot(across, side), D3.Dot(across, fore)) / (2 * Math.PI) + 1) * sectors)) % sectors;
                return D3.Length(across) < reach && along > -0.16 && along < 0.14;
            }
            for (int v = 0; v < f.Vertices; v++)
                if (f.Regions[v] != "skin" && Near(v, out double along, out int k, 0.13) && along > top[k]) { top[k] = along; on[k] = v; }
            for (int v = 0; v < f.Vertices; v++)
            {
                if (f.Regions[v] != "skin" || !Near(v, out double along, out int k, 0.16)) continue;
                if (on[k] < 0) k = on[(k + 1) % sectors] >= 0 ? (k + 1) % sectors : (k + sectors - 1) % sectors;
                if (on[k] < 0) continue;
                double own = Math.Max(0, Math.Min(1, (along - top[k]) / Free));
                if (own >= 1) continue;
                own = own * own * (3 - 2 * own);
                Blend(f.SkinIndex, f.SkinWeight, v, f.SkinIndex, f.SkinWeight, on[k], 1 - own, f.SkinIndex, f.SkinWeight, v);
            }
        }

        /// <summary>Point a's four bones and point b's mixed, <paramref name="share"/> of b's, into a point's four.</summary>
        private static void Blend(IList<int> ia, IList<float> wa, int a, IList<int> ib, IList<float> wb, int b, double share, IList<int> into, IList<float> weights, int at)
        {
            var bone = new int[8];
            var weight = new double[8];
            int n = 0;
            void Add(int of, double w)
            {
                if (w <= 0) return;
                int k = Array.IndexOf(bone, of, 0, n);
                if (k < 0) { k = n++; bone[k] = of; weight[k] = 0; }
                weight[k] += w;
            }
            for (int s = 0; s < 4; s++) Add(ia[a * 4 + s], wa[a * 4 + s] * (1 - share));
            for (int s = 0; s < 4; s++) Add(ib[b * 4 + s], wb[b * 4 + s] * share);
            double total = 0;
            for (int s = 0; s < 4; s++)
            {
                int best = s;
                for (int k = s + 1; k < n; k++) if (weight[k] > weight[best]) best = k;
                (bone[s], bone[best]) = (bone[best], bone[s]);
                (weight[s], weight[best]) = (weight[best], weight[s]);
                if (s < n) total += weight[s];
            }
            for (int s = 0; s < 4; s++)
            {
                into[at * 4 + s] = s < n ? bone[s] : bone[0];
                weights[at * 4 + s] = s < n ? (float)(weight[s] / total) : 0f;
            }
        }

        /// <summary>The body with points and triangles added.</summary>
        private sealed class Grown
        {
            private readonly FitFinal _f;
            private readonly List<float> _positions, _normals, _uvs, _weight, _sway, _air, _fallOff, _fallWay;
            private readonly List<int> _index, _bone;
            private readonly List<string> _regions;
            private readonly List<bool> _rigid;
            private int _count;

            public Grown(FitFinal f)
            {
                _f = f;
                _count = f.Vertices;
                _positions = new List<float>(f.Positions); _normals = new List<float>(f.Normals); _uvs = new List<float>(f.Uvs);
                _index = new List<int>(f.Indices); _bone = null;
                _regions = new List<string>(f.Regions); _rigid = new List<bool>(f.Rigid);
                _sway = f.Sway == null ? null : new List<float>(f.Sway); _air = f.Air == null ? null : new List<float>(f.Air);
                _fallOff = f.FallOff == null ? null : new List<float>(f.FallOff); _fallWay = f.FallWay == null ? null : new List<float>(f.FallWay);
                _bone = new List<int>(); _weight = new List<float>();
            }

            /// <summary>A rim's end: rings drawn in from it to a point, <paramref name="way"/> out along the tube, from the rim's own bones over to the two given (as much of each).</summary>
            public void End(List<int> rim, int[] inner, D3 centre, double radius, D3 way, (double Radius, double Out, double Over)[] rings, int first, int second)
            {
                int n = rim.Count;
                var last = rim.ToArray();
                var trunk = new[] { first, second, first, first };
                var half = first == second ? new[] { 1f, 0f, 0f, 0f } : new[] { 0.5f, 0.5f, 0f, 0f };
                foreach ((double share, double outward, double over) in rings)
                {
                    var ring = new int[n];
                    for (int k = 0; k < n; k++)
                    {
                        int v = rim[k];
                        D3 at = At(_f, v), off = D3.Sub(at, centre), flat = D3.Sub(off, D3.Scale(way, D3.Dot(off, way)));
                        D3 p = D3.Add(centre, D3.Add(D3.Scale(flat, share), D3.Scale(way, outward * radius + D3.Dot(off, way) * share)));
                        D3 round = D3.Normalize(flat), normal = D3.Normalize(D3.Add(D3.Scale(round, share), D3.Scale(way, rings == Root ? 0 : 1.05 - share)));
                        ring[k] = Point(p, D3.Length(normal) > 0.5 ? normal : way, v, inner[v], D3.Length(D3.Sub(p, at)), trunk, half, over);
                    }
                    for (int k = 0; k < n; k++)
                    {
                        int a = last[k], b = last[(k + 1) % n], c = ring[k], d = ring[(k + 1) % n];
                        // (the rim's own triangle goes from a to b: the one across the edge goes back)
                        _index.Add(b); _index.Add(a); _index.Add(c);
                        if (share > 0) { _index.Add(b); _index.Add(c); _index.Add(d); }
                    }
                    last = ring;
                }
            }

            /// <summary>The end of a slit tube: a cap of its own set in the tube's mouth, a collar of it down inside, not sewn to the crooked rim.</summary>
            public void Plug(List<int> rim, int[] inner, D3 way, double top, int first, int second)
            {
                const int around = 14;
                var mouth = new List<int>();
                foreach (int v in rim) if (D3.Dot(At(_f, v), way) > top - 0.025) mouth.Add(v);
                if (mouth.Count < 3) return;
                D3 centre = Mean(_f, mouth);
                centre = D3.Add(centre, D3.Scale(way, top - 0.012 - D3.Dot(centre, way)));
                // (the middle of a mouth not whole round: between the two of its points farthest apart)
                double most = 0;
                foreach (int a in mouth) foreach (int b in mouth)
                {
                    D3 d = D3.Sub(At(_f, a), At(_f, b));
                    d = D3.Sub(d, D3.Scale(way, D3.Dot(d, way)));
                    double apart = D3.Length(d);
                    if (apart <= most) continue;
                    most = apart;
                    D3 middle = D3.Scale(D3.Add(At(_f, a), At(_f, b)), 0.5);
                    centre = D3.Add(middle, D3.Scale(way, top - 0.012 - D3.Dot(middle, way)));
                }
                double radius = most / 2 * 0.96;
                D3 across = D3.Normalize(D3.Cross(way, Math.Abs(way.X) < 0.8 ? D3.UnitX : D3.UnitY)), other = D3.Cross(way, across);
                var trunk = new[] { first, second, first, first };
                var half = new[] { 0.5f, 0.5f, 0f, 0f };
                int[] last = null;
                foreach ((double share, double outward, double over) in Collar)
                {
                    var ring = new int[around];
                    for (int k = 0; k < around; k++)
                    {
                        double angle = 2 * Math.PI * k / around;
                        D3 round = D3.Add(D3.Scale(across, Math.Cos(angle)), D3.Scale(other, Math.Sin(angle)));
                        D3 p = D3.Add(centre, D3.Add(D3.Scale(round, radius * share), D3.Scale(way, outward * radius)));
                        int near = mouth[0];
                        foreach (int v in mouth) if (D3.Length(D3.Sub(At(_f, v), p)) < D3.Length(D3.Sub(At(_f, near), p))) near = v;
                        ring[k] = Point(p, D3.Normalize(D3.Add(D3.Scale(round, share), D3.Scale(way, 1.05 - share))), near, inner[near], 0, trunk, half, over);
                    }
                    for (int k = 0; last != null && k < around; k++)
                    {
                        int a = last[k], b = last[(k + 1) % around], c = ring[k], d = ring[(k + 1) % around];
                        _index.Add(a); _index.Add(b); _index.Add(c);
                        if (share > 0) { _index.Add(b); _index.Add(d); _index.Add(c); }
                    }
                    last = ring;
                }
            }

            private int Point(D3 p, D3 normal, int rim, int inner, double far, int[] trunk, float[] half, double over)
            {
                _positions.Add((float)p.X); _positions.Add((float)p.Y); _positions.Add((float)p.Z);
                _normals.Add((float)normal.X); _normals.Add((float)normal.Y); _normals.Add((float)normal.Z);
                // (the cloth's own measure carried on over the rim, the way it came to it)
                double behind = Math.Max(1e-4, D3.Length(D3.Sub(At(_f, rim), At(_f, inner))));
                for (int c = 0; c < 2; c++)
                {
                    float own = _f.Uvs[rim * 2 + c], was = _f.Uvs[inner * 2 + c];
                    double step = (own - was) / behind * far;
                    _uvs.Add(Math.Abs(own - was) > 5 || Math.Abs(step) > 3 ? own : (float)(own + step));
                }
                _regions.Add(_f.Regions[rim]);
                _rigid.Add(false);
                _sway?.Add(0f);
                _air?.Add(0f);
                for (int k = 0; k < 4; k++) { _fallOff?.Add(0f); _fallWay?.Add(0f); _bone.Add(0); _weight.Add(0f); }
                Blend(_f.SkinIndex, _f.SkinWeight, rim, trunk, half, 0, over, _bone, _weight, _count - _f.Vertices);
                return _count++;
            }

            public FitFinal Done()
            {
                if (_count == _f.Vertices) return _f;
                T[] Joined<T>(T[] own, List<T> more) { var all = new T[own.Length + more.Count]; own.CopyTo(all, 0); more.CopyTo(all, own.Length); return all; }
                return new FitFinal
                {
                    Vertices = _count, Positions = _positions.ToArray(), Normals = _normals.ToArray(), Uvs = _uvs.ToArray(), Indices = _index.ToArray(), Regions = _regions.ToArray(), Rigid = _rigid.ToArray(),
                    SkinIndex = Joined(_f.SkinIndex, _bone), SkinWeight = Joined(_f.SkinWeight, _weight), Sway = _sway?.ToArray(), Air = _air?.ToArray(), FallOff = _fallOff?.ToArray(), FallWay = _fallWay?.ToArray(),
                    Covered = _f.Covered, HiddenTriangles = _f.HiddenTriangles, Skirt = _f.Skirt,
                };
            }
        }
    }
}
