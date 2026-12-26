using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// Slice FX-B's one component: the blood and the marks of harm of a recorded fight, drawn in the showcase. The numbers are the page's
    /// (<see cref="BloodPlayer"/>: bloodview.js, weaponview.js, markview.js on the record and its wounds file, Fx/Blood/Wounds); the look is
    /// Unity's: drops are glossy beads drawn out along their way (instanced, lit), stains, pools and the marks on the men are URP decal
    /// projectors (BloodDecal.shadergraph, screen space: they lie on the ground's relief and on whatever the men wear), wet and glossy when
    /// fresh, matt and browner as the page's seconds dry them.
    ///
    /// The one call: <c>blood.Update(source, seconds, camera)</c> each frame (seconds: the playback's time). Nothing is drawn for a fight
    /// with no wounds file. <see cref="On"/> off hides it all (the bench's "without").
    /// </summary>
    public sealed class ShowcaseBlood
    {
        public const uint Seed = 20261205;
        /// <summary>Marks are drawn on men within this (m) of the camera (markview.js MARKS.far.high).</summary>
        public const float MarksFar = 28f;
        private const int MostMarkDecals = 48;
        // (lane 5, round 3: the pools drawn from one atlas (a cell a pool, one material, so URP instances their decals), at most PoolCap of them, each painted
        // at PoolMap a side; the quality step's (Low 16 cells of 64, Medium 36 of 96, High 64 of 128); see PoolAtlas)
        private int PoolMap = 128, PoolGrid = 8, PoolCap = 64;
        /// <summary>How many pools a seek back repaints in one frame (the rest the frames after): a scrub's spike was every pool at once.</summary>
        public const int BackPaintsAFrame = 3;

        public bool On = true;
        private readonly bool _log;
        private int _logged = -1;
        public BloodPlayer Player { get; private set; }

        private readonly Transform _root;
        private IFrameSource _source;
        private Shader _decal;
        private Material _dropMaterial;
        private Vector3 _eyeNow;
        private Mesh _bead;
        private readonly Matrix4x4[] _beads = new Matrix4x4[BloodSim.MostDrops * 3];
        private Material[] _stainMaterials;
        private DecalProjector[] _stains = Array.Empty<DecalProjector>();
        // (round 5: a stain's projector for each soak, the other parked: changing a projector's material cost 3 to 8 ms in the frame (URP taking it up again))
        private DecalProjector[] _stainsDry = Array.Empty<DecalProjector>();
        private int _stainsVersion = -1;
        private int[] _stainLevel = Array.Empty<int>();
        // (round 30: whether each stain's projector stands out of the park, wet at i * 2 + 1, dry at i * 2: kept here, as reading the
        // transform's position for every projector a frame (up to 3,200) was the blood draw's main cost after the step)
        private bool[] _stainShown = Array.Empty<bool>();
        private int _poolTurn;
        private const int StainsReady = 192, StainsAFrame = 6;
        // (a projector a cell of the pools' atlas, made with it: a pool borrows its cell's while it shows)
        private DecalProjector[] _pools = Array.Empty<DecalProjector>();
        private Texture2D _atlasBase, _atlasMask, _stageBase, _stageMask;
        private Material _poolMaterial;
        private readonly int[] _poolCell = Fill(BloodSim.MostPools, -1);
        private readonly System.Collections.Generic.Stack<int> _freeCells = new System.Collections.Generic.Stack<int>();
        private bool _copies;
        private static int[] Fill(int n, int v) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }
        /// <summary>The pools drawn now and the most that may be (the capture's and the bench's log).</summary>
        public int PoolsDrawn { get; private set; }
        public int PoolCells => PoolCap;
        private readonly int[] _poolVersion = new int[BloodSim.MostPools];
        private readonly double[] _poolPainted = new double[BloodSim.MostPools];
        private Color32[] _poolColour, _poolMaskPixels;
        private Material _markMaterial;
        private Texture2D _markBase, _markMask;
        private readonly DecalProjector[] _marks = new DecalProjector[MostMarkDecals];
        private DecalRendererFeature _feature;
        private ScriptableRendererData _featureOn;

        public ShowcaseBlood(Transform parent)
        {
            var o = new GameObject("FX-B blood") { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(parent, false);
            _root = o.transform;
            // (the bench's "without": -noBlood on the command line)
            // (slice V1: on in the player as in the editor. LS7's player drew the decals magenta: URP strips a decal shader's screen-space passes from a build whose renderers
            // have no decal feature, and this one is added at run time; the build now puts the feature on the renderer while it builds: PlayerBuild, NewDecalFeature)
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            On = Array.IndexOf(args, "-noBlood") < 0;
            _log = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-bloodLog") >= 0;
        }

        private static string WoundsFolder => Path.Combine(Application.dataPath, "Hacs", "Viewer", "Showcase", "Fx", "Blood", "Wounds");

        /// <summary>The one call: the blood of <paramref name="source"/> at <paramref name="seconds"/>, seen from <paramref name="camera"/>.</summary>
        public void Update(IFrameSource source, float seconds, Camera camera)
        {
            if (source != _source) Attach(source);
            bool on = On && Player != null;
            _root.gameObject.SetActive(on);
            if (!on) return;
            EnsureFeature();
            GroundOfPlace();
            Bind();
            Player.Blood.Relief = ShowcaseDirector.OpenAir;
            Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
            _eyeNow = eye;
            Player.Blood.CameraX = eye.x;
            Player.Blood.CameraZ = SimDrawn.Z(eye.z);
            int frame = Mathf.Max(0, Mathf.FloorToInt(seconds / (float)BloodPlayer.Dt + 1e-4f));
            global::Hacs.Viewer.Showcase.Fx.FxCost.Skip();
            // (round 26: live, one frame of the record a draw: the sim's frames come two at a time, and the draw that took both was slow)
            long bloodAt = AppliedCost.Now;
            int stepsBefore = Player.Frame;
            // (round 30: and the next frame's men made ahead on the viewer's workers, between this draw and the next: BloodPlayer.RunLive)
            if (source.Live && frame - Player.Frame < 30 && !ViewerWorkers.AsBefore && ViewerWorkers.BloodAhead) Player.RunLive(frame);
            else Player.RunTo(frame, source.Live && frame - Player.Frame < 30 && !ViewerWorkers.AsBefore ? 1 : 0);
            if (source.Live) AppliedCost.Blood(bloodAt, Math.Max(0, Player.Frame - stepsBefore));
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood sim");
            WarmDraw();
            float ahead = Mathf.Clamp(seconds - (float)Player.Time, 0f, (float)BloodPlayer.Dt);
            DrawDrops(ahead);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood drops");
            DrawStains();
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood stains");
            DrawPools();
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood pools");
            if (_log && frame != _logged)
            {
                _logged = frame;
                int pools = 0, shown = 0; double ml = 0, widest = 0;
                foreach (BloodSim.Pool pool in Player.Blood.Pools) if (pool.Active) { pools++; ml += pool.Ml; widest = Math.Max(widest, pool.Radius); if (_poolCell[pool.Slot] >= 0 && Shown(_pools[_poolCell[pool.Slot]])) shown++; }
                Debug.Log($"[blood] frame {frame}: {Player.Blood.DropCount} drops, {Player.Blood.StainCount} stains, {pools} pools ({shown} drawn) of {ml:0} ml, widest r {widest:0.00} m");
            }
        }

        /// <summary>The marks of harm on the men as they have just been posed (<see cref="BattleViewer.AfterBodiesPosed"/>): on the skin drawn this frame, not on the fight's last whole one.</summary>
        public void Marks(BodyRenderer bodies)
        {
            if (!On || Player == null) return;
            global::Hacs.Viewer.Showcase.Fx.FxCost.Skip();
            DrawMarks(bodies, _eyeNow);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood marks");
        }

        private void Attach(IFrameSource source)
        {
            _source = source;
            Player?.Settle();
            Player = null;
            HideAll();
            if (source == null) return;
            // (a live fight's wounds grow with it, from the sidecar's packets: slice LS2)
            WoundRecord wounds = source is LiveJsFrames live ? live.Wounds : WoundRecord.Load(WoundsFolder, source.Key);
            if (wounds == null || wounds.BloodMl.Length != source.FighterCount) return;
            Player = new BloodPlayer(source, wounds, Seed);
            // (the ground: the open air's relief, earth and leaf litter that blood sinks into; else a floor of boards or stone it lies on)
            Player.Blood.Ground = (x, z, y) => ShowcaseDirector.GroundAt(new Vector3((float)x, (float)y, (float)SimDrawn.Z(z)));
            Player.Blood.Hard = (x, y, z) => !ShowcaseDirector.OpenAir;
            Make();
        }

        // ---- made once

        private void Make()
        {
            if (_decal != null) return;
            _decal = Shader.Find("Shader Graphs/BloodDecal");
            if (_decal == null) Debug.LogWarning("FX-B: the BloodDecal shader graph is not found; stains, pools and marks are not drawn");
            _bead = Bead();
            _dropMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FX-B drops", enableInstancing = true, hideFlags = HideFlags.DontSave };
            // (weaponview.js's drop: 0x5c060b, roughness 0.18)
            _dropMaterial.SetColor("_BaseColor", new Color32(0x38, 0x03, 0x06, 255));
            _dropMaterial.SetFloat("_Smoothness", 0.93f);
            _dropMaterial.SetFloat("_Metallic", 0f);
            _dropMaterial.SetFloat("_Cull", 0f);
            if (_decal == null) return;
            float[] splat = BloodLook.SplatAlpha();
            _stainMaterials = new Material[2];
            for (int soak = 0; soak < 2; soak++)
            {
                Texture2D b = BloodLook.NewMap(BloodLook.Cell * 4, BloodLook.Cell * 4 * BloodLook.DryLevels, false, $"FX-B stains {soak}");
                Texture2D m = BloodLook.NewMap(b.width, b.height, true, $"FX-B stains mask {soak}");
                BloodLook.StainAtlas(splat, soak, b, m);
                _soakBase[soak] = b; _soakMask[soak] = m; _soakSplat = splat; _soakMade = new Vector2(BloodLook.SoakShade, BloodLook.SoakBrown);
                _stainMaterials[soak] = DecalMaterial($"FX-B stains {soak}", b, m);
            }
            Texture2D mb = BloodLook.NewMap(BloodLook.Cell * 4, BloodLook.Cell * BloodLook.DryLevels, false, "FX-B marks");
            Texture2D mm = BloodLook.NewMap(mb.width, mb.height, true, "FX-B marks mask");
            BloodLook.MarkAtlas(mb, mm);
            _markMaterial = DecalMaterial("FX-B marks", mb, mm);
            _markBase = mb; _markMask = mm;
            _stains = new DecalProjector[StainsReady];
            _stainsDry = new DecalProjector[StainsReady];
            _stainLevel = new int[StainsReady];
            _stainShown = new bool[StainsReady * 2];
            for (int i = 0; i < StainsReady; i++) { _stains[i] = Projector($"stain {i}", _stainMaterials[1]); _stainsDry[i] = Projector($"stain {i} dry", _stainMaterials[0]); _stainLevel[i] = -1; }
            PoolAtlas();
            // (round 4: the blood's once-a-run 10 to 14 ms frame was the first projector of each decal material turned on mid-fight (URP setting up that
            // material's decal batch), not the GC (no collection ran in it). A keeper of each material stays on from here, far under the ground, so the batch
            // is made when the blood is, and kept)
            foreach (Material m in new[] { _poolMaterial, _markMaterial, _stainMaterials[0], _stainMaterials[1] })
            {
                DecalProjector keeper = Projector("keeper " + m.name, m);
                _keepers.Add(keeper);
                keeper.transform.position = new Vector3(0f, -10000f, 0f);
                keeper.size = new Vector3(0.01f, 0.01f, 0.01f);
                keeper.fadeFactor = 0f;
            }
            Warm();
        }

        /// <summary>
        /// Round 4, the rest of the once-a-run frame (no collection in it; 200 KB and 40 KB allocated): the first painting made the pools' texel grid and
        /// lattice, and the first time many marks turned on, URP grew the marks' decal batch to hold them. Both done here, when the blood is made: a painting of
        /// a dummy pool; the projectors are all on from when they are made, parked under the ground (round 5).
        /// </summary>
        private void Warm()
        {
            var dummy = new BloodSim.Pool { Radius = 0.3, Seed = 1 };
            for (int k = 0; k < dummy.Weights.Length; k++) dummy.Weights[k] = 1f;
            BloodLook.PoolMaps(dummy, 0, 0.32, 0, 0, _poolColour, _poolMaskPixels, PoolMap);
            // (and its first copy into the atlas: the cell is painted again when a pool takes it)
            PaintCell(0);
        }

        /// <summary>
        /// The pools' atlas (round 3): <see cref="PoolGrid"/> x <see cref="PoolGrid"/> cells of <see cref="PoolMap"/> texels, colour and mask, and one instanced decal
        /// material over them. A pool is painted into a small staging map and copied into its cell on the GPU (Graphics.CopyTexture: no upload of the whole atlas);
        /// where the device cannot copy, its cell is written into the readable atlas.
        /// </summary>
        private void PoolAtlas()
        {
            switch (Fx.ShowcaseQuality.Spec.Quality)
            {
                case Fx.LookQuality.Low: PoolMap = 64; PoolGrid = 4; break;
                case Fx.LookQuality.Medium: PoolMap = 96; PoolGrid = 6; break;
                default: PoolMap = 128; PoolGrid = 8; break;
            }
            PoolCap = PoolGrid * PoolGrid;
            _copies = SystemInfo.copyTextureSupport != CopyTextureSupport.None;
            int side = PoolMap * PoolGrid;
            _atlasBase = BloodLook.NewMap(side, side, false, "FX-B pools");
            _atlasMask = BloodLook.NewMap(side, side, true, "FX-B pools mask");
            var clear = new Color32[side * side];
            _atlasBase.SetPixels32(clear); _atlasMask.SetPixels32(clear);
            _atlasBase.Apply(false, _copies); _atlasMask.Apply(false, _copies);
            _stageBase = BloodLook.NewMap(PoolMap, PoolMap, false, "FX-B pool stage");
            _stageMask = BloodLook.NewMap(PoolMap, PoolMap, true, "FX-B pool stage mask");
            _poolMaterial = DecalMaterial("FX-B pools", _atlasBase, _atlasMask);
            _poolColour = new Color32[PoolMap * PoolMap];
            _poolMaskPixels = new Color32[PoolMap * PoolMap];
            _freeCells.Clear();
            for (int c = PoolCap - 1; c >= 0; c--) _freeCells.Push(c);
            // (the projectors made now, not when blood first pools: a DecalProjector's first enabling was the pools' 13 ms spike)
            _pools = new DecalProjector[PoolCap];
            for (int c = 0; c < PoolCap; c++) _pools[c] = Projector($"pool cell {c}", _poolMaterial);
            for (int i = 0; i < MostMarkDecals; i++) if (_marks[i] == null) _marks[i] = Projector($"mark {i}", _markMaterial);
            for (int i = 0; i < _poolCell.Length; i++) _poolCell[i] = -1;
        }

        private void PaintCell(int cell)
        {
            int x = cell % PoolGrid * PoolMap, y = cell / PoolGrid * PoolMap;
            if (_copies)
            {
                _stageBase.SetPixels32(_poolColour); _stageBase.Apply(false, false);
                _stageMask.SetPixels32(_poolMaskPixels); _stageMask.Apply(false, false);
                Graphics.CopyTexture(_stageBase, 0, 0, 0, 0, PoolMap, PoolMap, _atlasBase, 0, 0, x, y);
                Graphics.CopyTexture(_stageMask, 0, 0, 0, 0, PoolMap, PoolMap, _atlasMask, 0, 0, x, y);
            }
            else
            {
                _atlasBase.SetPixels32(x, y, PoolMap, PoolMap, _poolColour); _atlasBase.Apply(false, false);
                _atlasMask.SetPixels32(x, y, PoolMap, PoolMap, _poolMaskPixels); _atlasMask.Apply(false, false);
            }
        }

        private void FreeCell(int slot)
        {
            if (_poolCell[slot] < 0) return;
            DecalProjector p = _pools[_poolCell[slot]];
            if (p != null) Park(p);
            _freeCells.Push(_poolCell[slot]);
            _poolCell[slot] = -1;
            _poolVersion[slot] = -1;
        }

        private readonly Texture2D[] _soakBase = new Texture2D[2], _soakMask = new Texture2D[2];
        private float[] _soakSplat;
        private Vector2 _soakMade;

        /// <summary>The stains drawn again when the place's ground has changed under them (<see cref="BloodLook.SoakShade"/>, <see cref="BloodLook.SoakBrown"/>).</summary>
        private void GroundOfPlace()
        {
            var now = new Vector2(BloodLook.SoakShade, BloodLook.SoakBrown);
            if (_soakBase[0] == null || now == _soakMade) return;
            _soakMade = now;
            for (int soak = 0; soak < 2; soak++) BloodLook.StainAtlas(_soakSplat, soak, _soakBase[soak], _soakMask[soak]);
        }

        private Material DecalMaterial(string name, Texture2D b, Texture2D m)
        {
            var material = new Material(_decal) { name = name, enableInstancing = true, hideFlags = HideFlags.DontSave };
            material.SetTexture("Base_Map", b);
            material.SetTexture("Mask_Map", m);
            material.SetFloat("Normal_Blend", 0.5f);
            return material;
        }

        private DecalProjector Projector(string name, Material material)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root, false);
            var p = o.AddComponent<DecalProjector>();
            p.material = material;
            p.drawDistance = 120f;
            p.fadeScale = 0.9f;
            p.startAngleFade = 55f;
            p.endAngleFade = 80f;
            p.pivot = Vector3.zero;
            o.transform.position = Parked;
            return p;
        }

        // (round 5: turning a decal projector's GameObject on cost 3 to 10 ms in the frame it happened (URP's decal system taking up the projector; the
        // blood's once-a-run 9 ms frame at the first pool and the first wound, warming shaders and pipeline states did not move it). Every projector is on
        // from when it is made; one not shown is parked far under the ground, where the decal system culls it)
        private static readonly Vector3 Parked = new Vector3(0f, -10000f, 0f);
        private static bool Shown(DecalProjector p) => p.transform.position.y > -5000f;
        private static void Park(DecalProjector p) { if (Shown(p)) p.transform.position = Parked; }

        // (round 6: a projector is taken up by URP's decal manager when it is turned on, or, for those already on, when the manager is made: and the manager
        // finds those with FindObjectsByType, which skips DontSave objects such as these. The manager is made at the decal feature's first render after the
        // blood is, and made again whenever the renderer is rebuilt; parked projectors that were on through that were never drawn. So when the manager is a
        // new one, every projector is turned off and on once (a load's or a rebuild's cost, not the fight's). The manager is URP's internal: read by reflection)
        private static readonly FieldInfo SharedManager = typeof(DecalRendererFeature).GetField("sharedDecalEntityManager", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo ManagerOf = SharedManager?.FieldType.GetField("m_DecalEntityManager", BindingFlags.NonPublic | BindingFlags.Instance);
        private object _boundTo;
        private static bool _warned;

        /// <summary>URP's decal manager now (null when there is none yet, or when this URP hides it otherwise: see <see cref="CanSeeManager"/>).</summary>
        public static object DecalManager()
        {
            object shared = SharedManager?.GetValue(null);
            return shared != null ? ManagerOf?.GetValue(shared) : null;
        }

        /// <summary>The reflection finds URP's decal manager (a test's guard against a URP that moves it).</summary>
        public static bool CanSeeManager => SharedManager != null && ManagerOf != null;

        /// <summary>How many times every projector was taken up again (the bench's and the tests' count).</summary>
        public int Rebinds { get; private set; }

        private void Bind()
        {
            if (!CanSeeManager)
            {
                if (!_warned) { _warned = true; Debug.LogWarning("FX-B: URP's decal manager is not where it was (DecalRendererFeature.sharedDecalEntityManager); parked blood projectors may not draw"); }
                return;
            }
            object manager = DecalManager();
            if (manager == null || ReferenceEquals(manager, _boundTo)) return;
            _boundTo = manager;
            Rebind();
        }

        /// <summary>Every projector the blood has made turned off and on: taken up by the decal manager there is now.</summary>
        public void Rebind()
        {
            Rebinds++;
            var took = System.Diagnostics.Stopwatch.StartNew();
            DecalProjector[] all = _root.GetComponentsInChildren<DecalProjector>(false);
            foreach (DecalProjector p in all) { p.enabled = false; p.enabled = true; }
            Debug.Log($"[blood] {all.Length} projectors taken up by a new decal manager in {took.Elapsed.TotalMilliseconds:0.0} ms");
        }

        /// <summary>A projector as the decal system has it (round 6's check that a parked one, moved into place, still draws): its kind (stain, stain dry, pool,
        /// mark, keeper), whether it is shown (not parked), on and enabled, its material's name and the one its kind should have.</summary>
        public struct Decal
        {
            public string Kind, Material, Expected;
            public bool Shown, Live;
            public Vector3 At, Forward;
        }

        /// <summary>Every projector the blood has made, as <see cref="Decal"/>s, into <paramref name="into"/> (cleared first).</summary>
        public void Decals(System.Collections.Generic.List<Decal> into)
        {
            into.Clear();
            void Add(DecalProjector p, string kind, Material expected)
            {
                if (p == null) return;
                into.Add(new Decal
                {
                    Kind = kind, Shown = Shown(p), Live = p.isActiveAndEnabled, At = p.transform.position, Forward = p.transform.forward,
                    Material = p.material != null ? p.material.name : null, Expected = expected != null ? expected.name : null,
                });
            }
            if (_stainMaterials != null)
            {
                foreach (DecalProjector p in _stains) Add(p, "stain", _stainMaterials[1]);
                foreach (DecalProjector p in _stainsDry) Add(p, "stain dry", _stainMaterials[0]);
            }
            foreach (DecalProjector p in _pools) Add(p, "pool", _poolMaterial);
            foreach (DecalProjector p in _marks) Add(p, "mark", _markMaterial);
        }

        /// <summary>The decals draw only with URP's decal feature on the renderer: added (screen space, on whatever is drawn) while the blood is on.</summary>
        private void EnsureFeature()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null || asset.rendererDataList.Length == 0) return;
            ScriptableRendererData data = asset.rendererDataList[0];
            if (data == null) return;
            if (_feature != null) return;
            // (a player's renderer has the feature from its build; the reflection bakes turn that one off as they do the one made here)
            if (data.TryGetRendererFeature(out DecalRendererFeature built))
            {
                _feature = built;
                return;
            }
            _feature = NewDecalFeature();
            _feature.hideFlags = HideFlags.DontSave;
            _feature.Create();
            data.rendererFeatures.Add(_feature);
            data.SetDirty();
            _featureOn = data;
            Hacs.Viewer.Env.EnvSteel.Baking = DecalsOn;
        }

        // (slice V1) A player's renderer has the decal feature from its build, before any blood: the steel's reflection bakes (EnvSteel, cube faces shot by a camera of their
        // own) must have it off from the first, or URP's screen-space decal pass throws in each face (no camera target of the kind it sets up) and the bake is lost.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookBakes() => Hacs.Viewer.Env.EnvSteel.Baking = DecalsOn;

        private static void DecalsOn(bool on)
        {
            foreach (RenderPipelineAsset pipeline in new[] { QualitySettings.renderPipeline, GraphicsSettings.defaultRenderPipeline })
            {
                if (!(pipeline is UniversalRenderPipelineAsset asset)) continue;
                foreach (ScriptableRendererData data in asset.rendererDataList)
                    if (data != null && data.TryGetRendererFeature(out DecalRendererFeature feature)) feature.SetActive(on);
            }
        }

        /// <summary>URP's decal feature as the blood needs it: screen space (the decals take on every shader the showcase draws with), normals blended at medium. Not yet created.</summary>
        public static DecalRendererFeature NewDecalFeature()
        {
            DecalRendererFeature _feature = ScriptableObject.CreateInstance<DecalRendererFeature>();
            _feature.name = "FX-B decals";
            // (DecalSettings is internal: the technique set to screen space, so the decals take on every shader the showcase draws with)
            FieldInfo field = typeof(DecalRendererFeature).GetField("m_Settings", BindingFlags.NonPublic | BindingFlags.Instance);
            object settings = field?.GetValue(_feature);
            if (settings != null)
            {
                SetEnum(settings, "technique", "ScreenSpace");
                // (made by CreateInstance, not loaded: its nested settings are null until made here)
                foreach (string part in new[] { "dBufferSettings", "screenSpaceSettings" })
                {
                    FieldInfo f = settings.GetType().GetField(part);
                    if (f != null && f.GetValue(settings) == null) f.SetValue(settings, Activator.CreateInstance(f.FieldType, true));
                }
                object screen = settings.GetType().GetField("screenSpaceSettings")?.GetValue(settings);
                if (screen != null) SetEnum(screen, "normalBlend", "Medium");
            }
            return _feature;
        }

        private static void SetEnum(object on, string name, string value)
        {
            FieldInfo f = on.GetType().GetField(name);
            if (f != null && f.FieldType.IsEnum) f.SetValue(on, Enum.Parse(f.FieldType, value));
        }

        // ---- each frame

        private void DrawDrops(float ahead)
        {
            BloodSim b = Player.Blood;
            int count = b.DropCount;
            if (count == 0) return;
            float[] d = b.Drops;
            int n = 0;
            for (int i = 0; i < count && n < _beads.Length; i++)
            {
                int at = i * BloodSim.Drop;
                float vx = d[at + 3], vy = d[at + 4], vz = d[at + 5];
                // (between frames it flies on: slow motion stays smooth)
                Vector3 p = new Vector3(d[at] + vx * ahead, d[at + 1] + (vy - 4.905f * ahead) * ahead, SimDrawn.Z(d[at + 2] + vz * ahead));
                Vector3 way = new Vector3(vx, vy, SimDrawn.Z(vz));
                float speed = way.magnitude;
                // bloodUpdate's bead: its size from its blood, drawn out along its way
                // (F5: seen at speed a drop is no bead: small, dark, drawn out along its way as the shutter smears it, with a finer one or two torn off behind it)
                float size = Mathf.Min(0.0042f, 0.0016f * Mathf.Pow(d[at + 6], 1f / 3f) + 0.001f);
                // (a drop flying by the lens is a red ball out of focus: drops fade out nearer the camera than about a metre)
                size *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.5f, (p - _eyeNow).magnitude));
                float length = size * (2.2f + Mathf.Min(9f, speed * 1.6f));
                Quaternion turn = speed > 1e-4f ? Quaternion.FromToRotation(Vector3.up, way / speed) : Quaternion.identity;
                _beads[n++] = Matrix4x4.TRS(p, turn, new Vector3(size, length, size));
                for (int k = 1; k <= 2 && n < _beads.Length; k++)
                {
                    float h = Mathf.Abs(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.5453f) % 1f, h2 = Mathf.Abs(Mathf.Sin(i * 39.346f + k * 11.135f) * 24634.63f) % 1f;
                    Vector3 off = -way * (0.012f + 0.03f * h) * k + new Vector3(h - 0.5f, h2 - 0.5f, h * h2 - 0.25f) * 0.03f;
                    float fine = size * (0.3f + 0.25f * h2);
                    _beads[n++] = Matrix4x4.TRS(p + off, turn, new Vector3(fine, fine * (1.5f + Mathf.Min(9f, speed * 1.6f)), fine));
                }
            }
            var rp = new RenderParams(_dropMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 400f) };
            for (int from = 0; from < n; from += 1023) Graphics.RenderMeshInstanced(rp, _bead, 0, _beads, Mathf.Min(1023, n - from), from);
        }

        // (round 36: the warm render's frames (WarmRender) see a drop and each decal material once, at the army's middle, so the drops' instanced Lit
        // variants (forward, depth-normals, shadow caster) and the decals' projector variant are made at the load, not at the first wound: with the driver's
        // shader cache cold the first wound's frame was 30-240 ms of Shader.CreateGPUProgram. The keepers are moved there for the warm frames and parked after)
        private readonly System.Collections.Generic.List<DecalProjector> _keepers = new System.Collections.Generic.List<DecalProjector>();
        private bool _warmShown;
        private readonly Matrix4x4[] _warmBead = new Matrix4x4[1];

        private void WarmDraw()
        {
            bool warming = WarmRender.Warming;
            if (warming != _warmShown)
            {
                _warmShown = warming;
                foreach (DecalProjector k in _keepers)
                {
                    k.transform.SetPositionAndRotation(warming ? WarmRender.WarmAt + Vector3.up * 0.5f : Parked, warming ? Quaternion.LookRotation(Vector3.down) : Quaternion.identity);
                    k.size = warming ? new Vector3(2f, 2f, 3f) : new Vector3(0.01f, 0.01f, 0.01f);
                    k.fadeFactor = warming ? 1f : 0f;
                }
            }
            if (!warming || _dropMaterial == null || _bead == null) return;
            _warmBead[0] = Matrix4x4.TRS(WarmRender.WarmAt + Vector3.up * 1.5f, Quaternion.identity, Vector3.one * 0.2f);
            var rp = new RenderParams(_dropMaterial) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(WarmRender.WarmAt, Vector3.one * 10f) };
            Graphics.RenderMeshInstanced(rp, _bead, 0, _warmBead, 1);
        }

        private void DrawStains()
        {
            if (_stainMaterials == null) return;
            BloodSim b = Player.Blood;
            int count = b.StainCount;
            // (slice V1, 60 fps: a projector is a GameObject, and a spray of stains made them by the dozen in the frame it landed (the blood's 28 ms frames). StainsReady of
            // them are made with the blood, under the loading cover; past that, at most StainsAFrame a frame, the stains still waiting drawn a frame or two late)
            if (_stains.Length < count)
            {
                int grown = Math.Min(BloodSim.MostStains, Math.Min(count, _stains.Length + StainsAFrame));
                int old = _stains.Length;
                Array.Resize(ref _stains, grown);
                Array.Resize(ref _stainsDry, grown);
                Array.Resize(ref _stainLevel, grown);
                Array.Resize(ref _stainShown, grown * 2);
                for (int i = old; i < grown; i++) { _stains[i] = Projector($"stain {i}", _stainMaterials[1]); _stainsDry[i] = Projector($"stain {i} dry", _stainMaterials[0]); _stainLevel[i] = -1; }
            }
            float[] m = b.StainMatrix, info = b.StainInfo;
            bool placed = b.StainsVersion == _stainsVersion && _stains.Length >= count;
            for (int i = 0; i < _stains.Length; i++)
            {
                if (i >= count) { ParkStain(i, 1); ParkStain(i, 0); continue; }
                int soak = info[i * 4 + 2] > 0.5f ? 1 : 0;
                DecalProjector p = soak == 1 ? _stains[i] : _stainsDry[i];
                ParkStain(i, 1 - soak);
                double wet = 1 - BloodLook.Smooth(6, 40, b.Clock - info[i * 4 + 3]);
                int level = BloodLook.LevelOf(wet);
                bool same = placed && _stainShown[i * 2 + soak];
                // (a projector's properties are set only when they change: each set marks it for URP's decal system to take up again)
                if (!same || _stainLevel[i] != level)
                {
                    _stainLevel[i] = level;
                    p.uvScale = new Vector2(0.25f, 1f / (4 * BloodLook.DryLevels));
                    p.uvBias = new Vector2(info[i * 4] * 0.25f, (level * 4 + info[i * 4 + 1]) / (4f * BloodLook.DryLevels));
                }
                if (same) continue;
                int at = i * 16;
                Vector3 along = new Vector3(m[at], m[at + 1], SimDrawn.Z(m[at + 2]));
                Vector3 normal = new Vector3(m[at + 4], m[at + 5], SimDrawn.Z(m[at + 6]));
                float wide = new Vector3(m[at + 8], m[at + 9], m[at + 10]).magnitude;
                float @long = along.magnitude;
                Vector3 centre = new Vector3(m[at + 12], m[at + 13], SimDrawn.Z(m[at + 14]));
                Vector3 forward = -normal;
                p.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(forward, Vector3.Cross(forward, along / Mathf.Max(1e-6f, @long))));
                p.size = new Vector3(2 * @long, 2 * wide, 0.2f);
                _stainShown[i * 2 + soak] = true;
            }
            _stainsVersion = _stains.Length >= count ? b.StainsVersion : -1;
        }

        /// <summary>A stain's wet (1) or dry (0) projector parked, when it stands out.</summary>
        private void ParkStain(int i, int wet)
        {
            if (!_stainShown[i * 2 + wet]) return;
            (wet == 1 ? _stains[i] : _stainsDry[i]).transform.position = Parked;
            _stainShown[i * 2 + wet] = false;
        }

        private void DrawPools()
        {
            if (_decal == null) return;
            BloodSim b = Player.Blood;
            // (slice V1, 60 fps: a pool's two maps are painted on the CPU and sent up, 128 by 128 each. A pool fed by a bleeding man grew a little every frame and was painted
            // every frame, and all the drying ones four times a second: 3.9 ms of the frame on average, 22 ms at worst. One pool is painted a frame, in turn; a pool that grew
            // waits a fifth of a second for its next painting, one that only dries two seconds (its drying takes 5 to 30 s))
            bool paintedOne = false;
            int backPainted = 0, drawn = 0;
            _poolTurn = (_poolTurn + 1) % BloodSim.MostPools;
            for (int k = 0; k < BloodSim.MostPools; k++)
            {
                int slot = (k + _poolTurn) % BloodSim.MostPools;
                BloodSim.Pool pool = b.Pools[slot];
                bool shown = pool.Active && pool.Radius > 0;
                if (!shown) { FreeCell(slot); continue; }
                // (a cell of the atlas, and its projector, while it shows; none free (the step's cap): not drawn)
                if (_poolCell[slot] < 0)
                {
                    if (_freeCells.Count == 0) continue;
                    _poolCell[slot] = _freeCells.Pop();
                    _poolVersion[slot] = -1;
                }
                DecalProjector p = _pools[_poolCell[slot]];
                drawn++;
                // (redrawn when it grew, and while it dries: a few times a second)
                bool drying = b.Clock - pool.FedAt < 31;
                bool first = _poolVersion[slot] < 0, back = b.Clock < _poolPainted[slot];
                double since = b.Clock - _poolPainted[slot];
                bool due = first || back || (_poolVersion[slot] != pool.Version ? since >= 0.2 : drying && since >= 2.0);
                if (!due || (paintedOne && !back) || (back && backPainted >= BackPaintsAFrame)) continue;
                paintedOne = true;
                if (back) backPainted++;
                double slopeX = 0, slopeZ = 0, tilt = 0;
                if (Player.Blood.Relief)
                {
                    const double d = 0.08;
                    double sx = b.Ground(pool.X + d, pool.Z, pool.Y) - b.Ground(pool.X - d, pool.Z, pool.Y);
                    double sz = b.Ground(pool.X, pool.Z + d, pool.Y) - b.Ground(pool.X, pool.Z - d, pool.Y);
                    if (Math.Abs(sx) <= d * 1.6 && Math.Abs(sz) <= d * 1.6)
                    {
                        double len = Math.Sqrt(sx * sx + 4 * d * d + sz * sz);
                        slopeX = -sx / len; slopeZ = -sz / len;
                        tilt = Math.Sqrt(sx * sx + sz * sz) / (2 * d);
                    }
                }
                double most = 0;
                foreach (float w in pool.Weights) most = Math.Max(most, w);
                double half = pool.Radius * most * (1 + 2.5 * Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ)) * 1.04 + 0.01;
                BloodLook.PoolMaps(pool, b.Clock, half, slopeX, slopeZ, _poolColour, _poolMaskPixels, PoolMap);
                int cell = _poolCell[slot];
                PaintCell(cell);
                p.uvScale = new Vector2(1f / PoolGrid, 1f / PoolGrid);
                p.uvBias = new Vector2(cell % PoolGrid / (float)PoolGrid, cell / PoolGrid / (float)PoolGrid);
                _poolVersion[slot] = pool.Version;
                _poolPainted[slot] = b.Clock;
                // (straight down onto the ground; its local x is the JS's x, its local y the Unity z)
                p.transform.SetPositionAndRotation(new Vector3((float)pool.X, (float)pool.Y + 0.25f, (float)SimDrawn.Z(pool.Z)), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                p.size = new Vector3((float)(2 * half), (float)(2 * half), 0.6f);
                p.pivot = new Vector3(0, 0, 0.3f);
                if (BloodLook.WetStain)
                {
                    // (the wet stain: a pool lies on the ground and on what lies in it, a hand's breadth deep, not over the whole of a man fallen across it. It was laid on
                    // everything to a quarter metre over the ground, and the dead in it were red all over. Higher only by what the ground itself rises under the pool)
                    float over = 0.05f + Mathf.Min(0.2f, (float)(half * tilt));
                    p.transform.position = new Vector3((float)pool.X, (float)pool.Y + over, (float)SimDrawn.Z(pool.Z));
                    p.size = new Vector3((float)(2 * half), (float)(2 * half), over + 0.35f);
                    p.pivot = new Vector3(0, 0, (over + 0.35f) * 0.5f);
                }
            }
            PoolsDrawn = drawn;
        }

        private void DrawMarks(BodyRenderer bodies, Vector3 eye)
        {
            if (_markMaterial == null) return;
            int used = 0;
            for (int man = 0; man < Player.Marks.Length && used < MostMarkDecals; man++)
            {
                BloodMarks marks = Player.Marks[man];
                if (marks.Count == 0) continue;
                if (!bodies.SkinOf(man, out SkinPose skin)) continue;
                D3 pelvis = skin.Frames[Rig.Pelvis].Origin;
                if ((new Vector3((float)pelvis.X, (float)pelvis.Y, (float)SimDrawn.Z(pelvis.Z)) - eye).sqrMagnitude > MarksFar * MarksFar) continue;
                marks.Pose(skin, Player.Time);
                for (int k = 0; k < marks.Posed && used < MostMarkDecals; k++)
                {
                    int kind = (int)marks.B[k * 4 + 3];
                    if (kind < BloodMarks.Wound || kind > BloodMarks.Spatter) continue;
                    DecalProjector p = _marks[used] ??= Projector($"mark {used}", _markMaterial);
                    used++;
                    int to = k * 4;
                    Vector3 at = new Vector3(marks.A[to], marks.A[to + 1], SimDrawn.Z(marks.A[to + 2]));
                    Vector3 line = new Vector3(marks.B[to], marks.B[to + 1], SimDrawn.Z(marks.B[to + 2]));
                    Vector3 @out = new Vector3(marks.D[to], marks.D[to + 1], SimDrawn.Z(marks.D[to + 2]));
                    float half = marks.A[to + 3], width = marks.C[to], reach = marks.C[to + 1], strength = marks.C[to + 2], dry = marks.C[to + 3];
                    // (a stump's mark has no way out: it is laid from the camera's side)
                    Vector3 forward = @out.sqrMagnitude > 0.25f ? -@out.normalized : (at - eye).normalized;
                    Vector3 across = line.sqrMagnitude > 0.25f ? line.normalized : Vector3.Cross(forward, Vector3.up);
                    if (across.sqrMagnitude < 1e-6f) across = Vector3.right;
                    float along, wide;
                    if (kind == BloodMarks.Wound) { along = 2 * (half / 0.55f + 0.004f) + 2 * reach * 0.6f; wide = 2 * (width * 2.6f + reach * 1.2f) + 0.01f; }
                    else if (kind == BloodMarks.Score) { along = 2 * half / 0.9f + 0.004f; wide = 2 * width * 12f; }
                    else { along = wide = 2 * reach * 1.1f + 0.01f; }
                    p.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward, Vector3.Cross(forward, across)));
                    p.size = new Vector3(along, wide, (float)(2 * BloodMarks.Depth));
                    p.pivot = Vector3.zero;
                    int column = kind - 1;
                    p.uvScale = new Vector2(0.25f, 1f / BloodLook.DryLevels);
                    p.uvBias = new Vector2(column * 0.25f, BloodLook.LevelOf(1 - dry) / (float)BloodLook.DryLevels);
                    p.fadeFactor = Mathf.Clamp01(kind == BloodMarks.Wound ? Mathf.Max(0.6f, strength) : strength);
                    // (the wet stain, off by default: rain and water wash it thin; a man soaked through keeps under half of a spatter and two thirds of a wound's stain)
                    if (BloodLook.WetStain) p.fadeFactor *= 1f - (kind == BloodMarks.Wound ? 0.35f : 0.6f) * global::Hacs.Viewer.Showcase.Fx.WetBook.Soak;
                }
            }
            for (int i = used; i < MostMarkDecals; i++) if (_marks[i] != null) Park(_marks[i]);
        }

        private void HideAll()
        {
            foreach (DecalProjector p in _stains) if (p != null) Park(p);
            foreach (DecalProjector p in _stainsDry) if (p != null) Park(p);
            foreach (DecalProjector p in _pools) if (p != null) Park(p);
            foreach (DecalProjector p in _marks) if (p != null) Park(p);
            Array.Clear(_stainShown, 0, _stainShown.Length);
            _stainsVersion = -1;
            Array.Fill(_poolVersion, -1);
            for (int i = 0; i < _poolCell.Length; i++) FreeCell(i);
            Array.Clear(_poolPainted, 0, _poolPainted.Length);
        }

        public void Destroy()
        {
            if (_featureOn != null && _feature != null)
            {
                Hacs.Viewer.Env.EnvSteel.Baking = DecalsOn;
                _featureOn.rendererFeatures.Remove(_feature);
                _featureOn.SetDirty();
                UnityEngine.Object.DestroyImmediate(_feature);
            }
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root.gameObject);
            // (its maps, materials and bead are marked to outlive a scene: some 17 MB a battle stayed)
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _stainMaterials?[0], _stainMaterials?[1], _markMaterial, _poolMaterial, _dropMaterial, _bead, _soakBase[0], _soakBase[1], _soakMask[0], _soakMask[1],
                         _markBase, _markMask, _atlasBase, _atlasMask, _stageBase, _stageMask })
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>A bead: a low sphere of radius 1 (the page's SphereGeometry(1, 6, 4) a little rounder).</summary>
        private static Mesh Bead()
        {
            const int around = 8, up = 6;
            var vertices = new Vector3[(around + 1) * (up + 1)];
            var triangles = new int[around * up * 6];
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float theta = Mathf.PI * j / up, phi = 2 * Mathf.PI * i / around;
                    vertices[j * (around + 1) + i] = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                }
            int t = 0;
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b2 = a + around + 1;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b2;
                    triangles[t++] = a + 1; triangles[t++] = b2 + 1; triangles[t++] = b2;
                }
            var mesh = new Mesh { name = "FX-B bead", vertices = vertices, triangles = triangles, hideFlags = HideFlags.DontSave };
            mesh.normals = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
