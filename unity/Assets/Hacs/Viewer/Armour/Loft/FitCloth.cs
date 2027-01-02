using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>One skin part's frame on the fit (fitClothToBase's `frames[name]`).</summary>
    public sealed class FitFrame
    {
        public FitPart Part;
        public D3 Axis, DepthAxis, WidthAxis;
        public double Length;
    }

    /// <summary>One worn point's fit (fitClothToBase's `shares` entry).</summary>
    public sealed class FitShare
    {
        public FitRing Ring;
        public D3 Dir;
        public double Radius, Standoff, Thick, Need, Most, Share;
        public string Name;
        public double CutSqueeze, CutWaist;
        public bool Under, Capped, Lies;
    }

    /// <summary>What the stages of the fit share (the locals of loftbody.js fitClothToBase that raiseCollars, keepLayersInside and tuckCollars take).</summary>
    public sealed class FitContext
    {
        public FitMesh Mesh;
        public FitSpec Spec;
        public IFitParts Parts;
        public bool Armoured;
        /// <summary>(Unity) A crowd man's coarser loft on the crowd's base mesh (LoftDetail given).</summary>
        public bool Coarse;
        public int Start, Count;
        /// <summary>
        /// The sides the pieces were lofted with, and how many cells round a part a layer's surface is looked for in: the page's (LOFT.sides, layers.spread),
        /// but for a crowd's coarser loft its own fewer sides, whose flats sag further inside their corners, and as many more cells as its points are apart.
        /// Left at the page's, a coarse coat's flats cut inside the corners of the robe under it, which showed through in strips.
        /// </summary>
        public int Sides, Spread;
        public readonly Dictionary<string, FitFrame> Frames = new Dictionary<string, FitFrame>();
        public readonly List<string> FrameOrder = new List<string>();
        /// <summary>The base skin's part by vertex (null: not a base point of a part).</summary>
        public string[] NameOf;
        /// <summary>`shares` in the Map's order (ascending vertex) and by vertex.</summary>
        public readonly List<int> ShareVertices = new List<int>();
        public FitShare[] Shares;
        public readonly Dictionary<int, double> PieceTop = new Dictionary<int, double>();
        public readonly HashSet<int> RibPieces = new HashSet<int>();

        public FitFrame Trunk => Frames.TryGetValue("trunk", out FitFrame f) ? f : null;
    }

    /// <summary>
    /// loftbody.js fitClothToBase (:3842-4226) and what it calls: the clothes and armour fitted to the base skin. They are lofted on rings, which the
    /// modelled body stands out of where it departs from an ellipse; each point of a piece is moved out from its ring's middle until it clears
    /// the skin near it by the share it stood off its ring.
    /// </summary>
    public static class FitCloth
    {
        /// <summary>(Unity) The sleeve's head: how much further in than `tightest` it may be drawn at its top, and the t (of the upper arm, over the joint) of that top (LOFT.sleeveHead).</summary>
        private const double SleeveHeadIn = 0.5, SleeveHeadAt = -0.12;
        /// <summary>(Unity) The cloth under a belt: the share of its stand-off it keeps there, and how far along the trunk (t) it eases back to its own.</summary>
        private const double BeltKeeps = 0.3, BeltEase = 0.1;

        /// <summary>(Unity) A crowd man's worn point holds its half of the straight side to either neighbour clear of the skin (<c>-hacsCrowdOwnLine</c>: on its own line
        /// only, as before).</summary>
        public static bool CrowdSpans = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdOwnLine") < 0;
        /// <summary>How far aside of a point's line the crowd's fit looks for the skin under its sides (m): half a side of a six-sided skirt.</summary>
        public const double SpanReach = 0.10;

        /// <summary>(Unity) A piece on an arm that starts farther down it than this (t) is a band tied round it, not a sleeve.</summary>
        private const double BandFrom = 0.15;
        /// <summary>(Unity) How far out such a band looks for the arm (times the radius a third of the arm's skin there lies within): past this lies the breast, some of whose skin goes by the arm's name.</summary>
        private const double BandReach = 1.45;

        /// <summary>(Unity) An elastic waistband clings at its edge: the skin is left out under it to this share of the tuck a loose hem has.</summary>
        private const double BandTuck = 0.05;
        /// <summary>(Unity) How far such a band presses the skin in under its edge (m).</summary>
        private const double BandPress = 0.009;

        internal static double Sign(double x) => double.IsNaN(x) ? double.NaN : x > 0 ? 1 : x < 0 ? -1 : 0;
        private static bool IsArmName(string name) => name.Contains("Upper") || name.Contains("Fore");
        private static bool IsLeg(string name) => name.Length > 1 && (name[0] == 'l' || name[0] == 'r') && (After(name, "Thigh") || After(name, "Shin") || After(name, "Foot"));
        // (name.Substring(1) == rest, without the substring)
        private static bool After(string name, string rest) => name.Length == rest.Length + 1 && string.CompareOrdinal(name, 1, rest, 0, rest.Length) == 0;

        private sealed class Sample
        {
            public D3 Point;
            public string Name;
            public double Swell;
            public bool Arm;
            // (worked out once a sample, not once a sample a vertex: its name's leg side ('l', 'r'; 0 not a leg), whether its name is an arm's, its side of
            // the trunk (the same sum as the loop's, so the same value))
            public char Leg;
            public bool ArmName;
            public double Side;
        }

        /// <summary>Fit the pieces of <paramref name="mesh"/> to its base skin (the pieces lofted, the skin added). Returns what the later stages (clearBoards aside) need.</summary>
        /// <summary>(proof, the crowd dress's profile) When set, each step of <see cref="Run"/> adds its time here, ms, by name. Off: nothing timed.</summary>
        public static Action<string, long> Laps;

        public static FitContext Run(FitMesh mesh, FitPart[] partList, IFitParts parts, FitSpec spec, bool armoured, LoftDetail detail = null)
        {
            // (the skin's sampling: the page's, but for a crowd's coarser loft, LoftDetail.Sampling)
            double sampling = detail != null && detail.Sampling != 1 ? spec.Sampling * detail.Sampling : spec.Sampling;
            long lap = System.Diagnostics.Stopwatch.GetTimestamp();
            void Lap(string step) { if (Laps != null) { Laps(step, lap); lap = System.Diagnostics.Stopwatch.GetTimestamp(); } }
            var ctx = new FitContext { Mesh = mesh, Spec = spec, Parts = parts, Armoured = armoured, Coarse = detail != null, Start = mesh.Base.Start, Count = mesh.Base.Count };
            ctx.Sides = detail != null ? detail.Fewer(spec.Sides) : spec.Sides;
            ctx.Spread = ctx.Sides == spec.Sides ? spec.LaySpread : (int)Math.Ceiling(spec.LaySpread * spec.Sides / (double)ctx.Sides);
            int start = ctx.Start, count = ctx.Count;
            foreach (FitPart part in partList)
            {
                D3 axis = D3.Normalize(D3.Sub(part.B, part.A));
                D3 depthAxis = D3.Normalize(D3.Sub(part.Forward, D3.Scale(axis, D3.Dot(part.Forward, axis))));
                ctx.Frames[part.Name] = new FitFrame { Part = part, Axis = axis, Length = D3.Length(D3.Sub(part.B, part.A)), DepthAxis = depthAxis, WidthAxis = D3.Cross(axis, depthAxis) };
                ctx.FrameOrder.Add(part.Name);
            }
            var nameOf = new string[mesh.Count];
            foreach (string name in mesh.PartOrder)
            {
                int[] range = mesh.Parts[name];
                for (int vertex = Math.Max(range[0], start); vertex < range[1]; vertex++) nameOf[vertex] = name;
            }
            ctx.NameOf = nameOf;
            FitFrame upperL = ctx.Frames.TryGetValue("lUpper", out FitFrame fl) ? fl : null;
            // (Which arm's: `armOf` the side, or null.)
            string ArmOf(in D3 point, string name)
            {
                for (int a = 0; a < 2; a++)
                {
                    string arm = a == 0 ? "lUpper" : "rUpper";
                    if (!ctx.Frames.TryGetValue(arm, out FitFrame frame) || arm == name) continue;
                    D3 rel = D3.Sub(point, frame.Part.A);
                    double t = Math.Max(spec.ArmFrom, Math.Min(1, D3.Dot(rel, frame.Axis) / frame.Length));
                    D3 off = D3.Sub(rel, D3.Scale(frame.Axis, t * frame.Length));
                    double at = Math.Max(0, t);
                    if (D3.Length(off) < spec.ArmReach * (1 + spec.HerReach * mesh.Base.HerShare) * Math.Max(parts.Depth(frame.Part, at), parts.Width(frame.Part, at))) return arm;
                }
                return null;
            }
            mesh.Base.ArmFlesh = new string[count];
            var cells = new Dictionary<(int, int, int), List<Sample>>();
            // (Unity, the crowd) A crowd man's piece has half the sides (a skirt's ring six), and each point was fitted on its own line only: the straight side
            // between two fitted points cut across what swells between them, and the thigh stood through the front of every skirt. There a point also holds
            // its half of the side to either neighbour clear (below, `span`); the skin is looked for as far aside as such a side reaches.
            bool sided = CrowdSpans && detail != null;
            double size = sided ? Math.Max(spec.Across, SpanReach) : spec.Across;
            (int, int, int) KeyOf(double x, double y, double z) => ((int)Math.Floor(x / size), (int)Math.Floor(y / size), (int)Math.Floor(z / size));
            void AddSample(in D3 point, string name, double swell, bool armSkin)
            {
                var key = KeyOf(point.X, point.Y, point.Z);
                if (!cells.TryGetValue(key, out List<Sample> list)) cells[key] = list = new List<Sample>();
                list.Add(new Sample { Point = point, Name = name, Swell = swell, Arm = IsArmName(name) || armSkin || ArmOf(point, name) != null, Leg = IsLeg(name) ? name[0] : '\0', ArmName = IsArmName(name) });
            }
            for (int vertex = start; vertex < start + count; vertex++)
            {
                string name = nameOf[vertex];
                if (name == null) continue;
                D3 point = mesh.P(vertex);
                if (!IsArmName(name)) mesh.Base.ArmFlesh[vertex - start] = ArmOf(point, name);
                // (Neck flesh beyond the neck's own reach, the slope of the shoulders, is the trunk's: covered with the trunk's top.)
                if (name == "neck" && ctx.Frames.TryGetValue("neck", out FitFrame neck) && mesh.Base.ArmFlesh[vertex - start] == null)
                {
                    D3 rel = D3.Sub(point, neck.Part.A);
                    double t = D3.Dot(rel, neck.Axis) / neck.Length;
                    D3 outward = D3.Sub(rel, D3.Scale(neck.Axis, t * neck.Length));
                    bool front = Math.Abs(PageMath.Atan2(D3.Dot(outward, neck.WidthAxis), D3.Dot(outward, neck.DepthAxis))) < spec.CollarFrom;
                    if (!front && D3.Length(outward) > spec.ArmReach * Math.Max(parts.Depth(neck.Part, t), parts.Width(neck.Part, t))) mesh.Base.ArmFlesh[vertex - start] = "trunk";
                }
                AddSample(point, name, mesh.Base.Swell[vertex - start], mesh.Base.ArmSkin[vertex - start] != 0);
            }
            // And points within each of the skin's faces wider than a piece's point looks about it (`across`), `sampling` of that apart.
            for (int index = mesh.Base.TrianglesFrom; index < mesh.Base.TrianglesTo; index += 3)
            {
                int c0 = mesh.Indices[index], c1 = mesh.Indices[index + 1], c2 = mesh.Indices[index + 2];
                string name = nameOf[c0];
                if (name == null) continue;
                D3 p0 = mesh.P(c0), p1 = mesh.P(c1), p2 = mesh.P(c2);
                double longest = Math.Max(Math.Max(D3.Length(D3.Sub(p0, p1)), D3.Length(D3.Sub(p1, p2))), D3.Length(D3.Sub(p2, p0)));
                double steps = Math.Min(Math.Ceiling(longest / (spec.Across * sampling)), Math.Ceiling(spec.Farthest / (spec.Across * sampling)));
                if (steps < 2) continue;
                double swell = Math.Min(Math.Min(mesh.Base.Swell[c0 - start], mesh.Base.Swell[c1 - start]), mesh.Base.Swell[c2 - start]);
                bool armSkin = mesh.Base.ArmSkin[c0 - start] != 0 && mesh.Base.ArmSkin[c1 - start] != 0 && mesh.Base.ArmSkin[c2 - start] != 0;
                int n = (int)steps;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n - i; j++)
                    {
                        // (Not the corners themselves: they are in already.)
                        if ((i == 0 || i == n) && (j == 0 || j == n - i) && (i + j == 0 || i + j == n)) continue;
                        double u = (double)i / n, v = (double)j / n;
                        var p = new D3(p0.X * (1 - u - v) + p1.X * u + p2.X * v, p0.Y * (1 - u - v) + p1.Y * u + p2.Y * v, p0.Z * (1 - u - v) + p1.Z * u + p2.Z * v);
                        AddSample(p, name, swell, armSkin);
                    }
            }
            Lap("cloth: samples");
            // Which part a ring is on: the one whose axis it runs along and whose line its middle lies on (its lean aside).
            var ringPart = new Dictionary<int, string>();
            string PartOf(FitRing ring)
            {
                if (ringPart.TryGetValue(ring.Id, out string known)) return known;
                D3 axis = ring.HasAlong ? ring.Along : D3.Cross(ring.DepthAxis, ring.WidthAxis);
                string found = null;
                double best = double.PositiveInfinity;
                foreach (string name in ctx.FrameOrder)
                {
                    FitFrame frame = ctx.Frames[name];
                    if (D3.Dot(axis, frame.Axis) < spec.Parallel) continue;
                    D3 rel = D3.Sub(ring.Center, frame.Part.A);
                    double along = D3.Dot(rel, frame.Axis) / frame.Length;
                    D3 off = D3.Sub(rel, D3.Scale(frame.Axis, along * frame.Length));
                    if (Math.Abs(D3.Dot(off, frame.WidthAxis)) >= spec.OnLine) continue;
                    double outside = Math.Max(Math.Max(0, -along), along - 1);
                    if (outside < best) { best = outside; found = name; }
                }
                ringPart[ring.Id] = found;
                return found;
            }
            FitFrame trunkFrame = ctx.Trunk;
            FitPart trunk = trunkFrame?.Part ?? throw new InvalidOperationException("no trunk");
            // A piece lofted on the trunk's rings without the belly's bulge is worn under the belly, which hangs over it.
            bool UnderBelly(FitRing ring) => trunk.HasBulged && Math.Abs(ring.Depth - parts.Depth(trunk, ring.T)) <= Math.Abs(ring.Depth - parts.Bulged(trunk, ring.T)) && parts.Bulged(trunk, ring.T) > parts.Depth(trunk, ring.T) + 1e-4;
            var shares = new FitShare[mesh.Count];
            ctx.Shares = shares;
            bool Hard(int vertex) => armoured || LoftRoles.Hard.Contains(mesh.Colors[vertex]);
            string KindOf(int vertex)
            {
                FitRing r = mesh.RingOfVertex(vertex);
                if (r != null && r.Kind != null) return r.Kind;
                if (mesh.Kinds.TryGetValue(mesh.Stiff[vertex], out string k)) return k;
                return LoftRoles.PlatePaints.Contains(mesh.Colors[vertex]) ? "plate" : "soft";
            }
            var worn = new Dictionary<string, string>();
            if (armoured)
            {
                var tally = new List<(string name, List<(string kind, int n)> counts)>();
                for (int vertex = 0; vertex < mesh.Count; vertex++)
                {
                    FitRing ring = mesh.RingOfVertex(vertex);
                    if (ring == null) continue;
                    // (Not a boned piece: a corset is not armour the rest is cut to; it draws the waist in, `laced` below.)
                    if (vertex >= start || mesh.Colors[vertex] == "skin" || KindOf(vertex) == "soft" || KindOf(vertex) == "boned" || PartOf(ring) == null) continue;
                    string part = PartOf(ring);
                    int at = tally.FindIndex(e => e.name == part);
                    if (at < 0) { tally.Add((part, new List<(string, int)>())); at = tally.Count - 1; }
                    List<(string kind, int n)> counts = tally[at].counts;
                    string kind = KindOf(vertex);
                    int k = counts.FindIndex(e => e.kind == kind);
                    if (k < 0) counts.Add((kind, 1)); else counts[k] = (kind, counts[k].n + 1);
                }
                foreach (var (name, counts) in tally)
                {
                    // sort((a, b) => b[1] - a[1])[0]: stable, the most first
                    int best = 0;
                    for (int i = 1; i < counts.Count; i++) if (counts[i].n > counts[best].n) best = i;
                    worn[name] = counts[best].kind;
                }
            }
            // The parts a boned piece is laced round, and how tightly at `t` along one.
            var lacedParts = new HashSet<string>();
            for (int vertex = 0; vertex < mesh.Count; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring != null && ring.Kind == "boned" && PartOf(ring) != null) lacedParts.Add(PartOf(ring));
            }
            double Laced(string name, double t) => lacedParts.Contains(name) ? spec.BonedSqueeze * Math.Exp(-JsMath.Pow((t - spec.CorsetAt) / spec.BonedReach[t < spec.CorsetAt ? 0 : 1], 2)) : 0;
            void CutOf(int vertex, string name, out double squeeze, out double waist)
            {
                string kind = worn.TryGetValue(name, out string w) ? w : KindOf(vertex);
                spec.KindCut(kind, out squeeze, out waist);
                FitRing r = mesh.RingOfVertex(vertex);
                double tight = Laced(name, r != null ? r.T : 0);
                if (tight > squeeze) squeeze = tight;
            }
            // A cuirass is cut to the rib cage (`ribCut`: a trunk's piece of plate or of rows).
            bool RibCut(int vertex, string name) => name == "trunk" && (KindOf(vertex) == "plate" || KindOf(vertex) == "rows");
            var ribFlesh = new Dictionary<int, List<D3>>();
            foreach (List<Sample> list in cells.Values)
                foreach (Sample s in list)
                {
                    if (s.Arm || (s.Name != "trunk" && s.Name != "neck")) continue;
                    int row = (int)Math.Floor(D3.Dot(D3.Sub(s.Point, trunkFrame.Part.A), trunkFrame.Axis) / spec.AlongBand);
                    if (!ribFlesh.TryGetValue(row, out List<D3> pts)) ribFlesh[row] = pts = new List<D3>();
                    pts.Add(s.Point);
                }
            var ribs = new Dictionary<int, double[]>();
            double[] RibsAt(FitRing ring)
            {
                if (ribs.TryGetValue(ring.Id, out double[] known)) return known;
                int row = (int)Math.Floor(D3.Dot(D3.Sub(ring.Center, trunkFrame.Part.A), trunkFrame.Axis) / spec.AlongBand);
                var reach = new double[2];
                for (int near = row - 1; near <= row + 1; near++)
                    if (ribFlesh.TryGetValue(near, out List<D3> pts))
                        foreach (D3 point in pts)
                        {
                            double across = D3.Dot(D3.Sub(point, ring.Center), ring.WidthAxis);
                            int k = across > 0 ? 0 : 1;
                            reach[k] = Math.Max(reach[k], Math.Abs(across));
                        }
                ribs[ring.Id] = reach;
                return reach;
            }
            double waistWidth = double.PositiveInfinity, chestWidth = 0, waistAt = 0;
            for (double t = spec.WaistIn[0]; t <= spec.WaistIn[1]; t += 0.05)
            {
                double w = parts.Width(trunk, t);
                if (w < waistWidth) { waistWidth = w; waistAt = t; }
            }
            for (double t = waistAt; t <= 1.0001; t += 0.05) chestWidth = Math.Max(chestWidth, parts.Width(trunk, t));
            double Kept(double waistShare, string name, double t) => name != "trunk" || chestWidth - waistWidth < 1e-6 ? 1
                : waistShare + (1 - waistShare) * Math.Min(1, Math.Max(0, (parts.Width(trunk, Math.Min(1, Math.Max(0, t))) - waistWidth) / (chestWidth - waistWidth)));
            double LaidOver(double need, double thick, int vertex, double flat, double squeeze)
            {
                double within = need <= flat ? need : flat + (need - flat) * (1 - squeeze);
                return within + thick * Math.Min(within, Hard(vertex) ? flat : spec.LeanRing);
            }
            double SkinUnder(double reach, double thick, int vertex, double flat, double squeeze)
            {
                double lean = Hard(vertex) ? flat : spec.LeanRing;
                double within = reach <= lean * (1 + thick) ? reach / (1 + thick) : reach - thick * lean;
                return within <= flat || squeeze >= 1 ? within : flat + (within - flat) / (1 - squeeze);
            }
            // How high each piece reaches up its part.
            var ringsSeen = new HashSet<int>();
            for (int vertex = 0; vertex < mesh.Count; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring == null || !ringsSeen.Add(ring.Id)) continue;
                ctx.PieceTop[ring.Piece] = ctx.PieceTop.TryGetValue(ring.Piece, out double top) ? Math.Max(top, ring.T) : ring.T;
            }
            // (Unity) The lowest ring of each piece: a band tied round the upper arm starts under the armpit, and wraps the arm and nothing of the breast beside it (below).
            var pieceFrom = new Dictionary<int, double>();
            ringsSeen.Clear();
            for (int vertex = 0; vertex < mesh.Count; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring == null || !ringsSeen.Add(ring.Id)) continue;
                pieceFrom[ring.Piece] = pieceFrom.TryGetValue(ring.Piece, out double low) ? Math.Min(low, ring.T) : ring.T;
            }
            var bandReaches = new Dictionary<int, double>();
            double BandReachOf(FitRing ring, string name)
            {
                if (bandReaches.TryGetValue(ring.Id, out double known)) return known;
                D3 axis = ctx.Frames[name].Axis;
                var off = new List<double>();
                foreach (List<Sample> list in cells.Values)
                    foreach (Sample s in list)
                    {
                        if (s.Name != name) continue;
                        D3 rel = D3.Sub(s.Point, ring.Center);
                        double up = D3.Dot(rel, axis);
                        if (Math.Abs(up) <= spec.AlongBand) off.Add(D3.Length(D3.Sub(rel, D3.Scale(axis, up))));
                    }
                off.Sort();
                return bandReaches[ring.Id] = off.Count == 0 ? 0 : BandReach * off[off.Count / 3];
            }
            double capTop = spec.ClosedTopTrunk;
            foreach (List<Sample> list in cells.Values)
                foreach (Sample s in list) s.Side = Sign(D3.Dot(D3.Sub(s.Point, trunkFrame.Part.A), trunkFrame.WidthAxis));
            // (the cells in a box of arrays, as the dictionary holds them, and each cell stamped with the vertex that last looked in it: the page's
            // `visited` set, without a set made and hashed a vertex; one list for every vertex, cleared)
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
            foreach ((int, int, int) key in cells.Keys)
            {
                minX = Math.Min(minX, key.Item1); maxX = Math.Max(maxX, key.Item1);
                minY = Math.Min(minY, key.Item2); maxY = Math.Max(maxY, key.Item2);
                minZ = Math.Min(minZ, key.Item3); maxZ = Math.Max(maxZ, key.Item3);
            }
            long box = cells.Count == 0 ? 0 : ((long)maxX - minX + 1) * ((long)maxY - minY + 1) * ((long)maxZ - minZ + 1);
            // (a box too big for arrays, as points thrown far off would make: the set, as the page)
            bool boxed = box <= 16_000_000;
            int nx = boxed && cells.Count > 0 ? maxX - minX + 1 : 0, ny = boxed && cells.Count > 0 ? maxY - minY + 1 : 0, nz = boxed && cells.Count > 0 ? maxZ - minZ + 1 : 0;
            var visited = boxed ? null : new HashSet<(int, int, int)>();
            var grid = new List<Sample>[nx * ny * nz];
            var stamp = new int[grid.Length];
            if (boxed) foreach (KeyValuePair<(int, int, int), List<Sample>> cell in cells)
                grid[((cell.Key.Item1 - minX) * ny + (cell.Key.Item2 - minY)) * nz + (cell.Key.Item3 - minZ)] = cell.Value;
            int looking = 0;
            var besides = new List<double>();
            // (Unity, on the mended body) Where a belt is tied round the trunk (its rings' span, t): the cloth under it is drawn in to the body (below).
            double beltFrom = double.PositiveInfinity, beltTo = double.NegativeInfinity;
            if (mesh.Mended)
                for (int vertex = 0; vertex < start; vertex++)
                {
                    if (mesh.Colors[vertex] != "belt" && mesh.Colors[vertex] != "rope") continue;
                    FitRing tied = mesh.RingOfVertex(vertex);
                    if (tied == null || tied.Free || PartOf(tied) != "trunk") continue;
                    beltFrom = Math.Min(beltFrom, tied.T);
                    beltTo = Math.Max(beltTo, tied.T);
                }
            var sidesOf = new Dictionary<int, HashSet<double>>();
            if (sided)
                for (int vertex = 0; vertex < start; vertex++)
                {
                    FitRing its = mesh.RingOfVertex(vertex);
                    if (its == null || double.IsNaN(mesh.RingA[vertex])) continue;
                    if (!sidesOf.TryGetValue(its.Id, out HashSet<double> turns)) sidesOf[its.Id] = turns = new HashSet<double>();
                    double a = mesh.RingA[vertex] % (2 * Math.PI);
                    turns.Add(Math.Round(a < 0 ? a + 2 * Math.PI : a, 4) % Math.Round(2 * Math.PI, 4));
                }
            for (int vertex = 0; vertex < mesh.Count; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring == null) continue;
                if (vertex >= start || mesh.Colors[vertex] == "skin") continue;
                // (Cloth cut to hang clear of the limb whatever the limb is, `free` on its rings, is not fitted to the flesh.)
                if (ring.Free) continue;
                string name = PartOf(ring);
                if (name == null) continue;
                // (Only what is worn at the waist goes under the belly.)
                bool under = name == "trunk" && LoftRoles.Waist.Contains(mesh.Colors[vertex]) && UnderBelly(ring);
                bool onArm = IsArmName(name);
                D3 p = mesh.P(vertex);
                D3 outv = D3.Sub(p, ring.Center);
                double radius = D3.Length(outv);
                if (radius < 1e-6) continue;
                D3 dir = D3.Scale(outv, 1 / radius);
                double flat = JsMath.Hypot(PageMath.Cos(mesh.RingA[vertex]) * ring.Depth, PageMath.Sin(mesh.RingA[vertex]) * ring.Width);
                if (flat == 0 || double.IsNaN(flat)) flat = radius;
                double standoff = Math.Max(1, radius / flat);
                double need = 0;
                bool capped = false, legs = false;
                looking++;
                visited?.Clear();
                bool soft = (worn.TryGetValue(name, out string wk) ? wk : KindOf(vertex)) == "soft";
                // (Unity, on the mended body) A sleeve is sewn to the coat at the shoulder, and its head lies on the shoulder's cap: over the joint (t under 0) it is
                // drawn in past `tightest`, the further the higher, so the head closes on the deltoid as a cap, not a ring standing round it.
                double tightest = mesh.Mended && soft && onArm && ring.T < 0 ? spec.Tightest * (1 - SleeveHeadIn * Math.Min(1, ring.T / SleeveHeadAt)) : spec.Tightest;
                double inward = LoftRoles.Cinched.Contains(mesh.Colors[vertex]) || soft ? radius * (1 - tightest) : 0;
                double capShare = name == "trunk" && !RibCut(vertex, name) && ctx.PieceTop[ring.Piece] >= capTop ? Math.Max(0, Math.Min(1, (ring.T - capTop + spec.CapRamp) / spec.CapRamp)) : 0;
                bool overCap = capShare >= 1;
                double armCap = 0;
                double side = IsLeg(name) ? Sign(D3.Dot(D3.Sub(ring.Center, trunkFrame.Part.A), trunkFrame.WidthAxis)) : 0;
                double past = spec.Deeper;
                double armOnLine = double.PositiveInfinity;
                besides.Clear();
                FitFrame ownFrame = ctx.Frames[name];
                // (half the angle of one side of the point's ring; 0: the page's fit, on its own line only)
                double span = sided && !double.IsNaN(mesh.RingA[vertex]) && ring.Depth > 0 && ring.Width > 0 && sidesOf.TryGetValue(ring.Id, out HashSet<double> turns) && turns.Count >= 3 ? Math.PI / turns.Count : 0;
                bool band = onArm && pieceFrom[ring.Piece] > BandFrom;
                double bandReach = band ? BandReachOf(ring, name) : 0;
                bool nameLeg = IsLeg(name), ribCut = RibCut(vertex, name);
                for (double step = -inward; step <= Math.Min(past, spec.Farthest); step += size)
                {
                    int cx = (int)Math.Floor((p.X + dir.X * step) / size), cy = (int)Math.Floor((p.Y + dir.Y * step) / size), cz = (int)Math.Floor((p.Z + dir.Z * step) / size);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                List<Sample> list;
                                if (boxed)
                                {
                                    long gx = (long)cx + dx - minX, gy = (long)cy + dy - minY, gz = (long)cz + dz - minZ;
                                    if (gx < 0 || gx >= nx || gy < 0 || gy >= ny || gz < 0 || gz >= nz) continue;
                                    int at = (int)((gx * ny + gy) * nz + gz);
                                    if (stamp[at] == looking) continue;
                                    stamp[at] = looking;
                                    list = grid[at];
                                    if (list == null) continue;
                                }
                                else
                                {
                                    var key = (cx + dx, cy + dy, cz + dz);
                                    if (!visited.Add(key)) continue;
                                    if (!cells.TryGetValue(key, out list)) continue;
                                }
                                foreach (Sample s in list)
                                {
                                    // (A leg's piece clears its own leg and the trunk over it, not the other leg across the gap between them.)
                                    if (nameLeg && s.Leg != '\0' && name[0] != s.Leg) continue;
                                    if (side != 0 && s.Side == -side) continue;
                                    // (The belly's dome not for a piece worn under it.)
                                    if (under && s.Swell > spec.Overhang) continue;
                                    D3 rel = D3.Sub(s.Point, ring.Center);
                                    double along = D3.Dot(rel, dir);
                                    if (along <= 0) continue;
                                    D3 aside = D3.Sub(rel, D3.Scale(dir, along));
                                    double up = D3.Dot(aside, ownFrame.Axis);
                                    if (Math.Abs(up) > spec.AlongBand) continue;
                                    double lateral = D3.Length(D3.Sub(aside, D3.Scale(ownFrame.Axis, up)));
                                    if (lateral > spec.Across)
                                    {
                                        // (The crowd: in the ring's own measure, where its sides are a regular polygon's, the side from this point to its
                                        // neighbour passes a skin point at the angle `turn` from this one only if the ring is out by this much.)
                                        if (span <= 0 || lateral > size || s.Arm != onArm) continue;
                                        double u = D3.Dot(rel, ring.DepthAxis) / (ring.Depth * standoff), w = D3.Dot(rel, ring.WidthAxis) / (ring.Width * standoff);
                                        double turn = Math.Abs(PageMath.Atan2(w, u) - mesh.RingA[vertex]);
                                        if (turn > Math.PI) turn = 2 * Math.PI - turn;
                                        if (turn > span) continue;
                                        along = Math.Max(along, radius * JsMath.Hypot(u, w) * Math.Cos(span - turn) / Math.Cos(span));
                                    }
                                    if (name == "trunk" && !overCap && s.Arm && !ribCut)
                                    {
                                        if (s.ArmName) armOnLine = Math.Min(armOnLine, along);
                                        else besides.Add(along);
                                        if (capShare > 0)
                                        {
                                            armCap = Math.Max(armCap, along);
                                            past = Math.Max(past, along - radius + spec.Deeper);
                                        }
                                        continue;
                                    }
                                    // (The arm's flesh fits a piece on the arm, the rest of the skin a piece on the rest.)
                                    if (s.Arm != onArm && !(s.Arm && overCap)) continue;
                                    // (Unity: the breast beside a hanging arm counts as the arm's flesh, so a sleeve is cut over the armpit; a band tied under it took the breast in with the
                                    // arm, and stood off both as two red pads)
                                    if (band && (!s.ArmName || along > bandReach)) continue;
                                    past = Math.Max(past, along - radius + spec.Deeper);
                                    if (along > need) { need = along; capped = s.Arm && !onArm; legs = name == "trunk" && s.Leg != '\0'; }
                                }
                            }
                }
                foreach (double along in besides) if (along < armOnLine && along > need) need = along;
                if (armCap > need) need += capShare * (armCap - need);
                CutOf(vertex, name, out double squeeze, out double waistShare);
                if (legs) squeeze = 0;
                // (A garment's cloth keeps of its stand-off the share its cut does, LOFT.ease.)
                double eased = KindOf(vertex) == "soft" ? spec.EaseShare(parts.CutOf(mesh.Colors[vertex], name), name) : 1;
                double thick = (standoff * spec.Clear - 1) * Kept(waistShare, name, ring.T) * eased;
                // (Unity, on the mended body) A belt draws the cloth in: under it the cloth keeps `BeltKeeps` of its stand-off, easing back to its own over `BeltEase`
                // of the trunk above and below (it blouses over the belt and flares under it); the belt itself lies on that cloth, not a hoop round it.
                if (mesh.Mended && name == "trunk" && beltTo >= beltFrom && (soft || LoftRoles.Cinched.Contains(mesh.Colors[vertex])))
                {
                    double off = ring.T < beltFrom ? beltFrom - ring.T : ring.T > beltTo ? ring.T - beltTo : 0;
                    double drawn = 1 - Math.Min(1, off / BeltEase);
                    thick *= 1 - (1 - BeltKeeps) * drawn * drawn * (3 - 2 * drawn);
                }
                double reach = need > 0 ? LaidOver(need, thick, vertex, radius / standoff, squeeze) / radius : 1;
                bool found = need > 0;
                double most = double.PositiveInfinity;
                if (RibCut(vertex, name))
                {
                    double across = D3.Dot(dir, ring.WidthAxis);
                    double rib = RibsAt(ring)[across > 0 ? 0 : 1];
                    if (rib > 0 && Math.Abs(across) > 1e-3) most = rib * (1 + thick * spec.Ribs) / Math.Abs(across) / radius;
                    if (most < reach) { reach = most; found = true; }
                    ctx.RibPieces.Add(ring.Piece);
                }
                shares[vertex] = new FitShare
                {
                    Ring = ring, Dir = dir, Radius = radius, Name = name, Standoff = standoff, Thick = thick, CutSqueeze = squeeze, CutWaist = waistShare, Under = under, Need = need, Capped = capped, Most = most,
                    Lies = need > 0 && reach >= tightest, Share = found ? Math.Max(tightest, reach) : 1,
                };
                ctx.ShareVertices.Add(vertex);
            }
            Lap("cloth: the reach of each worn point");
            // (Each worn point's part, for its weights: clothHeat.)
            mesh.WornPart = new Dictionary<int, string>();
            foreach (int vertex in ctx.ShareVertices) mesh.WornPart[vertex] = shares[vertex].Name;
            foreach (var (vertex, ringId) in mesh.GridRing)
                if (!mesh.WornPart.ContainsKey(vertex) && PartOf(mesh.Rings[ringId]) != null) mesh.WornPart[vertex] = PartOf(mesh.Rings[ringId]);
            // (The cloth that lies on the skin, found beneath it no further in than `tightest`: it turns as that skin does.)
            mesh.OnSkin = new HashSet<int>();
            foreach (int vertex in ctx.ShareVertices) if (shares[vertex].Lies && !Hard(vertex)) mesh.OnSkin.Add(vertex);
            // byRing: ring -> the vertices on it, in order of insertion
            var byRingOrder = new List<int>();
            var byRing = new Dictionary<int, List<int>>();
            foreach (int vertex in ctx.ShareVertices)
            {
                int id = shares[vertex].Ring.Id;
                if (!byRing.TryGetValue(id, out List<int> list)) { byRing[id] = list = new List<int>(); byRingOrder.Add(id); }
                list.Add(vertex);
            }
            var laidOf = new double[mesh.Count];
            foreach (int id in byRingOrder)
            {
                List<int> vertices = byRing[id];
                FitRing ring = mesh.Rings[id];
                // (Cloth is drawn round the part: it lies on the skin where the part's section is convex and spans its hollows.)
                var drawn = new List<int>();
                foreach (int vertex in vertices) if (!Hard(vertex)) drawn.Add(vertex);
                var pts = new double[drawn.Count][];
                for (int i = 0; i < drawn.Count; i++)
                {
                    FitShare s = shares[drawn[i]];
                    pts[i] = new[] { D3.Dot(s.Dir, ring.DepthAxis) * s.Radius * s.Share, D3.Dot(s.Dir, ring.WidthAxis) * s.Radius * s.Share };
                }
                double[] spans = SpanOverHollows(pts);
                for (int i = 0; i < drawn.Count; i++) laidOf[drawn[i]] = shares[drawn[i]].Share * spans[i];
                foreach (int vertex in vertices)
                {
                    if (!Hard(vertex)) continue;
                    double sum = 0, weight = 0;
                    foreach (int other in vertices)
                    {
                        double d = mesh.RingA[other] - mesh.RingA[vertex];
                        // (the page's wrapped gap, atan2(sin, cos), worked out only near the span's edge: elsewhere the plain wrap, far from the edge
                        // by more than any rounding, decides the same; the sum below runs in the same order either way)
                        double wrapped = Math.Abs(Math.IEEERemainder(d, 2 * Math.PI));
                        if (wrapped > spec.HardSpan + 1e-6) continue;
                        if (wrapped >= spec.HardSpan - 1e-6)
                        {
                            double gap = Math.Abs(PageMath.Atan2(PageMath.Sin(d), PageMath.Cos(d)));
                            if (gap > spec.HardSpan) continue;
                        }
                        sum += shares[other].Share;
                        weight += 1;
                    }
                    laidOf[vertex] = sum / weight;
                }
            }
            // Then along the piece, ring to ring (LOFT.fit.alongPasses rounds of each point's and its neighbours' in the rings either side).
            var byPieceOrder = new List<int>();
            var byPiece = new Dictionary<int, List<int>>();
            foreach (int id in byRingOrder)
            {
                int piece = mesh.Rings[id].Piece;
                if (!byPiece.TryGetValue(piece, out List<int> list)) { byPiece[piece] = list = new List<int>(); byPieceOrder.Add(piece); }
                list.Add(id);
            }
            var before = new double[mesh.Count];
            foreach (int piece in byPieceOrder)
            {
                List<int> ids = byPiece[piece];
                // list.sort((a, b) => a[0].t - b[0].t): stable
                for (int i = 1; i < ids.Count; i++)
                {
                    int moving = ids[i];
                    int at = i;
                    while (at > 0 && mesh.Rings[ids[at - 1]].T - mesh.Rings[moving].T > 0) { ids[at] = ids[at - 1]; at--; }
                    ids[at] = moving;
                }
                for (int pass = 0; pass < spec.AlongPasses; pass++)
                {
                    // (the pass reads only this piece's rings: only they are copied, not the whole mesh a piece a pass)
                    foreach (int id in ids) foreach (int v in byRing[id]) before[v] = laidOf[v];
                    for (int index = 0; index < ids.Count; index++)
                    {
                        List<int> vertices = byRing[ids[index]];
                        List<int> below = index > 0 ? byRing[ids[index - 1]] : null;
                        List<int> above = index + 1 < ids.Count ? byRing[ids[index + 1]] : null;
                        for (int step = 0; step < vertices.Count; step++)
                        {
                            int vertex = vertices[step];
                            if (LoftRoles.Cinched.Contains(mesh.Colors[vertex])) continue;
                            double sum = 2 * before[vertex];
                            double weight = 2;
                            if (below != null && below.Count == vertices.Count) { sum += before[below[step]]; weight += 1; }
                            if (above != null && above.Count == vertices.Count) { sum += before[above[step]]; weight += 1; }
                            double mean = sum / weight;
                            laidOf[vertex] = Hard(vertex) ? mean : Math.Max(mean, shares[vertex].Share);
                        }
                    }
                }
            }
            // (And the place each is weighted at, the body's surface beneath it, goes out with it.)
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = shares[vertex];
                double laid = Math.Min(s.Most, laidOf[vertex]);
                if (laid == 1) continue;
                D3 center = s.Ring.Center;
                mesh.SetP(vertex, new D3(center.X + s.Dir.X * s.Radius * laid, center.Y + s.Dir.Y * s.Radius * laid, center.Z + s.Dir.Z * s.Radius * laid));
                double under = SkinUnder(s.Radius * laid, s.Thick, vertex, s.Radius / s.Standoff, s.CutSqueeze);
                mesh.SetW(vertex, new D3(center.X + s.Dir.X * under, center.Y + s.Dir.Y * under, center.Z + s.Dir.Z * under));
            }
            Lap("cloth: laid round and along");
            HoldLegsUnderWaist(ctx);
            FitLayers.RaiseCollars(ctx);
            Lap("cloth: legs, collars raised");
            FitLayers.KeepLayersInside(ctx);
            Lap("cloth: layers kept inside");
            FitLayers.TuckCollars(ctx);
            Lap("cloth: collars tucked");
            // (A family body's belly is the model's own: the trunk's skin no piece lies over is found on the pieces themselves, `open`; under
            // armour the skin is left out by the armour's own table, coverage.)
            if (mesh.Base.Family && !armoured) mesh.Base.Open = SkinInTheOpen(ctx, "trunk");
            return ctx;
        }

        /// <summary>loftbody.js spanOverHollows (:4295): how much further out each point of a ring must go to lie on the ring's convex hull.</summary>
        internal static double[] SpanOverHollows(double[][] points)
        {
            int n = points.Length;
            var result = new double[n];
            var sorted = new double[n][];
            Array.Copy(points, sorted, n);
            // [...points].sort((a, b) => a[0] - b[0] || a[1] - b[1]) (stable)
            for (int i = 1; i < n; i++)
            {
                double[] moving = sorted[i];
                int at = i;
                while (at > 0 && Compare(sorted[at - 1], moving) > 0) { sorted[at] = sorted[at - 1]; at--; }
                sorted[at] = moving;
            }
            List<double[]> Half(double[][] list)
            {
                var chain = new List<double[]>();
                foreach (double[] point in list)
                {
                    while (chain.Count >= 2 && Cross(chain[chain.Count - 2], chain[chain.Count - 1], point) <= 0) chain.RemoveAt(chain.Count - 1);
                    chain.Add(point);
                }
                if (chain.Count > 0) chain.RemoveAt(chain.Count - 1);
                return chain;
            }
            List<double[]> first = Half(sorted);
            Array.Reverse(sorted);
            List<double[]> second = Half(sorted);
            var hull = new List<double[]>(first);
            hull.AddRange(second);
            if (hull.Count < 3)
            {
                for (int i = 0; i < n; i++) result[i] = 1;
                return result;
            }
            for (int k = 0; k < n; k++)
            {
                double[] point = points[k];
                double furthest = 1;
                for (int index = 0; index < hull.Count; index++)
                {
                    double[] a = hull[index], b = hull[(index + 1) % hull.Count];
                    double e0 = b[0] - a[0], e1 = b[1] - a[1];
                    double facing = point[0] * e1 - point[1] * e0;
                    if (Math.Abs(facing) < 1e-12) continue;
                    double along = (a[0] * point[1] - a[1] * point[0]) / facing;
                    if (along < -1e-9 || along > 1 + 1e-9) continue;
                    furthest = Math.Max(furthest, (a[0] * e1 - a[1] * e0) / facing);
                }
                result[k] = furthest;
            }
            return result;
        }

        private static int Compare(double[] a, double[] b)
        {
            double d = a[0] - b[0];
            if (d != 0) return d > 0 ? 1 : -1;
            d = a[1] - b[1];
            return d > 0 ? 1 : d < 0 ? -1 : 0;
        }

        private static double Cross(double[] o, double[] a, double[] b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);

        /// <summary>How far a point lies above a ring's own plane (m), up being the way `axis` runs: loftbody.js heightOverRing.</summary>
        internal static double HeightOverRing(in D3 point, FitRing ring, in D3 axis)
        {
            D3 normal = D3.Normalize(D3.Cross(ring.DepthAxis, ring.WidthAxis));
            return D3.Dot(D3.Sub(point, ring.Center), normal) * Sign(D3.Dot(normal, axis));
        }

        /// <summary>
        /// loftbody.js skinInTheOpen (:4361): the base skin of part `name` no piece worn on it lies over (1 a point, else 0): the points not between
        /// the planes of some piece's lowest and highest rings on the part, `tuck` (LOFT.fit) in from each.
        /// </summary>
        private static byte[] SkinInTheOpen(FitContext ctx, string name)
        {
            FitMesh mesh = ctx.Mesh;
            var ends = new Dictionary<int, FitRing[]>();
            var banded = new HashSet<int>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare share = ctx.Shares[vertex];
                if (share.Name != name) continue;
                FitRing ring = share.Ring;
                if (LoftRoles.Band.Contains(mesh.Colors[vertex])) banded.Add(ring.Piece);
                if (!ends.TryGetValue(ring.Piece, out FitRing[] held)) ends[ring.Piece] = held = new[] { ring, ring };
                if (ring.T < held[0].T) held[0] = ring;
                if (ring.T > held[1].T) held[1] = ring;
            }
            // (Unity: a waistband over the trousers it is sewn to is one garment with them: each taken alone, a band 7 cm high had no stretch far enough in from both its edges, and the
            // flank was drawn under it and came through as he turned)
            var garments = new List<FitRing[]>();
            foreach (FitRing[] held in ends.Values) if (held[0] != held[1]) garments.Add(new[] { held[0], held[1] });
            garments.Sort((a, b) => a[0].T.CompareTo(b[0].T));
            for (int i = 1; i < garments.Count; i++)
            {
                if (garments[i][0].T > garments[i - 1][1].T + 0.01) continue;
                if (garments[i][1].T > garments[i - 1][1].T) garments[i - 1][1] = garments[i][1];
                garments.RemoveAt(i--);
            }
            D3 axis = ctx.Frames[name].Axis;
            double tuck = ctx.Spec.Tuck;
            var open = new byte[ctx.Count];
            for (int vertex = ctx.Start; vertex < ctx.Start + ctx.Count; vertex++)
            {
                if (ctx.NameOf[vertex] != name) continue;
                D3 point = mesh.P(vertex);
                bool under = false;
                foreach (FitRing[] held in garments)
                    if (HeightOverRing(point, held[0], axis) >= tuck && HeightOverRing(point, held[1], axis) <= (banded.Contains(held[1].Piece) ? -tuck * BandTuck : -tuck)) { under = true; break; }
                if (under) continue;
                open[vertex - ctx.Start] = 1;
                // (Unity: the skin that is still drawn under the edge of an elastic band is pressed in by it: skin and band bend by their own bones, and it came through the band in spots as he
                // leaned. None at the very edge, so the band sits in the flesh)
                foreach (FitRing[] held in garments)
                {
                    if (!banded.Contains(held[1].Piece)) continue;
                    double deep = -HeightOverRing(point, held[1], axis);
                    if (deep <= 0 || deep > 2 * tuck) continue;
                    D3 off = D3.Sub(point, held[1].Center);
                    off = D3.Sub(off, D3.Scale(axis, D3.Dot(off, axis)));
                    double far = D3.Length(off);
                    if (far > 0.03) mesh.SetP(vertex, D3.Sub(point, D3.Scale(off, BandPress * Math.Min(1, deep / 0.012) / far)));
                    break;
                }
            }
            return open;
        }

        /// <summary>The legs of a garment reach no higher than its waist (loftbody.js holdLegsUnderWaist :4335).</summary>
        private static void HoldLegsUnderWaist(FitContext ctx)
        {
            FitMesh mesh = ctx.Mesh;
            var waists = new Dictionary<string, FitRing>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (s.Name != "trunk") continue;
                string cloth = mesh.Colors[vertex];
                if (!waists.TryGetValue(cloth, out FitRing w) || s.Ring.T > w.T) waists[cloth] = s.Ring;
            }
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (!s.Name.Contains("Thigh") || !waists.TryGetValue(mesh.Colors[vertex], out FitRing waist)) continue;
                D3 normal = D3.Normalize(D3.Cross(waist.DepthAxis, waist.WidthAxis));
                double over = HeightOverRing(mesh.P(vertex), waist, ctx.Trunk.Axis);
                if (over <= 0) continue;
                D3 down = D3.Scale(normal, -over * Sign(D3.Dot(normal, ctx.Trunk.Axis)));
                mesh.SetP(vertex, D3.Add(mesh.P(vertex), down));
                mesh.SetW(vertex, D3.Add(mesh.W(vertex), down));
            }
        }
    }
}
