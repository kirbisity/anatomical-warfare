using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// One point of a decal's layout (loftbody.js decalOn's `layout()`): [up, left] in the piece's frame (or [up, left, lift]: m proud of the cloth,
    /// over the decal's own lift), put on the cloth's outermost face there; or a point in space of its own (<see cref="At"/>), weighted as the cloth at
    /// <see cref="Anchor"/> ([up, left]); or a point in space weighted as the cloth at (<see cref="T"/>, <see cref="Angle"/>) on the rings.
    /// </summary>
    internal sealed class DecalTarget
    {
        /// <summary>[up, left] or [up, left, lift]; null for a point given in space.</summary>
        public double[] Place;
        public D3 At;
        public double[] Anchor;
        public int? Facing;
        public bool OnRings;
        public double T, Angle;

        public static implicit operator DecalTarget(double[] place) => new DecalTarget { Place = place };
    }

    /// <summary>A decal laid on a noted piece (decalOn), kept to be laid again once the piece is fitted to the base body (relayDecals).</summary>
    internal sealed class DecalLaid
    {
        public NotedPiece Piece;
        /// <summary>The layout, read off the mesh being laid (the build's, or the fit's when relaid).</summary>
        public Func<IDecalMesh, DecalTarget[][]> Layout;
        public double Lift;
        public string Role;
        public int Facing;
        public bool Taut;
        public int Start;
        /// <summary>The first of its rows that found its cloth as it was last laid (0: as it should be; -1: none did, and it is not drawn).</summary>
        public int FirstOn;
    }

    /// <summary>A face of a noted piece in its frame, boxed (pieceFace's cache).</summary>
    internal sealed class BoxedTri
    {
        public int Ia, Ib, Ic;
        public double[] A, B, C;
        public double LowUp, LowLeft, HighUp, HighLeft;
    }

    /// <summary>The points and faces a decal reads and writes: the build's mesh as it is lofted, or the fit's once it is fitted.</summary>
    internal interface IDecalMesh
    {
        D3 Point(int vertex);
        int Index(int corner);
        double RingT(int vertex);
        double RingA(int vertex);
        void Move(int vertex, in D3 at, in D3 weighed);
    }

    /// <summary>
    /// Faces laid on a lofted piece of cloth as its own (src/loftbody.js :2469-2670: notedPiece's frame, placeInPiece, inPiece, pieceFace, decalRow,
    /// decalOn, decalsFollow, relayDecals) and the wrapped robe's collar laid with them (wrappedCollarOn :2670).
    /// </summary>
    internal static partial class ArmourLoft
    {
        // COLLAR_LIFT (:2826): a collar band's lift off the cloth, and each band's over the one before
        internal static readonly double[] CollarLift = { 0.0045, 0.002 };

        private sealed class BuildDecalMesh : IDecalMesh
        {
            private readonly ArmourMesh _mesh;
            public BuildDecalMesh(ArmourMesh mesh) { _mesh = mesh; }
            public D3 Point(int vertex) => _mesh.Point(vertex);
            public int Index(int corner) => _mesh.Indices[corner];
            public double RingT(int vertex) => _mesh.RingT.TryGetValue(vertex, out double t) ? t : double.NaN;
            public double RingA(int vertex) => _mesh.RingA.TryGetValue(vertex, out double a) ? a : double.NaN;
            public void Move(int vertex, in D3 at, in D3 weighed)
            {
                _mesh.Positions[vertex * 3] = at.X; _mesh.Positions[vertex * 3 + 1] = at.Y; _mesh.Positions[vertex * 3 + 2] = at.Z;
                _mesh.WeightPositions[vertex * 3] = weighed.X; _mesh.WeightPositions[vertex * 3 + 1] = weighed.Y; _mesh.WeightPositions[vertex * 3 + 2] = weighed.Z;
            }
        }

        internal sealed class FitDecalMesh : IDecalMesh
        {
            private readonly FitMesh _mesh;
            public FitDecalMesh(FitMesh mesh) { _mesh = mesh; }
            public D3 Point(int vertex) => _mesh.P(vertex);
            public int Index(int corner) => _mesh.Indices[corner];
            public double RingT(int vertex) => _mesh.RingT[vertex];
            public double RingA(int vertex) => _mesh.RingA[vertex];
            public void Move(int vertex, in D3 at, in D3 weighed) { _mesh.SetP(vertex, at); _mesh.SetW(vertex, weighed); }
        }

        /// <summary>inPiece (:2483): a point's place in a noted piece's frame: [up, left, ahead] (m).</summary>
        internal static double[] InPiece(NotedPiece piece, in D3 point)
        {
            D3 off = Sub(point, piece.Origin);
            return new[] { D3.Dot(off, piece.Up), D3.Dot(off, piece.Left), D3.Dot(off, piece.Ahead) };
        }

        /// <summary>placeInPiece (:2476): a point of the mesh's place in the piece's frame, kept until the mesh is fitted (relayDecals).</summary>
        private static double[] PlaceInPiece(IDecalMesh mesh, NotedPiece piece, int vertex)
        {
            if (!piece.Seen.TryGetValue(vertex, out double[] place)) piece.Seen[vertex] = place = InPiece(piece, mesh.Point(vertex));
            return place;
        }

        private sealed class DecalFace
        {
            public D3 At, Normal;
            public double T, Angle;
            public (int vertex, double share)[] Host;
        }

        /// <summary>
        /// pieceFace (:2493): where a noted piece's cloth is, seen from the front (`facing` 1) or from behind (-1), at [up, left] in its frame: the outermost
        /// of its faces there as they lie now, the face's normal and where on the rings it is (t, angle), and its own face's points and shares (`host`); null
        /// where the piece is not.
        /// </summary>
        private static DecalFace PieceFace(IDecalMesh mesh, NotedPiece piece, double up, double left, int facing)
        {
            List<BoxedTri> Boxed(int[] range)
            {
                var key = (range[0], range[1]);
                if (piece.Boxes.TryGetValue(key, out List<BoxedTri> list)) return list;
                list = new List<BoxedTri>();
                for (int corner = range[0]; corner < range[1]; corner += 3)
                {
                    int ia = mesh.Index(corner), ib = mesh.Index(corner + 1), ic = mesh.Index(corner + 2);
                    double[] a = PlaceInPiece(mesh, piece, ia), b = PlaceInPiece(mesh, piece, ib), c = PlaceInPiece(mesh, piece, ic);
                    list.Add(new BoxedTri
                    {
                        Ia = ia, Ib = ib, Ic = ic, A = a, B = b, C = c,
                        LowUp = Math.Min(a[0], Math.Min(b[0], c[0])), LowLeft = Math.Min(a[1], Math.Min(b[1], c[1])),
                        HighUp = Math.Max(a[0], Math.Max(b[0], c[0])), HighLeft = Math.Max(a[1], Math.Max(b[1], c[1])),
                    });
                }
                piece.Boxes[key] = list;
                return list;
            }
            (double ahead, int ia, int ib, int ic, double u, double v)? Outermost(int[] range)
            {
                (double ahead, int ia, int ib, int ic, double u, double v)? best = null;
                foreach (BoxedTri tri in Boxed(range))
                {
                    if (up < tri.LowUp - 1e-6 || up > tri.HighUp + 1e-6 || left < tri.LowLeft - 1e-6 || left > tri.HighLeft + 1e-6) continue;
                    double[] a = tri.A, b = tri.B, c = tri.C;
                    double det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1]);
                    if (Math.Abs(det) < 1e-12) continue;
                    double u = ((up - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (left - a[1])) / det;
                    double v = ((b[0] - a[0]) * (left - a[1]) - (up - a[0]) * (b[1] - a[1])) / det;
                    if (u < -1e-6 || v < -1e-6 || u + v > 1 + 1e-6) continue;
                    double ahead = a[2] + u * (b[2] - a[2]) + v * (c[2] - a[2]);
                    if (best == null || ahead * facing > best.Value.ahead * facing) best = (ahead, tri.Ia, tri.Ib, tri.Ic, u, v);
                }
                return best;
            }
            var own = Outermost(new[] { piece.CornerFrom, piece.CornerTo });
            if (own == null) return null;
            var chosen = own.Value;
            foreach (int[] joined in piece.Joined)
            {
                var other = Outermost(joined);
                if (other != null && other.Value.ahead * facing > chosen.ahead * facing) chosen = other.Value;
            }
            (int, double)[] Shares((double ahead, int ia, int ib, int ic, double u, double v) face) =>
                new[] { (face.ia, 1 - face.u - face.v), (face.ib, face.u), (face.ic, face.v) };
            double Mix((double ahead, int ia, int ib, int ic, double u, double v) face, Func<int, double> of)
            {
                double sum = 0;
                foreach (var (vertex, share) in Shares(face)) sum += of(vertex) * share;
                return sum;
            }
            D3 pa = mesh.Point(chosen.ia), pb = mesh.Point(chosen.ib), pc = mesh.Point(chosen.ic);
            D3 normal = D3.Normalize(D3.Cross(Sub(pb, pa), Sub(pc, pa)));
            if (D3.Dot(normal, piece.Ahead) * facing < 0) normal = Scale(normal, -1);
            var o = own.Value;
            return new DecalFace
            {
                At = new D3(Mix(chosen, v => mesh.Point(v).X), Mix(chosen, v => mesh.Point(v).Y), Mix(chosen, v => mesh.Point(v).Z)),
                Normal = normal,
                T = Mix(o, mesh.RingT),
                Angle = PageMath.Atan2(Mix(o, v => PageMath.Sin(mesh.RingA(v))), Mix(o, v => PageMath.Cos(mesh.RingA(v)))),
                Host = Shares(o),
            };
        }

        /// <summary>decalRow (:2546): where each point of one row of a decal goes, or null (off the piece, with nothing of its row on it to stand by).</summary>
        private static DecalFace[] DecalRow(IDecalMesh mesh, NotedPiece piece, DecalTarget[] row, double lift, int facing, bool taut)
        {
            var faces = new DecalFace[row.Length];
            for (int column = 0; column < row.Length; column++)
            {
                DecalTarget target = row[column];
                if (target.Place != null) faces[column] = PieceFace(mesh, piece, target.Place[0], target.Place[1], facing);
                else if (target.Anchor != null) faces[column] = PieceFace(mesh, piece, target.Anchor[0], target.Anchor[1], target.Facing ?? facing);
                else faces[column] = new DecalFace { At = target.At, T = target.T, Angle = target.Angle };
            }
            double AheadOf(DecalFace face) => D3.Dot(Sub(face.At, piece.Origin), piece.Ahead) * facing;
            int foremost = -1;
            if (taut)
                for (int column = 0; column < row.Length; column++)
                    if (faces[column] != null && row[column].Place != null && (foremost < 0 || AheadOf(faces[column]) > AheadOf(faces[foremost]))) foremost = column;
            DecalFace Beside(int column)
            {
                for (int off = 1; off < row.Length; off++)
                    foreach (int other in new[] { column - off, column + off })
                        if (other >= 0 && other < row.Length && faces[other] != null) return faces[other];
                return null;
            }
            var placed = new DecalFace[row.Length];
            for (int column = 0; column < row.Length; column++)
            {
                DecalTarget target = row[column];
                DecalFace face = faces[column] ?? Beside(column);
                if (face == null) continue;
                if (target.Place == null)
                {
                    placed[column] = new DecalFace { At = target.At, T = face.T, Angle = face.Angle, Host = face.Host };
                    continue;
                }
                double proud = lift + (target.Place.Length > 2 ? target.Place[2] : 0);
                DecalFace from = foremost >= 0 && Math.Abs(target.Place[1]) > Math.Abs(row[foremost].Place[1]) ? faces[foremost] : faces[column] != null ? null : face;
                if (from == null)
                {
                    placed[column] = new DecalFace { At = Add(face.At, Scale(face.Normal, proud)), T = face.T, Angle = face.Angle, Host = face.Host };
                    continue;
                }
                double[] at = InPiece(piece, from.At);
                D3 flat = Add(from.At, Add(Scale(piece.Up, target.Place[0] - at[0]), Scale(piece.Left, target.Place[1] - at[1])));
                placed[column] = new DecalFace { At = Add(flat, Scale(piece.Ahead, facing * proud)), T = face.T, Angle = face.Angle, Host = face.Host };
            }
            return placed;
        }

        /// <summary>(Unity) Told of a decal that has no place on its cloth and is left off, once a role and way of lying; the workers' too. (The viewer writes it in its log: Render/DecalsSaid.cs.)</summary>
        internal static Action<string> Say;
        private static readonly HashSet<string> Said = new HashSet<string>();

        private static void LeftOff(DecalLaid decal)
        {
            string what = "[loft] a decal (" + decal.Role + (decal.Facing < 0 ? ", behind" : "") + ") has no place on its cloth and is left off";
            lock (Said) if (!Said.Add(what)) return;
            Say?.Invoke(what);
        }

        /// <summary>
        /// Lay a decal's points (decalOn's `lay`): pushed as new points (`fresh`) or moved where they are. A row off the piece stands by the nearest row before it that is on it, those before the
        /// first by that one. False where none of it is on the piece: nothing is pushed then, and what was laid before is drawn together into one point of the cloth, where nothing of it is seen.
        /// </summary>
        private static bool LayDecal(IDecalMesh view, ArmourMesh fresh, DecalLaid decal, string role, BonesFunc bones, int stiffFrom, Dictionary<int, (int, double)[]> hosts)
        {
            NotedPiece piece = decal.Piece;
            int vertex = decal.Start;
            DecalTarget[][] grid = decal.Layout(view);
            var rows = new DecalFace[grid.Length][];
            for (int index = 0; index < grid.Length; index++) rows[index] = DecalRow(view, piece, grid[index], decal.Lift, decal.Facing, decal.Taut);
            decal.FirstOn = Array.FindIndex(rows, row => Array.Exists(row, point => point != null));
            if (decal.FirstOn < 0)
            {
                LeftOff(decal);
                if (fresh != null) return false;
                // (its points are in the mesh: on the cloth's own first point they have no breadth)
                D3 at = view.Point(piece.From);
                foreach (DecalTarget[] row in grid) foreach (DecalTarget _ in row) { hosts[vertex] = new[] { (piece.From, 1.0) }; view.Move(vertex++, at, at); }
                return false;
            }
            DecalFace last = Array.Find(rows[decal.FirstOn], point => point != null);
            for (int index = 0; index < grid.Length; index++)
                foreach (DecalFace point in rows[index])
                {
                    DecalFace use = point ?? last;
                    last = use;
                    if (use.Host != null) hosts[vertex] = use.Host;
                    ArmourRing ring = RingAt(piece.Rings, PlaceAt(piece.Rings, use.T));
                    D3 weighed = OnRing(ring, use.Angle, 1);
                    if (fresh != null)
                    {
                        fresh.Push(use.At);
                        fresh.PushWeight(weighed);
                        fresh.Colors.Add(role);
                        double place = PlaceAt(piece.Rings, use.T);
                        fresh.Bones.Add(bones(piece.Rings[(int)Js.Round(Math.Max(0, Math.Min(piece.Rings.Count - 1, place)))], PageMath.Cos(use.Angle)));
                        fresh.Stiff.Add(index >= stiffFrom || stiffFrom == int.MaxValue ? BodyAt(fresh, ring, use.Angle) : 0);
                        fresh.GridRing[vertex] = piece.Rings[0];
                    }
                    else view.Move(vertex, use.At, weighed);
                    vertex++;
                }
            return true;
        }

        /// <summary>
        /// decalOn (:2583): faces laid on a lofted piece of cloth as its own, from the front (`facing` 1) or from behind (-1); laid as the piece is lofted
        /// and laid again once it is fitted to a base body (relayDecals). `taut`: drawn tight, flat on from where each row stands foremost. `stiffFrom`:
        /// only its rows from this one on are of the stiff body being built (`mesh.body`).
        /// </summary>
        internal static void DecalOn(ArmourMesh mesh, NotedPiece piece, Func<IDecalMesh, DecalTarget[][]> layout, double lift, string role, BonesFunc bones, int facing = 1, bool taut = false,
            int stiffFrom = int.MaxValue, Func<double[], double[]> uv = null, double loose = 0)
        {
            var decal = new DecalLaid { Piece = piece, Layout = layout, Lift = lift, Facing = facing, Taut = taut, Start = mesh.Count, Role = role };
            var view = new BuildDecalMesh(mesh);
            DecalTarget[][] grid = layout(view);
            if (!LayDecal(view, mesh, decal, role, bones, stiffFrom, mesh.DecalHosts)) return;
            mesh.DecalPieces.Add(piece);
            // (`loose`: the least it hangs, 0..1, however close the cloth under it lies: a fold standing well off it; `uv`: each point's texture
            // coordinates from its place in the layout)
            int flat = decal.Start;
            foreach (DecalTarget[] row in grid)
                foreach (DecalTarget target in row)
                {
                    if (loose != 0) mesh.DecalLoose[flat] = loose * Math.Min(1, (target.Place != null && target.Place.Length > 2 ? target.Place[2] : 0) / L("hood.out"));
                    if (uv != null && target.Place != null) mesh.Uvs[flat] = uv(target.Place);
                    flat++;
                }
            int columns = grid[0].Length;
            int start = decal.Start;
            int At(int row, int column) => start + row * columns + column;
            // (wound to face the way they are seen from; `facing` 0: by the piece's line, its upper side)
            D3 toward = facing != 0 ? Scale(piece.Ahead, facing) : piece.Up;
            for (int row = 0; row < grid.Length - 1; row++)
                for (int column = 0; column < columns - 1; column++)
                {
                    int a = At(row, column), b = At(row, column + 1), c = At(row + 1, column + 1), d = At(row + 1, column);
                    D3 normal = D3.Cross(Sub(mesh.Point(b), mesh.Point(a)), Sub(mesh.Point(d), mesh.Point(a)));
                    if (D3.Dot(normal, toward) < 0) { mesh.Indices.Add(a); mesh.Indices.Add(c); mesh.Indices.Add(b); mesh.Indices.Add(a); mesh.Indices.Add(d); mesh.Indices.Add(c); }
                    else { mesh.Indices.Add(a); mesh.Indices.Add(b); mesh.Indices.Add(c); mesh.Indices.Add(a); mesh.Indices.Add(c); mesh.Indices.Add(d); }
                }
            mesh.Decals.Add(decal);
        }

        /// <summary>relayDecals (:2658): the faces laid on cloth laid again on it as it lies now, once it is fitted to a base body.</summary>
        internal static void RelayDecals(FitMesh mesh)
        {
            if (mesh.Decals == null || mesh.Decals.Count == 0) return;
            foreach (NotedPiece piece in mesh.DecalPieces) { piece.Seen.Clear(); piece.Boxes.Clear(); }
            var view = new FitDecalMesh(mesh);
            foreach (DecalLaid decal in mesh.Decals) LayDecal(view, null, decal, null, null, int.MaxValue, mesh.DecalHosts);
        }

        /// <summary>
        /// decalsFollow (:2639): what is laid on cloth is skinned as the cloth under it, each point the weights of its face's three points by their shares
        /// (the four heaviest bones of the blend), and hangs as loose as they do (`sway`; not a stiff body's point). `used`: the points' new numbers once
        /// the covered skin is left out (-1: gone), or null.
        /// </summary>
        internal static void DecalsFollow(FitMesh mesh, int[] used, int[] skinIndex, float[] skinWeight, float[] sway, int[] stiff)
        {
            if (mesh.DecalHosts == null) return;
            foreach (KeyValuePair<int, (int vertex, double share)[]> entry in mesh.DecalHosts)
            {
                int vertex = used != null ? used[entry.Key] : entry.Key;
                if (vertex < 0) continue;
                var host = new (int vertex, double share)[entry.Value.Length];
                bool whole = true;
                for (int k = 0; k < host.Length; k++)
                {
                    int other = used != null ? used[entry.Value[k].vertex] : entry.Value[k].vertex;
                    if (other < 0) { whole = false; break; }
                    host[k] = (other, entry.Value[k].share);
                }
                if (!whole) continue;
                var blend = new List<(int bone, double weight)>();
                foreach (var (other, share) in host)
                    for (int slot = 0; slot < 4; slot++)
                    {
                        double weight = skinWeight[other * 4 + slot] * share;
                        if (!(weight > 0)) continue;
                        int bone = skinIndex[other * 4 + slot];
                        int at = blend.FindIndex(b => b.bone == bone);
                        if (at < 0) blend.Add((bone, weight));
                        else blend[at] = (bone, blend[at].weight + weight);
                    }
                var top = blend.OrderByDescending(b => b.weight).Take(4).ToList();
                double total = 0;
                foreach (var b in top) total += b.weight;
                if (!(total > 0)) continue;
                for (int slot = 0; slot < 4; slot++)
                {
                    skinIndex[vertex * 4 + slot] = slot < top.Count ? top[slot].bone : 0;
                    skinWeight[vertex * 4 + slot] = slot < top.Count ? (float)(top[slot].weight / total) : 0;
                }
                if (sway != null && stiff[vertex] == 0)
                {
                    double sum = 0;
                    foreach (var (other, share) in host) sum += Math.Max(0, sway[other]) * share;
                    double least = mesh.DecalLoose != null && mesh.DecalLoose.TryGetValue(entry.Key, out double loose) ? loose : 0;
                    sway[vertex] = (float)Math.Max(least, sum);
                }
            }
        }

        /// <summary>pieceTopEdge (:2829): a noted piece's top edge in front as it lies now: its height at `left`, between the points of its last ring.</summary>
        internal static Func<double, double> PieceTopEdge(IDecalMesh mesh, NotedPiece piece)
        {
            double topT = piece.Rings[piece.Rings.Count - 1].T;
            var points = new List<double[]>();
            for (int vertex = piece.From; vertex < piece.To; vertex++)
                if (mesh.RingT(vertex) == topT && PageMath.Cos(mesh.RingA(vertex)) > 0.1) points.Add(PlaceInPiece(mesh, piece, vertex));
            points.Sort((a, b) => a[1].CompareTo(b[1]));
            return left =>
            {
                int next = Math.Max(1, points.FindIndex(p => p[1] >= left));
                double[] a = points[next - 1], b = points[next];
                double span = b[1] - a[1];
                return a[0] + (b[0] - a[0]) * Math.Max(0, Math.Min(1, (left - a[1]) / (span == 0 ? 1 : span)));
            };
        }

        /// <summary>
        /// decalUv (:2848): a decal's texture coordinates by its place in the layout [up, left] (m): a drawn tile's (DETAIL_ARMOUR, repeating), else its role's
        /// cloth's cell in the cloth atlas, the weave at its own size; null where neither is drawn.
        /// </summary>
        internal static Func<double[], double[]> DecalUv(ArmourMesh mesh, string role, string drawn = null)
        {
            if (mesh.ClothOf == null) return null;
            if (drawn != null)
            {
                double band = ArmourDetail.DetailArmour(drawn).Get("band").AsNumber();
                double[] size = DetailMaps.TileSize(drawn);
                return place => new[] { band + place[1] / size[0], place[0] / size[1] };
            }
            string material = mesh.ClothOf(role);
            if (material == null || !DetailMaps.ClothFamilyOf(material, out int cell, out double metres, out double scale)) return null;
            double tile = metres * scale;
            // (half a band in, so a point either side of the middle stays in its cell: the atlas reads fract())
            double u0 = -DetailMaps.ClothBand * (1 + (cell % DetailMaps.ClothGrid)) + DetailMaps.ClothBand / 2, v0 = DetailMaps.ClothBand * Math.Floor(cell / (double)DetailMaps.ClothGrid) + DetailMaps.ClothBand / 2;
            return place => new[] { u0 + place[1] / tile, v0 + place[0] / tile };
        }

        /// <summary>buttonLayout (:2864): a round button as a decal's layout at [up, left], `radius` (m), domed `dome` (m) at its middle.</summary>
        internal static Func<IDecalMesh, DecalTarget[][]> ButtonLayout(double up, double left, double radius, double dome) => _ =>
        {
            double[] reaches = { 0, 0.55, 1 };
            var grid = new DecalTarget[3][];
            for (int r = 0; r < 3; r++)
            {
                grid[r] = new DecalTarget[11];
                for (int step = 0; step < 11; step++)
                {
                    double turn = (step / 10.0) * Math.PI * 2;
                    grid[r][step] = new[] { up + reaches[r] * radius * PageMath.Sin(turn), left + reaches[r] * radius * PageMath.Cos(turn), dome * (1 - reaches[r] * reaches[r]) };
                }
            }
            return grid;
        };

        /// <summary>stripLayout (:2872): a flat strip as a decal's layout, from [up, left] `a` to `b`, `wide` (m) across, standing `rise` (m) proud along its middle.</summary>
        internal static Func<IDecalMesh, DecalTarget[][]> StripLayout(double[] a, double[] b, double wide, double rise = 0, int rows = 6) => _ =>
        {
            double length = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));
            if (length == 0) length = 1;
            double nu = -(b[1] - a[1]) / length, nl = (b[0] - a[0]) / length;
            var grid = new DecalTarget[rows + 1][];
            for (int row = 0; row <= rows; row++)
            {
                grid[row] = new DecalTarget[3];
                for (int k = 0; k < 3; k++)
                {
                    int across = k - 1;
                    double share = row / (double)rows;
                    grid[row][k] = new[] { a[0] + (b[0] - a[0]) * share + nu * across * wide * 0.5, a[1] + (b[1] - a[1]) * share + nl * across * wide * 0.5, rise * (1 - Math.Abs(across)) };
                }
            }
            return grid;
        };

        /// <summary>
        /// wrappedCollarOn (:2670): a wrapped robe's front (a kosode's, a gi's: TOPS `collar`): the two collar bands from the neck's sides down across the
        /// breast, the wearer's left over the right, and inside them the under-robe (`inner`): its own collar edges showing, its cloth closing the opening
        /// to the neck. (Left over right: the living are dressed so; Dalby, Kimono: Fashioning Culture, 1993.)
        /// </summary>
        internal static void WrappedCollarOn(ArmourMesh mesh, NotedPiece piece, DressValue spec, double neckR, string role, string inner, BonesFunc bones)
        {
            double wide = spec.Get("wide").Number, side = spec.Get("side").Number, cross = spec.Get("cross").Number, foot = spec.Get("foot").Number, under = spec.Get("under").Number;
            ArmourRings rings = piece.Rings;
            double Height(double t) => InPiece(piece, RingAt(rings, PlaceAt(rings, t)).Center)[0];
            // (the robe's top edge in front as it lies now: its height at `left`, between the points of its last ring; read on the mesh being laid,
            // the build's or, relaid, the fit's)
            Func<double, double> Edge(IDecalMesh current) => PieceTopEdge(current, piece);
            double reach = side * neckR;
            double crossAt = Height(cross), footAt = Height(foot);
            const int steps = 26;
            Func<IDecalMesh, DecalTarget[][]> Band(int hand, Func<double, double> to, double shift, int columns = 4) => current =>
            {
                double top, slope, shows, from;
                void Head(double high)
                {
                    top = high - 0.004;
                    slope = reach / (top - crossAt);
                    double level = wide / PageMath.Cos(PageMath.Atan(slope));
                    // (Unity: the under-robe's edge only as wide as shows, and a finger's breadth under the robe's own band: the bands lie 2 mm apart, and as he moved the whole width
                    // of it came through the robe in ragged patches)
                    shows = shift > 0 ? Math.Min(level, (shift + 0.006) * level / wide) : level;
                    from = hand > 0 ? -level / 2 : level / 2 - shows;
                }
                double head = Edge(current)(hand * reach);
                Head(head);
                // (Unity: a band begins no higher than the robe does where the band is. At the side of a neck the edge climbs steeply and back over itself, and on a slender one's (BodyForm) it stands
                // centimetres higher at `reach` than a finger's breadth inside it, where the under-robe's edge lies: that began in the air, with no cloth under any of its first row.)
                bool OnCloth()
                {
                    for (int column = 0; column <= columns; column++)
                        if (PieceFace(current, piece, top, hand * (reach - shift) + from + (column / (double)columns) * shows, 1) != null) return true;
                    return false;
                }
                for (double down = 0.002; !OnCloth() && head - down - 0.004 > crossAt + 0.05; down += 0.002) Head(head - down);
                var grid = new DecalTarget[steps + 1][];
                for (int step = 0; step <= steps; step++)
                {
                    double up = top + ((to(slope) - top) * step) / steps;
                    grid[step] = new DecalTarget[columns + 1];
                    for (int column = 0; column <= columns; column++) grid[step][column] = new[] { up, hand * (slope * (up - crossAt) - shift) + from + (column / (double)columns) * shows };
                }
                return grid;
            };
            DecalTarget[][] Opening(IDecalMesh current)
            {
                Func<double, double> top = Edge(current);
                double slope = reach / (top(reach) - crossAt);
                const int rows = 10;
                double[] shares = { -1, -0.66, -0.33, 0, 0.33, 0.66, 1 };
                var grid = new DecalTarget[rows + 1][];
                for (int row = 0; row <= rows; row++)
                {
                    grid[row] = new DecalTarget[shares.Length];
                    for (int k = 0; k < shares.Length; k++)
                    {
                        double share = shares[k];
                        double low = crossAt;
                        double left = share * reach;
                        double high = top(left) - 0.001;
                        double up = low + ((high - low) * row) / rows;
                        grid[row][k] = new[] { up, share * Math.Max(0.006, Math.Min(reach, slope * (up - crossAt) - wide * 0.5 + 0.004)) };
                    }
                }
                return grid;
            }
            DecalOn(mesh, piece, Opening, CollarLift[0], inner, bones);
            // (the under-robe's edges, then the robe's own: the right first, the left over it; each band that passes under another ends where the upper
            // one first covers its whole width)
            DecalOn(mesh, piece, Band(-1, slope => crossAt + under / (2 * slope) + 0.004, under), CollarLift[0] + CollarLift[1] * 1, inner, bones);
            DecalOn(mesh, piece, Band(1, slope => crossAt + under / (2 * slope) + 0.004, under), CollarLift[0] + CollarLift[1] * 2, inner, bones);
            DecalOn(mesh, piece, Band(-1, _ => crossAt + 0.003, 0), CollarLift[0] + CollarLift[1] * 3 + 0.003, role, bones);
            DecalOn(mesh, piece, Band(1, _ => footAt, 0), CollarLift[0] + CollarLift[1] * 4 + 0.003, role, bones);
        }
    }
}
