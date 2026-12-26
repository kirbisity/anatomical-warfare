using System;
using System.Collections.Generic;
using Hacs.Viewer.Env;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The plants of a staged place (slice L0, PARITY D52: one shared world system). What stands is the source's: its planting (Planting.PlantTrees and PlantRocks on the
    /// place's own height field under its day's sun, as PlantScene plants the field and Sarhu) and its grass (the land's blades, BladeLow to BladeHigh, over the near
    /// map's sward, straw where envDryAt says, as the source's grass shader grows and colours them). How it stands is the flagship wood's (ShowcaseForest): its Poly Haven
    /// pines and firs, their young and far selves, the shrub, the fern, the grass tufts and the rocks, on the Forest shader, each in the source's own colours (the
    /// kind's leaf and bark, PLACE_ENV's grass, dry and rock) over its map's mean, and drawn instanced from one buffer on the graphics card. A kind the wood has no
    /// model of (the broadleaves, olive, bamboo) stands as the wood stands every planted tree: a pine or fir as tall. Decoration only: nothing here is a solid, and the
    /// sim is never asked.
    /// </summary>
    public sealed class PlacePlants : IDisposable
    {
        /// <summary>How a thing is stood: a tall tree, a young one, a shrub, a fern, a tuft of a planted kind, the ground's grass (green or straw), a rock.</summary>
        public enum Form { Tree, Young, Shrub, Fern, Tuft, Grass, Dry, Rock }

        /// <summary>One thing stood: its form, the source's kind (PlantTables.Kinds; a rock: its form; -1 for the ground's grass), where (the source's x, z; m), how tall
        /// (m; a rock: its size) and its turn (degrees).</summary>
        public struct Stand
        {
            public Form Form;
            public int Kind;
            public double X, Z, Height, Turn;
        }

        /// <summary>The source's least blade (HacsGrass: step(0.012, tall)): a blade shorter is not drawn.</summary>
        public const double LeastBlade = 0.012;

        /// <summary>
        /// The form a source kind is stood as, by its own numbers (TreeKind): a kind of the ground's (Tuft) a fern when it grows over 0.6 m (dock, bracken), else a grass
        /// tuft (rosette, bunch, thorn); a woody kind a tree when it starts at 4 m, else a shrub; a tree lower than the wood's tall ones (ForestLook.TallFrom) a young one.
        /// </summary>
        public static Form FormOf(TreeKind kind, double height, double tallFrom) =>
            kind.Tuft ? (kind.HeightHi > 0.6 ? Form.Fern : Form.Tuft) : kind.HeightLo >= 4 ? (height >= tallFrom ? Form.Tree : Form.Young) : Form.Shrub;

        /// <summary>The source's planted place of <paramref name="key"/>, or null.</summary>
        public static PlantPlace PlantedOf(string key) => key != null && Array.Exists(PlantTables.Places, p => p.Name == key) ? PlantTables.Place(key) : null;

        /// <summary>
        /// What the source plants at <paramref name="key"/> round a floor of half sizes (m), on <paramref name="height"/> under <paramref name="sun"/> (the JS's axes),
        /// kept off the level ground as PlantScene keeps it: the trees and the rocks within <paramref name="reach"/> m each way (the wood's TreeReach when stood), each in its form.
        /// </summary>
        public static List<Stand> Plan(string key, HeightField height, double[] sun, double halfX, double halfZ, double reach, double tallFrom)
        {
            var stands = new List<Stand>();
            PlantPlace place = PlantedOf(key);
            LandPlace land = LandPlaces.Find(key);
            if (place == null || land == null || height == null) return stands;
            LieArena arena = LieArena.Of(halfX, halfZ);
            double keepX = Math.Max(double.IsNaN(land.KeepX) ? 0 : land.KeepX, arena.HalfX + 2);
            double keepZ = Math.Max(double.IsNaN(land.KeepZ) ? 0 : land.KeepZ, arena.HalfZ + 2);
            var prints = new List<Footprint>();
            var turns = new System.Random((int)place.Seed * 131 + 11);
            foreach (PlantedTree tree in Planting.PlantTrees(place, height, sun, keepX, keepZ, prints))
            {
                double turn = turns.NextDouble() * 360.0;
                if (Math.Abs(tree.X) > reach || Math.Abs(tree.Z) > reach) continue;
                stands.Add(new Stand { Form = FormOf(PlantTables.Kinds[tree.Kind], tree.Height, tallFrom), Kind = tree.Kind, X = tree.X, Z = tree.Z, Height = tree.Height, Turn = turn });
            }
            foreach (PlantedRock rock in Planting.PlantRocks(place, height, sun, keepX, keepZ, prints))
            {
                if (Math.Abs(rock.X) > reach || Math.Abs(rock.Z) > reach) continue;
                stands.Add(new Stand { Form = Form.Rock, Kind = rock.Form, X = rock.X, Z = rock.Z, Height = rock.Size, Turn = rock.Turn * 180.0 / Math.PI });
            }
            // (the floor's natural edges, the same as PlantScene plants them: the owner, 2026-12-18, no fences round a battlefield)
            var edgeTrees = new List<PlantedTree>();
            var edgeRocks = new List<PlantedRock>();
            NaturalEdges.Plant(key, halfX, halfZ, height, sun, edgeTrees, edgeRocks);
            foreach (PlantedTree tree in edgeTrees)
                if (Math.Abs(tree.X) <= reach && Math.Abs(tree.Z) <= reach) stands.Add(new Stand { Form = FormOf(PlantTables.Kinds[tree.Kind], tree.Height, tallFrom), Kind = tree.Kind, X = tree.X, Z = tree.Z, Height = tree.Height, Turn = turns.NextDouble() * 360.0 });
            foreach (PlantedRock rock in edgeRocks)
                if (Math.Abs(rock.X) <= reach && Math.Abs(rock.Z) <= reach) stands.Add(new Stand { Form = Form.Rock, Kind = rock.Form, X = rock.X, Z = rock.Z, Height = rock.Size, Turn = rock.Turn * 180.0 / Math.PI });
            return stands;
        }

        /// <summary>
        /// The ground's grass of <paramref name="land"/>: <paramref name="count"/> tufts sown over <paramref name="reach"/> m round the floor's middle (denser near it, as the
        /// wood sows its own), each as tall as the source's blade there (lerp(BladeLow, BladeHigh, r) times the near map's sward: short where grazed, trodden or worn),
        /// none shorter than the source's least blade; straw where envDryAt with the blade's own share (r - 0.5) / 2 says, as the source colours its blades.
        /// </summary>
        private static int Seed(string key) { int h = 17; foreach (char c in key ?? "") h = h * 31 + c; return h & 0xffff; }

        public static List<Stand> Grass(LandPlace land, NearMapData map, int count, double reach, int seed, Func<double, double, double> sward = null)
        {
            var stands = new List<Stand>();
            if (land == null) return stands;
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                double r = Math.Pow(random.NextDouble(), 0.75) * reach, a = random.NextDouble() * 2.0 * Math.PI;
                double share = random.NextDouble(), straw = random.NextDouble(), turn = random.NextDouble() * 360.0;
                double x = Math.Cos(a) * r, z = Math.Sin(a) * r;
                double kept = (map != null ? PlaceGround.MapAt(map, x, z, 1) : 1.0) * (sward != null ? sward(x, z) : 1.0);
                double tall = (land.BladeLow + (land.BladeHigh - land.BladeLow) * share) * kept;
                if (tall < LeastBlade) continue;
                double dry = Math.Min(1.0, Math.Max(0.0, PlaceGround.DryAt(x, z, land.DryShare) + (share - 0.5) * 0.5));
                stands.Add(new Stand { Form = straw < dry ? Form.Dry : Form.Grass, Kind = -1, X = x, Z = z, Height = tall, Turn = turn });
            }
            return stands;
        }

        // ---- standing them

        public int Trees { get; private set; }
        public int Plants { get; private set; }
        /// <summary>A stood place's grass reach (m) and the rings it sows (0 near, 1 mid; the wood's far rings left to the terrain's grass layer).</summary>
        public static float StoodReach = 16f, StoodPlantReach = 25f, NearFuller = 1.5f;
        public static int StoodRings = 2;
        /// <summary>Round 13: how far from the floor's middle (m) a stood place's rocks cast shadows.</summary>
        public static float StoodRockShadow = 16f;

        public int Tufts { get; private set; }
        public int Rocks { get; private set; }
        public long Triangles { get; private set; }
        /// <summary>Round 13: the triangles by model and whether they cast, for the budget's log.</summary>
        public readonly SortedDictionary<string, long> Cost = new SortedDictionary<string, long>();

        internal sealed class Model { public Mesh Mesh; public Material[] Materials; public float Height, Radius; }
        private sealed class Batch { public Mesh Mesh; public int Sub; public Material Material; public int Count; public Bounds Bounds; public bool Cast; public MaterialPropertyBlock Block; }

        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string, Model[]> _models = new Dictionary<string, Model[]>();
        private GraphicsBuffer _buffer;

        /// <summary>
        /// Stand <paramref name="key"/>'s plants on <paramref name="surface"/> (a point's height on the ground drawn: the stage's near Terrain, or its tiles), the planting on <paramref name="height"/>
        /// under <paramref name="sun"/>, the grass over <paramref name="map"/>; <paramref name="grassShare"/> of the wood's tufts (the tier's cap).
        /// </summary>
        /// <para><paramref name="landOver"/> (lane 4): a place without a land of its own sows its dressed land's grass alone (no planting), thinned by <paramref name="sward"/> (the source's x, z: 0..1).</para>
        public PlacePlants(string key, HeightField height, NearMapData map, double[] sun, double halfX, double halfZ, Func<Vector3, float> surface, float grassShare,
            LandPlace landOver = null, Func<double, double, double> sward = null) => LoadSteps.Drain(StandSteps(key, height, map, sun, halfX, halfZ, surface, grassShare, landOver, sward));

        /// <summary>None stood yet: <see cref="StandSteps"/> stands them.</summary>
        public PlacePlants() { }

        /// <summary>The planting, some of it a step (LoadSteps); once.</summary>
        public System.Collections.IEnumerator StandSteps(string key, HeightField height, NearMapData map, double[] sun, double halfX, double halfZ, Func<Vector3, float> surface, float grassShare,
            LandPlace landOver = null, Func<double, double, double> sward = null)
        {
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            LandPlace land = landOver ?? PlaceGround.CoverLand(key);
            PlantPlace place = PlantedOf(key);
            if (shader == null || ShowcaseForest.Load == null || surface == null || land == null || (place == null && landOver == null)) yield break;
            // (a model file is read once in a player: its far trees' thinnings are made from the bytes held while the place is planted)
            using IDisposable held = ShowcaseForest.HoldModelBytes();
            int seed = place != null ? (int)place.Seed * 131 + 7 : Seed(key);
            // (the family recipe: the flagship wood's numbers as its kept look tunes them)
            var look = new ForestLook();
            ShowcaseTuning.Apply("forest", look);
            // (round 5: a stood place's plants and rocks to StoodPlantReach m each way, not the wood's 70, and their shadows in every cascade: they were most of the plain's 13.7M triangles after its grass was cut)
            look.TreeReach = Mathf.Min(look.TreeReach, StoodPlantReach);
            float Ground(double x, double z)
            {
                var p = new Vector3((float)x, 0f, -(float)z);
                return surface(p);
            }
            Color[] colours = PlaceGround.ColoursOf(land);
            // (next20: warmed as the weather warms the ground, as the terrain's layers are)
            for (int c = 0; c < colours.Length; c++) colours[c] = PlaceLookApplier.Warmed(key, colours[c]);
            var lists = new Dictionary<string, (Model model, bool cast, List<Matrix4x4> at)>();
            void Put(string models, Func<Model[]> make, int pick, Vector3 at, float turn, Vector3 scale, bool cast)
            {
                if (!_models.TryGetValue(models, out Model[] set)) _models[models] = set = make();
                if (set.Length == 0) return;
                Model model = set[Math.Abs(pick) % set.Length];
                string group = models + "#" + Math.Abs(pick) % set.Length + (cast ? "+" : "-");
                if (!lists.TryGetValue(group, out var list)) lists[group] = list = (model, cast, new List<Matrix4x4>());
                list.at.Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, turn, 0f), scale));
            }

            // ---- the planting
            long since = LoadLap.Now;
            foreach (Stand s in place != null ? Plan(key, height, sun, halfX, halfZ, look.TreeReach, look.TallFrom) : new List<Stand>())
            {
                if (LoadLap.MsSince(since) > 20) { yield return "plants: planted"; since = LoadLap.Now; }
                var at = new Vector3((float)s.X, 0f, -(float)s.Z);
                at.y = Ground(s.X, s.Z);
                float far = at.magnitude;
                int pick = (int)(Math.Abs(s.X * 7.13 + s.Z * 3.71) * 10.0);
                if (s.Form == Form.Rock)
                {
                    // (round 13: a rock casts a shadow only near the floor: 65 rocks of 5-16 thousand triangles each, drawn again in every cascade, were the Last Gate's most)
                    Put("rock", () => Models(shader, "rock_moss_set_01", m => Stone(m, colours[3])), s.Kind, at, (float)s.Turn, Vector3.one * (float)s.Height, far < StoodRockShadow);
                    Rocks++;
                    continue;
                }
                TreeKind kind = PlantTables.Kinds[s.Kind];
                Color leaf = PlaceGround.Hex(kind.Leaf[0]), leaf2 = PlaceGround.Hex(kind.Leaf[Math.Min(1, kind.Leaf.Length - 1)]), bark = PlaceGround.Hex(kind.Bark);
                string tag = kind.Name;
                switch (s.Form)
                {
                    case Form.Tree:
                    case Form.Young:
                    {
                        // (round 13: whole only within the wood's FullTrees of the floor's middle, then the far self, thinned past ThinFrom and harder past ThinFar
                        // (ShowcaseForest.ThinParts): the Last Gate's fourteen trees were 4M triangles stood whole, 16M drawn with their depth and shadows)
                        bool tall = s.Form == Form.Tree, near = far <= (PlaceLookApplier.Tier == PlaceTier.Phone ? look.FullTreesPhone : look.FullTrees);
                        int thin = far < look.ThinFrom ? 1 : Mathf.Max(1, Mathf.RoundToInt(far < look.ThinFar ? look.ThinOne : look.ThinOneFar));
                        string lighter = thin > 1 ? "~" + thin : "";
                        string ids = tall ? (near ? "pine_tree_01|fir_tree_01" : "pine_tree_01@_far" + lighter + "|fir_tree_01@_far" + lighter)
                            : (near ? "pine_sapling_medium|fir_sapling_medium" : "pine_sapling_medium@_far" + lighter + "|fir_sapling_medium@_far" + lighter);
                        string name = ids + "/" + tag;
                        if (!_models.TryGetValue(name, out Model[] set)) _models[name] = set = Models(shader, ids, m => Tree(m, look, leaf, leaf2, bark));
                        if (set.Length == 0) break;
                        Model model = set[pick % set.Length];
                        float scale = Mathf.Clamp((float)s.Height / Mathf.Max(0.1f, model.Height), 0.7f, 1.7f);
                        Put(name, () => set, pick, at - Vector3.up * 0.04f * scale, (float)s.Turn, new Vector3(scale * (tall ? look.Girth : 1f), scale, scale * (tall ? look.Girth : 1f)), far < (tall ? look.ShadowTrees : look.ShadowYoung));
                        Trees++;
                        // (live3: the trunk's skirt: shrubs and ferns at its foot, so it does not stand straight out of the lawn)
                        if (tall && far < SkirtReach)
                            for (int k = 0; k < SkirtPlants; k++)
                            {
                                double u = Math.Abs(Math.Sin(pick * 12.9898 + k * 78.233)) % 1.0, v = Math.Abs(Math.Sin(pick * 4.1414 + k * 31.7)) % 1.0;
                                double a = u * 2 * Math.PI, d = 1.0 + 2.6 * v;
                                double sx = s.X + Math.Cos(a) * d, sz = s.Z + Math.Sin(a) * d;
                                var sat = new Vector3((float)sx, Ground(sx, sz), -(float)sz);
                                bool fern = k % 3 == 2;
                                string sids = fern ? "fern_02" : "shrub_02";
                                string sname = sids + "/skirt/" + tag;
                                Color sl = leaf, sl2 = leaf2;
                                Put(sname, () => Models(shader, sids, m => Leafy(m, look, sl, sl2)), pick + k, sat, (float)(v * 360.0),
                                    Vector3.one * (float)((fern ? 0.7 : 0.55) + 0.6 * u), far < look.ShadowYoung);
                                Plants++;
                            }
                        break;
                    }
                    case Form.Shrub:
                    case Form.Fern:
                    case Form.Tuft:
                    {
                        string ids = s.Form == Form.Shrub ? "shrub_02" : s.Form == Form.Fern ? "fern_02" : TuftSpecs(key);
                        string name = ids + "/" + tag;
                        if (!_models.TryGetValue(name, out Model[] set))
                            _models[name] = set = Models(shader, ids, m =>
                            {
                                // (final: the weather's finish on the low broad leaves (dock, bracken, shrubs): under the storm's hard sun they stood as emerald blobs on an olive land)
                                // (desert 4: and on a planted kind's tufts: a few stood bright green among the steppe's dry scrub)
                                Color Low(Color c) => LowLeaf(key, c);
                                if (s.Form == Form.Tuft) Blade(m, look, Low(leaf), LitThrough(key));
                                else Leafy(m, look, Low(leaf), Low(leaf2));
                            });
                        if (set.Length == 0) break;
                        Model model = set[pick % set.Length];
                        float scale = (float)s.Height / Mathf.Max(0.05f, model.Height);
                        Put(name, () => set, pick, at - Vector3.up * 0.02f * scale, (float)s.Turn, Vector3.one * scale, s.Form != Form.Tuft && far < look.ShadowYoung);
                        Plants++;
                        break;
                    }
                }
            }

            // ---- the ground's grass
            // (round 5: a stood place's grass is the fight's near ground, not the wood's floor: sown to StoodReach m (the count scaled with the area, so the
            // density near the fight is the share's), and nothing past the mid ring: the terrain's own grass layer carries the far ground)
            float reachWas = look.GrassReach;
            look.GrassReach = Mathf.Min(look.GrassReach, StoodReach);
            int count = (int)(look.Grass * Mathf.Clamp01(grassShare) * (look.GrassReach * look.GrassReach) / Mathf.Max(1f, reachWas * reachWas));
            // (desert 4: the steppe's tufts from the straw scan alone)
            string tuftSpecs = TuftSpecs(key, MixedTufts);
            yield return "plants: planted";
            var green = Models(shader, tuftSpecs, m => Blade(m, look, LowLeaf(key, colours[0]), LitThrough(key)));
            // (the dry tufts stood almost white at Sarhu and in Pyongyang's snow, straw at Tumu: there the straw scan takes the dry colour at a ratio near 1; on a mixed
            // set the dry colour goes over a green scan by its ratio to the scan's mean, several times over, and its light blades clip; the dry blade let the whole sun
            // through besides, and a snow land's dry colour is the snow's. Over a mixed set: the ratio held, little light through, and a pale land's tufts straw)
            yield return "plants: green tufts read";
            bool mixed = !PlaceDress.For(key).StrawTufts;
            var straw = Models(shader, tuftSpecs, m => Blade(m, look, mixed ? Straw(colours[1]) : colours[1], mixed ? StrawThrough : 1f, mixed ? StrawMost : 0f));
            yield return "plants: dry tufts read";
            since = LoadLap.Now;
            if (green.Length > 0 && straw.Length > 0)
            {
                // (the wood's rings: a tuft's lighter selves farther out, a share of its blades kept and each widened (ShowcaseForest.Thin); measured from the floor's
                // middle, as the wood measures without its cameras)
                int[] oneIn = { 1, 2, 4, 6 };
                float[] widen = { 1f, 1.4f, 1.9f, 2.3f };
                Model[] Ringed(Model[] set, int ring)
                {
                    if (ring == 0) return set;
                    var thin = new Model[set.Length];
                    for (int k = 0; k < set.Length; k++) thin[k] = new Model { Mesh = ShowcaseForest.Thin(set[k].Mesh, oneIn[ring], widen[ring]), Materials = set[k].Materials, Height = set[k].Height, Radius = set[k].Radius };
                    return thin;
                }
                float across = look.GrassWide / Mathf.Max(0.01f, look.GrassTall);
                var random = new System.Random(look.Seed);
                foreach (Stand s in Grass(land, map, count, look.GrassReach, seed, sward))
                {
                    if (LoadLap.MsSince(since) > 20) { yield return "plants: grass sown"; since = LoadLap.Now; }
                    var at = new Vector3((float)s.X, 0f, -(float)s.Z);
                    at.y = Ground(s.X, s.Z) - 0.02f;
                    int pick = random.Next(green.Length);
                    float r = at.magnitude, spread = (float)random.NextDouble();
                    int ring = r < look.GrassNear ? 0 : r < look.GrassMid ? 1 : r < look.GrassFar ? 2 : 3;
                    if (ring >= StoodRings) continue;
                    if (ring == 3 && random.NextDouble() > look.GrassFarShare) continue;
                    float tall = (float)s.Height / Mathf.Max(0.05f, green[pick].Height), wide = tall * across * (0.8f + 0.5f * spread) * (ring == 3 ? 1.35f : 1f);
                    // (round 6: the near and mid tufts fuller (wider, a little taller) to win back the sward the budget thinned, at no cost in triangles)
                    if (ring == 0) { wide *= NearFuller; tall *= 1.12f; } else if (ring == 1) wide *= 1.25f;
                    Model[] set = s.Form == Form.Dry ? straw : green;
                    Put((s.Form == Form.Dry ? "dry" : "grass") + ring, () => Ringed(set, ring), pick, at, (float)s.Turn, new Vector3(wide, tall, wide), false);
                    Tufts++;
                }
            }

            yield return "plants: grass sown";
            // ---- one buffer, a batch a run of it (a model's submesh with its material)
            var all = new List<Matrix4x4>();
            foreach (var pair in lists)
            {
                (Model model, bool cast, List<Matrix4x4> at) = pair.Value;
                var bounds = new Bounds(at[0].GetColumn(3), Vector3.zero);
                float most = 0f;
                foreach (Matrix4x4 m in at) { bounds.Encapsulate(m.GetColumn(3)); most = Mathf.Max(most, Mathf.Max(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude)); }
                // (round each root: the model's reach at the largest scale stood, up as well as down for the wind and the sinking)
                bounds.Expand(2f * most * new Vector3(model.Radius, model.Height, model.Radius) + Vector3.one);
                for (int sub = 0; sub < model.Mesh.subMeshCount; sub++)
                {
                    if (sub >= model.Materials.Length || model.Materials[sub] == null) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetInt("_HacsTuftBase", all.Count);
                    _batches.Add(new Batch { Mesh = model.Mesh, Sub = sub, Material = model.Materials[sub], Count = at.Count, Bounds = bounds, Cast = cast, Block = block });
                    Triangles += model.Mesh.GetIndexCount(sub) / 3 * at.Count;
                    string kind = pair.Key.Split('#')[0].Split('/')[0] + (cast ? " cast" : "");
                    Cost.TryGetValue(kind, out long had); Cost[kind] = had + model.Mesh.GetIndexCount(sub) / 3 * at.Count;
                }
                all.AddRange(at);
            }
            {
                var line = new System.Text.StringBuilder("[places] " + key + "'s plants by kind (" + Trees + " trees, " + Plants + " plants, " + Rocks + " rocks): ");
                foreach (var kv in Cost) line.Append(kv.Key).Append(' ').Append((kv.Value / 1e6).ToString("0.00")).Append("M, ");
                Debug.Log(line.ToString());
            }
            if (all.Count == 0) yield break;
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _buffer);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        // (each camera's frame: the batches queued for it, before it culls)
        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: urp");
            DrawPlants(context, camera);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: plants");
        }

        private void DrawPlants(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            foreach (Batch b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, b.Sub, b.Material, b.Bounds, b.Count, b.Block, b.Cast ? ShadowCastingMode.On : ShadowCastingMode.Off, true, 0, camera, LightProbeUsage.Off);
        }

        // ---- the materials, dressed as the wood dresses its own, in the source's colours over each map's mean

        /// <summary>(live3) The landscape's trees: the crowns' sun wrapped round (Forest _Wrap: a lit side, not a dark blob), their light let through times
        /// <see cref="CrownThrough"/>, the bark's colour times <see cref="BarkLift"/> (grey-brown, not black).</summary>
        public static float CrownWrap = 0.6f, CrownThrough = 1.6f, BarkLift = 2.2f;

        /// <summary>(live3) The planted trees' skirts: within this many metres of the middle each tall tree has this many shrubs and ferns at its foot.</summary>
        public static float SkirtReach = 220f;
        public static int SkirtPlants = 4;

        internal static void Tree(Material m, ForestLook look, Color leaf, Color leaf2, Color bark)
        {
            bark = new Color(Mathf.Min(1f, bark.r * BarkLift), Mathf.Min(1f, bark.g * BarkLift), Mathf.Min(1f, bark.b * BarkLift), bark.a);
            if (m.name.Contains("twig") || m.name.Contains("leaves") || m.name.Contains("branches"))
            {
                m.SetColor("_Tint", Over(m, leaf)); m.SetColor("_Tint2", Over(m, leaf2)); m.SetFloat("_Foliage", 0.35f); m.SetFloat("_Cull", 0f);
                Color through = look.NeedleThrough;
                m.SetColor("_Translucency", new Color(through.r * CrownThrough, through.g * CrownThrough, through.b * CrownThrough, through.a)); m.SetVector("_Wind", new Vector4(look.CrownSway, look.CrownShake, 14f, 0)); m.SetFloat("_Rough", look.LeafRough); m.SetFloat("_NormalScale", 0.5f);
                m.SetFloat("_Wrap", CrownWrap);
            }
            else
            {
                m.SetColor("_Tint", Over(m, bark)); m.SetColor("_Tint2", Over(m, bark)); m.SetFloat("_Rough", look.BarkRough);
                m.SetVector("_Wind", new Vector4(look.CrownSway, 0, 14f, 0));
            }
        }

        /// <summary>The ground's own tufts' meshes: both grass scans (grass_medium_01 fresh green with seed plumes, grass_medium_02 straw).</summary>
        public const string MixedTufts = "grass_medium_02:a|grass_medium_01:d|grass_medium_02:a|grass_medium_01:e|grass_medium_02:b";
        /// <summary>(desert 4) The straw scan's meshes alone.</summary>
        public const string StrawTufts = "grass_medium_02:a|grass_medium_02:b|grass_medium_02:c|grass_medium_02:e";

        /// <summary>
        /// (desert 4) The meshes place <paramref name="key"/>'s tufts are stood from: <paramref name="other"/> (every mesh of both scans, or the ground's mixed
        /// five) unless the place's dressing asks for straw alone (PlaceDress.StrawTufts: the steppe). Every mesh of grass_medium_01 is fresh green blades with
        /// white seed plumes (its meshes' texels average 72, 76, 34 against the straw scan's 132, 119, 90), and a tuft's tint is one factor over a whole scan,
        /// measured on a mean that is mostly the scan's black ground, so no leaf colour dries them: on the steppe they stood bright green among the straw.
        /// </summary>
        public static string TuftSpecs(string key, string other = "grass_medium_01|grass_medium_02") => PlaceDress.For(key).StrawTufts ? StrawTufts : other;

        /// <summary>A low leaf's colour under the place's weather finish (PlaceWeatherLook.LowLeafGain: 1 as it is, less dried toward straw and dimmed).</summary>
        internal static Color LowLeaf(string key, Color c)
        {
            float low = PlaceLookApplier.WeatherLook(key)?.LowLeafGain ?? 1f;
            if (low >= 1f) return c;
            float g = c.grayscale;
            return Color.Lerp(new Color(g * 1.05f, g, g * 0.8f, c.a), c, low) * Mathf.Lerp(0.7f, 1f, low);
        }

        /// <summary>How much of the sun a blade lets through there: a dried or an autumn one (<see cref="PlaceWeatherLook.LowLeafGain"/> under 1) little, or it glows as a summer meadow's.</summary>
        internal static float LitThrough(string key) => Mathf.Lerp(0.25f, 1f, PlaceLookApplier.WeatherLook(key)?.LowLeafGain ?? 1f);

        internal static void Leafy(Material m, ForestLook look, Color leaf, Color leaf2)
        {
            m.SetColor("_Tint", Over(m, leaf)); m.SetColor("_Tint2", Over(m, leaf2)); m.SetFloat("_Foliage", 0.45f); m.SetFloat("_Cull", 0f);
            m.SetColor("_Translucency", look.GrassThrough); m.SetVector("_Wind", new Vector4(0.03f, 0.012f, 0.6f, 0)); m.SetFloat("_Rough", look.LeafRough);
        }

        // (a blade's colour as the source varies it, 0.82 to 1.18 of the land's, here from one tuft to the next)
        /// <summary>(seen live at Sarhu and Pyongyang) A dry tuft over a mixed set: the most its tint may scale the scan (0: any), the share of the sun it lets through, and the
        /// land's dry colour taken to <see cref="StrawOnPale"/> where it is paler than <see cref="StrawPale"/> (a snow land's).</summary>
        public static float StrawMost = 1.1f, StrawThrough = 0.3f, StrawPale = 0.6f;
        public static Color StrawOnPale = new Color(0.52f, 0.45f, 0.30f, 1f);

        internal static Color Straw(Color dry) => dry.grayscale > StrawPale ? new Color(StrawOnPale.r, StrawOnPale.g, StrawOnPale.b, dry.a) : dry;

        internal static void Blade(Material m, ForestLook look, Color colour, float through = 1f, float most = 0f)
        {
            Color tint = Over(m, colour);
            if (most > 0f && tint.maxColorComponent > most) { float a = tint.a; tint *= most / tint.maxColorComponent; tint.a = a; }
            m.SetColor("_Tint", tint * 0.82f); m.SetColor("_Tint2", tint * 1.18f); m.SetFloat("_Foliage", 0.6f); m.SetFloat("_Cull", 0f);
            m.SetColor("_Translucency", look.GrassThrough * through); m.SetVector("_Wind", new Vector4(look.GrassSway, look.GrassShake, 0.3f, 0)); m.SetFloat("_Rough", look.GrassRough);
        }

        internal static void Stone(Material m, Color rock)
        {
            Color tint = Over(m, rock);
            m.SetColor("_Tint", tint); m.SetColor("_Tint2", tint);
        }

        // the scale that brings the material's colour map to the source's colour (PlaceGround.Tint over the map's measured mean; 1 where it is not known)
        private static Color Over(Material m, Color want)
        {
            var map = m.GetTexture("_BaseMap") as Texture2D;
            // (lane 4: the mean is read back linear and SetColor linearises what it is given: the wanted colour made linear, the linear ratio handed over in
            // gamma so SetColor's conversion gives it back. Divided as sRGB and linearised again, a ratio of 2 drew as 4.6: the grass came out white)
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Vector4 t = map != null ? PlaceGround.Tint(linear ? want.linear : want, PlaceGround.MeanOf("plant:" + map.name, map)) : new Vector4(1f, 1f, 1f, 1f);
            var ratio = new Color(t.x, t.y, t.z, 1f);
            return linear ? ratio.gamma : ratio;
        }

        // the models of the named assets ("id" every mesh of it, "id:letter" one, "id@suffix" its other manifest; '|' between them), their materials made and dressed
        // (ShowcaseForest's manifests: "mat name diff nor arm", "mesh file.bytes materials")
        private Model[] Models(Shader shader, string specs, Action<Material> dress) => ModelsOf(shader, specs, dress, _owned);

        /// <summary>The models of <paramref name="specs"/> (as <see cref="Models"/>), their materials made, dressed and added to <paramref name="owned"/> (the landscape's trees share it: PlaceLandscapeStage).</summary>
        internal static Model[] ModelsOf(Shader shader, string specs, Action<Material> dress, List<UnityEngine.Object> owned)
        {
            var models = new List<Model>();
            foreach (string spec in specs.Split('|'))
            {
                string[] parts = spec.Split(':');
                int oneIn = ShowcaseForest.ThinOf(ref parts[0]);
                string[] named = parts[0].Split('@');
                string id = named[0];
                string root = ShowcaseForest.Root + id + "/";
                if (!(ShowcaseForest.Load(root + id + (named.Length > 1 ? named[1] : "") + ".txt", typeof(TextAsset)) is TextAsset manifest)) continue;
                var materials = new Dictionary<string, Material>();
                foreach (string line in manifest.text.Split('\n'))
                {
                    string[] f = line.Trim().Split(' ');
                    if (f.Length >= 5 && f[0] == "mat")
                    {
                        var m = new Material(shader) { name = f[1], hideFlags = HideFlags.DontSave, enableInstancing = true };
                        m.SetFloat("_NearFade", 1f);
                        owned.Add(m);
                        if (f[2] != "-" && ShowcaseForest.Load(root + f[2], typeof(Texture)) is Texture diff) m.SetTexture("_BaseMap", diff);
                        if (f[3] != "-" && ShowcaseForest.Load(root + f[3], typeof(Texture)) is Texture nor) m.SetTexture("_NormalMap", nor);
                        if (f[4] != "-" && ShowcaseForest.Load(root + f[4], typeof(Texture)) is Texture arm) m.SetTexture("_ArmMap", arm);
                        // (12-21: a leaf card's colour map carries its cut-out in alpha: "cut" in the manifest's sixth field)
                        if (f.Length >= 6 && f[5] == "cut") { m.EnableKeyword("_HACS_CUT"); m.SetFloat("_Cutoff", 0.4f); }
                        dress(m);
                        materials[f[1]] = m;
                    }
                    else if (f.Length >= 3 && f[0] == "mesh")
                    {
                        if (parts.Length > 1 && !f[1].EndsWith("_" + parts[1] + ".bytes", StringComparison.Ordinal)) continue;
                        Mesh mesh = ShowcaseForest.MeshOf(root + f[1], oneIn);
                        if (mesh == null) continue;
                        string[] names = f[2].Split(',');
                        var list = new Material[names.Length];
                        for (int i = 0; i < names.Length; i++) materials.TryGetValue(names[i], out list[i]);
                        Bounds b = mesh.bounds;
                        models.Add(new Model { Mesh = mesh, Materials = list, Height = b.max.y, Radius = Mathf.Max(b.extents.x, b.extents.z) });
                    }
                }
            }
            return models.ToArray();
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _batches.Clear();
            _buffer?.Release(); _buffer = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
            _models.Clear();
        }
    }
}
