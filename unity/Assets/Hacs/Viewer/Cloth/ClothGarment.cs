using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>What a garment's maker knows of a body's mesh, for <see cref="ClothGarment"/>: its points as made (Unity's axes, m), its triangles, each point's bones, and how loose each point hangs.</summary>
    public sealed class ClothInput
    {
        public int Vertices;
        public float[] Positions, Normals;
        public int[] Indices;
        /// <summary>Four bones a point and their weights, as the body's shader reads them.</summary>
        public int[] SkinIndex;
        public float[] SkinWeight;
        /// <summary>How loose each point hangs, 0 where it is sewn or fitted to 1 at a free edge: the garment's own record (a loft's looseness, a kit's `sway`). 0 or less: not cloth that hangs.</summary>
        public float[] Loose;
        /// <summary>
        /// Per bone (<see cref="SkinIndex"/>'s numbers): the hips and the legs carry it, or something they carry does (a piece hung from them). Null: not known, all of it is
        /// cloth whatever <see cref="ClothGarment.Spec.Parts"/> says.
        /// </summary>
        public bool[] Lower;
        public string Name = "";
        /// <summary>The wearer's size over the mesh's own (a kit is made on the standard man): the cloth's lengths are his.</summary>
        public double Scale = 1;
    }

    /// <summary>
    /// The loose hanging cloth of one body mesh as a solver takes it (<see cref="ClothPiece"/>), from the garment's own record alone: every point that hangs loose is a point of cloth; where a
    /// triangle joins it to a point that does not, that point is where it is sewn and goes with the body. Between them the tables a solver needs: each point's links to its neighbours (the
    /// triangles' edges, and across each edge for the fold) at their length as made, so a pleat keeps its fold; the sewn point each is tethered to, by the cloth's own length between them;
    /// how far its cut lets it leave its place; a colour, no two of one colour linked; its triangles, for its normal. Points made at one place are one (a seam's two sides). No UnityEngine here.
    /// </summary>
    public sealed class ClothGarment
    {
        /// <summary>The figures of it.</summary>
        public static class Spec
        {
            /// <summary>From how loose a point is cloth that moves.</summary>
            public static double Loose = 0.02;
            /// <summary>How far (m) a point may leave its place on the body: this at the least, and so much more where it hangs wholly free.</summary>
            public static double Stay = 0.004, Reach = 0.55;
            /// <summary>Stiffness per mass (1/s²) along the cloth, and across a fold as a share of it.</summary>
            public static double Stretch = 6e5, Fold = 0.06;
            /// <summary>
            /// How much more cloth there is round a garment than the shape it is drawn in, where it hangs wholly free (a hakama's pleats, a sleeve's mouth: half as much
            /// again to twice as much round the hem, none at the waist): the cloth's own width is so much greater, by how loose the point is, across the way it hangs.
            /// Down the way it hangs it is the garment's true length. So a stride opens the cloth before it pulls it.
            /// </summary>
            public static double Ease = 1.0;
            /// <summary>How much longer the cloth is down the way it hangs than it is drawn, where it hangs wholly free: a hakama is cut to break over the foot.</summary>
            public static double Long = 0.06;
            /// <summary>
            /// A garment's free edge (a hem, a sleeve's mouth, a sash's end) is doubled and stitched: so many times stiffer along itself than the field of the cloth, and
            /// it bends along itself so much of the cloth's stiffness (the field's is <see cref="Fold"/>): it falls in one line, in a few large waves.
            /// </summary>
            public static double EdgeStretch = 3, EdgeFold = 0.25;
            /// <summary>
            /// Which cloth is simulated: 1 all of it; 0 what the arms, the trunk and the head carry (sleeves, a plume, a pennant) and the loose ends of what the hips
            /// and the legs carry (a sash's tail, a hung strip), but not the cloth that goes round the legs (a skirt, trousers), which keeps the body's own drawing.
            /// By what carries each point (its heaviest bone) and by the shape of each such piece as made: a piece no thicker than <see cref="Flat"/> (m, the spread
            /// across its thin way, seen from above) is an end, a thicker one goes round something. No garment is named.
            /// </summary>
            public static int Parts = 0;
            public static double Flat = 0.03;
            /// <summary>Points nearer than this (m) are one.</summary>
            public static double Weld = 0.0004;
        }

        public string Name = "";
        /// <summary>Points: the free ones first, by colour, then the sewn.</summary>
        public int Count, Free, Sewn;
        public int[] ColourFrom = Array.Empty<int>(), ColourCount = Array.Empty<int>();
        /// <summary>A point: xyz as made, and 1 free or 0 sewn; its bones and weights; the sewn point it is tethered to (-1), the cloth's length to it, how far it may leave its place, its normal's sign.</summary>
        public float[] Rest, Bones, Weights, Info;
        /// <summary>A point's links' first and count, its fan's first and count.</summary>
        public int[] Range;
        /// <summary>A link: the other point, the length at rest, the stiffness, 0.</summary>
        public float[] Links;
        /// <summary>Two neighbours a triangle of a point.</summary>
        public int[] Fans;
        /// <summary>A mesh vertex's point, or -1 (not cloth, or sewn: drawn as the body draws it).</summary>
        public int[] Map;
        public int Triangles, Islands, IslandsHung;
        /// <summary>The hanging points left out as cloth that goes round the legs (<see cref="Spec.Parts"/>).</summary>
        public int Round;
        /// <summary>The longest tether (m), and the mean edge (m).</summary>
        public double Longest, Edge;

        public string Says() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: {1} points ({2} free, {3} sewn) of {4} vertices, {5} triangles, {6} colours, {7} links, {8} islands ({9} hung by their tightest points), longest tether {10:F2} m, edge {11:F3} m, {12} points round the legs left to the body's own cloth",
            Name, Count, Free, Sewn, Map.Length, Triangles, ColourFrom.Length, Links.Length / 4, Islands, IslandsHung, Longest, Edge, Round);

        /// <summary>The garment of a mesh, or null where nothing of it hangs loose.</summary>
        public static ClothGarment Of(ClothInput m)
        {
            int n = m.Vertices;
            if (m.Loose == null || n == 0) return null;
            // points made at one place are one
            var first = new Dictionary<(int, int, int), int>(n);
            var one = new int[n];
            double cell = Spec.Weld;
            for (int v = 0; v < n; v++)
            {
                var key = ((int)Math.Round(m.Positions[v * 3] / cell), (int)Math.Round(m.Positions[v * 3 + 1] / cell), (int)Math.Round(m.Positions[v * 3 + 2] / cell));
                if (!first.TryGetValue(key, out int was)) first[key] = was = v;
                one[v] = was;
            }
            // a welded point hangs as loosely as the tightest of its sides
            var loose = new float[n];
            for (int v = 0; v < n; v++) loose[v] = float.PositiveInfinity;
            for (int v = 0; v < n; v++) loose[one[v]] = Math.Min(loose[one[v]], v < m.Loose.Length ? m.Loose[v] : 0f);
            bool Hangs(int v) => loose[v] > Spec.Loose;
            int lowerOut = 0;
            if (Spec.Parts == 0 && m.Lower != null && m.SkinIndex != null && m.SkinWeight != null)
            {
                // the hanging points the hips and legs carry, in their pieces (joined by a triangle's edge); a piece that is not flat goes round the legs: not cloth here
                var piece = new int[n];
                for (int v = 0; v < n; v++)
                {
                    piece[v] = -1;
                    if (one[v] != v || !Hangs(v)) continue;
                    int most = 0;
                    for (int k = 1; k < 4; k++) if (m.SkinWeight[v * 4 + k] > m.SkinWeight[v * 4 + most]) most = k;
                    int bone = m.SkinIndex[v * 4 + most];
                    if (bone >= 0 && bone < m.Lower.Length && m.Lower[bone]) piece[v] = v;
                }
                int Root(int v) { while (piece[v] != v) v = piece[v] = piece[piece[v]]; return v; }
                for (int t = 0; t + 2 < m.Indices.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = one[m.Indices[t + e]], b = one[m.Indices[t + (e + 1) % 3]];
                        if (a == b || piece[a] < 0 || piece[b] < 0) continue;
                        int ra = Root(a), rb = Root(b);
                        if (ra != rb) piece[ra] = rb;
                    }
                var sums = new Dictionary<int, double[]>();
                for (int v = 0; v < n; v++)
                {
                    if (piece[v] < 0) continue;
                    int r = Root(v);
                    if (!sums.TryGetValue(r, out double[] s)) sums[r] = s = new double[6];
                    double x = m.Positions[v * 3] * m.Scale, z = m.Positions[v * 3 + 2] * m.Scale;
                    s[0]++; s[1] += x; s[2] += z; s[3] += x * x; s[4] += z * z; s[5] += x * z;
                }
                var round = new HashSet<int>();
                foreach (var pair in sums)
                {
                    double[] s = pair.Value;
                    double mx = s[1] / s[0], mz = s[2] / s[0], xx = s[3] / s[0] - mx * mx, zz = s[4] / s[0] - mz * mz, xz = s[5] / s[0] - mx * mz;
                    // (the lesser spread of the two ways, seen from above)
                    double thin = (xx + zz) / 2 - Math.Sqrt((xx - zz) * (xx - zz) / 4 + xz * xz);
                    if (Math.Sqrt(Math.Max(0, thin)) > Spec.Flat) round.Add(pair.Key);
                }
                for (int v = 0; v < n; v++)
                    if (piece[v] >= 0 && round.Contains(Root(v))) { loose[v] = 0; lowerOut++; }
            }

            // the triangles with cloth in them; their points
            var point = new int[n];
            for (int v = 0; v < n; v++) point[v] = -1;
            var vertexOf = new List<int>();
            var tris = new List<int>();
            for (int t = 0; t + 2 < m.Indices.Length; t += 3)
            {
                int a = one[m.Indices[t]], b = one[m.Indices[t + 1]], c = one[m.Indices[t + 2]];
                if (a == b || b == c || a == c || !Hangs(a) && !Hangs(b) && !Hangs(c)) continue;
                foreach (int v in new[] { a, b, c })
                    if (point[v] < 0) { point[v] = vertexOf.Count; vertexOf.Add(v); }
                tris.Add(point[a]); tris.Add(point[b]); tris.Add(point[c]);
            }
            int count = vertexOf.Count;
            if (count == 0) return null;
            var free = new bool[count];
            for (int p = 0; p < count; p++) free[p] = Hangs(vertexOf[p]);
            D3 At(int p) { int v = vertexOf[p]; return new D3(m.Positions[v * 3], m.Positions[v * 3 + 1], m.Positions[v * 3 + 2]); }

            // the edges, and across each the two points opposite
            var edges = new Dictionary<long, (int A, int B, int C, int D)>();
            long Key(int a, int b) => a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
            for (int t = 0; t < tris.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[t + e], b = tris[t + (e + 1) % 3], c = tris[t + (e + 2) % 3];
                    long key = Key(a, b);
                    if (!edges.TryGetValue(key, out var edge)) edges[key] = (a, b, c, -1);
                    else if (edge.D < 0 && edge.C != c) edges[key] = (edge.A, edge.B, edge.C, c);
                }
            var links = new List<(int To, float Long, float Stiff)>[count];
            for (int p = 0; p < count; p++) links[p] = new List<(int, float, float)>(12);
            var folds = new HashSet<long>();
            double edgeSum = 0;
            void Link(int a, int b, double stiff)
            {
                float rest = (float)(D3.Length(D3.Sub(At(a), At(b))) * m.Scale);
                if (rest < 1e-6) return;
                links[a].Add((b, rest, (float)stiff));
                links[b].Add((a, rest, (float)stiff));
            }
            // (a free edge: of one triangle only, cloth at both ends; where the cloth meets the rest of the garment the far end is sewn)
            var onEdge = new List<int>[count];
            foreach (var edge in edges.Values)
            {
                bool rim = edge.D < 0 && Hangs(vertexOf[edge.A]) && Hangs(vertexOf[edge.B]);
                Link(edge.A, edge.B, rim ? Spec.Stretch * Spec.EdgeStretch : Spec.Stretch);
                edgeSum += D3.Length(D3.Sub(At(edge.A), At(edge.B)));
                if (!rim) continue;
                (onEdge[edge.A] ??= new List<int>(2)).Add(edge.B);
                (onEdge[edge.B] ??= new List<int>(2)).Add(edge.A);
            }
            for (int p = 0; p < count; p++)
                if (onEdge[p] != null && onEdge[p].Count == 2 && !edges.ContainsKey(Key(onEdge[p][0], onEdge[p][1]))) Link(onEdge[p][0], onEdge[p][1], Spec.Stretch * Spec.EdgeFold);
            foreach (var edge in edges.Values)
            {
                if (edge.D < 0 || edges.ContainsKey(Key(edge.C, edge.D)) || !folds.Add(Key(edge.C, edge.D))) continue;
                Link(edge.C, edge.D, Spec.Stretch * Spec.Fold);
            }

            // islands with nothing sewn hang by their tightest points
            var island = new int[count];
            for (int p = 0; p < count; p++) island[p] = -1;
            int islands = 0, hung = 0;
            var stack = new Stack<int>();
            for (int p = 0; p < count; p++)
            {
                if (island[p] >= 0) continue;
                var own = new List<int>();
                bool sewn = false;
                float least = float.PositiveInfinity;
                island[p] = islands;
                stack.Push(p);
                while (stack.Count > 0)
                {
                    int q = stack.Pop();
                    own.Add(q);
                    if (!free[q]) sewn = true;
                    least = Math.Min(least, loose[vertexOf[q]]);
                    foreach (var link in links[q]) if (island[link.To] < 0) { island[link.To] = islands; stack.Push(link.To); }
                }
                if (!sewn)
                {
                    hung++;
                    foreach (int q in own) if (loose[vertexOf[q]] <= least + 0.03f) free[q] = false;
                }
                islands++;
            }

            // each point's way along the cloth to the nearest sewn point (the triangles' edges only)
            var far = new double[count];
            var sewnTo = new int[count];
            var heap = new SortedSet<(double, int)>();
            for (int p = 0; p < count; p++)
            {
                far[p] = free[p] ? double.PositiveInfinity : 0;
                sewnTo[p] = free[p] ? -1 : p;
                if (!free[p]) heap.Add((0, p));
            }
            while (heap.Count > 0)
            {
                (double d, int p) = heap.Min;
                heap.Remove(heap.Min);
                if (d > far[p]) continue;
                foreach (var link in links[p])
                {
                    if (link.Stiff < Spec.Stretch * 0.5) continue;
                    double to = d + link.Long;
                    if (to >= far[link.To]) continue;
                    far[link.To] = to;
                    sewnTo[link.To] = sewnTo[p];
                    heap.Add((to, link.To));
                }
            }

            // the cloth's own width: more than it is drawn with across the way it hangs, by how loose it is (Spec.Ease); its length down that way as drawn
            if (Spec.Ease > 0)
                for (int p = 0; p < count; p++)
                    for (int k = 0; k < links[p].Count; k++)
                    {
                        var link = links[p][k];
                        int q = link.To;
                        double share = (Math.Max(0, Math.Min(1, loose[vertexOf[p]] - Spec.Loose)) + Math.Max(0, Math.Min(1, loose[vertexOf[q]] - Spec.Loose))) / 2;
                        // (a slanted link by its two parts: so far down the hang, so far across it, each grown by its own share: the cloth's own flat shape, or it wrinkles)
                        double down = double.IsInfinity(far[p]) || double.IsInfinity(far[q]) ? 0 : Math.Min(link.Long, Math.Abs(far[p] - far[q]));
                        double across = Math.Sqrt(Math.Max(0, (double)link.Long * link.Long - down * down));
                        down *= 1 + Spec.Long * share;
                        across *= 1 + Spec.Ease * share;
                        links[p][k] = (q, (float)Math.Sqrt(down * down + across * across), link.Stiff);
                    }

            // colours: no two of one colour linked; the free points in their colours' order, the sewn after them
            var colour = new int[count];
            int colours = 0;
            var taken = new bool[64];
            for (int p = 0; p < count; p++) colour[p] = -1;
            for (int p = 0; p < count; p++)
            {
                if (!free[p]) continue;
                Array.Clear(taken, 0, taken.Length);
                foreach (var link in links[p]) if (colour[link.To] >= 0 && colour[link.To] < 64) taken[colour[link.To]] = true;
                int c = 0;
                while (c < 63 && taken[c]) c++;
                colour[p] = c;
                colours = Math.Max(colours, c + 1);
            }
            var order = new int[count];
            var place = new int[count];
            var g = new ClothGarment { Name = m.Name, Count = count, ColourFrom = new int[colours], ColourCount = new int[colours], Islands = islands, IslandsHung = hung, Triangles = tris.Count / 3, Edge = edges.Count > 0 ? edgeSum / edges.Count : 0 };
            g.Round = lowerOut;
            int at = 0;
            for (int c = 0; c < colours; c++)
            {
                g.ColourFrom[c] = at;
                for (int p = 0; p < count; p++) if (colour[p] == c) order[at++] = p;
                g.ColourCount[c] = at - g.ColourFrom[c];
            }
            g.Free = at;
            for (int p = 0; p < count; p++) if (!free[p]) order[at++] = p;
            g.Sewn = count - g.Free;
            for (int k = 0; k < count; k++) place[order[k]] = k;

            // each point's triangles, and which way its normal was made
            var fans = new List<int>[count];
            for (int p = 0; p < count; p++) fans[p] = new List<int>(12);
            for (int t = 0; t < tris.Count; t += 3)
                for (int e = 0; e < 3; e++) { fans[tris[t + e]].Add(tris[t + (e + 1) % 3]); fans[tris[t + e]].Add(tris[t + (e + 2) % 3]); }

            g.Rest = new float[count * 4];
            g.Bones = new float[count * 4];
            g.Weights = new float[count * 4];
            g.Info = new float[count * 4];
            g.Range = new int[count * 4];
            var allLinks = new List<float>(count * 48);
            var allFans = new List<int>(count * 12);
            for (int k = 0; k < count; k++)
            {
                int p = order[k], v = vertexOf[p];
                D3 x = At(p);
                g.Rest[k * 4] = (float)x.X; g.Rest[k * 4 + 1] = (float)x.Y; g.Rest[k * 4 + 2] = (float)x.Z; g.Rest[k * 4 + 3] = free[p] ? 1 : 0;
                for (int s = 0; s < 4; s++) { g.Bones[k * 4 + s] = m.SkinIndex[v * 4 + s]; g.Weights[k * 4 + s] = m.SkinWeight[v * 4 + s]; }
                D3 sum = default;
                for (int f = 0; f < fans[p].Count; f += 2) sum = D3.Add(sum, D3.Cross(D3.Sub(At(fans[p][f]), x), D3.Sub(At(fans[p][f + 1]), x)));
                double sign = m.Normals != null && sum.X * m.Normals[v * 3] + sum.Y * m.Normals[v * 3 + 1] + sum.Z * m.Normals[v * 3 + 2] < 0 ? -1 : 1;
                bool tethered = free[p] && sewnTo[p] >= 0 && !double.IsInfinity(far[p]);
                g.Info[k * 4] = tethered ? place[sewnTo[p]] : -1;
                g.Info[k * 4 + 1] = tethered ? (float)(far[p] * (1 + Spec.Long * Math.Max(0, Math.Min(1, loose[v] - Spec.Loose)))) : 0;
                // (from the line where cloth begins to move: a point just over it all but stays, so cloth lying on a chest does not sag or tremble)
                g.Info[k * 4 + 2] = (float)(Spec.Stay + Spec.Reach * Math.Max(0, Math.Min(1, loose[v] - Spec.Loose)));
                g.Info[k * 4 + 3] = (float)sign;
                if (tethered) g.Longest = Math.Max(g.Longest, far[p]);
                g.Range[k * 4] = allLinks.Count / 4;
                g.Range[k * 4 + 1] = free[p] ? links[p].Count : 0;
                if (free[p]) foreach (var link in links[p]) { allLinks.Add(place[link.To]); allLinks.Add(link.Long); allLinks.Add(link.Stiff); allLinks.Add(0); }
                g.Range[k * 4 + 2] = allFans.Count / 2;
                g.Range[k * 4 + 3] = fans[p].Count / 2;
                foreach (int q in fans[p]) allFans.Add(place[q]);
            }
            if (allLinks.Count == 0) { allLinks.Add(0); allLinks.Add(0); allLinks.Add(0); allLinks.Add(0); }
            g.Links = allLinks.ToArray();
            g.Fans = allFans.ToArray();
            g.Map = new int[n];
            for (int v = 0; v < n; v++) { int p = point[one[v]]; g.Map[v] = p >= 0 && free[p] ? place[p] : -1; }
            return g.Free > 0 ? g : null;
        }
    }

    /// <summary>A body mesh's record as <see cref="ClothGarment"/> takes it: a lofted man's, a kit's.</summary>
    public static class ClothInputs
    {
        /// <summary>The zones of a kit that are cloth; a part with anything else in it (plates, studs, leather) rides its bones whole.</summary>
        private static readonly string[] Soft = { "cloth", "cloth_light", "cloth_dark", "sleeve", "sash", "tuft" };

        /// <summary>A kit's sway as looseness: a kit's cloth is sewn to stiff pieces it cannot be pushed off by (a skirt's lining to its panels, a plume to its
        /// helmet), and it has no collider but the body, so it is let hang only so far from where they carry it.</summary>
        public static float KitLoose = 0.25f;

        public static ClothInput OfKit(KitFile kit, double heightM, string name)
        {
            int n = kit.Vertices;
            var hard = new bool[kit.Parts.Length];
            for (int v = 0; v < n; v++)
                if (kit.Part[v] < hard.Length && Array.IndexOf(Soft, kit.Zones[kit.Zone[v]]) < 0) hard[kit.Part[v]] = true;
            var loose = new float[n];
            for (int v = 0; v < n; v++) loose[v] = kit.Part[v] < hard.Length && !hard[kit.Part[v]] ? kit.Sway[v] * KitLoose : 0f;
            // (a kit's own bone is carried by the rig's bone it hangs from or turns with, through any of its own before it)
            var lower = new bool[Rig.BoneCount + kit.Bones.Length];
            for (int b = 0; b < lower.Length; b++)
            {
                int on = b;
                for (int guard = 0; on >= Rig.BoneCount && guard < 64; guard++) { KitBone bone = kit.Bones[on - Rig.BoneCount]; on = bone.Hinge ? bone.Parent : bone.B; }
                lower[b] = LowerBone(on);
            }
            return new ClothInput { Lower = lower, Name = name, Vertices = n, Indices = kit.Index, SkinIndex = kit.BoneIndex, SkinWeight = kit.Weights, Loose = loose, Positions = Mirrored(kit.Position), Normals = Mirrored(kit.Normal), Scale = kit.HeightM > 0 ? heightM / kit.HeightM : 1 };
        }

        /// <summary>The hips and the legs, of the rig's bones.</summary>
        public static bool LowerBone(int bone) => bone == Rig.Pelvis || bone >= Rig.LThigh && bone <= Rig.RFoot;

        /// <summary>Which of the rig's bones are the hips and the legs.</summary>
        public static bool[] LowerOfRig()
        {
            var lower = new bool[Rig.BoneCount];
            for (int b = 0; b < lower.Length; b++) lower[b] = LowerBone(b);
            return lower;
        }

        public static float[] Mirrored(float[] xyz)
        {
            if (xyz == null) return null;
            var made = new float[xyz.Length];
            for (int k = 0; k + 2 < xyz.Length; k += 3) { made[k] = xyz[k]; made[k + 1] = xyz[k + 1]; made[k + 2] = -xyz[k + 2]; }
            return made;
        }
    }
}
