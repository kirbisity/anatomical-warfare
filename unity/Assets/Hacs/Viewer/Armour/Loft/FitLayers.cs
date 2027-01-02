using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The collars and layers stages of fitClothToBase (loftbody.js :4236-4842): raiseCollars (:4390), keepLayersInside (:4555) and tuckCollars
    /// (:4236). What is worn beneath stays beneath: skin under the clothes, a shirt under the coat, the trousers under the shin guards.
    /// </summary>
    public static class FitLayers
    {
        private sealed class Place
        {
            public double T, R, Angle;
            public D3 Out;
            public int Vertex;
        }

        private static Place PlaceOnTrunk(FitFrame trunk, in D3 p)
        {
            D3 rel = D3.Sub(p, trunk.Part.A);
            double t = D3.Dot(rel, trunk.Axis) / trunk.Length;
            D3 outward = D3.Sub(rel, D3.Scale(trunk.Axis, t * trunk.Length));
            return new Place { T = t, Out = outward, R = D3.Length(outward), Angle = PageMath.Atan2(D3.Dot(outward, trunk.WidthAxis), D3.Dot(outward, trunk.DepthAxis)) };
        }

        // ================================================================================================================ raiseCollars

        /// <summary>(Unity) The crowd's neckline read within the skin's faces too (<c>-hacsCrowdNeckPoints</c>: off its points only, as before).</summary>
        public static bool CrowdNeckline = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdNeckPoints") < 0;
        /// <summary>How far apart (m) the crowd's skin is read within a face for the neckline: a sector of the neck's root is about as wide.</summary>
        private const double NecklineApart = 0.01;

        /// <summary>Every trunk piece reaching the trunk's top follows the base skin up to the neckline all round (LOFT.collar).</summary>
        public static void RaiseCollars(FitContext ctx)
        {
            FitMesh mesh = ctx.Mesh;
            FitSpec spec = ctx.Spec;
            FitFrame trunk = ctx.Trunk;
            if (trunk == null) return;
            int start = ctx.Start, count = ctx.Count, sectors = spec.CollarSectors;
            double neckFoot = ctx.Frames.TryGetValue("neck", out FitFrame neck) ? Math.Max(ctx.Parts.Depth(neck.Part, 0), ctx.Parts.Width(neck.Part, 0)) * spec.CollarNeckShare : 0;
            int SectorOf(double angle) => (((int)Math.Floor((((angle / (Math.PI * 2)) % 1 + 1) % 1) * sectors) % sectors) + sectors) % sectors;
            var highest = new Place[sectors];
            var skinPlaces = new List<Place>();
            for (int vertex = start; vertex < start + count; vertex++)
            {
                string name = ctx.NameOf[vertex];
                if (name != "trunk" && name != "neck") continue;
                string flesh = mesh.Base.ArmFlesh[vertex - start];
                if (flesh != null && flesh != "trunk") continue;
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                place.Vertex = vertex;
                skinPlaces.Add(place);
                // (The trunk's own skin: the neck leans forward out of the trunk, and its sides beside the front lie out past the neck's foot up to the jaw.)
                if (place.R < neckFoot || name != "trunk") continue;
                int sector = SectorOf(place.Angle);
                if (highest[sector] == null || place.T > highest[sector].T) highest[sector] = place;
            }
            // (Unity, the crowd) The neckline is read off the skin's points, a sector of 7.5 degrees at a time. The crowd's base mesh has a fifth of the points:
            // most sectors hold none of the neck's root, the throat's fell to the breast under it (7 cm low in front, 4 at the side), and the coat's neck
            // stood open round a bare shoulder in torn triangles. There the skin is read within its faces too, a centimetre apart.
            var within = new List<Place>();
            if (ctx.Coarse && CrowdNeckline)
                for (int index = mesh.Base.TrianglesFrom; index < mesh.Base.TrianglesTo; index += 3)
                {
                    int c0 = mesh.Indices[index], c1 = mesh.Indices[index + 1], c2 = mesh.Indices[index + 2];
                    bool Skin(int v)
                    {
                        if (v < start || v >= start + count) return false;
                        string name = ctx.NameOf[v];
                        if (name != "trunk" && name != "neck") return false;
                        string flesh = mesh.Base.ArmFlesh[v - start];
                        return flesh == null || flesh == "trunk";
                    }
                    if (!Skin(c0) || !Skin(c1) || !Skin(c2)) continue;
                    D3 p0 = mesh.P(c0), p1 = mesh.P(c1), p2 = mesh.P(c2);
                    double longest = Math.Max(Math.Max(D3.Length(D3.Sub(p0, p1)), D3.Length(D3.Sub(p1, p2))), D3.Length(D3.Sub(p2, p0)));
                    int n = (int)Math.Min(8, Math.Ceiling(longest / NecklineApart));
                    if (n < 2) continue;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n - i; j++)
                        {
                            if ((i == 0 || i == n) && (j == 0 || j == n - i) && (i + j == 0 || i + j == n)) continue;
                            double u = (double)i / n, v = (double)j / n, w = 1 - u - v;
                            Place place = PlaceOnTrunk(trunk, new D3(p0.X * w + p1.X * u + p2.X * v, p0.Y * w + p1.Y * u + p2.Y * v, p0.Z * w + p1.Z * u + p2.Z * v));
                            // (it is of the part its nearest corner is)
                            place.Vertex = w >= u && w >= v ? c0 : u >= v ? c1 : c2;
                            within.Add(place);
                            if (place.R < neckFoot || ctx.NameOf[place.Vertex] != "trunk") continue;
                            int sector = SectorOf(place.Angle);
                            if (highest[sector] == null || place.T > highest[sector].T) highest[sector] = place;
                        }
                }
            var tops = new Place[sectors];
            for (int sector = 0; sector < sectors; sector++)
            {
                Place top = null;
                for (int k = -spec.CollarSpread; k <= spec.CollarSpread; k++)
                {
                    Place found = highest[(sector + k + sectors) % sectors];
                    if (found != null && (top == null || found.T > top.T)) top = found;
                }
                tops[sector] = top;
            }
            // (No dip between two higher sectors within `bridge` of each other.)
            var bridged = new Place[sectors];
            for (int sector = 0; sector < sectors; sector++)
            {
                Place best = tops[sector];
                for (int before = 1; before < spec.CollarBridge; before++)
                    for (int after = 1; before + after <= spec.CollarBridge; after++)
                    {
                        Place low = tops[(sector - before + sectors) % sectors], high = tops[(sector + after) % sectors];
                        if (low == null || high == null) continue;
                        double share = (double)before / (before + after);
                        double t = low.T + (high.T - low.T) * share;
                        if (best == null || t > best.T) best = new Place { T = t, R = low.R + (high.R - low.R) * share };
                    }
                bridged[sector] = best;
            }
            Place TopOf(int sector) => bridged[((sector % sectors) + sectors) % sectors];
            // In front the neckline is the trunk's own skin's highest, the neck's foot at the throat, by sector.
            var throat = new Place[sectors];
            foreach (List<Place> places in new[] { skinPlaces, within })
                foreach (Place place in places)
                {
                    if (ctx.NameOf[place.Vertex] != "trunk") continue;
                    int sector = SectorOf(place.Angle);
                    if (throat[sector] == null || place.T > throat[sector].T) throat[sector] = place;
                }
            Place ThroatOf(int sector)
            {
                Place top = null;
                for (int k = -spec.CollarSpread; k <= spec.CollarSpread; k++)
                {
                    Place found = throat[(((sector + k) % sectors) + sectors) % sectors];
                    if (found != null && (top == null || found.T > top.T)) top = found;
                }
                return top;
            }
            // The skin's own surface up the trapezius (for the ring below the top: `follow`).
            var skinBy = new List<Place>[sectors];
            for (int i = 0; i < sectors; i++) skinBy[i] = new List<Place>();
            foreach (Place place in skinPlaces) skinBy[SectorOf(place.Angle)].Add(place);
            foreach (Place place in within) skinBy[SectorOf(place.Angle)].Add(place);
            double SkinOut(double angle, double t, out bool found)
            {
                double most = 0;
                found = false;
                for (int k = -spec.CollarSpread; k <= spec.CollarSpread; k++)
                    foreach (Place place in skinBy[(SectorOf(angle) + k + sectors) % sectors])
                        if (Math.Abs(place.T - t) * trunk.Length < spec.CollarAlong && (!found || place.R > most)) { most = place.R; found = true; }
                return most;
            }
            // Each closed coat's top ring and the ring below it.
            var ringsOf = new Dictionary<int, SortedSet<double>>();
            var ringsOfOrder = new List<int>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (s.Name != "trunk") continue;
                if (!ringsOf.TryGetValue(s.Ring.Piece, out SortedSet<double> set)) { ringsOf[s.Ring.Piece] = set = new SortedSet<double>(); ringsOfOrder.Add(s.Ring.Piece); }
                set.Add(s.Ring.T);
            }
            var nextBelow = new Dictionary<int, double>();
            foreach (int piece in ringsOfOrder)
            {
                double most = double.NegativeInfinity;
                foreach (double t in ringsOf[piece]) if (t < ctx.PieceTop[piece]) most = Math.Max(most, t);
                nextBelow[piece] = most;
            }
            var moves = new List<(int vertex, D3 point)>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                FitRing ring = s.Ring;
                if (s.Name != "trunk" || ctx.PieceTop[ring.Piece] < spec.ClosedTopTrunk) continue;
                bool top = ring.T >= ctx.PieceTop[ring.Piece];
                if (!top && ring.T != nextBelow[ring.Piece]) continue;
                // (Not cloth under a cuirass that reaches as high, `ribPieces`.)
                if (!ctx.RibPieces.Contains(ring.Piece))
                {
                    bool higher = false;
                    foreach (int piece in ctx.RibPieces) if (ctx.PieceTop[piece] >= ctx.PieceTop[ring.Piece]) { higher = true; break; }
                    if (higher) continue;
                }
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                bool front = Math.Abs(place.Angle) < spec.CollarFrom;
                double at = (((place.Angle / (Math.PI * 2)) % 1 + 1) % 1) * sectors - 0.5;
                double share = at - Math.Floor(at);
                int floorAt = (int)Math.Floor(at);
                Place low = front ? ThroatOf(floorAt) : TopOf(floorAt);
                Place high = front ? ThroatOf(floorAt + 1) : TopOf(floorAt + 1);
                if (low == null && high == null) continue;
                Place lowOr = low ?? high, highOr = high ?? low;
                double highestT = lowOr.T * (1 - share) + highOr.T * share;
                if (highestT <= place.T) continue;
                D3 dir = D3.Scale(place.Out, 1 / (place.R == 0 ? 1 : place.R));
                double t2 = highestT;
                double reach = lowOr.R * (1 - share) + highOr.R * share + spec.CollarStandoff * s.Standoff;
                if (!top)
                {
                    // The ring below the top goes `follow` of the way up to it, out to the skin there.
                    t2 = place.T + (highestT - place.T) * spec.CollarFollow;
                    double skin = SkinOut(place.Angle, t2, out bool skinFound);
                    if (!skinFound) continue;
                    reach = Math.Max(skin + spec.CollarStandoff * s.Standoff, place.R);
                }
                moves.Add((vertex, D3.Add(D3.Add(trunk.Part.A, D3.Scale(trunk.Axis, t2 * trunk.Length)), D3.Scale(dir, reach))));
            }
            foreach (var (vertex, point) in moves) mesh.SetP(vertex, point);
            if (ctx.Coarse && CrowdNeckline) Inside(ctx, trunk);
            // The skin above the coats' top edge as it now runs, by sector: no coat covers it, so it is not left out with the trunk's top.
            var coatTop = new double?[sectors];
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (s.Name != "trunk" || ctx.PieceTop[s.Ring.Piece] < spec.ClosedTopTrunk || s.Ring.T < ctx.PieceTop[s.Ring.Piece]) continue;
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                int sector = SectorOf(place.Angle);
                if (coatTop[sector] == null || place.T > coatTop[sector]) coatTop[sector] = place.T;
            }
            bool any = false;
            foreach (double? top in coatTop) if (top != null) any = true;
            if (!any) return;
            mesh.CollarBare = new HashSet<int>();
            foreach (Place place in skinPlaces)
            {
                double? top = null;
                for (int k = -spec.CollarSpread; k <= spec.CollarSpread; k++)
                {
                    double? found = coatTop[(SectorOf(place.Angle) + k + sectors) % sectors];
                    if (found != null && (top == null || found > top)) top = found;
                }
                if (top != null && (place.T - top.Value) * trunk.Length > spec.CollarAlong) mesh.CollarBare.Add(place.Vertex);
            }
            // And the skin more than `along` below that edge (`mesh.collarUnder`), the lower of the nearest top points either way round.
            double NearestTop(int sector, int way)
            {
                for (int step = 0; step < sectors; step++)
                {
                    double? found = coatTop[(((sector + way * step) % sectors) + sectors) % sectors];
                    if (found != null) return found.Value;
                }
                return 0; // (null in the JS: Math.min then reads it as 0; never met, a coat top exists)
            }
            mesh.CollarUnder = new HashSet<int>();
            foreach (Place place in skinPlaces)
            {
                double top = Math.Min(NearestTop(SectorOf(place.Angle), 1), NearestTop(SectorOf(place.Angle), -1));
                if ((top - place.T) * trunk.Length > spec.CollarAlong) mesh.CollarUnder.Add(place.Vertex);
            }
        }

        /// <summary>
        /// (Unity, the crowd) The coat's neckline runs close round the neck. Its points come a hand apart; those that stood high enough already had stayed where the coat was lofted, as far out as
        /// the shoulder on a stout man, beside others drawn up to the neck: a jagged mouth with the slope of the shoulder swelling through it. Each comes in to the neck's own side, no lower
        /// than the skin there, and what of his shoulders still stands over the line between two of them is drawn in to just within it, under the cloth.
        /// </summary>
        private static void Inside(FitContext ctx, FitFrame trunk)
        {
            const double gap = 0.004, above = 0.045, below = 0.05, widest = 1.3, off = 0.009, beside = 0.35, furthest = 0.21, widestNeck = 0.098;
            FitMesh mesh = ctx.Mesh;
            double length = trunk.Length;
            var skin = new List<(Place At, bool Neck, bool Arm)>();
            for (int vertex = ctx.Start; vertex < ctx.Start + ctx.Count; vertex++)
            {
                string name = ctx.NameOf[vertex];
                if (name != "trunk" && name != "neck") continue;
                string flesh = mesh.Base.ArmFlesh[vertex - ctx.Start];
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                place.Vertex = vertex;
                skin.Add((place, name == "neck" && flesh == null, flesh != null && flesh != "trunk"));
            }
            var rings = new Dictionary<int, List<Place>>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (s.Name != "trunk" || ctx.PieceTop[s.Ring.Piece] < ctx.Spec.ClosedTopTrunk || s.Ring.T < ctx.PieceTop[s.Ring.Piece] || ctx.RibPieces.Contains(s.Ring.Piece)) continue;
                if (!rings.TryGetValue(s.Ring.Piece, out List<Place> ring)) rings[s.Ring.Piece] = ring = new List<Place>();
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                place.Vertex = vertex;
                ring.Add(place);
            }
            double Apart(double a, double b) => Math.Abs(a - b - 2 * Math.PI * Math.Round((a - b) / (2 * Math.PI)));
            foreach (List<Place> ring in rings.Values)
            {
                ring.Sort((a, b) => a.Angle.CompareTo(b.Angle));
                var rises = new double[ring.Count];
                var comes = new double[ring.Count];
                for (int i = 0; i < ring.Count; i++)
                {
                    Place point = ring[i];
                    rises[i] = point.T;
                    comes[i] = point.R;
                    // (the neck a little over the edge: at it, the slope of a stout man's shoulder counts as his neck)
                    double neck = 0;
                    foreach ((Place at, bool isNeck, bool _) in skin)
                    {
                        double over = (at.T - point.T) * length;
                        if (isNeck && over > 0.012 && over < 0.045 && Apart(at.Angle, point.Angle) < beside) neck = Math.Max(neck, at.R);
                    }
                    double to = Math.Min(widestNeck, neck + off + ctx.Spec.CollarStandoff * ctx.Shares[point.Vertex].Standoff);
                    if (neck <= 0 || to >= point.R) continue;
                    comes[i] = to;
                    if (Math.Abs(point.Angle) < ctx.Spec.CollarFrom) continue;
                    foreach ((Place at, bool _, bool arm) in skin)
                        if (!arm && at.R > to - 0.012 && at.R < to + 0.015 && Apart(at.Angle, point.Angle) < beside) rises[i] = Math.Max(rises[i], Math.Min(at.T, point.T + 0.025 / length));
                }
                for (int i = 0; i < ring.Count; i++)
                {
                    Place point = ring[i];
                    if (comes[i] >= point.R) continue;
                    // (and none stands up alone over both beside it)
                    double t = Math.Max(point.T, Math.Min(rises[i], Math.Max(rises[(i + 1) % ring.Count], rises[(i + ring.Count - 1) % ring.Count])));
                    mesh.SetP(point.Vertex, D3.Add(D3.Add(trunk.Part.A, D3.Scale(trunk.Axis, t * length)), D3.Scale(point.Out, comes[i] / point.R)));
                    point.Out = D3.Scale(point.Out, comes[i] / point.R);
                    point.R = comes[i];
                    point.T = t;
                }
            }
            foreach ((Place place, bool _, bool arm) in skin)
            {
                if (place.R > furthest) continue;
                double least = place.R;
                foreach (List<Place> ring in rings.Values)
                    for (int i = 0; i < ring.Count; i++)
                    {
                        Place low = ring[i], high = ring[(i + 1) % ring.Count];
                        double span = high.Angle - low.Angle + (i + 1 == ring.Count ? Math.PI * 2 : 0), from = place.Angle - low.Angle;
                        if (from < 0) from += Math.PI * 2;
                        if (span < 1e-6 || span > widest || from > span) continue;
                        // (where the line between the two crosses his angle)
                        double part = low.R * Math.Sin(from) / (low.R * Math.Sin(from) + high.R * Math.Sin(span - from));
                        double r = low.R * high.R * Math.Sin(span) / (low.R * Math.Sin(from) + high.R * Math.Sin(span - from));
                        double over = (place.T - low.T - (high.T - low.T) * part) * length;
                        if (over < above && over > (arm ? -0.03 : -below)) least = Math.Min(least, r - gap);
                        break;
                    }
                if (least < place.R && least > 0) mesh.SetP(place.Vertex, D3.Sub(mesh.P(place.Vertex), D3.Scale(place.Out, 1 - least / place.R)));
            }
        }

        // ================================================================================================================ keepLayersInside

        private sealed class Layer
        {
            public int Vertex;
            public int[] Group;
            public string Name, Own;
            public double Rank;
            public bool Under, Over, Torn, Hem, Band, Skin, Arm, Dome;
            public int Piece;
            public bool Placed;
            public double T, Angle, R;
            public D3 Out;
            public Layer Copy() => (Layer)MemberwiseClone();
        }

        /// <summary>The rank a place of dress adds (far past any standoff): a piece worn further out outranks every piece worn further in.</summary>
        private const double PlaceStep = 10;
        /// <summary>A band's rank over the garment it is tied round, in rank gaps: past it, and short of the next piece over it.</summary>
        private const double BandOver = 1.5;
        /// <summary>The least a piece is drawn in to, a share of the furthest skin in its cell (skinReach): no deeper into the body.</summary>
        private const double SkinFloor = 0.97;

        /// <summary>Layer by layer, what is worn beneath stays beneath (LOFT.layers): see loftbody.js keepLayersInside.</summary>
        public static void KeepLayersInside(FitContext ctx)
        {
            FitMesh mesh = ctx.Mesh;
            FitSpec spec = ctx.Spec;
            bool armoured = ctx.Armoured;
            int start = ctx.Start, count = ctx.Count;
            mesh.UnderLayer = new SortedSet<int>();
            var cells = new Dictionary<(string, int, int), List<Layer>>();
            var drawn = new HashSet<int>(mesh.Indices);
            Layer Placed(string name, Layer layer, out Place place)
            {
                FitFrame frame = ctx.Frames[name];
                D3 rel = D3.Sub(mesh.P(layer.Vertex), frame.Part.A);
                double t = D3.Dot(rel, frame.Axis) / frame.Length;
                D3 outward = D3.Sub(rel, D3.Scale(frame.Axis, t * frame.Length));
                place = new Place { T = t, Angle = PageMath.Atan2(D3.Dot(outward, frame.WidthAxis), D3.Dot(outward, frame.DepthAxis)), R = D3.Length(outward), Out = outward };
                return layer;
            }
            Place PlaceOf(string name, int vertex)
            {
                var probe = new Layer { Vertex = vertex };
                Placed(name, probe, out Place place);
                return place;
            }
            int Around = spec.LayAround;
            (string, int, int) KeyOf(string name, int row, int column) => (name, row, (((column % Around) + Around) % Around));
            int RowOf(double t) => (int)Math.Floor(t / spec.LayAlong);
            int ColumnOf(double angle) => (int)Math.Floor(((((angle / (Math.PI * 2)) % 1) + 1) % 1) * Around);
            var layers = new List<Layer>();
            // (A piece's rank is its least standoff over all its points.)
            var pieceRank = new Dictionary<int, double>();
            var pieceRankOrder = new List<int>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (!pieceRank.TryGetValue(s.Ring.Piece, out double known)) { pieceRankOrder.Add(s.Ring.Piece); known = double.PositiveInfinity; }
                pieceRank[s.Ring.Piece] = Math.Min(known, s.Standoff);
            }
            // (The cloths with a piece on the trunk: a leg of one of them is that garment going on down from its waist.)
            var waisted = new HashSet<string>();
            foreach (int vertex in ctx.ShareVertices) if (ctx.Shares[vertex].Name == "trunk") waisted.Add(mesh.Colors[vertex]);
            bool LegOf(Layer layer) => !armoured && !layer.Skin && layer.Name.EndsWith("Thigh") && waisted.Contains(mesh.Colors[layer.Vertex]);
            double gap = spec.LayRankGapD;
            // (Unity: a piece is ranked by where it is worn first, DressPlace: the bottom, the top, hakama over the top, armour, and by its
            // standoff only between two worn in one place. By standoff alone a robe a hair looser than the coat over it, or a loincloth's fold
            // than the tunic, came out through it in patches. Armour, mail or plate, is worn over the clothes whatever the build was lofting.)
            var piecePlace = new Dictionary<int, int>();
            var pieceAllBand = new Dictionary<int, bool>();
            var bandPieces = new HashSet<int>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitRing ring = ctx.Shares[vertex].Ring;
                string role = mesh.Colors[vertex];
                int place = Math.Max(ring.Place, DressPlace.Bottom);
                if (LoftRoles.Hard.Contains(role)) place = Math.Max(place, DressPlace.Armour);
                piecePlace[ring.Piece] = Math.Max(piecePlace.TryGetValue(ring.Piece, out int known) ? known : 0, place);
                pieceAllBand[ring.Piece] = (!pieceAllBand.TryGetValue(ring.Piece, out bool all) || all) && LoftRoles.Band.Contains(role);
                if (ring.Band) bandPieces.Add(ring.Piece);
            }
            foreach (var pair in pieceAllBand) if (pair.Value) bandPieces.Add(pair.Key);
            foreach (int piece in pieceRankOrder) pieceRank[piece] += piecePlace[piece] * PlaceStep;
            // (A belt, a band, a cord rides just over the garment it is tied round, not by its standoff: over the highest-ranked piece worn
            // no further out than it that it lies on, in a cell of its.)
            var pieceCells = new Dictionary<int, HashSet<(string, int, int)>>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (!ctx.Frames.ContainsKey(s.Name)) continue;
                Place at = PlaceOf(s.Name, vertex);
                if (!pieceCells.TryGetValue(s.Ring.Piece, out HashSet<(string, int, int)> set)) pieceCells[s.Ring.Piece] = set = new HashSet<(string, int, int)>();
                set.Add(KeyOf(s.Name, RowOf(at.T), ColumnOf(at.Angle)));
            }
            bool Touches(HashSet<(string, int, int)> mine, HashSet<(string, int, int)> theirs)
            {
                foreach (var (name, row, column) in mine)
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                            if (theirs.Contains(KeyOf(name, row + dr, column + dc))) return true;
                return false;
            }
            var bandOrder = new List<int>();
            foreach (int piece in pieceRankOrder) if (bandPieces.Contains(piece)) bandOrder.Add(piece);
            bandOrder.Sort((a, b) => pieceRank[a].CompareTo(pieceRank[b]));
            foreach (int band in bandOrder)
            {
                if (!pieceCells.TryGetValue(band, out HashSet<(string, int, int)> mine)) continue;
                double host = double.NegativeInfinity;
                foreach (int piece in pieceRankOrder)
                {
                    if (piece == band || (bandPieces.Contains(piece) && !(pieceRank[piece] < pieceRank[band])) || piecePlace[piece] > piecePlace[band]) continue;
                    if (!pieceCells.TryGetValue(piece, out HashSet<(string, int, int)> theirs) || !Touches(mine, theirs)) continue;
                    host = Math.Max(host, pieceRank[piece]);
                }
                if (!double.IsNegativeInfinity(host)) pieceRank[band] = host + BandOver * gap;
            }
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                FitRing ring = s.Ring;
                if (!ctx.Frames.ContainsKey(s.Name)) continue;
                // (`hem`: on its piece's top ring, a top's upper hem below the part's top. Not a garment's leg under its waist.)
                double pieceTop = ctx.PieceTop.TryGetValue(ring.Piece, out double pt) ? pt : double.PositiveInfinity;
                var probe = new Layer { Vertex = vertex, Name = s.Name };
                bool hem = ring.T >= pieceTop - 1e-6 && ring.T < (s.Name == "trunk" ? spec.ClosedTopTrunk : spec.ClosedTopLimb) && !LegOf(probe);
                layers.Add(new Layer { Vertex = vertex, Name = s.Name, Rank = ring.Over ? double.PositiveInfinity : pieceRank[ring.Piece], Under = s.Under, Piece = ring.Piece, Over = ring.Over, Torn = ring.Torn, Hem = hem, Band = ring.Band });
            }
            // (The skin by its source point: the copies of one point drawn in two tiles, or either side of a seam, move as one.)
            var copies = new Dictionary<int, List<int>>();
            var copyOrder = new List<int>();
            for (int vertex = start; vertex < start + count; vertex++)
            {
                int source = mesh.Base.Source[vertex - start];
                if (!copies.TryGetValue(source, out List<int> list)) { copies[source] = list = new List<int>(); copyOrder.Add(source); }
                list.Add(vertex);
            }
            foreach (int source in copyOrder)
            {
                List<int> group = copies[source];
                int vertex = group[0];
                string own = ctx.NameOf[vertex];
                if (own == null) continue;
                string flesh = mesh.Base.ArmFlesh[vertex - start];
                layers.Add(new Layer { Vertex = vertex, Group = group.ToArray(), Name = flesh ?? own, Own = own, Rank = 0, Skin = true, Arm = mesh.Base.ArmSkin[vertex - start] != 0, Dome = mesh.Base.Swell[vertex - start] > 0 });
            }
            foreach (Layer layer in layers)
            {
                if (!ctx.Frames.ContainsKey(layer.Name)) continue;
                Placed(layer.Name, layer, out Place place);
                layer.Placed = true; layer.T = place.T; layer.Angle = place.Angle; layer.R = place.R; layer.Out = place.Out;
                // (Unity: a point no triangle keeps, in a hole cut in its piece or above a hung panel's top, is no surface to hold anything inside.)
                if (layer.Skin || !drawn.Contains(layer.Vertex)) continue;
                var key = KeyOf(layer.Name, RowOf(layer.T), ColumnOf(layer.Angle));
                if (!cells.TryGetValue(key, out List<Layer> list)) cells[key] = list = new List<Layer>();
                list.Add(layer);
            }
            // Each outer piece's surface at a place on a part.
            bool within = false, coversThigh = false;
            int limiting = int.MinValue;
            bool hasLimiting = false;
            // (made once and cleared each call: a cleared dictionary keeps the order of what is put in it next, as a new one)
            var below = new Dictionary<int, Layer>();
            var above = new Dictionary<int, Layer>();
            var pieces = new List<int>();
            double Surface(string name, double placeT, double placeAngle, Layer layer)
            {
                double limit = double.PositiveInfinity;
                within = false;
                coversThigh = false;
                hasLimiting = false;
                int row = RowOf(placeT), column = ColumnOf(placeAngle);
                below.Clear();
                above.Clear();
                pieces.Clear();
                for (int dr = -spec.LayReach; dr <= spec.LayReach; dr++)
                    for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                    {
                        if (!cells.TryGetValue(KeyOf(name, row + dr, column + dc), out List<Layer> list)) continue;
                        foreach (Layer outer in list)
                        {
                            // (Unity: not its own piece's, whose stripe down the side is of the waistband's colour: a boxer's trunks were left out beside their own stripe, and the thigh showed in the gap)
                            if ((outer.Rank <= layer.Rank + gap && !(outer.Piece != layer.Piece && LoftRoles.Band.Contains(mesh.Colors[outer.Vertex]) && LegOf(layer))) || (layer.Dome && outer.Under)) continue;
                            Dictionary<int, Layer> side = outer.T <= placeT ? below : above;
                            if (!side.TryGetValue(outer.Piece, out Layer held) || Math.Abs(outer.T - placeT) < Math.Abs(held.T - placeT) || (Math.Abs(outer.T - held.T) < 1e-6 && outer.R < held.R)) side[outer.Piece] = outer;
                        }
                    }
                // new Set([...below.keys(), ...above.keys()]): below's pieces first, then above's new ones, in insertion order
                foreach (int piece in InsertionKeys(below)) pieces.Add(piece);
                foreach (int piece in InsertionKeys(above)) if (!pieces.Contains(piece)) pieces.Add(piece);
                foreach (int piece in pieces)
                {
                    below.TryGetValue(piece, out Layer low);
                    above.TryGetValue(piece, out Layer high);
                    double r;
                    if (low != null && high != null)
                    {
                        double span = high.T - low.T;
                        r = low.R + (high.R - low.R) * (span > 1e-6 ? (placeT - low.T) / span : 0);
                        within = within || !low.Torn;
                        // (Unity: a piece with holes cut in it covers a thigh under it between two of its points that are drawn: a hole's points that
                        // no triangle keeps are not in the cells at all. Taken whole as not covering, a skirt split for the legs left the thighs under
                        // it all the way up, where it is whole, neither held in nor left out.)
                        coversThigh = coversThigh || !low.Torn || !layer.Skin;
                    }
                    else
                    {
                        Layer end = low ?? high;
                        if (Math.Abs(end.T - placeT) > spec.LayEndReach) continue;
                        // (A hem only: a collar up at the part's top, raised along the trapezius, holds the slope of the shoulders under it.)
                        bool hem = (ctx.PieceTop.TryGetValue(piece, out double pt) ? pt : double.PositiveInfinity) < (name == "trunk" ? spec.ClosedTopTrunk : spec.ClosedTopLimb);
                        if (layer.Skin && hem && layer.R - (end.R - spec.LayMargin) > spec.LayHemPull) continue;
                        r = end.R;
                    }
                    double facet = r * PageMath.Cos(Math.PI / ctx.Sides);
                    double margin = layer.Skin ? spec.LaySkinMargin : spec.LayMargin;
                    if (facet - margin < limit) { limit = facet - margin; limiting = piece; hasLimiting = true; }
                }
                return limit;
            }
            double sag = 1 / PageMath.Cos(Math.PI / ctx.Sides);
            // A piece's upper hem stands outside the skin under it, `hemStand` (m) past the skin's furthest point in its cell and those beside it.
            var skinReach = new Dictionary<(string, int, int), double>();
            foreach (Layer layer in layers)
            {
                if (!layer.Skin || !layer.Placed || layer.Arm) continue;
                var key = KeyOf(layer.Name, RowOf(layer.T), ColumnOf(layer.Angle));
                skinReach[key] = Math.Max(skinReach.TryGetValue(key, out double known) ? known : 0, layer.R);
            }
            void Push(Layer layer, double want)
            {
                double push = (want - layer.R) / layer.R;
                mesh.SetP(layer.Vertex, D3.Add(mesh.P(layer.Vertex), new D3(layer.Out.X * push, layer.Out.Y * push, layer.Out.Z * push)));
                layer.Out = new D3(layer.Out.X * (1 + push), layer.Out.Y * (1 + push), layer.Out.Z * (1 + push));
                layer.R = want;
            }
            foreach (Layer layer in layers)
            {
                if (!layer.Hem || layer.Skin || !layer.Placed || layer.R < 1e-6) continue;
                double most = 0;
                int row = RowOf(layer.T), column = ColumnOf(layer.Angle);
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                        most = Math.Max(most, skinReach.TryGetValue(KeyOf(layer.Name, row + dr, column + dc), out double r) ? r : 0);
                double want = most * sag + spec.LayHemStand;
                if (most > 0 && layer.R < want) Push(layer, want);
            }
            // (A belt of armour, `band` on its rings, is one whatever its colour.)
            var bands = new List<Layer>();
            foreach (Layer one in layers) if (!one.Skin && !one.Over && one.Placed && one.R > 1e-6 && (LoftRoles.Band.Contains(mesh.Colors[one.Vertex]) || one.Band)) bands.Add(one);
            // .sort((a, b) => a.rank - b.rank): stable
            for (int i = 1; i < bands.Count; i++)
            {
                Layer moving = bands[i];
                int at = i;
                while (at > 0 && bands[at - 1].Rank - moving.Rank > 0) { bands[at] = bands[at - 1]; at--; }
                bands[at] = moving;
            }
            foreach (Layer layer in bands)
            {
                double most = 0;
                int row = RowOf(layer.T), column = ColumnOf(layer.Angle);
                double thisTop = ctx.PieceTop.TryGetValue(layer.Piece, out double lt) ? lt : double.NegativeInfinity;
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                        if (cells.TryGetValue(KeyOf(layer.Name, row + dr, column + dc), out List<Layer> list))
                            foreach (Layer under in list)
                            {
                                if (under.Over || under.Rank >= layer.Rank - gap || (ctx.PieceTop.TryGetValue(under.Piece, out double ut) ? ut : double.PositiveInfinity) <= thisTop) continue;
                                most = Math.Max(most, under.R);
                            }
                double want = most * sag + spec.LayMargin;
                if (most > 0 && layer.R < want) Push(layer, want);
            }
            // Cloth worn over armour first drawn out past every piece beneath it in its cell and those beside it.
            foreach (Layer layer in layers)
            {
                if (!layer.Over || !layer.Placed || layer.R < 1e-6) continue;
                double most = 0;
                int row = RowOf(layer.T), column = ColumnOf(layer.Angle);
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                        if (cells.TryGetValue(KeyOf(layer.Name, row + dr, column + dc), out List<Layer> list))
                            foreach (Layer under in list) if (!under.Over) most = Math.Max(most, under.R);
                double want = most + spec.LayMargin;
                if (most > 0 && layer.R < want) Push(layer, want);
                // (A skirt worn over armour, low on the trunk, hangs over the thighs' pieces too: drawn out past them from each thigh's own axis.)
                if (layer.Name != "trunk" || layer.T >= spec.LayTrunkFoot) continue;
                for (int th = 0; th < 2; th++)
                {
                    string thigh = th == 0 ? "lThigh" : "rThigh";
                    if (!ctx.Frames.ContainsKey(thigh)) continue;
                    Place place = PlaceOf(thigh, layer.Vertex);
                    if (place.T < spec.LayThighRoot || place.T > 1 || place.R < 1e-6) continue;
                    double deepest = 0;
                    int r0 = RowOf(place.T), c0 = ColumnOf(place.Angle);
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -ctx.Spread; dc <= ctx.Spread; dc++)
                            if (cells.TryGetValue(KeyOf(thigh, r0 + dr, c0 + dc), out List<Layer> list))
                                foreach (Layer under in list) if (!under.Over) deepest = Math.Max(deepest, under.R);
                    double reach = deepest + spec.LayMargin;
                    if (deepest <= 0 || place.R >= reach) continue;
                    double push = (reach - place.R) / place.R;
                    mesh.SetP(layer.Vertex, D3.Add(mesh.P(layer.Vertex), new D3(place.Out.X * push, place.Out.Y * push, place.Out.Z * push)));
                }
                Placed(layer.Name, layer, out Place again);
                layer.T = again.T; layer.Angle = again.Angle; layer.R = again.R; layer.Out = again.Out;
            }
            // (Unity: outermost first, so each piece is held inside the pieces over it where they were drawn in to, not where they were built:
            // a gap of `margin` between each two, out to in; the skin last, inside them all. Stable: in build order between equal ranks.)
            var drawnPoints = new HashSet<int>();
            var keyed = new (double rank, int index)[layers.Count];
            for (int i = 0; i < layers.Count; i++) keyed[i] = (layers[i].Rank, i);
            Array.Sort(keyed, (a, b) => a.rank != b.rank ? b.rank.CompareTo(a.rank) : a.index.CompareTo(b.index));
            var order = new List<Layer>(layers.Count);
            foreach (var (_, index) in keyed) order.Add(layers[index]);
            foreach (Layer layer in order)
            {
                if (!layer.Placed || layer.R < 1e-6) continue;
                double limit = Surface(layer.Name, layer.T, layer.Angle, layer);
                // (Unity: never drawn in past the body under it: squeezed between the skin and the piece over it, it is held at the skin and
                // left out, never seen.)
                bool squeezed = false;
                if (!layer.Skin && within && limit < double.PositiveInfinity && !layer.Name.EndsWith("Upper") && !layer.Name.EndsWith("Fore"))
                {
                    double floor = (skinReach.TryGetValue(KeyOf(layer.Name, RowOf(layer.T), ColumnOf(layer.Angle)), out double sr) ? sr : 0) * SkinFloor;
                    if (limit < floor) { limit = floor; squeezed = true; }
                }
                bool covered = within;
                if (!layer.Skin && !layer.Over) drawnPoints.Add(layer.Vertex);
                // (A piece up to the trunk's top, a coat to the neck, goes over the shoulder's cap and holds its skin however far.)
                bool overCap = hasLimiting && ctx.PieceTop.TryGetValue(limiting, out double lpt) && lpt >= spec.ClosedTopTrunk && !ctx.RibPieces.Contains(limiting);
                bool beside = layer.Skin ? layer.Arm : (ctx.Shares[layer.Vertex] != null && ctx.Shares[layer.Vertex].Capped);
                // (A piece low on the trunk lies over the thighs as well: under a thigh's piece there it is left out, not drawn in.)
                if (!layer.Skin && layer.Name == "trunk" && layer.T < spec.LayTrunkFoot)
                    for (int th = 0; th < 2; th++)
                    {
                        string thigh = th == 0 ? "lThigh" : "rThigh";
                        if (!ctx.Frames.ContainsKey(thigh)) continue;
                        Place place = PlaceOf(thigh, layer.Vertex);
                        if (place.T < spec.LayThighRoot || place.T > 1) continue;
                        if (!armoured && place.R < Surface(thigh, place.T, place.Angle, layer) && within) mesh.UnderLayer.Add(layer.Vertex);
                    }
                // (Unity: a point standing out through the piece over it, drawn in under it, is as close under it as any: it was left out only
                // where it already lay within `hideGap` of it, so a loincloth's fold or a coat's hem out through an uncu or a coat skirt stayed drawn
                // and showed through in patches between its pulled points.)
                bool close = squeezed || limit + spec.LayMargin - layer.R < spec.LayHideGap;
                // (Nor under armour below the trunk's foot: a fauld or a coat's skirt hangs open over the thighs.)
                // (Unity: what lies close under it there, or stood out through it, is under it all the same, and is left out with it: a
                // loincloth's fold or a tunic's hem under an uncu's or a coat's skirt showed through it in patches as the hips moved.)
                bool openHem = armoured && layer.Name == "trunk" && layer.T < spec.LayTrunkFoot && !close;
                bool underCuirass = hasLimiting && ctx.RibPieces.Contains(limiting) && layer.Name == "trunk";
                // NB: `within`, `limiting` are those of the last Surface call; the JS reads `limiting` (above) after the thigh calls only through `underCuirass`.
                if (!layer.Skin && covered && (!armoured || close || underCuirass) && !openHem) mesh.UnderLayer.Add(layer.Vertex);
                if (layer.Skin && covered && close) foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.UnderLayer.Add(vertex);
                // (An arm's skin, or skin blending into an arm, that a trunk piece would draw in by more than `mostPull` is not under it.)
                if (layer.R > limit && limit > 0 && !(beside && !overCap && !(underCuirass && !layer.Skin) && layer.Name == "trunk" && layer.R - limit > spec.LayMostPull))
                {
                    double pull = (limit - layer.R) / layer.R;
                    foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.SetP(vertex, D3.Add(mesh.P(vertex), new D3(layer.Out.X * pull, layer.Out.Y * pull, layer.Out.Z * pull)));
                    // (where it now lies, for the pieces under it)
                    layer.Out = new D3(layer.Out.X * (1 + pull), layer.Out.Y * (1 + pull), layer.Out.Z * (1 + pull));
                    layer.R = limit;
                }
                // (The trunk's own skin held to an arm is under a trunk piece too that covers it.)
                if (layer.Skin && layer.Own == "trunk" && layer.Name != "trunk" && ctx.Trunk != null)
                {
                    Place place = PlaceOf("trunk", layer.Vertex);
                    double side = Surface("trunk", place.T, place.Angle, layer);
                    bool capped = hasLimiting && ((ctx.PieceTop.TryGetValue(limiting, out double cpt) ? cpt : double.PositiveInfinity) >= spec.ClosedTopTrunk || ctx.RibPieces.Contains(limiting));
                    if (within && !capped && place.R > side && side > 0 && place.R - side <= spec.LayMostPull)
                    {
                        double pull = (side - place.R) / place.R;
                        foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.SetP(vertex, D3.Add(mesh.P(vertex), new D3(place.Out.X * pull, place.Out.Y * pull, place.Out.Z * pull)));
                        if (side + spec.LayMargin - place.R < spec.LayHideGap) foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.UnderLayer.Add(vertex);
                    }
                }
                // (High on a thigh, under a trunk piece hanging over it: held inside it from the trunk's own axis.)
                if (!layer.Name.EndsWith("Thigh") || ctx.Trunk == null) continue;
                Place onTrunk = PlaceOf("trunk", layer.Vertex);
                if (onTrunk.R < 1e-6) continue;
                Layer held = layer.Copy();
                held.T = onTrunk.T; held.Angle = onTrunk.Angle; held.R = onTrunk.R; held.Out = onTrunk.Out;
                double hang = Surface("trunk", held.T, held.Angle, held);
                if (!coversThigh) continue;
                // (Unity: "armoured" is any lofted kit, a wool coat as well as plate. Only under armour itself, a fauld hanging open over the thighs,
                // is the thigh's piece left drawn and held in below the trunk's foot only; under a cloth skirt (a coat's, a robe's, a surcoat's) it
                // is held inside the skirt from the hip down and left out where it lies close under it, as without armour.)
                bool underArmour = armoured && hasLimiting && piecePlace.TryGetValue(limiting, out int limitingPlace) && limitingPlace >= DressPlace.Armour;
                // (Unity: left out where it lies close under, or out through, the piece over it, under armour as under cloth: held in where it was
                // built, the thigh's top still swings out through a skirt as the hip bends, which no holding in at rest stops (the bannerman's
                // trousers at the front of his hips in the stance, through his studded skirt). Only the holding in is not done under an open fauld.)
                if (hang + spec.LayMargin - onTrunk.R < spec.LayHideGap) foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.UnderLayer.Add(vertex);
                if (underArmour && onTrunk.T >= spec.LayTrunkFoot) continue;
                if (onTrunk.R > hang && hang > 0)
                {
                    double pull = (hang - onTrunk.R) / onTrunk.R;
                    foreach (int vertex in layer.Group ?? new[] { layer.Vertex }) mesh.SetP(vertex, D3.Add(mesh.P(vertex), new D3(onTrunk.Out.X * pull, onTrunk.Out.Y * pull, onTrunk.Out.Z * pull)));
                }
            }
            CloseUnder(mesh, drawnPoints);
        }

        /// <summary>Passes of <see cref="CloseUnder"/>: a run of drawn points this long, one wide, between points left out goes.</summary>
        private const int CloseUnderPasses = 4;

        /// <summary>
        /// (Unity) A piece's point left drawn where nearly all it shares a triangle with are left out (at most two of its neighbours drawn, at least four
        /// left out): left out with them. A triangle is dropped only where all three of its points are under (FitFinish Inside), so one drawn point among
        /// pulled-in, hidden ones kept every triangle round it, drawn from it to them across whatever lies over them: the sepoy's trousers' seat, a
        /// column of four points under his coat tails' vent, showed through the tails in flat patches. Done a few passes, so such a run goes whole.
        /// </summary>
        private static void CloseUnder(FitMesh mesh, HashSet<int> drawnPoints)
        {
            if (mesh.UnderLayer == null || drawnPoints.Count == 0) return;
            var open = new List<int>();
            foreach (int vertex in drawnPoints) if (!mesh.UnderLayer.Contains(vertex)) open.Add(vertex);
            if (open.Count == 0) return;
            var wanted = new HashSet<int>(open);
            var around = new Dictionary<int, List<int>>();
            List<int> indices = mesh.Indices;
            for (int corner = 0; corner + 2 < indices.Count; corner += 3)
                for (int k = 0; k < 3; k++)
                {
                    int v = indices[corner + k];
                    if (!wanted.Contains(v)) continue;
                    if (!around.TryGetValue(v, out List<int> list)) around[v] = list = new List<int>();
                    list.Add(indices[corner + (k + 1) % 3]);
                    list.Add(indices[corner + (k + 2) % 3]);
                }
            for (int pass = 0; pass < CloseUnderPasses; pass++)
            {
                var add = new List<int>();
                foreach (int vertex in open)
                {
                    if (mesh.UnderLayer.Contains(vertex) || !around.TryGetValue(vertex, out List<int> list)) continue;
                    int outside = 0, under = 0;
                    foreach (int other in list)
                    {
                        if (other == vertex) continue;
                        if (mesh.UnderLayer.Contains(other)) under++;
                        else outside++;
                    }
                    if (outside <= 2 && under >= 4) add.Add(vertex);
                }
                if (add.Count == 0) break;
                foreach (int vertex in add) mesh.UnderLayer.Add(vertex);
            }
        }

        private static IEnumerable<int> InsertionKeys(Dictionary<int, Layer> map)
        {
            // (A Dictionary without removals enumerates in insertion order.)
            foreach (var pair in map) yield return pair.Key;
        }

        // ================================================================================================================ tuckCollars

        /// <summary>A kit's collar worn with a coat closed at the neck lies under the coat as far up as the coat's top edge (loftbody.js tuckCollars :4236).</summary>
        public static void TuckCollars(FitContext ctx)
        {
            FitMesh mesh = ctx.Mesh;
            FitSpec spec = ctx.Spec;
            FitFrame trunk = ctx.Trunk;
            if (trunk == null || mesh.UnderLayer == null) return;
            var collar = new List<int>();
            var coats = new Dictionary<int, Dictionary<int, List<int>>>();
            var coatOrder = new List<int>();
            foreach (int vertex in ctx.ShareVertices)
            {
                FitShare s = ctx.Shares[vertex];
                if (s.Name == "neck" && s.Ring.Collar) collar.Add(vertex);
                if (s.Name != "trunk" || ctx.RibPieces.Contains(s.Ring.Piece) || ctx.PieceTop[s.Ring.Piece] < spec.ClosedTopTrunk) continue;
                if (!coats.TryGetValue(s.Ring.Piece, out Dictionary<int, List<int>> rings)) { coats[s.Ring.Piece] = rings = new Dictionary<int, List<int>>(); coatOrder.Add(s.Ring.Piece); }
                if (!rings.TryGetValue(s.Ring.Id, out List<int> list)) rings[s.Ring.Id] = list = new List<int>();
                list.Add(vertex);
            }
            if (collar.Count == 0 || coats.Count == 0) return;
            // Each coat's top band: its top ring and the one below, as (t, r) by angle round the trunk.
            var bands = new List<(List<Place> top, List<Place> below)>();
            foreach (int piece in coatOrder)
            {
                Dictionary<int, List<int>> rings = coats[piece];
                var ids = new List<int>(rings.Keys);
                // [...rings.keys()].sort((a, b) => b.t - a.t): stable, the highest first
                for (int i = 1; i < ids.Count; i++)
                {
                    int moving = ids[i];
                    int at = i;
                    while (at > 0 && mesh.Rings[moving].T - mesh.Rings[ids[at - 1]].T > 0) { ids[at] = ids[at - 1]; at--; }
                    ids[at] = moving;
                }
                if (ids.Count < 2) continue;
                bands.Add((Round(rings[ids[0]]), Round(rings[ids[1]])));
            }
            List<Place> Round(List<int> vertices)
            {
                var list = new List<Place>();
                foreach (int vertex in vertices) { Place place = PlaceOnTrunk(trunk, mesh.P(vertex)); place.Vertex = vertex; list.Add(place); }
                // .sort((a, b) => a.angle - b.angle): stable
                for (int i = 1; i < list.Count; i++)
                {
                    Place moving = list[i];
                    int at = i;
                    while (at > 0 && list[at - 1].Angle - moving.Angle > 0) { list[at] = list[at - 1]; at--; }
                    list[at] = moving;
                }
                return list;
            }
            const double Turn = Math.PI * 2;
            (double t, double r) AtAngle(List<Place> round, double angle)
            {
                int after = round.FindIndex(place => place.Angle >= angle);
                if (after < 0) after = 0;
                Place before = round[(after - 1 + round.Count) % round.Count];
                Place next = round[after];
                double span = (((next.Angle - before.Angle) % Turn + Turn) % Turn);
                if (span == 0) span = 1;
                double share = (((angle - before.Angle) % Turn + Turn) % Turn) / span;
                return (before.T + (next.T - before.T) * share, before.R + (next.R - before.R) * share);
            }
            foreach (int vertex in collar)
            {
                Place place = PlaceOnTrunk(trunk, mesh.P(vertex));
                bool has = false;
                double inside = 0;
                foreach (var (top, below) in bands)
                {
                    var (edge, foot) = (AtAngle(top, place.Angle), AtAngle(below, place.Angle));
                    if (place.T >= edge.t) continue;
                    double span = edge.t - foot.t;
                    double share = Math.Min(1, Math.Max(0, (place.T - foot.t) / (span == 0 ? 1 : span)));
                    double r = foot.r + (edge.r - foot.r) * share - spec.LayMargin;
                    inside = has ? Math.Max(inside, r) : r;
                    has = true;
                }
                if (!has) continue;
                mesh.UnderLayer.Add(vertex);
                if (place.R <= inside) continue;
                mesh.SetP(vertex, D3.Add(D3.Add(trunk.Part.A, D3.Scale(trunk.Axis, place.T * trunk.Length)), D3.Scale(place.Out, inside / (place.R == 0 ? 1 : place.R))));
            }
        }
    }
}
