using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase
{
    /// <summary>The wood's values (slice F4), each reached by the live loop as <c>forest.Name</c> (see <see cref="ShowcaseTuning"/>).</summary>
    [Serializable]
    public sealed class ForestLook
    {
        public int Seed = 7;
        /// <summary>The place's own trees are stood as real ones out to this far (m) from the floor's middle, their heights times this.</summary>
        public float TreeReach = 85f, TreeScale = 1f;
        /// <summary>Trees nearer the floor's middle than this (m) are stood whole; farther, as their thinned far selves (a sixth of the triangles).</summary>
        public float NearTrees = 30f;
        /// <summary>
        /// Round 13 (the PC's triangle budget, 5M in the Tracking shot): how far from a camera's place (m) a plant stands whole, then as its far self, then thinned
        /// (<see cref="ShowcaseForest.ThinParts"/>), then thinned harder. The wood sets its own thinning by kind; a stood place's trees (PlacePlants) take one needle card in
        /// <see cref="ThinOne"/> past <see cref="ThinFrom"/>, one in <see cref="ThinOneFar"/> past <see cref="ThinFar"/>. The wood's 89M triangles were its whole trees, the
        /// understorey's saplings and the grass, each drawn again in the depth pass and the shadows' cascades.
        /// </summary>
        public float FullTrees = 14f, ThinFrom = 18f, ThinFar = 36f, ThinOne = 8f, ThinOneFar = 24f;
        /// <summary>
        /// Round 14 (the PC): past this far from a camera's place (m) a tree, a young one or a small fir stands as its impostor (<see cref="ShowcaseForest"/>'s crossed
        /// cards, baked from the whole model at load); nearer, the whole model within <see cref="FullTrees"/> and the asset's own far self beyond, all their needles kept.
        /// The phone keeps round 13's thinned selves.
        /// </summary>
        public float ImpostorFrom = 18f;
        /// <summary>The phone's <see cref="FullTrees"/> (round 13's).</summary>
        public float FullTreesPhone = 8f;
        /// <summary>
        /// Round 13: the share of the look's tufts the PC sows in each ring (near, mid, far, farthest: <see cref="GrassNear"/> and on), each kept tuft widened by its share
        /// to the power of minus <see cref="GrassFuller"/>: the near ground keeps most, where the cameras look down on it.
        /// </summary>
        public Vector4 GrassKeep = new Vector4(0.6f, 0.22f, 0.06f, 0.06f);
        /// <summary>The phone's shares (round 13's, which the PC had then).</summary>
        public Vector4 GrassKeepPhone = new Vector4(0.35f, 0.12f, 0.045f, 0.045f);
        public float GrassFuller = 0.3f;
        /// <summary>F5: trees farther from the floor's middle than this (m) cast no shadow (theirs falls short of anything a camera sees), nor do young ones past the second.</summary>
        public float ShadowTrees = 58f, ShadowYoung = 30f;
        /// <summary>More tall trees sown among the place's own (Sekigahara's cedars stand close: straight dark trunks in receding layers), no nearer the floor than the margin (m), their height times from..to, and every tall trunk's girth times this.</summary>
        public float MoreTall = 260f, TallMargin = 4f, TallFrom2 = 1.15f, TallTo2 = 1.8f, Girth = 1.35f;
        /// <summary>Toward the sun the wood is thinned, so its light reaches the floor in shafts between the trunks: within this angle of the sun's bearing (its cosine) only this share of the tall trees stands.</summary>
        public float SunLane = 0.8f, SunKeep = 0.3f;
        /// <summary>Trees of the place lower than this (m) are stood as young ones.</summary>
        public float TallFrom = 11f;
        /// <summary>The understorey, counted over the ring out to <see cref="UnderReach"/> m: young firs and pines, small firs, ferns, shrubs, stumps and roots, rocks.</summary>
        public float Young = 150f, Small = 320f, Ferns = 1800f, Shrubs = 420f, Stumps = 14f, Rocks = 22f, UnderReach = 60f;
        /// <summary>Grass: tufts out to its reach (m), their height and width times these, and the share of ground with none (clearings in it).</summary>
        public float Grass = 120000f, GrassReach = 44f, GrassTall = 3.4f, GrassWide = 2.2f, GrassBare = 0.3f;
        /// <summary>The floor's own short grass gives way to the wood's tall grass over this far (m) past the floor's edge.</summary>
        public float MudMargin = 2.5f;
        /// <summary>F6: the floor is grass all through, shorter than the wood's (its height's share of it), worn by use (see <see cref="ShowcaseForest.Wear"/>): the trodden
        /// share of the tufts gone and what stands laid lower; how fast the men's passing treads it (a second of standing) and their feet scuff it bare; the path across it;
        /// the share of small bare spots of its own; how far the wear spreads round a man (m) and round a foot.</summary>
        public float FloorTall = 0.4f, FloorWide = 0.7f, FloorDetail = 0.6f, FloorShare = 1f, TreadThin = 0.6f, TreadFlat = 0.55f, Tread = 0.35f, Scuff = 2.2f, Path = 0.45f, BareSpots = 0.5f, TreadWide = 1.5f, ScuffWide = 0.42f, PathAside = 0.3f, Patches = 0.9f;
        /// <summary>The ground seen between the floor's blades takes the grass's own colour (rgb) by this share (a): thatch and moss, not litter; and trodden ground goes toward dry earth by its share.</summary>
        public Color Sward = new Color(0.34f, 0.42f, 0.16f, 0.75f);
        public float TreadEarth = 0.55f;
        /// <summary>F5: the grass's levels of detail, by how far a tuft stands from the nearest camera of the cut (m): whole nearer than the first, then a half, a quarter and a
        /// sixth of its blades (the kept ones widened to hold the tuft's mass); past the last only <see cref="GrassFarShare"/> of the tufts stand, each wider.</summary>
        public float GrassNear = 7f, GrassMid = 16f, GrassFar = 28f, GrassFarShare = 0.5f;
        public Color BarkTint = new Color(0.62f, 0.58f, 0.54f), NeedleTint = new Color(0.75f, 0.9f, 0.6f), NeedleTint2 = new Color(0.6f, 0.8f, 0.5f);
        public Color GrassTint = new Color(0.8f, 1f, 0.55f), GrassTint2 = new Color(1f, 1f, 0.6f), FernTint = new Color(0.8f, 1f, 0.6f);
        public Color GroundTint = new Color(0.8f, 0.8f, 0.75f), MudTint = new Color(0.75f, 0.7f, 0.65f);
        /// <summary>The sun let through needles and blades (rgb), and how tightly toward the sun (a).</summary>
        public Color NeedleThrough = new Color(0.5f, 0.6f, 0.2f, 4f), GrassThrough = new Color(0.9f, 1f, 0.35f, 3f);
        /// <summary>The wind's strength, and what it moves: a crown's sway and shake (m), the grass's.</summary>
        public float Wind = 1f, CrownSway = 0.12f, CrownShake = 0.012f, GrassSway = 0.16f, GrassShake = 0.02f;
        /// <summary>The floor: tiles a metre (litter, mud), normal strength, how much water darkens the mud; the mud's roughness share and where water stands (noise from, to; its scale).</summary>
        public Vector4 FloorTiling = new Vector4(0.33f, 0.27f, 1.2f, 0.55f), FloorWet = new Vector4(0.45f, 0.5f, 0.66f, 0.33f);
        /// <summary>The sky is the scanned one (Poly Haven's misty pines), turned (degrees) so its light is the sun's side, at this exposure and tint.</summary>
        /// <summary>Leaves on the mud (noise from, to) and how much the floor's light varies in slow patches.</summary>
        public Vector4 FloorVary = new Vector4(0.5f, 0.75f, 0.35f, 0f);
        public bool HdriSky = true;
        public float SkyTurn = 0f, SkyExposure = 1f;
        public Color SkyTint = new Color(0.5f, 0.5f, 0.5f);
        /// <summary>Roughness scales of the bark and the plants.</summary>
        public float BarkRough = 1f, LeafRough = 0.8f, GrassRough = 0.8f;
    }

    /// <summary>
    /// The flagship's wood (slice F4): where Sekigahara's place stands its stylised crowns, tubes and blades, the showcase stands real trees (Poly Haven's scans, thinned
    /// by Tools~/polyhaven-prep.mjs) where the place planted its own, an understorey of young trees, ferns, shrubs, stumps and rocks sown round the floor, tall grass
    /// drawn instanced, and a floor of forest litter with wet trodden mud where the men fight. The men, their kit and the camps are untouched. The place's own
    /// plants and land are hidden while it stands.
    /// </summary>
    public sealed class ShowcaseForest
    {
        public const string Root = "Assets/ThirdParty/PolyHaven/";
        /// <summary>The wood's sky: a Poly Haven HDRI's id (the Mist family's, L0's PlaceFamily.SkyOf).</summary>
        public const string SkyMap = "misty_pines";
        /// <summary>Loads an asset by its project path (the editor's AssetDatabase; a player build has no wood yet).</summary>
        public static Func<string, Type, UnityEngine.Object> Load;

        private readonly GameObject _root;
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly List<Batch> _grass = new List<Batch>();
        private Material _sky;
        private Renderer _landHidden;
        public int Trees { get; private set; }
        /// <summary>
        /// Every tree stood, as the page's occluders.js posts (slice LS3), in the JS's axes: x, z (Unity's negated), the radius (0.3 of the crown's mean width, at most 1.6 m: OCCLUDERS.postShare, postMax), the foot and the top (m).
        /// The camera's arm keeps off them (cameraarm.js through occluders.js).
        /// </summary>
        public readonly System.Collections.Generic.List<double[]> Posts = new System.Collections.Generic.List<double[]>();
        /// <summary>
        /// Every tree, sapling and bush stood taller than a man's chest, as the lens must keep out of it: its foot (Unity's axes), its height and how wide it is at each
        /// of <see cref="CrownBands"/> bands of its height (m, about its foot, from the mesh's own vertices). The posts are the arm's keep-out about the trunks only;
        /// a battle's lens, set among the armies on the wood's edges, stood inside a young pine's crown (sekigahara: a blob of needles over half the frame).
        /// </summary>
        public readonly List<Crown> Crowns = new List<Crown>();
        public const int CrownBands = 8;
        public struct Crown { public Vector3 Foot; public float Height; public float[] Wide; }
        /// <summary>The least height (m) of a plant the lens keeps out of.</summary>
        public const float CrownFrom = 1.2f;
        private static readonly Dictionary<Mesh, float[]> Profiles = new Dictionary<Mesh, float[]>();

        /// <summary>The widest a mesh stands from its foot's vertical in each band of its height (m, unscaled).</summary>
        private static float[] ProfileOf(Mesh mesh, float height)
        {
            if (Profiles.TryGetValue(mesh, out float[] had)) return had;
            var wide = new float[CrownBands];
            if (mesh.isReadable && height > 1e-3f)
            {
                Vector3[] v = mesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    int band = Mathf.Clamp((int)(v[i].y / height * CrownBands), 0, CrownBands - 1);
                    float r = Mathf.Sqrt(v[i].x * v[i].x + v[i].z * v[i].z);
                    if (r > wide[band]) wide[band] = r;
                }
            }
            else for (int k = 0; k < CrownBands; k++) wide[k] = k < CrownBands / 3 ? 0.4f : Mathf.Max(0.3f, Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z));   // (no CPU copy, the phone: a trunk under a crown as wide as the bounds)
            Profiles[mesh] = wide;
            return wide;
        }

        public int Plants { get; private set; }
        public int Tufts { get; private set; }
        public long Triangles { get; private set; }
        /// <summary>Round 13: the triangles stood by kind (tall trees, young, small, ferns, shrubs, stumps, rocks, roots, grass), for the budget's log.</summary>
        public readonly SortedDictionary<string, long> Cost = new SortedDictionary<string, long>();
        public string CostLine { get { var b = new System.Text.StringBuilder(); foreach (var kv in Cost) b.Append(kv.Key).Append(' ').Append((kv.Value / 1e6).ToString("0.00")).Append("M, "); return b.ToString(); } }
        public Material Sky => _sky;

        private sealed class Batch { public Mesh Mesh; public Material Material; public int Count; public Bounds Bounds; public MaterialPropertyBlock Block; }
        private GraphicsBuffer _tufts;
        private sealed class Model { public Mesh Mesh; public Material[] Materials; public float Height; public float Radius; }
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static bool Available => Load != null && Load(Root + "pine_tree_01/pine_tree_01.txt", typeof(TextAsset)) != null;

        public ShowcaseForest(Transform parent, BattleViewer viewer, ForestLook look, Func<Vector3, float> ground, List<Vector3> cameras = null, Vector3 toSun = default)
        {
            using IDisposable held = HoldModelBytes();
            _root = new GameObject("Showcase forest") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            var arena = viewer.Source.Arena;
            float halfX = (float)arena.HalfX, halfZ = (float)arena.HalfZ;
            var random = new System.Random(look.Seed);
            float Next() => (float)random.NextDouble();

            // how far a point is from the cameras' places and from their lines of sight to the floor's middle (m, on the ground)
            float Sight(Vector3 p)
            {
                float least = float.MaxValue;
                if (cameras == null) return least;
                foreach (Vector3 eye in cameras)
                {
                    var a = new Vector2(eye.x, eye.z); var q = new Vector2(p.x, p.z);
                    float along = Mathf.Clamp01(Vector2.Dot(q, a) / Mathf.Max(1e-3f, a.sqrMagnitude));
                    least = Mathf.Min(least, (q - a * along).magnitude);
                }
                return least;
            }
            var sunward = new Vector2(toSun.x, toSun.z).normalized;
            bool Lane(Vector3 p) => sunward.sqrMagnitude > 0.5f && Vector2.Dot(new Vector2(p.x, p.z).normalized, sunward) > look.SunLane && Next() > look.SunKeep;
            // a crown would stand in a camera that is up off the ground (the crane's): the trunk too near it
            bool Crowned(Vector3 p, float radius)
            {
                if (cameras == null) return false;
                foreach (Vector3 eye in cameras) if (eye.y > 2.5f && (eye.x - p.x) * (eye.x - p.x) + (eye.z - p.z) * (eye.z - p.z) < radius * radius) return true;
                return false;
            }
            // how far a point is from the nearest camera's place (m, on the ground); from the floor's middle when there are none
            float Near(Vector3 p)
            {
                if (cameras == null || cameras.Count == 0) return new Vector2(p.x, p.z).magnitude;
                float least = float.MaxValue;
                foreach (Vector3 eye in cameras) least = Mathf.Min(least, (eye.x - p.x) * (eye.x - p.x) + (eye.z - p.z) * (eye.z - p.z));
                return Mathf.Sqrt(least);
            }
            // (round 13: a plant's self by its distance from the cameras: whole, its far self, thinned, thinned harder; a level the asset lacks falls back to the one before.
            // Round 14: on the PC, past ImpostorFrom, its impostor)
            bool pc = Places.PlaceLookApplier.Tier != Places.PlaceTier.Phone;
            // (a set's lighter selves can come up short of its whole one (a model file a player could not read again: 12-20, the Phone tier's thinned saplings in
            // the Windows player threw out of range and the wood stood no forest, its fight no sparks or trails): a pick past the lightest set's end takes the
            // one at its place modulo the set, none when the set is empty; the shortfall is said once in the log)
            bool warned = false;
            int Fit(Model[][] levels, int pick)
            {
                if (pick < levels[0].Length) return pick;
                if (!warned) { warned = true; Debug.LogWarning("[forest] a plant's level sets are short: pick " + pick + " of " + levels[0].Length + " (" + string.Join(", ", System.Array.ConvertAll(levels, l => l.Length.ToString())) + ")"); }
                return levels[0].Length == 0 ? -1 : pick % levels[0].Length;
            }
            Model Level(Model[][] levels, int pick, Vector3 at)
            {
                pick = Fit(levels, pick);
                if (pick < 0) return null;
                float d = Near(at);
                if (levels.Length > 5 && levels[5].Length == levels[0].Length && d >= look.ImpostorFrom) return levels[5][pick];
                int lv = d < (pc ? look.FullTrees : look.FullTreesPhone) ? 0 : d < look.ThinFrom ? 1 : d < look.ThinFar ? 2 : 3;
                while (lv > 0 && levels[lv].Length != levels[0].Length) lv--;
                return levels[lv][pick];
            }
            Model Caster(Model[][] levels, int pick) => (pick = Fit(levels, pick)) >= 0 && levels.Length > 4 && levels[4].Length == levels[0].Length ? levels[4][pick] : null;
            // (an impostor casts its own cut shadow: no lighter self in its place)
            Model CasterOf(Model[][] levels, int pick, Model stood) => (pick = Fit(levels, pick)) >= 0 && levels.Length > 5 && levels[5].Length == levels[0].Length && levels[5][pick] == stood ? null : Caster(levels, pick);
            Shader plant = Shader.Find("Hacs/Showcase/Forest");
            var needles = new Action<Material>(m =>
            {
                m.SetColor("_Tint", look.NeedleTint); m.SetColor("_Tint2", look.NeedleTint2); m.SetFloat("_Foliage", 0.35f); m.SetFloat("_Cull", 0f);
                m.SetColor("_Translucency", look.NeedleThrough); m.SetVector("_Wind", new Vector4(look.CrownSway, look.CrownShake, 14f, 0)); m.SetFloat("_Rough", look.LeafRough); m.SetFloat("_NormalScale", 0.5f);
            });
            var bark = new Action<Material>(m =>
            {
                m.SetColor("_Tint", look.BarkTint); m.SetColor("_Tint2", look.BarkTint); m.SetFloat("_Rough", look.BarkRough);
                m.SetVector("_Wind", new Vector4(look.CrownSway, 0, 14f, 0));
            });
            Action<Material> Dress(string material) => material.Contains("twig") ? needles : bark;

            // ---- the trees, where the place planted its own
            Model[] tall = Models(plant, Dress, "pine_tree_01", "fir_tree_01");
            Model[] young = Models(plant, Dress, "pine_sapling_medium", "fir_sapling_medium");
            Model[] small = Models(plant, Dress, "fir_sapling");
            // (round 13: each kind's selves by distance from the cameras (whole, then lighter: ShowcaseForest.ThinParts), and a fifth, lighter still, that casts its
            // shadow in its place: the cascades draw every caster again, so the crowns' shadows come from a self of one needle card in 32, each grown to keep the shade)
            Model[] Set(string ids) => Models(plant, Dress, ids.Split('|'));
            Shader impostor = pc ? Shader.Find("Hacs/Showcase/ForestImpostor") : null;
            Model[] Impostors(Model[] set)
            {
                if (impostor == null) return new Model[0];
                var made = new Model[set.Length];
                for (int k = 0; k < set.Length; k++) made[k] = Impostor(set[k], impostor, look);
                return made;
            }
            Model[][] tallLevels = { tall, Set("pine_tree_01@_far~3|fir_tree_01@_far~3"), Set("pine_tree_01@_far~6|fir_tree_01@_far~6"), Set("pine_tree_01@_far~24|fir_tree_01@_far~24"), Set("pine_tree_01@_far~32|fir_tree_01@_far~32") };
            // (the young pines and firs are 130 thousand triangles whole: their far selves stand even near, half their needles)
            Model[][] youngLevels = { Set("pine_sapling_medium@_far~2|fir_sapling_medium@_far~2"), Set("pine_sapling_medium@_far~4|fir_sapling_medium@_far~4"), Set("pine_sapling_medium@_far~12|fir_sapling_medium@_far~12"), Set("pine_sapling_medium@_far~32|fir_sapling_medium@_far~32"), Set("pine_sapling_medium@_far~32|fir_sapling_medium@_far~32") };
            // (the small firs have no far self: their needles one in six near, to one in 48 far)
            Model[][] smallLevels = { Set("fir_sapling~6"), Set("fir_sapling~12"), Set("fir_sapling~24"), Set("fir_sapling~48"), Set("fir_sapling~48") };
            if (pc)
            {
                // (round 14, the PC: every needle kept to the impostors' reach, the whole model near and the asset's far self past FullTrees; the far self casts the
                // whole one's shadow; past ImpostorFrom the crossed cards, baked from the whole model)
                Model[] tallFar = Set("pine_tree_01@_far|fir_tree_01@_far"), youngFar = Set("pine_sapling_medium@_far|fir_sapling_medium@_far"), smallHalf = Set("fir_sapling~2");
                tallLevels = new[] { tall, tallFar, tallFar, tallFar, tallFar, Impostors(tall) };
                youngLevels = new[] { young, youngFar, youngFar, youngFar, youngFar, Impostors(young) };
                smallLevels = new[] { small, smallHalf, smallHalf, smallHalf, smallHalf, Impostors(small) };
            }
            var trunks = new List<Vector3>();
            var planted = viewer.Plants?.Trees;
            if (planted != null && tall.Length > 0)
                foreach (var tree in planted)
                {
                    var at = new Vector3((float)tree.X, 0, -(float)tree.Z);
                    if (at.magnitude > look.TreeReach) continue;
                    at.y = ground(at);
                    float height = (float)tree.Height * look.TreeScale;
                    bool high = height >= look.TallFrom || young.Length == 0;
                    Model[] set = high ? tall : young;
                    int pick = random.Next(set.Length);
                    Model model = Level(high ? tallLevels : youngLevels, pick, at);
                    if (model == null) continue;
                    Model caster = CasterOf(high ? tallLevels : youngLevels, pick, model);
                    float scale = Mathf.Clamp(height / model.Height, 0.7f, 1.7f);
                    if (Sight(at) < (high ? 1.5f : model.Radius * scale + 1f) || Lane(at) || Crowned(at, model.Radius * scale + 1.5f)) continue;
                    Stand(model, at, Next() * 360f, scale, 0.04f, at.magnitude < look.ShadowTrees, high ? look.Girth : 1f, caster);
                    trunks.Add(new Vector3(at.x, scale, at.z));
                    Posts.Add(new double[] { at.x, -at.z, System.Math.Min(1.6, 0.6 * model.Radius * scale), at.y, at.y + model.Height * scale });
                    Trees++;
                }
            for (int i = 0; i < (int)look.MoreTall && tall.Length > 0; i++)
            {
                float r = Mathf.Sqrt(Next()) * look.TreeReach, a = Next() * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                int pick = random.Next(tall.Length);
                float scale = Mathf.Lerp(look.TallFrom2, look.TallTo2, Next()), turn = Next() * 360f;
                if (Mathf.Abs(at.x) < halfX + look.TallMargin && Mathf.Abs(at.z) < halfZ + look.TallMargin) continue;
                if (Sight(at) < 1.6f || Lane(at) || Crowned(at, tall[pick].Radius * scale + 1.5f)) continue;
                bool close = false;
                foreach (Vector3 t in trunks) if ((t.x - at.x) * (t.x - at.x) + (t.z - at.z) * (t.z - at.z) < 5f) { close = true; break; }
                if (close) continue;
                at.y = ground(at);
                Model stood = Level(tallLevels, pick, at);
                if (stood == null) continue;
                Stand(stood, at, turn, scale, 0.04f, at.magnitude < look.ShadowTrees, look.Girth, CasterOf(tallLevels, pick, stood));
                trunks.Add(new Vector3(at.x, scale, at.z));
                Posts.Add(new double[] { at.x, -at.z, System.Math.Min(1.6, 0.6 * tall[pick].Radius * scale), at.y, at.y + tall[pick].Height * scale });
                Trees++;
            }

            // ---- the understorey, sown round the floor (never on it), thicker away from the trodden ground
            bool Clear(Vector3 p, float margin) => Mathf.Abs(p.x) > halfX + margin || Mathf.Abs(p.z) > halfZ + margin;
            Vector3 Spot(float reach, float margin, float clump)
            {
                for (int tries = 0; tries < 40; tries++)
                {
                    float r = Mathf.Sqrt(Next()) * reach, a = Next() * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    if (!Clear(p, margin)) continue;
                    if (clump > 0 && Mathf.PerlinNoise(p.x * 0.07f + 31.7f, p.z * 0.07f + 11.3f) < clump * (0.4f + 0.6f * Next())) continue;
                    p.y = ground(p);
                    return p;
                }
                return new Vector3(reach * 2f, 0, 0);
            }
            void Sow(Model[] set, float count, float margin, float clump, float scaleFrom, float scaleTo, bool cast, Model[][] levels = null)
            {
                if (set.Length == 0) return;
                for (int i = 0; i < (int)count; i++)
                {
                    Vector3 p = Spot(look.UnderReach, margin, clump);
                    if (p.x > look.UnderReach * 1.5f) continue;
                    int pick = random.Next(set.Length);
                    Model model = levels != null ? Level(levels, pick, p) : set[pick];
                    if (model == null) continue;
                    float scale = Mathf.Lerp(scaleFrom, scaleTo, Next());
                    if (model.Height * scale > 0.7f && Sight(p) < model.Radius * scale + 1.2f) continue;
                    Stand(model, p, Next() * 360f, scale, 0.02f, cast && p.magnitude < look.ShadowYoung, 1f, levels != null ? CasterOf(levels, pick, model) : null);
                    Plants++;
                }
            }
            var leafy = new Action<Material>(m =>
            {
                m.SetColor("_Tint", look.FernTint); m.SetColor("_Tint2", look.FernTint * 0.85f); m.SetFloat("_Foliage", 0.45f); m.SetFloat("_Cull", 0f);
                m.SetColor("_Translucency", look.GrassThrough); m.SetVector("_Wind", new Vector4(0.03f, 0.012f, 0.6f, 0)); m.SetFloat("_Rough", look.LeafRough);
            });
            var stone = new Action<Material>(m => { m.SetColor("_Tint", new Color(0.8f, 0.8f, 0.8f)); m.SetColor("_Tint2", new Color(0.7f, 0.7f, 0.7f)); });
            Sow(young, look.Young, 6f, 0.3f, 0.6f, 1.15f, true, youngLevels);
            Sow(small, look.Small, 3f, 0.45f, 0.8f, 2.2f, true, smallLevels);
            // (round 13: the ferns and shrubs thinned by distance as the trees are, their fronds and twigs: the PC's whole to 18 m, then one in two and four;
            // the phone's one in three near, then six, twelve and 24)
            Model[][] Leafy(string id) => pc
                ? new[] { Models(plant, _ => leafy, id), Models(plant, _ => leafy, id + "~2"), Models(plant, _ => leafy, id + "~3"), Models(plant, _ => leafy, id + "~6"), Models(plant, _ => leafy, id + "~6") }
                : new[] { Models(plant, _ => leafy, id + "~3"), Models(plant, _ => leafy, id + "~6"), Models(plant, _ => leafy, id + "~12"), Models(plant, _ => leafy, id + "~24"), Models(plant, _ => leafy, id + "~24") };
            Model[][] ferns = Leafy("fern_02"), shrubs = Leafy("shrub_02");
            Sow(ferns[0], look.Ferns, 1.5f, 0.5f, 0.8f, 1.9f, true, ferns);
            Sow(shrubs[0], look.Shrubs, 2.5f, 0.5f, 0.7f, 1.5f, true, shrubs);
            Sow(Models(plant, _ => bark, "tree_stump_01", "root_cluster_01", "dead_tree_trunk"), look.Stumps, 3f, 0f, 0.8f, 1.3f, true);
            Sow(Models(plant, _ => stone, "rock_moss_set_01"), look.Rocks, 2.5f, 0f, 0.35f, 1.1f, true);
            // (roots at the feet of the nearer trees)
            Model[] roots = Models(plant, _ => bark, "pine_roots");
            if (roots.Length > 0)
                foreach (Vector3 t in trunks)
                {
                    if (Near(new Vector3(t.x, 0, t.z)) > look.FullTrees * 1.5f) continue;   // (round 13: roots only where a camera is near enough to see them: 45 m from the middle was 1.4M triangles)
                    var p = new Vector3(t.x, 0, t.z); p.y = ground(p) - 0.02f;
                    Stand(roots[random.Next(roots.Length)], p, Next() * 360f, 1.1f * t.y, 0f, false);
                }

            // ---- the grass: tufts by cell, drawn instanced
            Model[] tufts = Models(plant, _ => (Action<Material>)(m =>
            {
                m.SetColor("_Tint", look.GrassTint); m.SetColor("_Tint2", look.GrassTint2); m.SetFloat("_Foliage", 0.6f); m.SetFloat("_Cull", 0f);
                m.SetColor("_Translucency", look.GrassThrough); m.SetVector("_Wind", new Vector4(look.GrassSway, look.GrassShake, 0.3f, 0)); m.SetFloat("_Rough", look.GrassRough);
                m.enableInstancing = true;
            }), "grass_medium_02:a", "grass_medium_01:d", "grass_medium_02:a", "grass_medium_01:e", "grass_medium_02:b");
            var wear = new Wear(viewer.Source, look, ground, halfX, halfZ);
            _owned.Add(wear.Map);
            if (tufts.Length > 0 && look.Grass > 0)
            {
                const float cell = 12f;
                const int rings = 4;
                var cells = new Dictionary<long, List<Matrix4x4>[]>();
                // (a tuft's lighter selves: a share of its blades kept, each widened)
                var levels = new Mesh[tufts.Length, rings];
                for (int k = 0; k < tufts.Length; k++)
                {
                    levels[k, 0] = tufts[k].Mesh;
                    levels[k, 1] = Thin(tufts[k].Mesh, 2, 1.4f); levels[k, 2] = Thin(tufts[k].Mesh, 4, 1.9f); levels[k, 3] = Thin(tufts[k].Mesh, 6, 2.3f);
                }
                // (round 13: the PC sows a share of the look's tufts by ring, each the fuller for it)
                for (int i = 0; i < (int)look.Grass; i++)
                {
                    // (denser near the floor, where the cameras are)
                    float r = Mathf.Pow(Next(), 0.75f) * look.GrassReach, a = Next() * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    // (the floor is grass too: shorter, and where it is worn thinner and laid flat; none where the earth is scuffed bare)
                    float mud = MudAt(p, halfX, halfZ, look.MudMargin);
                    wear.At(p, out float bare, out float tread);
                    if (bare > 0.3f + 0.35f * Next() || Next() < tread * look.TreadThin || Next() > Mathf.Lerp(1f, look.FloorShare, mud)) continue;
                    float patch = Mathf.PerlinNoise(p.x * 0.11f + 5.1f, p.z * 0.11f + 9.7f);
                    if (patch < look.GrassBare * Next() * 1.4f) continue;
                    foreach (Vector3 t in trunks) if ((t.x - p.x) * (t.x - p.x) + (t.z - p.z) * (t.z - p.z) < 0.16f * t.y * t.y) { patch = -1; break; }
                    if (patch < 0) continue;
                    p.y = ground(p) - 0.02f;
                    int kind = random.Next(tufts.Length);
                    float tallness = look.GrassTall * (0.55f + 0.9f * patch) * (0.8f + 0.4f * Next()) * Mathf.Lerp(1f, look.FloorTall, mud) * (1f - look.TreadFlat * tread), wide = look.GrassWide * (0.8f + 0.5f * Next()) * (1f + 0.25f * tread) * Mathf.Lerp(1f, look.FloorWide, mud);
                    float lean = 14f + 60f * tread;
                    // (the floor's short tufts are smaller in the picture: their levels of detail come nearer by as much)
                    float near = Near(p) / Mathf.Lerp(1f, look.FloorDetail, mud);
                    int ring = near < look.GrassNear ? 0 : near < look.GrassMid ? 1 : near < look.GrassFar ? 2 : 3;
                    if (ring == 3) { if (Next() > look.GrassFarShare) continue; wide *= 1.35f; }
                    float keep = Mathf.Clamp((pc ? look.GrassKeep : look.GrassKeepPhone)[ring], 0.01f, 1f);
                    if (Next() > keep) continue;
                    wide *= Mathf.Pow(keep, -look.GrassFuller);
                    kind = kind * rings + ring;
                    long key = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!cells.TryGetValue(key, out var lists)) { lists = new List<Matrix4x4>[tufts.Length * rings]; cells[key] = lists; }
                    (lists[kind] ??= new List<Matrix4x4>()).Add(Matrix4x4.TRS(p, Quaternion.Euler((Next() - 0.5f) * lean, Next() * 360f, (Next() - 0.5f) * lean), new Vector3(wide, tallness, wide)));
                    Tufts++;
                }
                // (every tuft's place in one buffer on the graphics card; a batch is a run of it: a cell's tufts of one kind at one level)
                var all = new List<Matrix4x4>();
                foreach (var pair in cells)
                    for (int j = 0; j < tufts.Length * rings; j++)
                    {
                        List<Matrix4x4> list = pair.Value[j];
                        if (list == null) continue;
                        int k = j / rings;
                        Mesh level = levels[k, j % rings];
                        var bounds = new Bounds(list[0].GetColumn(3), Vector3.zero);
                        foreach (Matrix4x4 m in list) bounds.Encapsulate(m.GetColumn(3));
                        bounds.Expand(new Vector3(2f, 4f, 2f));
                        var block = new MaterialPropertyBlock();
                        block.SetInt("_HacsTuftBase", all.Count);
                        _grass.Add(new Batch { Mesh = level, Material = tufts[k].Materials[0], Count = list.Count, Bounds = bounds, Block = block });
                        all.AddRange(list);
                        Triangles += level.GetIndexCount(0) / 3 * list.Count;
                        Cost.TryGetValue("grass" + j % rings, out long had); Cost["grass" + j % rings] = had + level.GetIndexCount(0) / 3 * list.Count;
                    }
                if (all.Count > 0)
                {
                    _tufts = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
                    _tufts.SetData(all);
                    foreach (Batch b in _grass) b.Block.SetBuffer("_HacsTufts", _tufts);
                }
            }

            Floor(look, ground, halfX, halfZ, wear);
            Hide(true);
            if (look.HdriSky && Load != null && Load(Root + SkyMap + "/" + SkyMap + "_4k.hdr", typeof(Texture)) is Texture hdri)
            {
                _sky = new Material(SkyShader()) { hideFlags = HideFlags.DontSave };
                _owned.Add(_sky);
                _sky.SetTexture("_MainTex", hdri);
                Retune(look);
            }
        }

        /// <summary>The values that need no building again: the sky's.</summary>
        public void Retune(ForestLook look)
        {
            if (_sky == null) return;
            _sky.SetFloat("_Rotation", Mathf.Repeat(look.SkyTurn, 360f));
            _sky.SetFloat("_Exposure", look.SkyExposure);
            _sky.SetColor("_Tint", look.SkyTint);
        }

        /// <summary>How trodden the ground is at a point: 1 on the floor, falling to 0 over the margin past its edge.</summary>
        public static float MudAt(Vector3 p, float halfX, float halfZ, float margin)
        {
            float dx = Mathf.Max(0, Mathf.Abs(p.x) - halfX), dz = Mathf.Max(0, Mathf.Abs(p.z) - halfZ);
            float outside = Mathf.Sqrt(dx * dx + dz * dz);
            float ragged = (Mathf.PerlinNoise(p.x * 0.23f + 3.3f, p.z * 0.23f + 8.1f) - 0.5f) * margin * 1.2f;
            return Mathf.Clamp01(1f - (outside + ragged) / Mathf.Max(0.1f, margin));
        }

        /// <summary>
        /// F6: how the floor is worn, on a grid over it (the user: grass all through, as the web's Sekigahara and the reference, not a mud arena). Trodden (0..1): where
        /// the men of the record stand and move (their hips' track, the longer the more), along the path across the floor, and in slow patches of its own; there the
        /// grass is thinner and lies flat. Bare (0..1): earth scuffed open, only where the record's feet are planted again and again, in the path's most used runs and
        /// in a few small spots. The floor's shader reads the same picture (r bare, g trodden, b the floor's short grass), so the blades and the ground agree.
        /// </summary>
        public sealed class Wear
        {
            public const int N = 256;
            public readonly float Half;
            public readonly Texture2D Map;
            private readonly float[] _bare = new float[N * N], _tread = new float[N * N];

            public Wear(Hacs.Viewer.IFrameSource source, ForestLook look, Func<Vector3, float> ground, float halfX, float halfZ)
            {
                Half = Mathf.Max(halfX, halfZ) + look.MudMargin * 1.6f + 1f;
                var scuff = new float[N * N]; var passed = new float[N * N];
                // the record's men: every one's hips and planted feet, frame by frame (their first places count as a wait there)
                if (source != null && source.FrameCount > 0)
                {
                    var buffer = source.CreateBuffer();
                    int step = Mathf.Max(1, source.FrameCount / 1500);
                    for (int f = 0; f < source.FrameCount; f += step)
                    {
                        source.ReadFrame(f, buffer);
                        float seconds = source.FrameSeconds * step + (f == 0 ? 4f : 0f);
                        for (int i = 0; i < source.FighterCount; i++)
                        {
                            Vector3 hips = buffer.Particle(i, Hacs.Sim.P.Pelvis);
                            Stamp(passed, hips.x, hips.z, look.TreadWide, seconds * look.Tread);
                            for (int foot = Hacs.Sim.P.LFoot; foot <= Hacs.Sim.P.RFoot; foot++)
                            {
                                Vector3 at = buffer.Particle(i, foot);
                                if (at.y - ground(at) < 0.14f) Stamp(scuff, at.x, at.z, look.ScuffWide, seconds * look.Scuff);
                            }
                        }
                    }
                }
                var pixels = new Color32[N * N];
                for (int z = 0; z < N; z++)
                    for (int x = 0; x < N; x++)
                    {
                        int k = z * N + x;
                        var p = new Vector3((x + 0.5f) / N * 2f * Half - Half, 0, (z + 0.5f) / N * 2f * Half - Half);
                        float floor = MudAt(p, halfX, halfZ, look.MudMargin);
                        // the path: across the floor the long way, wandering, used unevenly along its length
                        float along = halfX >= halfZ ? p.x : p.z, across = halfX >= halfZ ? p.z : p.x;
                        float off = across - (Mathf.PerlinNoise(along * 0.09f + 2.7f, 6.4f) - 0.5f) * Mathf.Min(halfX, halfZ) * 1.8f - Mathf.Min(halfX, halfZ) * look.PathAside;
                        float used = Mathf.PerlinNoise(along * 0.19f + 31f, 1.3f);
                        float path = Mathf.Exp(-off * off / (0.5f + 0.5f * used)) * look.Path * (0.55f + 0.9f * used);
                        // its own slow patches (the sward is never even), and a few small spots where nothing grows
                        float patches = Mathf.Max(0f, Mathf.PerlinNoise(p.x * 0.16f + 13.1f, p.z * 0.16f + 4.2f) - 0.45f) * look.Patches;
                        float spot = Mathf.PerlinNoise(p.x * 0.42f + 71.3f, p.z * 0.42f + 17.9f) * 0.7f + Mathf.PerlinNoise(p.x * 1.3f + 3.1f, p.z * 1.3f + 44f) * 0.3f;
                        float spots = Mathf.SmoothStep(0f, 1f, (spot - (0.78f - 0.16f * look.BareSpots)) / 0.08f) * Mathf.Clamp01(look.BareSpots * 4f);
                        float men = 1f - Mathf.Exp(-passed[k]), feet = 1f - Mathf.Exp(-scuff[k]);
                        float tread = Mathf.Clamp01(Mathf.Max(men, path) + patches * (1f - men) + 0.6f * feet + 0.5f * spots) * floor;
                        float bare = Mathf.Clamp01(Mathf.Max(Mathf.Max(feet * (0.45f + 0.55f * men), spots), Mathf.Clamp01(path * 1.6f - 0.62f) * 1.4f)) * floor;
                        // (the men too wear the ground past the floor's edge when they go there)
                        _tread[k] = Mathf.Max(tread, men * 0.8f); _bare[k] = Mathf.Max(bare, feet * men * 0.8f);
                        if (x == 0 || z == 0 || x == N - 1 || z == N - 1) { _tread[k] = 0; _bare[k] = 0; floor = 0; }
                        pixels[k] = new Color(_bare[k], _tread[k], floor, 1);
                    }
                Map = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "Floor wear", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                Map.SetPixels32(pixels);
                Map.Apply(true, true);
            }

            private void Stamp(float[] field, float x, float z, float radius, float amount)
            {
                float cell = 2f * Half / N, cx = (x + Half) / cell - 0.5f, cz = (z + Half) / cell - 0.5f, r = radius / cell;
                for (int j = Mathf.Max(0, Mathf.FloorToInt(cz - 2f * r)); j <= Mathf.Min(N - 1, Mathf.CeilToInt(cz + 2f * r)); j++)
                    for (int i = Mathf.Max(0, Mathf.FloorToInt(cx - 2f * r)); i <= Mathf.Min(N - 1, Mathf.CeilToInt(cx + 2f * r)); i++)
                        field[j * N + i] += amount * Mathf.Exp(-((i - cx) * (i - cx) + (j - cz) * (j - cz)) / (r * r));
            }

            /// <summary>The wear at a point of the ground (none off the grid).</summary>
            public void At(Vector3 p, out float bare, out float tread)
            {
                float cell = 2f * Half / N, fx = (p.x + Half) / cell - 0.5f, fz = (p.z + Half) / cell - 0.5f;
                int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
                bare = 0; tread = 0;
                if (x < 0 || z < 0 || x >= N - 1 || z >= N - 1) return;
                float u = fx - x, v = fz - z;
                int k = z * N + x;
                bare = Mathf.Lerp(Mathf.Lerp(_bare[k], _bare[k + 1], u), Mathf.Lerp(_bare[k + N], _bare[k + N + 1], u), v);
                tread = Mathf.Lerp(Mathf.Lerp(_tread[k], _tread[k + 1], u), Mathf.Lerp(_tread[k + N], _tread[k + N + 1], u), v);
            }
        }

        private void Floor(ForestLook look, Func<Vector3, float> ground, float halfX, float halfZ, Wear wear)
        {
            Shader shader = Shader.Find("Hacs/Showcase/ForestFloor");
            if (shader == null || Load == null) return;
            const int n = 240; const float span = 300f;
            var positions = new Vector3[(n + 1) * (n + 1)];
            var colours = new Color32[positions.Length];
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                {
                    // (finer near the floor: the grid's lines drawn in toward the middle)
                    float u = x / (float)n * 2f - 1f, v = z / (float)n * 2f - 1f;
                    var p = new Vector3(Mathf.Sign(u) * Mathf.Pow(Mathf.Abs(u), 1.8f) * span * 0.5f, 0, Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 1.8f) * span * 0.5f);
                    p.y = ground(p);
                    positions[z * (n + 1) + x] = p;
                    colours[z * (n + 1) + x] = new Color(MudAt(p, halfX, halfZ, look.MudMargin), 0, 0, 1);
                }
            var indices = new int[n * n * 6];
            for (int z = 0, k = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int a = z * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                    indices[k++] = a; indices[k++] = c; indices[k++] = b; indices[k++] = b; indices[k++] = c; indices[k++] = d;
                }
            var mesh = new Mesh { name = "Forest floor", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = positions; mesh.colors32 = colours; mesh.triangles = indices;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _owned.Add(mesh);
            var material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _owned.Add(material);
            void Map(string property, string path) { if (Load(Root + path, typeof(Texture)) is Texture t) material.SetTexture(property, t); }
            Map("_GroundMap", "forest_ground_04/forest_ground_04_diff_2k.jpg"); Map("_GroundNormal", "forest_ground_04/forest_ground_04_nor_gl_2k.jpg"); Map("_GroundArm", "forest_ground_04/forest_ground_04_arm_2k.jpg");
            Map("_MudMap", "mud_forest/mud_forest_diff_2k.jpg"); Map("_MudNormal", "mud_forest/mud_forest_nor_gl_2k.jpg"); Map("_MudArm", "mud_forest/mud_forest_arm_2k.jpg"); Map("_LeafMap", "brown_mud_leaves_01/brown_mud_leaves_01_diff_2k.jpg");
            material.SetTexture("_WearMap", wear.Map); material.SetVector("_WearArea", new Vector4(0.5f / wear.Half, look.TreadEarth, 0, 0)); material.SetColor("_Sward", look.Sward);
            material.SetVector("_Vary", look.FloorVary);
            material.SetColor("_GroundTint", look.GroundTint); material.SetColor("_MudTint", look.MudTint);
            material.SetVector("_Tiling", look.FloorTiling); material.SetVector("_Wet", look.FloorWet);
            var o = new GameObject("Forest floor") { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            Triangles += indices.Length / 3;
        }

        /// <summary>Round 14: the impostor's bake: each view's tile width (px; its height the model's to its width).</summary>
        public static int ImpostorTile = 256;
        /// <summary>The impostors' cards: three, at 0, 60 and 120 degrees about the trunk.</summary>
        public const int ImpostorViews = 3;
        /// <summary>Where the editor writes each bake's colour (a check of the bake), or null.</summary>
        public static string ImpostorDump;

        /// <summary>
        /// Round 14: <paramref name="model"/> as an impostor: its colour and its normals baked (Hacs/Showcase/Forest's HacsBake pass, the model's own materials) from
        /// <see cref="ImpostorViews"/> sides, each looking level at the trunk, into one atlas; drawn on as many crossed cards, each its view's tile, on
        /// Hacs/Showcase/ForestImpostor. Its height and reach are the model's, so it stands and scales as the model would.
        /// </summary>
        private Model Impostor(Model model, Shader shader, ForestLook look)
        {
            (Mesh cards, Material material) = BakeImpostor(model.Mesh, model.Materials, shader, look, _owned);
            return new Model { Mesh = cards, Materials = new[] { material }, Height = model.Height, Radius = model.Radius };
        }

        /// <summary>
        /// (12-21, shared with the landscape's far trees: PlaceLandscapeStage) <paramref name="mesh"/> drawn in <paramref name="materials"/> (each with Hacs/Showcase/Forest's
        /// HacsBake pass) baked into an impostor: its crossed cards and their material on <paramref name="shader"/> (Hacs/Showcase/ForestImpostor); everything made is added to
        /// <paramref name="owned"/>.
        /// </summary>
        internal static (Mesh cards, Material material) BakeImpostor(Mesh mesh, Material[] materials, Shader shader, ForestLook look, List<UnityEngine.Object> owned)
        {
            var _owned = owned;
            Bounds b = mesh.bounds;
            float r = Mathf.Max(Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)), Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z))) * 1.02f;
            float y0 = Mathf.Min(0f, b.min.y), y1 = b.max.y * 1.01f;
            int w = ImpostorTile, h = Mathf.Clamp(Mathf.RoundToInt(w * (y1 - y0) / (2f * r) / 4f) * 4, 64, 4 * w);
            RenderTexture Target(string kind)
            {
                var t = new RenderTexture(w * ImpostorViews, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                    { name = mesh.name + " impostor " + kind, hideFlags = HideFlags.DontSave, useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                t.Create();
                _owned.Add(t);
                return t;
            }
            RenderTexture colour = Target("colour"), normal = Target("normal");
            var cmd = new CommandBuffer { name = "Forest impostor bake" };
            for (int pass = 0; pass < 2; pass++)
            {
                cmd.SetRenderTarget(pass == 0 ? colour : normal);
                // (the empty texels take the crown's own dark green and a facing normal, so the mips' edges do not fringe)
                cmd.ClearRenderTarget(true, true, pass == 0 ? new Color(0.12f, 0.16f, 0.1f, 0f) : new Color(0.5f, 0.5f, 1f, 0f));
                cmd.SetGlobalFloat("_HacsBakeNormal", pass);
                for (int k = 0; k < ImpostorViews; k++)
                {
                    float a = k * Mathf.PI / ImpostorViews;
                    var toEye = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Matrix4x4 eye = Matrix4x4.TRS(toEye * (r + 10f), Quaternion.LookRotation(-toEye, Vector3.up), Vector3.one);
                    Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * eye.inverse;
                    cmd.SetViewport(new Rect(k * w, 0, w, h));
                    cmd.SetViewProjectionMatrices(view, Matrix4x4.Ortho(-r, r, y0, y1, 0.1f, 2f * r + 20f));
                    for (int s = 0; s < mesh.subMeshCount && s < materials.Length; s++)
                    {
                        Material m = materials[s];
                        int bake = m != null ? m.FindPass("HacsBake") : -1;
                        if (bake >= 0) cmd.DrawMesh(mesh, Matrix4x4.identity, m, s, bake);
                    }
                }
            }
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            colour.GenerateMips();
            normal.GenerateMips();
#if UNITY_EDITOR
            if (ImpostorDump != null)
            {
                Directory.CreateDirectory(ImpostorDump);
                var read = new Texture2D(colour.width, colour.height, TextureFormat.RGBA32, false);
                RenderTexture.active = colour; read.ReadPixels(new Rect(0, 0, colour.width, colour.height), 0, 0); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(ImpostorDump, mesh.name + ".png"), read.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(read);
            }
#endif
            // the cards: one a view, its tangent the view's right, its normal toward the view's eye, its uv the view's tile
            var positions = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uvs = new List<Vector2>(); var triangles = new List<int>();
            for (int k = 0; k < ImpostorViews; k++)
            {
                float a = k * Mathf.PI / ImpostorViews;
                var toEye = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 right = Quaternion.LookRotation(-toEye, Vector3.up) * Vector3.right;
                int first = positions.Count;
                for (int c = 0; c < 4; c++)
                {
                    float x = c == 0 || c == 3 ? -r : r, y = c < 2 ? y0 : y1;
                    positions.Add(right * x + Vector3.up * y);
                    normals.Add(toEye);
                    tangents.Add(new Vector4(right.x, right.y, right.z, 1f));
                    uvs.Add(new Vector2((k + (x + r) / (2f * r)) / ImpostorViews, (y - y0) / (y1 - y0)));
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
            var cards = new Mesh { name = mesh.name + " impostor", hideFlags = HideFlags.DontSave };
            cards.SetVertices(positions); cards.SetNormals(normals); cards.SetTangents(tangents); cards.SetUVs(0, uvs); cards.SetTriangles(triangles, 0);
            cards.bounds = b;
            _owned.Add(cards);
            var material = new Material(shader) { name = mesh.name + " impostor", hideFlags = HideFlags.DontSave, enableInstancing = true };
            material.SetTexture("_BaseMap", colour);
            material.SetTexture("_NormalMap", normal);
            material.SetColor("_Translucency", look.NeedleThrough);
            material.SetVector("_Wind", new Vector4(look.CrownSway, 0, 14f, 0));
            material.SetFloat("_Rough", look.LeafRough);
            _owned.Add(material);
            return (cards, material);
        }

        private void Stand(Model model, Vector3 at, float turn, float scale, float sink, bool cast, float girth = 1f, Model caster = null)
        {
            var o = new GameObject(model.Mesh.name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            o.transform.SetPositionAndRotation(at - Vector3.up * sink * scale, Quaternion.Euler(0, turn, 0));
            o.transform.localScale = new Vector3(scale * girth, scale, scale * girth);
            o.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            if (model.Height * scale >= CrownFrom)
            {
                float[] wide = ProfileOf(model.Mesh, model.Height), scaled = new float[CrownBands];
                for (int k = 0; k < CrownBands; k++) scaled[k] = wide[k] * scale * girth;
                Crowns.Add(new Crown { Foot = at - Vector3.up * sink * scale, Height = model.Height * scale, Wide = scaled });
            }
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = model.Materials;
            renderer.shadowCastingMode = cast && (caster == null || caster == model) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (cast && caster != null && caster != model)
            {
                // (round 13: the lighter self that casts the shadow in this one's place, drawn only into the shadows)
                var c = new GameObject(caster.Mesh.name + " (shadow)") { hideFlags = HideFlags.DontSave };
                c.transform.SetParent(o.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = caster.Mesh;
                var shadow = c.AddComponent<MeshRenderer>();
                shadow.sharedMaterials = caster.Materials;
                shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadow.lightProbeUsage = LightProbeUsage.Off;
                long st = 0;
                for (int sub = 0; sub < caster.Mesh.subMeshCount; sub++) st += caster.Mesh.GetIndexCount(sub) / 3;
                Cost.TryGetValue("shadow", out long hadShadow); Cost["shadow"] = hadShadow + st;
            }
            renderer.lightProbeUsage = LightProbeUsage.Off;
            long t = 0;
            for (int s = 0; s < model.Mesh.subMeshCount; s++) t += model.Mesh.GetIndexCount(s) / 3;
            Triangles += t;
            string kind = model.Mesh.name.Split('~')[0];
            kind = kind.Length > 2 && kind[kind.Length - 2] == '_' ? kind.Substring(0, kind.Length - 2) : kind.Replace("_far", "").TrimEnd('_', 'a', 'b', 'c');
            Cost.TryGetValue(kind, out long had); Cost[kind] = had + t;
        }

        // the models of the named assets ("id" every mesh of it, "id:letter" one), their materials made and dressed
        private Model[] Models(Shader shader, Func<string, Action<Material>> dress, params string[] ids)
        {
            var models = new List<Model>();
            if (Load == null || shader == null) return models.ToArray();
            foreach (string spec in ids)
            {
                string[] parts = spec.Split(':');
                int oneIn = ThinOf(ref parts[0]);
                string[] named = parts[0].Split('@');
                string id = named[0];
                var manifest = Load(Root + id + "/" + id + (named.Length > 1 ? named[1] : "") + ".txt", typeof(TextAsset)) as TextAsset;
                if (manifest == null) continue;
                var materials = new Dictionary<string, Material>();
                foreach (string line in manifest.text.Split('\n'))
                {
                    string[] f = line.Trim().Split(' ');
                    if (f.Length >= 5 && f[0] == "mat")
                    {
                        var m = new Material(shader) { name = f[1], hideFlags = HideFlags.DontSave };
                        m.SetFloat("_NearFade", 1f);
                        _owned.Add(m);
                        if (f[2] != "-" && Load(Root + id + "/" + f[2], typeof(Texture)) is Texture diff) m.SetTexture("_BaseMap", diff);
                        if (f[3] != "-" && Load(Root + id + "/" + f[3], typeof(Texture)) is Texture nor) m.SetTexture("_NormalMap", nor);
                        if (f[4] != "-" && Load(Root + id + "/" + f[4], typeof(Texture)) is Texture arm) m.SetTexture("_ArmMap", arm);
                        dress(f[1])?.Invoke(m);
                        materials[f[1]] = m;
                    }
                    else if (f.Length >= 3 && f[0] == "mesh")
                    {
                        if (parts.Length > 1 && !f[1].EndsWith("_" + parts[1] + ".bytes", StringComparison.Ordinal)) continue;
                        Mesh mesh = MeshOf(Root + id + "/" + f[1], oneIn);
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

        // a tuft with one in so many of its blades kept (a blade: triangles that share vertices), each kept blade widened about its own middle; made once a mesh
        private static readonly Dictionary<string, Mesh> Thinned = new Dictionary<string, Mesh>();
        public static Mesh Thin(Mesh mesh, int oneIn, float widen)
        {
            string name = mesh.name + "/" + oneIn;
            if (Thinned.TryGetValue(name, out Mesh kept) && kept != null) return kept;
            Vector3[] positions = mesh.vertices, normals = mesh.normals; Vector2[] uvs = mesh.uv; Vector4[] tangents = mesh.tangents; int[] triangles = mesh.GetTriangles(0);
            var parent = new int[positions.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int t = 0; t < triangles.Length; t += 3) { int a = Find(triangles[t]); parent[Find(triangles[t + 1])] = a; parent[Find(triangles[t + 2])] = a; }
            var order = new Dictionary<int, int>(); var sum = new Dictionary<int, Vector3>(); var count = new Dictionary<int, int>();
            for (int i = 0; i < positions.Length; i++)
            {
                int root = Find(i);
                if (!order.ContainsKey(root)) { order[root] = order.Count; sum[root] = Vector3.zero; count[root] = 0; }
                sum[root] += positions[i]; count[root]++;
            }
            var map = new int[positions.Length];
            var outPositions = new List<Vector3>(); var outNormals = new List<Vector3>(); var outUvs = new List<Vector2>(); var outTangents = new List<Vector4>(); var outTriangles = new List<int>();
            for (int i = 0; i < positions.Length; i++)
            {
                int root = Find(i);
                map[i] = -1;
                if (order[root] % oneIn != 0) continue;
                Vector3 middle = sum[root] / count[root], p = positions[i];
                map[i] = outPositions.Count;
                outPositions.Add(new Vector3(middle.x + (p.x - middle.x) * widen, p.y, middle.z + (p.z - middle.z) * widen));
                outNormals.Add(normals[i]); outUvs.Add(uvs[i]); if (tangents.Length == positions.Length) outTangents.Add(tangents[i]);
            }
            for (int t = 0; t < triangles.Length; t += 3) if (map[triangles[t]] >= 0) { outTriangles.Add(map[triangles[t]]); outTriangles.Add(map[triangles[t + 1]]); outTriangles.Add(map[triangles[t + 2]]); }
            var thin = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            thin.SetVertices(outPositions); thin.SetNormals(outNormals); thin.SetUVs(0, outUvs); if (outTangents.Count == outPositions.Count) thin.SetTangents(outTangents);
            thin.SetTriangles(outTriangles, 0, false);
            thin.bounds = mesh.bounds;
            thin.UploadMeshData(false);
            Thinned[name] = thin;
            return thin;
        }

        /// <summary>A mesh of Tools~/polyhaven-prep.mjs ("HFM1": parts of position, normal and uv with uint32 indices), read once and kept.</summary>
        public static Mesh MeshOf(string path) => MeshOf(path, 1);

        // (12-20: a model file let go (ResourceBytes.Release) is not read again in a player: its table's TextAsset answers null. A forest reads each file once
        // whole and again for each thinning (the PC's ferns ~2..~6, the small firs ~2; every phone set), so in the Windows player every thinned self came up
        // empty: the PC drew whole plants where thinned ones were asked, and the Phone tier's sets were empty and threw. While a forest is stood, the bytes
        // read are held, so each thinning is made from them; let go when it is stood. A stood place's plants (PlacePlants) hold them the same way: its far
        // trees are one file thinned twice (ThinOne, ThinOneFar), and a far self also stood unthinned.)
        private static readonly Dictionary<string, byte[]> Held = new Dictionary<string, byte[]>();
        private static readonly HashSet<string> LetGo = new HashSet<string>();
        private static int _holding;

        /// <summary>Hold the model files' bytes read until the returned handle is disposed (nested holds share one store, let go by the outermost).</summary>
        public static IDisposable HoldModelBytes()
        {
            _holding++;
            return new HoldEnd();
        }

        private sealed class HoldEnd : IDisposable
        {
            private bool _done;
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                if (--_holding <= 0) { _holding = 0; Held.Clear(); }
            }
        }

        /// <summary>
        /// A model spec's thinning: "id@suffix~N" is the mesh with its needles (or blades) one in N (<see cref="ThinParts"/>); the "~N" is taken off the spec.
        /// </summary>
        public static int ThinOf(ref string spec)
        {
            int at = spec.IndexOf('~');
            if (at < 0) return 1;
            int.TryParse(spec.Substring(at + 1), out int n);
            spec = spec.Substring(0, at);
            return Mathf.Max(1, n);
        }

        /// <summary>The mesh at <paramref name="path"/> with its leaf parts thinned to one piece in <paramref name="oneIn"/> (1: as it is); read once and kept.</summary>
        public static Mesh MeshOf(string path, int oneIn)
        {
            string keyOf = oneIn > 1 ? path + "~" + oneIn : path;
            if (Meshes.TryGetValue(keyOf, out Mesh kept) && kept != null) return kept;
            if (!Held.TryGetValue(path, out byte[] bytes))
            {
                var asset = Load?.Invoke(path, typeof(TextAsset)) as TextAsset;
                if (asset == null)
                {
                    // (a thinning asked after its file was let go, outside the hold that read it: said, so a missing plant is not silent)
                    if (LetGo.Contains(path)) Debug.LogWarning("[forest] a model file let go was asked again (" + keyOf + "): not stood");
                    return null;
                }
                bytes = asset.bytes;
                // (the far trees' files, six of 1.4 MB, are kept: the wood's planting, the landscape round it and the next battle's each ask them at a thinning of their own, and once
                // let go they stood nowhere: Pavia's far firs and pines were missing, 12-25)
                if (!path.EndsWith("_far.bytes", System.StringComparison.Ordinal))
                {
                    ResourceBytes.Release(asset);   // (lane 6: the mesh is made from the copy; the TextAsset is let go)
                    if (!Application.isEditor || ResourceBytes.ReleaseInEditor) LetGo.Add(path);
                }
                if (_holding > 0) Held[path] = bytes;
            }
            using var reader = new BinaryReader(new MemoryStream(bytes));
            if (reader.ReadByte() != 'H' || reader.ReadByte() != 'F' || reader.ReadByte() != 'M' || reader.ReadByte() != '1') return null;
            int parts = reader.ReadInt32();
            var positions = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var indices = new List<int[]>();
            for (int p = 0; p < parts; p++)
            {
                reader.ReadBytes(reader.ReadInt32());
                int vertices = reader.ReadInt32(), count = reader.ReadInt32(), first = positions.Count;
                for (int i = 0; i < vertices; i++)
                {
                    positions.Add(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                    normals.Add(new Vector3(reader.ReadSByte() / 127f, reader.ReadSByte() / 127f, reader.ReadSByte() / 127f));
                    reader.ReadByte();
                    uvs.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
                }
                var part = new int[count];
                for (int i = 0; i < count; i++) part[i] = first + (int)reader.ReadUInt32();
                indices.Add(part);
            }
            Bounds whole = default;
            if (oneIn > 1)
            {
                whole = GeometryUtility.CalculateBounds(positions.ToArray(), Matrix4x4.identity);
                ThinParts(positions, normals, uvs, indices, oneIn);
            }
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) + (oneIn > 1 ? "~" + oneIn : ""), hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = parts;
            for (int p = 0; p < parts; p++) mesh.SetTriangles(indices[p], p, false);
            mesh.RecalculateBounds();
            // (a thinned mesh keeps its whole self's bounds: its height and reach scale the tree as the whole one would be)
            if (oneIn > 1) mesh.bounds = whole;
            mesh.RecalculateTangents();
            bool phone = Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone;
            if (phone) PhoneLayout(mesh, indices);
            // (lane 6: on the phone a mesh nothing reads on the CPU keeps no CPU copy: on an iPhone's shared memory a readable mesh is held twice.
            // The grass tufts stay readable: Thin reads them)
            mesh.UploadMeshData(phone && !KeepsCpuCopy(path));
            Meshes[keyOf] = mesh;
            return mesh;
        }

        /// <summary>
        /// Round 13: a model's leaf parts (a part holding at least 40% of its triangles and over 2000 of them: the needles' cards, a sapling's twigs) thinned to one
        /// piece in <paramref name="oneIn"/> (a piece: triangles that share vertices), each kept piece grown about its own middle by 0.8 times the root of
        /// <paramref name="oneIn"/>, so the crown keeps its cover and outline at a share of the triangles. Bark, trunks and branches are kept as they are.
        /// </summary>
        public static void ThinParts(List<Vector3> positions, List<Vector3> normals, List<Vector2> uvs, List<int[]> parts, int oneIn)
        {
            long total = 0;
            foreach (int[] p in parts) total += p.Length;
            float widen = Mathf.Max(1f, 0.8f * Mathf.Sqrt(oneIn));
            int n = positions.Count;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            var map = new int[n];
            for (int i = 0; i < n; i++) map[i] = -1;
            var outPositions = new List<Vector3>(); var outNormals = new List<Vector3>(); var outUvs = new List<Vector2>();
            for (int p = 0; p < parts.Count; p++)
            {
                int[] tri = parts[p];
                var kept = new List<int>(tri.Length);
                bool thin = tri.Length >= 0.4 * total && tri.Length / 3 > 2000;
                // (from one in eight, a large second part (a far tree's bark and branches) is thinned too, by a quarter as much and not widened)
                int partOne = thin ? oneIn : oneIn >= 8 && tri.Length / 3 > 2000 ? oneIn / 4 : 1;
                float partWiden = thin ? widen : 1f;
                if (partOne <= 1)
                {
                    foreach (int v in tri)
                    {
                        if (map[v] < 0) { map[v] = outPositions.Count; outPositions.Add(positions[v]); outNormals.Add(normals[v]); outUvs.Add(uvs[v]); }
                        kept.Add(map[v]);
                    }
                    parts[p] = kept.ToArray();
                    continue;
                }
                for (int t = 0; t < tri.Length; t += 3) { int a = Find(tri[t]); parent[Find(tri[t + 1])] = a; parent[Find(tri[t + 2])] = a; }
                var order = new Dictionary<int, int>(); var sum = new Dictionary<int, Vector3>(); var count = new Dictionary<int, int>();
                var seen = new HashSet<int>();
                foreach (int v in tri)
                {
                    int root = Find(v);
                    if (!order.ContainsKey(root)) { order[root] = order.Count; sum[root] = Vector3.zero; count[root] = 0; }
                    if (seen.Add(v)) { sum[root] += positions[v]; count[root]++; }
                }
                for (int t = 0; t < tri.Length; t += 3)
                {
                    int root = Find(tri[t]);
                    if (order[root] % partOne != 0) continue;
                    Vector3 middle = sum[root] / count[root];
                    for (int k = 0; k < 3; k++)
                    {
                        int v = tri[t + k];
                        if (map[v] < 0) { map[v] = outPositions.Count; outPositions.Add(middle + (positions[v] - middle) * partWiden); outNormals.Add(normals[v]); outUvs.Add(uvs[v]); }
                        kept.Add(map[v]);
                    }
                }
                parts[p] = kept.ToArray();
            }
            positions.Clear(); positions.AddRange(outPositions);
            normals.Clear(); normals.AddRange(outNormals);
            uvs.Clear(); uvs.AddRange(outUvs);
        }

        /// <summary>A mesh the CPU reads after it is made (<see cref="Thin"/>'s grass tufts): kept readable on the phone.</summary>
        /// <summary>
        /// The HDRI sky's shader (lane 6, round 6): Skybox/Panoramic with its radiance held under half precision's top (Shaders/SkyPanorama.shader: the
        /// HDRIs' sun reaches 117248, infinity in the iPhone's half, which blew the fight's reflection probe out and the kit that mirrors it white).
        /// </summary>
        public const string SkyShaderName = "Hacs/Showcase/SkyPanorama";

        /// <summary>The HDRI sky's shader: <see cref="SkyShaderName"/>, else Unity's Skybox/Panoramic.</summary>
        public static Shader SkyShader() => Shader.Find(SkyShaderName) ?? Shader.Find("Skybox/Panoramic");

        public static bool KeepsCpuCopy(string path) => path != null && path.Replace('\\', '/').Contains("/grass_");

        /// <summary>The bytes a vertex takes on the phone (position float3, normal and tangent half4, uv float2) and on the PC (all float).</summary>
        public const int PhoneVertexBytes = 36, PcVertexBytes = 48;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct PhoneVertex
        {
            public Vector3 Position;
            public ushort Nx, Ny, Nz, Nw;
            public ushort Tx, Ty, Tz, Tw;
            public Vector2 Uv;
        }

        private static readonly VertexAttributeDescriptor[] PhoneAttributes =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        /// <summary>
        /// The phone's vertex layout (lane 6): normals and tangents as half floats, 36 bytes a vertex in place of 48. The vertices are read back
        /// (the mesh is still readable here), laid out again, and the parts' triangles set once more over the new buffer.
        /// </summary>
        public static void PhoneLayout(Mesh mesh, List<int[]> parts)
        {
            Vector3[] positions = mesh.vertices, normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uvs = mesh.uv;
            int n = positions.Length;
            var data = new PhoneVertex[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 nn = i < normals.Length ? normals[i] : Vector3.up;
                Vector4 t = i < tangents.Length ? tangents[i] : new Vector4(1, 0, 0, 1);
                data[i] = new PhoneVertex
                {
                    Position = positions[i],
                    Nx = Mathf.FloatToHalf(nn.x), Ny = Mathf.FloatToHalf(nn.y), Nz = Mathf.FloatToHalf(nn.z), Nw = 0,
                    Tx = Mathf.FloatToHalf(t.x), Ty = Mathf.FloatToHalf(t.y), Tz = Mathf.FloatToHalf(t.z), Tw = Mathf.FloatToHalf(t.w),
                    Uv = i < uvs.Length ? uvs[i] : Vector2.zero,
                };
            }
            Bounds bounds = mesh.bounds;
            mesh.SetVertexBufferParams(n, PhoneAttributes);
            mesh.SetVertexBufferData(data, 0, 0, n);
            mesh.subMeshCount = parts.Count;
            for (int p = 0; p < parts.Count; p++) mesh.SetTriangles(parts[p], p, false);
            mesh.bounds = bounds;
        }

        // the place's own plants and land, not drawn while the wood stands
        private void Hide(bool hidden)
        {
            Hacs.Viewer.Env.Plants.PlantField.Hidden = hidden;
            if (hidden)
            {
                var land = GameObject.Find("Land sengoku");
                _landHidden = land != null ? land.GetComponent<Renderer>() : null;
            }
            if (_landHidden != null) _landHidden.enabled = !hidden;
        }

        /// <summary>Queue the grass for this frame and set the wind (the fight's clock, so a frame of the clip is the same every time).</summary>
        public void Draw(float seconds, ForestLook look)
        {
            // (the one weather's wind way, the place's (the JS's z mirrored); its strength the wood's own look.Wind)
            var wind = WindWay("sengoku");
            Shader.SetGlobalVector("_HacsWind", new Vector4(wind.x, seconds, wind.y, look.Wind));
            foreach (Batch b in _grass)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, 0, b.Material, b.Bounds, b.Count, b.Block, ShadowCastingMode.Off, true, 0, null, LightProbeUsage.Off);
        }

        /// <summary>The way the one weather's wind blows at <paramref name="place"/> in Unity's axes (x, z), unit: the place's wind (wind.js PLACE_WIND) with the JS's z mirrored.</summary>
        public static Vector2 WindWay(string place)
        {
            Hacs.Viewer.Env.EnvWind w = Hacs.Viewer.Env.EnvPlaces.WindOf(place);
            var way = w != null ? new Vector2((float)w.X, -(float)w.Z) : new Vector2(0.8f, 0.6f);
            return way.sqrMagnitude > 1e-6f ? way.normalized : new Vector2(0.8f, 0.6f);
        }

        public void Destroy()
        {
            Hide(false);
            _grass.Clear();
            _tufts?.Release(); _tufts = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
            _owned.Clear();
            if (_root != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(_root); else UnityEngine.Object.DestroyImmediate(_root); }
        }
    }
}
