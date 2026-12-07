using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The lofted armour of a man from his record alone (loftbody.js buildLoftBodySteps for the body style 'base'): his dress (the dress record
    /// read through the Sim's outfit tables), the pieces lofted (<see cref="ArmourBuild"/>, slice W1a), the base skin added and the pieces fitted to
    /// it (<see cref="FitBaseSkin"/>, <see cref="FitCloth"/>, <see cref="FitBoards"/>) and finished (<see cref="FitFinish"/>), slice W1b. A branch
    /// the duel's two men do not run throws <see cref="NotSupportedException"/>.
    /// </summary>
    public static class ArmourPipeline
    {
        private static FitSpec _spec;
        private static readonly object SpecLock = new object();

        /// <summary>The numbers of LOFT the fit and the finish read, from the build's own table (Resources/hacs-loftdata.bytes).</summary>
        public static FitSpec Spec
        {
            get
            {
                // (slice T1: under a lock, so two threads never build two)
                lock (SpecLock) return _spec ?? (_spec = new FitSpec(FitTables.FromLoft(LoftData.Shared.Loft)));
            }
        }

        /// <summary>
        /// What the build reads of a man beyond his body record, from his dress record (W0): outfitOf(inputs) (its look, kind and the set's mail gaps),
        /// factionOf(inputs), and body.js buildBody's muscleKg, statureM and normalised `exercise` (the Sim's Bodies.BuildBody on the recorded inputs).
        /// Null without the Sim's tables (<see cref="DressTables"/>).
        /// </summary>
        public static ArmourDress DressOf(DressInputs dress)
        {
            if (dress == null || !dress.Inputs.IsObject || !DressTables.Get(out Tables t, out MemoTables memo)) return null;
            var outfitInputs = new DressOutfitInputs(dress);
            OutfitWorn worn = Outfits.OutfitOf(t, memo, outfitInputs);
            string json = "{\"version\":1,\"value\":" + DressJson.Write(dress.Inputs) + "}";
            BodyInputs raw = BodyInputs.Read(Data.Parse(json, "dress")["value"], new TableLinks());
            BodyModel model = Bodies.BuildBody(t, t.Moves, memo, raw);
            return new ArmourDress
            {
                Look = worn.Look == null ? DressValue.Null : DressJson.Of(worn.Look),
                Outfit = worn.Kind,
                Faction = Outfits.FactionOf(t, memo, outfitInputs),
                // (an array of names, or a name: the krug's 'all')
                MailGaps = worn.Spec?.Gaps == null || worn.Spec.Gaps.Mail.IsNullish ? DressValue.Null
                    : worn.Spec.Gaps.Mail.Kind == JsKind.String ? DressJson.Of(worn.Spec.Gaps.Mail.Text) : DressJson.Of(worn.Spec.Gaps.Mail.Object),
                MuscleKg = model.MuscleKg ?? double.NaN,
                StatureM = model.StatureM ?? double.NaN,
                Exercise = model.Inputs.Exercise ?? double.NaN,
            };
        }

        /// <summary>
        /// Slice P1e, a kit a look: what of a man's dress shapes his armour, as text: his sex and <paramref name="dress"/>'s outfit, faction, mail gaps and look, with every
        /// colour of the look blanked (a string that is a '#' colour, or 'corner': his side's). Two men with one key wear the same pieces; they differ in their colours and
        /// in their own bodies (the record's lengths and girths, and <see cref="ArmourDress.MuscleKg"/>, StatureM and Exercise, which are the body's and not in the key).
        /// </summary>
        public static string LookKey(string sex, ArmourDress dress)
        {
            var s = new System.Text.StringBuilder();
            s.Append(sex).Append('|').Append(dress.Outfit).Append('|').Append(dress.Faction).Append('|');
            LookKey(s, dress.MailGaps);
            s.Append('|');
            LookKey(s, dress.Look);
            return s.ToString();
        }

        private static void LookKey(System.Text.StringBuilder s, DressValue v)
        {
            switch (v.Kind)
            {
                case DressKind.String:
                    if (v.Text == "corner" || (v.Text.Length > 0 && v.Text[0] == '#')) s.Append("\"\"");
                    else s.Append(DressJson.Write(v));
                    break;
                case DressKind.Array:
                    s.Append('[');
                    for (int i = 0; i < v.Items.Length; i++) { if (i > 0) s.Append(','); LookKey(s, v.Items[i]); }
                    s.Append(']');
                    break;
                case DressKind.Object:
                    s.Append('{');
                    for (int i = 0; i < v.Items.Length; i++) { if (i > 0) s.Append(','); s.Append(v.Keys[i]).Append(':'); LookKey(s, v.Items[i]); }
                    s.Append('}');
                    break;
                default: s.Append(DressJson.Write(v)); break;
            }
        }

        /// <summary>The man's lofted armour, built, fitted and finished: the arrays the renderer takes. <paramref name="rig"/>: his sex's base mesh.</summary>
        public static FitFinal Build(BodyRecord body, ArmourDress dress, BaseRig rig)
        {
            FitMesh mesh = Fitted(body, dress, rig, out ArmourParts parts);
            FitFinishInputs.LoftJoints(body, rig, out D3[] points, out BoneFrame[] frames);
            var inputs = new FitFinishInputs
            {
                Frames = frames, Points = points, Look = dress.Look, Faction = dress.Faction, Outfit = dress.Outfit,
                // (loftbody.js :5101: the painted ribs are the plain loft's, never the sculpted base's)
                Tight = dress.Look.Get("fit").AsString() == "tight", RibBand = false, HideCovered = true, HeatBoneNames = FitFinishInputs.HeatNamesOf(rig), SkinRig = rig,
            };
            return FitFinish.Run(mesh, parts, Spec, inputs);
        }

        /// <summary>The build and the fit (loftbody.js :4939-6181): the pieces lofted, the base skin added (G5a's neck under the head), the pieces fitted to it.</summary>
        public static FitMesh Fitted(BodyRecord body, ArmourDress dress, BaseRig rig, out ArmourParts parts)
        {
            ArmourMesh built = ArmourBuild.Pieces(body, dress, rig);
            FitMesh mesh = FitFromBuild.Mesh(built, out FitPart[] partList);
            parts = new ArmourParts(built, partList, dress, Spec);
            FitBaseSkin.Add(mesh, body, rig, parts, partList, Spec);
            FitCloth.Run(mesh, partList, parts, Spec, Js2.Truthy(dress.Look.Get("armor")));
            FitBoards.RidePieces(mesh);
            FitBoards.CapsFollow(mesh, Spec);
            FitBoards.ClearBoards(mesh);
            return mesh;
        }
    }

    /// <summary>
    /// What the fit asks of the skin parts, answered by the loft's own closures (`baseParts`: the sculpt profiles the pieces were lofted on) and by
    /// garmentCut (:664) for a role's cut over a part (cached by role and part, as `mesh.cutAt` is).
    /// </summary>
    public sealed class ArmourParts : IFitParts
    {
        private readonly List<SkinPartShape> _shapes;
        private readonly int[] _chestOnly;
        private readonly DressValue _look;
        private readonly string _faction, _outfit;
        private readonly FitSpec _spec;
        private readonly Dictionary<string, string> _cuts = new Dictionary<string, string>();

        public ArmourParts(ArmourMesh built, FitPart[] parts, ArmourDress dress, FitSpec spec)
        {
            _shapes = built.BaseParts;
            _chestOnly = built.ChestOnly;
            _look = dress.Look;
            _faction = dress.Faction;
            _outfit = dress.Outfit;
            _spec = spec;
        }

        public double Depth(FitPart part, double t) => _shapes[part.Index].Depth(t);
        public double Width(FitPart part, double t) => _shapes[part.Index].Width(t);
        public double Offset(FitPart part, double t) => _shapes[part.Index].Offset(t);
        public double Bulged(FitPart part, double t) => (_shapes[part.Index].Bulged ?? throw new InvalidOperationException(part.Name + " has no bulged"))(t);

        public void Bones(FitPart part, double t, double front, out int mask, out bool chestOnly)
        {
            int[] list = (_shapes[part.Index].Bones ?? throw new InvalidOperationException(part.Name + " has no bones"))(t, front);
            mask = FitFromBuild.MaskOf(list);
            chestOnly = list != null && ReferenceEquals(list, _chestOnly);
        }

        public string CutOf(string role, string part)
        {
            string key = role + "|" + part;
            if (!_cuts.TryGetValue(key, out string cut)) _cuts[key] = cut = GarmentCut(_look, role, part, _faction, _outfit, _spec);
            return cut;
        }

        /// <summary>loftbody.js garmentCut (:664): how a garment is cut where it lies: 'tight', 'loose', 'padded', 'fitted', or null for what is no garment.</summary>
        public static string GarmentCut(DressValue look, string role, string part, string faction, string outfit, FitSpec spec)
        {
            if (!spec.EasedRoles.Contains(role)) return null;
            string region = FitSpec.RegionOf(part);
            DressValue fit = look.Get("fit");
            DressValue own = Js2.Truthy(fit) && fit.IsObject ? fit.Get(region) : fit;
            if (own.IsString && (own.Text == "tight" || own.Text == "loose")) return own.Text;
            string source = PaintTables.Table("CLOTH_ROLES").Get(role).AsString();
            string garment = source == "top" || source == "bottom" || source == "armor" ? look.Get(source).Get("kind").AsString() : null;
            string material = DetailMaps.ClothMaterialOf(look, role, faction, outfit);
            string family = material != null ? PaintTables.Table("CLOTH_MATERIALS").Get(material).Get("family").AsString() : null;
            string[] stuffs = spec.T.S("ease.padded.stuffs") ?? new string[0];
            string[] padded = source != null ? spec.T.S("ease.padded." + source) : null;
            if ((family != null && Array.IndexOf(stuffs, family) >= 0) || (padded != null && garment != null && Array.IndexOf(padded, garment) >= 0)) return "padded";
            string[] loose = source != null ? spec.T.S("ease.loose." + source) : null;
            return !string.IsNullOrEmpty(garment) && loose != null && Array.IndexOf(loose, garment) >= 0 ? "loose" : "fitted";
        }
    }

    /// <summary>The build's mesh (<see cref="ArmourMesh"/>) as the fit reads it (<see cref="FitMesh"/>): flat arrays, rings numbered as met.</summary>
    public static class FitFromBuild
    {
        /// <summary>A bone list as a bit mask of rig bones (-1 for null: any bone).</summary>
        public static int MaskOf(int[] list)
        {
            if (list == null) return -1;
            int mask = 0;
            foreach (int bone in list) mask |= 1 << bone;
            return mask;
        }

        private static double[] Flat(Dictionary<int, double> map, int count)
        {
            var a = new double[count];
            for (int v = 0; v < count; v++) a[v] = map.TryGetValue(v, out double x) ? x : double.NaN;
            return a;
        }

        /// <summary>
        /// The fit's mesh of a build, and its skin parts (in `baseParts`' key order). Rings are numbered in the order the golden numbers them
        /// (loftfit.mjs `idOf`): the vertices' rings in vertex order, then the grid's, the riders', the rings' last points'.
        /// </summary>
        public static FitMesh Mesh(ArmourMesh built, out FitPart[] parts)
        {
            int n = built.Count;
            var mesh = new FitMesh { Count = n, Positions = built.Positions.ToArray(), WeightPositions = built.WeightPositions.ToArray() };
            mesh.Indices.AddRange(built.Indices);
            mesh.Colors = built.Colors.ToArray();
            mesh.BoneMask = new int[n];
            mesh.BoneChest = new bool[n];
            for (int v = 0; v < n; v++)
            {
                int[] list = built.Bones[v];
                mesh.BoneMask[v] = MaskOf(list);
                mesh.BoneChest[v] = list != null && ReferenceEquals(list, built.ChestOnly);
            }
            mesh.Stiff = built.Stiff.ToArray();
            foreach (KeyValuePair<int, string> kind in built.Kinds) mesh.Kinds[kind.Key] = kind.Value;
            mesh.RingT = Flat(built.RingT, n);
            mesh.RingA = Flat(built.RingA, n);
            mesh.Uvs = new double[n * 2];
            for (int v = 0; v < n; v++)
            {
                bool has = built.Uvs.TryGetValue(v, out double[] uv);
                mesh.Uvs[v * 2] = has ? uv[0] : double.NaN;
                mesh.Uvs[v * 2 + 1] = has ? uv[1] : double.NaN;
            }
            // the rings, numbered as met
            var ids = new Dictionary<ArmourRing, int>();
            var rings = new List<FitRing>();
            int IdOf(ArmourRing ring)
            {
                if (ids.TryGetValue(ring, out int id)) return id;
                id = rings.Count;
                ids[ring] = id;
                rings.Add(new FitRing
                {
                    Id = id, Center = ring.Center, DepthAxis = ring.DepthAxis, WidthAxis = ring.WidthAxis, HasAlong = ring.Along.HasValue, Along = ring.Along ?? default,
                    Depth = ring.Depth, Width = ring.Width, T = ring.T, Piece = ring.Piece, Kind = ring.Kind,
                    Free = ring.Free, Collar = ring.Collar, Band = ring.Band, Over = ring.Over, Torn = ring.Torn,
                });
                return id;
            }
            mesh.RingOf = new int[n];
            for (int v = 0; v < n; v++) mesh.RingOf[v] = built.RingOf.TryGetValue(v, out ArmourRing ring) ? IdOf(ring) : -1;
            foreach (KeyValuePair<int, ArmourRing> grid in built.GridRing) mesh.GridRing.Add((grid.Key, IdOf(grid.Value)));
            var noted = new Dictionary<List<int>, int[]>();
            foreach (Rider rider in built.Riders)
            {
                var fit = new FitRider { Vertex = rider.Vertex, Angle = rider.Angle, Centre = rider.Centre, Rings = new int[rider.Under.Count], Weights = new double[rider.Under.Count], Was = new double[rider.Under.Count] };
                for (int k = 0; k < rider.Under.Count; k++)
                {
                    RiderUnder under = rider.Under[k];
                    fit.Rings[k] = IdOf(under.Ring);
                    fit.Weights[k] = under.Weight;
                    fit.Was[k] = under.Was;
                    // (A rider's points are the list it noted: its ring's last, mesh.ringPoints, unless a piece was lofted on the ring after it.)
                    if (ReferenceEquals(under.Points, built.RingPoints[under.Ring])) continue;
                    fit.Points ??= new int[rider.Under.Count][];
                    if (!noted.TryGetValue(under.Points, out int[] points)) noted[under.Points] = points = under.Points.ToArray();
                    fit.Points[k] = points;
                }
                mesh.Riders.Add(fit);
            }
            foreach (KeyValuePair<ArmourRing, List<int>> points in built.RingPoints) mesh.RingPoints[IdOf(points.Key)] = points.Value.ToArray();
            mesh.Rings = rings.ToArray();
            foreach (int[] weld in built.Welds) mesh.Welds.Add(new[] { weld[0], weld[1] });
            foreach (KeyValuePair<int, double> hung in built.Hung) mesh.Hung[hung.Key] = hung.Value;
            foreach (int held in built.Held) mesh.Held.Add(held);
            foreach (KeyValuePair<int, BodyFall> fall in built.BodyFall) mesh.BodyFall[fall.Key] = new[] { fall.Value.Give, fall.Value.Bend, fall.Value.Share };
            foreach (WornTile tile in built.WornTiles) mesh.WornTiles.Add((tile.Start, tile.Rows, tile.Stride, tile.Tile));
            foreach (string part in built.CoverParts)
            {
                var list = new List<double[]>();
                foreach (double[] stretch in built.Cover[part]) list.Add(new[] { stretch[0], stretch[1] });
                mesh.Cover[part] = list;
                mesh.CoverOrder.Add(part);
            }
            foreach (ArmourCap cap in built.Caps) mesh.Caps.Add((cap.Center, cap.From, cap.Count, cap.Away));
            foreach (ArmourBoard board in built.Boards)
                mesh.Boards.Add(new FitBoard { From = board.From, To = board.To, Origin = board.Origin, Axis = board.Axis, Fore = board.Fore, Out = board.Out, Length = board.Length, Half = board.Half, Clear = board.Clear, Bow = board.Bow, Over = board.Over, Give = board.Give });
            parts = new FitPart[built.BaseParts.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                SkinPartShape shape = built.BaseParts[i];
                parts[i] = new FitPart { Name = shape.Name, Index = i, A = shape.A, B = shape.B, Forward = shape.Forward, HasSwell = false, HasBulged = shape.Bulged != null, HasBones = shape.Bones != null };
            }
            return mesh;
        }
    }
}
