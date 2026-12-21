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
    /// The landscape layer stood (PlaceLandscape's plan, after PlaceStage has laid its relief, water and pads into the Terrains): the water's surfaces on their carved
    /// beds (and each river as a com.unity.splines SplineContainer for the editor, where the package is in), and the trees and rocks (PlaceScatter) written into the
    /// Terrains' own treeInstances, Unity's store a person can paint over in the editor, then drawn from there instanced on the graphics card in the flagship wood's
    /// Poly Haven models (PlacePlants' way), lighter selves farther out. The camera arm's trunks (<see cref="Posts"/>) come from the same instances.
    /// Decoration only: no collider, no solid; the sim is never asked.
    /// </summary>
    public sealed class PlaceLandscapeStage : IDisposable
    {
        public readonly PlaceLandscape.Plan Plan;
        /// <summary>The trees and rocks stood (read back from the Terrains' treeInstances).</summary>
        public List<PlaceScatter.Thing> Things { get; private set; } = new List<PlaceScatter.Thing>();
        /// <summary>The trunks near the field (ShowcaseForest.Posts' form) for the camera arm and the sound.</summary>
        public List<double[]> Posts { get; private set; } = new List<double[]>();
        public int Waters { get; private set; }
        public long Triangles { get; private set; }

        /// <summary>
        /// The trees' draw by distance from the field's middle (m): the whole model to <see cref="WholeTo"/> (0: never; a whole pine is some 300 thousand triangles and the
        /// near planting is PlacePlants' to 25 m), the asset's far self to <see cref="FarTo"/>, one needle card in 6 to <see cref="MidTo"/>, in 24 to <see cref="LightTo"/>, in 32
        /// beyond; shrubs and rocks to <see cref="LightTo"/>; shadows to <see cref="ShadowTo"/>. Estimates to tune on the laptop at 500 men (the log gives the triangles).
        /// </summary>
        public static float WholeTo = 0f, FarTo = 80f, MidTo = 250f, LightTo = 700f, ShadowTo = 100f;
        /// <summary>The trunks handed to the camera arm: within this many metres of the middle.</summary>
        public static double PostReach = 250;

        private GameObject _root;
        private readonly PlaceKit _kit = new PlaceKit();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string, PlacePlants.Model[]> _models = new Dictionary<string, PlacePlants.Model[]>();
        private sealed class Batch { public Mesh Mesh; public int Sub; public Material Material; public int Count; public Bounds Bounds; public bool Cast; public MaterialPropertyBlock Block; }
        private readonly List<Batch> _batches = new List<Batch>();
        private GraphicsBuffer _buffer;

        private PlaceLandscapeStage(PlaceLandscape.Plan plan) => Plan = plan;

        private static bool _argsRead;

        /// <summary>The command line's switches (-hacsLandscape "meadow:relief+water,pearlRiver"), read once (PlaceLandscape.Parse).</summary>
        public static void ReadArgs()
        {
            if (_argsRead) return;
            _argsRead = true;
            Defaults();
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            for (int i = 0; args != null && i + 1 < args.Length; i++)
            {
                // (-hacsLandscape off: none, the defaults too; else the spec adds to them)
                if (args[i] == "-hacsLandscape") { if (args[i + 1] == "off") PlaceLandscape.Reset(); else PlaceLandscape.Parse(args[i + 1]); }
                // (-hacsBlades on|off|<density 0..1>: the indirect blades for a proof or a bench)
                if (args[i] == "-hacsBlades")
                {
                    string v = args[i + 1];
                    if (v == "off") { PlaceBlades.Enabled = false; PlaceBlades.Off = true; }
                    else
                    {
                        PlaceBlades.Enabled = true;
                        if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d)) PlaceBlades.DensityScale = d;
                    }
                }
            }
        }

        /// <summary>
        /// (12-21) The places whose landscape was judged in Unity and kept on: the meadow, Canton and Sanyuanli's pearlRiver, and the field (Pavia, the custom battles'
        /// open field), each with every piece; Tumu's steppe (mobei) with its relief, dry wash, scrub and stones. Every other place stays as it was until judged.
        /// </summary>
        public static void Defaults()
        {
            foreach (string key in DefaultPlaces) PlaceLandscape.Turn(key, PlaceLandscape.Piece.All);
        }

        /// <summary>The places <see cref="Defaults"/> turns on.</summary>
        public static readonly string[] DefaultPlaces = { "meadow", "pearlRiver", "field", "mobei" };

        /// <summary>The height of the land as laid at Unity (x, z): the near Terrain inside its square, else the far one.</summary>
        public static Func<double, double, double> HeightOn(Terrain near, Terrain far) => (x, z) =>
        {
            var p = new Vector3((float)x, 0f, (float)z);
            Terrain t = near != null && Within(near, p) ? near : far != null ? far : near;
            return t == null ? 0 : t.SampleHeight(p) + t.GetPosition().y;
        };

        private static bool Within(Terrain t, Vector3 p)
        {
            Vector3 o = t.GetPosition(), s = t.terrainData.size;
            return p.x >= o.x && p.z >= o.z && p.x <= o.x + s.x && p.z <= o.z + s.z;
        }

        /// <summary>Stand <paramref name="plan"/>'s water, trees and rocks on the Terrains under <paramref name="parent"/>.</summary>
        public static PlaceLandscapeStage Stand(PlaceLandscape.Plan plan, Terrain near, Terrain far, Transform parent)
        {
            var stage = new PlaceLandscapeStage(plan);
            stage._root = new GameObject("Place landscape " + plan.Key) { hideFlags = HideFlags.DontSave };
            stage._root.transform.SetParent(parent, false);
            if (plan.Has(PlaceLandscape.Piece.Water)) stage.Water();
            if (plan.Has(PlaceLandscape.Piece.Trees) || plan.Has(PlaceLandscape.Piece.Rocks))
            {
                Func<double, double, double> height = HeightOn(near, far);
                bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
                // (the PC's 6000 trees and the phone's 2000, to 900 m: estimates for the 60 fps at 500 men gate)
                var rules = phone ? new PlaceScatter.Rules { MaxTrees = 2000, MaxRocks = 600, Reach = 900 } : new PlaceScatter.Rules { MaxTrees = 6000 };
                rules.NearReach = PlacePlants.StoodPlantReach;
                // (an authored land's own instances, painted in the editor, are its trees; else the plan's, written into the Terrains)
                List<PlaceScatter.Thing> things = Read(near, far);
                if (things.Count == 0)
                {
                    things = PlaceScatter.Plan(plan, height, rules);
                    Write(things, near, far);
                    things = Read(near, far);
                }
                stage.Things = things;
                stage.Posts = PlaceScatter.Posts(things, height, PostReach);
                stage.Draw(height);
            }
            Debug.Log("[places] " + plan.Key + "'s landscape (" + plan.Pieces + "): " + plan.Rivers.Count + " rivers, " + plan.Ponds.Count + " ponds, " + plan.Paddies.Count + " paddies, "
                + plan.Sites.Count + " buildings, " + stage.Things.Count + " trees and rocks (" + (stage.Triangles / 1e6).ToString("0.00") + "M triangles), " + stage.Posts.Count + " trunks for the camera");
            return stage;
        }

        // ---- the water

        private void Water()
        {
            foreach (PlaceWater.River r in Plan.Rivers)
            {
                if (r.Kind == PlaceWater.Kind.Flowing || r.Kind == PlaceWater.Kind.Frozen) Sheet("river", PlaceWater.Surface(r), r.Kind == PlaceWater.Kind.Frozen ? "ice" : "stream");
                Spline(r);
            }
            foreach (PlaceWater.Pond p in Plan.Ponds) Sheet("pond", PlaceWater.Surface(p), "stream");
            if (Plan.Paddies.Count > 0) Sheet("paddies", PlaceWater.Surface(Plan.Paddies), "rice");
        }

        // (one water surface: the pure mesh as a Unity one, on the kit's water material (URP Lit, smooth, the sky's reflection))
        private void Sheet(string name, PlaceWater.Mesh water, string surface)
        {
            if (water.Count == 0) return;
            var vertices = new Vector3[water.Count];
            var normals = new Vector3[water.Count];
            var uv = new Vector2[water.Count];
            for (int i = 0; i < water.Count; i++)
            {
                vertices[i] = new Vector3((float)water.Vertices[3 * i], (float)water.Vertices[3 * i + 1], (float)water.Vertices[3 * i + 2]);
                normals[i] = Vector3.up;
                uv[i] = new Vector2(vertices[i].x / 8f, vertices[i].z / 8f);
            }
            var mesh = new Mesh { name = "Place landscape " + name, hideFlags = HideFlags.DontSave, indexFormat = water.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = water.Triangles.ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            _owned.Add(mesh);
            var go = new GameObject("Landscape " + name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _kit.MaterialOf(surface, null);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            Waters++;
        }

        // (the river's line as a spline, every tenth point a knot at its water's level: the editor's handle on it, for PlaceAuthoring to carve from later)
        private void Spline(PlaceWater.River r)
        {
#if HACS_SPLINES
            var go = new GameObject("Landscape river spline") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root.transform, false);
            var container = go.AddComponent<UnityEngine.Splines.SplineContainer>();
            UnityEngine.Splines.Spline spline = container.Spline;
            for (int i = 0; i < r.X.Length; i += 10)
                spline.Add(new UnityEngine.Splines.BezierKnot(new Unity.Mathematics.float3((float)r.X[i], (float)r.Level[i], (float)r.Z[i])), UnityEngine.Splines.TangentMode.AutoSmooth);
#endif
        }

        // ---- the trees and rocks in the Terrains' own store

        /// <summary>The kinds' reference heights (m): a tree instance's heightScale is its height over its kind's.</summary>
        public static float RefHeight(PlaceScatter.Kind kind) { double[] h = PlaceScatter.Heights[(int)kind]; return (float)((h[0] + h[1]) / 2); }

        // (the prototypes, one a kind in PlaceScatter.Kind's order: a hidden holder with the kind's model's mesh, which Unity's tree store asks for. Unity does not draw
        // them: the Terrains' drawTreesAndFoliage is off and the stage draws the instances itself)
        private static GameObject _holders;

        private static TreePrototype[] Prototypes()
        {
            if (_holders == null)
            {
                _holders = new GameObject("Place landscape tree prototypes") { hideFlags = HideFlags.HideAndDontSave };
                _holders.SetActive(false);
            }
            var kinds = (PlaceScatter.Kind[])Enum.GetValues(typeof(PlaceScatter.Kind));
            var prototypes = new TreePrototype[kinds.Length];
            for (int k = 0; k < kinds.Length; k++)
            {
                Transform held = _holders.transform.Find(kinds[k].ToString());
                if (held == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = kinds[k].ToString();
                    go.hideFlags = HideFlags.HideAndDontSave;
                    UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                    // (12-21: a holder with a LODGroup is a mesh tree to the Terrain: no "must use Nature/Soft Occlusion" warning, no billboard shader asked for)
                    var lods = go.AddComponent<LODGroup>();
                    lods.SetLODs(new[] { new LOD(0.01f, new Renderer[] { go.GetComponent<Renderer>() }) });
                    go.transform.SetParent(_holders.transform, false);
                    held = go.transform;
                }
                prototypes[k] = new TreePrototype { prefab = held.gameObject };
            }
            return prototypes;
        }

        /// <summary>Write the things into the Terrains' treeInstances: the near Terrain's inside its square, the far one's beyond; Unity's own tree draw kept off.</summary>
        public static void Write(List<PlaceScatter.Thing> things, Terrain near, Terrain far)
        {
            var nearList = new List<TreeInstance>();
            var farList = new List<TreeInstance>();
            foreach (PlaceScatter.Thing t in things)
            {
                var p = new Vector3((float)t.X, 0f, (float)t.Z);
                Terrain on = near != null && Within(near, p) ? near : far;
                if (on == null || !Within(on, p)) continue;
                Vector3 o = on.GetPosition(), s = on.terrainData.size;
                float scale = (float)t.Height / RefHeight(t.Kind);
                var instance = new TreeInstance
                {
                    prototypeIndex = (int)t.Kind, position = new Vector3((p.x - o.x) / s.x, 0f, (p.z - o.z) / s.z), heightScale = scale, widthScale = scale,
                    rotation = (float)(t.Turn * Math.PI / 180), color = Color.white, lightmapColor = Color.white,
                };
                (on == near ? nearList : farList).Add(instance);
            }
            foreach ((Terrain terrain, List<TreeInstance> list) in new[] { (near, nearList), (far, farList) })
            {
                if (terrain == null) continue;
                try
                {
                    terrain.terrainData.treePrototypes = Prototypes();
                    terrain.terrainData.SetTreeInstances(list.ToArray(), true);
                }
                catch (Exception e) { Debug.LogWarning("[places] the landscape's trees were not written into " + terrain.name + "'s store: " + e.Message); }
                terrain.drawTreesAndFoliage = false;
                terrain.treeDistance = 0f; terrain.treeBillboardDistance = 0f;
            }
        }

        /// <summary>The things in the Terrains' treeInstances (an authored land's as painted; the stage's as written), back in Unity's frame.</summary>
        public static List<PlaceScatter.Thing> Read(Terrain near, Terrain far)
        {
            var things = new List<PlaceScatter.Thing>();
            int kinds = Enum.GetValues(typeof(PlaceScatter.Kind)).Length;
            foreach (Terrain terrain in new[] { near, far })
            {
                if (terrain == null || terrain.terrainData.treePrototypes.Length != kinds) continue;
                Vector3 o = terrain.GetPosition(), s = terrain.terrainData.size;
                foreach (TreeInstance t in terrain.terrainData.treeInstances)
                {
                    if (t.prototypeIndex < 0 || t.prototypeIndex >= kinds) continue;
                    var kind = (PlaceScatter.Kind)t.prototypeIndex;
                    double x = o.x + t.position.x * s.x, z = o.z + t.position.z * s.z;
                    // (the far Terrain's store under the near square is the near one's: not counted twice)
                    if (terrain == far && near != null && Within(near, new Vector3((float)x, 0, (float)z))) continue;
                    things.Add(new PlaceScatter.Thing { Kind = kind, X = x, Z = z, Height = t.heightScale * RefHeight(kind), Turn = t.rotation * 180 / Math.PI });
                }
                terrain.drawTreesAndFoliage = false;
            }
            return things;
        }

        // ---- the draw (PlacePlants' way: one buffer, a batch a model's submesh, the Forest shader)

        private void Draw(Func<double, double, double> height)
        {
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            if (shader == null || ShowcaseForest.Load == null || Things.Count == 0) return;
            using IDisposable held = ShowcaseForest.HoldModelBytes();
            var look = new ForestLook();
            ShowcaseTuning.Apply("forest", look);
            LandPlace land = LandPlaces.Find(Plan.Key) ?? PlaceGround.DressedLand(Plan.Key, Plan.Family);
            Color rock = PlaceGround.ColoursOf(land)[3];
            var lists = new Dictionary<string, (PlacePlants.Model model, bool cast, List<Matrix4x4> at)>();
            foreach (PlaceScatter.Thing t in Things)
            {
                var at = new Vector3((float)t.X, (float)height(t.X, t.Z), (float)t.Z);
                float far = new Vector2(at.x, at.z).magnitude;
                int pick = (int)(Math.Abs(t.X * 7.13 + t.Z * 3.71) * 10.0);
                string specs = Specs(t.Kind, far, pick, out int source);
                if (specs == null) continue;
                string name = specs + "/" + t.Kind;
                if (!_models.TryGetValue(name, out PlacePlants.Model[] set))
                {
                    TreeKind kind = PlantTables.Kinds[source];
                    Color leaf = PlaceGround.Hex(kind.Leaf[0]), leaf2 = PlaceGround.Hex(kind.Leaf[Math.Min(1, kind.Leaf.Length - 1)]), bark = PlaceGround.Hex(kind.Bark);
                    Action<Material> dress = t.Kind >= PlaceScatter.Kind.Rock ? m => PlacePlants.Stone(m, rock)
                        : t.Kind == PlaceScatter.Kind.Shrub ? m => PlacePlants.Leafy(m, look, leaf, leaf2)
                        : (Action<Material>)(m => PlacePlants.Tree(m, look, leaf, leaf2, bark));
                    _models[name] = set = PlacePlants.ModelsOf(shader, specs, dress, _owned);
                }
                if (set.Length == 0) continue;
                PlacePlants.Model model = set[pick % set.Length];
                bool rockish = t.Kind >= PlaceScatter.Kind.Rock;
                float scale = rockish ? (float)t.Height : Mathf.Clamp((float)t.Height / Mathf.Max(0.1f, model.Height), 0.4f, 2.2f);
                string group = name + "#" + pick % set.Length + (far < ShadowTo ? "+" : "-");
                if (!lists.TryGetValue(group, out var list)) lists[group] = list = (model, far < ShadowTo, new List<Matrix4x4>());
                list.at.Add(Matrix4x4.TRS(at - Vector3.up * 0.05f * scale, Quaternion.Euler(0f, (float)t.Turn, 0f), Vector3.one * scale));
            }
            var all = new List<Matrix4x4>();
            foreach (var pair in lists)
            {
                (PlacePlants.Model model, bool cast, List<Matrix4x4> at) = pair.Value;
                var bounds = new Bounds(at[0].GetColumn(3), Vector3.zero);
                float most = 0f;
                foreach (Matrix4x4 m in at) { bounds.Encapsulate(m.GetColumn(3)); most = Mathf.Max(most, m.GetColumn(1).magnitude); }
                bounds.Expand(2f * most * new Vector3(model.Radius, model.Height, model.Radius) + Vector3.one);
                for (int sub = 0; sub < model.Mesh.subMeshCount; sub++)
                {
                    if (sub >= model.Materials.Length || model.Materials[sub] == null) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetInt("_HacsTuftBase", all.Count);
                    _batches.Add(new Batch { Mesh = model.Mesh, Sub = sub, Material = model.Materials[sub], Count = at.Count, Bounds = bounds, Cast = cast, Block = block });
                    Triangles += model.Mesh.GetIndexCount(sub) / 3 * at.Count;
                }
                all.AddRange(at);
            }
            if (all.Count == 0) return;
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _buffer);
            RenderPipelineManager.beginCameraRendering += DrawFor;
        }

        /// <summary>
        /// The models a thing stands as at <paramref name="far"/> m from the middle (ShowcaseForest's manifests: "id", "id@_far", "~n" one needle card in n kept), and the
        /// source kind whose colours it takes (PlantTables.KindNames). A broadleaf stands as Poly Haven's island tree (its leaf cards cut by alpha) in its kind's leaf colours.
        /// </summary>
        private string Specs(PlaceScatter.Kind kind, float far, int pick, out int source)
        {
            // (12-21, measured at 500 men: 64M triangles cost 4 ms; the mid and far bands thinned harder)
            string lighter = far <= FarTo ? "" : far <= MidTo ? "~10" : far <= LightTo ? "~32" : "~48";
            string young = far <= FarTo ? "~2" : far <= MidTo ? "~12" : "~32";
            bool whole = far <= WholeTo;
            // (the place's broadleaf: Canton's camphor, else the source's broadleaf)
            int broad = Plan.Key == "pearlRiver" ? 10 : 0;
            switch (kind)
            {
                case PlaceScatter.Kind.Pine: source = 1; return whole ? "pine_tree_01" : "pine_tree_01@_far" + lighter;
                case PlaceScatter.Kind.Fir: source = 1; return whole ? "fir_tree_01" : "fir_tree_01@_far" + lighter;
                // (12-21: Poly Haven's island tree (CC0), the owner's yes: the broadleaf, Canton's camphor and banyan; its far self (27 thousand triangles) near, thinned farther)
                case PlaceScatter.Kind.Broad: source = broad; return whole ? "island_tree_01" : "island_tree_01@_far" + (far <= FarTo ? "" : far <= MidTo ? "~4" : far <= LightTo ? "~12" : "~16");
                case PlaceScatter.Kind.Young: source = 1; return "pine_sapling_medium@_far" + young + "|fir_sapling_medium@_far" + young;
                case PlaceScatter.Kind.Shrub: source = 2; return far <= LightTo ? "shrub_02" : null;
                case PlaceScatter.Kind.Dead: source = 0; return far <= FarTo ? "dead_tree_trunk" : null;
                default: source = 0; return far <= LightTo ? "rock_moss_set_01" : null;
            }
        }

        private void DrawFor(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            foreach (Batch b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, b.Sub, b.Material, b.Bounds, b.Count, b.Block, b.Cast ? ShadowCastingMode.On : ShadowCastingMode.Off, true, 0, camera, LightProbeUsage.Off);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= DrawFor;
            _batches.Clear();
            _buffer?.Release(); _buffer = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
            _models.Clear();
            _kit.Dispose();
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
        }
    }
}
