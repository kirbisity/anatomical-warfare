using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>The covered stretches of each skin part (coverTable, then closeCoveredJoints), in the source's key order: part -> [from, to] pairs.</summary>
    public sealed class FitCovered
    {
        public readonly List<string> Names = new List<string>();
        public readonly Dictionary<string, List<double[]>> Stretches = new Dictionary<string, List<double[]>>();

        public List<double[]> Of(string name) => name != null && Stretches.TryGetValue(name, out List<double[]> list) ? list : null;
    }

    /// <summary>What the finish reads beside the fitted mesh: the loft's bones and joints, the outfit's look, and the build's switches.</summary>
    public sealed class FitFinishInputs
    {
        /// <summary>The bones' frames the loft was built on (buildLoftBodySteps' `frames`: boneFrames of the base joints' `loft`), which the skin is weighted by.</summary>
        public BoneFrame[] Frames;
        /// <summary>The joints the loft was built on (its `points`, by body.js P).</summary>
        public D3[] Points;
        /// <summary>outfitOf(inputs).look, and clothMaterialOf's context (the fighter's faction, the outfit's kind).</summary>
        public DressValue Look;
        public string Faction, Outfit;
        /// <summary>`look.fit === 'tight'`; the starved man's painted ribs (LOFT.ribBand; never under armour); `hideCovered` (true in the base style).</summary>
        public bool Tight, RibBand, HideCovered = true;
        /// <summary>basebody-data.js heatBones (baseHeatBones()): the model's bones' names, by the index mesh.heat uses.</summary>
        public string[] HeatBoneNames;
        /// <summary>The man's sex's base mesh (weldBaseNormals smooths the skin over its triangles: BaseBody's).</summary>
        public BaseRig SkinRig;

        /// <summary>The names of the rig's heat bones (BaseRig.HeatBones: -1 its one trunk bone).</summary>
        public static string[] HeatNamesOf(BaseRig rig)
        {
            var names = new string[rig.HeatBones.Length];
            for (int i = 0; i < names.Length; i++) names[i] = rig.HeatBones[i] < 0 ? "trunk" : Rig.Names[rig.HeatBones[i]];
            return names;
        }

        /// <summary>The loft's joints and frames (loftbody.js :4987-4992: baseBindJoints' `loft`, boneFrames of them) from the record (slice G3's ports).</summary>
        public static void LoftJoints(BodyRecord body, BaseRig rig, out D3[] points, out BoneFrame[] frames)
        {
            BaseRecord rec = body.Base ?? throw new InvalidOperationException("no base record");
            BaseBody.BindJoints joints = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, rec.Apart, rec.WristToFist);
            points = joints.Loft;
            frames = new BoneFrame[Rig.BoneCount];
            new Rig(body).BoneFrames(points, frames);
        }
    }

    /// <summary>The finished body (buildLoftBodySteps' return, the arrays the renderer takes), after the skin the armour covers is left out.</summary>
    public sealed class FitFinal
    {
        public int Vertices;
        public float[] Positions, Normals, Uvs;
        public int[] Indices;
        public string[] Regions;
        public bool[] Rigid;
        /// <summary>Four bones a vertex (rig.js order) and their weights.</summary>
        public int[] SkinIndex;
        public float[] SkinWeight;
        /// <summary>How loose each point hangs (null where nothing does), its share of the wind (`air`); a hung bag's fall (null where none).</summary>
        public float[] Sway, Air, FallOff, FallWay;
        public FitCovered Covered;
        public int HiddenTriangles;
        /// <summary>The hinge bones his skirts hang on, after the rig's 17 (<see cref="LoftSkirts"/>; null: none, or its switch off).</summary>
        public SkirtBones Skirt;
        /// <summary>The points of the garments that have a drape (<see cref="LooseCloth"/>), as built; null: none.</summary>
        public LimbCloth Cloth;
    }

    /// <summary>
    /// The finish of loftbody.js buildLoftBodySteps for the base style (:6182-6421), after the pieces are fitted to the base skin: the tiles of what
    /// gives measured again (retile), what the armour covers (coverTable, closeCoveredJoints), each worn point's bone heat (clothHeat), the skin
    /// relaxed (bodymesh.js relax with the welds), the normals (computeNormals, the welds, weldBaseNormals, the neck's top as the head's wall), the
    /// coordinates, how loose the cloth hangs (looseness, the boned piece's hold, fallOf), the covered skin left out (hideCovered), and the skin
    /// weights (bodymesh.js skinWeightsSteps, baseHeatWeights, clothDrape, stiffWeights). In the source's order; doubles where it has numbers,
    /// float where it has a Float32Array.
    /// <para>Not ported (none of the duel men's): faceted and crowd bodies, the fillet and the flesh field's wrap (not the base style's), the
    /// starved man's painted ribs (`tint`: never under armour), the decals (decalsFollow), and the fat that sloshes (fatslosh.js: G3 left it out).</para>
    /// </summary>
    public static class FitFinish
    {
        // bodymesh.js MESH
        private const double WeightPower = 6;
        private const int MaxInfluences = 4;

        /// <summary>Finish <paramref name="mesh"/> (the pieces fitted to the base skin: FitCloth, FitBoards). <paramref name="parts"/> answers the garments' cuts.</summary>
        public static FitFinal Run(FitMesh mesh, IFitParts parts, FitSpec spec, FitFinishInputs inputs)
        {
            if (mesh.Base == null) throw new NotSupportedException("the finish is the base style's: a mesh with its base skin");
            if (inputs.RibBand) throw new NotSupportedException("the starved man's painted ribs (LOFT.ribBand) are not ported: never under armour");
            Retile(mesh);
            // What the armour covers of each skin part, the margin taken off each end of every stretch (the base mesh: closed cloth too).
            FitCovered covered = mesh.Cover != null ? CoverTable(mesh, inputs.Points, spec) : null;
            if (covered != null) CloseCoveredJoints(covered, mesh, spec);
            (int[] bones, double[] weights)[] heat = mesh.Heat != null ? ClothHeat(mesh, spec, inputs.HeatBoneNames) : null;
            int count = mesh.Count;
            var positions = new float[count * 3];
            for (int i = 0; i < positions.Length; i++) positions[i] = (float)mesh.Positions[i];
            int[] indices = mesh.Indices.ToArray();
            string[] colors = (string[])mesh.Colors.Clone();
            var weightPositions = new double[count * 3];
            Array.Copy(mesh.WeightPositions, weightPositions, weightPositions.Length);
            int[] boneMask = (int[])mesh.BoneMask.Clone();
            bool[] boneChest = (bool[])mesh.BoneChest.Clone();
            int[] stiff = (int[])mesh.Stiff.Clone();
            // Smooth the skin only (the base mesh's is a modelled surface, already smooth): relax, then every other point put back.
            var loose = (float[])positions.Clone();
            positions = LoftBody.Relax(positions, indices, spec.RelaxPasses, spec.RelaxAmount, mesh.Welds);
            for (int vertex = 0; vertex < count; vertex++)
                if (colors[vertex] != "skin" || vertex >= mesh.Base.Start) Array.Copy(loose, vertex * 3, positions, vertex * 3, 3);
            float[] normals = SmoothNormals(positions, indices, mesh, inputs.SkinRig ?? throw new InvalidOperationException("the finish needs the base rig (FitFinishInputs.SkinRig)"));
            NeckNormals(normals, mesh.Base);
            // Texture coordinates: every point (the textured style), the flat patch of the map where it has none of its own.
            var uvs = new float[count * 2];
            for (int vertex = 0; vertex < count; vertex++)
            {
                bool has = !double.IsNaN(mesh.Uvs[vertex * 2]);
                uvs[vertex * 2] = (float)(has ? mesh.Uvs[vertex * 2] : FitFinishTables.FlatUv[0]);
                uvs[vertex * 2 + 1] = (float)(has ? mesh.Uvs[vertex * 2 + 1] : FitFinishTables.FlatUv[1]);
            }
            // How loose the cloth hangs, point by point (measured while the skin under it is still here).
            var bends = new float[count];
            var pins = new byte[count];
            double kneeHeight = (inputs.Points[P.LKnee].Y + inputs.Points[P.RKnee].Y) / 2, footHeight = (inputs.Points[P.LFoot].Y + inputs.Points[P.RFoot].Y) / 2;
            float[] sway = inputs.Tight ? null : Looseness(positions, colors, stiff, uvs, mesh, spec, bends, pins, (int vertex, out bool stirs, out double hem) =>
            {
                string part = mesh.WornPart.TryGetValue(vertex, out string worn) ? worn : "trunk";
                string cut = parts.CutOf(mesh.Colors[vertex], part);
                double down = (kneeHeight - positions[vertex * 3 + 1]) / (kneeHeight - footHeight);
                stirs = spec.CutStirs(cut, part);
                hem = spec.CutHem(cut, part, down);
            });
            if (sway != null) BonedHolds(sway, mesh, spec);
            FallOf(mesh, positions, spec, out float[] fallOff, out float[] fallWay);
            // Under armour: the skin the pieces cover is left out (every triangle of it), and the points no triangle uses.
            int hidden = 0;
            int[] usedOf = null;
            if (inputs.HideCovered && covered != null)
            {
                byte[] inside = Inside(mesh, covered, spec);
                if (mesh.Tube && LoftSkirts.On) LoftSkirts.Within(positions, normals, boneMask, colors, mesh.WornPart, inputs.Frames, inside);
                if (mesh.WideLegs && LoftSkirts.On) LegCloth.Within(positions, colors, inputs.Frames, inside);
                var kept = new List<int>(indices.Length);
                for (int corner = 0; corner < indices.Length; corner += 3)
                {
                    int a = indices[corner], b = indices[corner + 1], c = indices[corner + 2];
                    if (inside[a] != 0 && inside[b] != 0 && inside[c] != 0) hidden++;
                    else { kept.Add(a); kept.Add(b); kept.Add(c); }
                }
                if (hidden > 0)
                {
                    var used = new int[inside.Length];
                    for (int i = 0; i < used.Length; i++) used[i] = -1;
                    int next = 0;
                    foreach (int vertex in kept) if (used[vertex] < 0) used[vertex] = next++;
                    var order = new int[next];
                    for (int from = 0; from < used.Length; from++) if (used[from] >= 0) order[used[from]] = from;
                    positions = Pick(positions, order, 3);
                    normals = Pick(normals, order, 3);
                    uvs = Pick(uvs, order, 2);
                    weightPositions = Pick(weightPositions, order, 3);
                    colors = Pick(colors, order, 1);
                    boneMask = Pick(boneMask, order, 1);
                    boneChest = Pick(boneChest, order, 1);
                    stiff = Pick(stiff, order, 1);
                    if (sway != null) sway = Pick(sway, order, 1);
                    bends = Pick(bends, order, 1);
                    pins = Pick(pins, order, 1);
                    if (fallOff != null) { fallOff = Pick(fallOff, order, 4); fallWay = Pick(fallWay, order, 4); }
                    if (heat != null) heat = Pick(heat, order, 1);
                    indices = new int[kept.Count];
                    for (int i = 0; i < indices.Length; i++) indices[i] = used[kept[i]];
                    count = next;
                    usedOf = used;
                }
            }
            // `rigid`: vertices carried by the chest bone alone (a breastplate and what is under it).
            bool[] rigid = boneChest;
            var weightFloats = new float[count * 3];
            for (int i = 0; i < weightFloats.Length; i++) weightFloats[i] = (float)weightPositions[i];
            var skinIndex = new int[count * 4];
            var skinWeight = new float[count * 4];
            SkinWeights(weightFloats, inputs.Frames, boneMask, skinIndex, skinWeight);
            // (Rows and a coat's rings take the cloth's weights first, as what is under them does, and are made hoops of afterwards.)
            if (heat == null) throw new NotSupportedException("blendShoulders (a base mesh without its bone heat) is not ported: the base rig carries its heat");
            var heldRigid = new bool[count];
            for (int vertex = 0; vertex < count; vertex++)
            {
                string kind = stiff[vertex] != 0 && mesh.Kinds.TryGetValue(stiff[vertex], out string k) ? k : null;
                heldRigid[vertex] = boneChest[vertex] || kind == "plate" || kind == "hung";
            }
            BaseHeatWeights(skinIndex, skinWeight, heat, weightPositions, inputs.Frames, heldRigid, inputs.HeatBoneNames, spec);
            SkirtBones skirt = LoftSkirts.On ? LoftSkirts.Hang(positions, boneMask, inputs.Frames, skinIndex, skinWeight) : null;
            bool hung = skirt != null;
            if (!hung && LoftSkirts.On && mesh.WideLegs && LegCloth.Hang(colors, skinIndex, skinWeight)) skirt = new SkirtBones();
            // (what is laid on cloth, decalOn, skinned and hung as the cloth under it: decalsFollow)
            ArmourLoft.DecalsFollow(mesh, usedOf, skinIndex, skinWeight, sway, stiff);
            // How each point's cloth moves by what it is (drapeOf): its swing scaled, and its share of the wind; armour keeps its own give.
            float[] air = sway != null ? ClothDrape(sway, colors, inputs) : null;
            if (air != null)
            {
                for (int vertex = 0; vertex < sway.Length; vertex++)
                {
                    if (sway[vertex] < 0) air[vertex] = bends[vertex];
                    else if (pins[vertex] != 0 && sway[vertex] > 0) air[vertex] = (float)(-Math.Max(air[vertex], 1e-3));
                }
            }
            if (hung) LoftSkirts.Settle(sway, boneMask);
            StiffWeights(skinIndex, skinWeight, !hung ? stiff : LoftSkirts.NotSkirt(stiff, boneMask), mesh.Kinds, spec);
            PatchesFollow(mesh, usedOf, count, positions, colors, stiff, skinIndex, skinWeight, sway, air, fallOff, fallWay);
            return new FitFinal
            {
                Vertices = count, Positions = positions, Normals = normals, Indices = indices, Regions = colors, Rigid = rigid, Uvs = uvs,
                SkinIndex = skinIndex, SkinWeight = skinWeight, Sway = sway, Air = air, FallOff = fallOff, FallWay = fallWay, Covered = covered, HiddenTriangles = hidden, Skirt = skirt,
                Cloth = ClothOf(mesh, usedOf, count),
            };
        }

        /// <summary>The points on the rings of a garment with a drape, where each lies along and round its limb, by the finished body's numbers.</summary>
        private static LimbCloth ClothOf(FitMesh mesh, int[] usedOf, int count)
        {
            LimbCloth cloth = null;
            for (int from = 0; from < (usedOf?.Length ?? count) && from < mesh.RingOf.Length; from++)
            {
                int at = usedOf != null ? usedOf[from] : from, limb = mesh.RingOfVertex(from)?.Limb ?? 0;
                if (at < 0 || limb == 0) continue;
                cloth ??= new LimbCloth { Limb = new byte[count], Along = new float[count], Round = new float[count] };
                cloth.Limb[at] = (byte)limb;
                cloth.Along[at] = (float)mesh.RingT[from];
                cloth.Round[at] = (float)mesh.RingA[from];
            }
            return cloth;
        }

        /// <summary>How near (m) a patch's point lies to the cloth it is laid on to move as that cloth does (fully within half of it).</summary>
        public const double PatchFollowReach = 0.05;

        /// <summary>
        /// (Unity, 12-19) A patch laid over a piece (a strap, a crossbelt, a fall front's seam, a stud: patchOn and stripOn, laid on rings of their own)
        /// is skinned and hung as the piece under it on its own part: each of its points takes, by how near it lies (within <see cref="PatchFollowReach"/>), the final
        /// weights and swing of the nearest point of a lofted piece. Weighted by its own points to the bones, the sepoy's crossbelts sank into his coat
        /// as the coat, a stiff body, turned with the chest and they with the belly (the owner, 12-19: "overlapping of material"). Decals follow theirs
        /// already (DecalsFollow); a patch's own stiff body keeps its weights. Done once at the build.
        /// </summary>
        internal static void PatchesFollow(FitMesh mesh, int[] usedOf, int count, float[] positions, string[] colors, int[] stiff, int[] skinIndex, float[] skinWeight, float[] sway, float[] air = null, float[] fallOff = null, float[] fallWay = null)
        {
            var patch = new bool[count];
            // (each point's part, its own index before the covered were left out: a patch follows cloth on its own part only, a crossbelt
            // the coat and not the sleeve beside it)
            var part = new string[count];
            for (int from = 0; from < (usedOf?.Length ?? count); from++)
            {
                int at = usedOf != null ? usedOf[from] : from;
                if (at >= 0 && at < count) part[at] = mesh.WornPart.TryGetValue(from, out string worn) ? worn : null;
            }
            foreach (var (vertex, _) in mesh.GridRing)
            {
                if (mesh.DecalHosts != null && mesh.DecalHosts.ContainsKey(vertex)) continue;
                int at = usedOf != null ? (vertex < usedOf.Length ? usedOf[vertex] : -1) : vertex;
                if (at >= 0 && at < count) patch[at] = true;
            }
            // (Unity: a belt, a band, a trim or a cord lofted round a piece moves with it as a patch does: skinned, swung and hung by its own ring,
            // a sash at the waist stood still while the tunic over it swung and fell out over the belly, and hid it at the front in the stance (the
            // Shaolin's, the wokou's). With no patch on the man this was not done at all.)
            for (int from = 0; from < (usedOf?.Length ?? count) && from < mesh.Colors.Length; from++)
            {
                if (!LoftRoles.Band.Contains(mesh.Colors[from]) || (mesh.Base != null && from >= mesh.Base.Start)) continue;
                int at = usedOf != null ? usedOf[from] : from;
                if (at >= 0 && at < count) patch[at] = true;
            }
            const double cell = PatchFollowReach;
            var grid = new Dictionary<(int, int, int), List<int>>();
            (int, int, int) Key(int v) => ((int)Math.Floor(positions[v * 3] / cell), (int)Math.Floor(positions[v * 3 + 1] / cell), (int)Math.Floor(positions[v * 3 + 2] / cell));
            for (int v = 0; v < count; v++)
            {
                if (patch[v] || colors[v] == "skin" || part[v] == null) continue;
                var key = Key(v);
                if (!grid.TryGetValue(key, out List<int> list)) grid[key] = list = new List<int>();
                list.Add(v);
            }
            var bones = new Dictionary<int, double>();
            for (int v = 0; v < count; v++)
            {
                if (!patch[v] || stiff[v] != 0 || part[v] == null) continue;
                double px = positions[v * 3], py = positions[v * 3 + 1], pz = positions[v * 3 + 2];
                var (kx, ky, kz) = Key(v);
                int best = -1;
                double nearest = PatchFollowReach * PatchFollowReach;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (!grid.TryGetValue((kx + dx, ky + dy, kz + dz), out List<int> list)) continue;
                            foreach (int o in list)
                            {
                                if (part[o] != part[v]) continue;
                                double ox = positions[o * 3] - px, oy = positions[o * 3 + 1] - py, oz = positions[o * 3 + 2] - pz;
                                double d = ox * ox + oy * oy + oz * oz;
                                if (d < nearest) { nearest = d; best = o; }
                            }
                        }
                if (best < 0) continue;
                double t = Math.Max(0, Math.Min(1, (Math.Sqrt(nearest) - 0.5 * PatchFollowReach) / (0.5 * PatchFollowReach)));
                double share = 1 - t * t * (3 - 2 * t);
                if (share <= 0) continue;
                bones.Clear();
                for (int slot = 0; slot < MaxInfluences; slot++)
                {
                    int a = skinIndex[v * 4 + slot], b = skinIndex[best * 4 + slot];
                    bones[a] = (bones.TryGetValue(a, out double wa) ? wa : 0) + skinWeight[v * 4 + slot] * (1 - share);
                    bones[b] = (bones.TryGetValue(b, out double wb) ? wb : 0) + skinWeight[best * 4 + slot] * share;
                }
                double total = 0;
                for (int slot = 0; slot < MaxInfluences; slot++)
                {
                    int top = -1;
                    double most = -1;
                    foreach (KeyValuePair<int, double> pair in bones) if (pair.Value > most || (pair.Value == most && pair.Key < top)) { most = pair.Value; top = pair.Key; }
                    if (top < 0 || most <= 0) { skinIndex[v * 4 + slot] = skinIndex[v * 4]; skinWeight[v * 4 + slot] = 0; continue; }
                    skinIndex[v * 4 + slot] = top;
                    skinWeight[v * 4 + slot] = (float)most;
                    total += most;
                    bones.Remove(top);
                }
                if (total > 0) for (int slot = 0; slot < MaxInfluences; slot++) skinWeight[v * 4 + slot] = (float)(skinWeight[v * 4 + slot] / total);
                if (sway != null) sway[v] = (float)(sway[v] * (1 - share) + sway[best] * share);
                // (and its share of the wind, as the cloth's: with its own, a strap's or a sash's, the cloth blew out over it)
                if (air != null) air[v] = air[v] >= 0 && air[best] >= 0 ? (float)(air[v] * (1 - share) + air[best] * share) : share >= 0.5 ? air[best] : air[v];
                // (and the cloth's fall, how it hangs out from the body as it turns: the tunic fell out over the belly, the sash under it did not)
                if (fallOff != null && fallWay != null && share >= 0.5)
                    for (int k = 0; k < 4; k++) { fallOff[v * 4 + k] = fallOff[best * 4 + k]; fallWay[v * 4 + k] = fallWay[best * 4 + k]; }
            }
        }

        private static T[] Pick<T>(T[] array, int[] order, int width)
        {
            var output = new T[order.Length * width];
            for (int to = 0; to < order.Length; to++) for (int axis = 0; axis < width; axis++) output[to * width + axis] = array[order[to] * width + axis];
            return output;
        }

        // ================================================================================================================ retile

        /// <summary>
        /// loftbody.js retile (:3810): the tiles of what gives, measured on the piece as it is worn: a whole number of tiles round its mean girth, and
        /// along it by the mean length between its rings.
        /// </summary>
        public static void Retile(FitMesh mesh)
        {
            double[] p = mesh.Positions;
            foreach (var (start, rows, stride, tile) in mesh.WornTiles)
            {
                int At(int row, int step) => (start + row * stride + step) * 3;
                double Span(int a, int b) => JsMath.Hypot(p[a] - p[b], p[a + 1] - p[b + 1], p[a + 2] - p[b + 2]);
                double[] size = DetailMaps.TileSize(tile);
                double round = size[0], up = size[1];
                var along = new double[rows];
                double girth = 0;
                for (int row = 0; row < rows; row++)
                {
                    double drop = 0;
                    for (int step = 0; step < stride - 1; step++)
                    {
                        girth += Span(At(row, step), At(row, step + 1)) / rows;
                        if (row != 0) drop += Span(At(row, step), At(row - 1, step)) / (stride - 1);
                    }
                    if (row != 0) along[row] = along[row - 1] + drop;
                }
                // (`first` and `last` are the arrays the map held: the first's u is read before it is replaced)
                double firstU = mesh.Uvs[start * 2], firstV = mesh.Uvs[start * 2 + 1], lastV = mesh.Uvs[(start + (rows - 1) * stride) * 2 + 1];
                bool rising = lastV >= firstV;
                double across = Math.Max(1, DetailMaps.JsRound(girth / round));
                for (int row = 0; row < rows; row++)
                {
                    for (int step = 0; step < stride; step++)
                    {
                        int vertex = start + row * stride + step;
                        mesh.Uvs[vertex * 2] = firstU + ((double)step / (stride - 1)) * across;
                        mesh.Uvs[vertex * 2 + 1] = (rising ? along[row] : along[rows - 1] - along[row]) / up;
                    }
                }
            }
        }

        // ================================================================================================================ what the armour covers

        /// <summary>The ends of each skin part (buildLoftBodySteps :6185, `at` of the loft's joints).</summary>
        private static void EndsOf(string name, D3[] points, out D3 a, out D3 b)
        {
            switch (name)
            {
                case "trunk": a = points[P.Pelvis]; b = points[P.Neck]; return;
                case "neck": a = points[P.Neck]; b = points[P.Head]; return;
                case "lUpper": a = points[P.LShoulder]; b = points[P.LElbow]; return;
                case "lFore": a = points[P.LElbow]; b = points[P.LHand]; return;
                case "lThigh": a = points[P.LHip]; b = points[P.LKnee]; return;
                case "lShin": a = points[P.LKnee]; b = points[P.LFoot]; return;
                case "rUpper": a = points[P.RShoulder]; b = points[P.RElbow]; return;
                case "rFore": a = points[P.RElbow]; b = points[P.RHand]; return;
                case "rThigh": a = points[P.RHip]; b = points[P.RKnee]; return;
                case "rShin": a = points[P.RKnee]; b = points[P.RFoot]; return;
                default: throw new InvalidOperationException("coverTable: no ends for " + name);
            }
        }

        /// <summary>
        /// loftbody.js coverTable (:6446): the covered stretches of each part from the pieces lofted over it, overlapping pieces joined, then
        /// LOFT.cover.margin (m, as t by the part's length) taken off each end; a stretch shorter than two margins covers nothing.
        /// </summary>
        public static FitCovered CoverTable(FitMesh mesh, D3[] points, FitSpec spec)
        {
            var table = new FitCovered();
            foreach (string name in mesh.CoverOrder)
            {
                List<double[]> pieces = mesh.Cover[name];
                EndsOf(name, points, out D3 a, out D3 b);
                double margin = spec.CoverMargin / D3.Length(D3.Sub(b, a));
                // [...pieces].sort((p, q) => p[0] - q[0]): stable
                var sorted = new List<double[]>(pieces);
                for (int i = 1; i < sorted.Count; i++)
                {
                    double[] item = sorted[i];
                    int at = i;
                    while (at > 0 && sorted[at - 1][0] - item[0] > 0) { sorted[at] = sorted[at - 1]; at--; }
                    sorted[at] = item;
                }
                var joined = new List<double[]>();
                foreach (double[] piece in sorted)
                {
                    double[] last = joined.Count > 0 ? joined[joined.Count - 1] : null;
                    if (last != null && piece[0] <= last[1]) last[1] = Math.Max(last[1], piece[1]);
                    else joined.Add(new[] { piece[0], piece[1] });
                }
                var stretches = new List<double[]>();
                foreach (double[] j in joined)
                {
                    double from = j[0] + margin, to = j[1] - margin;
                    if (to > from) stretches.Add(new[] { from, to });
                }
                if (stretches.Count > 0) { table.Names.Add(name); table.Stretches[name] = stretches; }
            }
            return table;
        }

        /// <summary>
        /// loftbody.js closeCoveredJoints (:4860): a piece reaching a part's end next to a piece starting at the neighbour's root closes the joint:
        /// both stretches carry on through it, past the margins coverTable took off.
        /// </summary>
        public static void CloseCoveredJoints(FitCovered covered, FitMesh mesh, FitSpec spec)
        {
            bool Reaches(string name, bool top)
            {
                if (!mesh.Cover.TryGetValue(name, out List<double[]> list)) return false;
                double topAt = name == "trunk" ? spec.ClosedTopTrunk : spec.ClosedTopLimb;
                foreach (double[] s in list) if (top ? s[1] >= topAt : s[0] <= spec.ClosedRoot) return true;
                return false;
            }
            void Extend(string name, bool top)
            {
                List<double[]> list = covered.Of(name);
                if (list == null || list.Count == 0) return;
                if (top) list[list.Count - 1][1] = spec.ClosedFar;
                else list[0][0] = -spec.ClosedFar;
            }
            // (The trunk's top meets the neck and both shoulders: it is covered through only where the neck's foot is, an arm's root by the trunk's top alone.)
            var joints = new (string a, bool topA, string b, bool topB, bool both)[]
            {
                ("trunk", true, "neck", false, true), ("trunk", false, "lThigh", false, true), ("trunk", false, "rThigh", false, true),
                ("trunk", true, "lUpper", false, false), ("trunk", true, "rUpper", false, false),
                ("lUpper", true, "lFore", false, true), ("rUpper", true, "rFore", false, true), ("lThigh", true, "lShin", false, true), ("rThigh", true, "rShin", false, true),
            };
            foreach (var (a, topA, b, topB, both) in joints)
            {
                if (!Reaches(a, topA) || !Reaches(b, topB)) continue;
                if (both) Extend(a, topA);
                Extend(b, topB);
            }
        }

        // ================================================================================================================ bone heat

        /// <summary>
        /// loftbody.js clothHeat (:3593): each point's bone-heat weights: the base skin's own, and every worn point's those of the skin point of its own
        /// part nearest the place it is weighted at, within LOFT.heat.reach, kept to the bones its part may move (LOFT.heat.bones). Null where none.
        /// </summary>
        public static (int[] bones, double[] weights)[] ClothHeat(FitMesh mesh, FitSpec spec, string[] heatNames)
        {
            int count = mesh.Count;
            var output = new (int[] bones, double[] weights)[count];
            var has = new bool[count];
            double size = spec.HeatReach;
            var cells = new Dictionary<(long, long, long), List<(D3 p, int vertex, string part)>>();
            string SkinPart(int vertex)
            {
                foreach (string name in mesh.PartOrder)
                {
                    int[] range = mesh.Parts[name];
                    if (vertex >= range[0] && vertex < range[1]) return name;
                }
                return null;
            }
            // (mesh.heat in its insertion order: the skin's points, ascending)
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (!mesh.HasHeat[vertex]) continue;
                output[vertex] = mesh.Heat[vertex];
                has[vertex] = true;
                D3 p = mesh.W(vertex);
                var key = ((long)Math.Floor(p.X / size), (long)Math.Floor(p.Y / size), (long)Math.Floor(p.Z / size));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<(D3, int, string)>();
                list.Add((p, vertex, SkinPart(vertex)));
            }
            for (int vertex = 0; vertex < count; vertex++)
            {
                // (Not a worn point with bones of its own; but the cloth lying on the skin itself, `onSkin`, goes with the skin.)
                if (has[vertex] || mesh.HasHeat[vertex] || (mesh.BoneMask[vertex] != -1 && !mesh.OnSkin.Contains(vertex))) continue;
                D3 p = mesh.W(vertex);
                long cx = (long)Math.Floor(p.X / size), cy = (long)Math.Floor(p.Y / size), cz = (long)Math.Floor(p.Z / size);
                string part = mesh.WornPart.TryGetValue(vertex, out string worn) ? worn : null;
                bool onSkin = mesh.OnSkin.Contains(vertex);
                double best = double.PositiveInfinity;
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                        for (long dz = -1; dz <= 1; dz++)
                        {
                            if (!cells.TryGetValue((cx + dx, cy + dy, cz + dz), out var list)) continue;
                            foreach (var (q, skin, onPart) in list)
                            {
                                if (part != null && onPart != part && !onSkin) continue;
                                double d = JsMath.Pow(p.X - q.X, 2) + JsMath.Pow(p.Y - q.Y, 2) + JsMath.Pow(p.Z - q.Z, 2);
                                if (d < best)
                                {
                                    best = d;
                                    output[vertex] = mesh.Heat[skin];
                                    has[vertex] = true;
                                }
                            }
                        }
                if (part != null && has[vertex]) output[vertex] = OwnOnly(output[vertex], part, spec, heatNames);
            }
            for (int vertex = 0; vertex < count; vertex++) if (!has[vertex]) output[vertex] = (null, null);
            return output;
        }

        /// <summary>clothHeat's ownOnly: a worn point's weights kept to its part's bones, summed to one again (all on the first where none is left).</summary>
        private static (int[] bones, double[] weights) OwnOnly((int[] bones, double[] weights) heat, string part, FitSpec spec, string[] names)
        {
            string[] allowed = spec.HeatBonesOf(part);
            if (allowed == null) return heat;
            var bones = new List<int>();
            var weights = new List<double>();
            for (int i = 0; i < heat.bones.Length; i++)
            {
                if (Array.IndexOf(allowed, names[heat.bones[i]]) < 0) continue;
                bones.Add(heat.bones[i]);
                weights.Add(heat.weights[i]);
            }
            double total = 0;
            foreach (double w in weights) total += w;
            if (total <= 0) return (new[] { Array.IndexOf(names, allowed[0]) }, new double[] { 1 });
            for (int i = 0; i < weights.Count; i++) weights[i] = weights[i] / total;
            return (bones.ToArray(), weights.ToArray());
        }

        // ================================================================================================================ normals

        /// <summary>buildLoftBodySteps' smoothNormals (:6207): computeNormals, each weld's two copies given their mean, then the base skin's (weldBaseNormals: BaseBody's).</summary>
        private static float[] SmoothNormals(float[] positions, int[] indices, FitMesh mesh, BaseRig rig)
        {
            float[] result = LoftBody.ComputeNormals(positions, indices);
            foreach (int[] weld in mesh.Welds)
            {
                int copy = weld[0] * 3, original = weld[1] * 3;
                double sx = (double)result[copy] + result[original], sy = (double)result[copy + 1] + result[original + 1], sz = (double)result[copy + 2] + result[original + 2];
                double length = JsMath.Hypot(sx, sy, sz);
                if (length == 0 || double.IsNaN(length)) length = 1;
                result[copy] = result[original] = (float)(sx / length);
                result[copy + 1] = result[original + 1] = (float)(sy / length);
                result[copy + 2] = result[original + 2] = (float)(sz / length);
            }
            BaseBody.WeldNormals(result, rig, mesh.Base.Start);
            return result;
        }

        /// <summary>The neck's top lit as the head's wall it meets (:6221): basebody.js neckUnderHead's normals there, blended in by their share.</summary>
        private static void NeckNormals(float[] normals, FitBase b)
        {
            if (b.NeckSources == null || b.NeckSources.Length == 0) return;
            var wall = new Dictionary<int, int>();
            for (int i = 0; i < b.NeckSources.Length; i++) wall[b.NeckSources[i]] = i;
            for (int index = 0; index < b.Count; index++)
            {
                if (!wall.TryGetValue(b.Source[index], out int w)) continue;
                double share = b.NeckShares[w];
                int at = (b.Start + index) * 3;
                double mx = normals[at] * (1 - share) + b.NeckNormals[w * 3] * share;
                double my = normals[at + 1] * (1 - share) + b.NeckNormals[w * 3 + 1] * share;
                double mz = normals[at + 2] * (1 - share) + b.NeckNormals[w * 3 + 2] * share;
                double length = JsMath.Hypot(mx, my, mz);
                if (length == 0 || double.IsNaN(length)) length = 1;
                normals[at] = (float)(mx / length);
                normals[at + 1] = (float)(my / length);
                normals[at + 2] = (float)(mz / length);
            }
        }

        // ================================================================================================================ looseness

        public delegate void Cutting(int vertex, out bool stirs, out double hem);

        private static (long, long, long) Cell(float[] positions, int vertex, double cell) =>
            ((long)Math.Floor(positions[vertex * 3] / cell), (long)Math.Floor(positions[vertex * 3 + 1] / cell), (long)Math.Floor(positions[vertex * 3 + 2] / cell));

        /// <summary>
        /// loftbody.js looseness (:825): how loose each point of the cloth hangs (0 lying on the body .. 1 free; null when none does), by how far it
        /// stands off the nearest skin (LOFT.sway); armour that gives (its tile: LOFT.armourGive) negative, a hanging piece of rows by how far down it
        /// hangs, a board hung whole by how far down it a point lies. Fills <paramref name="bends"/> and <paramref name="pins"/>.
        /// </summary>
        public static float[] Looseness(float[] positions, string[] regions, int[] stiff, float[] uvs, FitMesh mesh, FitSpec spec, float[] bends, byte[] pins, Cutting cutting)
        {
            double from = spec.SwayFrom, full = spec.SwayFull, cell = spec.SwayCell;
            int count = regions.Length;
            // The boards hung whole: their tops and hems (their highest and lowest points as built).
            var hungSpan = new Dictionary<int, double[]>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                int body = stiff[vertex];
                if (body == 0 || !mesh.Kinds.TryGetValue(body, out string kind) || (kind != "hung" && kind != "panel")) continue;
                double y = positions[vertex * 3 + 1];
                if (!hungSpan.TryGetValue(body, out double[] span)) hungSpan[body] = span = new[] { double.PositiveInfinity, double.NegativeInfinity };
                span[0] = Math.Min(span[0], y);
                span[1] = Math.Max(span[1], y);
            }
            string KindAt(int vertex) => uvs != null ? DetailMaps.DetailKindOf(uvs[vertex * 2]) : null;
            double GiveAt(int vertex)
            {
                string kind = KindAt(vertex);
                return kind == null ? 0 : spec.T.F("armourGive." + kind, 0);
            }
            var grid = new Dictionary<(long, long, long), List<int>>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (regions[vertex] != "skin") continue;
                var k = Cell(positions, vertex, cell);
                if (!grid.TryGetValue(k, out List<int> list)) grid[k] = list = new List<int>();
                list.Add(vertex);
            }
            if (grid.Count == 0) return null;
            // Armour's points, for the cloth it pins (LOFT.sway.pinned): steel, shells, stiff bodies and every armour tile's.
            var armourGrid = new Dictionary<(long, long, long), List<int>>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                string role = regions[vertex];
                if (role == "skin" || !(stiff[vertex] != 0 || LoftRoles.Steel.Contains(role) || LoftRoles.Shell.Contains(role) || GiveAt(vertex) != 0 || role == "mail")) continue;
                var k = Cell(positions, vertex, cell);
                if (!armourGrid.TryGetValue(k, out List<int> list)) armourGrid[k] = list = new List<int>();
                list.Add(vertex);
            }
            bool Pinned(int vertex)
            {
                double x = positions[vertex * 3], y = positions[vertex * 3 + 1], z = positions[vertex * 3 + 2];
                var (cx, cy, cz) = Cell(positions, vertex, cell);
                double most = spec.SwayPinned * spec.SwayPinned;
                for (long i = cx - 1; i <= cx + 1; i++)
                    for (long j = cy - 1; j <= cy + 1; j++)
                        for (long k = cz - 1; k <= cz + 1; k++)
                        {
                            if (!armourGrid.TryGetValue((i, j, k), out List<int> list)) continue;
                            foreach (int other in list)
                            {
                                double dx = positions[other * 3] - x, dy = positions[other * 3 + 1] - y, dz = positions[other * 3 + 2] - z;
                                if (dx * dx + dy * dy + dz * dz < most) return true;
                            }
                        }
                return false;
            }
            var sway = new float[count];
            bool any = false;
            for (int vertex = 0; vertex < count; vertex++)
            {
                string role = regions[vertex];
                if (role == "skin" || mesh.Held.Contains(vertex)) continue;
                double give = GiveAt(vertex);
                int body = stiff[vertex];
                // A row of a hanging piece of plates: the row's own looseness, the same at every point of it, so it moves whole.
                if (body != 0 && mesh.BodyFall.TryGetValue(body, out double[] fall))
                {
                    sway[vertex] = (float)(-JsMath.Pow(fall[2], spec.FallPower) * fall[0]);
                    bends[vertex] = (float)fall[1];
                    if (sway[vertex] != 0) any = true;
                    continue;
                }
                if (hungSpan.TryGetValue(body, out double[] span) && span[1] - span[0] > 1e-3)
                {
                    double down = (span[1] - positions[vertex * 3 + 1]) / (span[1] - span[0]);
                    sway[vertex] = (float)(-down * (give != 0 ? give * spec.HungSwingHung : spec.HungSwingPlain));
                    // (A board turns about its top as one plate: it does not bend.)
                    bends[vertex] = 0;
                    if (sway[vertex] != 0) any = true;
                    continue;
                }
                // (Rows, a coat's rings, a plate: held by the body where they do not hang; mail and cloth by how far they stand off it.)
                if (body != 0 || (give == 0 && (LoftRoles.Steel.Contains(role) || LoftRoles.Shell.Contains(role)))) continue;
                double px = positions[vertex * 3], py = positions[vertex * 3 + 1], pz = positions[vertex * 3 + 2];
                var (cx, cy, cz) = Cell(positions, vertex, cell);
                double nearest = full * full;
                for (long i = cx - 1; i <= cx + 1; i++)
                    for (long j = cy - 1; j <= cy + 1; j++)
                        for (long k = cz - 1; k <= cz + 1; k++)
                        {
                            if (!grid.TryGetValue((i, j, k), out List<int> list)) continue;
                            foreach (int other in list)
                            {
                                double dx = positions[other * 3] - px, dy = positions[other * 3 + 1] - py, dz = positions[other * 3 + 2] - pz;
                                double d = dx * dx + dy * dy + dz * dz;
                                if (d < nearest) nearest = d;
                            }
                        }
                double share = Math.Min(1, Math.Max(0, (Math.Sqrt(nearest) - from) / (full - from)));
                // (A skirt hangs from the waist, LOFT.sway.hung; a fitted garment towards its hem, LOFT.ease.hem.)
                bool cut = give == 0 && cutting != null;
                bool stirs = false;
                double hem = 0;
                if (cut) cutting(vertex, out stirs, out hem);
                bool hung = mesh.Hung.TryGetValue(vertex, out double hungShare);
                double loose = JsMax(JsMax(share * share * (3 - 2 * share), hung ? spec.SwayHung * JsMath.Pow(hungShare, spec.SwayHungPower) : 0), cut ? hem : 0);
                bool still = cut && !stirs && !hung;
                bool garment = LoftRoles.Fabric.Contains(role) || (cut && spec.EasedRoles.Contains(role) && !still);
                bool pinnedHere = give == 0 && garment && Pinned(vertex);
                sway[vertex] = (float)(give != 0 ? -loose * give : loose > 0 ? loose : garment && !pinnedHere && !still ? spec.SwayLying : 0);
                // (Unity: a ring's own share of the swing, ArmourRing.Swing: a ball gown's)
                FitRing swingRing = mesh.RingOfVertex(vertex);
                if (swingRing != null && !double.IsNaN(swingRing.Swing)) sway[vertex] = (float)(sway[vertex] * swingRing.Swing);
                if ((pinnedHere || still) && loose > 0) pins[vertex] = 1;
                if (give != 0) bends[vertex] = (float)spec.T.F("armourRows.bend." + KindAt(vertex), 1);
                if (sway[vertex] != 0) any = true;
            }
            return any ? sway : null;
        }

        /// <summary>Math.max of two: NaN if either is.</summary>
        private static double JsMax(double a, double b) => double.IsNaN(a) || double.IsNaN(b) ? double.NaN : Math.Max(a, b);

        /// <summary>
        /// What a boned piece holds (:6277, a corset): the cloth worn on the same part within its span, under it or over it, laced down with it,
        /// hangs no looser than it does: not at all.
        /// </summary>
        private static void BonedHolds(float[] sway, FitMesh mesh, FitSpec spec)
        {
            if (mesh.RingOf == null) return;
            var boned = new List<FitRing>();
            var seen = new HashSet<int>();
            for (int vertex = 0; vertex < mesh.RingOf.Length; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring == null || !seen.Add(ring.Id)) continue;
                if (ring.Kind == "boned") boned.Add(ring);
            }
            if (boned.Count <= 1) return;
            // .sort((a, b) => a.t - b.t): stable
            for (int i = 1; i < boned.Count; i++)
            {
                FitRing item = boned[i];
                int at = i;
                while (at > 0 && boned[at - 1].T - item.T > 0) { boned[at] = boned[at - 1]; at--; }
                boned[at] = item;
            }
            D3 foot = boned[0].Center;
            D3 span = D3.Sub(boned[boned.Count - 1].Center, foot);
            double length = D3.Length(span);
            for (int vertex = 0; vertex < mesh.RingOf.Length; vertex++)
            {
                FitRing ring = mesh.RingOfVertex(vertex);
                if (ring == null || ring.Kind == "boned" || sway[vertex] == 0 || float.IsNaN(sway[vertex])) continue;
                D3 rel = D3.Sub(ring.Center, foot);
                double along = D3.Dot(rel, span) / (length * length);
                if (along >= 0 && along <= 1 && D3.Length(D3.Sub(rel, D3.Scale(span, along))) < spec.BonedHolds) sway[vertex] = 0;
            }
        }

        /// <summary>
        /// loftbody.js fallOf (:796): what a hung bag's points carry so that it can fall to the low side of its limb: `off` [the way to its ring's
        /// middle, how far it stands in the bag] and `way` [the limb's line, the angle round plus seven times the points round and the limb's bone].
        /// Null where no piece hangs so (none of the duel men's).
        /// </summary>
        public static void FallOf(FitMesh mesh, float[] positions, FitSpec spec, out float[] off, out float[] way)
        {
            off = way = null;
            if (mesh.Falls.Count == 0) return;
            int count = positions.Length / 3;
            off = new float[count * 4];
            way = new float[count * 4];
            foreach (var (vertex, ringId, angle, points) in mesh.Falls)
            {
                FitRing ring = mesh.Rings[ringId];
                if (!(ring.Hang > 0)) continue;
                D3 axis = D3.Normalize(D3.Cross(ring.DepthAxis, ring.WidthAxis));
                var at = new D3(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]);
                D3 toMiddle = D3.Sub(ring.Center, at);
                D3 outward = D3.Add(D3.Scale(toMiddle, -1), D3.Scale(axis, D3.Dot(toMiddle, axis)));
                if (D3.Length(outward) < 1e-5) continue;
                D3 back = D3.Scale(ring.DepthAxis, -1);
                off[vertex * 4] = (float)toMiddle.X; off[vertex * 4 + 1] = (float)toMiddle.Y; off[vertex * 4 + 2] = (float)toMiddle.Z;
                off[vertex * 4 + 3] = (float)(ring.Hang * JsMath.Pow(Math.Max(0, -PageMath.Cos(angle)), spec.SleeveBag));
                D3 line = D3.Scale(axis, ring.Hang);
                way[vertex * 4] = (float)line.X; way[vertex * 4 + 1] = (float)line.Y; way[vertex * 4 + 2] = (float)line.Z;
                way[vertex * 4 + 3] = (float)(PageMath.Atan2(D3.Dot(D3.Cross(back, outward), axis), D3.Dot(back, outward)) + 7 * (points + 64 * ring.Fall));
            }
        }

        // ================================================================================================================ hideCovered

        /// <summary>Which points the covered skin is (:6296-6333): its parts' covered stretches, a piece's points under another, the arm's flesh the trunk carries, the collar's.</summary>
        private static byte[] Inside(FitMesh mesh, FitCovered covered, FitSpec spec)
        {
            var inside = new byte[mesh.Count];
            foreach (string name in mesh.PartOrder)
            {
                int[] range = mesh.Parts[name];
                List<double[]> list = covered.Of(name);
                if (list == null) continue;
                foreach (double[] s in list)
                    for (int vertex = range[0]; vertex < range[1]; vertex++)
                        if (mesh.RingT[vertex] > s[0] && mesh.RingT[vertex] < s[1]) inside[vertex] = 1;
            }
            // (On the base mesh, a piece's points under another piece: keepLayersInside.)
            if (mesh.UnderLayer != null) foreach (int vertex in mesh.UnderLayer) inside[vertex] = 1;
            FitBase b = mesh.Base;
            // (The belly's dome is never left out under a waistband, to its very edge.)
            for (int index = 0; index < b.Count; index++) if (b.Swell[index] > spec.Overhang) inside[b.Start + index] = 0; // (Unity: only the dome that hangs over the band, which the band was fitted under; a lean flank under it was drawn, and came through it in spots as he turned)
            // (Nor, on a family body, the trunk's skin no piece lies over: skinInTheOpen.)
            if (b.Open != null) for (int index = 0; index < b.Open.Length; index++) if (b.Open[index] != 0) inside[b.Start + index] = 0;
            if (b.ArmFlesh != null)
            {
                List<double[]> trunkCover = mesh.Cover.TryGetValue("trunk", out List<double[]> tc) ? tc : null;
                bool trunkTop = false;
                if (trunkCover != null) foreach (double[] s in trunkCover) if (s[1] >= spec.ClosedTopTrunk) { trunkTop = true; break; }
                for (int index = 0; index < b.ArmFlesh.Length; index++)
                {
                    string arm = b.ArmFlesh[index];
                    if (arm == null) continue;
                    bool closes;
                    if (arm == "trunk") closes = trunkTop;
                    else
                    {
                        closes = trunkTop;
                        List<double[]> armCovered = covered.Of(arm);
                        if (!closes && armCovered != null) foreach (double[] s in armCovered) if (s[0] <= spec.ClosedRoot) { closes = true; break; }
                    }
                    if (closes && (mesh.CollarBare == null || !mesh.CollarBare.Contains(b.Start + index))) inside[b.Start + index] = 1;
                }
                // (And the trunk's own skin above the shoulder line, away from the front neckline, under a trunk piece reaching the trunk's top.)
                int from = 0, to = 0;
                if (mesh.Parts.TryGetValue("trunk", out int[] trunk)) { from = trunk[0]; to = trunk[1]; }
                if (trunkTop)
                {
                    double closedFrom = double.PositiveInfinity;
                    foreach (double[] s in trunkCover) if (s[1] >= spec.ClosedTopTrunk) closedFrom = JsMin(closedFrom, s[0]);
                    for (int vertex = Math.Max(from, b.Start); vertex < to; vertex++)
                    {
                        double angle = PageMath.Atan2(PageMath.Sin(mesh.RingA[vertex]), PageMath.Cos(mesh.RingA[vertex]));
                        if (mesh.RingT[vertex] >= spec.ClosedTopTrunk && Math.Abs(angle) > spec.CollarFrom && (mesh.CollarBare == null || !mesh.CollarBare.Contains(vertex))) inside[vertex] = 1;
                        // (And in front, down from the coat's own neckline to the stretch a closed piece reaching the top covers: collarUnder.)
                        if (mesh.CollarUnder != null && mesh.CollarUnder.Contains(vertex) && closedFrom <= mesh.RingT[vertex]) inside[vertex] = 1;
                    }
                }
            }
            return inside;
        }

        private static double JsMin(double a, double b) => double.IsNaN(a) || double.IsNaN(b) ? double.NaN : Math.Min(a, b);

        // ================================================================================================================ weights

        /// <summary>
        /// bodymesh.js skinWeightsSteps (:279): up to four bones a vertex, by inverse distance (to the sixth) to each bone's segment, a limb bone only
        /// on its own side (past 2 cm of the middle), only the bones the vertex may take (<paramref name="masks"/>: a bit mask of rig bones, -1 any).
        /// </summary>
        public static void SkinWeights(float[] positions, BoneFrame[] frames, int[] masks, int[] skinIndex, float[] skinWeight)
        {
            int count = positions.Length / 3;
            var scores = new double[Rig.BoneCount];
            var order = new int[Rig.BoneCount];
            for (int vertex = 0; vertex < count; vertex++)
            {
                var p = new D3(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]);
                int side = p.Z > 0.02 ? 1 : p.Z < -0.02 ? -1 : 0;
                int mask = masks[vertex];
                for (int bone = 0; bone < Rig.BoneCount; bone++)
                {
                    if ((Rig.Side[bone] != 0 && side != 0 && Rig.Side[bone] != side) || (mask != -1 && (mask & (1 << bone)) == 0))
                    {
                        scores[bone] = 0;
                        continue;
                    }
                    double d = Math.Max(0.01, SegmentDistance(p, frames[bone].Origin, frames[bone].End));
                    scores[bone] = 1 / JsMath.Pow(d, WeightPower);
                }
                // [...scores.keys()].sort((a, b) => scores[b] - scores[a]): stable, the highest first
                for (int i = 0; i < Rig.BoneCount; i++)
                {
                    int at = i;
                    while (at > 0 && scores[order[at - 1]] - scores[i] < 0) { order[at] = order[at - 1]; at--; }
                    order[at] = i;
                }
                double total = 0;
                for (int slot = 0; slot < MaxInfluences; slot++) total += scores[order[slot]];
                for (int slot = 0; slot < MaxInfluences; slot++)
                {
                    skinIndex[vertex * 4 + slot] = order[slot];
                    skinWeight[vertex * 4 + slot] = (float)(scores[order[slot]] / total);
                }
            }
        }

        private static double SegmentDistance(in D3 p, in D3 a, in D3 b)
        {
            D3 ab = D3.Sub(b, a);
            double t = Math.Max(0, Math.Min(1, D3.Dot(D3.Sub(p, a), ab) / Math.Max(1e-9, D3.Dot(ab, ab))));
            return D3.Length(D3.Sub(p, D3.Add(a, D3.Scale(ab, t))));
        }

        /// <summary>A small insertion-ordered map of bone to share (the JS's `new Map()` the weights are mixed in).</summary>
        private sealed class Mix
        {
            public readonly int[] Keys = new int[32];
            public readonly double[] Values = new double[32];
            public int Count;
            private readonly int[] _order = new int[32];

            public void Clear() => Count = 0;
            public int IndexOf(int bone) { for (int k = 0; k < Count; k++) if (Keys[k] == bone) return k; return -1; }
            public double Get(int bone) { int k = IndexOf(bone); return k < 0 ? 0 : Values[k]; }
            public void Set(int bone, double value)
            {
                int k = IndexOf(bone);
                if (k >= 0) { Values[k] = value; return; }
                Keys[Count] = bone; Values[Count] = value; Count++;
            }
            public void Add(int bone, double value) => Set(bone, Get(bone) + value);

            /// <summary>`[...map].sort((a, b) => b[1] - a[1]).slice(0, 4)`, summed to one (`|| 1`), into the vertex's four slots.</summary>
            public void Write(int vertex, int[] skinIndex, float[] skinWeight, bool orOne = true)
            {
                for (int i = 0; i < Count; i++)
                {
                    int at = i;
                    while (at > 0 && Values[_order[at - 1]] - Values[i] < 0) { _order[at] = _order[at - 1]; at--; }
                    _order[at] = i;
                }
                int kept = Math.Min(4, Count);
                double total = 0;
                for (int slot = 0; slot < kept; slot++) total += Values[_order[slot]];
                if (orOne && (total == 0 || double.IsNaN(total))) total = 1;
                for (int slot = 0; slot < 4; slot++)
                {
                    skinIndex[vertex * 4 + slot] = slot < kept ? Keys[_order[slot]] : 0;
                    skinWeight[vertex * 4 + slot] = slot < kept ? (float)(Values[_order[slot]] / total) : 0f;
                }
            }
        }

        private static readonly int[] TrunkBones = { Rig.Pelvis, Rig.Spine, Rig.Chest };
        private static bool IsArmBone(int bone) => bone == Rig.LUpperArm || bone == Rig.LForearm || bone == Rig.RUpperArm || bone == Rig.RForearm;

        /// <summary>
        /// loftbody.js baseHeatWeights (:3660): each point with bone heat (the skin's own, a worn point's from the skin beneath it) and not held
        /// rigid takes the model's weights, its one trunk bone's share parted among the pelvis, spine and chest by their distance weights, the
        /// armpit narrowed (LOFT.armpit). <paramref name="positions"/> the points' weight positions (doubles, as the JS's array).
        /// </summary>
        public static void BaseHeatWeights(int[] skinIndex, float[] skinWeight, (int[] bones, double[] weights)[] heat, double[] positions, BoneFrame[] frames, bool[] rigid, string[] names, FitSpec spec)
        {
            var picked = new List<int>();
            for (int vertex = 0; vertex < heat.Length; vertex++) if (heat[vertex].bones != null && !rigid[vertex]) picked.Add(vertex);
            var subset = new float[picked.Count * 3];
            for (int index = 0; index < picked.Count; index++) for (int axis = 0; axis < 3; axis++) subset[index * 3 + axis] = (float)positions[picked[index] * 3 + axis];
            var trunkMask = new int[picked.Count];
            int mask = 0;
            foreach (int bone in TrunkBones) mask |= 1 << bone;
            for (int i = 0; i < trunkMask.Length; i++) trunkMask[i] = mask;
            var trunkIndex = new int[picked.Count * 4];
            var trunkWeight = new float[picked.Count * 4];
            SkinWeights(subset, frames, trunkMask, trunkIndex, trunkWeight);
            var mix = new Mix();
            for (int index = 0; index < picked.Count; index++)
            {
                int vertex = picked[index];
                mix.Clear();
                (int[] bones, double[] weights) own = heat[vertex];
                for (int h = 0; h < own.bones.Length; h++)
                {
                    double w = own.weights[h];
                    string name = names[own.bones[h]];
                    if (name == "trunk")
                    {
                        for (int slot = 0; slot < 4; slot++)
                        {
                            float share = trunkWeight[index * 4 + slot];
                            if (share > 0) mix.Add(trunkIndex[index * 4 + slot], w * share);
                        }
                    }
                    else mix.Add(Array.IndexOf(Rig.Names, name), w);
                }
                // (The armpit: the arm's share against all the rest's, each raised to a power and summed to one again.)
                double sharp = BaseBody.ArmpitSharpness(new D3(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]), frames);
                if (sharp > 0)
                {
                    double arm = 0, total = 0;
                    for (int k = 0; k < mix.Count; k++)
                    {
                        total += mix.Values[k];
                        if (IsArmBone(mix.Keys[k])) arm += mix.Values[k];
                    }
                    double share = total > 0 ? arm / total : 0;
                    if (share > 0 && share < 1)
                    {
                        double power = 1 + spec.ArmpitSharpen * sharp;
                        double sp = JsMath.Pow(share, power);
                        double sharpened = sp / (sp + JsMath.Pow(1 - share, power));
                        for (int k = 0; k < mix.Count; k++) mix.Values[k] = mix.Values[k] * (IsArmBone(mix.Keys[k]) ? sharpened / share : (1 - sharpened) / (1 - share));
                    }
                }
                mix.Write(vertex, skinIndex, skinWeight);
            }
        }

        /// <summary>
        /// loftbody.js stiffWeights (:940): stiff bodies ride whole: every point of one takes the mean of its points' weights (a plate's sharpened,
        /// LOFT.stiff.sharpen; a board hung at the shoulder partly the chest's, LOFT.stiff.hung); a row holds as a hoop where the body under it moves as one.
        /// </summary>
        public static void StiffWeights(int[] skinIndex, float[] skinWeight, int[] stiff, Dictionary<int, string> kinds, FitSpec spec)
        {
            var groups = new Dictionary<int, List<int>>();
            var groupOrder = new List<int>();
            for (int vertex = 0; vertex < stiff.Length; vertex++)
            {
                int body = stiff[vertex];
                if (body == 0) continue;
                if (!groups.TryGetValue(body, out List<int> list)) { groups[body] = list = new List<int>(); groupOrder.Add(body); }
                list.Add(vertex);
            }
            var sums = new Mix();
            var mean = new Mix();
            var shares = new Mix();
            foreach (int body in groupOrder)
            {
                List<int> vertices = groups[body];
                sums.Clear();
                foreach (int vertex in vertices)
                    for (int slot = 0; slot < 4; slot++)
                    {
                        double share = skinWeight[vertex * 4 + slot];
                        if (share > 0) sums.Add(skinIndex[vertex * 4 + slot], share);
                    }
                string kind = kinds.TryGetValue(body, out string k) ? k : null;
                double power = kind == "plate" ? spec.StiffSharpen : 1;
                mean.Clear();
                for (int i = 0; i < sums.Count; i++) mean.Set(sums.Keys[i], JsMath.Pow(sums.Values[i] / vertices.Count, power));
                double total = 0;
                for (int i = 0; i < mean.Count; i++) total += mean.Values[i];
                if (total == 0 || double.IsNaN(total)) total = 1;
                if (kind == "plate")
                {
                    foreach (int vertex in vertices) mean.Write(vertex, skinIndex, skinWeight);
                    continue;
                }
                if (kind == "hung")
                {
                    shares.Clear();
                    for (int i = 0; i < mean.Count; i++) shares.Set(mean.Keys[i], (mean.Values[i] / total) * (1 - spec.StiffHung));
                    shares.Set(Rig.Chest, shares.Get(Rig.Chest) + spec.StiffHung);
                    foreach (int vertex in vertices) shares.Write(vertex, skinIndex, skinWeight);
                    continue;
                }
                // A row holds as a hoop where the body under it moves as one; a point of it over another limb goes with that limb.
                var hoop = new Mix();
                for (int i = 0; i < mean.Count; i++) hoop.Set(mean.Keys[i], mean.Values[i] / total);
                // (A panel hanging from the waist is sewn there: its points go with the trunk by as much more as they are the trunk's than the panel is.)
                double hangs = 1;
                if (kind == "panel")
                {
                    hangs = 0;
                    foreach (int bone in TrunkBones) hangs += hoop.Get(bone);
                }
                foreach (int vertex in vertices)
                {
                    double shared = 0;
                    for (int slot = 0; slot < 4; slot++) shared += Math.Min(skinWeight[vertex * 4 + slot], hoop.Get(skinIndex[vertex * 4 + slot]));
                    double sewn = 0;
                    if (hangs < 1)
                    {
                        double ownTrunk = 0;
                        for (int slot = 0; slot < 4; slot++) if (Array.IndexOf(TrunkBones, skinIndex[vertex * 4 + slot]) >= 0) ownTrunk += skinWeight[vertex * 4 + slot];
                        sewn = Math.Max(0, Math.Min(1, (ownTrunk - hangs) / (1 - hangs)));
                    }
                    double hold = shared * shared * (kind == "coat" ? 1 - spec.StiffCoat : 1) * (1 - sewn);
                    shares.Clear();
                    for (int i = 0; i < hoop.Count; i++) shares.Set(hoop.Keys[i], hoop.Values[i] * hold);
                    for (int slot = 0; slot < 4; slot++)
                    {
                        double share = skinWeight[vertex * 4 + slot];
                        if (share > 0) shares.Add(skinIndex[vertex * 4 + slot], share * (1 - hold));
                    }
                    shares.Write(vertex, skinIndex, skinWeight);
                }
            }
        }

        // ================================================================================================================ drape

        /// <summary>detailmaps.js drapeOf (:748): a material's share of the reference cloth's movement: `swing` by its bending length, `air` by its weight.</summary>
        public static void DrapeOf(string material, string role, out double swing, out double air)
        {
            int at;
            if (role != null && Array.IndexOf(FitFinishTables.InterfacedRoles, role) >= 0) at = Array.IndexOf(FitFinishTables.DrapeNames, "canvassed");
            else
            {
                at = material != null ? Array.IndexOf(FitFinishTables.DrapeNames, material) : -1;
                if (at < 0) at = Array.IndexOf(FitFinishTables.DrapeNames, "default");
            }
            double weight = FitFinishTables.DrapeWeight[at], bend = FitFinishTables.DrapeBend[at];
            int reference = Array.IndexOf(FitFinishTables.DrapeNames, "reference");
            double refWeight = FitFinishTables.DrapeWeight[reference], refBend = FitFinishTables.DrapeBend[reference];
            double Clamp(double value) => Math.Min(FitFinishTables.DrapeRangeHigh, Math.Max(FitFinishTables.DrapeRangeLow, value));
            double s = (1 + JsMath.Pow(refBend / FitFinishTables.DrapeRuleBend, 2)) / (1 + JsMath.Pow(bend / FitFinishTables.DrapeRuleBend, 2));
            double a = JsMath.Pow(refWeight / weight, FitFinishTables.DrapeRuleAir);
            swing = Clamp(s);
            air = Clamp(a);
        }

        /// <summary>
        /// loftbody.js clothDrape (:6428): each loose point's movement by its cloth (drapeOf, from its role's material: clothMaterialOf): its
        /// looseness times the cloth's swing share, in place; returns each point's share of the wind (0 where it does not move as cloth).
        /// </summary>
        public static float[] ClothDrape(float[] sway, string[] regions, FitFinishInputs inputs)
        {
            var air = new float[sway.Length];
            var byRole = new Dictionary<string, (double swing, double air)>();
            for (int vertex = 0; vertex < sway.Length; vertex++)
            {
                if (!(sway[vertex] > 0)) continue;
                string role = regions[vertex];
                if (!byRole.TryGetValue(role, out var drape))
                {
                    DrapeOf(DetailMaps.ClothMaterialOf(inputs.Look, role, inputs.Faction, inputs.Outfit) ?? "default", role, out double swing, out double a);
                    byRole[role] = drape = (swing, a);
                }
                sway[vertex] = (float)(sway[vertex] * drape.swing);
                air[vertex] = (float)drape.air;
            }
            return air;
        }
    }
}
