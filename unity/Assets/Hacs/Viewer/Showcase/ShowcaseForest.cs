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
        /// <summary>The trodden mud reaches this far (m) past the floor's edge before the litter and grass take over.</summary>
        public float MudMargin = 2.5f;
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
        public float BarkRough = 1f, LeafRough = 0.8f;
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
        /// <summary>Loads an asset by its project path (the editor's AssetDatabase; a player build has no wood yet).</summary>
        public static Func<string, Type, UnityEngine.Object> Load;

        private readonly GameObject _root;
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly List<Batch> _grass = new List<Batch>();
        private Material _sky;
        private Renderer _landHidden;
        public int Trees { get; private set; }
        public int Plants { get; private set; }
        public int Tufts { get; private set; }
        public long Triangles { get; private set; }
        public Material Sky => _sky;

        private sealed class Batch { public Mesh Mesh; public Material Material; public int Count; public Bounds Bounds; public MaterialPropertyBlock Block; }
        private GraphicsBuffer _tufts;
        private sealed class Model { public Mesh Mesh; public Material[] Materials; public float Height; public float Radius; }
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static bool Available => Load != null && Load(Root + "pine_tree_01/pine_tree_01.txt", typeof(TextAsset)) != null;

        public ShowcaseForest(Transform parent, BattleViewer viewer, ForestLook look, Func<Vector3, float> ground, List<Vector3> cameras = null, Vector3 toSun = default)
        {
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
            Model[] tallFar = Models(plant, Dress, "pine_tree_01@_far", "fir_tree_01@_far"), youngFar = Models(plant, Dress, "pine_sapling_medium@_far", "fir_sapling_medium@_far");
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
                    Model[] set = high ? tall : young, far = high ? tallFar : youngFar;
                    int pick = random.Next(set.Length);
                    Model model = at.magnitude > look.NearTrees && far.Length == set.Length ? far[pick] : set[pick];
                    float scale = Mathf.Clamp(height / model.Height, 0.7f, 1.7f);
                    if (Sight(at) < (high ? 1.5f : model.Radius * scale + 1f) || Lane(at) || Crowned(at, model.Radius * scale + 1.5f)) continue;
                    Stand(model, at, Next() * 360f, scale, 0.04f, at.magnitude < look.ShadowTrees, high ? look.Girth : 1f);
                    trunks.Add(new Vector3(at.x, scale, at.z));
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
                Stand(at.magnitude > look.NearTrees && tallFar.Length == tall.Length ? tallFar[pick] : tall[pick], at, turn, scale, 0.04f, at.magnitude < look.ShadowTrees, look.Girth);
                trunks.Add(new Vector3(at.x, scale, at.z));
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
            void Sow(Model[] set, float count, float margin, float clump, float scaleFrom, float scaleTo, bool cast)
            {
                if (set.Length == 0) return;
                for (int i = 0; i < (int)count; i++)
                {
                    Vector3 p = Spot(look.UnderReach, margin, clump);
                    if (p.x > look.UnderReach * 1.5f) continue;
                    int pick = random.Next(set.Length);
                    Model model = set == young && p.magnitude > look.NearTrees && youngFar.Length == young.Length ? youngFar[pick] : set[pick];
                    float scale = Mathf.Lerp(scaleFrom, scaleTo, Next());
                    if (model.Height * scale > 0.7f && Sight(p) < model.Radius * scale + 1.2f) continue;
                    Stand(model, p, Next() * 360f, scale, 0.02f, cast && p.magnitude < look.ShadowYoung);
                    Plants++;
                }
            }
            var leafy = new Action<Material>(m =>
            {
                m.SetColor("_Tint", look.FernTint); m.SetColor("_Tint2", look.FernTint * 0.85f); m.SetFloat("_Foliage", 0.45f); m.SetFloat("_Cull", 0f);
                m.SetColor("_Translucency", look.GrassThrough); m.SetVector("_Wind", new Vector4(0.03f, 0.012f, 0.6f, 0)); m.SetFloat("_Rough", look.LeafRough);
            });
            var stone = new Action<Material>(m => { m.SetColor("_Tint", new Color(0.8f, 0.8f, 0.8f)); m.SetColor("_Tint2", new Color(0.7f, 0.7f, 0.7f)); });
            Sow(young, look.Young, 6f, 0.3f, 0.6f, 1.15f, true);
            Sow(small, look.Small, 3f, 0.45f, 0.8f, 2.2f, true);
            Sow(Models(plant, _ => leafy, "fern_02"), look.Ferns, 1.5f, 0.5f, 0.8f, 1.9f, true);
            Sow(Models(plant, _ => leafy, "shrub_02"), look.Shrubs, 2.5f, 0.5f, 0.7f, 1.5f, true);
            Sow(Models(plant, _ => bark, "tree_stump_01", "root_cluster_01", "dead_tree_trunk"), look.Stumps, 3f, 0f, 0.8f, 1.3f, true);
            Sow(Models(plant, _ => stone, "rock_moss_set_01"), look.Rocks, 2.5f, 0f, 0.35f, 1.1f, true);
            // (roots at the feet of the nearer trees)
            Model[] roots = Models(plant, _ => bark, "pine_roots");
            if (roots.Length > 0)
                foreach (Vector3 t in trunks)
                {
                    if (new Vector2(t.x, t.z).magnitude > 45f) continue;
                    var p = new Vector3(t.x, 0, t.z); p.y = ground(p) - 0.02f;
                    Stand(roots[random.Next(roots.Length)], p, Next() * 360f, 1.1f * t.y, 0f, false);
                }

            // ---- the grass: tufts by cell, drawn instanced
            Model[] tufts = Models(plant, _ => (Action<Material>)(m =>
            {
                m.SetColor("_Tint", look.GrassTint); m.SetColor("_Tint2", look.GrassTint2); m.SetFloat("_Foliage", 0.6f); m.SetFloat("_Cull", 0f);
                m.SetColor("_Translucency", look.GrassThrough); m.SetVector("_Wind", new Vector4(look.GrassSway, look.GrassShake, 0.3f, 0)); m.SetFloat("_Rough", look.LeafRough);
                m.enableInstancing = true;
            }), "grass_medium_02:a", "grass_medium_01:d", "grass_medium_02:a", "grass_medium_01:e", "grass_medium_02:b");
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
                float Near(Vector3 p)
                {
                    if (cameras == null || cameras.Count == 0) return p.magnitude;
                    float least = float.MaxValue;
                    foreach (Vector3 eye in cameras) least = Mathf.Min(least, (eye.x - p.x) * (eye.x - p.x) + (eye.z - p.z) * (eye.z - p.z));
                    return Mathf.Sqrt(least);
                }
                for (int i = 0; i < (int)look.Grass; i++)
                {
                    // (denser near the floor, where the cameras are)
                    float r = Mathf.Pow(Next(), 0.75f) * look.GrassReach, a = Next() * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    float mud = MudAt(p, halfX, halfZ, look.MudMargin);
                    if (mud > 0.35f + 0.3f * Next()) continue;
                    float patch = Mathf.PerlinNoise(p.x * 0.11f + 5.1f, p.z * 0.11f + 9.7f);
                    if (patch < look.GrassBare * Next() * 1.4f) continue;
                    foreach (Vector3 t in trunks) if ((t.x - p.x) * (t.x - p.x) + (t.z - p.z) * (t.z - p.z) < 0.16f * t.y * t.y) { patch = -1; break; }
                    if (patch < 0) continue;
                    p.y = ground(p) - 0.02f;
                    int kind = random.Next(tufts.Length);
                    float tallness = look.GrassTall * (0.55f + 0.9f * patch) * (0.8f + 0.4f * Next()) * (1f - 0.5f * mud), wide = look.GrassWide * (0.8f + 0.5f * Next());
                    float near = Near(p);
                    int ring = near < look.GrassNear ? 0 : near < look.GrassMid ? 1 : near < look.GrassFar ? 2 : 3;
                    if (ring == 3) { if (Next() > look.GrassFarShare) continue; wide *= 1.35f; }
                    kind = kind * rings + ring;
                    long key = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!cells.TryGetValue(key, out var lists)) { lists = new List<Matrix4x4>[tufts.Length * rings]; cells[key] = lists; }
                    (lists[kind] ??= new List<Matrix4x4>()).Add(Matrix4x4.TRS(p, Quaternion.Euler((Next() - 0.5f) * 14f, Next() * 360f, (Next() - 0.5f) * 14f), new Vector3(wide, tallness, wide)));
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
                    }
                if (all.Count > 0)
                {
                    _tufts = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
                    _tufts.SetData(all);
                    foreach (Batch b in _grass) b.Block.SetBuffer("_HacsTufts", _tufts);
                }
            }

            Floor(look, ground, halfX, halfZ);
            Hide(true);
            if (look.HdriSky && Load != null && Load(Root + "misty_pines/misty_pines_4k.hdr", typeof(Texture)) is Texture hdri)
            {
                _sky = new Material(Shader.Find("Skybox/Panoramic")) { hideFlags = HideFlags.DontSave };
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

        private void Floor(ForestLook look, Func<Vector3, float> ground, float halfX, float halfZ)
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

        private void Stand(Model model, Vector3 at, float turn, float scale, float sink, bool cast, float girth = 1f)
        {
            var o = new GameObject(model.Mesh.name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            o.transform.SetPositionAndRotation(at - Vector3.up * sink * scale, Quaternion.Euler(0, turn, 0));
            o.transform.localScale = new Vector3(scale * girth, scale, scale * girth);
            o.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = model.Materials;
            renderer.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            for (int s = 0; s < model.Mesh.subMeshCount; s++) Triangles += model.Mesh.GetIndexCount(s) / 3;
        }

        // the models of the named assets ("id" every mesh of it, "id:letter" one), their materials made and dressed
        private Model[] Models(Shader shader, Func<string, Action<Material>> dress, params string[] ids)
        {
            var models = new List<Model>();
            if (Load == null || shader == null) return models.ToArray();
            foreach (string spec in ids)
            {
                string[] parts = spec.Split(':');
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
                        Mesh mesh = MeshOf(Root + id + "/" + f[1]);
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
        private static Mesh Thin(Mesh mesh, int oneIn, float widen)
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
        public static Mesh MeshOf(string path)
        {
            if (Meshes.TryGetValue(path, out Mesh kept) && kept != null) return kept;
            var asset = Load?.Invoke(path, typeof(TextAsset)) as TextAsset;
            if (asset == null) return null;
            byte[] bytes = asset.bytes;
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
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = parts;
            for (int p = 0; p < parts; p++) mesh.SetTriangles(indices[p], p, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            Meshes[path] = mesh;
            return mesh;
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
            // (the wind blows across the sun's way, so the grass's lit rims move in the shafts)
            var wind = new Vector2(0.8f, 0.6f);
            Shader.SetGlobalVector("_HacsWind", new Vector4(wind.x, seconds, wind.y, look.Wind));
            foreach (Batch b in _grass)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, 0, b.Material, b.Bounds, b.Count, b.Block, ShadowCastingMode.Off, true, 0, null, LightProbeUsage.Off);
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
