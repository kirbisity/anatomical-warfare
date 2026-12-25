using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The lofted armour's build, the pieces laid on a loft and the plates' own makers: addPatch :1666, addGrid :1697, ridePiece :1620,
    /// boardOn :1769, lacedShell :1926, harnessEdgesOn :1981, lamesOn :2014, tassetOn :2047, breastplateOn :2074, ropedBorders :2139,
    /// gorgetBorder :2157, splintsOn :2175, notedPiece :2469.
    /// </summary>
    internal static partial class ArmourLoft
    {
        private static readonly ConditionalWeakTable<object, RingMeasure> RingMeasures = new ConditionalWeakTable<object, RingMeasure>();

        /// <summary>patchUv: a flat patch's corners in the plate tile, where the mesh carries the plate's maps and the patch is steel.</summary>
        private static void PatchUv(ArmourMesh mesh, IList<ArmourRing> rings, string role, int index, double place, double angle)
        {
            if (!mesh.SteelUv || !LoftRoles.Steel.Contains(role)) return;
            if (!RingMeasures.TryGetValue(rings, out RingMeasure m))
            {
                m = ArmourDetail.MeasureRings(rings, 1);
                RingMeasures.Add(rings, m);
            }
            mesh.Uvs[index] = ArmourDetail.PlateUvAt(m, place, angle, mesh.PatchTile ?? "plate");
        }

        private static int[] NoBones(ArmourRing ring, double front) => null;

        /// <summary>pieceRadius: how far out from its ring's middle the piece lofted on `points` of a `ring` stands at `angle` round it.</summary>
        private static double PieceRadius(ArmourMesh mesh, ArmourRing ring, List<int> points, double angle)
        {
            int before = -1, after = -1;
            double beforeTurn = 0, afterTurn = 0;
            foreach (int vertex in points)
            {
                double a = mesh.RingA[vertex];
                double turn = PageMath.Atan2(PageMath.Sin(a - angle), PageMath.Cos(a - angle));
                if (turn <= 0 && (before < 0 || turn > beforeTurn)) { before = vertex; beforeTurn = turn; }
                if (turn >= 0 && (after < 0 || turn < afterTurn)) { after = vertex; afterTurn = turn; }
            }
            double Radius(int vertex) => D3.Length(Sub(mesh.Point(vertex), ring.Center));
            if (before < 0 || after < 0) return Radius(before >= 0 ? before : after);
            double span = afterTurn - beforeTurn;
            return span < 1e-9 ? Radius(before) : Radius(before) + (Radius(after) - Radius(before)) * (-beforeTurn / span);
        }

        /// <summary>ridePiece: a point laid on a piece (a patch's corner, a grid's) rides it once the piece is fitted to a base body.</summary>
        private static void RidePiece(ArmourMesh mesh, IList<ArmourRing> rings, double place, double angle, int vertex)
        {
            if (!mesh.RingPointsMade) return;
            int index = (int)Math.Max(0, Math.Min(rings.Count - 2, Math.Floor(place)));
            double share = Math.Max(0, Math.Min(1, place - index));
            var under = new List<RiderUnder>();
            for (int k = 0; k < 2; k++)
            {
                ArmourRing ring = rings[index + k];
                double weight = k == 0 ? 1 - share : share;
                if (!mesh.RingPoints.TryGetValue(ring, out List<int> points) || points.Count == 0) return;
                under.Add(new RiderUnder { Ring = ring, Points = points, Weight = weight, Was = PieceRadius(mesh, ring, points, angle) });
            }
            mesh.Riders.Add(new Rider { Vertex = vertex, Angle = angle, Centre = RingAt(rings, place).Center, Under = under });
        }

        /// <summary>addPatch: a flat polygon on a piece of the body: its corners as [place along the rings, angle, out], wound to face outward, each weighted where the body's surface is beneath it.</summary>
        internal static double AddPatch(ArmourMesh mesh, IList<ArmourRing> rings, double[][] corners, string role, BonesFunc bones)
        {
            int start = mesh.Count;
            var points = new D3[corners.Length];
            for (int i = 0; i < corners.Length; i++) points[i] = OnRing(RingAt(rings, corners[i][0]), corners[i][1], corners[i][2]);
            for (int index = 0; index < corners.Length; index++)
            {
                double place = corners[index][0], angle = corners[index][1];
                ArmourRing ring = RingAt(rings, place);
                mesh.Push(points[index]);
                mesh.PushWeight(OnRing(ring, angle, 1));
                mesh.Colors.Add(role);
                mesh.Bones.Add(bones(rings[(int)Js.Round(Math.Max(0, Math.Min(rings.Count - 1, place)))], PageMath.Cos(angle)));
                mesh.Stiff.Add(BodyAt(mesh, ring, angle));
                mesh.GridRing[start + index] = ring;
                PatchUv(mesh, rings, role, start + index, place, angle);
                RidePiece(mesh, rings, place, angle, start + index);
            }
            double place0 = corners[0][0], angle0 = corners[0][1];
            D3 outward = Sub(points[0], RingAt(rings, place0).Center);
            D3 normal = D3.Cross(Sub(points[1], points[0]), Sub(points[2], points[0]));
            bool flip = D3.Dot(normal, outward) < 0;
            for (int corner = 1; corner < corners.Length - 1; corner++)
            {
                if (flip) { mesh.Indices.Add(start); mesh.Indices.Add(start + corner + 1); mesh.Indices.Add(start + corner); }
                else { mesh.Indices.Add(start); mesh.Indices.Add(start + corner); mesh.Indices.Add(start + corner + 1); }
            }
            return angle0;
        }

        /// <summary>addGrid: a grid of faces over a piece, its vertices shared within it: `grid[row][column]` = [place, angle, out].</summary>
        internal static void AddGrid(ArmourMesh mesh, IList<ArmourRing> rings, double[][][] grid, string role, BonesFunc bones)
        {
            int start = mesh.Count;
            int columns = grid[0].Length;
            foreach (double[][] row in grid)
                foreach (double[] cell in row)
                {
                    double place = cell[0], angle = cell[1], outward = cell[2];
                    ArmourRing ring = RingAt(rings, place);
                    mesh.Push(OnRing(ring, angle, outward));
                    mesh.PushWeight(OnRing(ring, angle, 1));
                    mesh.Colors.Add(role);
                    mesh.Bones.Add(bones(rings[(int)Js.Round(Math.Max(0, Math.Min(rings.Count - 1, place)))], PageMath.Cos(angle)));
                    mesh.Stiff.Add(BodyAt(mesh, ring, angle));
                    mesh.GridRing[mesh.Count - 1] = ring;
                    PatchUv(mesh, rings, role, mesh.Count - 1, place, angle);
                    RidePiece(mesh, rings, place, angle, mesh.Count - 1);
                }
            int At(int row, int column) => start + row * columns + column;
            double place0 = grid[0][0][0];
            D3 outwardAt = Sub(mesh.Point(At(0, 0)), RingAt(rings, place0).Center);
            D3 normal = D3.Cross(Sub(mesh.Point(At(0, 1)), mesh.Point(At(0, 0))), Sub(mesh.Point(At(1, 0)), mesh.Point(At(0, 0))));
            bool flip = D3.Dot(normal, outwardAt) < 0;
            for (int row = 0; row < grid.Length - 1; row++)
                for (int column = 0; column < columns - 1; column++)
                {
                    int a = At(row, column), b = At(row, column + 1), c = At(row + 1, column + 1), d = At(row + 1, column);
                    if (flip) { mesh.Indices.Add(a); mesh.Indices.Add(c); mesh.Indices.Add(b); mesh.Indices.Add(a); mesh.Indices.Add(d); mesh.Indices.Add(c); }
                    else { mesh.Indices.Add(a); mesh.Indices.Add(b); mesh.Indices.Add(c); mesh.Indices.Add(a); mesh.Indices.Add(c); mesh.Indices.Add(d); }
                }
        }

        private static double[] Corner(double place, double angle, double outward) => new[] { place, angle, outward };

        // ==================================================================================================================== boards

        /// <summary>boardOn: a board hung beside a limb (`paint.board`: the sode, a coat's shoulder flap): a nearly flat panel down its outside, its rows lames.</summary>
        internal static void BoardOn(ArmourMesh mesh, ArmourRings rings, double outer, double inflate, DressValue paint, string tile = null, double scale = 1)
        {
            DressValue spec = LoftTable.Get("board");
            DressValue own = paint.Get("board");
            double Spec(string key) => own.IsObject && own.Has(key) ? own.Get(key).Number : spec.Get(key).Number;
            bool laced = tile != null && DetailMaps.IsLacedTile(tile);
            DressValue lacedSpec = laced ? ArmourDetail.DetailArmour(tile) : DressValue.Null;
            int last = rings.Count - 1;
            double lameHeight = laced ? lacedSpec.Get("row").Number : Spec("row");
            int lames = (int)Math.Max(3, Js.Round(ArmourDetail.MeasureRings(rings, 1).Length / lameHeight));
            double half = (Spec("wide") * scale) / 2;
            int columns = mesh.Stiffens ? (int)Spec("columns") : 2;
            double clear = 0;
            bool first0 = true;
            foreach (ArmourRing ring in rings) { clear = first0 ? ring.Width : Math.Max(clear, ring.Width); first0 = false; }
            clear *= inflate;
            double across = laced ? Math.Max(1, Js.Round((half * 2) / (lacedSpec.Get("columns").Number * lacedSpec.Get("pitch").Number))) : 0;
            double[] Point(double place, double along, double stand)
            {
                ArmourRing ring = RingAt(rings, place);
                double fore = along / ring.Depth, side = (outer * stand) / ring.Width;
                return new[] { place, PageMath.Atan2(side, fore), JsMath.Hypot(fore, side) };
            }
            var rowRoles = new List<string>();
            DressValue rows = paint.Get("rows");
            if (rows.IsNull || !Js2.Truthy(rows)) rowRoles.Add(Js2.Truthy(paint.Get("base")) ? paint.Get("base").Text : "steel");
            else for (int i = 0; i < rows.Count; i++) rowRoles.Add(rows[i].Text);
            int first = mesh.Count;
            // (A flap of a coat of plates, `studded`: one face of its cloth hanging whole, bound round in the coat's binding: a board of the
            // binding under a face of the cloth a little smaller, the rivet heads its tile's.)
            bool flap = Js2.Truthy(paint.Get("studded"));
            mesh.Body = mesh.StiffBody("hung");
            double length = ArmourDetail.MeasureRings(rings, 1).Length;
            // (Unity: a laced board's lames close on one another, the board bowed round the arm and folded in over the shoulder: at the page's figures it stood off a bare
            // arm like an open shutter, daylight between its lames)
            double hem = Spec("hem"), tilt = flap ? Spec("tilt") : 0.35 * Spec("tilt"), bow = flap ? Spec("bow") : Math.Max(0.045, Spec("bow"));
            bool field = flap && tile != null && !laced;
            double fieldBand = 0, fieldRound = 0, fieldUp = 0;
            if (field)
            {
                fieldBand = ArmourDetail.DetailArmour(tile).Get("band").Number;
                double[] size = DetailMaps.TileSize(tile);
                fieldRound = size[0];
                fieldUp = size[1];
            }
            // [role (null: the rows'), bound, lift] of each pass
            var passes = flap
                ? new[] { (role: !paint.Get("edge").IsNull ? paint.Get("edge").Text : paint.Get("base").AsString(), bound: 0.0, lift: 0.0), (role: paint.Get("base").AsString(), bound: Spec("bound"), lift: tilt * 0.3) }
                : new[] { (role: (string)null, bound: 0.0, lift: 0.0) };
            foreach (var (role, bound, lift) in passes)
                for (int lame = 0; lame < lames; lame++)
                {
                    int start = mesh.Count;
                    var grid = new double[2][][];
                    for (int foot = 0; foot < 2; foot++)
                    {
                        grid[foot] = new double[columns + 1][];
                        for (int column = 0; column <= columns; column++)
                        {
                            double share = (column / (double)columns) * 2 - 1;
                            double reach = length * (1 - hem * JsMath.Pow(share, 4));
                            double down = Math.Min(reach - bound, Math.Max(bound, ((lame + foot) / (double)lames) * reach));
                            double along = share * (half - bound);
                            grid[foot][column] = Point((down / length) * last, along, clear + lift + (foot != 0 || flap ? 0 : tilt) - bow * JsMath.Pow(along / half, 2));
                        }
                    }
                    AddGrid(mesh, rings, grid, role ?? (laced ? rowRoles[0] : rowRoles[lame % rowRoles.Count]), NoBones);
                    if (field && bound != 0)
                        for (int index = 0; index < 2 * (columns + 1); index++)
                        {
                            double share = ((index % (columns + 1)) / (double)columns) * 2 - 1;
                            double reach = length * (1 - hem * JsMath.Pow(share, 4));
                            double down = Math.Min(reach - bound, Math.Max(bound, ((lame + (index > columns ? 1 : 0)) / (double)lames) * reach));
                            mesh.Uvs[start + index] = new[] { fieldBand + (((index % (columns + 1)) / (double)columns) * 2 * (half - bound)) / fieldRound, (length - down) / fieldUp };
                        }
                    if (!laced || lame == 0) continue;
                    for (int index = 0; index < 2 * (columns + 1); index++)
                        mesh.Uvs[start + index] = new[] { lacedSpec.Get("band").Number + ((index % (columns + 1)) / (double)columns) * across, (lames - lame - (index > columns ? 1 : 0)) / lacedSpec.Get("rows").Number };
                }
            mesh.Body = 0;
            D3 axis = Sub(rings[last].Center, rings[0].Center);
            mesh.Boards.Add(new ArmourBoard
            {
                From = first, To = mesh.Count, Origin = rings[0].Center, Axis = D3.Normalize(axis), Length = D3.Length(axis), Fore = rings[0].DepthAxis, Out = Scale(rings[0].WidthAxis, outer),
                Half = half, Bow = bow, Clear = clear, Over = flap ? Spec("over") : 0.6 * Spec("over"), Give = flap ? Spec("give") : 1.1,
            });
        }

        // ==================================================================================================================== laced shells

        /// <summary>lacedShell: laced lamellar as a shell carrying a laced tile's maps: one loft over the piece in rows of the tile's own height.</summary>
        internal static void LacedShell(ArmourMesh mesh, ArmourRings rings, double inflate, Func<int, int, string> roleOf, BonesFunc bones, int sides, string style, HolesFunc holes = null)
        {
            DressValue spec = LoftTable.Get("lamellae");
            DressValue tile = ArmourDetail.DetailArmour(style);
            double tileBand = tile.Get("band").Number, tileRows = tile.Get("rows").Number;
            RingMeasure measure = ArmourDetail.MeasureRings(rings, inflate);
            double across = Math.Max(1, Js.Round(measure.Girth / (tile.Get("columns").Number * tile.Get("pitch").Number)));
            int rows = (int)Math.Max(1, Js.Round(measure.Length / tile.Get("row").Number));
            int last = rings.Count - 1;
            double low = inflate + spec.Get("lift").Number;
            double high = inflate + spec.Get("lift").Number + spec.Get("tilt").Number;
            bool hangsTile = Js2.Truthy(tile.Get("hangs"));
            var shell = new ArmourRings();
            void Add(int up, double outward, string role, int body, int[] panelBodies)
            {
                double place = ((double)up / rows) * last;
                ArmourRing r = RingAt(rings, measure.Rising ? place : last - place);
                r.Out = outward;
                r.V = up / tileRows;
                r.Role = role;
                if (body != 0 || panelBodies != null) { r.Body = body; r.Panels = panelBodies; }
                shell.Add(r);
            }
            ArmourRing first = rings[0];
            string rowsKind = first.HasBody ? (mesh.Kinds.TryGetValue(first.Panels != null ? first.Panels[0] : first.Body, out string k) ? k : null) : null;
            bool rowsStiff = rowsKind != null && rowsKind != "plate";
            int panels = first.Panels != null ? first.Panels.Length : 0;
            BodyFall hangs = null;
            if (rowsStiff) mesh.BodyFall.TryGetValue(first.Panels != null ? first.Panels[0] : first.Body, out hangs);
            for (int row = 0; row < rows; row++)
            {
                int body = 0;
                int[] panelBodies = null;
                if (rowsStiff)
                {
                    if (panels != 0)
                    {
                        panelBodies = new int[panels];
                        for (int i = 0; i < panels; i++) panelBodies[i] = mesh.StiffBody(rowsKind);
                    }
                    else body = mesh.StiffBody(rowsKind);
                }
                if (hangs != null && (body != 0 || panelBodies != null))
                {
                    double middle = ((row + 0.5) / rows) * last;
                    double share = FallShare(hangs.Top, hangs.Hem, RingAt(rings, measure.Rising ? middle : last - middle).T);
                    foreach (int each in panelBodies ?? new[] { body })
                        mesh.BodyFall[each] = new BodyFall { Give = hangs.Give, Bend = hangs.Bend, Share = share, Top = hangs.Top, Hem = hangs.Hem };
                }
                Add(row, hangsTile ? high : low, roleOf(row, rows), body, panelBodies);
                Add(row + 1, hangsTile ? low : high, roleOf(row, rows), body, panelBodies);
            }
            if (!measure.Rising) shell.Reverse();
            Loft(mesh, shell, sides, paint: (ring, angle, index, step) => ring.Role, inflate: inflate, shape: (ring, angle) => ring.Out / inflate, capStart: false, capEnd: false, bones: bones,
                uv: new UvMaker((ring, share, index, step) => new[] { tileBand + share * across, ring.V }), holes: holes);
        }

        /// <summary>placeAlong: where along a measured run (a fractional ring index) it has gone `distance` (m) from its first ring.</summary>
        private static double PlaceAlong(RingMeasure measure, double distance)
        {
            double[] along = measure.Along;
            for (int index = 1; index < along.Length; index++)
                if (along[index] >= distance) return index - 1 + (distance - along[index - 1]) / Math.Max(1e-9, along[index] - along[index - 1]);
            return along.Length - 1;
        }

        /// <summary>harnessEdgesOn: a plate harness piece's two edges (detailmaps.js `harnessEdge`): a band at each end of the run wearing the edge strip.</summary>
        internal static void HarnessEdgesOn(ArmourMesh mesh, ArmourRings rings, double inflate, int sides, BonesFunc bones = null)
        {
            bones ??= NoBones;
            DressValue spec = LoftTable.Get("harnessEdge");
            RingMeasure measure = ArmourDetail.MeasureRings(rings, inflate);
            double depth = Math.Min(spec.Get("depth").Number, measure.Length * spec.Get("most").Number);
            int last = rings.Count - 1;
            double[] edgePlaces = { 0, last };
            double[] innerPlaces = { PlaceAlong(measure, depth), PlaceAlong(measure, measure.Length - depth) };
            for (int pair = 0; pair < 2; pair++)
            {
                double edgePlace = edgePlaces[pair], innerPlace = innerPlaces[pair];
                ArmourRing edge = RingAt(rings, edgePlace);
                ArmourRing inner = RingAt(rings, innerPlace);
                double[] places = edgePlace == 0 ? new[] { edgePlace, innerPlace } : new[] { innerPlace, edgePlace };
                bool fitted = mesh.HasRingOf;
                int start = mesh.Count;
                mesh.HasRingOf = false;
                var run = edgePlace == 0 ? new ArmourRings { edge, inner } : new ArmourRings { inner, edge };
                Loft(mesh, run, sides, color: "steel", inflate: inflate + spec.Get("lift").Number, capStart: false, capEnd: false, bones: bones, uv: ArmourDetail.StripUv(run, edgePlace == 0 ? 0 : 1, inflate));
                mesh.HasRingOf = fitted;
                if (!fitted) continue;
                int stride = (mesh.Count - start) / 2;
                for (int vertex = start; vertex < start + stride * 2; vertex++)
                {
                    int row = (vertex - start) / stride;
                    mesh.GridRing[vertex] = row == 0 ? (edgePlace == 0 ? edge : inner) : (edgePlace == 0 ? inner : edge);
                    RidePiece(mesh, rings, places[row], (((vertex - start) % stride) / (double)sides) * Math.PI * 2, vertex);
                }
            }
        }

        // ==================================================================================================================== laminated plate

        /// <summary>
        /// lamesOn: laminated plate: `paint.lames` bands along the piece, each its own ring of faces standing out at one edge over the next band, a dark
        /// line (always steel2, :2029: the paint's `base` is not read), rivet heads.
        /// </summary>
        internal static void LamesOn(ArmourMesh mesh, ArmourRings rings, double inflate, double lamesCount, BonesFunc bones)
        {
            DressValue spec = LoftTable.Get("lames");
            double steps = spec.Get("steps").Number, overlap = spec.Get("overlap").Number, lift = spec.Get("lift").Number, tilt = spec.Get("tilt").Number;
            double edgeShare = spec.Get("edge").Number, rivets = spec.Get("rivets").Number, rivetSize = spec.Get("rivet").Number;
            double span = (rings.Count - 1) / lamesCount;
            double Turn(double step) => (step / steps) * Math.PI * 2;
            int outer = mesh.Body;
            for (int lame = 0; lame < lamesCount; lame++)
            {
                mesh.Body = mesh.StiffBody("rows");
                double from = lame * span;
                double to = Math.Min(rings.Count - 1, (lame + 1 + overlap) * span);
                double Out(double u) => inflate + lift + tilt * (1 - u);
                double edgeTo = from + edgeShare * span;
                for (int step = 0; step < steps; step++)
                {
                    double a = Turn(step), b = Turn(step + 1);
                    AddPatch(mesh, rings, new[] { Corner(from, a, Out(0)), Corner(from, b, Out(0)), Corner(to, b, Out(1)), Corner(to, a, Out(1)) }, "steel", bones);
                    AddPatch(mesh, rings, new[] { Corner(from, a, Out(0) + 0.004), Corner(from, b, Out(0) + 0.004), Corner(edgeTo, b, Out(edgeShare) + 0.004), Corner(edgeTo, a, Out(edgeShare) + 0.004) }, "steel2", bones);
                }
                double at = from + span * 0.55;
                for (int rivet = 0; rivet < rivets; rivet++)
                {
                    double angle = ((rivet + 0.5) / rivets) * Math.PI * 2;
                    double up = Out(0.55) + 0.008;
                    AddPatch(mesh, rings, new[]
                    {
                        Corner(at - span * 0.12, angle - rivetSize, up), Corner(at - span * 0.12, angle + rivetSize, up),
                        Corner(at + span * 0.12, angle + rivetSize, up), Corner(at + span * 0.12, angle - rivetSize, up),
                    }, "gold", bones);
                }
            }
            mesh.Body = outer;
        }

        /// <summary>tassetOn: `lames` plates over the front and outer side of a thigh (`outer` 1 for the left, -1 the right), each its own sheet and a little further out than the one above.</summary>
        internal static void TassetOn(ArmourMesh mesh, ArmourRings rings, double outer, double lames)
        {
            DressValue spec = LoftTable.Get("tasset");
            double outward = spec.Get("outward").Number, arc = spec.Get("arc").Number, inflate = spec.Get("inflate").Number, step = spec.Get("step").Number;
            int steps = (int)spec.Get("steps").Number;
            int last = rings.Count - 1;
            double centre = outer * outward;
            for (int lame = 0; lame < lames; lame++)
            {
                double top = (last * lame) / lames, bottom = Math.Min(last, (last * (lame + 1.25)) / lames);
                double outAt = inflate + step * lame;
                double[] placesOf = { top, (top + bottom) / 2, bottom };
                var grid = new double[3][][];
                for (int row = 0; row < 3; row++)
                {
                    grid[row] = new double[steps + 1][];
                    for (int s = 0; s <= steps; s++)
                    {
                        double angle = centre - arc / 2 + (arc * s) / steps;
                        grid[row][s] = Corner(placesOf[row], angle, outAt + 0.03 * row);
                    }
                }
                mesh.Body = mesh.StiffBody("plate");
                AddGrid(mesh, rings, grid, lame % 2 != 0 ? "steel2" : "steel", NoBones);
                mesh.Body = 0;
            }
        }

        /// <summary>breastplateOn: a ridged breastplate's front, drawn sharp over the plate beneath (the two halves, rivets, straps, the sprays of flutes, the lance rest).</summary>
        internal static void BreastplateOn(ArmourMesh mesh, ArmourRings rings, double inflate, ShapeFunc shape, double[] range, bool lanceRest, DressValue sprays, BonesFunc bones)
        {
            DressValue spec = LoftTable.Get("ridgedFront");
            double lift0 = spec.Get("lift").Number;
            double width = L("ridged.width") * 1.6;
            double from = PlaceAt(rings, range[0]);
            double to = PlaceAt(rings, range[1]);
            int rows = (int)Math.Max(2, Js.Round((to - from) * spec.Get("rows").Number));
            int stepsFront = (int)spec.Get("steps").Number;
            double Out(double place, double angle, double lift) => inflate * shape(RingAt(rings, place), angle) + lift;
            foreach (int side in new[] { 1, -1 })
            {
                var grid = new double[rows + 1][][];
                for (int row = 0; row <= rows; row++)
                {
                    double place = from + ((to - from) * row) / rows;
                    grid[row] = new double[stepsFront + 1][];
                    for (int step = 0; step <= stepsFront; step++)
                    {
                        double angle = (side * width * step) / stepsFront;
                        grid[row][step] = Corner(place, angle, Out(place, angle, lift0));
                    }
                }
                AddGrid(mesh, rings, grid, "steel", bones);
            }
            void Square(double place, double angle, double half, string role, double lift)
            {
                AddPatch(mesh, rings, new[]
                {
                    Corner(place - half * 0.6, angle - half, Out(place, angle, lift)), Corner(place - half * 0.6, angle + half, Out(place, angle, lift)),
                    Corner(place + half * 0.6, angle + half, Out(place, angle, lift)), Corner(place + half * 0.6, angle - half, Out(place, angle, lift)),
                }, role, bones);
            }
            double neck = to - 0.35, hem = from + 0.35;
            int rivetsNeck = (int)spec.Get("rivetsNeck").Number, rivetsHem = (int)spec.Get("rivetsHem").Number;
            double rivet = spec.Get("rivet").Number;
            for (int index = 0; index < rivetsNeck; index++) Square(neck, -width * 0.8 + (1.6 * width * index) / (rivetsNeck - 1), rivet, "gold", lift0 * 2);
            for (int index = 0; index < rivetsHem; index++) Square(hem, -width + (2 * width * index) / (rivetsHem - 1), rivet, "gold", lift0 * 2);
            double strapAt = spec.Get("strapAt").Number, strapWidth = spec.Get("strapWidth").Number;
            foreach (int side in new[] { 1, -1 })
            {
                double angle = side * strapAt;
                AddPatch(mesh, rings, new[]
                {
                    Corner(to - 1.2, angle - strapWidth, Out(to - 1.2, angle, lift0 * 2)), Corner(to - 1.2, angle + strapWidth, Out(to - 1.2, angle, lift0 * 2)),
                    Corner(to, angle + strapWidth, Out(to, angle, lift0 * 2)), Corner(to, angle - strapWidth, Out(to, angle, lift0 * 2)),
                }, "leather", bones);
                Square(to - 0.9, angle, rivet * 1.2, "gold", lift0 * 3);
            }
            if (sprays != null)
            {
                double spraysFrom = sprays.Get("from").Number, spraysTo = sprays.Get("to").Number, rib = sprays.Get("rib").Number;
                DressValue fan = sprays.Get("fan");
                foreach (int side in new[] { 1, -1 })
                    for (int flute = 1; flute <= sprays.Get("sprays").Number; flute++)
                    {
                        const int pieces = 5;
                        double[] At(double share) => new[] { from + (to - from) * (spraysFrom + (spraysTo - spraysFrom) * share), side * flute * (fan[0].Number + (fan[1].Number - fan[0].Number) * share * share) };
                        for (int piece = 0; piece < pieces; piece++)
                        {
                            double[] p0a0 = At((double)piece / pieces), p1a1 = At((double)(piece + 1) / pieces);
                            double p0 = p0a0[0], a0 = p0a0[1], p1 = p1a1[0], a1 = p1a1[1];
                            AddPatch(mesh, rings, new[]
                            {
                                Corner(p0, a0 - rib, Out(p0, a0, lift0 * 1.5)), Corner(p0, a0 + rib, Out(p0, a0, lift0 * 1.5)),
                                Corner(p1, a1 + rib, Out(p1, a1, lift0 * 1.5)), Corner(p1, a1 - rib, Out(p1, a1, lift0 * 1.5)),
                            }, "steel2", bones);
                        }
                    }
            }
            if (lanceRest)
            {
                DressValue rest = spec.Get("lanceRest");
                double angle = -Hacs.Sim.SimSpace.Side * rest[0].Number, at = rest[1].Number, acrossRest = rest[2].Number, high = rest[3].Number, stand = rest[4].Number;
                double place = from + (to - from) * at;
                string role = sprays != null ? "gold" : "steel";
                double[] CornerOf(double up, double round, double lift) => Corner(place + up * high, angle + round * acrossRest, Out(place, angle, lift));
                void Face(params double[][] cs)
                {
                    var corners = new double[cs.Length][];
                    for (int i = 0; i < cs.Length; i++) corners[i] = CornerOf(cs[i][0], cs[i][1], cs[i][2]);
                    AddPatch(mesh, rings, corners, role, bones);
                }
                Face(new[] { -3, -1, lift0 * 2 }, new[] { -3, 1, lift0 * 2 }, new[] { 3, 1, lift0 * 2 }, new[] { 3, -1, lift0 * 2 });
                Face(new[] { -1, -1, lift0 }, new[] { -1, 1, lift0 }, new[] { -1, 1, stand }, new[] { -1, -1, stand });
                Face(new[] { 1, -1, stand }, new[] { 1, 1, stand }, new[] { 1, 1, lift0 }, new[] { 1, -1, lift0 });
                Face(new[] { -1, -1, stand }, new[] { -1, 1, stand }, new[] { 1, 1, stand }, new[] { 1, -1, stand });
                foreach (int round in new[] { -1, 1 }) Face(new[] { -1, round, lift0 }, new[] { -1, round, stand }, new[] { 1, round, stand }, new[] { 1, round, lift0 });
            }
        }

        /// <summary>ropedBorders: a breastplate's brass border at its hem, round the waist: its own strip of faces over the plate.</summary>
        internal static void RopedBorders(ArmourMesh mesh, ArmourRings rings, double inflate, ShapeFunc shape, double[] range, BonesFunc bones)
        {
            double lift = L("ridgedFront.lift") * 1.5;
            int steps = (int)L("sides");
            double[] places = { PlaceAt(rings, range[0]), PlaceAt(rings, range[0] + 2 * L("ridged.rope")) };
            var grid = new double[2][][];
            for (int p = 0; p < 2; p++)
            {
                grid[p] = new double[steps + 1][];
                for (int step = 0; step <= steps; step++)
                {
                    double angle = ((double)step / steps) * Math.PI * 2;
                    grid[p][step] = Corner(places[p], angle, inflate * shape(RingAt(rings, places[p]), angle) + lift);
                }
            }
            AddGrid(mesh, rings, grid, "gold", bones);
        }

        /// <summary>gorgetBorder: a harness's brass border round its gorget's foot.</summary>
        internal static void GorgetBorder(ArmourMesh mesh, ArmourRings rings)
        {
            DressValue spec = LoftTable.Get("harnessEdge");
            int steps = (int)L("sides");
            double lift = 1 + spec.Get("lift").Number / rings[0].Depth;
            double[] places = { 0, PlaceAlong(ArmourDetail.MeasureRings(rings, 1), spec.Get("depth").Number) };
            var grid = new double[2][][];
            for (int p = 0; p < 2; p++)
            {
                grid[p] = new double[steps + 1][];
                for (int step = 0; step <= steps; step++)
                {
                    double angle = ((double)step / steps) * Math.PI * 2;
                    double off = Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle)));
                    grid[p][step] = Corner(places[p], angle, lift * (1 + L("ridged.ridge") * Math.Max(0, 1 - off / L("ridged.width"))));
                }
            }
            AddGrid(mesh, rings, grid, "gold", NoBones);
        }

        /// <summary>splintsOn: splints (`paint.splints`: shino) and the cords that tie the guard on (`paint.tie`).</summary>
        internal static void SplintsOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            DressValue spec = LoftTable.Get("splints");
            int last = rings.Count - 1;
            double splints = paint.Get("splints").Number;
            double over = spec.Get("over").Number;
            double pitch = (2 * over) / splints;
            double half = (pitch * spec.Get("wide").Number) / 2;
            double outward = inflate + spec.Get("lift").Number;
            for (int splint = 0; splint < splints; splint++)
            {
                double angle = -over + (splint + 0.5) * pitch;
                for (int index = 0; index < last; index++)
                    AddPatch(mesh, rings, new[] { Corner(index, angle - half, outward), Corner(index, angle + half, outward), Corner(index + 1, angle + half, outward), Corner(index + 1, angle - half, outward) }, "steel", bones);
            }
            if (!Js2.Truthy(paint.Get("tie"))) return;
            double tied = inflate + spec.Get("tieLift").Number;
            DressValue ties = spec.Get("ties");
            double tie = spec.Get("tie").Number;
            int steps = (int)spec.Get("steps").Number;
            for (int t = 0; t < ties.Count; t++)
            {
                double share = ties[t].Number;
                double from = (share - tie) * last, to = (share + tie) * last;
                for (int step = 0; step < steps; step++)
                {
                    double a = ((double)step / steps) * Math.PI * 2 - Math.PI, b = ((double)(step + 1) / steps) * Math.PI * 2 - Math.PI;
                    AddPatch(mesh, rings, new[] { Corner(from, a, tied), Corner(from, b, tied), Corner(to, b, tied), Corner(to, a, tied) }, paint.Get("tie").Text, bones);
                }
            }
        }

        /// <summary>(Unity) How far over the trunk piece it is laid on a kit's strap stands (of the body's girth, over the piece's inflation).</summary>
        internal const double StrapStand = 0.03;

        /// <summary>stripOn (:2452): a strap or a cord laid over a piece, from [place along the rings, angle] to another, `width` rad round the piece, `out` times its radius.</summary>
        internal static void StripOn(ArmourMesh mesh, IList<ArmourRing> rings, double[] from, double[] to, double width, double out_, string role, BonesFunc bones)
        {
            // (Unity: 16 lengths, not 8, so a strap bends with the piece under it as it runs round the back and the flank)
            const int steps = 16;
            for (int step = 0; step < steps; step++)
            {
                double a = (double)step / steps;
                double b = (double)(step + 1) / steps;
                double placeA = from[0] + (to[0] - from[0]) * a;
                double placeB = from[0] + (to[0] - from[0]) * b;
                double angleA = from[1] + (to[1] - from[1]) * a;
                double angleB = from[1] + (to[1] - from[1]) * b;
                AddPatch(mesh, rings, new[] { new[] { placeA, angleA - width / 2, out_ }, new[] { placeA, angleA + width / 2, out_ }, new[] { placeB, angleB + width / 2, out_ }, new[] { placeB, angleB - width / 2, out_ } }, role, bones);
            }
        }

        /// <summary>notedPiece: a lofted piece noted for laying faces on afterwards. (Its left is his left, which the rings' angle goes away from: a robe's left front lies over its right.)</summary>
        internal static NotedPiece NotedPiece(ArmourMesh mesh, ArmourRings rings, Action<ArmourRings> build)
        {
            int from = mesh.Count, corner = mesh.Indices.Count;
            build(rings);
            D3 up = D3.Normalize(Sub(rings[rings.Count - 1].Center, rings[0].Center));
            return new NotedPiece { Rings = rings, From = from, To = mesh.Count, CornerFrom = corner, CornerTo = mesh.Indices.Count, Origin = rings[0].Center, Up = up, Left = Scale(rings[0].WidthAxis, -Hacs.Sim.SimSpace.Side), Ahead = rings[0].DepthAxis };
        }
    }
}
