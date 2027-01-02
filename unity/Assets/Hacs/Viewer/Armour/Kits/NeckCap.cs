using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// How close what a man wears lies round his neck, by the height along it and the way round it: a collar, a gorget, an aventail, a hood, a robe, whatever of his kit is there, measured
    /// once from the kit's own cloth as it is worn by him. His neck is not the one they were cut on, and a collar goes with the chest and the neck in other shares than the skin under it: where
    /// the neck was the wider, or turned in it, skin came through in a ragged hole. So what lies well under the cloth is not drawn (<see cref="Hides"/>), what shows at its rim lies within it
    /// (<see cref="TuckIn"/>), and the skirt of the head, which has no triangles to spare, is drawn in farther the deeper it is (<see cref="Shift"/>). Where nothing is worn, as in the open
    /// front of a quilted coat, the neck stays as it is. No UnityEngine here. (<see cref="HeadCap"/>: the same for the head under a cap.)
    /// </summary>
    public sealed class NeckCap
    {
        private const int Around = 72;
        private const double Row = 0.005, Low = -0.125, High = 0.190, Widest = 0.190;
        private const int Rows = (int)((High - Low) / Row) + 1;
        /// <summary>How far within the cloth skin is kept at a rim, a finger under it, and deep under it (m); how far outside it skin may stand and still be the neck's under it; and how deep under a rim it is no longer seen.</summary>
        public const double Under = 0.004, Covered = 0.011, Deep = 0.016, Over = 0.055, Rim = 0.015;

        private readonly float[] _near = new float[Around * Rows];
        // (where what never comes off him lies: under a hood that goes with his helmet his skin is drawn in, not left out)
        private readonly bool[] _stays = new bool[Around * Rows];
        private readonly D3 _at, _x, _y, _z;

        private NeckCap(in BoneFrame neck)
        {
            _at = neck.Origin; _x = neck.X; _y = neck.Y; _z = neck.Z;
            for (int k = 0; k < _near.Length; k++) _near[k] = float.PositiveInfinity;
        }

        /// <summary>
        /// The neck of <paramref name="kit"/> less the parts <paramref name="off"/> he goes without, worn by a man: <paramref name="bind"/> the kit's body's bind frames, <paramref name="own"/> his,
        /// with his girths and his head's size over the kit's (<see cref="KitWearer.Fit"/>). Null where it has nothing there.
        /// </summary>
        public static NeckCap Of(KitFile kit, string[] off, BoneFrame[] bind, BoneFrame[] own, double[] girth, double head, double most)
        {
            var cap = new NeckCap(own[Rig.Neck]);
            KitWearer wearer = KitWearer.Fit(bind, own, girth, head, most);
            var maps = new Affine[Rig.BoneCount + kit.Bones.Length];
            var frame = new double[16];
            for (int b = 0; b < Rig.BoneCount; b++) { Rig.FrameMatrix(own[b], frame); maps[b] = Affine.Multiply(Affine.Of(frame, 0), wearer.Inverses[b]); }
            // (at rest a kit's own bone stands as the one that carries it)
            for (int b = 0; b < kit.Bones.Length; b++) maps[Rig.BoneCount + b] = maps[kit.Bones[b].Hinge ? kit.Bones[b].Parent : kit.Bones[b].A];
            var worn = new bool[kit.Parts.Length];
            for (int p = 0; p < worn.Length; p++) worn[p] = off == null || !Array.Exists(off, o => kit.Parts[p] == o || kit.Parts[p].StartsWith(o + ".", StringComparison.Ordinal));
            D3 neck = bind[Rig.Neck].Origin;
            if (_on == null || _on.Length < kit.Vertices) { _on = new D3[kit.Vertices]; _seen = new int[kit.Vertices]; _call = 0; }
            D3[] on = _on;
            int[] seen = _seen;
            int call = ++_call;
            D3 On(int v)
            {
                if (seen[v] == call) return on[v];
                seen[v] = call;
                var p = new D3(kit.Position[v * 3], kit.Position[v * 3 + 1], kit.Position[v * 3 + 2]);
                var at = new D3(0, 0, 0);
                for (int s = v * 4; s < v * 4 + 4; s++) if (kit.Weights[s] > 0) at = D3.Add(at, D3.Scale(maps[kit.BoneIndex[s]].Point(p), kit.Weights[s]));
                return on[v] = at;
            }
            bool any = false;
            for (int p = 0; p < worn.Length; p++)
            {
                if (!worn[p]) continue;
                string part = kit.Parts[p];
                bool stays = !part.StartsWith("helmet.", StringComparison.Ordinal) && !part.StartsWith("hat.", StringComparison.Ordinal);
                foreach (Spot spot in SpotsOf(kit, p, bind[Rig.Neck]))
                {
                    D3 a = On(kit.Index[spot.Triangle]), b = On(kit.Index[spot.Triangle + 1]), c = On(kit.Index[spot.Triangle + 2]);
                    double u = spot.U, v = spot.V, w = 1 - u - v;
                    any |= cap.Lay(new D3(a.X * w + b.X * u + c.X * v, a.Y * w + b.Y * u + c.Y * v, a.Z * w + b.Z * u + c.Z * v), stays);
                }
            }
            return any ? cap : null;
        }

        /// <summary>The same of a finished body's own clothes: every triangle of it that is not skin.</summary>
        public static NeckCap Of(float[] positions, int[] indices, string[] regions, in BoneFrame neck)
        {
            var cap = new NeckCap(neck);
            bool any = false;
            D3 At(int v) => new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]);
            for (int t = 0; t < indices.Length; t += 3)
            {
                if (regions[indices[t]] == "skin" || regions[indices[t + 1]] == "skin" || regions[indices[t + 2]] == "skin") continue;
                D3 a = At(indices[t]);
                if (D3.Length(D3.Sub(a, neck.Origin)) > 0.35) continue;
                any |= cap.Lay(a, At(indices[t + 1]), At(indices[t + 2]), true);
            }
            return any ? cap : null;
        }

        // (a worker's own, for the vertices of the file it measures)
        [ThreadStatic] private static D3[] _on;
        [ThreadStatic] private static int[] _seen;
        [ThreadStatic] private static int _call;

        /// <summary>A place on a kit's cloth: a triangle (its first place in the index) and how far toward its second and third corner.</summary>
        private struct Spot { public int Triangle; public float U, V; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<KitFile, Spot[][]> Known = new System.Runtime.CompilerServices.ConditionalWeakTable<KitFile, Spot[][]>();

        /// <summary>
        /// The places of a part of a kit that make its collar: of all that lie in one cell about the neck (cells half as wide and high as a cap's), the nearest to the neck. Found once a file and part, on the
        /// body the kit was made on; each man's cap is laid from them. Laid from every triangle of the file for every man, a battle of five hundred stood seconds longer at its card.
        /// </summary>
        private static Spot[] SpotsOf(KitFile kit, int part, in BoneFrame neck)
        {
            Spot[][] parts = Known.GetValue(kit, k => new Spot[k.Parts.Length][]);
            lock (parts)
            {
                if (parts[part] != null) return parts[part];
                const int Fine = 2;
                var near = new Dictionary<int, (double R, Spot At)>();
                foreach (int t in kit.TrianglesOf[part])
                {
                    bool there = true;
                    for (int c = 0; c < 3; c++)
                    {
                        int v = kit.Index[t + c];
                        double x = kit.Position[v * 3] - neck.Origin.X, y = kit.Position[v * 3 + 1] - neck.Origin.Y, z = kit.Position[v * 3 + 2] - neck.Origin.Z;
                        there &= y > Low - 0.05 && y < High + 0.05 && x * x + z * z < 0.07;
                    }
                    if (!there) continue;
                    D3 At(int c) => new D3(kit.Position[kit.Index[t + c] * 3], kit.Position[kit.Index[t + c] * 3 + 1], kit.Position[kit.Index[t + c] * 3 + 2]);
                    D3 a = At(0), b = At(1), d = At(2);
                    double longest = Math.Max(D3.Length(D3.Sub(a, b)), Math.Max(D3.Length(D3.Sub(b, d)), D3.Length(D3.Sub(d, a))));
                    int n = Math.Min(60, 1 + (int)(longest / (Row * 0.7)));
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n - i; j++)
                        {
                            double u = (double)i / n, v = (double)j / n, w = 1 - u - v;
                            D3 off = D3.Sub(new D3(a.X * w + b.X * u + d.X * v, a.Y * w + b.Y * u + d.Y * v, a.Z * w + b.Z * u + d.Z * v), neck.Origin);
                            double x = D3.Dot(off, neck.X), y = D3.Dot(off, neck.Y), z = D3.Dot(off, neck.Z), r = Math.Sqrt(x * x + z * z);
                            int cell = (int)Math.Floor((y - Low + 0.1) / Row * Fine) * Around * Fine + Math.Min(Around * Fine - 1, (int)((Math.Atan2(z, x) / (2 * Math.PI) + 0.5) * Around * Fine));
                            if (!near.TryGetValue(cell, out (double R, Spot At) had) || r < had.R) near[cell] = (r, new Spot { Triangle = t, U = (float)u, V = (float)v });
                        }
                }
                var spots = new Spot[near.Count];
                int at = 0;
                foreach ((double _, Spot one) in near.Values) spots[at++] = one;
                return parts[part] = spots;
            }
        }

        private bool Lay(in D3 a, in D3 b, in D3 c, bool stays)
        {
            double longest = Math.Max(D3.Length(D3.Sub(a, b)), Math.Max(D3.Length(D3.Sub(b, c)), D3.Length(D3.Sub(c, a))));
            int n = Math.Min(60, 1 + (int)(longest / (Row * 0.7)));
            bool any = false;
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    double u = (double)i / n, v = (double)j / n, w = 1 - u - v;
                    any |= Lay(new D3(a.X * w + b.X * u + c.X * v, a.Y * w + b.Y * u + c.Y * v, a.Z * w + b.Z * u + c.Z * v), stays);
                }
            return any;
        }

        private bool Lay(in D3 p, bool stays)
        {
            Place(p, out double r, out int row, out int around);
            if (row < 0 || row >= Rows || r > Widest || r < 0.02) return false;
            int at = row * Around + around;
            if (r < _near[at]) _near[at] = (float)r;
            _stays[at] |= stays;
            return true;
        }

        private void Place(in D3 p, out double r, out int row, out int around)
        {
            D3 d = D3.Sub(p, _at);
            double x = D3.Dot(d, _x), y = D3.Dot(d, _y), z = D3.Dot(d, _z);
            r = Math.Sqrt(x * x + z * z);
            row = (int)Math.Floor((y - Low) / Row);
            around = Math.Min(Around - 1, (int)((Math.Atan2(z, x) / (2 * Math.PI) + 0.5) * Around));
        }

        private double At(int row, int around) => row < 0 || row >= Rows ? double.PositiveInfinity : _near[row * Around + (around % Around + Around) % Around];

        private bool Stays(int row, int around) => row >= 0 && row < Rows && _stays[row * Around + (around % Around + Around) % Around];

        /// <summary>Whether there is cloth all about a place, a cell each way: a neck turned in its collar goes a centimetre of its own way there.</summary>
        private bool All(int row, int around)
        {
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (double.IsPositiveInfinity(At(row + i, around + j))) return false;
            return true;
        }

        /// <summary>How near the neck's middle the cloth lies there (infinity: none), the nearest of the cells about it, and whether it lies well under it: cloth over it all about, up to <see cref="Rim"/> above.</summary>
        private double Near(int row, int around, out bool deep)
        {
            deep = false;
            if (double.IsPositiveInfinity(At(row, around)) && double.IsPositiveInfinity(At(row + 1, around)) && double.IsPositiveInfinity(At(row - 1, around))) return double.PositiveInfinity;
            double near = double.PositiveInfinity;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) near = Math.Min(near, At(row + i, around + j));
            deep = true;
            for (int up = 0; up <= (int)(Rim / Row) && deep; up++)
                for (int j = -2; j <= 2 && deep; j++) deep = Stays(row + up, around + j) || Stays(row + up + 1, around + j);
            return near;
        }

        /// <summary>Whether a point of his skin is so far under the cloth that it is never seen.</summary>
        public bool Hides(in D3 p)
        {
            Place(p, out double r, out int row, out int around);
            double near = Near(row, around, out bool deep);
            // (however far outside it he is: a stout man's breast stood out by more than a hand through a coat let out less)
            return deep && r < near + 0.16;
        }

        /// <summary>A point of his skin drawn in under the cloth over it, straight toward the neck's middle; as it is where none is. <paramref name="deeper"/>: farther in the deeper it lies.</summary>
        public D3 In(in D3 p, bool deeper = false)
        {
            Place(p, out double r, out int row, out int around);
            double near = Near(row, around, out bool deep), to = near - (deep && deeper ? Deep : All(row, around) ? Covered : Under);
            if (double.IsPositiveInfinity(near) || r <= to || r > near + Over) return p;
            D3 d = D3.Sub(p, _at), along = D3.Scale(_y, D3.Dot(d, _y));
            return D3.Add(D3.Add(_at, along), D3.Scale(D3.Sub(d, along), to / r));
        }

        /// <summary>
        /// Marks his skin deep under the cloth in <paramref name="inside"/> and draws the rest of it in, in place; what is beside a point drawn in follows it some of the way, or the skin would
        /// stand in points along the rim. <paramref name="arm"/>: whether a point is his upper arm's, which hangs beside the neck's cloth and not under it (null: none is).
        /// </summary>
        public void TuckIn(float[] positions, string[] regions, bool[] inside, int[] indices = null, Func<int, bool> arm = null)
        {
            var moved = new Dictionary<int, D3>();
            for (int v = 0; v < regions.Length; v++)
            {
                if (regions[v] != "skin") continue;
                var p = new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]);
                if (D3.Length(D3.Sub(p, _at)) > 0.30 || arm != null && arm(v)) continue;
                if (inside != null && Hides(p)) inside[v] = true;
                moved[v] = D3.Sub(In(p), p);
            }
            if (indices != null) Follow(positions, indices, moved);
            foreach (KeyValuePair<int, D3> by in moved)
            {
                int v = by.Key;
                D3 at = D3.Add(new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), by.Value);
                positions[v * 3] = (float)at.X; positions[v * 3 + 1] = (float)at.Y; positions[v * 3 + 2] = (float)at.Z;
            }
        }

        private static void Follow(float[] positions, int[] indices, Dictionary<int, D3> moved)
        {
            // (points doubled along a seam are one)
            (int, int, int) Key(int v) => ((int)Math.Round(positions[v * 3] * 2e4), (int)Math.Round(positions[v * 3 + 1] * 2e4), (int)Math.Round(positions[v * 3 + 2] * 2e4));
            var at = new Dictionary<(int, int, int), D3>();
            foreach (KeyValuePair<int, D3> by in moved) at[Key(by.Key)] = by.Value;
            var beside = new Dictionary<(int, int, int), HashSet<(int, int, int)>>();
            for (int t = 0; t < indices.Length; t += 3)
            {
                if (!moved.ContainsKey(indices[t]) || !moved.ContainsKey(indices[t + 1]) || !moved.ContainsKey(indices[t + 2])) continue;
                for (int c = 0; c < 3; c++)
                {
                    (int, int, int) a = Key(indices[t + c]), b = Key(indices[t + (c + 1) % 3]);
                    if (!beside.TryGetValue(a, out var near)) beside[a] = near = new HashSet<(int, int, int)>();
                    near.Add(b);
                    if (!beside.TryGetValue(b, out near)) beside[b] = near = new HashSet<(int, int, int)>();
                    near.Add(a);
                }
            }
            for (int time = 0; time < 4; time++)
            {
                var next = new Dictionary<(int, int, int), D3>(at);
                foreach (var one in beside)
                {
                    var sum = new D3(0, 0, 0);
                    foreach (var other in one.Value) sum = D3.Add(sum, at[other]);
                    sum = D3.Scale(sum, 0.85 / one.Value.Count);
                    if (D3.Length(sum) > D3.Length(at[one.Key])) next[one.Key] = sum;
                }
                at = next;
            }
            foreach (int v in new List<int>(moved.Keys)) moved[v] = at[Key(v)];
        }

        /// <summary>What each of a head's <paramref name="count"/> points (its own axes) is moved by to lie under the cloth round the neck; null where none is. <paramref name="head"/>: the head's matrix (HelmetPlacement.Head).</summary>
        public float[] Shift(float[] points, int count, double[] head)
        {
            float[] by = null;
            double square = head[0] * head[0] + head[1] * head[1] + head[2] * head[2];
            for (int v = 0; v < count; v++)
            {
                double x = points[v * 3], y = points[v * 3 + 1], z = points[v * 3 + 2];
                var p = new D3(head[0] * x + head[4] * y + head[8] * z + head[12], head[1] * x + head[5] * y + head[9] * z + head[13], head[2] * x + head[6] * y + head[10] * z + head[14]);
                D3 d = D3.Sub(In(p, true), p);
                if (d.X == 0 && d.Y == 0 && d.Z == 0) continue;
                by ??= new float[count * 3];
                by[v * 3] = (float)((d.X * head[0] + d.Y * head[1] + d.Z * head[2]) / square);
                by[v * 3 + 1] = (float)((d.X * head[4] + d.Y * head[5] + d.Z * head[6]) / square);
                by[v * 3 + 2] = (float)((d.X * head[8] + d.Y * head[9] + d.Z * head[10]) / square);
            }
            return by;
        }
    }
}
