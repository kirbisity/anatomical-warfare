using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The lofted armour's build (src/loftbody.js buildLoftBodySteps and the helpers its pieces use), up to the golden's `pre` stage: every
    /// piece of the outfit lofted over the body's rings, before the base skin is added. This file: the ring and loft machinery
    /// (loft :1009, along :1194, ringAt :1582, the stiff bodies :734-786, the tile and cloth coordinates).
    /// </summary>
    internal static partial class ArmourLoft
    {
        /// <summary>loftbody.js LOFT.</summary>
        private static DressValue LoftTable => LoftData.Shared.Loft;
        /// <summary>LOFT's value at a dotted path (a number).</summary>
        private static double L(string path) => LoftTable.Find(path).Number;

        // ---- vec (pose.js)
        private static D3 Add(in D3 a, in D3 b) => D3.Add(a, b);
        private static D3 Sub(in D3 a, in D3 b) => D3.Sub(a, b);
        private static D3 Scale(in D3 a, double s) => D3.Scale(a, s);
        private static D3 Lerp(in D3 a, in D3 b, double t) => new D3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        // ==================================================================================================================== stiff bodies

        /// <summary>stiffnessOf: how a piece moves on the body, by what it is made of ('plate', 'rows', 'coat', 'boned', or null: it follows the body).</summary>
        internal static string StiffnessOf(DressValue paint)
        {
            if (paint != null && paint.IsString) return LoftRoles.PlatePaints.Contains(paint.Text) ? "plate" : null;
            if (!Js2.Truthy(paint) || !paint.IsObject || Js2.Truthy(paint.Get("mail"))) return null;
            string material = PaintPieces.PieceMaterial(paint);
            if (material == "studded") return "coat";
            if (material == "lamellae" || material == "scales" || material == "kozane") return "rows";
            if (material == "boned") return "boned";
            if (Js2.Truthy(paint.Get("lames"))) return "rows";
            DressValue rows = paint.Get("rows");
            if (rows.IsArray) for (int i = 0; i < rows.Count; i++) if (rows[i].IsString && LoftRoles.PlatePaints.Contains(rows[i].Text)) return "rows";
            return material == "steel" || material == "armor" ? "plate" : null;
        }

        /// <summary>stiffen: make a piece's rings stiff (`kind`: stiffnessOf); whatever is lofted on them afterwards belongs to the ring's body.</summary>
        internal static ArmourRings Stiffen(ArmourMesh mesh, ArmourRings rings, string kind, int panels = 0, bool hung = false, double hangGive = 0, double hangBend = 0)
        {
            if (kind == null) return rings;
            foreach (ArmourRing ring in rings) ring.Kind = hung ? "panel" : kind;
            if (hung)
            {
                // (a coat's skirt cut into panels hung from the waist: a body to each panel, hem to waist, one list every ring shares)
                var down = new int[panels];
                for (int i = 0; i < panels; i++) down[i] = mesh.StiffBody("panel");
                foreach (ArmourRing ring in rings) { ring.Body = 0; ring.Panels = down; }
                return rings;
            }
            int whole = kind == "plate" ? mesh.StiffBody(kind) : 0;
            foreach (ArmourRing ring in rings)
            {
                if (whole != 0) { ring.Body = whole; ring.Panels = null; }
                else if (panels != 0)
                {
                    ring.Panels = new int[panels];
                    for (int i = 0; i < panels; i++) ring.Panels[i] = mesh.StiffBody(kind);
                    ring.Body = 0;
                }
                else { ring.Body = mesh.StiffBody(kind); ring.Panels = null; }
            }
            if (hangGive != 0 && whole == 0 && mesh.Stiffens)
            {
                double top = double.NegativeInfinity, hem = double.PositiveInfinity;
                foreach (ArmourRing ring in rings) { top = Math.Max(top, ring.T); hem = Math.Min(hem, ring.T); }
                foreach (ArmourRing ring in rings)
                {
                    var fall = new BodyFall { Give = hangGive, Bend = hangBend, Share = FallShare(top, hem, ring.T), Top = top, Hem = hem };
                    if (ring.Panels != null) foreach (int body in ring.Panels) mesh.BodyFall[body] = fall;
                    else mesh.BodyFall[ring.Body] = fall;
                }
            }
            return rings;
        }

        /// <summary>hangingRows: a hanging piece of rows wearing `tile`: its give and bend (give 0: none).</summary>
        internal static void HangingRows(string tile, out double give, out double bend)
        {
            give = tile != null ? Js2.Num(LoftTable.Get("armourGive").Get(tile), 0) : 0;
            bend = give != 0 ? Js2.Num(LoftTable.Get("armourRows").Get("bend").Get(tile), 1) : 0;
        }

        /// <summary>fallShare: how far down a piece hanging from `top` to `hem` a place at `t` lies: 0 at the top, 1 at the hem.</summary>
        internal static double FallShare(double top, double hem, double t) => top - hem > 1e-6 ? Math.Max(0, Math.Min(1, (top - t) / (top - hem))) : 0;

        /// <summary>bodyAt: the stiff body a point at `angle` round a ring belongs to (0: none): the piece being built as one, else the ring's.</summary>
        internal static int BodyAt(ArmourMesh mesh, ArmourRing ring, double angle)
        {
            if (mesh.Body != 0) return mesh.Body;
            if (ring.Panels == null) return ring.Body;
            double turn = angle / (Math.PI * 2);
            int count = ring.Panels.Length;
            return ring.Panels[(int)(Math.Floor((turn - Math.Floor(turn)) * count) % count)];
        }

        // ==================================================================================================================== rings

        /// <summary>along: rings along a straight run from a to b, oriented by a frame's forward axis; `stops` (if given) the list of t.</summary>
        internal static ArmourRings Along(in D3 a, in D3 b, in D3 forward, int count, double from, double to, Func<double, double> depthAt, Func<double, double> widthAt, Func<double, double> offsetAt = null, double[] stops = null)
        {
            D3 axis = D3.Normalize(Sub(b, a));
            D3 depthAxis = D3.Normalize(Sub(forward, Scale(axis, D3.Dot(forward, axis))));
            D3 widthAxis = D3.Cross(axis, depthAxis);
            double length = D3.Length(Sub(b, a));
            var rings = new ArmourRings();
            int last = stops != null ? stops.Length - 1 : count;
            for (int index = 0; index <= last; index++)
            {
                double t = stops != null ? stops[index] : from + ((to - from) * index) / count;
                D3 center = Add(Add(a, Scale(axis, t * length)), Scale(depthAxis, offsetAt != null ? offsetAt(t) : 0));
                rings.Add(new ArmourRing { T = t, Center = center, DepthAxis = depthAxis, WidthAxis = widthAxis, Depth = depthAt(t), Width = widthAt(t) });
            }
            return rings;
        }

        /// <summary>ringProfiles (:3212): a skin part's depth, width and offset at a t, from the ring its builder makes there (`ringAt(t)`).</summary>
        internal static SkinPartShape RingProfiles(string name, Func<double, ArmourRing> ringAt, D3 a, D3 b, D3 forward)
        {
            D3 axis = D3.Normalize(Sub(b, a));
            double length = D3.Length(Sub(b, a));
            D3 depthAxis = D3.Normalize(Sub(forward, Scale(axis, D3.Dot(forward, axis))));
            return new SkinPartShape
            {
                Name = name, A = a, B = b, Forward = forward, Depth = t => ringAt(t).Depth, Width = t => ringAt(t).Width,
                Offset = t => D3.Dot(Sub(ringAt(t).Center, Add(a, Scale(axis, t * length))), depthAxis),
            };
        }

        /// <summary>ringAt: a ring at a fractional place along a run of rings: its centre, axes and size between its neighbours.</summary>
        internal static ArmourRing RingAt(IList<ArmourRing> rings, double place)
        {
            int index = (int)Math.Max(0, Math.Min(rings.Count - 2, Math.Floor(place)));
            double share = place - index;
            ArmourRing a = rings[index], b = rings[index + 1];
            double Mix(double x, double y) => x + (y - x) * share;
            ArmourRing near = share < 0.5 ? a : b;
            return new ArmourRing { T = Mix(a.T, b.T), Center = Lerp(a.Center, b.Center, share), DepthAxis = a.DepthAxis, WidthAxis = a.WidthAxis, Depth = Mix(a.Depth, b.Depth), Width = Mix(a.Width, b.Width), Body = near.Body, Panels = near.Panels };
        }

        /// <summary>onRing: a point on a ring's surface at `angle` (0 at the front), `out` times its radius.</summary>
        internal static D3 OnRing(ArmourRing ring, double angle, double outward) =>
            Add(ring.Center, Add(Scale(ring.DepthAxis, PageMath.Cos(angle) * ring.Depth * outward), Scale(ring.WidthAxis, PageMath.Sin(angle) * ring.Width * outward)));

        /// <summary>placeAt (:3095): the fractional ring index at which t falls along a run.</summary>
        internal static double PlaceAt(IList<ArmourRing> rings, double t)
        {
            for (int index = 0; index < rings.Count - 1; index++)
            {
                double a = rings[index].T, b = rings[index + 1].T;
                if ((t - a) * (t - b) <= 0) return index + (a == b ? 0 : (t - a) / (b - a));
            }
            return Math.Abs(t - rings[0].T) < Math.Abs(t - rings[rings.Count - 1].T) ? 0 : rings.Count - 1;
        }

        // ==================================================================================================================== loft

        /// <summary>The roles a ring's `paint` gives over its rings and sides (loft's check for a loft all of steel).</summary>
        private static bool AllRoles(PaintFunc paint, IList<ArmourRing> rings, int sides, HashSet<string> set)
        {
            for (int index = 0; index < rings.Count; index++)
                for (int step = 0; step < sides; step++)
                    if (!set.Contains(paint(rings[index], (step / (double)sides) * Math.PI * 2, index, step))) return false;
            return true;
        }

        private static PaintFunc Role(string role) => (ring, angle, index, step) => role;

        /// <summary>loft: add one loft to the mesh arrays. `color` a role, or `paint` a function of the ring, angle, ring index and step.</summary>
        internal static void Loft(ArmourMesh mesh, ArmourRings rings, int sides, string color = "skin", PaintFunc paint = null, bool capStart = true, bool capEnd = true,
            double inflate = 1, BonesFunc bones = null, ShapeFunc shape = null, UvMaker uv = null, string part = null, HolesFunc holes = null, double? weighAt = null, ArcFunc arc = null)
        {
            int start = mesh.Count;
            if (mesh.HasRingOf)
                foreach (ArmourRing ring in rings)
                {
                    if (ring.Piece < 0) { ring.Piece = start; ring.Place = mesh.Place; }
                    // (`mesh.ringPoints ??= new Map()`: made by the first loft of a fitted mesh, which ridePiece asks after.)
                    mesh.RingPointsMade = true;
                    mesh.RingPoints[ring] = new List<int>();
                    if (rings.Over) ring.Over = true;
                    if (holes != null) ring.Torn = true;
                }
            PaintFunc paintOf = paint ?? Role(color);
            BonesFunc bonesOf = bones ?? ((ring, front) => null);
            if (uv == null && mesh.SteelUv && holes == null)
            {
                bool steel = AllRoles(paintOf, rings, sides, LoftRoles.Steel);
                if (steel) uv = ArmourDetail.TileUv(rings, inflate, mesh.SteelTile ?? "plate");
                else if (mesh.ShellTile != null && AllRoles(paintOf, rings, sides, LoftRoles.Shell)) uv = ArmourDetail.TileUv(rings, inflate, mesh.ShellTile);
            }
            if (uv == null && mesh.ClothOf != null) uv = ClothLoftUv(mesh, rings, sides, inflate, paintOf);
            int stride = uv != null || arc != null ? sides + 1 : sides;
            double AngleOf(ArmourRing ring, int step)
            {
                if (arc == null) return (step / (double)sides) * Math.PI * 2;
                arc(ring, out double from, out double to);
                return from + ((to - from) * step) / sides;
            }
            if (uv != null && uv.Worn != null) mesh.WornTiles.Add(new WornTile { Start = start, Rows = rings.Count, Stride = stride, Tile = uv.Worn });
            bool[] gone = holes != null ? TornQuads(rings, sides, holes) : null;
            for (int ringIndex = 0; ringIndex < rings.Count; ringIndex++)
            {
                ArmourRing ring = rings[ringIndex];
                for (int step = 0; step < stride; step++)
                {
                    double angle = AngleOf(ring, step);
                    double outward = inflate * (shape != null ? shape(ring, angle) : 1) * 1;
                    D3 p = Add(ring.Center, Add(Scale(ring.DepthAxis, PageMath.Cos(angle) * ring.Depth * outward), Scale(ring.WidthAxis, PageMath.Sin(angle) * ring.Width * outward)));
                    mesh.Push(p);
                    double weighed = weighAt ?? angle;
                    mesh.PushWeight(Add(ring.Center, Add(Scale(ring.DepthAxis, PageMath.Cos(weighed) * ring.Depth), Scale(ring.WidthAxis, PageMath.Sin(weighed) * ring.Width))));
                    mesh.Colors.Add(paintOf(ring, angle, ringIndex, step % sides));
                    mesh.Bones.Add(bonesOf(ring, PageMath.Cos(angle)));
                    mesh.Stiff.Add(BodyAt(mesh, ring, angle));
                    int vertex = mesh.Count - 1;
                    mesh.RingT[vertex] = ring.T;
                    mesh.RingA[vertex] = angle;
                    if (!double.IsNaN(ring.Fall) && mesh.Stiffens) mesh.Falls.Add((vertex, ring, angle, sides));
                    if (!double.IsNaN(ring.Hung)) mesh.Hung[vertex] = ring.Hung;
                    if (mesh.HasRingOf)
                    {
                        mesh.RingOf[vertex] = ring;
                        mesh.RingPoints[ring].Add(vertex);
                    }
                    if (uv != null)
                    {
                        mesh.Uvs[vertex] = uv.Fn(ring, step / (double)sides, ringIndex, step % sides);
                        if (step == sides && arc == null) mesh.Welds.Add(new[] { vertex, vertex - sides });
                    }
                }
            }
            for (int row = 0; row < rings.Count - 1; row++)
                for (int step = 0; step < sides; step++)
                {
                    if (gone != null && gone[row * sides + step]) continue;
                    int a = start + row * stride + step;
                    int b = uv != null || arc != null ? a + 1 : start + row * sides + ((step + 1) % sides);
                    mesh.Indices.Add(a); mesh.Indices.Add(b); mesh.Indices.Add(a + stride);
                    mesh.Indices.Add(b); mesh.Indices.Add(b + stride); mesh.Indices.Add(a + stride);
                }
            void Cap(int row, bool flip)
            {
                int center = mesh.Count;
                mesh.Push(rings[row].Center);
                mesh.PushWeight(rings[row].Center);
                mesh.Colors.Add(paintOf(rings[row], 0, row, 0));
                mesh.Bones.Add(bonesOf(rings[row], 0));
                mesh.Stiff.Add(BodyAt(mesh, rings[row], 0));
                mesh.RingT[center] = rings[row].T;
                mesh.RingA[center] = 0;
                if (uv != null) mesh.Uvs[center] = uv.Fn(rings[row], 0, row, 0);
                for (int step = 0; step < sides; step++)
                {
                    int a = start + row * stride + step;
                    int b = uv != null ? a + 1 : start + row * sides + ((step + 1) % sides);
                    if (flip) { mesh.Indices.Add(center); mesh.Indices.Add(b); mesh.Indices.Add(a); }
                    else { mesh.Indices.Add(center); mesh.Indices.Add(a); mesh.Indices.Add(b); }
                }
                if (mesh.HasRingOf && rings.Count > 1)
                {
                    D3 away = Sub(rings[row].Center, rings[row == 0 ? 1 : row - 1].Center);
                    double length = D3.Length(away);
                    mesh.Caps.Add(new ArmourCap { Center = center, From = start + row * stride, Count = sides, Away = Scale(away, 1 / (length == 0 || double.IsNaN(length) ? 1 : length)) });
                }
            }
            if (capStart) Cap(0, false);
            if (capEnd) Cap(rings.Count - 1, true);
            if (rings.Part != null && part == null && !(gone != null && Array.IndexOf(gone, true) >= 0))
            {
                bool skin = false;
                for (int i = start; i < mesh.Colors.Count; i++) if (mesh.Colors[i] == "skin") { skin = true; break; }
                if (!skin)
                {
                    double least = double.PositiveInfinity, most = double.NegativeInfinity;
                    foreach (ArmourRing ring in rings) { least = Math.Min(least, ring.T); most = Math.Max(most, ring.T); }
                    if (!mesh.Cover.TryGetValue(rings.Part, out List<double[]> list))
                    {
                        mesh.Cover[rings.Part] = list = new List<double[]>();
                        mesh.CoverParts.Add(rings.Part);
                    }
                    list.Add(new[] { least, most });
                }
            }
            if (part != null) throw Unported("a skin part lofted (the base mesh is the skin)");
        }

        /// <summary>tornQuads: which quads of a loft are torn away: true for gone, row by row, `sides` to a row.</summary>
        private static bool[] TornQuads(IList<ArmourRing> rings, int sides, HolesFunc holes)
        {
            var gone = new bool[Math.Max(0, rings.Count - 1) * sides];
            for (int row = 0; row < rings.Count - 1; row++)
            {
                double t = (rings[row].T + rings[row + 1].T) / 2;
                for (int step = 0; step < sides; step++) gone[row * sides + step] = holes(t, ((step + 0.5) / sides) * Math.PI * 2);
            }
            return gone;
        }

        /// <summary>clothLoftUv: a loft's cloth coordinates (detailmaps.js clothUvAt), or null where none of its roles is a material with a tile.</summary>
        private static UvMaker ClothLoftUv(ArmourMesh mesh, ArmourRings rings, int sides, double inflate, PaintFunc paint)
        {
            var materials = new Dictionary<string, string>();
            string MaterialOf(string role)
            {
                if (!materials.TryGetValue(role, out string m)) materials[role] = m = mesh.ClothOf(role) ?? "none";
                return m;
            }
            bool any = false;
            for (int index = 0; index < rings.Count && !any; index++)
                for (int step = 0; step < sides && !any; step++)
                    any = MaterialOf(paint(rings[index], (step / (double)sides) * Math.PI * 2, index, step)) != "none";
            if (!any) return null;
            RingMeasure measure = ArmourDetail.MeasureRings(rings, inflate);
            var along = new Dictionary<ArmourRing, double>();
            for (int i = 0; i < rings.Count; i++) along[rings[i]] = measure.Along[i];
            return new UvMaker((ring, share, index, step) =>
                ArmourDetail.ClothUvAt(measure, MaterialOf(paint(ring, share * Math.PI * 2, index, step)), share, along.TryGetValue(ring, out double a) ? a : 0));
        }

        /// <summary>widened (:1146): the rings each given how far the cloth lofted on it stands off (`flare`), steadily from `from` to `to`, as if none were narrower than `least` (m). Copies, the part tag kept.</summary>
        internal static ArmourRings Widened(ArmourRings rings, double from, double to, double least = 0)
        {
            int last = rings.Count - 1;
            if (last == 0) last = 1;
            var made = new ArmourRings { Part = rings.Part, Over = rings.Over };
            for (int index = 0; index < rings.Count; index++)
            {
                ArmourRing ring = rings[index].Copy();
                ring.Flare = (from + ((to - from) * index) / last) * Math.Max(1, least / Math.Max(ring.Depth, ring.Width));
                made.Add(ring);
            }
            return made;
        }

        /// <summary>bagged (:1154): the rings' cloth hangs in a flat bag behind the limb, `from` to `to` (m) deep from the first ring to the last.</summary>
        internal static ArmourRings Bagged(ArmourRings rings, double from, double to)
        {
            int last = rings.Count - 1;
            if (last == 0) last = 1;
            for (int index = 0; index < rings.Count; index++) rings[index].Hang = from + ((to - from) * index) / last;
            return rings;
        }

        /// <summary>pleated (:1160): knife pleats across the front, each `fold` (of the flare) out at its edge; `turn` -1 the other way.</summary>
        internal static ArmourRings Pleated(ArmourRings rings, double pleats, double fold, double turn = 1)
        {
            foreach (ArmourRing ring in rings) { ring.Pleats = pleats; ring.Fold = fold; ring.PleatTurn = turn; }
            return rings;
        }

        /// <summary>flattened (:1165): the cloth hangs flat and clear of the limb (`free`), `flat` times as deep as wide.</summary>
        internal static ArmourRings Flattened(ArmourRings rings, double flat)
        {
            foreach (ArmourRing ring in rings) { ring.Flat = flat; ring.Free = true; }
            return rings;
        }

        /// <summary>pleatAt (:1173): how far across its pleat (0 in the fold, 1 at the edge) a pleated ring is at `angle`; NaN where it is plain.</summary>
        internal static double PleatAt(ArmourRing ring, double angle)
        {
            if (ring.Fold == 0 || PageMath.Cos(angle) <= 0) return double.NaN;
            double across = (PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle)) / Math.PI + 0.5) * ring.Pleats;
            double share = across - Math.Floor(across);
            return ring.PleatTurn == -1 ? 1 - share : share;
        }

        /// <summary>FLARED.shape (:1181): the ring's flare, its pleat, its bag behind and its flattening.</summary>
        internal static double Flared(ArmourRing ring, double angle)
        {
            double outward = ring.Flare;
            double pleat = PleatAt(ring, angle);
            if (!double.IsNaN(pleat)) outward *= 1 + ring.Fold * (pleat - 0.5);
            if (ring.Hang != 0) outward += (ring.Hang / ring.Depth) * JsMath.Pow(Math.Max(0, -PageMath.Cos(angle)), L("sleeveBag"));
            if (ring.Flat != 0) outward /= JsMath.Hypot(PageMath.Cos(angle) / ring.Flat, PageMath.Sin(angle));
            return outward;
        }

        internal static Exception Unported(string what) => new NotSupportedException("the lofted armour does not draw " + what + " yet (loftbody.js; not in the duel's two men)");
    }
}
