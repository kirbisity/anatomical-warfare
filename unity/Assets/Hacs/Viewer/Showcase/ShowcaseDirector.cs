using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase
{
    /// <summary>The fixed cinematic shots of the showcase (the first is the viewer's own orbit camera).</summary>
    public enum ShotKind { Orbit, LowClose, OverShoulder, Tracking, Wide }

    /// <summary>
    /// The showcase look (slice S1): the same battle viewer drawn through the Universal Render Pipeline, lit by a sun with cascaded soft shadows, a procedural sky,
    /// an ambient light, fog and a reflection probe, graded by a Volume (ACES, bloom, white balance, vignette, grain) with depth of field on the close shots,
    /// and shown through a few cinematic cameras. It stands beside the viewer and changes none of its drawing: the viewer is given the URP materials by the
    /// scene (Configure), and calls back when a fight is opened (the light a place sets is put back as the showcase's) and after it has placed its camera (a
    /// shot moves it). Keys: L next look, C next shot, P post effects on and off; buttons at the top left do the same.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class ShowcaseDirector : MonoBehaviour
    {
        [SerializeField] private BattleViewer viewer;
        [SerializeField] private Light sun;
        [SerializeField] private ReflectionProbe probe;
        [SerializeField] private Volume lookVolume;
        [SerializeField] private VolumeProfile[] lookProfiles = Array.Empty<VolumeProfile>();
        [SerializeField] private Material[] skyboxes = Array.Empty<Material>();

        private Volume _dofVolume;
        private DepthOfField _dof;
        private int _look;
        private ShotKind _shot = ShotKind.Orbit;
        private bool _post = true;
        private bool _snapShot = true;
        private int _lastFrame = -1;
        private Vector3 _eye, _eyeVelocity, _aim;
        private int _probeDue;
        private GUIStyle _button;

        public int Look => _look;
        public ShotKind Shot => _shot;
        public BattleViewer Viewer => viewer;
        public static readonly string[] ShotNames = { "Orbit", "Low close", "Over the shoulder", "Tracking", "Wide" };

        public void Configure(BattleViewer v, Light sunLight, ReflectionProbe reflection, Volume volume, VolumeProfile[] profiles, Material[] skies)
        {
            viewer = v; sun = sunLight; probe = reflection; lookVolume = volume; lookProfiles = profiles; skyboxes = skies;
        }

        [SerializeField] private RenderPipelineAsset pipeline;
        private int _qualityBefore = -1;
        private bool _begun;

        public void ConfigurePipeline(RenderPipelineAsset asset) => pipeline = asset;

        // ---- what URP adds (the profile's switches: ShowcaseProfile)
        [SerializeField] private UniversalRendererData rendererData;
        public void ConfigureRenderer(UniversalRendererData data) => rendererData = data;
        /// <summary>The switches, all on unless a capture or the bench turns some off (-off name,name).</summary>
        public ShowcaseProfile Profile = new ShowcaseProfile();
        public ShowcaseDust Dust => _dust;
        private ShowcaseDust _dust;
        // (lane 5: the look's quality step, the gun smoke and the weather: Fx/Quality, Fx/Smoke, Fx/Weather)
        public global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality Quality => _quality;
        public global::Hacs.Viewer.Showcase.Fx.GunSmoke Smoke => _smoke;
        public global::Hacs.Viewer.Showcase.Fx.WeatherFx Weather => _weather;
        private global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality _quality;
        private global::Hacs.Viewer.Showcase.Fx.GunSmoke _smoke;
        private global::Hacs.Viewer.Showcase.Fx.WeatherFx _weather;
        private global::Hacs.Viewer.Showcase.Fx.BreathFx _breath;
        public global::Hacs.Viewer.Showcase.Fx.BreathFx Breath => _breath;
        // (lane 5, round 2: the torches' fire, the fords' splashes, the landed blow's puff: Fx/Fire, Fx/Water, Fx/Hit)
        public global::Hacs.Viewer.Showcase.Fx.FireFx Fire => _fire;
        public global::Hacs.Viewer.Showcase.Fx.SplashFx Splash => _splash;
        public global::Hacs.Viewer.Showcase.Fx.HitFx Hits => _hits;
        private global::Hacs.Viewer.Showcase.Fx.FireFx _fire;
        private Places.PlaceDressing _firePlace;
        private global::Hacs.Viewer.Showcase.Fx.SplashFx _splash;
        /// <summary>The men's wetness and the water's answer to them (the wet-and-water lane: Fx/Wet).</summary>
        public global::Hacs.Viewer.Showcase.Fx.WetBook Wet => _wet;
        private global::Hacs.Viewer.Showcase.Fx.WetBook _wet;
        private global::Hacs.Viewer.Showcase.Fx.HitFx _hits;
        private int _torchesWanted;
        private float _lyingSnow;   // (the snow on the place's ground, 0..1: how bright a flame may burn there)
        /// <summary>A replay with no cut strikes its record's impacts (round 2); off: as before (the capture's "before").</summary>
        public static bool ReplayImpacts = true;
        private Volume _switchVolume;
        private Bloom _switchBloom;
        private MotionBlur _motionBlur;
        // (F2: the profile's tone curve and its exposure, saturation and contrast over the look's own)
        private Tonemapping _switchTone;
        private ColorAdjustments _switchAdjust;
        /// <summary>The picture's exposure as last set (stops): what is drawn over the scene in the scene's light (the rings at the men's feet) takes it off again.</summary>
        public static float ExposureNow { get; private set; }
        private ShowcaseVolumetric _volumetric;
        private ShowcaseShafts _shafts;
        private ShowcaseBeams _beams;
        private ShowcaseAerial _aerial;
        private ShowcaseOcclusion _occlusion;
        private ShowcaseLeaves _leaves;
        public ShowcaseLeaves Leaves => _leaves;
        private readonly System.Collections.Generic.List<Light> _torches = new System.Collections.Generic.List<Light>();
        private bool _ssaoBefore = true;
        private GameObject _flare;
        private readonly System.Collections.Generic.List<UnityEngine.Object> _flareMade = new System.Collections.Generic.List<UnityEngine.Object>();

        // (kept here, not asked of their volumes: as a scene goes, those may be gone before this)
        private readonly System.Collections.Generic.List<VolumeProfile> _profiles = new System.Collections.Generic.List<VolumeProfile>();

        private static void LoseProfile(VolumeProfile profile)
        {
            if (profile == null) return;
            foreach (VolumeComponent c in profile.components) if (c != null) DestroyImmediate(c);
            DestroyImmediate(profile);
        }
        /// <summary>The camera's pan speed the motion blur is told (m/s, along the shot's axis): the captures set it, a playing viewer's camera moves by itself.</summary>
        public bool MotionBlurWanted => Profile.MotionBlur && (_shot == ShotKind.Tracking || _shot == ShotKind.Wide);

        // The URP twins of the shaders the viewer's renderers find by name (ShaderLookup): held here so that a player build has them.
        [SerializeField] private Shader helmShader, armourShader, landShader, hiddenShader;
        [SerializeField] private Shader grassShader, crownsShader, trunksShader, rocksShader;
        [SerializeField] private Shader volumetricShader, leafShader;
        /// <summary>The volumetric light's and the leaves' shaders (F2), held so that a player build has them.</summary>
        public void ConfigureAir(Shader volumetric, Shader leaf) { volumetricShader = volumetric; leafShader = leaf; }
        public void ConfigureShaders(Shader helm, Shader armour, Shader land, Shader hidden) { helmShader = helm; armourShader = armour; landShader = land; hiddenShader = hidden; }
        /// <summary>The open air's twins (slice F1: Hacs/Showcase/Land, Grass, Crowns, Trunks, Rocks, written out of the parity shaders by showcase-shaders.mjs).</summary>
        public void ConfigureOpenAir(Shader land, Shader grass, Shader crowns, Shader trunks, Shader rocks)
        {
            landShader = land; grassShader = grass; crownsShader = crowns; trunksShader = trunks; rocksShader = rocks;
        }

        // (a name the parity look finds, the showcase's twin of it; a plant with no twin draws nothing)
        private Shader Resolve(string name)
        {
            switch (name)
            {
                case "Hacs/Helm": return helmShader;
                case "Hacs/Armour": return armourShader;
                case "Hacs/Land": return landShader;
                case "Hacs/Grass": return grassShader != null ? grassShader : hiddenShader;
                case "Hacs/Crowns": return crownsShader != null ? crownsShader : hiddenShader;
                case "Hacs/Trunks": return trunksShader != null ? trunksShader : hiddenShader;
                case "Hacs/Rocks": return rocksShader != null ? rocksShader : hiddenShader;
                // (the first pipeline's, which this one draws nothing of: a Ming shield was a bare hoop; WeaponRenderer coils it in the props' own)
                case "Hacs/PropsCoil": return null;
                default: return Shader.Find(name);
            }
        }

        /// <summary>
        /// The showcase draws with its own quality level ("Showcase", whose render pipeline is the URP asset); the project's other levels, the parity look's, have none.
        /// The scene puts it on as it opens, and puts the level back when it closes.
        /// </summary>
        private void Awake()
        {
            ShowcaseProfile.SetFromCommandLine(Profile);
            ShowcaseKnobs.FromCommandLine();
            Begin();
        }

        /// <summary>Put the showcase on (idempotent; a scene that is playing does it as it opens, the editor captures call it).</summary>
        public void Begin()
        {
            if (_begun || viewer == null) return;
            long began = LoadLap.Now;
            BeginShowcase();
            _beginMs = (LoadLap.Now - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        // (the load split: the showcase's own build at the scene's open, and its shaders' warm-up in it, reported with the first fight's open)
        private double _beginMs = -1, _warmMs;

        private void BeginShowcase()
        {
            _begun = true;
            string[] names = QualitySettings.names;
            int at = Array.IndexOf(names, "Showcase");
            _qualityBefore = QualitySettings.GetQualityLevel();
            if (at >= 0) QualitySettings.SetQualityLevel(at, true);
            // (lane 5: the player's quality step, read again for each showcase; Low draws with the iPhone's URP asset and caps)
            global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Choice = global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Choose();
            Places.PlaceLookApplier.TierForPicture(global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Choice.Quality == global::Hacs.Viewer.Showcase.Fx.LookQuality.Low);
            // (L0: the tier's URP asset, the iPhone's when the tier is the phone's)
            if (pipeline != null) QualitySettings.renderPipeline = Places.PlaceLookApplier.PipelineFor(pipeline);
            // (lane 5, round 5: the recorded shaders and pipeline states made now, at the scene's build, not in the first frames that draw them)
            long warm = LoadLap.Now;
            global::Hacs.Viewer.Showcase.Fx.FxWarm.Begin();
            _warmMs = (LoadLap.Now - warm) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            // (lane 6: the iPhone tier's cheaper armour finish)
            HacsPhoneShading.Apply(Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone);
            BodyRenderer.Phone = Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone;
            ShaderLookup.Override = Resolve;
            Retune();
            Hacs.Viewer.Env.Plants.PlantField.TreesCast = true;
            _hacsLookBefore = Shader.GetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.HacsLook);
            RenderPipelineManager.beginContextRendering += OnBeginRendering;
            viewer.Dressing = OpenedSteps;
            viewer.AfterCameraPlaced = Place;
            viewer.AfterBodiesPosed = v => BloodFx?.Marks(v.Bodies);
            var camera = viewer.ViewCamera;
            if (camera != null)
            {
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.renderShadows = true;
                data.antialiasing = AntialiasingMode.None; // (the URP asset's MSAA does it)
                data.volumeLayerMask = ~0;
                data.requiresDepthTexture = true;
            }
            var dofObject = new GameObject("Showcase depth of field") { hideFlags = HideFlags.DontSave };
            dofObject.transform.SetParent(transform, false);
            _dofVolume = dofObject.AddComponent<Volume>();
            _dofVolume.isGlobal = true;
            _dofVolume.priority = 10;
            _dofVolume.weight = 0;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            _dof = profile.Add<DepthOfField>(true);
            _dof.mode.Override(DepthOfFieldMode.Bokeh);
            _dof.bladeCount.Override(7);
            _dof.bladeCurvature.Override(0.65f);
            _dofVolume.sharedProfile = profile;
            _profiles.Add(profile);
            // a second runtime volume for the switches that are volume effects: bloom (off: its intensity 0) and motion blur
            var switchObject = new GameObject("Showcase switches") { hideFlags = HideFlags.DontSave };
            switchObject.transform.SetParent(transform, false);
            _switchVolume = switchObject.AddComponent<Volume>();
            _switchVolume.isGlobal = true;
            _switchVolume.priority = 20;
            _switchVolume.weight = 1;
            var switches = ScriptableObject.CreateInstance<VolumeProfile>();
            switches.hideFlags = HideFlags.DontSave;
            _switchBloom = switches.Add<Bloom>(false);
            _switchBloom.intensity.Override(0f);
            _motionBlur = switches.Add<MotionBlur>(true);
            _motionBlur.mode.Override(MotionBlurMode.CameraOnly);
            _motionBlur.quality.Override(MotionBlurQuality.High);
            // (a film camera's half-turn shutter: half the frame's motion; the camera's own, so a pan or a crane blurs and a cut's first frame does not)
            _motionBlur.intensity.Override(0.5f);
            _motionBlur.clamp.Override(0.06f);
            _switchTone = switches.Add<Tonemapping>(true);
            _switchAdjust = switches.Add<ColorAdjustments>(true);
            _switchVolume.sharedProfile = switches;
            _profiles.Add(switches);
            _dust = new ShowcaseDust(transform);
            _leaves = new ShowcaseLeaves(transform, leafShader != null ? leafShader : Shader.Find("Hacs/Showcase/Leaf"));
            _volumetric = new ShowcaseVolumetric(volumetricShader != null ? volumetricShader : Shader.Find("Hacs/Showcase/Volumetric"));
            _shafts = new ShowcaseShafts();
            _aerial = new ShowcaseAerial();
            _occlusion = new ShowcaseOcclusion();
            _quality = new global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality(transform);
            _smoke = new global::Hacs.Viewer.Showcase.Fx.GunSmoke(transform);
            _weather = new global::Hacs.Viewer.Showcase.Fx.WeatherFx(transform);
            _fire = new global::Hacs.Viewer.Showcase.Fx.FireFx(transform);
            _splash = new global::Hacs.Viewer.Showcase.Fx.SplashFx(transform);
            _wet = new global::Hacs.Viewer.Showcase.Fx.WetBook(transform);
            _hits = new global::Hacs.Viewer.Showcase.Fx.HitFx(transform);
            global::Hacs.Viewer.Showcase.Fx.ImpactFx.Water = _splash;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            ApplyLook();
        }

        private void OnDestroy() => End();

        /// <summary>Take the showcase off: the viewer's hooks, the depth of field volume, the quality level as it was.</summary>
        public void End()
        {
            if (!_begun) return;
            _begun = false;
            Shader.SetGlobalFloat(DomeGainId, 1f);   // (the page's own look draws its dome in its own units)
            if (_probeTarget != null) { if (probe != null && probe.realtimeTexture == _probeTarget) probe.realtimeTexture = null; _probeTarget.Release(); DestroyImmediate(_probeTarget); _probeTarget = null; }
            ShaderLookup.Override = null;
            Shader.SetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.HacsLook, _hacsLookBefore);
            Shader.SetGlobalVector("_HacsAirTone", Vector4.zero);
            Shader.SetGlobalVector(AirCoolId, Vector4.zero);
            Shader.SetGlobalVector(SkyFlashId, Vector4.zero);   // (the hunt, 12-25: a battle left in a flash left the next sky lit)
            Hacs.Viewer.Env.Plants.PlantField.TreesCast = false;
            Places.PlaceSea.Squall = -1f;   // (the storm's gusts on the sea go with the storm, whoever had it)
            RenderPipelineManager.beginContextRendering -= OnBeginRendering;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            _volumetric?.Destroy(); _volumetric = null;
            _shafts?.Destroy(); _shafts = null;
            _beams?.Destroy(); _beams = null;
            _aerial?.Destroy(); _aerial = null;
            _occlusion?.Destroy(); _occlusion = null;
            _leaves?.Destroy(); _leaves = null;
            if (DrawingRenderer is UniversalRendererData drawn) foreach (var feature in drawn.rendererFeatures) if (feature is ScreenSpaceAmbientOcclusion) feature.SetActive(true);
            _dust?.Destroy(); _dust = null;
            _smoke?.Destroy(); _smoke = null;
            _weather?.Destroy(); _weather = null;
            _breath?.Destroy(); _breath = null;
            if (global::Hacs.Viewer.Showcase.Fx.ImpactFx.Water == _splash) global::Hacs.Viewer.Showcase.Fx.ImpactFx.Water = null;
            _fire?.Destroy(); _fire = null; _firePlace = null;
            _splash?.Destroy(); _splash = null;
            _wet?.Destroy(); _wet = null;
            _hits?.Destroy(); _hits = null;
            _quality?.Destroy(); _quality = null;
            if (_camps != null) { Hacs.Viewer.Showcase.Camps.SengokuCamps.Destroy(_camps); _camps = null; _campWind = null; }
            _sparks?.Destroy(); _sparks = null;
            _forest?.Destroy(); _forest = null; _forestMade = "";
            _colosseum?.Destroy(); _colosseum = null; _colosseumMade = "";
            _stage?.Dispose(); _stage = null; _stageMade = ""; _floorHidden.Clear(); _floorOn = null; _floorOf = null;
            _ringCrowd?.Dispose(); _ringCrowd = null; _ringMade = ""; _placeStood = null;
            _works?.Dispose(); _works = null; _worksMade = "";
            _awning?.Destroy(); _awning = null;
            // (12-26: marked to outlive a scene, and let go nowhere: the volumes' own profiles, the glint's data and pictures, the night sky)
            foreach (VolumeProfile made in _profiles) LoseProfile(made);
            _profiles.Clear();
            if (_finishVolume != null) DestroyImmediate(_finishVolume.gameObject);
            _finishVolume = null;
            foreach (UnityEngine.Object o in _flareMade) if (o != null) DestroyImmediate(o);
            _flareMade.Clear();
            if (_nightSky != null) { if (RenderSettings.skybox == _nightSky) RenderSettings.skybox = null; DestroyImmediate(_nightSky); _nightSky = null; }
            foreach (VolumeProfile made in _lookMade.Values) if (made != null) DestroyImmediate(made);
            _lookMade.Clear();
            if (_stack != null) { foreach (VolumeComponent c in _stack.components) DestroyImmediate(c); DestroyImmediate(_stack); _stack = null; }
            _stackMade = false;
            _gobo?.Destroy(); _gobo = null; if (sun != null) sun.cookie = null;
            if (_urpOwn != null && QualitySettings.renderPipeline is UniversalRenderPipelineAsset own) { own.msaaSampleCount = _urpOwn.Value.Item1; own.shadowDistance = _urpOwn.Value.Item2; own.shadowCascadeCount = _urpOwn.Value.Item3; _urpOwn = null; }
            if (_tuneVolume != null) { if (_tuneVolume.sharedProfile != null) DestroyImmediate(_tuneVolume.sharedProfile); DestroyImmediate(_tuneVolume.gameObject); _tuneVolume = null; }
            BloodFx?.Destroy(); BloodFx = null;
            ImpactFx?.Destroy(); ImpactFx = null;
            Extras?.Destroy(); Extras = null;
            SteamAudioScene.Clear();
            Cut = null;
            if (_fill != null) { if (Application.isPlaying) Destroy(_fill.gameObject); else DestroyImmediate(_fill.gameObject); _fill = null; }
            foreach (Light torch in _torches) if (torch != null) { if (Application.isPlaying) Destroy(torch.gameObject); else DestroyImmediate(torch.gameObject); }
            _torches.Clear();
            if (_flare != null) { if (Application.isPlaying) Destroy(_flare); else DestroyImmediate(_flare); _flare = null; }
            if (_switchVolume != null) { if (Application.isPlaying) Destroy(_switchVolume.gameObject); else DestroyImmediate(_switchVolume.gameObject); }
            if (viewer != null)
            {
                viewer.Dressing = null;
                viewer.AfterCameraPlaced = null;
                viewer.AfterBodiesPosed = null;
            }
            if (_dofVolume != null) { if (Application.isPlaying) Destroy(_dofVolume.gameObject); else DestroyImmediate(_dofVolume.gameObject); }
            if (_qualityBefore >= 0) QualitySettings.SetQualityLevel(_qualityBefore, true);
            QualitySettings.renderPipeline = null;
            HacsPhoneShading.Apply(false);
        }

        // ---- looks

        public void SetLook(int look)
        {
            _look = ((look % ShowcaseLooks.Count) + ShowcaseLooks.Count) % ShowcaseLooks.Count;
            ApplyLook();
        }

        public void NextLook() => SetLook(_look + 1);

        public void SetShot(ShotKind shot)
        {
            _shot = shot;
            _snapShot = true;
            if (shot == ShotKind.Orbit) { viewer.ViewCamera.fieldOfView = OrbitRig.FieldOfView; if (_dofVolume != null) _dofVolume.weight = 0; }
        }

        public void NextShot() => SetShot((ShotKind)(((int)_shot + 1) % Enum.GetValues(typeof(ShotKind)).Length));

        public void SetPost(bool on)
        {
            _post = on;
            viewer.ViewCamera.GetUniversalAdditionalCameraData().renderPostProcessing = on;
        }

        /// <summary>Frames still to be drawn before the reflection probe's capture of the new sky is in (editor captures wait for it).</summary>
        public bool ProbeSettled => _probeDue <= 0;

        public void Tick() { if (_probeDue > 0) _probeDue--; }

        // ---- the wood (F4)
        /// <summary>The wood's values (the live loop's forest.*).</summary>
        public ForestLook ForestLook = new ForestLook();
        public ShowcaseForest Forest => _forest;
        private ShowcaseForest _forest;
        private ShowcaseGobo _gobo;
        private (int, float, int)? _urpOwn;
        private string _forestMade = "";
        private string _profileGiven;
        // (where the cut's cameras stand: the wood keeps its plants off them and out of their sight of the men)
        private readonly System.Collections.Generic.List<Vector3> _clear = new System.Collections.Generic.List<Vector3>();
        private Volume _tuneVolume;
        /// <summary>The kept look file in force (the place's: read as a place opens).</summary>
        public string TunedFile => _tunedFile;
        /// <summary>The kept look's file (Looks/mist-look.json, beside the Volume profiles): the values the live loop arrived at.</summary>
        public static string TuningFile => System.IO.Path.Combine(Application.dataPath, "Hacs/Viewer/Showcase/Looks/mist-look.json");
        /// <summary>The kept look's file for a place (C1; L0: its family's): the Colosseum's (Looks/colosseum-look.json) for the dust's places; the wood's for every other.</summary>
        public static string TuningFileFor(string place) => Places.PlaceLookApplier.TuningFileFor(place);

        /// <summary>The place shown (ShowcaseLooks.PlaceOf the viewer's source), or null.</summary>
        private string Shown => viewer != null ? ShowcaseLooks.PlaceOf(viewer.Source) : null;

        /// <summary>The look's numbers at the place shown (L0: PlaceLookApplier.Spec; a family's root's are ShowcaseLooks.Spec's, value for value).</summary>
        private ShowcaseLook LookHere(ShowcaseLook into = null) => Places.PlaceLookApplier.Spec(_look, Shown, into);
        // (round 24, the per-frame garbage: each frame's caller its own kept look to be made in, not a new one a call)
        private readonly ShowcaseLook _lookHere0 = new ShowcaseLook(), _lookHere1 = new ShowcaseLook(), _lookHere2 = new ShowcaseLook(), _lookHere3 = new ShowcaseLook();

        // ---- the Colosseum (C1)
        /// <summary>The amphitheatre's values (the live loop's colosseum.*).</summary>
        public Hacs.Viewer.Showcase.Colosseum.ColosseumLook ColosseumLook = new Hacs.Viewer.Showcase.Colosseum.ColosseumLook();
        public Hacs.Viewer.Showcase.Colosseum.ShowcaseColosseum Colosseum => _colosseum;
        private Hacs.Viewer.Showcase.Colosseum.ShowcaseColosseum _colosseum;
        private Hacs.Viewer.Showcase.Colosseum.ColosseumGobo _awning;
        private string _colosseumMade = "", _tunedFile = "", _over;
        // (the looks past the scene's own six: their Volume profiles made here, ShowcaseLooks.Fill)
        private readonly System.Collections.Generic.Dictionary<int, VolumeProfile> _lookMade = new System.Collections.Generic.Dictionary<int, VolumeProfile>();
        /// <summary>The camera held where the caller wants it (the live loop's "eye", "aim", "fov"), over the cut's own.</summary>
        public bool Holding;
        public Vector3 HoldEye, HoldAim;
        public float HoldFov = 40f, HoldAperture = 0f;
        /// <summary>The held camera has just been put somewhere else (a cut): this frame is not blurred by the move.</summary>
        public bool HoldFirst;

        private VolumeProfile LookProfile(int look)
        {
            // (L0: a family's look is drawn on one stack, filled from its post's numbers: a family or a place differs from another by numbers only)
            if (Places.PlaceLookApplier.PostFor(look, Shown) is ShowcasePost post) return Stack(post);
            if (look < lookProfiles.Length && lookProfiles[look] != null) return lookProfiles[look];
            if (look < lookProfiles.Length) return null;
            if (_lookMade.TryGetValue(look, out VolumeProfile made) && made != null) return made;
            made = ScriptableObject.CreateInstance<VolumeProfile>();
            made.hideFlags = HideFlags.DontSave;
            ShowcaseLooks.Fill(made, look);
            _lookMade[look] = made;
            return made;
        }

        private VolumeProfile _stack;
        private ShowcasePost _stackPost;
        private bool _stackMade;

        /// <summary>The one post stack (ShowcaseLooks.Fill) with <paramref name="post"/>'s numbers, filled again only when they change.</summary>
        private VolumeProfile Stack(ShowcasePost post)
        {
            if (_stack == null) { _stack = ScriptableObject.CreateInstance<VolumeProfile>(); _stack.hideFlags = HideFlags.DontSave; _stack.name = "L0 post stack"; }
            if (_stackMade && _stackPost.Equals(post)) return _stack;
            foreach (VolumeComponent c in _stack.components) DestroyImmediate(c);
            _stack.components.Clear();
            ShowcaseLooks.Fill(_stack, post);
            _stackPost = post;
            _stackMade = true;
            return _stack;
        }

        /// <summary>The amphitheatre stood round the Colosseum's sand (the profile's forest switch, as the wood's): built when the place opens or a value of its build has changed.</summary>
        private object _colosseumSource;
        private void StandColosseum(BattleViewer v)
        {
            var arena = v.Source?.Arena;
            bool want = arena != null && ShowcaseLooks.PlaceOf(v.Source) == "colosseum" && Profile.Forest && Hacs.Viewer.Showcase.Colosseum.ShowcaseColosseum.Available;
            string made = want ? JsonUtility.ToJson(ColosseumLook) + "|" + arena.HalfX + "|" + arena.HalfZ : "";
            // (the wear, the kit and the dust are made from the fight's record: a rematch is another record, so the amphitheatre is stood again for it)
            if (made == _colosseumMade && (_colosseum != null) == want && ReferenceEquals(_colosseumSource, v.Source)) { _colosseum?.HideViewerArena(); return; }
            _colosseumSource = v.Source;
            _colosseum?.Destroy(); _colosseum = null;
            _colosseumMade = made;
            if (!want) return;
            _colosseum = new Hacs.Viewer.Showcase.Colosseum.ShowcaseColosseum(transform, v, ColosseumLook);
            Debug.Log("[showcase] the Colosseum: " + _colosseum.Triangles + " triangles, " + (_colosseum.Crowd != null ? _colosseum.Crowd.People : 0) + " spectators");
        }

        /// <summary>Stand every place the parity look does not draw (lane 4, flagship places): PlaceStage's Terrains, open air, plants and dressing, as a fight opens in it.
        /// Off: the viewer's own slab (the captures' "bare", how the game drew such a place before).</summary>
        public bool StagePlaces = true;

        /// <summary>Stops added to the exposure while a PlaceStage stands (lane 4: the stage's lit ground against the viewer's drawn land the grades were set on).</summary>
        public float StageExposure = 0f;

        /// <summary>Stops added in a hall (the subway, the arena: PlaceDress.Indoor): lit by lamps and the sky through the roof's openings, under a root graded for the open sun.</summary>
        public float HallExposure = 1.0f;

        /// <summary>Stand the stage over the places the viewer draws itself (the field, Sarhu) too. Off: their drawn look still reads better (lane 4, 2026-12-13).</summary>
        public bool RestageDrawn = false;
        /// <summary>The place stood for the fight open (null: a place the viewer or the wood or the Colosseum draws).</summary>
        public Places.PlaceStage Stage => _stage;
        private Places.PlaceStage _stage;
        private string _stageMade = "";
        private readonly System.Collections.Generic.List<Renderer> _floorHidden = new System.Collections.Generic.List<Renderer>();
        private bool _plantsHidden;

        /// <summary>The stage for the place now open: stood when the place or its floor changes, taken down for a place drawn otherwise. The viewer's own floor (its slab and
        /// the field's box, the Arena's flat boxes at or under the ground) is hidden under it; the arena's recorded features (walls, domes) stay.</summary>
        private System.Collections.IEnumerator StageSteps(BattleViewer v)
        {
            var arena = v.Source?.Arena;
            string key = arena != null ? ShowcaseLooks.PlaceOf(v.Source) : null;
            // (the open fields the viewer draws in the web's own look, the field and Sarhu, are stood too once the dressing is on: Terrain, scanned layers, the wood's plants)
            // (off for now: the stage's grass reads paler than the viewer's own field, the most-seen place; on when the stage's grass and ground grade match it)
            // (12-21: or where the place's landscape layer is switched on (PlaceLandscape: hills, water, trees, buildings round the field): the viewer's own field has none)
            Places.PlaceLandscapeStage.ReadArgs();
            bool restaged = (RestageDrawn || (key != null && Places.PlaceLandscape.For(key) != Places.PlaceLandscape.Piece.None)) && (key == PlaceSpec.Field || key == PlaceSpec.Sarhu);
            bool want = StagePlaces && key != null && (!PlaceSpec.Drawn(key) || (restaged && Places.PlaceDress.Enabled)) && key != PlaceSpec.Colosseum && Places.PlaceLevels.Arena(key) != null;
            string made = want ? key + "|" + arena.HalfX + "|" + arena.HalfZ + "|" + Places.PlaceLookApplier.Tier + "|" + Places.PlaceDress.Enabled + "|" + Places.PlaceLookApplier.SkyKey : "";   // (12-22: and its sky: the snow lying, the lit windows, the open air)
            if (made == _stageMade && (_stage != null) == want)
            {
                if (_stage != null && _stage.OpenAir && !OpenAir) _stage.LightAir(sun);
                HideFloor(v, want);
                yield break;
            }
            _stage?.Dispose(); _stage = null; _floorOn = null;
            _stageMade = made;
            HideFloor(v, false);
            if (!want) yield break;
            // (the stage is ours from its first piece on: a load left off half way is taken down like a whole one)
            yield return Places.PlaceStage.StandSteps(made => _stage = made, key, arena.HalfX, arena.HalfZ, v.ViewCamera, sun, transform);
            _floorOn = _stage?.Terrain;
            HideFloor(v, true);
            Debug.Log("[showcase] place stage " + key + ": " + (_stage.Dressing != null ? _stage.Dressing.Summary : "no dressing"));
        }

        // (round 13: the ring, which the viewer draws itself and the stage leaves alone, has its crowd: the stands and the people in them round three sides, the hall's floor)
        private Places.PlaceDressing _ringCrowd;
        private string _ringMade = "";
        /// <summary>The ring's crowd now standing (null at any other place).</summary>
        public Places.PlaceDressing RingCrowd => _ringCrowd;
        /// <summary>Sengoku's camps now standing (null at any other place).</summary>
        public GameObject Camps => _camps;
        private void StandRingCrowd(BattleViewer v)
        {
            var arena = v.Source?.Arena;
            bool want = StagePlaces && Places.PlaceDress.Enabled && arena != null && ShowcaseLooks.PlaceOf(v.Source) == "ring";
            string made = want ? arena.HalfX + "|" + arena.HalfZ : "";
            if ((_ringCrowd != null) == want && made == _ringMade) return;
            _ringCrowd?.Dispose(); _ringCrowd = null;
            _ringMade = made;
            if (!want) return;
            _ringCrowd = new Places.PlaceDressing("ring", arena.HalfX, arena.HalfZ, null);
            _ringCrowd.Stand(transform);
            Debug.Log("[showcase] the ring's crowd: " + _ringCrowd.Summary);
        }

        /// <summary>How far from <paramref name="from"/> along the level <paramref name="way"/> (unit) the ellipse of half axes rx (x), rz (z) about the world's middle ends.</summary>
        public static float WideInside(Vector3 from, Vector3 way, float rx, float rz)
        {
            float a = way.x * way.x / (rx * rx) + way.z * way.z / (rz * rz);
            float b = 2f * (from.x * way.x / (rx * rx) + from.z * way.z / (rz * rz));
            float c = from.x * from.x / (rx * rx) + from.z * from.z / (rz * rz) - 1f;
            float disc = b * b - 4f * a * c;
            return a < 1e-9f || disc < 0f ? float.MaxValue : (-b + Mathf.Sqrt(disc)) / (2f * a);
        }

        /// <summary>How far from <paramref name="from"/> along the level <paramref name="way"/> (unit) the box of half sizes hx (x), hz (z) about the world's middle ends; 0 from outside it.</summary>
        public static float BoxInside(Vector3 from, Vector3 way, float hx, float hz)
        {
            if (Mathf.Abs(from.x) >= hx || Mathf.Abs(from.z) >= hz) return 0f;
            float t = float.MaxValue;
            if (way.x > 1e-6f) t = Mathf.Min(t, (hx - from.x) / way.x);
            else if (way.x < -1e-6f) t = Mathf.Min(t, (-hx - from.x) / way.x);
            if (way.z > 1e-6f) t = Mathf.Min(t, (hz - from.z) / way.z);
            else if (way.z < -1e-6f) t = Mathf.Min(t, (-hz - from.z) / way.z);
            return t;
        }

        private void HideFloor(BattleViewer v, bool hide)
        {
            foreach (Renderer r in _floorHidden) if (r != null) r.enabled = true;
            _floorHidden.Clear();
            if (_plantsHidden) { Hacs.Viewer.Env.Plants.PlantField.Hidden = false; _plantsHidden = false; }
            if (!hide) return;
            // (a place the viewer draws itself (the field, Sarhu): its own land and plants give way to the stage's; its rail stays)
            string key = ShowcaseLooks.PlaceOf(v.Source);
            if (PlaceSpec.Drawn(key))
            {
                foreach (Renderer r in v.GetComponentsInChildren<Renderer>())
                    if (r.enabled && r.gameObject.name == "Land " + key) { r.enabled = false; _floorHidden.Add(r); }
                if (v.transform.parent != null)
                    foreach (Renderer r in v.transform.parent.GetComponentsInChildren<Renderer>())
                        if (r.enabled && r.gameObject.name == "Land " + key && !r.transform.IsChildOf(transform)) { r.enabled = false; _floorHidden.Add(r); }
                Hacs.Viewer.Env.Plants.PlantField.Hidden = true;
                _plantsHidden = true;
            }
            Transform arena = v.transform.Find("Arena");
            if (arena == null) return;
            // (next16: where the landscape's relief stands, the replay's far hills too (the open plains' ring of flattened domes, 12-48 m across, at the floor's
            // height): the land's own hills take their place, and the domes, sunk in or floating over the shaped ground, read as dark ellipses on Tumu's sand)
            bool relief = _stage?.Landscape != null && _stage.Landscape.Has(Places.PlaceLandscape.Piece.Relief);
            foreach (Transform child in arena)
            {
                bool flat = child.localScale.y <= 0.11f && child.localPosition.y <= 0.01f;
                bool hill = relief && child.localScale.x >= 8f && Mathf.Abs(child.localScale.x - child.localScale.z) < 0.01f && child.localPosition.y <= 0.01f;
                if ((flat || hill) && child.TryGetComponent(out Renderer r) && r.enabled) { r.enabled = false; _floorHidden.Add(r); }
            }
        }

        /// <summary>Read the kept values and, over them, <paramref name="over"/> (the live loop's look.json), and put them on: the profile, the wood, the look.</summary>
        public void Retune(string over = null)
        {
            Tune(over);
            if (!_begun) return;
            if (viewer != null && viewer.Source != null) StandPlace(viewer);
            ApplyLook();
        }

        // (the values alone, nothing stood by them yet)
        private void Tune(string over)
        {
            ShowcaseTuning.Clear();
            _over = over;
            _tunedFile = TuningFileFor(viewer != null ? ShowcaseLooks.PlaceOf(viewer.Source) : null);
            if (System.IO.File.Exists(_tunedFile)) ShowcaseTuning.Add(System.IO.File.ReadAllText(_tunedFile));
            ShowcaseTuning.Add(over);
            // (each time from the profile as the caller gave it and the wood's own defaults: a value left out of the file is no longer in force)
            _profileGiven ??= JsonUtility.ToJson(Profile);
            JsonUtility.FromJsonOverwrite(_profileGiven, Profile);
            ForestLook = new ForestLook();
            ShowcaseTuning.Apply("profile", Profile);
            ShowcaseProfile.SetFromCommandLine(Profile);   // (a player's -hacsSet over the kept file's values: a number tried on one build)
            ShowcaseKnobs.FromCommandLine();   // (next18: a player's -hacsKnob Type.Field=value: the looks' static numbers tried on one build)
            ShowcaseTuning.Apply("forest", ForestLook);
            ColosseumLook = new Hacs.Viewer.Showcase.Colosseum.ColosseumLook();
            ShowcaseTuning.Apply("colosseum", ColosseumLook);
            ShowcaseLooks.Tune = (look, spec) => { if (look == ShowcaseLooks.Mist || look == ShowcaseLooks.Dust) ShowcaseTuning.Apply("look", spec); };
        }

        /// <summary>
        /// (live1) The place stood again from its numbers now and its look put on (the live tuner, unity/Docs~/lead/live-tune.md: a knob the stage reads when it stands,
        /// the ground's colours, the grass, the weather's finish, tried without leaving Play).
        /// </summary>
        public void Restage()
        {
            _stageMade = "\u0001";
            Retune(_over);
        }

        private string _placeStood;

        /// <summary>
        /// Everything a place stands (camps, wood, amphitheatre, stage with its plants and dressing, the ring's crowd) for the fight now open: when the place is not the one
        /// last stood, what that one stood is taken down first (DW-STANDS: fights played one after another must not keep a place's dressing into the next), whichever
        /// way the fight opened (the same-place fast path, or the retune a different kept look file takes). A same-place open keeps what stands unless its numbers changed.
        /// </summary>
        private void StandPlace(BattleViewer v) => LoadSteps.Drain(PlaceSteps(v));

        private System.Collections.IEnumerator PlaceSteps(BattleViewer v)
        {
            string key = ShowcaseLooks.PlaceOf(v.Source);
            if (key != _placeStood) { TakeDownPlace(v); _placeStood = key; }
            long lap = LoadLap.Now;
            StandCamps(v);
            LoadLap.Add("stands: camps", lap);
            yield return "stands: camps";
            lap = LoadLap.Now;
            StandForest(v);
            LoadLap.Add("stands: forest", lap);
            yield return "stands: forest";
            lap = LoadLap.Now;
            StandColosseum(v);
            LoadLap.Add("stands: colosseum", lap);
            yield return "stands: colosseum";
            lap = LoadLap.Now;
            yield return StageSteps(v);
            lap = LoadLap.Add("stands: stage, all", lap);
            StandWorks(v);
            lap = LoadLap.Add("stands: works", lap);
            StandRingCrowd(v);
            LoadLap.Add("stands: ring crowd", lap);
            yield return "stands: works and ring crowd";
        }

        /// <summary>Stand the open fight's place as an open does (the dressing only, no look): the seam the EditMode test drives, a fight at a time.</summary>
        public void StandPlaceNow() { if (viewer != null && viewer.Source != null) StandPlace(viewer); }

        private void TakeDownPlace(BattleViewer v)
        {
            if (_camps != null) { Hacs.Viewer.Showcase.Camps.SengokuCamps.Destroy(_camps); _camps = null; _campWind = null; }
            _forest?.Destroy(); _forest = null; _forestMade = "";
            _colosseum?.Destroy(); _colosseum = null; _colosseumMade = "";
            _stage?.Dispose(); _stage = null; _stageMade = ""; _floorOn = null;
            HideFloor(v, false);
            _ringCrowd?.Dispose(); _ringCrowd = null; _ringMade = "";
            _works?.Dispose(); _works = null; _worksMade = "";
        }

        // (12-22: a battle card's works (Nagashino's palisade and stream) on a ground no stage draws; a stage stands them itself)
        private Places.PlaceWorksStand _works;
        private string _worksMade = "";
        private void StandWorks(BattleViewer v)
        {
            var arena = v.Source?.Arena;
            string card = Places.PlaceLookApplier.Level;
            bool want = StagePlaces && _stage == null && arena != null && Places.PlaceWorks.Draws(card);
            string made = want ? card + "|" + arena.HalfX + "|" + arena.HalfZ : "";
            if (made == _worksMade) return;
            _works?.Dispose(); _works = null;
            _worksMade = made;
            if (want) _works = Places.PlaceWorksStand.Stand(card, arena.Place, arena.HalfX, arena.HalfZ, (x, z) => GroundAt(new Vector3((float)x, 0f, (float)z)), transform);
        }

        /// <summary>Sekigahara's wood stood real (the profile's forest switch): built when the place opens or a value of it has changed, taken down for any other place.</summary>
        private void StandForest(BattleViewer v)
        {
            var arena = v.Source?.Arena;
            bool want = arena != null && arena.Place == "sengoku" && Profile.Forest && ShowcaseForest.Available;
            string made = want ? JsonUtility.ToJson(ForestLook) + "|" + arena.HalfX + "|" + arena.HalfZ + "|" + _clear.Count : "";
            if (made == _forestMade && (_forest != null) == want) return;
            _forest?.Destroy(); _forest = null;
            _forestMade = made;
            if (!want) return;
            Vector4 way = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.SunDir);
            _forest = new ShowcaseForest(transform, v, ForestLook, GroundAt, _clear, new Vector3(way.x, way.y, -way.z));
            Debug.Log("[showcase] the wood: " + _forest.Trees + " trees, " + _forest.Plants + " plants under them, " + _forest.Tufts + " tufts of grass, " + _forest.Triangles + " triangles (" + _forest.CostLine + ")");
        }

        // the live loop's grade.Component.parameter values: Volume overrides over every other volume of the showcase
        private void TuneGrade()
        {
            if (_tuneVolume == null)
            {
                var o = new GameObject("Showcase tuning") { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(transform, false);
                _tuneVolume = o.AddComponent<Volume>();
                _tuneVolume.isGlobal = true;
                _tuneVolume.priority = 30;
            }
            if (_tuneVolume.sharedProfile != null) DestroyImmediate(_tuneVolume.sharedProfile);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            _tuneVolume.sharedProfile = profile;
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase;
            foreach (var pair in ShowcaseTuning.Under("grade"))
            {
                string[] path = pair.Key.Split('.');
                Type type = path.Length == 2 ? typeof(Bloom).Assembly.GetType("UnityEngine.Rendering.Universal." + path[0], false, true) : null;
                System.Reflection.FieldInfo field = type?.GetField(path[1], any);
                if (field == null) { if (!ShowcaseTuning.Unknown.Contains("grade." + pair.Key)) ShowcaseTuning.Unknown.Add("grade." + pair.Key); continue; }
                if (!profile.TryGet(type, out VolumeComponent component)) component = profile.Add(type, false);
                var parameter = field.GetValue(component) as VolumeParameter;
                System.Reflection.PropertyInfo value = null;
                for (Type t = parameter?.GetType(); t != null && value == null; t = t.BaseType) value = t.GetProperty("value", any | System.Reflection.BindingFlags.DeclaredOnly);
                object converted = value != null ? ShowcaseTuning.Convert(pair.Value, value.PropertyType) : null;
                if (converted == null) { if (!ShowcaseTuning.Unknown.Contains("grade." + pair.Key)) ShowcaseTuning.Unknown.Add("grade." + pair.Key); continue; }
                value.SetValue(parameter, converted);
                parameter.overrideState = true;
            }
            // (L0: the kept file's grade is the root's, absolute over the others: a place that is not the root moves it as ApplyGrade moves the look's own)
            if (profile.TryGet(out ColorAdjustments tuned))
            {
                float exposure = tuned.postExposure.value, contrast = tuned.contrast.value, saturation = tuned.saturation.value;
                Color filter = tuned.colorFilter.value;
                Places.PlaceLookApplier.Grade(_look, Shown, ref exposure, ref contrast, ref saturation, ref filter);
                if (tuned.postExposure.overrideState) tuned.postExposure.value = exposure;
                if (tuned.contrast.overrideState) tuned.contrast.value = contrast;
                if (tuned.saturation.overrideState) tuned.saturation.value = saturation;
                if (tuned.colorFilter.overrideState) tuned.colorFilter.value = filter;
            }
        }

        private GameObject _camps;
        private string _campTint = "";
        private readonly System.Collections.Generic.Dictionary<Material, Color> _campOwn = new System.Collections.Generic.Dictionary<Material, Color>();
        // the camps' colours as the wood's light wants them (F4: the dyes times CampGain; F5: the bamboo weathered, Profile.Bamboo, and the cloth letting the light
        // behind it through, Profile.ClothThrough: a banner seen from its shaded side glows with its own dye, it does not go black)
        private void TintCamps()
        {
            if (_camps == null) return;
            string tint = Profile.CampGain + "|" + Profile.Bamboo + "|" + Profile.ClothThrough + "|" + Profile.CurtainGain;
            if (tint == _campTint) return;
            _campTint = tint;
            foreach (Renderer r in _camps.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_BaseColor")) continue;
                    if (!_campOwn.TryGetValue(m, out Color own)) _campOwn[m] = own = m.GetColor("_BaseColor");
                    bool cloth = m.name.Contains("curtain") || m.name.Contains("banner") || m.name.Contains("loops");
                    bool cane = m.name.Contains("bamboo");
                    Color by = cane ? Profile.Bamboo * Profile.CampGain : Color.white * Profile.CampGain;
                    // (slice V1: the cream curtain in the sun clipped to a blank white shape behind the men (LS7's banner still): its cloth is held under the men's highlights)
                    bool curtain = m.name.Contains("curtain");
                    if (curtain) by *= Profile.CurtainGain;
                    m.SetColor("_BaseColor", new Color(own.r * by.r, own.g * by.g, own.b * by.b, own.a));
                    if (cane) m.SetFloat("_Smoothness", 0.38f * Mathf.Clamp01(Profile.Bamboo.a));
                    if (cloth && m.HasProperty("_EmissionColor"))
                    {
                        float through = Profile.ClothThrough * (curtain ? Profile.CurtainGain : 1f);
                        m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
                        m.SetColor("_EmissionColor", new Color(through, through, through, 1f));
                        if (through > 0f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
        }
        private Hacs.Viewer.Showcase.Camps.CampWind _campWind;

        /// <summary>Sekigahara's camps (slice P1): stood round the sengoku's floor when that place opens, taken down for any other. Their cloth blows on the fight's clock.</summary>
        private void StandCamps(BattleViewer v)
        {
            if (_camps != null) { Hacs.Viewer.Showcase.Camps.SengokuCamps.Destroy(_camps); _camps = null; _campWind = null; }
            var arena = v.Source?.Arena;
            if (arena == null || arena.Place != "sengoku" || !Profile.Camps) return;
            // (12-22: a card of its own ground in the wood (Nagashino, Shiroyama: arena.camps false) has none of Sekigahara's curtains and palisades)
            if (Places.LevelWorks.For(Places.PlaceLookApplier.Level)?.Camps == false) return;
            _camps = Hacs.Viewer.Showcase.Camps.SengokuCamps.Stand(transform, arena.HalfX, arena.HalfZ, Resolve, 1f);
            _campWind = _camps != null ? _camps.GetComponent<Hacs.Viewer.Showcase.Camps.CampWind>() : null;
            if (_campWind != null) _campWind.Own = false;
            _campTint = ""; _campOwn.Clear();
            TintCamps();
        }

        private System.Collections.IEnumerator OpenedSteps(BattleViewer v)
        {
            if (_beginMs >= 0)
            {
                LoadLap.AddMs("showcase begun (at the scene's open, before the fight's)", _beginMs);
                LoadLap.AddMs("showcase begun: shaders and states warmed (FxWarm)", _warmMs);
                _beginMs = -1;
            }
            yield return ShowcaseSteps(v);
            LoadLap.Done ??= split => Debug.Log("[load] the viewer's load split " + split);
            LoadLap.FirstFrames(3);
        }

        private System.Collections.IEnumerator ShowcaseSteps(BattleViewer v)
        {
            long t = LoadLap.Now;
            // (C1: a place with its own kept look: its file read as it opens)
            bool other = TuningFileFor(ShowcaseLooks.PlaceOf(v.Source)) != _tunedFile;
            if (other) { Tune(_over); LoadLap.Add("showcase opened: place look retuned", t); yield return "the place's kept look read"; t = LoadLap.Now; }
            yield return PlaceSteps(v);
            LoadLap.Add("showcase opened: stands (camps, forest, colosseum, stage, ring crowd)", t);
            t = LoadLap.Now;
            ApplyLook();
            t = LoadLap.Add("showcase opened: look applied", t);
            _snapShot = true;
            PrepareImpacts(v);
            LoadLap.Add("showcase opened: impacts prepared", t);
            yield return "the look and the impacts";
        }

        /// <summary>
        /// Lane 5, round 5: a replay's impact effects made when it opens (behind the loading screen): the plan's events and the particle systems, which were the
        /// first frame's 13 to 18 ms. Also on a place whose kept look is read as it opens (the Colosseum: that path returned before it). Place keeps its lazy
        /// attach for a source this did not see.
        /// </summary>
        private void PrepareImpacts(BattleViewer v)
        {
            if (!ReplayImpacts || Live != null || Cut != null || v.Source == null || v.Source is LiveJsFrames) return;
            if (ImpactFx != null && ImpactFx.Plays(v.Source)) return;
            ImpactFx?.Destroy();
            ImpactFx = global::Hacs.Viewer.Showcase.Fx.ImpactFx.Attach(this, null);
            // (and each particle system's first step, which the first frame paid too)
            ImpactFx.Clear();
        }

        /// <summary>
        /// Put the look's sun, sky, ambient light, fog and post effects on: the viewer's own lighting for a place (the key spot, the rim, the page's sun and fog)
        /// is turned off, since the showcase lights the place as itself.
        /// </summary>
        public void ApplyLook()
        {
            if (viewer == null) return;
            _sunOverSkyOf = null;   // (the balance of the place as it stands now: a level on the same place is another weather)
            _ambientUpKey = -1f;
            PlaceHaze();
            ShowcaseLook l = LookHere(_lookHere0);
            foreach (Light other in FindObjectsByType<Light>()) if (other != sun) other.enabled = false;
            // (round 5: in the Night family the lamps are the key light and the moon a faint fill: the night look's moon is tuned for the open field's torches)
            bool electric = Shown != null && Places.PlaceLookApplier.Resolve(Shown)?.Family == Places.PlaceFamilies.Night;
            // (next19: and a weather's finish its lamps' share: the blue hour's warm pools on the snow)
            _stage?.Dressing?.LampsOn((electric ? NightLampGain : 1f) * (Places.PlaceLookApplier.WeatherLook(Shown)?.Lamps ?? 1f));
            sun.enabled = true;
            sun.type = LightType.Directional;
            sun.color = l.SunColour;
            sun.intensity = l.SunIntensity * Profile.SunGain * (electric ? NightMoonShare : 1f) * (OpenAir && Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook lit ? lit.SunGain * (Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName == "mist" ? lit.MistSun : 1f) : 1f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Mathf.Clamp01(l.ShadowStrength * Profile.ShadowDensity);
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.5f;
            sun.transform.rotation = Quaternion.Euler(l.SunElevation, l.SunAzimuth, 0f);
            // (L0: the cookie is the family's kind, put on where its stand's solids stand: the wood's canopy, the Colosseum's awning; known before the sun is aimed,
            // the balance (SunOverSky) reads what the sun comes through)
            Places.PlaceGoboKind cookie = Places.PlaceLookApplier.GoboFor(_look, Shown, _forest != null, _colosseum != null);
            _sunThrough = cookie == Places.PlaceGoboKind.Canopy ? (float)Places.PlaceLookResolver.CanopyMean(l.GoboLit, l.GoboShade) : 1f;
            _sunOverSkyOf = null;
            bool pageSun = Profile.PageSun && SunOverSky > 0;
            if ((l.SunFromAir || pageSun) && OpenAir)
            {
                // the open air's own sun (the place's day, EnvRig: uEnvSunDir in the JS's axes), the one the land's near map baked its shade and the trees' shadows for,
                // so that the cascades' shadows and the map's lie the same way
                Vector4 way = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.SunDir);
                if (way.y > 0.01f)
                {
                    var toward = new Vector3(way.x, way.y, -way.z).normalized;
                    // (12-21: and where the sun is the page's (pageSun) it stands where the page's does, the family's sun (PlaceLookResolver.SunFor) and lift not over it:
                    // Canton's stood at 58 degrees, the men's upright sides lit at cos 58 of it, their red coats a maroon under the page's grey sky)
                    if (l.SunLift != 0f && !pageSun)
                    {
                        float rise = Mathf.Clamp(Mathf.Asin(toward.y) * Mathf.Rad2Deg + l.SunLift, 2f, 85f) * Mathf.Deg2Rad;
                        var flat = new Vector3(toward.x, 0, toward.z).normalized;
                        toward = flat * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
                    }
                    sun.transform.rotation = Quaternion.LookRotation(-toward);
                }
            }
            _gobo ??= new ShowcaseGobo();
            if (cookie == Places.PlaceGoboKind.Awning) { sun.cookie = null; (_awning ??= new Hacs.Viewer.Showcase.Colosseum.ColosseumGobo()).Apply(sun, ColosseumLook); }
            else
            {
                _awning?.Destroy(); _awning = null;
                // (next18: in the open air with no cookie of its own, a weather's broken cloud is the sun's cookie: the clouds' shadows over the land, the shafts through the gaps)
                Places.PlaceWeatherLook skies = cookie == Places.PlaceGoboKind.None && OpenAir ? Places.PlaceLookApplier.WeatherLook(Shown) : null;
                if (skies != null && skies.CloudSize > 0f) _gobo.ApplyClouds(sun, skies.CloudSize, skies.CloudLit, skies.CloudShade, skies.CloudSoft, skies.CloudDrift, l.GoboSeed, skies.CloudBroad, skies.CloudOpen, skies.CloudOpenTurn);
                else _gobo.Apply(sun, cookie == Places.PlaceGoboKind.Canopy ? l.GoboSize : 0f, l.GoboLit, l.GoboShade, l.GoboSoft, l.GoboSeed, Vector2.zero, l.GoboHero);
            }
            _sunIntensity = sun.intensity;
            // (12-21: where the fill is balanced to the page's sky the sun is the page's sun too, its colour the place's under its weather, its luma the look's: the family's
            // golden-hour sun under the page's grey sky drew Tumu's grey steppe sepia once the blue fill that had cooled it was balanced away)
            if (pageSun && _pageSunTint.maxColorComponent > 1e-3f)
            {
                float luma = Luma(l.SunColour), own = Luma(_pageSunTint);
                if (own > 1e-4f) sun.color = new Color(_pageSunTint.r * luma / own, _pageSunTint.g * luma / own, _pageSunTint.b * luma / own, 1f);
            }
            // (and the dome, drawn in the page's units, put in the director's: the page's sky times the director's sun on the level over the page's, as the fill is
            // (Balanced). Unscaled, Canton's dark cumulus deck drew as a cream haze under the director's exposure)
            float domeGain = 1f;
            if (pageSun && _pageDirect > 1e-4)
                domeGain = Profile.DomeGain * _sunIntensity * Luma(sun.color) * Mathf.Max(0f, Mathf.Sin(Elevation(sun) * Mathf.Deg2Rad)) / (float)_pageDirect;
            Places.PlaceWeatherLook domeFinish = Places.PlaceLookApplier.WeatherLook(Shown);
            if (pageSun && domeFinish != null) domeGain *= domeFinish.Dome;
            // (final, the shared hours: at an asked hour the sky held to its tuned day's, a photographed one dimmed as the page's own is: PlaceHours.LightOf)
            if (pageSun && Places.PlaceLookApplier.Resolve(Shown) is Places.ResolvedLook hourOf)
                domeGain *= (float)(domeFinish != null && !string.IsNullOrEmpty(domeFinish.SkyMapPath) ? hourOf.Hour.Dome + (hourOf.Hour.Map - hourOf.Hour.Dome) * Mathf.Clamp01(domeFinish.SkyMapShare) : hourOf.Hour.Dome);
            Shader.SetGlobalFloat(DomeGainId, domeGain);
            _domeGain = domeGain;
            RenderSettings.sun = sun;

            // (F2: the sky's fill on the shade, the profile's: the A/B found the showcase's shade near black where the page's reads.
            // F3: the look's three colours until the fight's probe has given its own: ApplyAmbient)
            _ambientHave = false;
            ApplyAmbient();
            // (12-20: the men's fog only where they are hazed as the page hazes them, a battle card's mist (PlaceLookApplier.MensFog); the player's builds had stripped it
            // everywhere until the scene kept the exponential-squared variants, so every place under its own day was tuned without it)
            RenderSettings.fog = Places.PlaceLookApplier.MensFog(_look, Shown);
            // (12-21, next16: exponential, its density from the page's exponential-squared one each frame by the eye's height: FogNow)
            RenderSettings.fogMode = FogMode.Exponential;
            // (and the men's fog is the dome's horizon in the director's light: the family's cream fog over Canton's distant ridges drew a white wall under its dark sky)
            RenderSettings.fogColor = domeFinish != null && domeFinish.NightFog != 0 ? FogOr(domeFinish, l.FogColour) : domeGain != 1f ? (_pageHorizon * domeGain).gamma : l.FogColour;
            RenderSettings.fogDensity = l.FogDensity;
            // (lane 5: the place's rain or snow, its fog thickened by it, and the smoke's drift in its wind and colour in its light)
            if (_weather != null)
            {
                global::Hacs.Viewer.Showcase.Fx.WeatherPlan weather = global::Hacs.Viewer.Showcase.Fx.WeatherFx.PlanFor(Shown);
                _weather.Set(weather);
                // (12-25: the one weather's storm: a place under the asked "storm" (the rainstorm) has its course, seeded)
                _flashOn = false;
                Places.StormCourse.Soften = CameraPrefs.Flash();   // (the Settings screen's choice: soft is a glow in the cloud)
                _storm = StormOn && OpenAir && Shown != null && Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName == "rainstorm"
                    ? new Places.StormCourse(StormSeed != 0 ? StormSeed : StormSeedOf(Shown), StormLength, StormLeast) : null;
                // (the men's wetness starts again with the weather: opened as that weather leaves them)
                _wet?.Clear();
                // (next17: not where the men are hazed as the page hazes them (PlaceLookResolver.HazedAsThePage): that density is the page's own for the weather's
                // visibility, the rain's or snow's thickening in it already; times the fall's gain again, Sanyuanli's rain stood at 0.011 against the page's 0.0061 and
                // its high view was a grey wall where the page's shows the field, the paddies and the village)
                if (!Places.PlaceLookResolver.HazedAsThePage(Shown != null ? Places.PlaceLookApplier.Resolve(Shown) : null)) RenderSettings.fogDensity = l.FogDensity * weather.FogGain;
                if (_hits != null)
                {
                    // (the landed blow's spray and snow: the place's wet and snow, or the weather's fall)
                    var data = Shown != null ? Places.PlaceLookApplier.Resolve(Shown)?.Data : null;
                    _hits.Wet = Mathf.Max(data != null ? (float)data.Wet : 0f, weather.Fall == global::Hacs.Viewer.Showcase.Fx.FallKind.Rain ? weather.Share : 0f);
                    _hits.Snow = Mathf.Max(data != null ? (float)data.Snow : 0f, weather.Fall == global::Hacs.Viewer.Showcase.Fx.FallKind.Snow ? weather.Share : 0f);
                    if (_dust != null) _hits.DustTone = _dust.Lit;
                }
            }
            // (next18: under the page's own sky the land is hazed as the page hazes it, its visibility's haze (WebFog) times PageSkyHaze: the meadow's far hills, ridge
            // behind ridge into the blue-grey, where the fog was off and they stood a saturated green to the horizon)
            // (and under any open sky where the fog is off, at LandHaze: the plain's far ridges, the page's land since next18, stood sharp and near without it)
            Places.PlaceWeatherLook weatherLook = Places.PlaceLookApplier.WeatherLook(Shown);
            bool underPage = weatherLook != null;
            float hazeShare = underPage ? weatherLook.Haze : Places.PlaceLookApplier.LandHaze;
            // (live3: a finish with its own aerial perspective hazes the land itself (ShowcaseAerial): no fog on it)
            // (live5: or the shared ground kit's, where the place has no finish)
            Places.PlaceWeatherLook kit = OpenAir ? Places.PlaceLookApplier.GroundKit(Shown) : null;
            bool aerial = OpenAir && kit != null && kit.Aerial > 0f && _aerial != null && _aerial.Ready && !ShowcaseAerial.Off;
            if (!RenderSettings.fog && OpenAir && hazeShare > 0f && Shown != null && !aerial)
            {
                Places.ResolvedLook haze = Places.PlaceLookApplier.Resolve(Shown);
                if (haze?.Data != null && haze.Data.Visibility > 0)
                {
                    RenderSettings.fog = true;
                    if (underPage && _pageRing.maxColorComponent > 1e-4f) RenderSettings.fogColor = (_pageRing * domeGain * weatherLook.HazeLight).gamma;
                    RenderSettings.fogDensity = (float)Places.PlaceLookResolver.WebFog(haze.Data.Visibility) * Mathf.Sqrt(hazeShare);
                }
            }
            // (12-25, Sarhu's and Canton's clear nights: the far hills a light-blue band with a hard top, the first thing on the horizon. The fog's colour by night was
            // still the page's horizon ring times the dome's gain, while the dome drawn is the finish's own night sky (NightZenith to NightHorizon times NightSky): land
            // far enough to be all fog stood in a colour the sky over it never has, brighter by the place's exposure key. The night's fog is the night sky's own horizon)
            if (NightFogOfSky && OpenAir && NightNow && weatherLook != null && weatherLook.NightFog == 0 && weatherLook.NightSky > 0f && weatherLook.NightHorizon != 0)
                RenderSettings.fogColor = (Places.PlaceGround.Hex(weatherLook.NightHorizon).linear * (weatherLook.NightSky * NightFogGain)).gamma;
            // (next20: the weather's haze in its own colour (the dust's warm air, the plain's blue-grey distance, the blue hour's), and its dome's: the warmth off the frame)
            if (weatherLook != null && OpenAir)
            {
                Color fog = RenderSettings.fogColor.linear;
                weatherLook.HazeColour(ref fog.r, ref fog.g, ref fog.b);
                RenderSettings.fogColor = new Color(fog.r, fog.g, fog.b, 1f).gamma;
            }
            // (final, the canal town: the fog on the men and the staged houses at the finish's share, and in the dome's horizon colour where it asks: the field
            // family's cream fog at its full density stood a pale wall over the town's fields with a hard line under the grey sky)
            if (weatherLook != null && OpenAir && RenderSettings.fog)
            {
                if (Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName != "mist") RenderSettings.fogDensity *= weatherLook.OwnFogShare;
                if (weatherLook.HorizonFog && _pageHorizon.maxColorComponent > 1e-4f)
                {
                    Color fog = _pageHorizon * domeGain;
                    weatherLook.HazeColour(ref fog.r, ref fog.g, ref fog.b);
                    RenderSettings.fogColor = new Color(fog.r, fog.g, fog.b, 1f).gamma;
                }
            }
            SetSkyFinish(weatherLook != null && OpenAir ? weatherLook : null, kit);
            SetSkyMap(weatherLook != null && OpenAir ? weatherLook : null, sun, _gobo != null ? _gobo.CloudGround(sun) : Vector2.zero);
            // (round 2: the sun's beams under the break, in the world, where the finish asks for them)
            (_beams ??= new ShowcaseBeams()).Apply(transform, sun, weatherLook != null && OpenAir ? weatherLook.Beams : 0f, weatherLook != null ? weatherLook.BeamCount : 0, Vector3.zero, 7);
            _fogSquared = RenderSettings.fogDensity;
            {
                Places.ResolvedLook resolved = Shown != null ? Places.PlaceLookApplier.Resolve(Shown) : null;
                _fogHazeHeight = resolved?.Data != null && resolved.Data.HazeHeight > 0 ? resolved.Data.HazeHeight : 0;
                FogNow(viewer != null && viewer.ViewCamera != null ? viewer.ViewCamera.transform.position.y : 0f);
            }
            if (_smoke != null)
            {
                Hacs.Viewer.Env.EnvWind wind = Shown != null ? Places.PlaceLookApplier.Resolve(Shown)?.Data?.Wind : null;
                _smoke.SetAir(global::Hacs.Viewer.Showcase.Fx.SmokeRules.Drift(wind != null ? wind.X : 0.6, wind != null ? wind.Z : 0.3, wind != null ? wind.Speed : 0.6), SmokeLight());
            }
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;

            if (_look < skyboxes.Length && skyboxes[_look] != null) RenderSettings.skybox = skyboxes[_look];
            if (_forest != null && _forest.Sky != null) { _forest.Retune(ForestLook); RenderSettings.skybox = _forest.Sky; }
            if (_colosseum != null) { _colosseum.Retune(ColosseumLook); if (_colosseum.Sky != null) RenderSettings.skybox = _colosseum.Sky; }
            // (L0: one sky for every place, made from its family's numbers (the kept file's at the root): the HDRI on Skybox/Panoramic, Unity's procedural sky, the mist's)
            if (Places.PlaceLookApplier.SkyFor(_look, Shown, l, Places.PlaceLookApplier.SkyNumbers(Shown, ForestLook, ColosseumLook)) is Material one) RenderSettings.skybox = one;
            // (live1: a night finish's own sky where the page's dome is not drawn (a place under its own night: the Edo mansion): Unity's procedural sky after sunset
            // drew a yellow-green band at the horizon under a black zenith. The blue hour's gradient from its horizon's colour to its zenith's, the mist's sky's shader)
            if (weatherLook != null && OpenAir && weatherLook.NightZenith != 0 && !DomeSky && Shader.Find("Hacs/Showcase/MistSky") is Shader nightShader)
            {
                if (_nightSky == null) _nightSky = new Material(nightShader) { hideFlags = HideFlags.DontSave };
                Color z = Places.PlaceGround.Hex(weatherLook.NightZenith).linear * weatherLook.NightSky, h = Places.PlaceGround.Hex(weatherLook.NightHorizon).linear * weatherLook.NightSky;
                _nightSky.SetVector("_HacsSkyZenith", new Vector4(z.r, z.g, z.b, 1f));
                _nightSky.SetVector("_HacsSkyHorizon", new Vector4(h.r, h.g, h.b, 1f));
                _nightSky.SetVector("_HacsSkyGlow", new Vector4(0f, 0f, 0f, 8f));
                _nightSky.SetVector("_HacsSkySunDir", new Vector4(0f, 1f, 0f, 0.12f));
                RenderSettings.skybox = _nightSky;
            }
            // (F3: the mist's sky reads its light from these: the camera's sky and the probe's are one)
            Vector3 toSun = -sun.transform.forward;
            Shader.SetGlobalVector("_HacsSkyZenith", l.SkyZenith);
            Shader.SetGlobalVector("_HacsSkyHorizon", l.SkyHorizon);
            Shader.SetGlobalVector("_HacsSkyGlow", new Vector4(l.SkyGlow.r, l.SkyGlow.g, l.SkyGlow.b, Mathf.Max(1f, l.SkyGlowTight)));
            Shader.SetGlobalVector("_HacsSkySunDir", new Vector4(toSun.x, toSun.y, toSun.z, l.SkyCloud));
            // (the land's airlight is the dome's sky too: the far ridges in the page's units drew as a cream wall under the director's exposure)
            Shader.SetGlobalVector(AirCoolId, AirCoolNow());
            Color airTone = Color.Lerp(Color.white, l.AirTone, l.AirTone.a) * domeGain;
            Shader.SetGlobalVector("_HacsAirTone", domeGain != 1f ? new Vector4(airTone.r, airTone.g, airTone.b, 1f) : (Vector4)l.AirTone);
            _ambientHave = false;
            _probeAge = 1 << 20; _probeTaken = false; _probeWait = 0; _probeAgain = false; _probeRetries = 0;
            // (under a closed sky the rig's dome is the sky, not the family's: see UnderLid; under a battle's weather in the open air too: see DomeSky)
            viewer.ViewCamera.clearFlags = DomeSky ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            viewer.ViewCamera.backgroundColor = FogOr(domeFinish, l.FogColour);

            if (lookVolume != null) lookVolume.sharedProfile = LookProfile(_look);
            ApplyProfile();
            if (probe != null)
            {
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.enabled = true;   // (a blown take on the place before may have switched it off; this take must draw)
                SkyOfProbe();
                ProbeTarget(true);
                probe.RenderProbe();
                _probeDue = 2;
            }
        }

        // ---- the fight's probe (F3): the steel's mirror and the ambient light, taken where the men stand

        private int _probeAge = 1 << 20, _probeRead = -1;
        private Vector3 _probeAt;
        private bool _ambientHave;
        private SphericalHarmonicsL2 _ambient, _ambientWant;
        private readonly Color[][] _probeFaces = new Color[6][];
        private int _probeFacesIn, _probeTake;
        /// <summary>The captures and the clip wait for the probe's picture (so a frame's light does not depend on when the GPU answered); a playing scene does not.</summary>
        public bool ProbeSync;
        /// <summary>The ambient light the probe last gave, looking up, down and toward the sun (for the reports and the tests).</summary>
        public (Color up, Color down, Color sunward) AmbientSeen { get; private set; }

        /// <summary>
        /// Stand the reflection probe at the fight (above the men's heads, so they are small in it), take it again every <see cref="ShowcaseProfile.ProbeEvery"/> frames or
        /// when the fight has moved 2 m, and make its picture the ambient light: the nine spherical harmonics of its cube, as a light probe is, eased in.
        /// </summary>
        public const float LiveProbeMove = 6f;
        /// <summary>How high over the ground at the fight the probe stands: 2.5 m, over the men's heads. A place whose men walk under roofs sets more and puts 2.5 back
        /// (The Last Night: taken in a room, the whole picture's fill was the room's).</summary>
        public static float ProbeOver = 2.5f;
        /// <summary>(12-26, The Last Night) The man the probe follows (-1, every place's: the middle of all the men). A story's player among patrols far off: the middle
        /// of them all wandered with the patrols, and the fill of the room he stood in changed by itself some fifteen seconds in.</summary>
        public static int ProbeMan = -1;
        private int _probeId, _probeWait;
        private bool _probeTaken;
        private float _probeTime;

        /// <summary>Slice V2: a time-sliced take of the reflection probe is in hand (a face a frame), and how many have been started in this bout: the proof's long frames name them.</summary>
        public bool ProbeTaking => _probeWait > 0;
        public int ProbeTakes { get; private set; }
        /// <summary>The shot the live watch is on, and the fight second it was taken at.</summary>
        public string ShotNow => _shot + (_ended ? " (the end)" : "");

        private void FollowProbe(Vector3 centre)
        {
            if (probe == null) return;
            if (!Profile.Probes)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                if (_ambientHave) { _ambientHave = false; ApplyAmbient(); }
                return;
            }
            _probeAge++;
            var want = new Vector3(centre.x, GroundAt(centre) + ProbeOver, centre.z);
            // (slice V1, 60 fps: the six faces of the wood taken in one frame cost 110 to 140 ms, every 45 frames: the live game's long frame every 0.9 s (LS7's p99 of 112 ms).
            // A game played or watched live takes the probe when the bout opens (under the loading cover), then only when the fight has moved LiveProbeMove from where it
            // was taken (the wood's light does not change with the clock), and then a face a frame (URP's time slicing: each face is still a frame of 26 to 37 ms, the
            // wood drawn once more with its shadow cascades), its picture read when the last face is in. The captures and the clip (ProbeSync) take it whole, as before.)
            // (slice V2: a watched bout does not start a retake on its close shot, held while the men are meeting: the take of V1 that began as they closed ran its faces (each the
            // wood drawn once more, 25 to 33 ms) into the knockout's slow motion. It waits for the shot alongside.)
            bool sliced = Live != null && !ProbeSync && _probeTaken;
            // (round 15: a take left out is taken again at once, _probeAgain, a few times a place: HarmonicsOf)
            bool due = (_probeAgain && _probeWait == 0) || (sliced
                ? _probeWait == 0 && !Live.MomentPlaying && (Live.Played || _shot != ShotKind.LowClose) && (want - _probeAt).sqrMagnitude > LiveProbeMove * LiveProbeMove
                : _probeAge >= Mathf.Max(4f, Profile.ProbeEvery) || (want - _probeAt).sqrMagnitude > 4f);
            if (due)
            {
                probe.enabled = true;   // (a blown take switched it off: HarmonicsOf)
                probe.transform.position = want;
                _probeAt = want;
                probe.intensity = Profile.Reflection;
                SkyOfProbe();
                probe.timeSlicingMode = sliced ? ReflectionProbeTimeSlicingMode.IndividualFaces : ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                // (a new place's first take starts from black, not from the last place's picture, which its ground would mirror into it: on the iPhone target the
                // sweep's edoMansion, taken after cajamarca, went NaN whole where taken alone it was sound)
                if (_probePlace != Shown) _probeRetries = 0;
                ProbeTarget(_probePlace != Shown);
                _probePlace = Shown;
                _probeAgain = false;
                _probeId = probe.RenderProbe();
                ProbeTakes++;
                _probeAge = 0;
                _probeTime = Time.unscaledTime;
                _probeTaken = true;
                if (sliced) _probeWait = 1; else _probeRead = 2;
            }
            if (_probeWait > 0 && probe.IsFinishedRendering(_probeId)) { _probeWait = 0; _probeRead = 1; }
            if (_probeRead > 0 && --_probeRead == 0)
            {
                // (the men, their kit and the plants are drawn instanced, Graphics.DrawMeshInstanced, and an instanced draw is given no reflection probe of its own:
                // it mirrored the scene's default, the bare sky, from every side and from below, which lit the plate flat white. The fight's probe is that default now.)
                // (the take becomes the steel's mirror once its picture is read and found sound, HarmonicsOf)
                ReadProbe();
            }
            if (_ambientHave)
            {
                // (eased: a take that differs, a man having stepped into a shaft, does not step the light)
                float ease = ProbeSync ? 1f : 0.08f;
                for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) _ambient[c, k] = Mathf.Lerp(_ambient[c, k], _ambientWant[c, k], ease);
                ApplyAmbient();
            }
        }

        // (live1: the weather's finish's share of the sky's fill in the open air: the storm's break, its sunlit land against a dark shade)
        /// <summary>(to tune live) Knobs over a place's night: its floor's moon (PlaceDress.NightFloorMoon), its sky's fill (PlaceDress.NightFill), and the land's
        /// aerial light at a night whose finish is a day's (<see cref="NightAerial"/>: the far hills stood as a light-blue band at Sarhu and Canton).</summary>
        public static float NightFloorKnob = 1f, NightFillKnob = 1f, NightAerial = 1f, NightFogGain = 1f;
        /// <summary>A night's fog in its own sky's horizon colour (off: the page's ring, as before 12-25). NOT SEEN YET; the Edo mansion's night to be checked with it.</summary>
        public static bool NightFogOfSky = true;
        /// <summary>(12-26, The Last Night) By night the most light the open sky and the haze looked through may have, in the sky's own units before the exposure
        /// (HacsSkyEnv.shader uHacsNightMost): 0, every place's, no cap. A closed night with a strong light low in it sets one, so that no hole in its cloud stands white.</summary>
        public static float NightSkyMost = 0f;
        /// <summary>(12-26, The Last Night; UNSEEN) Under that cap: the share of it kept overhead (0, every place's: all), the height (sine) that share is reached by, and
        /// the share of the clouds' colour near the horizon taken from the night's low hue (HacsSkyEnv.shader uHacsNightFall): a town burning under its own smoke.</summary>
        public static float NightSkyOver = 0f, NightSkyOverAt = 0.64f, NightCloudLow = 0f;
        /// <summary>(12-25, the coordinator: the camera stood in the wood's edge at Agincourt's end, half the picture dark leaf; Pavia's hedge the same) Plants at
        /// the lens fade out, soft and dithered (Forest.shader NearCut: trees, bushes, large leaves, at every place; their shadows stay): gone under LeafNear m
        /// of the eye's depth, whole from LeafNearOver m beyond it, so from 2.5 m. The old way: -hacsKnob ShowcaseDirector.LeafNear=0,ShowcaseDirector.LeafNearOver=0.
        /// Seen once at 1 to 1.5 m from inside Pavia's hedge (pale ghosts of the leaves in the fade's band, the lens not cleared); at these values UNSEEN.</summary>
        public static float LeafNear = 2.5f, LeafNearOver = 0.3f;   // (seen live 12-25 evening at Pavia, the lens 1 m before the hedge: 1.5 and 1 left it a dark wall with dotted leaves on top; 2.5 and 0.3 opened it and the men behind stood in the picture)
        /// <summary>(12-25, The Last Night: a blown white disc behind the cloud in its burnt night's west) By night the share of the light's glare in the sky and of
        /// the clouds' lining toward it that is taken away (HacsSkyEnv.shader uHacsSkyGlareOff): 0, every place's, all of it kept; 1, none. A place's own night
        /// sets it and puts 0 back when it goes. The moon's disc and the stars are not touched by it (the moon's own values are), nor is any day.</summary>
        public static float NightGlareOff = 0f;
        private bool NightNow => Shown != null && (Places.PlaceLookApplier.Resolve(Shown)?.Data?.Night ?? false);
        private float NightFill => NightNow ? Places.PlaceDress.For(Shown).NightFill * NightFillKnob : 1f;
        private float FinishFill => OpenAir && Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook f ? f.FillGain * NightFill * (Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName == "mist" ? f.MistFill : 1f) : 1f;

        private void ApplyAmbient()
        {
            ShowcaseLook l = LookHere(_lookHere1);
            if (!_ambientHave || !Profile.Probes)
            {
                // (the look's three colours made into Unity's own nine harmonics of them (Trilight's), then given outright (AmbientMode.Custom), cleared first: on the
                // iPhone target URP's Terrain/Lit was not lit by Trilight's harmonics but by a stale flat green-white (the same with the three set black), so the
                // snow of edoMansion drew grey-white, 9% brighter than on the Mac with the probe off; and harmonics given equal to those Unity already holds are not
                // sent on, hence the clear between. The Mac draws as before)
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = l.AmbientSky * Profile.AmbientFill;
                RenderSettings.ambientEquatorColor = l.AmbientEquator * Profile.AmbientFill;
                RenderSettings.ambientGroundColor = l.AmbientGround * Profile.AmbientFill;
                SphericalHarmonicsL2 trilight = RenderSettings.ambientProbe;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
                RenderSettings.ambientProbe = new SphericalHarmonicsL2();
                RenderSettings.ambientProbe = trilight;
                ApplyFigureFill();
                return;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientProbe = _ambient * (Profile.AmbientFill * FinishFill);
            ApplyFigureFill();
            _smoke?.SetLight(SmokeLight());
        }

        private static readonly Vector3[] _figureWays = { Vector3.up, Vector3.down };
        private readonly Color[] _figureSeen = new Color[2];

        /// <summary>The figures' fill over the place's (_HacsFigureFillMore): the finish's own. Set with the profile and whenever the probe in force changes.</summary>
        private void ApplyFigureFill()
        {
            // (final, all scenes: the men's fill measured, for the proof's look line. Tried: the figures' fill raised wherever a shaded upright face had under 1 to
            // 4.5 of the sun. Measured in the player it was short nowhere the men were cut-outs (the desert's fill 0.18 up and 0.17 down against a sun of 0.58,
            // Sekigahara's 0.52 and 0.91 against 2.57, Pyongyang's 0.73 and 1.35 against 0.87): the cause was the paint, not the light, and the raise is not kept)
            RenderSettings.ambientProbe.Evaluate(_figureWays, _figureSeen);
            float asked = OpenAir && Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook figures ? Mathf.Max(1f, figures.FigureFill) : 1f;
            Shader.SetGlobalFloat("_HacsFigureFillMore", asked - 1f);
        }

        private static readonly Vector3[] _smokeWays = { Vector3.up, Vector3.down, new Vector3(0.7071f, 0f, 0.7071f), new Vector3(-0.7071f, 0f, -0.7071f) };
        private readonly Color[] _smokeSeen = new Color[4];

        /// <summary>
        /// The gun smoke's colour in the light the director has put on (SmokeRules.Light, as the page lights a puff): the ambient as the men take it (the probe's, else the
        /// look's three colours) all round the puff (from above, below and the sides), and the sun through its cookie.
        /// </summary>
        private Color SmokeLight()
        {
            RenderSettings.ambientProbe.Evaluate(_smokeWays, _smokeSeen);
            Color round = (_smokeSeen[0] + _smokeSeen[1] + _smokeSeen[2] + _smokeSeen[3]) * 0.25f;
            return sun != null && sun.enabled
                ? global::Hacs.Viewer.Showcase.Fx.SmokeRules.Light(round, sun.color, sun.intensity * _sunThrough)
                : global::Hacs.Viewer.Showcase.Fx.SmokeRules.Light(round, Color.black, 0f);
        }

        private RenderTexture _probeTarget;
        private string _probePlace;

        /// <summary>
        /// The probe's picture as a cube of our own, half floats on every target, cleared to black when made (and when <paramref name="clear"/>). Left to Unity, the
        /// picture was B10G11R11 on the iPhone target (half floats on the Mac) and its first contents undefined: the probe's first take is drawn while the probe is
        /// itself the mirror of what it draws (the ground blends it), so on the iPhone target edoMansion's snow mirrored that undefined picture into its own take,
        /// the whole lower half of the cube at the format's top in green (65024), the take left out as blown and the place kept the ambient without it (32% brighter
        /// than the Mac); and the blown picture, still mirrored at intensity 0 (infinite times 0), blew the next places' takes in turn.
        /// </summary>
        private void ProbeTarget(bool clear)
        {
            if (probe == null) return;
            int size = Mathf.Max(16, probe.resolution);
            if (_probeTarget == null || _probeTarget.width != size)
            {
                if (_probeTarget != null) { _probeTarget.Release(); DestroyImmediate(_probeTarget); }
                _probeTarget = new RenderTexture(size, size, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Showcase probe", hideFlags = HideFlags.DontSave, dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false,
                };
                _probeTarget.Create();
                clear = true;
            }
            if (clear)
            {
                RenderTexture was = RenderTexture.active;
                for (int mip = 0; mip < _probeTarget.mipmapCount; mip++)
                    for (int face = 0; face < 6; face++)
                    {
                        Graphics.SetRenderTarget(_probeTarget, mip, (CubemapFace)face);
                        GL.Clear(true, true, Color.clear);
                    }
                RenderTexture.active = was;
            }
            if (probe.realtimeTexture != _probeTarget) probe.realtimeTexture = _probeTarget;
        }

        private float _probeFar = -1f;
        private ReflectionProbeClearFlags _probeClear;

        /// <summary>The probe's far plane past the open air's sky dome (EnvRig: a sphere of this radius round the view camera, drawn first and under all else).</summary>
        public const float DomeReach = 1000f;

        /// <summary>The open air's lid (EnvAir.LidOf) from which the sky is closed: past half, a cloud cover of 0.85 (overcast, rain, snow) or a wet gloom (showers, the canal town's mist and rain).</summary>
        public const double LidFrom = 0.5;

        /// <summary>
        /// A place under a closed sky (the place's weather's lid at <see cref="LidFrom"/> or more: its cloud cover, or a wet gloom). The family's sky is its root's clear day (the field's golden
        /// hour, the procedural sky's blue): under a lid of cloud it is not the sky. There the rig's dome is (EnvRig: the place's day under its weather, its clouds and
        /// its grey lid): the view does not draw the family's skybox over it, and the probe takes its light from it (<see cref="SkyOfProbe"/>). A staged place (no dome:
        /// the canal town's rain) is cleared to its air's colour, greyed under the lid (PlaceLookApplier.Overcast), so its sky is the cloud's grey and its fill too.
        /// A clear or broken sky keeps the family's.
        /// </summary>
        public bool UnderLid => Shown != null && (Places.PlaceLookApplier.Resolve(Shown)?.Data?.Lid ?? 0) >= LidFrom;

        /// <summary>
        /// (12-21) The open air's dome is the sky the view and the probe see: under a closed sky (<see cref="UnderLid"/>), and wherever the open air stands under a weather
        /// brought to the place (a battle card's, a custom battle's pick: ResolvedLook.Brought). The family's skybox is its root's own day: Canton, fought under the
        /// page's clear weather over the Pearl River's building cumulus (cover 0.38, a sheet that leaves little blue), drew the field's clear golden-hour gradient
        /// where the page draws a dark, heavy sky; the dome is the page's sky (sky.js), its cloud and its light the place's under that weather.
        /// </summary>
        public bool DomeSky => UnderLid || (Profile.DomeSky && Shown != null && OpenAir && (Places.PlaceLookApplier.Resolve(Shown)?.PageSky ?? false));

        /// <summary>
        /// The probe sees the sky the view sees. Under a closed sky that is the rig's dome (<see cref="UnderLid"/>): the probe's far plane (600 m) cut the dome (1000 m)
        /// away and its clear drew the family's procedural sky in its place, the root's clear blue whatever the weather: Agincourt's overcast was lit by a blue fill
        /// (0.26, 0.35, 0.66 up), its field slate blue. Under the lid the probe now reaches past the dome and clears to the view's colour, the skybox not drawn over
        /// it (the fill up grey, 0.98, 1.01, 1.06); elsewhere it is as it was.
        /// </summary>
        // (12-25) A night's own fog and far colour where its finish has one (PlaceWeatherLook.NightFog), else the look's.
        private static Color FogOr(Places.PlaceWeatherLook finish, Color day) => finish == null || finish.NightFog == 0 ? day : new Color(((finish.NightFog >> 16) & 255) / 255f, ((finish.NightFog >> 8) & 255) / 255f, (finish.NightFog & 255) / 255f, 1f);

        private void SkyOfProbe()
        {
            if (_probeFar < 0f) { _probeFar = probe.farClipPlane; _probeClear = probe.clearFlags; }
            Camera view = viewer != null ? viewer.ViewCamera : null;
            // (12-21: the dome is in the page's units; the probe takes it where its fill is balanced to the sun (SunOverSky) or under a lid. Under the wood's canopy the
            // probe keeps the family's sky: Shiroyama's dome-lit probe filled the wood's shade three times over)
            if ((UnderLid || DomeSky && SunOverSky > 0) && view != null)
            {
                probe.farClipPlane = Mathf.Max(_probeFar, DomeReach * 1.25f);
                probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = view.backgroundColor;
            }
            else
            {
                probe.farClipPlane = _probeFar;
                probe.clearFlags = _probeClear;
            }
        }

        private void ReadProbe()
        {
            Texture cube = probe.realtimeTexture;
            if (cube == null) return;
            // a small level of the cube is enough for nine harmonics (16 texels a side)
            int level = 0, size = cube.width;
            while (size > 16 && level < cube.mipmapCount - 1) { level++; size >>= 1; }
            int take = ++_probeTake, side = size;
            _probeFacesIn = 0;
            for (int f = 0; f < 6; f++)
            {
                int face = f;
                AsyncGPUReadback.Request(cube, level, 0, side, 0, side, face, 1, TextureFormat.RGBAFloat, request =>
                {
                    // (the read comes back a frame or more later: the director or its probe may be gone with the scene by then, leaving to the menu)
                    if (request.hasError || take != _probeTake || this == null || probe == null) return;
                    var data = request.GetData<Color>();
                    if (_probeFaces[face] == null || _probeFaces[face].Length != data.Length) _probeFaces[face] = new Color[data.Length];
                    data.CopyTo(_probeFaces[face]);
                    if (++_probeFacesIn == 6) HarmonicsOf(side);
                });
            }
            if (ProbeSync) AsyncGPUReadback.WaitAllRequests();
        }

        /// <summary>The way a texel of a cube's face looks (Unity's cube: +X, -X, +Y, -Y, +Z, -Z; u to the right and v down the face's picture, each -1 to 1).</summary>
        public static Vector3 CubeWay(int face, float u, float v)
        {
            switch (face)
            {
                case 0: return new Vector3(1, -v, -u);
                case 1: return new Vector3(-1, -v, u);
                case 2: return new Vector3(u, 1, v);
                case 3: return new Vector3(u, -1, -v);
                case 4: return new Vector3(u, -v, 1);
                default: return new Vector3(-u, -v, -1);
            }
        }

        /// <summary>A take whose texels' mean passes this is blown out (a clear noon sky's mean is near 1; the sun's disc is a few texels) and is left out.</summary>
        public const float ProbeBlownMean = 64f;
        /// <summary>The retakes a place is given at once after a take left out (then the usual schedule).</summary>
        public const int ProbeRetries = 3;
        private int _probeRetries;
        private bool _probeAgain;
        /// <summary>The takes left out as blown out.</summary>
        public int ProbeBlown { get; private set; }
        /// <summary>The last take's texels: their mean and brightest (the largest channel), and the probe's format (the reports).</summary>
        public (float mean, float brightest, string format) ProbeTexels { get; private set; }
        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        private int _probeBadTexels;
        /// <summary>The texels the probe's takes have given as not a number or infinite (left out of the ambient).</summary>
        public int ProbeBadTexels => _probeBadTexels;

        // the cube's light as nine harmonics: each texel a far light of its radiance x its solid angle (over pi: Unity's harmonics give irradiance over pi)
        private void HarmonicsOf(int side)
        {
            var sh = new SphericalHarmonicsL2();
            float sum = 0f, brightest = 0f; int n = 0;
            for (int face = 0; face < 6; face++)
            {
                Color[] texels = _probeFaces[face];
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                    {
                        float u = (x + 0.5f) / side * 2f - 1f, v = (y + 0.5f) / side * 2f - 1f;
                        float solid = 4f / (side * side) / Mathf.Pow(1f + u * u + v * v, 1.5f);
                        Color c = texels[y * side + x];
                        // (a texel the GPU gave as not a number, or infinite, is left out: one made the nine harmonics NaN and the ambient blew the whole picture out white,
                        // round 5 on the iPhone target in the editor, its HDR sky in the probe)
                        if (!Finite(c.r) || !Finite(c.g) || !Finite(c.b)) { if (_probeBadTexels++ == 0) Debug.LogWarning("[probe] a texel not a number or infinite (left out); " + Shown); continue; }
                        // (a texel of the sun's own disc would swamp the nine: the sun is the direct light's already)
                        float most = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        sum += most; brightest = Mathf.Max(brightest, most); n++;
                        if (most > 4f) c *= 4f / most;
                        sh.AddDirectionalLight(CubeWay(face, u, v).normalized, new Color(c.r, c.g, c.b, 1f), solid / Mathf.PI);
                    }
            }
            ProbeTexels = (n > 0 ? sum / n : 0f, brightest, probe.realtimeTexture != null ? probe.realtimeTexture.graphicsFormat.ToString() : "none");
            // (a take blown out whole, its mean far past any sky's (round 5, the iPhone target in the editor: the fourth take's every texel at the format's top, 98304;
            // round 6 found the cause, the HDRI's sun past half's top, now held by Hacs/Showcase/SkyPanorama): left out, kept as a safety net. The mirror is the bare
            // sky until a sound take comes, and the probe is switched off meanwhile: the renderers that blend it themselves (URP Lit, the gladiators' kit) read
            // its infinite texels times an intensity of 0 as not a number, and drew white)
            // (a take whose texels are more than a hundredth not numbers is left out the same: in half floats a NaN stays NaN, and a take made the scene's mirror
            // with it put NaN into every next take, the four places after edoMansion on the iPhone target with no ambient at all)
            if (n > 0 && sum / n > ProbeBlownMean || n < 0.99f * 6 * side * side)
            {
                ProbeBlown++;
                // (said in the log, the device's console included: FIRST-RUN's probe check. A few, not every take)
                if (ProbeBlown <= 5) Debug.LogWarning("[probe] take " + ProbeTakes + " blown out (texels' mean " + (sum / n).ToString("0") + ", brightest " + brightest.ToString("0") + ", " + ProbeTexels.format + "), left out; " + Shown);
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                probe.enabled = false;   // (the next take switches it back on)
                // (round 15: and taken again at once, a few times a place: on the iPhone target edoMansion's one take after colosseum came back NaN whole, the
                // take after it sound, and with no retake due for seconds the place drew its whole capture on the look's colours, 58% darker than the Mac)
                if (_probeRetries < ProbeRetries) { _probeRetries++; _probeAgain = true; }
                ProbeTarget(true);       // (and its picture cleared: a renderer drawn into the next take still mirrors the probe, and an infinite texel times 0 is NaN)
                return;
            }
            if (probe.realtimeTexture != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = probe.realtimeTexture;
                RenderSettings.reflectionIntensity = Profile.Reflection;
            }
            // (round 4: a walled town's whitewash under the open sky's ambient: the sky's fill seen by the probe is about 2.7 times as blue as red (the field's 2), and the
            // paving's bounce under the warm sun adds red, so the walls drew lavender. On a Town place the fill keeps its light but only part of its colour; the field's
            // grass and every other family keep the probe's fill as it is)
            // (the ring's white canvas the same under its lifted sun: it read cold lavender)
            // (12-20: and a ground with less grass than its family's root's the same, by its share: PlaceGround.FillColourKept. Tumu's steppe drew lavender)
            float kept = AmbientColourKept();
            if (kept < 1f) sh = Desaturated(sh, kept);
            sh = Balanced(sh, out _ambientUpKey);
            _ambientWant = sh;
            if (!_ambientHave) { _ambient = sh; _ambientHave = true; }
            var ways = new[] { Vector3.up, Vector3.down, sun != null ? -sun.transform.forward : Vector3.forward };
            var seen = new Color[3];
            sh.Evaluate(ways, seen);
            AmbientSeen = (seen[0], seen[1], seen[2]);
        }

        private double _sunOverSky, _pageDirect;
        private Color _pageSunTint, _pageHorizon, _pageRing;
        private static readonly int AirCoolId = Shader.PropertyToID("uHacsAirCool");

        /// <summary>The air's white-blue here (uHacsAirCool: rgb the hue, a how far), of the weather by day in the open air; none by night.</summary>
        private Vector4 AirCoolNow()
        {
            float far = !OpenAir || NightNow || Shown == null ? 0f : Mathf.Clamp01((float)Places.WeatherPresets.AirCool(Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName) * ShowcaseAerial.Cool);
            double[] hue = Places.WeatherPresets.AirCoolHue;
            return new Vector4((float)hue[0], (float)hue[1], (float)hue[2], far);
        }

        /// <summary>A fog's colour as envAirCool has the air away from the sun.</summary>
        private Color Cooled(Color sky)
        {
            Vector4 cool = AirCoolNow();
            float luma = Luma(sky);
            return Color.Lerp(sky, new Color(cool.x * luma, cool.y * luma, cool.z * luma, sky.a), cool.w);
        }
        private float _domeGain = 1f;
        // (12-21, next16) the men's fog as the look gives it (the page's exponential-squared density) and the place's haze height (m; 0: none known)
        private float _fogSquared;
        private double _fogHazeHeight;

        /// <summary>
        /// (12-21, next16) The fog drawn for an eye <paramref name="eyeY"/> m up: Unity's exponential fog, at the page's exponential-squared density's own extinction
        /// (they agree at ENV.air.fogMatch, 40 m) thinned by the haze's height over the eye (PlaceLookResolver.ExpFog). The squared fog grew with the square of
        /// the distance, so past the match it was far denser than the page's haze, which falls as a plain exponential and thins with height: from the battle's
        /// high views Pavia's and Sanyuanli's land drew a solid grey, where the page sees its hills.
        /// </summary>
        private void FogNow(float eyeY)
        {
            if (_fogSquared <= 0f) return;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = (float)Places.PlaceLookResolver.ExpFog(_fogSquared, eyeY, _fogHazeHeight);
        }
        private string _sunOverSkyOf;
        private Material _nightSky;
        private static readonly int DomeGainId = Shader.PropertyToID("uHacsDomeGain");
        private static readonly int SkyTintId = Shader.PropertyToID("uHacsSkyTint"), NightHighId = Shader.PropertyToID("uHacsNightHigh"), NightLowId = Shader.PropertyToID("uHacsNightLow"),
            BladeCalmId = Shader.PropertyToID("_HacsBladeCalm"), BladeShadeId = Shader.PropertyToID("_HacsBladeShade"), BreakId = Shader.PropertyToID("uHacsSkyBreak"), DeckId = Shader.PropertyToID("uHacsSkyDeck"), DeckFormId = Shader.PropertyToID("uHacsDeckForm"), DeckCellsId = Shader.PropertyToID("uHacsDeckCells"), SkySunId = Shader.PropertyToID("uHacsSkySun"), SkyHighId = Shader.PropertyToID("uHacsSkyHigh");

        /// <summary>
        /// (next20) The weather's finish on the dome (HacsSkyEnv): its colour's red and blue scaled; a night re-hued from its horizon's colour to its zenith's, never under
        /// the floor's light (w of the high colour; the low's w 1: on); the break in the cloud round the sun (x its cos, 0 none). Null: the dome as the table draws it.
        /// </summary>
        private static readonly int SkyMapId = Shader.PropertyToID("uHacsSkyMap"), SkyMapTexelId = Shader.PropertyToID("uHacsSkyMap_TexelSize"),
            SkyMapAId = Shader.PropertyToID("uHacsSkyMapA"), SkyMapDId = Shader.PropertyToID("uHacsSkyMapD"), SkyMapBId = Shader.PropertyToID("uHacsSkyMapB"), SkyMapCId = Shader.PropertyToID("uHacsSkyMapC");
        private static Texture _skyMap;
        private static string _skyMapOf;

        /// <summary>
        /// (live6) The finish's photographed sky on the dome (PlaceWeatherLook.SkyMapPath; none: the deck alone): loaded by its project path (the editor's assets, the
        /// player's tables), turned so its sun is the day's sun <paramref name="sun"/> round the up axis and its sun's height warped to the day's, drifting with the
        /// clouds' shadows (<paramref name="drift"/>, m/s over the ground).
        /// </summary>
        private static void SetSkyMap(Places.PlaceWeatherLook finish, Light sun, Vector2 drift)
        {
            Texture map = null;
            if (finish != null && !string.IsNullOrEmpty(finish.SkyMapPath) && finish.SkyMapShare > 0f && sun != null && ShowcaseForest.Load != null)
            {
                if (_skyMapOf != finish.SkyMapPath) { _skyMap = ShowcaseForest.Load(finish.SkyMapPath, typeof(Texture)) as Texture; _skyMapOf = finish.SkyMapPath; }
                map = _skyMap;
            }
            if (map == null) { Shader.SetGlobalVector(SkyMapAId, Vector4.zero); return; }
            Vector3 toSun = -sun.transform.forward;
            float azimuth = Mathf.Atan2(toSun.x, toSun.z) / (2f * Mathf.PI);
            float height = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(toSun.y, -1f, 1f)) * Mathf.Rad2Deg, 2f, 85f);
            float warp = Mathf.Log(Mathf.Clamp(finish.SkyMapSunEl, 1f, 89f) / 90f) / Mathf.Log(height / 90f);
            Shader.SetGlobalTexture(SkyMapId, map);
            Shader.SetGlobalVector(SkyMapTexelId, new Vector4(1f / map.width, 1f / map.height, map.width, map.height));
            Shader.SetGlobalVector(SkyMapAId, new Vector4(finish.SkyMapShare, Mathf.Repeat(finish.SkyMapSunU - finish.SkyMapMirror * azimuth, 1f), finish.SkyMapGain, warp));
            Shader.SetGlobalVector(SkyMapBId, new Vector4(finish.SkyMapContrast, finish.SkyMapPivot, finish.SkyMapSaturation, finish.SkyMapMost));
            Shader.SetGlobalVector(SkyMapCId, new Vector4(finish.SkyMapMirror, finish.SkyMapGlow, finish.SkyMapHaze, finish.SkyMapHazeRise));
            // (the clouds overhead drifting with their shadows on the land (ShowcaseGobo.CloudGround), a layer SkyMapHeight m up, over a cycle of SkyMapCycle s)
            Shader.SetGlobalVector(SkyMapDId, new Vector4(drift.x, drift.y, finish.SkyMapHeight, finish.SkyMapCycle));
        }

        private static float _nightDome;
        private static bool _nightDomeHooked;
        private static void NightDomeFor(ScriptableRenderContext context, Camera camera) =>
            Shader.SetGlobalFloat("uHacsNightDome", camera.cameraType == CameraType.Reflection ? 0f : _nightDome);

        private static void SetSkyFinish(Places.PlaceWeatherLook finish, Places.PlaceWeatherLook kit = null)
        {
            Shader.SetGlobalVector(SkyTintId, finish != null ? new Vector4(finish.SkyRed, 1f, finish.SkyBlue, 1f) : Vector4.one);
            bool night = finish != null && finish.NightZenith != 0;
            Color high = night ? Places.PlaceGround.Hex(finish.NightZenith).linear : Color.black, low = night ? Places.PlaceGround.Hex(finish.NightHorizon).linear : Color.black;
            Shader.SetGlobalVector(NightHighId, new Vector4(high.r, high.g, high.b, night ? finish.NightFloor : 0f));
            Shader.SetGlobalVector(NightLowId, new Vector4(low.r, low.g, low.b, night ? 1f : 0f));
            // (the dim is the picture's, not the light's: the probe that gives the land its fill and the exposure its key takes the dome undimmed. Seen 12-25: dimmed
            // in the probe too, the key went up 1.3 stops and the moonlit grass bleached)
            _nightDome = finish != null ? finish.NightDome : 0f;
            Shader.SetGlobalFloat("uHacsNightDome", _nightDome);
            if (!_nightDomeHooked) { RenderPipelineManager.beginCameraRendering += NightDomeFor; _nightDomeHooked = true; }
            Shader.SetGlobalVector(BreakId, new Vector4(finish != null ? finish.Break : 0f, finish != null ? finish.DeckGap : 1f, finish != null ? finish.DeckSoft : 0f, finish != null ? finish.DeckVolume : 0f));
            Places.PlaceWeatherLook blades = finish ?? kit;
            Shader.SetGlobalFloat(BladeCalmId, blades != null ? blades.BladeCalm : 0f);
            Shader.SetGlobalVector(BladeShadeId, blades != null ? new Vector4(blades.BladeRoot, blades.BladeClump, blades.BladeGrey, blades.BladeVary) : Vector4.zero);
            Shader.SetGlobalVector(DeckId, finish != null ? new Vector4(finish.DeckCover, finish.DeckShade, finish.BreakLight, finish.DeckRims) : Vector4.zero);
            Shader.SetGlobalVector(DeckFormId, finish != null ? new Vector4(finish.DeckScale, finish.DeckWarp, finish.DeckRelief, finish.DeckHaze) : Vector4.zero);
            Shader.SetGlobalVector(DeckCellsId, finish != null ? new Vector4(finish.DeckBillow, finish.DeckCells, finish.DeckMarch, finish.DeckBoil) : Vector4.zero);
            Shader.SetGlobalVector(SkyHighId, finish != null && (finish.SkyHighRed != 1f || finish.SkyHighBlue != 1f) ? new Vector4(finish.SkyHighRed, 1f, finish.SkyHighBlue, finish.SkyHighRise) : Vector4.zero);
            Shader.SetGlobalVector(SkySunId, finish != null ? new Vector4(finish.SkyHaze, finish.SkyHazeRise, finish.SunGlow, finish.SunGlowTight) : Vector4.zero);
        }

        /// <summary>
        /// (12-21) The page's sun over its sky on level ground at the place as it stands (EnvAir.SunOverSky of its day under a brought weather), in the open air with no canopy
        /// over the sun (the wood's cookie: its sun and its probe are the canopy's), not by night; else 0. The director's sun is the family look's and its fill the probe's
        /// times the kept file's AmbientFill (2.4): Canton's grass stood at 1.4 times its shade where the page's stands at 2.2, and the open air's dome, the page's sky in the
        /// page's units, filled it at 2.6 against a sun of 0.34 on the level, an overcast's flat light (<see cref="Balanced"/>).
        /// </summary>
        public double SunOverSky
        {
            get
            {
                // (not under a lid: its sky is the dome already and its fill the page's; balanced, Sanyuanli's sun of 0.04 of its sky keyed the meter 1.6 stops down)
                if (!Profile.Balance || !OpenAir || UnderLid || Shown == null || _sunThrough < 1f) return 0;
                if (_sunOverSkyOf == Shown) return _sunOverSky;
                _sunOverSkyOf = Shown;
                // (a weather brought by a battle card or a pick only, as DomeSky: a place under its own weather keeps its family's look as tuned; the meadow, the root the
                // meter keys to, went 1.4 stops darker balanced)
                var resolved = Places.PlaceLookApplier.Resolve(Shown);
                // (next17: or the place's own weather unlike its root's, ResolvedLook.OwnWeather: the meadow's heavy cloud)
                var data = resolved != null && resolved.PageSky ? resolved.Data : null;
                _sunOverSky = 0; _pageDirect = 0; _pageSunTint = Color.black; _pageFillHave = false;
                if (data?.Day != null && data.Weather != null && !data.Night)
                {
                    var air = Hacs.Viewer.Env.EnvAir.State(data.Day, data.Weather);
                    _sunOverSky = Hacs.Viewer.Env.EnvAir.SunOverSky(air, data.Day.MeterSky ?? 1);
                    // (the page's sun on the level, in its sky's units (SunOverSky's numerator over pi), and its colour)
                    double[] c = air.SunColour;
                    _pageDirect = (0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]) * Math.Max(0, air.Sun[1]);
                    double peak = Math.Max(c[0], Math.Max(c[1], Math.Max(c[2], 1e-6)));
                    _pageSunTint = new Color((float)(c[0] / peak), (float)(c[1] / peak), (float)(c[2] / peak), 1f);
                    _pageHorizon = Cooled(new Color((float)air.Horizon[0], (float)air.Horizon[1], (float)air.Horizon[2], 1f));
                    // (next18: the page's sky a few degrees over the horizon, the mean all the way round: the haze's colour as its far hills take it, blue-grey under the
                    // meadow's cloud, where the horizon toward the low sun (Horizon) is a warm cream and fogged the far land beige)
                    var ring = new double[3]; double rr = 0, rg = 0, rb = 0;
                    for (int k = 0; k < 24; k++)
                    {
                        double a = k * Math.PI * 2 / 24;
                        Hacs.Viewer.Env.EnvAir.SkyAt(air, Math.Cos(a) * 0.9986, 0.0523, Math.Sin(a) * 0.9986, ring);
                        rr += ring[0] / 24; rg += ring[1] / 24; rb += ring[2] / 24;
                    }
                    _pageRing = Cooled(new Color((float)rr, (float)rg, (float)rb, 1f));
                    _pageFill = PageFill(air, data.Day.MeterSky ?? 1);
                    _pageFillHave = true;
                }
                return _sunOverSky;
            }
        }

        private SphericalHarmonicsL2 _pageFill;
        private bool _pageFillHave;

        /// <summary>
        /// (12-21) The page's own light probe at the place (env/index.js: probeLiteProject of envSkyAt, its intensity the place's meter share), in Unity's harmonics
        /// and axes, in the page's units: the sky to the horizon and the land's bounce under it (air.bounce times 1.6), as the page's men and land take it. Its colour
        /// is the page's sky's: the director's take, desaturated grey for a bare ground (AmbientColourKept), under the page's warm sun drew Tumu's grey steppe sepia
        /// (ground saturation 0.52 against the page's 0.18), where the page's blue sky fill holds it neutral. <see cref="Balanced"/> keeps its amount from above.
        /// </summary>
        private static SphericalHarmonicsL2 PageFill(Hacs.Viewer.Env.EnvAirState air, double meter)
        {
            var sh = new SphericalHarmonicsL2();
            const int rows = 16, columns = 32;
            var rgb = new double[3];
            for (int i = 0; i < rows; i++)
            {
                double th = (i + 0.5) / rows * Math.PI, solid = Math.Sin(th) * (Math.PI / rows) * (2 * Math.PI / columns);
                for (int j = 0; j < columns; j++)
                {
                    double ph = (j + 0.5) / columns * 2 * Math.PI;
                    double x = Math.Sin(th) * Math.Cos(ph), y = Math.Cos(th), z = Math.Sin(th) * Math.Sin(ph);
                    // (Unity's z is the page's -z)
                    Hacs.Viewer.Env.EnvAir.SkyAt(air, x, y, -z, rgb);
                    // (as the director's own take (ReadProbe): a direction's radiance times its solid angle over pi, so the harmonics read irradiance over pi)
                    sh.AddDirectionalLight(new Vector3((float)x, (float)y, (float)z), new Color((float)rgb[0], (float)rgb[1], (float)rgb[2], 1f), (float)(solid * meter / Math.PI));
                }
            }
            return sh;
        }

        /// <summary>
        /// The probe's nine harmonics scaled so that the fill from above (times the profile's <see cref="ShowcaseProfile.AmbientFill"/>) stands to the look's sun on the level
        /// as the page's sky stands to its sun (<see cref="SunOverSky"/>): the colour and the shape the probe's, the light-dark balance the page's. Elsewhere as they are.
        /// </summary>
        private SphericalHarmonicsL2 Balanced(SphericalHarmonicsL2 sh, out float keyUp)
        {
            keyUp = -1f;
            double ratio = SunOverSky;
            if (ratio <= 1e-3 || sun == null) return sh;
            float direct = _sunIntensity * Luma(sun.color) * Mathf.Max(0f, Mathf.Sin(Elevation(sun) * Mathf.Deg2Rad));
            var up = new Color[1];
            sh.Evaluate(new[] { Vector3.up }, up);
            float fill = Luma(up[0]) * Profile.AmbientFill;
            if (direct <= 1e-4f || fill <= 1e-4f) return sh;
            // (12-21: in the root's own units: the root's light (PlaceFamily.RootLight) was metered off the probe before AmbientFill, so the balanced fill is too; metered
            // as drawn (times AmbientFill) every balanced battle was keyed about a stop under its root, the men's lit sides as dark as their root's shade)
            keyUp = (float)(direct / ratio / Mathf.Max(1f, Profile.AmbientFill));
            // (the page's own probe where the profile takes it (PageFill): its shape and colour the page's, held to the balanced fill from above as the director's take
            // is. Unity's harmonics of a directional light read about twice the page's for the same light (SphericalHarmonicsL2.AddDirectionalLight's normalisation),
            // so put in the director's light literally (its sun on the level over the page's) the page's probe filled every shade 1.85 times over)
            if (Profile.PageFill && _pageFillHave)
            {
                _pageFill.Evaluate(new[] { Vector3.up }, up);
                float own = Luma(up[0]);
                if (own > 1e-6f) return _pageFill * (float)(direct / ratio / Profile.AmbientFill / own);
            }
            return sh * (float)(direct / ratio / fill);
        }

        /// <summary>The sky's light from above the meter reads where the fill is balanced (the drawn fill), else -1: the probe's (<see cref="LevelLight"/>).</summary>
        private float _ambientUpKey = -1f;

        /// <summary>The Night family's lamps times this (its key light), and its moon's share of the night look's (a faint fill).</summary>
        public float NightLampGain = 4f, NightMoonShare = 0.3f;

        /// <summary>The share of the probe's colour a walled town's ambient keeps (1 the probe's own, 0 grey of the same light).</summary>
        public float WalledAmbientColour = 0.45f;

        /// <summary>The share of the probe's colour the ambient keeps here: a walled town's (a Town place, pale walls, the ring), else by the ground's grass against its root's.</summary>
        public float AmbientColourKept()
        {
            if ((_stage != null && (Places.PlaceLookApplier.Resolve(_stage.Key).Planned == Places.PlaceFamilies.Town || Places.PlaceDress.For(_stage.Key).PaleWalls)) || Shown == "ring") return WalledAmbientColour;
            string place = _stage != null ? _stage.Key : Shown;
            if (string.IsNullOrEmpty(place)) return 1f;
            return Places.PlaceGround.FillColourKept(place, Places.PlaceLookApplier.Resolve(place).Family, WalledAmbientColour);
        }

        /// <summary>Nine harmonics with their colour drawn toward its own grey by 1 - <paramref name="keep"/>, coefficient by coefficient (a linear map, so every way's light is
        /// its grey plus <paramref name="keep"/> of its colour).</summary>
        public static SphericalHarmonicsL2 Desaturated(SphericalHarmonicsL2 sh, float keep)
        {
            for (int k = 0; k < 9; k++)
            {
                float grey = 0.2126f * sh[0, k] + 0.7152f * sh[1, k] + 0.0722f * sh[2, k];
                for (int c = 0; c < 3; c++) sh[c, k] = grey + (sh[c, k] - grey) * keep;
            }
            return sh;
        }

        /// <summary>An open-air place is standing (the field, Sarhu: the official air's rig is on, uEnvOn).</summary>
        public static bool OpenAir => Shader.GetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.On) > 0.5f;

        private float _sunIntensity = 1f, _sunThrough = 1f, _key;

        /// <summary>
        /// The light on level ground here as the director lights it (PlaceLookResolver.LevelLight): the look's sun on the level, through its cookie's mean (the wood's canopy),
        /// plus the ambient's light from above. What a place is exposed by against its family's root (PlaceLookApplier.KeyFor).
        /// </summary>
        /// <summary>The share of a night's moon that reaches the fought floor (PlaceDress.NightFloorMoon: a field between two woods lies in their shade), by day 1.</summary>
        private float FloorMoon => Shown != null && (Places.PlaceLookApplier.Resolve(Shown)?.Data?.Night ?? false) ? Mathf.Clamp01(Places.PlaceDress.For(Shown).NightFloorMoon * NightFloorKnob) : 1f;
        public float LevelLight => sun == null ? 0f : (float)Places.PlaceLookResolver.LevelLight(_sunIntensity * Luma(sun.color), Elevation(sun), _sunThrough * FloorMoon, _ambientUpKey >= 0f ? _ambientUpKey : Luma(AmbientSeen.up));

        /// <summary>The frame's exposure and light as the director set them (the player proof's look line): the place, its family, the exposure's parts, the sun and the sky's fill.</summary>
        public string LookReport()
        {
            var r = Shown != null ? Places.PlaceLookApplier.Resolve(Shown) : null;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var stack = VolumeManager.instance.stack;
            var adjust = stack?.GetComponent<ColorAdjustments>();
            var tone = stack?.GetComponent<Tonemapping>();
            return string.Format(ci, "look: place {0}, family {1} (root {2}), look {3}, stage {4}, open air {5}; exposure base {6:F2} + meter {7:F2} + key {8:F2} (level light {9:F3} against the root's {10:F3}); in force {11:F2}, tone {12}, contrast {13:F1}, saturation {14:F1}; sun {15:F2} x luma {16:F3} {27} at {17:F1} deg, fill up {18} down {23} sunward {24}, view clear {25}, ambient {19}, fog {26}{20:F4}, deltas ev {21:F2} sun gain {22:F3}",
                Shown ?? "-", r?.Family ?? "-", r?.IsRoot, _look, _stage != null ? _stage.Key : "-", OpenAir, _exposureBase, _meter, _key, LevelLight, r != null ? Places.PlaceLookApplier.Family(r.Family).RootLight : 0f,
                adjust != null ? adjust.postExposure.value : float.NaN, tone != null ? tone.mode.value.ToString() : "-", adjust != null ? adjust.contrast.value : float.NaN, adjust != null ? adjust.saturation.value : float.NaN,
                sun != null ? sun.intensity : 0f, sun != null ? Luma(sun.color) : 0f, sun != null ? Elevation(sun) : 0f, AmbientSeen.up, RenderSettings.ambientMode + " " + RenderSettings.ambientIntensity.ToString("F2", ci), RenderSettings.fogDensity,
                r != null && r.DeltasFromData ? r.Deltas.Ev : 0, r != null && r.DeltasFromData ? r.Deltas.SunGain : 1, AmbientSeen.down, AmbientSeen.sunward, viewer != null && viewer.ViewCamera != null ? viewer.ViewCamera.clearFlags + " " + viewer.ViewCamera.backgroundColor : "-", RenderSettings.fog ? "on " + RenderSettings.fogMode + " " : "off ", sun != null ? sun.color.ToString() : "-") + string.Format(ci, ", dome gain {0:F3}, filter {1}, white balance {2:F1}/{3:F1}", _domeGain, adjust != null ? adjust.colorFilter.value.ToString() : "-",
                    stack?.GetComponent<WhiteBalance>()?.temperature.value ?? float.NaN, stack?.GetComponent<WhiteBalance>()?.tint.value ?? float.NaN)
                + string.Format(ci, "; figures: fill in force up {0:F3} down {1:F3} against the sun's {2:F3}, raised x{3:F2}", Luma(_figureSeen[0]), Luma(_figureSeen[1]), _sunIntensity * (sun != null ? Luma(sun.color) : 0f) * _sunThrough, 1f + Shader.GetGlobalFloat("_HacsFigureFillMore"));
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static float Elevation(Light light) { Vector3 down = light.transform.forward; return -Mathf.Asin(Mathf.Clamp(down.y, -1f, 1f)) * Mathf.Rad2Deg; }
        private float _hacsLookBefore;
        private float _exposureBase, _meter;

        /// <summary>Where sunlit skin begins to be held under white, and the most it comes to (linear, after the exposure); <c>-hacsSkinAsBefore</c>: neither.</summary>
        public const float SkinKnee = 0.07f, SkinMost = 0.27f;
        private static readonly bool SkinAsBefore = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsSkinAsBefore") >= 0;

        /// <summary>The camera's metering (F3): looking into the sun the lens is stopped down, away from it opened up, eased as a man's eye is (a cut's first frame: at once).</summary>
        private void Meter(Camera camera, bool snap)
        {
            if (_switchAdjust == null || sun == null) return;
            Vector3 view = Flat(camera.transform.forward), toSun = Flat(-sun.transform.forward);
            float into = view.sqrMagnitude > 1e-6f && toSun.sqrMagnitude > 1e-6f ? Vector3.Dot(view.normalized, toSun.normalized) : 0f;
            float want = Mathf.Min(Profile.AdaptUp, -into * Profile.Adapt) * (OpenAir ? 1f : 0f);
            // (next18: under the page's own sky the page meters the light on the land, not the way the lens looks: the meadow's view toward its low sun behind the cloud
            // went 0.9 stop darker than the view away from it, where the page's stills of both stand at one brightness)
            if (Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook finish) want *= finish.Meter;
            _meter = snap ? want : Mathf.Lerp(_meter, want, 0.06f);
            // (L0: a place lit otherwise than its family's root is exposed for its own light, incident metering; 0 at a root)
            float keyLight = LevelLight;
            if (Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook keyed && keyLight > 0f)
            {
                if (keyed.KeyLightLeast > 0f) keyLight = Mathf.Max(keyLight, keyed.KeyLightLeast);
                if (keyed.KeyLightMost > 0f) keyLight = Mathf.Min(keyLight, keyed.KeyLightMost);
            }
            _key = Places.PlaceLookApplier.KeyFor(_look, Shown, keyLight);
            // (final, the shared hours: an asked hour darker or lighter than the place's tuned day as the page shows its ground: PlaceHours.LightOf; 0 at its own hour)
            if (OpenAir && Places.PlaceLookApplier.Resolve(Shown) is Places.ResolvedLook hourAt) _key += (float)hourAt.Hour.Stops;
            // (lane 4: a stood place's Terrain and dressing are lit albedo under the URP sun and sky, where the families' grades were set on the viewer's darker
            // drawn land. Was -1: the white ground it answered was the layers' tint read sRGB over a linear mean (PlaceGround.Layers, fixed); 0 now. A hall (the subway,
            // the arena) is lit by its own lamps under the root's grade, not the sky: it keeps the root's exposure)
            // (round 19: a bare land (no place named, P-PLACE not landed) is drawn in the classic look, no open air's meter or film over it: the field's grade, set for
            // that meter, blew Carrhae's sand to white. Its own stop down)
            float bare = _stage == null && !OpenAir && string.IsNullOrEmpty(Shown) ? BareExposure : 0f;
            _switchAdjust.postExposure.Override(_exposureBase + _meter + _key + bare + (_stage == null ? 0f : Places.PlaceDress.For(_stage.Key).Indoor ? HallExposure : StageExposure));
            Shader.SetGlobalFloat("uHacsSkyGlareOff", Mathf.Clamp01(NightGlareOff));
            float made = _switchAdjust.postExposure.value;   // (what the lamps, the leaves and the skin are held to: the picture as it is made)
            Shader.SetGlobalFloat("uHacsNightMost", Mathf.Max(0f, NightSkyMost));
            Shader.SetGlobalVector("uHacsNightFall", new Vector4(Mathf.Clamp01(NightSkyOver), NightSkyOverAt, Mathf.Clamp01(NightCloudLow), 0f));
            Shader.SetGlobalVector("_HacsLeafNear", new Vector4(LeafNear, LeafNearOver, 0f, 0f));
            ExposureNow = made;
            Shader.SetGlobalVector("_HacsSkinRoll", new Vector4(SkinKnee, SkinMost, 0f, 0f) * (SkinAsBefore ? 0f : Mathf.Pow(2f, -made)));
            _stage?.Dressing?.HoldLamps(made, _lyingSnow);
            // (and over all of it the player's own brightness, Settings: his screen, his room)
            _switchAdjust.postExposure.Override(made + (float)global::Hacs.Prefs.Comfort.Stops);
            // (the sun's glint is drawn at the sun: far along its way from the camera. Parented to the sun's object alone it sat at the world's middle, the pale disc of F1 and F2)
            if (_flare != null) _flare.transform.position = camera.transform.position - sun.transform.forward * 1500f;
        }

        // (the open air's rig sets the scene's sun to the air's power each frame, EnvRig.Update, after the camera is placed: the look's is put back before the frame renders)
        // (round 7: the bytes each render callback allocates, apart from URP's own (FxBench's "render" laps); nothing while FxCost is off)
        private void OnBeginRendering(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: urp");
            BeginRendering(context, cameras);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: director context");
        }

        // ---- the storm (owner, 12-25: the shared weather system's storm; Places.StormCourse its seeded course)

        /// <summary>The storm on (off: the asked storm is the even rainstorm it was); a seed for it (0: the place's own, <see cref="StormSeedOf"/>; a story sets its own),
        /// its length (s) and its strength outside its height.</summary>
        public static bool StormOn = true;
        public static int StormSeed = 0;
        public static double StormLength = 300, StormLeast = 0.5;
        /// <summary>A full flash's light in the key light's units, the height it strikes from (degrees), its colour. TO TUNE LIVE: first values, not seen.</summary>
        public static float SkyFlashGain = 0.6f;   // (seen 12-25 at 1.2: the lit cloud near white by night)
        private static readonly int SkyFlashId = Shader.PropertyToID("uHacsSkyFlash");
        public static float FlashGain = 1.6f, FlashHeight = 38f, FlashRed = 0.82f, FlashGreen = 0.88f, FlashBlue = 1f;
        /// <summary>For tuning live only: a held flash of this strength (0: the course's own) from this bearing (rad).</summary>
        public static float FlashTest = 0f, FlashTestBearing = 0f;
        private Places.StormCourse _storm;
        private bool _flashOn;
        private float _flashIntensity;
        private Quaternion _flashTurn;
        private Color _flashColour;
        /// <summary>The storm over the shown place now, or null (a story's rules read its Light and Loud at the fight's time).</summary>
        public Places.StormCourse Storm => _storm;
        /// <summary>
        /// (12-25, for the wet-and-water work) How hard it rains on the shown place at the fight's time <paramref name="seconds"/>, 0..1: the weather's rain share,
        /// in a storm times its strength now (lulls and squalls); 0 under snow, ash or a dry sky.
        /// </summary>
        public float RainNow(double seconds)
        {
            if (_weather == null || _weather.Plan.Fall != global::Hacs.Viewer.Showcase.Fx.FallKind.Rain) return 0f;
            float share = Mathf.Clamp01(_weather.Plan.Share);
            return _storm == null ? share : share * Mathf.Lerp(global::Hacs.Viewer.Showcase.Fx.WeatherFx.StormRainLeast, 1f, (float)_storm.Strength(seconds));
        }

        /// <summary>(12-25, for the wet-and-water work) How wet the shown place's ground is, 0..1: its own wet (a rained-on place's, a weather preset's) or the rain
        /// falling on it, the greater. The storm's course does not dry it in a lull.</summary>
        public float GroundWet
        {
            get
            {
                var data = Shown != null ? Places.PlaceLookApplier.Resolve(Shown)?.Data : null;
                float rain = _weather != null && _weather.Plan.Fall == global::Hacs.Viewer.Showcase.Fx.FallKind.Rain ? Mathf.Clamp01(_weather.Plan.Share) : 0f;
                return Mathf.Clamp01(Mathf.Max(data != null ? (float)data.Wet : 0f, rain));
            }
        }

        /// <summary>A place's own storm seed: the same storm each time there.</summary>
        public static int StormSeedOf(string place)
        {
            int h = 17;
            foreach (char c in place ?? "") h = unchecked(h * 31 + c);
            return (h & 0x7fffffff) | 1;
        }

        /// <summary>
        /// The lightning at the fight's time: for a flash's second the key light (the storm's sun is behind its deck) strikes from the flash's side at its
        /// strength, in a cold white, so the men and the land are lit from one side with the key light's own shadows; then it is put back as it was. One light:
        /// URP draws shadows for one directional light only.
        /// </summary>
        /// <summary>The thunder: a strike's loudness at no distance, and the distance (m) that halves it.</summary>
        public static float ThunderGain = 1f, ThunderHalf = 1500f;
        private double _thunderAt = double.NaN;

        private void Lightning(double seconds)
        {
            if (sun == null || !_begun) { Shader.SetGlobalVector(SkyFlashId, Vector4.zero); return; }
            // (the thunder after its flash by the strike's distance; a jump in the time, a still or a waking, claps nothing)
            if (_storm != null && seconds > _thunderAt && seconds - _thunderAt < 1.0)
                for (int i = 0; i < _storm.Strikes.Count; i++)
                {
                    // (the hunt, 12-25: StormCourse.Heard is an iterator, an object each frame of a storm; the same window read from the list)
                    Places.StormCourse.Strike k = _storm.Strikes[i];
                    if (!(k.Heard > _thunderAt && k.Heard <= seconds)) continue;
                    Camera ear = Camera.main; Vector3 right = ear != null ? ear.transform.right : Vector3.right;
                    float pan = right.x * Mathf.Cos((float)k.Bearing) - right.z * Mathf.Sin((float)k.Bearing);
                    Hacs.Viewer.Audio.HacsAudio.Thunder(k.Distance > 2500, (float)(k.Power * ThunderGain / (1.0 + k.Distance / ThunderHalf)), pan);
                }
            _thunderAt = seconds;
            double light = 0, bearing = 0, sky = 0;
            bool flash = _storm != null && _storm.Flash(seconds, out light, out bearing, out sky) && light * FlashGain * Mathf.Pow(2f, -(_switchAdjust != null ? _switchAdjust.postExposure.value : 0f)) > _sunIntensity;
            if (FlashTest > 0f && _storm != null) { flash = true; light = FlashTest; bearing = FlashTestBearing; sky = FlashTest; }
            // (the cloud answers every strike, the far ones too, which light no ground: the sky first, then the land)
            float lens = Mathf.Pow(2f, -(_switchAdjust != null ? _switchAdjust.postExposure.value : 0f));
            Shader.SetGlobalVector(SkyFlashId, sky > 0 ? new Vector4(Mathf.Cos((float)bearing), 0f, -Mathf.Sin((float)bearing), (float)sky * SkyFlashGain * lens) : Vector4.zero);
            if (flash)
            {
                if (!_flashOn) { _flashTurn = sun.transform.rotation; _flashColour = sun.color; _flashOn = true; }
                // (seen live 12-25: a flash of one strength was a bright day on the meadow and burnt Agincourt's night to white: the night's exposure is stops over the
                // day's. The flash's height is what the lens sees: its light over the frame's exposure)
                _flashIntensity = (float)light * FlashGain * Mathf.Pow(2f, -(_switchAdjust != null ? _switchAdjust.postExposure.value : 0f));
                float rise = FlashHeight * Mathf.Deg2Rad;
                // (the strike's bearing is from +x toward the JS's +z, Unity's -z: the light comes from it)
                var from = new Vector3(Mathf.Cos((float)bearing) * Mathf.Cos(rise), Mathf.Sin(rise), -Mathf.Sin((float)bearing) * Mathf.Cos(rise));
                sun.transform.rotation = Quaternion.LookRotation(-from);
                sun.color = new Color(FlashRed, FlashGreen, FlashBlue, 1f);
                sun.intensity = _flashIntensity;
            }
            else if (_flashOn)
            {
                _flashOn = false;
                sun.transform.rotation = _flashTurn;
                sun.color = _flashColour;
                sun.intensity = _sunIntensity;
            }
        }

        private void BeginRendering(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            if (sun != null && _begun) sun.intensity = _flashOn ? _flashIntensity : _sunIntensity;
            // (F3: the steel the official look's, polished: the armour and helmets read it)
            if (_begun) Shader.SetGlobalFloat(Hacs.Viewer.Env.EnvGlobals.HacsLook, Profile.Polished ? 1f : _hacsLookBefore);
        }

        // ---- what URP adds

        /// <summary>Put the profile's switches on: the surface globals the showcase shaders read, SSAO, bloom, motion blur, the sun's shadow filter and flare, the torches, the dust.</summary>
        /// <summary>(live9, the live tuner) The armour's finish's knobs over the profile's (negative: the profile's): its plate's smoothness (_HacsSteel.w).</summary>
        public static float SteelSmoothKnob = -1f;
        /// <summary>(final, all scenes) The figures' light (HacsUrpForward's _HacsFigureLight): the darkest a figure's surface is, in linear (the casts' blacks are 0.005 to 0.012,
        /// real black cloth and lacquer 0.03 to 0.05; 0: the paint as it is), how far a hat's dark iron is kept from the white polish (0: polished as the harness), how many times
        /// its own light a paint's hue is scaled in the lift, and the most gloss of a hat's lacquer or black iron (0: the harness's). Knobs: -hacsKnob ShowcaseDirector.FigureDarkest=0.</summary>
        public static float FigureDarkest = 0.04f, HatBlackIron = 1f, FigureHueMost = 2f, HatGloss = 0.6f;
        /// <summary>(final, all scenes) The least grazing sheen of a crowd man's cloth (a modelled kit's cloth has 0.5; 0: the bare body's). A knob.</summary>
        public static float ClothSheen = 0.5f;
        /// <summary>
        /// (live9) What a metal mirrors below its horizon (HacsUrpForward HacsSteelGroundFix): the probe's open, sunlit meadow made the trodden, shaded ground at a
        /// man's feet (the open air only: a hall's probe sees its own floor): its colour kept by <see cref="SteelGroundHue"/>, its light by <see cref="SteelGroundLight"/>, in by <see cref="SteelGroundShare"/> (0: the probe's).
        /// </summary>
        public static float SteelGroundHue = 0.35f, SteelGroundLight = 0.6f, SteelGroundShare = 1f;
        /// <summary>(live11) The steel's mirror of the open sky (HacsSteelSkyFix): the sky looked up at flattened to <see cref="SteelSkyFlat"/> of its height, toward the
        /// horizon's paler band, its colour kept by <see cref="SteelSkyHue"/>, its light by <see cref="SteelSkyLight"/>, in by <see cref="SteelSkyShare"/> (0: the probe's).
        /// The steppe's conical helmets mirrored a clear blue sky as chrome; judged at Tumu at 0.3, 0.4 and 0.4: a worn grey iron (0.7 of the light still chrome).</summary>
        public static float SteelSkyHue = 0.3f, SteelSkyLight = 0.4f, SteelSkyShare = 1f, SteelSkyFlat = 0.4f;
        /// <summary>(live9, the live tuner's "call") The profile put on again in the one director there is.</summary>
        public static void ApplyProfileNow() { var d = FindFirstObjectByType<ShowcaseDirector>(); if (d != null) d.ApplyProfile(); }

        public void ApplyProfile()
        {
            ShowcaseProfile p = Profile;
            global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Gate(p); // (lane 5: the switches the quality step cannot pay for, off)
            TintCamps();
            Shader.SetGlobalFloat("_HacsSss", p.Subsurface ? 1f : 0f);
            Shader.SetGlobalFloat("_HacsSweat", p.Sweat ? 1f : 0f);
            Shader.SetGlobalFloat("_HacsClearCoat", p.ClearCoat ? 1f : 0f);
            Places.PlaceCaps caps = Places.PlaceLookApplier.CapsFor(Shown);
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp)
            {
                _urpOwn ??= (urp.msaaSampleCount, urp.shadowDistance, urp.shadowCascadeCount);
                urp.msaaSampleCount = p.Msaa > 0 ? p.Msaa : _urpOwn.Value.Item1;
                urp.shadowDistance = p.ShadowReach > 0 ? p.ShadowReach : _urpOwn.Value.Item2;
                urp.shadowCascadeCount = p.Cascades > 0 ? p.Cascades : _urpOwn.Value.Item3;
                // (L0: the tier's caps over the profile's: the iPhone's no MSAA and two cascades; the PC tier caps nothing)
                if (caps.Msaa > 0) urp.msaaSampleCount = Mathf.Min(urp.msaaSampleCount, caps.Msaa);
                if (caps.Cascades > 0) urp.shadowCascadeCount = Mathf.Min(urp.shadowCascadeCount, caps.Cascades);
            }
            Vector4 steel = p.Steel;
            if (SteelSmoothKnob >= 0) steel.w = SteelSmoothKnob;
            Shader.SetGlobalVector("_HacsSteel", steel);
            Shader.SetGlobalVector("_HacsFigureLight", new Vector4(FigureDarkest, HatBlackIron, FigureHueMost, HatGloss));
            Shader.SetGlobalVector("_HacsFigureLight2", new Vector4(ClothSheen, 0f, 0f, 0f));
            ApplyFigureFill();
            // (final, Edo pass 3: the same for needles and leaves, and a cool rim on the men; both nothing unless the finish asks)
            {
                Places.PlaceWeatherLook own = OpenAir ? Places.PlaceLookApplier.WeatherLook(Shown) : null;
                Shader.SetGlobalFloat("_HacsFoliageFillMore", own != null ? Mathf.Max(0f, own.FoliageFill) - 1f : 0f);
                Shader.SetGlobalVector("_HacsNightRim", own != null ? new Vector4(own.RimR, own.RimG, own.RimB, own.RimSteel) : Vector4.zero);
            }
            Shader.SetGlobalVector("_HacsSteelGround", new Vector4(SteelGroundHue, SteelGroundLight, OpenAir ? SteelGroundShare : 0f, 0));
            Shader.SetGlobalVector("_HacsSteelSky", new Vector4(SteelSkyHue, SteelSkyLight, OpenAir ? SteelSkyShare : 0f, SteelSkyFlat));
            Shader.SetGlobalVector("_HacsGilt", new Vector4(p.Gilt.r, p.Gilt.g, p.Gilt.b, p.Gilt.a));
            Shader.SetGlobalVector("_HacsLacquer", p.Lacquer);
            if (sun != null) sun.shadows = p.SoftShadows ? LightShadows.Soft : LightShadows.Hard;
            Places.PlaceWeatherLook finishAo = OpenAir ? Places.PlaceLookApplier.GroundKit(Shown) : null;
            // (the renderer in force, the tier's own. The phone's has the feature only for the build's sake (URP's resources, which the PC's renderer that the scene names asks
            // for as it loads): what it draws is ShowcaseOcclusion's)
            if (DrawingRenderer is UniversalRendererData drawing) foreach (var feature in drawing.rendererFeatures) if (feature is ScreenSpaceAmbientOcclusion ssao)
            {
                feature.SetActive(p.Ssao && !caps.NoSsao && Places.PlaceLookApplier.Tier != Places.PlaceTier.Phone);
                SetAo(ssao, finishAo != null && finishAo.Ao >= 0f ? finishAo.Ao : p.Ao, finishAo != null && finishAo.AoRadius > 0f ? finishAo.AoRadius : p.AoRadius);
            }
            ApplyGrade();
            ApplyFinishPost(finishAo);
            if (_leaves != null) _leaves.On = p.Leaves;
            ShowcaseLeaves.Gain = p.LeafGain;
            if (_switchBloom != null) _switchBloom.active = !p.Bloom;     // (this volume's bloom only exists to turn the look's down to nothing)
            if (_motionBlur != null) _motionBlur.active = p.MotionBlur;
            if (_dust != null) _dust.On = p.Dust;
            if (_dofVolume != null && !p.Dof) _dofVolume.weight = 0;
            ShowcaseLook l = LookHere(_lookHere2);
            // (lane 5, round 2: a place whose look says night stands torches round the fight though its look names none; they are its key light)
            _lyingSnow = Shown != null ? (float)(Places.PlaceLookApplier.Resolve(Shown)?.Data?.Snow ?? 0) : 0f;
            bool nightPlace = Shown != null && (Places.PlaceLookApplier.Resolve(Shown)?.Data?.Night ?? false);
            _torchesWanted = global::Hacs.Viewer.Showcase.Fx.FireRules.TorchesFor(l.Torches, nightPlace);
            // (round 5: the Night family's places are electric (the subway, the arena, the port): their key light is their own lamps, no flames stand round the fight)
            if (Shown != null && Places.PlaceLookApplier.Resolve(Shown)?.Family == Places.PlaceFamilies.Night) _torchesWanted = 0;
            while (_torches.Count < _torchesWanted)
            {
                var o = new GameObject("Showcase torch " + _torches.Count) { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(transform, false);
                var light = o.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.58f, 0.24f);
                light.intensity = 9f;
                light.range = 16f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.95f;
                light.shadowBias = 0.03f;
                light.shadowNormalBias = 0.3f;
                _torches.Add(light);
            }
            for (int i = 0; i < _torches.Count; i++) _torches[i].enabled = p.Torches && i < _torchesWanted;
            // the sun's lens flare: a bright core and a few ghosts, only while the sun is up in the look and the profile has it
            EnsureFlare();
            if (_flare != null) _flare.SetActive(p.Flare && l.SunElevation < 40f && _torchesWanted == 0);
            // (lane 5: the quality step's renderer, shadows and post over the look's)
            _quality?.Apply(p, new[] { _tuneVolume != null ? _tuneVolume.sharedProfile : null, LookProfile(_look) }, sun, DrawingRenderer);
        }

        private Volume _finishVolume;

        /// <summary>
        /// (live1) The weather's finish's HDR over the look's post (PlaceWeatherLook.Tone, Bloom, Lift/Gamma/Gain, ShadowsCool, HighlightsWarm): a volume over the tuning's,
        /// its components overriding only what the finish names. None: no weight.
        /// </summary>
        private void ApplyFinishPost(Places.PlaceWeatherLook f)
        {
            if (_finishVolume == null)
            {
                var o = new GameObject("Showcase weather finish") { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(transform, false);
                _finishVolume = o.AddComponent<Volume>();
                _finishVolume.isGlobal = true;
                _finishVolume.priority = 40;
                var made = ScriptableObject.CreateInstance<VolumeProfile>();
                made.hideFlags = HideFlags.DontSave;
                made.Add<Tonemapping>(false);
                made.Add<Bloom>(false);
                made.Add<LiftGammaGain>(false);
                made.Add<ShadowsMidtonesHighlights>(false);
                made.Add<WhiteBalance>(false);
                made.Add<ColorCurves>(false);
                _finishVolume.sharedProfile = made;
                _profiles.Add(made);
            }
            VolumeProfile profile = _finishVolume.sharedProfile;
            _finishVolume.weight = f != null ? 1f : 0f;
            if (f == null) return;
            profile.TryGet(out Tonemapping tone);
            tone.active = f.Tone > 0;
            tone.mode.Override(f.Tone == 2 ? TonemappingMode.Neutral : TonemappingMode.ACES);
            profile.TryGet(out Bloom bloom);
            bloom.active = Profile.Bloom && (f.Bloom >= 0f || f.BloomThreshold >= 0f || f.BloomScatter >= 0f);
            bloom.intensity.overrideState = f.Bloom >= 0f; bloom.intensity.value = Mathf.Max(0f, f.Bloom);
            bloom.threshold.overrideState = f.BloomThreshold >= 0f; bloom.threshold.value = Mathf.Max(0f, f.BloomThreshold);
            bloom.scatter.overrideState = f.BloomScatter >= 0f; bloom.scatter.value = Mathf.Clamp01(f.BloomScatter);
            profile.TryGet(out LiftGammaGain lgg);
            lgg.active = f.Lift != 0f || f.Gamma != 0f || f.Gain != 0f;
            lgg.lift.Override(new Vector4(1f, 1f, 1f, f.Lift));
            lgg.gamma.Override(new Vector4(1f, 1f, 1f, f.Gamma));
            lgg.gain.Override(new Vector4(1f, 1f, 1f, f.Gain));
            profile.TryGet(out ShadowsMidtonesHighlights smh);
            smh.active = f.ShadowsCool != 0f || f.HighlightsWarm != 0f;
            smh.shadows.Override(new Vector4(1f - f.ShadowsCool * 0.5f, 1f - f.ShadowsCool * 0.2f, 1f + f.ShadowsCool, 0f));
            float warm = f.HighlightsWarm * (Profile.Volumetric ? 1f : f.WarmUnveiled);
            smh.highlights.Override(new Vector4(1f + warm, 1f + warm * 0.4f, 1f - warm * 0.6f, 0f));
            profile.TryGet(out WhiteBalance wb);
            wb.active = f.OwnBalance;
            wb.temperature.Override(f.Temperature);
            wb.tint.Override(f.Tint);
            // (final: the shade's colour muted, the sunlit colour kept: saturation by luminance, from 1 - ShadeMute at black to whole at ShadeMuteTo)
            profile.TryGet(out ColorCurves curves);
            curves.active = f.ShadeMute > 0f;
            if (curves.active)
            {
                string made = f.ShadeMute + "|" + f.ShadeMuteTo;
                if (made != _shadeMuteMade)
                {
                    _shadeMuteMade = made;
                    float to = Mathf.Clamp(f.ShadeMuteTo, 0.02f, 0.98f);
                    var curve = new AnimationCurve(new Keyframe(0f, 0.5f * (1f - Mathf.Clamp01(f.ShadeMute)), 0f, 0f), new Keyframe(to, 0.5f, 0f, 0f), new Keyframe(1f, 0.5f, 0f, 0f));
                    curves.lumVsSat.Override(new TextureCurve(curve, 0.5f, false, new Vector2(0f, 1f)));
                }
            }
        }
        private string _shadeMuteMade;

        // SSAO's intensity (URP keeps its settings internal: set by reflection, as the builder sets the asset's)
        private static System.Reflection.FieldInfo _aoSettings, _aoIntensity;
        private static System.Reflection.FieldInfo _aoRadius;
        private static float _aoRadiusOwn = -1f;
        /// <summary>The phone's occlusion (ShowcaseOcclusion) as a share of the finish's strength (-hacsKnob ShowcaseDirector.PhoneAo=0: none).</summary>
        public static float PhoneAo = 0.8f;

        /// <summary>The renderer the pipeline in force draws with: the tier's (the phone's has features of its own), else the director's.</summary>
        private UniversalRendererData DrawingRenderer
        {
            get
            {
                if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp && urp.rendererDataList.Length > 0 && urp.rendererDataList[0] is UniversalRendererData data) return data;
                return rendererData;
            }
        }

        private static void SetAo(ScreenSpaceAmbientOcclusion ssao, float intensity, float radius = 0f)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            _aoSettings ??= typeof(ScreenSpaceAmbientOcclusion).GetField("m_Settings", any);
            object settings = _aoSettings?.GetValue(ssao);
            if (settings == null) return;
            _aoIntensity ??= settings.GetType().GetField("Intensity", any);
            _aoIntensity?.SetValue(settings, intensity);
            _aoRadius ??= settings.GetType().GetField("Radius", any);
            if (_aoRadius == null) return;
            if (_aoRadiusOwn < 0f) _aoRadiusOwn = (float)_aoRadius.GetValue(settings);
            _aoRadius.SetValue(settings, radius > 0f ? radius : _aoRadiusOwn);
        }

        /// <summary>The profile's tone curve, and its exposure, saturation and contrast added to the look's grade (F2).</summary>
        private void ApplyGrade()
        {
            if (_switchTone == null || _switchAdjust == null) return;
            _switchTone.mode.Override(Profile.NeutralTone ? TonemappingMode.Neutral : TonemappingMode.ACES);
            float exposure = 0, saturation = 0, contrast = 0;
            Color filter = Color.white;
            if (LookProfile(_look) is VolumeProfile lookOwn && lookOwn.TryGet(out ColorAdjustments own))
            {
                exposure = own.postExposure.value; saturation = own.saturation.value; contrast = own.contrast.value; filter = own.colorFilter.value;
            }
            // (L0: a place that is not its family's root: the weathers' grades moved, the place's less the root's; nothing at a root)
            Places.PlaceLookApplier.Grade(_look, Shown, ref exposure, ref contrast, ref saturation, ref filter);
            _exposureBase = exposure + Profile.Exposure;
            _switchAdjust.postExposure.Override(_exposureBase + _meter + _key);
            ExposureNow = _switchAdjust.postExposure.value;
            // (12-21: and where the fill is balanced to the page's sky (SunOverSky) the page's colour: the kept look's contrast (30, in the log) and ACES spread each
            // channel's distance from the grey about twice as far as the page's own curve (post.js: a contrast of 1.28), so the page's grey steppe at Tumu drew ochre
            // (saturation 0.31 against the page's 0.17) and Canton's grass and Sanyuanli's a richer green than the page's (0.82 and 0.74 against 0.75 and 0.52))
            if (SunOverSky > 0) saturation += Profile.BalancedSaturation;
            _switchAdjust.saturation.Override(Mathf.Clamp(saturation + Profile.Saturation, -100f, 100f));
            _switchAdjust.contrast.Override(Mathf.Clamp(contrast + Profile.Contrast, -100f, 100f));
            _switchAdjust.colorFilter.Override(filter);
            TuneGrade();
        }

        // (F2: the volumetric light put in the view camera's frame, its air the look's, lit by this frame's sun)
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: urp");
            BeginCamera(context, camera);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Bytes("render: director camera");
        }

        private void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            // (final: a weather that opens the fight in a pool of sun drifts its clouds by the fight's own clock, so every fight opens the same)
            if (_gobo != null && sun != null) _gobo.Drift(sun, _gobo.Opened && viewer != null && viewer.Playback != null ? viewer.Playback.Time : Time.time);
            if (viewer != null && camera == viewer.ViewCamera && RenderSettings.fog) FogNow(camera.transform.position.y);
            // (lane 4: a staged place's tall pieces between the lens and the fight draw their shadows only)
            Places.PlaceWorksStand works = _stage?.Works ?? _works;
            if (_begun && viewer != null && camera == viewer.ViewCamera && ((_stage?.Dressing ?? _ringCrowd) != null || works != null))
            {
                Vector3 eye = camera.transform.position;
                Vector3 aim = _shot == ShotKind.Orbit ? eye + camera.transform.forward * Mathf.Max(2f, (eye.y - 1f) / Mathf.Max(0.05f, -camera.transform.forward.y)) : _aim;
                if (_shot == ShotKind.Orbit && camera.transform.forward.y > -0.05f) aim = eye + camera.transform.forward * 20f;
                // (final: the two kits judged together, what stands on a hidden piece of either going with it)
                if (works != null) works.ClearView(eye, aim, _stage?.Dressing ?? _ringCrowd);
                else (_stage?.Dressing ?? _ringCrowd)?.ClearView(eye, aim);
            }
            // (next20: the weather's shafts in the screen, the storm's break streaked toward the eye: only where its finish asks)
            if (_begun && viewer != null && camera == viewer.ViewCamera && _shafts != null && _shafts.Ready && OpenAir
                && Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook rays && rays.ScreenShafts > 0f)
                _shafts.Enqueue(camera, sun, rays.ScreenShafts, RenderSettings.fogColor.linear);
            // (the phone's occlusion, its own; a PC at a Low picture draws with the phone's renderer and keeps none, as it was)
            if (_begun && viewer != null && camera == viewer.ViewCamera && _occlusion != null && _occlusion.Ready && Profile.Ssao && Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone
                && !Places.PlaceLookApplier.LoweredForPicture && !Places.PlaceLookApplier.CapsFor(Shown).NoSsao)
            {
                Places.PlaceWeatherLook shade = OpenAir ? Places.PlaceLookApplier.GroundKit(Shown) : null;
                _occlusion.Enqueue(camera, (shade != null && shade.Ao >= 0f ? shade.Ao : Profile.Ao) * PhoneAo, shade != null && shade.AoRadius > 0f ? shade.AoRadius : ShowcaseOcclusion.RadiusMost);
            }
            // (live3: the land's aerial perspective, where the weather's finish asks for it)
            // (12-26: and in every open air by day, at least the weather's own (WeatherPresets.AirTaken): what the finish's haze and the fog leave missing of it. The pass
            // is over the finished picture, so trees, grass, water, horses and men all stand in the same air whatever shader drew them)
            if (_begun && viewer != null && camera == viewer.ViewCamera && _aerial != null && _aerial.Ready && OpenAir)
            {
                Places.PlaceWeatherLook ap = Places.PlaceLookApplier.GroundKit(Shown) ?? Places.PlaceWeatherLook.Kit;
                float hazeGain = AerialGain(ap);
                float hr = 1f, hg = 1f, hb = 1f;
                ap.HazeColour(ref hr, ref hg, ref hb);
                _aerial.Enqueue(camera, new Vector4(hazeGain, ap.AerialAir, ap.AerialLight * (NightNow && !Places.PlaceWeatherLook.IsNight(ap) ? NightAerial : 1f), ap.AerialShare),
                    new Vector4(ap.SkyRed * hr, hg, ap.SkyBlue * hb, ap.AerialSky),
                    new Vector4(ap.Mist, ap.MistHeight, GroundAt(Vector3.zero) + ap.MistFloor, ap.AerialSkyRise));
            }
            else if (viewer != null && camera == viewer.ViewCamera) ShowcaseAerial.NoSky();
            if (!_begun || viewer == null || camera != viewer.ViewCamera || _volumetric == null || !_volumetric.Ready || !Profile.Volumetric) return;
            ShowcaseLook l = LookHere(_lookHere3);
            ShowcaseAir air = l.Air;
            if (air.Extinction <= 0) return;
            if (OpenAir)
            {
                // the place's own haze (the env's uEnvHaze: its green light's extinction at the ground, w one over its height), times the look's share of it
                Vector4 haze = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Haze);
                air.Extinction *= haze.y * Places.PlaceLookApplier.MarchShare(_look, Shown);
                // (next18: a weather's finish thickens the lit air its shafts stand in: the storm's break, its sun through the cloud's gaps in columns of haze)
                if (Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook shafts && shafts.Shafts > 0f) air.Extinction *= shafts.Shafts;
                if (haze.w > 1e-5f) air.Height = 1f / haze.w;
            }
            // (L0: off the open air, a look whose air is a share of the place's haze takes the place's own from its data, not the share as 1/m)
            else air = Places.PlaceLookApplier.AirOffTheOpenAir(l, Shown);
            // (air too thin to see a shaft in over the march: not drawn)
            if (air.Extinction * air.Reach < 0.02f) return;
            // (F4: the mist's own light in the shade is the look's fog colour, as the eye sees it: linear here)
            // (12-21: under the page's balanced sky it is that sky's horizon in the director's light, as the men's fog is: the family's cream laid a warm veil over Tumu)
            Color sky = _domeGain != 1f && OpenAir ? _pageHorizon * _domeGain : FogOr(Places.PlaceLookApplier.WeatherLook(Shown), l.FogColour).linear;
            // (next20: the march's air lit in the weather's haze colour, as the men's fog is: the blue hour's, not the night table's green)
            if (OpenAir && Places.PlaceLookApplier.WeatherLook(Shown) is Places.PlaceWeatherLook hazeLook) hazeLook.HazeColour(ref sky.r, ref sky.g, ref sky.b);
            // (L0: the tier's march: the iPhone's at most 24 steps at half resolution)
            Places.PlaceCaps caps = Places.PlaceLookApplier.CapsFor(Shown);
            if (caps.MarchSteps > 0) air.Steps = Mathf.Min(air.Steps, caps.MarchSteps);
            _volumetric.Set(air, sun, sky, GroundAt(camera.transform.position), Profile.VolumetricStrength);
            _volumetric.Half = Profile.VolumetricHalf || caps.MarchHalf;
            _volumetric.Enqueue(camera);
        }

        private void EnsureFlare()
        {
            if (_flare != null || sun == null) return;
            var data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            data.hideFlags = HideFlags.DontSave;
            // a glint, not a disc (slice F1): a small hot core with six thin rays falling off fast, (F1 had two faint ghosts across the frame; F2 dropped them)
            const int size = 128;
            var star = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var ghostDot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - (size - 1) * 0.5f) / (size * 0.5f), dy = (y - (size - 1) * 0.5f) / (size * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 260f) + 0.25f * Mathf.Exp(-r * 18f);
                    float angle = Mathf.Atan2(dy, dx);
                    float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 3f)), 60f) * Mathf.Exp(-r * 5.5f) * 0.55f;
                    float a = Mathf.Clamp01((core + rays) * Mathf.Clamp01((1f - r) * 4f));
                    star.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            star.Apply();
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16f;
                    float a = Mathf.Clamp01(1f - d);
                    ghostDot.SetPixel(x, y, new Color(1, 1, 1, a * a * 0.6f));
                }
            ghostDot.Apply();
            var glint = new LensFlareDataElementSRP { lensFlareTexture = star, localIntensity = 1.1f, uniformScale = 0.42f, blendMode = SRPLensFlareBlendMode.Additive, tint = new Color(1f, 0.88f, 0.7f), allowMultipleElement = false, position = 0f, rotation = 12f };
            // (F2: the glint alone: the ghosts read as a pale disc lying on the ground in the wood's shots)
            data.elements = new[] { glint };
            _flareMade.Add(data); _flareMade.Add(star); _flareMade.Add(ghostDot);
            _flare = new GameObject("Showcase lens flare") { hideFlags = HideFlags.DontSave };
            _flare.transform.SetParent(sun.transform, false);
            var flare = _flare.AddComponent<LensFlareComponentSRP>();
            flare.lensFlareData = data;
            flare.intensity = 1f;
            flare.attenuationByLightShape = false;
            flare.useOcclusion = true;
            flare.occlusionRadius = 0.25f;
        }

        /// <summary>Stand the torches where they are planted (<see cref="global::Hacs.Viewer.Showcase.Fx.TorchPosts"/>), a man's height and a half up; how they burn is the fire's (FireFx.Update).</summary>
        private void PlaceTorches(Vector3 centre, float radius)
        {
            int lit = 0;
            for (int i = 0; i < _torches.Count; i++) if (_torches[i].enabled) lit++;
            _posts.Update(centre, radius, lit, _upright, _lens, _lensWay);
            for (int i = 0, k = 0; i < _torches.Count; i++)
            {
                if (!_torches[i].enabled) continue;
                Vector3 foot = _posts.At[k++];
                _torches[i].transform.position = new Vector3(foot.x, GroundAt(foot) + 2.3f, foot.z);
            }
        }
        private readonly global::Hacs.Viewer.Showcase.Fx.TorchPosts _posts = new global::Hacs.Viewer.Showcase.Fx.TorchPosts();
        private readonly System.Collections.Generic.List<Vector3> _upright = new System.Collections.Generic.List<Vector3>();

        // ---- the shots

        /// <summary>(final) The kicked dust's colour: the ground's soil taken this share toward white, and its thickness (the colour's alpha).</summary>
        public static float DustPale = 0.3f, DustThin = 0.46f;

        /// <summary>(final) How much the ground at <paramref name="place"/> gives when kicked (0..1): the page's looseness (ImpactRules.LooseOf), or a place's own
        /// kicked stuff (PlaceDress.Kicked: snow's powder), as loose as trodden earth.</summary>
        public static float KickedAmount(string place) =>
            Mathf.Max(global::Hacs.Viewer.Showcase.Fx.ImpactRules.LooseOf(place), place != null && Places.PlaceDress.For(place).Kicked != null ? 0.45f : 0f);

        /// <summary>After the viewer has placed its orbit camera: put a cinematic shot's camera in its place and set its depth of field.</summary>
        private void Place(BattleViewer v)
        {
            PlaceAll(v);
            // (once the frame's own camera is placed, the chase's, a shot's or a held one: before it the lens is still the viewer's default, and the snow fell round that one,
            // its near flakes a patch of fine dots half a field off)
            _weather?.Storm(_storm != null ? (float)_storm.Strength(v.Playback.Time) : -1f);
            // (the shore's: the sea rises with the storm's gusts)
            Places.PlaceSea.Squall = _storm != null ? (float)_storm.Strength(v.Playback.Time) : -1f;
            _weather?.Update(v.Playback.Time, v.ViewCamera);
            Lightning(v.Playback.Time);
            _lens = v.ViewCamera.transform.position;
            _lensWay = v.ViewCamera.transform.forward;
        }
        private Vector3 _lens, _lensWay = Vector3.forward;

        private void PlaceAll(BattleViewer v)
        {
            LoadLap.FramePlaced();
            if (_dust != null)
            {
                // (in the open air the dust is the field's soil, and seeds and chaff go up with it off the grass)
                bool open = OpenAir;
                _dust.Seeds = open;
                _dust.Colour = open ? new Color(0.50f, 0.42f, 0.30f, 0.42f) : new Color(0.66f, 0.58f, 0.44f, 0.5f);
                if (_stage != null)
                {
                    Places.PlaceDress dress = Places.PlaceDress.For(_stage.Key);
                    // (final: the dust is the ground's own: its bare soil as the place draws it (warmed with it), paled as fine dust is; seeds only off a sward)
                    if (KickedAmount(_stage.Key) > 0.02f && dress.Kicked == null)
                    {
                        Color soil = Places.PlaceLookApplier.Warmed(_stage.Key, Places.PlaceGround.ColoursOf(Places.PlaceGround.DressedLand(_stage.Key, _stage.Family))[Places.PlaceGround.Soil]);
                        soil = Color.Lerp(soil, Color.white, DustPale);
                        _dust.Colour = new Color(soil.r, soil.g, soil.b, DustThin);
                    }
                    if (dress.BladeShare < 0.3) _dust.Seeds = false;
                    // (snow: white powder, no chaff)
                    if (dress.Kicked is float[] kicked) { _dust.Colour = new Color(kicked[0], kicked[1], kicked[2], kicked[3]); _dust.Seeds = false; }
                }
                if (_colosseum != null) { _dust.Colour = ColosseumLook.DustColour; _dust.Seeds = false; }
                _dust.Amount = _stage != null ? KickedAmount(_stage.Key) : _colosseum != null ? 1f : 0.45f;
                _dust.Light = ShowcaseDust.LightOf();
                global::Hacs.Viewer.Showcase.Fx.ImpactFx.DustGain = _colosseum != null ? ColosseumLook.DustGain : 1f;
                global::Hacs.Viewer.Showcase.Fx.ImpactFx.DustWide = _colosseum != null ? ColosseumLook.DustWide : 1f;
                global::Hacs.Viewer.Showcase.Fx.ImpactFx.DustLong = _colosseum != null ? ColosseumLook.DustLong : 1f;
                // (F2: wet ground raises no dust: the env's wetness, uEnvWet.x, the mist's 0.35 in Sekigahara's wood)
                _dust.On = Profile.Dust && !(open && Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Wet).x > 0.2f);
            }
            global::Hacs.Viewer.Showcase.Fx.FxCost.Skip();
            _dust?.Update(v);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("dust");
            _leaves?.Update(v, v.ViewCamera, GroundAtFn);
            // (a fallen standard's cloth lies on the drawn ground)
            global::Hacs.Viewer.FlagCloths.Ground = GroundAtFn;
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("leaves");
            _forest?.Draw(v.Playback.Time, ForestLook);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("forest");
            _colosseum?.Draw(v.Playback.Time, ColosseumLook);
            _sparks?.Update(v.Playback.Time, v.Drawn);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("sparks");
            if (_campWind != null) _campWind.Step(v.Playback.Time);
            if (v.Drawn != null)
            {
                Vector3 among = Vector3.zero; int men = 0;
                // (a live duel: the men still in it or not, so a man put out does not move the probe to the other, a take of six long frames at the knockout)
                for (int i = 0; i < v.Drawn.FighterCount; i++) if (Live != null || FrameFlags.State(v.Drawn.Flags[i]) != FrameFlags.Out) { among += v.Drawn.Particle(i, P.Pelvis); men++; }
                if (ProbeMan >= 0 && ProbeMan < v.Drawn.FighterCount) FollowProbe(v.Drawn.Particle(ProbeMan, P.Pelvis));
                else if (men > 0) FollowProbe(among / men);
            }
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("probe");
            // (FX-B: the blood and the marks of harm, from the record and its wounds file)
            // (the sand drinks blood dark and dries it brown; every other place keeps the page's tone)
            global::Hacs.Viewer.Showcase.Blood.BloodLook.SoakShade = _colosseum != null ? ColosseumLook.BloodShade : 1f;
            global::Hacs.Viewer.Showcase.Blood.BloodLook.SoakBrown = _colosseum != null ? ColosseumLook.BloodBrown : 0f;
            (BloodFx ??= new global::Hacs.Viewer.Showcase.Blood.ShowcaseBlood(transform)).Update(v.Source, v.Playback.Time, v.ViewCamera);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("blood");
            // (lane 5: the gun smoke and the weather, by the fight's time; the sun's shadow reach for the battle camera)
            _smoke?.Update(v.Source, v.Playback.Time, v.Drawn);
            // (12-24: the men's breath in the cold, from the weather: any place whose weather is cold)
            if (_weather != null && (_weather.Plan.Cold || _breath != null))
                (_breath ??= new global::Hacs.Viewer.Showcase.Fx.BreathFx(transform)).Update(v.Source, v.Drawn, v.Playback.Time, v.ViewCamera, _weather.On && _weather.Plan.Cold, global::Hacs.Viewer.Showcase.Fx.WeatherRules.WindAt(_weather.Plan, v.Playback.Time), _dust, v.Bodies);
            _quality?.Frame(v.ViewCamera, v.Drawn);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("smoke+weather");
            if (_torches.Count > 0 && v.Drawn != null)
            {
                Vector3 c = Vector3.zero;
                FrameBuffer f = v.Drawn;
                _upright.Clear();
                for (int i = 0; i < f.FighterCount; i++) if (FrameFlags.State(f.Flags[i]) != FrameFlags.Out) { Vector3 at = Flat(f.Particle(i, P.Pelvis)); _upright.Add(at); c += at; }
                if (_upright.Count > 0)
                {
                    c /= _upright.Count;
                    float reach = 0;
                    for (int i = 0; i < _upright.Count; i++) reach = Mathf.Max(reach, (_upright[i] - c).magnitude);
                    PlaceTorches(c, Mathf.Clamp(reach + 3.2f, 4f, 9f));
                }
            }
            // (lane 5, round 2: a replay with no cut (a still, the Colosseum demo, the flagship's frames) strikes the record's impacts too: the sparks, the dust
            // and mud, from its events, as a cut and a live fight do; the blows' puffs and sweat are HitFx's, the blood FX-B's)
            if (ReplayImpacts && Live == null && Cut == null && v.Source != null && !(v.Source is LiveJsFrames))
            {
                if (ImpactFx == null || !ImpactFx.Plays(v.Source)) { ImpactFx?.Destroy(); ImpactFx = global::Hacs.Viewer.Showcase.Fx.ImpactFx.Attach(this, null); }
                ImpactFx.Update(v.Playback.Time, v.Drawn);
            }
            // (round 3: a lap each, so a bench tells them apart; the impacts' worst is a replay's first frame, its plan built over the whole record)
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("impacts");
            // (lane 5, round 3: the place's fords and fire points (U-PLACEFX: IFrameSource.PlaceFx, None for a replay that was not given them), read when it changes)
            PlaceFx(v.Source);
            // (lane 5, round 2: the torches burn (flame, embers, smoke by step, the light flickering with the flame), the fords splash, the landed blows puff)
            if (_fire != null)
            {
                _fire.SetQualityIfChanged(global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Spec.Quality);
                _fire.GroundAt = GroundAtFn;
                // (final: the place's own fires and smoke, a siege's: stood with its dressing, gone with it)
                if (!ReferenceEquals(_firePlace, _stage?.Dressing))
                {
                    _firePlace = _stage?.Dressing;
                    _fire.ClearPlace();
                    if (_firePlace != null) foreach (Places.PlaceDressing.Burning b in _firePlace.Fires) _fire.AddPlace(b.At, b.Fire, b.Column, b.Smoke, b.Glow, b.Thick);
                }
                // (live11: a night finish's torches stronger and wider (the blue hour's: the men near the fire warmly lit, as the references' people near a lamp are))
                Places.PlaceWeatherLook fireLook = OpenAir ? Places.PlaceLookApplier.WeatherLook(Shown) : null;
                float torchGain = fireLook != null ? fireLook.Torches : 1f;
                _fire.Update(_torches, v.Playback.Time, v.ViewCamera.transform.position, global::Hacs.Viewer.Showcase.Fx.FireRules.TorchIntensity * torchGain, fireLook != null && fireLook.TorchReach > 0f ? fireLook.TorchReach : Mathf.Sqrt(torchGain),
                    _switchAdjust != null ? _switchAdjust.postExposure.value : -99f, _lyingSnow, _upright);
            }
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("fire");
            if (_splash != null) { _splash.Particles = global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Particles; _splash.Update(v.Playback.Time, v.Drawn, GroundAtFn); }
            // (wet and water: every man's wetness by the weather's rain, the place's water and its fires, read only; drips, wading and wet prints near the camera)
            if (_wet != null)
            {
                bool falls = _weather != null && _weather.On;
                _wet.Update(v.Drawn, (float)v.Playback.Time, v.ViewCamera, GroundAtFn, falls && _weather.Plan.Fall == global::Hacs.Viewer.Showcase.Fx.FallKind.Snow ? _weather.Plan.Share : 0f,
                    Shader.GetGlobalVector(global::Hacs.Viewer.Env.EnvGlobals.Wet).x, _weather != null ? Mathf.Clamp01(_weather.Plan.AirSpeed / 12f) : 0f, _torches, v.Bodies, _splash, global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Particles, Live != null && Holding ? HoldEye : (Vector3?)null);
            }
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("water");
            if (_hits != null) { _hits.Particles = global::Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Particles; _hits.Update(v.Source, v.Playback.Time); }
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("hits");
            if (Cut != null) { PlaceCut(v); Meter(v.ViewCamera, Cut.Camera(CutTime, 1f / 30f).First); return; }
            if (Live != null && _motionBlur != null)
            {
                // (slice V1: the page's shutter of 1/120 s whatever the frame rate: URP's intensity is a share of the frame's own motion)
                float frameSeconds = Live.FixedDt > 0 ? Live.FixedDt : Mathf.Max(1e-3f, Time.unscaledDeltaTime);
                _motionBlur.intensity.Override(Mathf.Min(0.5f, (1f / 120f) / frameSeconds));
            }
            // (a live game's camera held where the caller put it (a proof's fixed view, the same in every build): over the follow and the shots)
            if (Live != null && Holding) { PlaceHeld(v.ViewCamera); Meter(v.ViewCamera, HoldFirst); HoldFirst = false; _quality?.Frame(v.ViewCamera, v.Drawn); return; }   // (live1: and the shadows' reach for the held eye: the wide stills' stood at the least, 70 m)
            // (round 21: the mouse's camera, as the page's: read once a frame, before the camera is placed)
            if (Live != null && PhotoEye != null && PhotoEye(v.ViewCamera, GroundAt)) { PhotoFocus(v.ViewCamera, v.Drawn); Meter(v.ViewCamera, false); LiveFx(v); global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("camera+fx"); return; }
            MouseCamera.Gesture gesture = MouseInput ? _mouse.Step(ReadPointer(), Time.unscaledTime) : new MouseCamera.Gesture { Zoom = 1f };
            if (Live != null && Live.Played) { PlayMouse(v, gesture); PlayCamera(v); LiveFx(v); ArtDrama(v.ViewCamera); Breathe(v.ViewCamera); global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("camera+fx"); return; }
            if (WatchMouse(v, gesture)) { LiveFx(v); Breathe(v.ViewCamera); global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("camera+fx"); return; }
            if (ChaseCamera(v)) { LiveFx(v); ArtDrama(v.ViewCamera); Breathe(v.ViewCamera); global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("camera+fx"); return; }
            LiveShot(v);
            Meter(v.ViewCamera, _snapShot);
            FrameBytes.Mark("camera: the shot chosen");
            ShotMeter.Start();
            PlaceShot(v);
            FrameBytes.Mark("camera: placed");
            ShotMeter.Stop();
            LiveFx(v);
            Breathe(v.ViewCamera);
            global::Hacs.Viewer.Showcase.Fx.FxCost.Lap("camera+fx");
        }

        /// <summary>Slice LS3: the live fight's sparks, dust and camera feel, after the camera is placed (the plan grows with the fight's frames).</summary>
        /// <summary>Slice V2: the live duel's small effects (Fx/Impact/LiveExtras.cs), made with the first bout.</summary>
        public global::Hacs.Viewer.Showcase.Fx.LiveExtras Extras { get; private set; }
        private Action<float[], float[], int, float> _artBlood;

        private void LiveFx(BattleViewer v)
        {
            if (Live == null || ImpactFx == null || !ImpactFx.IsLive || v.Source == null) return;
            FrameBytes.Mark("camera: placed");
            ImpactFx.Update(v.Playback.Time, v.Drawn);
            ImpactFx.ApplyLiveFeel(v.ViewCamera, Live.Now);
            FrameBytes.Mark("impacts, live");
            // (slice V2: the page's small effects the frames alone do not give: the sweat off a blow, the blood on the blade, the blades' glints, the mist and the art's gleam and burst)
            _artBlood ??= (at, way, count, speed) => BloodFx?.Player?.Blood.Spawn(at[0], at[1], at[2], way[0], way[1], way[2], count, speed);
            Extras?.Update(v, Live, sun, ImpactFx, _artBlood);
            FrameBytes.Mark("extras");
        }

        private void PlaceShot(BattleViewer v)
        {
            if (_shot == ShotKind.Orbit) return;
            FrameBuffer frame = v.Drawn;
            IFrameSource source = v.Source;
            if (frame == null || source == null) return;
            if (_lastFrame >= 0 && Mathf.Abs(frame.Frame - _lastFrame) > 90) _snapShot = true;
            _lastFrame = frame.Frame;

            // who is in the shot: the first man up of each corner, and the opposite man nearest him; the fight's centre and the two armies'
            Vector3 centre = Vector3.zero, red = Vector3.zero, blue = Vector3.zero;
            int up = 0, redUp = 0, blueUp = 0, a = -1;
            float spread = 0;
            // (slice V1: a live duel keeps the man who is out in the shot, as the page's watch camera does (watchcam.js framingWeights hold while fewer than two fight):
            // the camera never leaves the fallen man for the winner's sword hand)
            bool keepOut = Live != null && frame.FighterCount <= 2;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (!keepOut && FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                Vector3 p = frame.Particle(i, P.Pelvis);
                centre += p; up++;
                if (source.Fighter(i).Corner == 0) { red += p; redUp++; if (a < 0) a = i; }
                else { blue += p; blueUp++; }
            }
            if (up == 0) return;
            centre /= up;
            for (int i = 0; i < frame.FighterCount; i++)
                if (keepOut || FrameFlags.State(frame.Flags[i]) != FrameFlags.Out) spread = Mathf.Max(spread, Flat(frame.Particle(i, P.Pelvis) - centre).magnitude);
            if (redUp > 0) red /= redUp; else red = centre;
            if (blueUp > 0) blue /= blueUp; else blue = centre;
            int b = -1;
            if (a >= 0)
            {
                float best = float.MaxValue;
                Vector3 pa = frame.Particle(a, P.Pelvis);
                for (int i = 0; i < frame.FighterCount; i++)
                {
                    if ((!keepOut && FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) || source.Fighter(i).Corner == source.Fighter(a).Corner) continue;
                    float d = Flat(frame.Particle(i, P.Pelvis) - pa).sqrMagnitude;
                    if (d < best) { best = d; b = i; }
                }
            }
            // (a battle, more than two men: the shots frame the nearest pair of foes, where the armies meet, not the first man of the red army and his nearest foe:
            // at Agincourt that pair stood 40 m apart, the shot alongside aimed at the empty ground between the armies from 55 m off and the close shot at one pike's
            // end. The pair held until another is a metre nearer, so the camera does not hunt along the line; while no pair is within EngagedGap the armies have
            // not met and the shot is the wide of both)
            ShotKind shot = _shot;
            float trackSpread = spread;
            bool battle = frame.FighterCount > 2 && !keepOut;
            // (round 18: the men in a grid built once a frame (the viewer's own, ShotGrid), and the pair, its men about it and the lens's clearance looked at again
            // only every ShotEvery frames, the lens eased between: round 17 scanned all 500 men several times a frame and pairs of them once, 5 to 7 ms a frame
            // on the main thread at custom500, the sim's thread starved)
            bool fresh = false;
            if (battle)
            {
                _grid.Build(frame, source);
                fresh = _snapShot || ++_shotTick >= ShotEvery || PairGap(frame, _pairA, _pairB) < 0f;
                if (fresh) _shotTick = 0;
            }
            if (battle && fresh)
            {
                float held = PairGap(frame, _pairA, _pairB);
                float best = _grid.NearestFoes(frame, EngagedGap * 2f, out int ba, out int bb);
                if (ba >= 0 && (held < 0f || best < held - 1f))
                {
                    // (round 19: a new pair far from where the lens looks is cut to, not swung to: the eased swing across the field was the whole frame's smear)
                    Vector3 to = (frame.Particle(ba, P.Pelvis) + frame.Particle(bb, P.Pelvis)) * 0.5f;
                    if (_pairA >= 0 && !_snapShot && Flat(to - _aim).magnitude > CutAway && Time.unscaledTime - _cutAt >= ShotHold) _snapShot = true;
                    _pairA = ba; _pairB = bb; held = best;
                }
                _engaged = held >= 0f && held <= EngagedGap;
                _hot = _grid.Thickest(frame, LocalReach, out _hotCentre, out _hotSpread, out _hotRed, out _hotBlue);
                _trackSpread = _pairA >= 0 && held >= 0f ? _grid.ReachAbout(frame, (frame.Particle(_pairA, P.Pelvis) + frame.Particle(_pairB, P.Pelvis)) * 0.5f, LocalReach) : spread;
            }
            if (battle && _pairA >= 0 && PairGap(frame, _pairA, _pairB) >= 0f)
            {
                a = _pairA; b = _pairB;
                if (!_engaged && (shot == ShotKind.Tracking || shot == ShotKind.LowClose || shot == ShotKind.OverShoulder)) shot = ShotKind.Wide;
                // (the shot alongside stands off by the men about the pair, not by the whole field's spread: 37 m of it put the lens 60 m back)
                // (round 19: eased toward the spread looked at every ShotEvery frames, not stepped to it: its steps were the lens's dolly kicks)
                if (_snapShot) { _spreadShown = _trackSpread; _spreadVelocity = 0f; }
                _spreadShown = Mathf.SmoothDamp(_spreadShown, _trackSpread, ref _spreadVelocity, 0.4f, float.MaxValue, Time.unscaledDeltaTime);
                trackSpread = _spreadShown;
            }
            else if (battle && (shot == ShotKind.Tracking || shot == ShotKind.LowClose || shot == ShotKind.OverShoulder)) shot = ShotKind.Wide;   // (no foes within twice EngagedGap: not met)
            // (round 19: a battle's shot changing between the wide and the pair's shots is a cut, not a 20 m swoop)
            if (battle && shot != _drawnShot && _drawnShot != ShotKind.Orbit) _snapShot = true;
            _drawnShot = battle ? shot : ShotKind.Orbit;
            bool snapNow = _snapShot;
            Vector3 pa2 = a >= 0 ? frame.Particle(a, P.Pelvis) : centre, pb2 = b >= 0 ? frame.Particle(b, P.Pelvis) : centre + Vector3.right;
            Vector3 axis = Flat(pb2 - pa2);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.right;
            axis.Normalize();
            if (battle)
            {
                // (round 19: a battle's pair stand a metre or two apart and turn about each other, and the shots stand off to the side of the line between them: that
                // line, followed as it was, swung the lens round them several times a second. It is followed at most AxisTurn degrees a second, either way along it)
                if (_snapShot || _axisShown == Vector3.zero) _axisShown = axis;
                else
                {
                    if (Vector3.Dot(axis, _axisShown) < 0f) axis = -axis;
                    _axisShown = Vector3.RotateTowards(_axisShown, axis, AxisTurn * Mathf.Deg2Rad * Time.unscaledDeltaTime, 0f).normalized;
                }
                axis = _axisShown;
            }
            Vector3 side = new Vector3(axis.z, 0, -axis.x);   // to the right of a man looking down the axis
            // (a staged place stands its walls, towns and camps behind the fight's far side (+z: PlaceDressing, "the cameras look across its axis"): the shots
            // alongside look that way, from the near side, unless the axis runs nearly along z; malta's lens looked out over the empty near side, the walls behind it.
            // Held either way until the side is clearly the wrong one, so the lens does not hop across the men)
            if (battle && _stage?.Dressing != null)
            {
                if (side.z * _sideSign * Backdrop > BackdropTurn) _sideSign = -_sideSign;
                side *= _sideSign;
            }
            Vector3 mid = (pa2 + pb2) * 0.5f;
            Camera camera = v.ViewCamera;

            Vector3 eye, aim;
            float fov, aperture, focal, weight;
            switch (shot)
            {
                case ShotKind.LowClose:
                {
                    float sep = Flat(pb2 - pa2).magnitude;
                    float d = Mathf.Clamp(sep * 0.75f + 1.7f, 2.4f, 5f);
                    aim = mid + Vector3.up * 0.5f;
                    eye = new Vector3(mid.x, Mathf.Min(pa2.y, pb2.y) - 0.5f, mid.z) + side * d + axis * (-0.35f * d);
                    fov = 34f; aperture = 1.2f; focal = 85f; weight = 1f;
                    break;
                }
                case ShotKind.OverShoulder:
                {
                    aim = pb2 + Vector3.up * 0.45f;
                    eye = pa2 - axis * 1.55f + side * 0.45f + Vector3.up * 0.72f;
                    fov = 36f; aperture = 2.0f; focal = 85f; weight = 1f;
                    break;
                }
                case ShotKind.Tracking:
                {
                    // alongside the fight, as it moves: the camera follows with a lag, looking a little ahead of the pair
                    float d = Mathf.Max(6.5f, trackSpread * 1.6f + 5f);
                    aim = mid + Vector3.up * 0.1f;
                    eye = mid + side * d + Vector3.up * 0.2f;
                    fov = 38f; aperture = 2.8f; focal = 55f; weight = 0.9f;
                    if (Live != null && _ended)
                    {
                        // (slice V2, the end of the bout: the page's watch camera keeps both men framed from above the ground's growth (watchcam.js stepAuto, orbitAboveGround);
                        // here the shot alongside comes in and up, looking down on the fallen man over the grass, the winner standing in it, and holds as he walks off)
                        d = Mathf.Clamp(spread * 1.6f + 3.4f, 4.4f, 8.5f);
                        // (the banner lies across the middle of the picture: the men stand under it, the wood over it)
                        aim = mid + Vector3.up * 0.9f;
                        eye = mid + side * d + Vector3.up * (0.7f + 0.2f * d);
                        fov = 36f;
                    }
                    break;
                }
                default:
                {
                    // wide: the two armies side on, from above and well back, the middle in focus and the near and far men soft
                    // (a battle: the thickest of the fighting (ShotGrid.Thickest), not the mean of every man still in, and its own spread)
                    if (battle && _hot) { centre = _hotCentre; spread = _hotSpread; red = _hotRed; blue = _hotBlue; }
                    Vector3 across = Flat(blue - red);
                    if (across.sqrMagnitude < 1f) across = axis; across.Normalize();
                    Vector3 view = new Vector3(across.z, 0, -across.x);
                    if (battle && _stage?.Dressing != null)
                    {
                        if (view.z * _wideSign * Backdrop > BackdropTurn) _wideSign = -_wideSign;
                        view *= _wideSign;
                    }
                    float d = Mathf.Max(22f, spread * 1.9f + 8f);
                    aim = centre;
                    float rise = Mathf.Max(4f, d * 0.13f);
                    fov = 30f;
                    if (_colosseum != null && ColosseumLook != null)
                    {
                        // (lane 4: the Colosseum's sand is 2 Rx by 2 Rz; 22 m off across its short axis stood the lens in the stands, the crowd's backs filling
                        // the frame. Held inside the sand's edge, raised to the podium's top, the lens widened to keep the men as large)
                        float inside = WideInside(centre, view, ColosseumLook.Plan.Rx, ColosseumLook.Plan.Rz) - 1.2f;
                        if (inside < d && inside > 4f)
                        {
                            fov = Mathf.Min(52f, 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(15f * Mathf.Deg2Rad) * d / inside));
                            rise = Mathf.Max(rise, ColosseumLook.Plan.Podium + 1.6f);
                            d = inside;
                        }
                    }
                    else if (battle && _stage == null && source.Arena != null && Hacs.Viewer.Env.Plants.NaturalEdges.Has(Shown))
                    {
                        // (12-20: a floor the viewer rings with its natural edges (NaturalEdges: a wood's three rows from 5 m past the floor's margin) has no open
                        // ground past its margin; Pavia's 69 men put the lens 40 m off across a 20 m floor, inside the wood, the frame all trunks and leaves. Held
                        // inside the floor and its margin, the lens widened to keep the men as large, as in the Colosseum)
                        float inside = BoxInside(centre, view, source.Arena.HalfX + (float)Hacs.Viewer.Land.EnvLie.Margin, source.Arena.HalfZ + (float)Hacs.Viewer.Land.EnvLie.Margin) - 1f;
                        if (inside < d && inside > 4f)
                        {
                            fov = Mathf.Min(52f, 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(15f * Mathf.Deg2Rad) * d / inside));
                            d = inside;
                        }
                    }
                    // (12-22: a field between two woods (Agincourt's walls): seen down its length from behind the player's own men, over their heads, not from inside the trees)
                    double wood = battle ? Places.PlaceWorks.WoodAt(Places.PlaceLookApplier.Level) : double.PositiveInfinity;
                    if (!double.IsInfinity(wood))
                    {
                        Vector3 own = CardCorner == 0 ? red : blue;
                        (double wayX, double wayZ) = Places.PlaceWorks.BetweenWoods(own.x - centre.x, view.z, centre.z, d, wood);
                        view = new Vector3((float)wayX, 0f, (float)wayZ);
                        rise = Mathf.Max(rise, 6.5f);
                    }
                    eye = centre + view * d + Vector3.up * rise;
                    // (12-22: the canal town's wide and the coasts' from where their water lies behind the fight: WaterView)
                    if (battle && Places.WaterView.Has(_stage?.Key))
                    {
                        (Places.P3 over, Places.P3 to) = Places.WaterView.Wide(_stage.Key, new Places.P3(centre.x, centre.y, centre.z), spread);
                        eye = new Vector3((float)over.X, (float)over.Y, (float)over.Z); aim = new Vector3((float)to.X, (float)to.Y, (float)to.Z);
                        fov = (float)Places.WaterView.WideFov;
                    }
                    aperture = 2.2f; focal = 85f; weight = 1f;
                    break;
                }
            }

            // (slice V1: the live watch's camera stands where it sees the men: a side of them the wood leaves open, at the shot's own height and distance)
            if (Live != null) eye = ClearEye(mid + Vector3.up * 1.0f, eye, _snapShot);
            // (round 17: a battle's shot stands clear of the men: outside every man's reach (a horse's, his lance's and banner's with it) and the lens's near plane,
            // turned about the pair or lifted where a man stands in the line of sight; agincourt's close shot stood among the archers, a banner across the lens)
            // (and its close shots from a little over the men's shoulders, not from their knees: the nearest men's bodies go under the frame)
            if (battle && shot != ShotKind.Wide) eye.y = Mathf.Max(eye.y, GroundAt(eye) + BattleEyeHeight);
            if (battle)
            {
                // (round 18: the clearance found every ShotEvery frames, kept as the move it made the eye, and that move put on the shot's eye between)
                if (fresh || shot != _clearShot)
                {
                    // (round 19: the clearance kept while it still clears: found again each time, it hopped between the sides and the steps back that cleared a moving press,
                    // and the eased lens chased it through the men)
                    Vector3 kept = eye + _clearMove;
                    bool keep = !snapNow && shot == _clearShot && Clear(frame, kept, camera.nearClipPlane) && (shot == ShotKind.Wide || !Blocked(frame, source, kept, aim, a, b));
                    if (!keep) { _clearMove = ClearOfMen(frame, source, eye, aim, a, b, camera.nearClipPlane, shot != ShotKind.Wide) - eye; _clearShot = shot; }
                }
                // (round 19: the clearance's move eased toward as well: stepped every ShotEvery frames it kicked the lens's spring a few times a second)
                if (snapNow) { _clearShown = _clearMove; _clearVelocity = Vector3.zero; }
                _clearShown = Vector3.SmoothDamp(_clearShown, _clearMove, ref _clearVelocity, 0.25f, float.MaxValue, Time.unscaledDeltaTime);
                eye += _clearShown;
            }
            // (round 19: a battle's lens whose new place is farther than EyeCutAway from where it stands is cut there: eased, it flew 15 m at 25 m/s)
            if (battle && !_snapShot && (eye - _eye).magnitude > EyeCutAway) _snapShot = true;
            bool snapped = _snapShot;
            if (_snapShot) { _eye = eye; _aim = aim; _eyeVelocity = Vector3.zero; _aimVelocity = Vector3.zero; _snapShot = false; _cutAt = Time.unscaledTime; }
            else if (battle)
            {
                // (round 19: a battle's lens and aim both eased as springs, their speeds carried from frame to frame: the aim's share-a-frame chase started each re-pick's
                // swing at its fastest, a jerk every few frames, and the close shot's 0.12 s whipped the lens round the men)
                _eye = Vector3.SmoothDamp(_eye, eye, ref _eyeVelocity, shot == ShotKind.Wide ? 0.6f : 0.45f, float.MaxValue, Time.unscaledDeltaTime);
                _aim = Vector3.SmoothDamp(_aim, aim, ref _aimVelocity, 0.35f, float.MaxValue, Time.unscaledDeltaTime);
            }
            else
            {
                // (slice V1: the live close shot follows the men's turning about each other as gently as the shot alongside: at 0.12 s it whipped round them)
                float smooth = shot == ShotKind.Tracking || shot == ShotKind.Wide ? 0.45f : Live != null ? 0.4f : 0.12f;
                _eye = Vector3.SmoothDamp(_eye, eye, ref _eyeVelocity, smooth, float.MaxValue, Time.unscaledDeltaTime);
                _aim = Vector3.Lerp(_aim, aim, 1f - Mathf.Pow(0.001f, Time.unscaledDeltaTime));
            }
            Vector3 eyeAt = _eye;
            // (round 19: the eased lens kept out of the men every frame. In a press (men all about the lens, a few metres apart) the level pushes alone left it up to
            // 1.7 m inside a man at custom250, and threw it metres about from frame to frame. It is lifted over the heads of the men whose reach it is in, eased up
            // within a tenth of a second and let down over a second, and only then pushed out of the reach of any man it is still not over)
            if (battle)
            {
                float lift = LiftOver(frame, eyeAt, camera.nearClipPlane);
                if (snapped) { _liftShown = lift; _liftVelocity = 0f; }
                else _liftShown = Mathf.SmoothDamp(_liftShown, lift, ref _liftVelocity, lift > _liftShown ? 0.08f : 1f, float.MaxValue, Time.unscaledDeltaTime);
                eyeAt.y += _liftShown;
                // (lifted near the pair, the lens looked straight down on them: drawn back from the aim until it looks down no steeper than MaxPitch)
                Vector3 back = Flat(eyeAt - _aim);
                float level = back.magnitude, needed = (eyeAt.y - _aim.y) / Mathf.Tan(MaxPitch * Mathf.Deg2Rad);
                if (level > 1e-3f && level < needed) eyeAt += back / level * (needed - level);
                eyeAt = OutOfMen(frame, source, eyeAt, camera.nearClipPlane);
            }
            if (Live != null)
            {
                // (slice LS3, the live watch's faults of LS2 mended: the lens never down among the ferns (a metre and a bit over the ground), kept clear of the trunks by the page's arm
                // (cameraarm.js, from the middle of the two men), and a depth of field deep enough that neither man goes soft)
                eyeAt.y = Mathf.Max(eyeAt.y, GroundAt(eyeAt) + 1.15f);
                aperture = Mathf.Max(aperture, 4f);
            }
            // (and out of the wood's crowns: the lens never stands inside a tree or a bush)
            eyeAt = OutOfWood(eyeAt, camera.nearClipPlane);
            Transform t = camera.transform;
            t.position = eyeAt;
            t.rotation = Quaternion.LookRotation(_aim - eyeAt, Vector3.up);
            camera.fieldOfView = fov;
            // (round 19: no drama push in a battle: the moment it pushes in on is any man's of hundreds, and the push took the lens into the men, past the keep-out)
            if (Live != null && !battle) LiveDrama(camera, _aim);
            // (round 19: the lens's step this frame, as the screen sees it: its turn, and its move across the line of sight at the aim's distance)
            {
                Vector3 fwd = t.forward;
                float seen = Mathf.Max(1f, Vector3.Distance(t.position, _aim));
                Vector3 moved = t.position - _lastLens;
                Vector3 across = moved - fwd * Vector3.Dot(moved, fwd);
                float step = Vector3.Angle(_lastLensFwd, fwd) + Mathf.Atan2(across.magnitude, seen) * Mathf.Rad2Deg;
                bool cut = snapped || _lastLensFwd == Vector3.zero;
                _lastLens = t.position; _lastLensFwd = fwd;
                if (!cut) ShotMeter.Jerk(Mathf.Abs(step - _lastStep));
                _lastStep = cut ? 0f : step;
                // (round 19: the camera's motion blur reads the last frame's view: on a cut, or a step larger than a camera pans, the whole frame smeared. Off for that frame;
                // a battle's blur is the small one, a quarter of the shutter's and 2% of the screen at most)
                if (_motionBlur != null)
                {
                    _motionBlur.active = Profile.MotionBlur && !cut && step <= BlurStep;
                    if (battle)
                    {
                        if (!_blurLowered) { _blurIntensity = _motionBlur.intensity.value; _blurClamp = _motionBlur.clamp.value; _blurLowered = true; }
                        _motionBlur.intensity.Override(Mathf.Min(_motionBlur.intensity.value, BattleBlur));
                        _motionBlur.clamp.Override(Mathf.Min(_blurClamp, BattleBlurClamp));
                    }
                    else if (_blurLowered) { _motionBlur.intensity.Override(_blurIntensity); _motionBlur.clamp.Override(_blurClamp); _blurLowered = false; }
                }
                ShotMeter.Step(step, cut, _motionBlur != null && _motionBlur.active);
                // (and whether the lens as drawn stands inside a man's reach: the keep-out's own check)
                if (battle) { Intruder(frame, t.position, camera.nearClipPlane, out float deep, out _); ShotMeter.Inside(deep); ShotMeter.Shaft(ShaftGap(t.position)); }
            }

            if (battle)
            {
                // (round 17: a battle's pair both sharp: the focus on their midpoint (the aim), a smaller stop, and on the close shots a shorter lens, about 3 m
                // deep at 4 m; the wide's middle of the field as deep, its near men no longer a smear)
                if (shot != ShotKind.Wide) focal = Mathf.Min(focal, BattleFocal);
                aperture = Mathf.Max(aperture, BattleAperture);
            }
            if (_dof != null)
            {
                _dof.focusDistance.Override(Mathf.Max(0.5f, Vector3.Distance(camera.transform.position, _aim)));
                _dof.aperture.Override(aperture);
                _dof.focalLength.Override(focal);
                _dofVolume.weight = Profile.Dof ? weight : 0f;
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>
        /// Round 18: the shots' own cost on the main thread (PlaceShot: the pair, the clearance, the line of sight, the lens): ms a frame, mean and worst, and the
        /// managed heap's growth across it (the Mono heap moves in 4 KB steps: frames it grew in). Said in the log every 10 s of play, "[shotcost]", and readable.
        /// </summary>
        public static class ShotMeter
        {
            private static readonly System.Diagnostics.Stopwatch Watch = new System.Diagnostics.Stopwatch();
            private static long _heap, _sumTicks, _worstTicks, _grewBytes;
            private static int _frames, _grew, _gc;
            private static float _said;
            public static double MeanMs => _frames > 0 ? _sumTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _frames : 0;
            public static double WorstMs => _worstTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            public static int Frames => _frames;
            public static int GrewFrames => _grew;

            public static void Start()
            {
                _gc = System.GC.CollectionCount(0);
                _heap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                Watch.Restart();
            }

            public static void Stop()
            {
                Watch.Stop();
                long ticks = Watch.ElapsedTicks;
                _sumTicks += ticks; if (ticks > _worstTicks) _worstTicks = ticks; _frames++;
                if (System.GC.CollectionCount(0) == _gc)
                {
                    long grew = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - _heap;
                    if (grew > 0) { _grew++; _grewBytes += grew; }
                }
                if (Time.unscaledTime - _said >= 10f)
                {
                    _said = Time.unscaledTime;
                    Debug.Log("[shotcost] " + _frames + " frames: " + MeanMs.ToString("0.000") + " ms mean, " + WorstMs.ToString("0.00") + " ms worst; the heap grew in " + _grew + " frames (" + (_grewBytes / 1024) + " KB)"
                        + "; lens steps: " + _cuts + " cuts, " + _over1 + " frames over 1 deg, " + _over3 + " over 3 deg, worst " + _worstStep.ToString("0.0") + " deg (blurred: " + _blurredOver3 + " over 3 deg, worst " + _worstBlurred.ToString("0.0") + "); blur off " + _blurOff + " frames; lens inside a man's reach " + _inside + " frames (" + _insideDeep + " over 0.5 m, deepest " + _deepest.ToString("0.00") + " m); jerks (the step changed by 1.5 deg) " + _jerks
                        + "; long things (shafts, poles) within 0.5 m of the lens " + _shaftNear + " frames, within 1 m " + _shaftClose + ", nearest " + (_shaftLeast < float.MaxValue ? _shaftLeast.ToString("0.00") : "-") + " m (keep-out " + (ShaftKeepOut ? "on" : "off") + ")");
                }
            }

            private static int _shaftNear, _shaftClose;
            private static float _shaftLeast = float.MaxValue;
            /// <summary>Round 20: how near (m) the drawn lens stood to any man's long thing (shaft, pole, flag) this frame.</summary>
            public static void Shaft(float gap)
            {
                if (gap < 0.5f) _shaftNear++;
                if (gap < 1f) _shaftClose++;
                if (gap < _shaftLeast) _shaftLeast = gap;
            }
            private static int _jerks;
            /// <summary>Round 19: how much the lens's step changed from the last frame's (deg): over 1.5, a jerk.</summary>
            public static void Jerk(float change) { if (change > 1.5f) _jerks++; }
            private static int _inside, _insideDeep;
            private static float _deepest;
            /// <summary>Round 19: how deep inside a man's reach the drawn lens stood this frame (m; 0: clear).</summary>
            public static void Inside(float depth)
            {
                if (depth > 0.05f) _inside++;
                if (depth > 0.5f) _insideDeep++;
                if (depth > _deepest) _deepest = depth;
            }
            private static int _cuts, _over1, _over3, _blurredOver3, _blurOff;
            private static float _worstStep, _worstBlurred;
            /// <summary>Round 19: how far the lens moved on the screen this frame (deg: its turn plus its move across the line to the aim), whether it was a cut, and whether
            /// the camera's motion blur was on for it.</summary>
            public static void Step(float deg, bool cut, bool blurred)
            {
                if (cut) { _cuts++; }
                else
                {
                    if (deg > 1f) _over1++;
                    if (deg > 3f) _over3++;
                    if (deg > _worstStep) _worstStep = deg;
                }
                if (blurred) { if (deg > 3f) _blurredOver3++; if (deg > _worstBlurred) _worstBlurred = deg; }
                else _blurOff++;
            }
        }

        /// <summary>A battle's shots: farther apart than this (m), the nearest foes have not met, and the shot is the wide of both armies.</summary>
        public const float EngagedGap = 10f;
        /// <summary>A battle's shot alongside stands off by the men within this (m) of the pair it frames.</summary>
        public const float LocalReach = 8f;
        private int _pairA = -1, _pairB = -1;
        /// <summary>The thickest of the fighting as last looked at (ShotGrid.Thickest): whether found, its middle, spread and the two sides' middles there.</summary>
        private bool _hot;
        private Vector3 _hotCentre, _hotRed, _hotBlue;
        private float _hotSpread;
        /// <summary>Which way the shots alongside and the wide stand off at a staged place (1 or -1 times the axis's side), and how far toward the backdrop (+z) a side
        /// must point before it is turned about.</summary>
        private float _sideSign = 1f, _wideSign = 1f;
        public const float BackdropTurn = 0.3f;
        // (12-22: which side of the fight the place's backdrop stands on: PlaceDress.Backdrop)
        private int Backdrop => _stage != null ? Places.PlaceDress.For(_stage.Key).Backdrop : 1;

        /// <summary>A battle's close shots' lens (mm) and stop at the least: the pair the shot frames both in focus.</summary>
        public const float BattleFocal = 50f, BattleAperture = 8f;
        /// <summary>How near the lens may come to a man on foot, and to a mounted man (m, level, before the near plane): his body, his arms, a pole he carries.</summary>
        public const float FootReach = 1.8f, MountedReach = 3.2f;
        /// <summary>Above a man's pelvis by more than this (m) the lens clears him, his banner's top included.</summary>
        public const float OverMan = 3.2f;
        /// <summary>A battle's close shots' lens over the ground at the least (m).</summary>
        public const float BattleEyeHeight = 1.9f;

        /// <summary>A battle's shots look again at the pair and the lens's clearance every this many frames (the lens eased between).</summary>
        public const int ShotEvery = 5;
        private int _shotTick;
        private bool _engaged;
        private float _trackSpread;
        private Vector3 _clearMove;
        private ShotKind _clearShot = ShotKind.Orbit;
        private readonly ShotGrid _grid = new ShotGrid();
        private Vector3 _lastLens, _lastLensFwd, _aimVelocity, _clearShown, _clearVelocity;
        private float _spreadShown, _spreadVelocity, _lastStep;
        private Vector3 _axisShown;
        private float _liftShown, _liftVelocity;
        private float _cutAt = -100f, _blurIntensity, _blurClamp;
        private bool _blurLowered;
        private ShotKind _drawnShot = ShotKind.Orbit;
        /// <summary>Round 19: a battle's new pair farther than this (m) from where the lens looks is cut to; nearer, eased to.</summary>
        public const float CutAway = 8f, EyeCutAway = 10f;
        /// <summary>Round 19: how fast a battle's shot follows the turning of the line between its pair (deg/s).</summary>
        public const float AxisTurn = 25f;
        /// <summary>Round 19: the steepest a battle's lens looks down on its aim (deg).</summary>
        public const float MaxPitch = 35f;
        /// <summary>Round 19: the exposure (stops) a bare land's look is moved by, off the open air.</summary>
        public const float BareExposure = -0.6f;
        /// <summary>Round 19: the lens's step on the screen (deg a frame) over which its motion blur is off for the frame: a cut or a whip, not a pan.</summary>
        public const float BlurStep = 2f;
        /// <summary>Round 19: a battle's camera motion blur: intensity (a share of the frame's own motion) and its longest smear (a share of the screen).</summary>
        public const float BattleBlur = 0.25f, BattleBlurClamp = 0.02f;
        private static readonly float[] Turns = { 20f, -20f, 40f, -40f, 60f, -60f };
        private int _clearTurn = -1;

        /// <summary>The man whose reach the eye is inside, deepest first (-1: none), and how deep: only the men of the grid's cells about the eye.</summary>
        private int Intruder(FrameBuffer frame, Vector3 eye, float near, out float depth, out Vector3 at)
        {
            int worst = -1; depth = 0f; at = Vector3.zero;
            _grid.Around(eye.x, eye.z, MountedReach + near);
            for (int k = 0; k < _grid.FoundCount; k++)
            {
                int i = _grid.Found[k];
                Vector3 p = frame.Particle(i, P.Pelvis);
                if (eye.y - p.y > OverMan) continue;
                float d = Flat(eye - p).magnitude, r = (_grid.Mounted[i] ? MountedReach : FootReach) + near;
                if (r - d > depth) { depth = r - d; worst = i; at = p; }
            }
            return worst;
        }

        /// <summary>Round 20: how near the lens may come to a long thing (m, before the near plane), and the more a flag's cloth takes about its pole.</summary>
        // (a flag's cloth hangs to 0.76 m off its pole (weaponview.js buildStandard): at 0.6 more the cloth's far edge came within a few centimetres of the lens, a
        // flat square over a quarter of the frame at sarhu and nanjing; 1.4 more keeps its edge about a metre off)
        public const float ShaftClear = 0.6f, ClothClear = 1.4f;
        /// <summary>Round 20: a long thing nearer than this (m) to the line of sight, on its near part, blocks it.</summary>
        public const float ShaftSight = 0.25f;
        /// <summary>Round 20: whether the lens keeps clear of the men's long things (<c>-hacsShaftsFree</c> on the command line turns it off: the before stills).</summary>
        public static readonly bool ShaftKeepOut = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShaftsFree") < 0;

        /// <summary>Round 20: whether the eye is out of every man's reach and every long thing's clearance.</summary>
        private bool Clear(FrameBuffer frame, Vector3 eye, float near)
            => Intruder(frame, eye, near, out _, out _) < 0 && (!ShaftKeepOut || ShaftInside(eye, near, out _, out _) <= 0f);

        /// <summary>Round 20: how deep (m) the eye is inside the clearance of the long thing it is deepest in (0: none), and that thing's nearest point.</summary>
        private float ShaftInside(Vector3 eye, float near, out float depth, out Vector3 from)
        {
            depth = 0f; from = eye;
            if (_grid.LongestShaft <= 0f) return 0f;
            _grid.Around(eye.x, eye.z, _grid.LongestShaft + ShaftClear + ClothClear + near);
            for (int k = 0; k < _grid.FoundCount; k++)
            {
                int i = _grid.Found[k];
                for (int j = 0; j < _grid.Shafts[i]; j++)
                {
                    Vector3 c = _grid.NearestOnShaft(i, j, eye);
                    float r = ShaftClear + near + (_grid.Cloth[i * 2 + j] ? ClothClear : 0f), d = (eye - c).magnitude;
                    if (r - d > depth) { depth = r - d; from = c; }
                }
            }
            return depth;
        }

        /// <summary>Round 20: how near (m) the eye stands to any long thing (float.MaxValue: none within reach): the meter's.</summary>
        private float ShaftGap(Vector3 eye)
        {
            float least = float.MaxValue;
            if (_grid.LongestShaft <= 0f) return least;
            _grid.Around(eye.x, eye.z, _grid.LongestShaft + 1f);
            for (int k = 0; k < _grid.FoundCount; k++)
            {
                int i = _grid.Found[k];
                for (int j = 0; j < _grid.Shafts[i]; j++) least = Mathf.Min(least, (eye - _grid.NearestOnShaft(i, j, eye)).magnitude);
            }
            return least;
        }

        private Vector4 _hazeSet = new Vector4(-1, -1, -1, -1);

        /// <summary>
        /// The aerial pass's gain on the open air's haze here: the finish's own (<paramref name="finish"/>; none where the place has only the shared kit's stand-in, a root),
        /// raised by day until haze, clear air and Unity's fog together take the weather's least (WeatherPresets.AirMissing). A night, and a place whose haze is
        /// thicker, keep what they were tuned to.
        /// </summary>
        private float AerialGain(Places.PlaceWeatherLook finish)
        {
            float own = Places.PlaceLookApplier.GroundKit(Shown) != null ? Mathf.Max(0f, finish.Aerial) : 0f;
            Vector4 haze = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Haze), clear = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Rayleigh);
            if (NightNow || haze.y <= 1e-9f) return own;
            float fog = !RenderSettings.fog ? 0f : RenderSettings.fogMode == FogMode.Exponential ? RenderSettings.fogDensity : 0f;
            float has = own * haze.y + clear.y * finish.AerialAir + fog;
            return own + (float)Places.WeatherPresets.AirMissing(Places.PlaceLookApplier.Resolve(Shown)?.Data?.WeatherName, has, ShowcaseAerial.Air) / haze.y;
        }

        /// <summary>
        /// A place's own haze gain (PlaceDress.HazeGain) over the open air the viewer stood for a place it draws without a stage (the wood): PlaceStage puts it on
        /// for the places it stands, and the wood's went without it. Put on once over each air the viewer sets (the haze as this left it is not scaled again).
        /// </summary>
        private void PlaceHaze()
        {
            // (battles only: a duel in the wood keeps the owner's tuned flagship mist)
            if (_stage != null || !OpenAir || Shown == null || viewer == null || viewer.Source == null || viewer.Source.FighterCount <= 2) return;
            float gain = Places.PlaceDress.For(Shown).HazeGain;
            Vector4 haze = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Haze), rayleigh = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Rayleigh);
            if (gain == 1f || haze == _hazeSet) return;
            Hacs.Viewer.Env.EnvGlobals.SetHazeExtinction(new Vector3(haze.x, haze.y, haze.z) * gain, rayleigh.w * gain);
            _hazeSet = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Haze);
        }

        /// <summary>How far (m) the lens keeps from a plant's needles and leaves, past its near plane.</summary>
        public const float CrownClear = 0.8f;

        /// <summary>The eye pushed level out of every crown of the wood it stands in (ShowcaseForest.Crowns: the plant's width at the eye's height, and
        /// <see cref="CrownClear"/>), deepest first, a few passes.</summary>
        private Vector3 OutOfWood(Vector3 eye, float near)
        {
            if (_forest == null || _forest.Crowns.Count == 0) return eye;
            var crowns = _forest.Crowns;
            for (int pass = 0; pass < 4; pass++)
            {
                float deepest = 0f; Vector3 push = Vector3.zero;
                for (int k = 0; k < crowns.Count; k++)
                {
                    ShowcaseForest.Crown c = crowns[k];
                    float dy = eye.y - c.Foot.y;
                    if (dy < 0f || dy > c.Height + CrownClear) continue;
                    float dx = eye.x - c.Foot.x, dz = eye.z - c.Foot.z;
                    float band = Mathf.Min(dy, c.Height - 1e-3f) / c.Height * ShowcaseForest.CrownBands;
                    float wide = c.Wide[Mathf.Clamp((int)band, 0, ShowcaseForest.CrownBands - 1)];
                    float keep = wide + CrownClear + near;
                    if (dx * dx + dz * dz >= keep * keep) continue;
                    float d = Mathf.Sqrt(dx * dx + dz * dz), into = keep - d;
                    if (into <= deepest) continue;
                    deepest = into;
                    push = d > 1e-3f ? new Vector3(dx / d, 0f, dz / d) * (into + 0.02f) : Vector3.right * (into + 0.02f);
                }
                if (deepest <= 0f) return eye;
                eye += push;
            }
            return eye;
        }

        /// <summary>Round 19: how far (m) the eye must rise to stand over the heads (and poles) of every man whose reach it is inside: 0 where it is in none.</summary>
        private float LiftOver(FrameBuffer frame, Vector3 eye, float near)
        {
            float need = 0f;
            _grid.Around(eye.x, eye.z, MountedReach + near);
            for (int k = 0; k < _grid.FoundCount; k++)
            {
                int i = _grid.Found[k];
                Vector3 p = frame.Particle(i, P.Pelvis);
                if (eye.y - p.y > OverMan) continue;
                float r = (_grid.Mounted[i] ? MountedReach : FootReach) + near;
                if (Flat(eye - p).sqrMagnitude >= r * r) continue;
                need = Mathf.Max(need, p.y + OverMan + 0.1f - eye.y);
            }
            return need;
        }

        /// <summary>The eye pushed out of every man's reach, each pass from the deepest (level, away from him); lifted over them where passes do not do it.</summary>
        private Vector3 OutOfMen(FrameBuffer frame, IFrameSource source, Vector3 eye, float near)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                int who = Intruder(frame, eye, near, out float depth, out Vector3 p);
                if (who < 0)
                {
                    // (round 20: and out of the clearance of every long thing near it, from the nearest point of the deepest: a pike's or a banner's pole
                    // runs metres past its man's reach, and filled the frame at agincourt and custom500)
                    if (!ShaftKeepOut || ShaftInside(eye, near, out float into, out Vector3 from) <= 0f) return eye;
                    Vector3 off = eye - from;
                    if (off.sqrMagnitude < 1e-6f) off = Vector3.up;
                    eye += off.normalized * (into + 0.02f);
                    continue;
                }
                Vector3 away = Flat(eye - p);
                if (away.sqrMagnitude < 1e-4f) away = Vector3.back;
                eye += away.normalized * (depth + 0.05f);
            }
            return eye;
        }

        /// <summary>Out of the men's reach as <see cref="OutOfMen"/>; where the passes leave it among them (a press of men), drawn back from the aim a metre at a time
        /// (up to 10), and only then lifted over them.</summary>
        private Vector3 OutOfMenBack(FrameBuffer frame, IFrameSource source, Vector3 eye, Vector3 aim, float near)
        {
            eye = OutOfMen(frame, source, eye, near);
            if (Clear(frame, eye, near)) return eye;
            Vector3 back = Flat(eye - aim);
            if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
            back.Normalize();
            for (int step = 1; step <= 10; step++)
            {
                Vector3 tried = OutOfMen(frame, source, eye + back * step, near);
                if (Clear(frame, tried, near)) return tried;
            }
            if (Intruder(frame, eye, near, out _, out Vector3 last) >= 0) eye.y = Mathf.Max(eye.y, last.y + OverMan + 0.1f);
            return eye;
        }

        /// <summary>Whether a man other than the pair stands in the line from the eye to the aim (his body or a pole he carries within half a metre of it, below his top).</summary>
        private bool Blocked(FrameBuffer frame, IFrameSource source, Vector3 eye, Vector3 aim, int a, int b)
        {
            Vector3 line = aim - eye;
            Vector3 flat = Flat(line);
            float length = flat.magnitude;
            if (length < 0.5f) return false;
            Vector3 way = flat / length;
            // (only the men of the cells about the line: its box, a horse's half-width wider)
            // (round 20: wider by the longest long thing: a pike crosses the line from a man metres off it)
            float wide = Mathf.Max(1.2f, ShaftKeepOut ? _grid.LongestShaft : 0f);
            _grid.Box(Mathf.Min(eye.x, aim.x) - wide, Mathf.Min(eye.z, aim.z) - wide, Mathf.Max(eye.x, aim.x) + wide, Mathf.Max(eye.z, aim.z) + wide);
            // (round 20: a long thing across the line on its near part, the lens's side of the pair: there it fills the frame; by the pair it is a stroke across them)
            float span = line.magnitude, nearPart = Mathf.Min(span - 1.5f, Mathf.Max(3f, span * 0.6f)) / span;
            for (int k = 0; k < _grid.FoundCount; k++)
            {
                int i = _grid.Found[k];
                if (i == a || i == b) continue;
                if (ShaftKeepOut)
                    for (int j = 0; j < _grid.Shafts[i]; j++)
                        if (_grid.ShaftToSegment(i, j, eye, aim, out float at) < ShaftSight + (_grid.Cloth[i * 2 + j] ? ClothClear : 0f) && at < nearPart) return true;
                Vector3 p = frame.Particle(i, P.Pelvis);
                float along = Vector3.Dot(Flat(p - eye), way);
                if (along <= 0f || along > length - 0.8f) continue;
                float off = Flat(p - eye - way * along).magnitude;
                if (off > (_grid.Mounted[i] ? 1.1f : 0.55f)) continue;
                float rayY = eye.y + line.y * (along / length);
                if (rayY < p.y + OverMan - 1.2f) return true;
            }
            return false;
        }

        /// <summary>
        /// A battle's eye clear of the men: out of their reach; where a man stands in the line of sight, the shot turned about the aim (20, 40, 60 degrees
        /// either way, at its distance) to the first clear side, else lifted until the line passes over the heads.
        /// </summary>
        private Vector3 ClearOfMen(FrameBuffer frame, IFrameSource source, Vector3 eye, Vector3 aim, int a, int b, float near, bool sight)
        {
            Vector3 arm = eye - aim;
            // (round 19: the turn found last tried first, so the shot does not hop between turns every few frames)
            if (sight && _clearTurn >= 0)
            {
                Vector3 kept = OutOfMenBack(frame, source, aim + Quaternion.Euler(0f, Turns[_clearTurn], 0f) * arm, aim, near);
                if (!Blocked(frame, source, kept, aim, a, b)) return kept;
            }
            eye = OutOfMenBack(frame, source, eye, aim, near);
            _clearTurn = -1;
            if (!sight || !Blocked(frame, source, eye, aim, a, b)) return eye;
            for (int k = 0; k < Turns.Length; k++)
            {
                Vector3 tried = OutOfMenBack(frame, source, aim + Quaternion.Euler(0f, Turns[k], 0f) * arm, aim, near);
                if (!Blocked(frame, source, tried, aim, a, b)) { _clearTurn = k; return tried; }
            }
            Vector3 lifted = eye;
            for (int step = 0; step < 8 && Blocked(frame, source, lifted, aim, a, b); step++) lifted.y += 0.5f;
            return lifted;
        }

        /// <summary>How far apart the pair framed last stands now (m), or -1 where one of them is out or gone.</summary>
        private static float PairGap(FrameBuffer frame, int a, int b)
        {
            if (a < 0 || b < 0 || a >= frame.FighterCount || b >= frame.FighterCount) return -1f;
            if (FrameFlags.State(frame.Flags[a]) == FrameFlags.Out || FrameFlags.State(frame.Flags[b]) == FrameFlags.Out) return -1f;
            return Flat(frame.Particle(b, P.Pelvis) - frame.Particle(a, P.Pelvis)).magnitude;
        }

        // ---- the flagship's cut (slice F1)

        /// <summary>The cinematic cut being shown (null: the shots above). Its camera is placed for <see cref="CutTime"/>; the caller seeks the playhead to the cut's fight time.</summary>
        public ShowcaseCut Cut { get; private set; }
        /// <summary>Seconds of the clip the cut is at.</summary>
        public float CutTime;
        public ShowcaseSparks Sparks => _sparks;
        private ShowcaseSparks _sparks;
        /// <summary>FX-B: the blood (Fx/Blood/ShowcaseBlood.cs); its On off draws none.</summary>
        public global::Hacs.Viewer.Showcase.Blood.ShowcaseBlood BloodFx { get; private set; }
        /// <summary>FX-A: the impacts (Fx/Impact/ImpactFx.cs), made with the cut.</summary>
        public global::Hacs.Viewer.Showcase.Fx.ImpactFx ImpactFx { get; private set; }

        private IFrameSource _placeFxSource;
        private int _placeFxSign = -1, _placeFxPoll;

        /// <summary>
        /// The fords and fire points of the source's place, put on the splashes and the fire when they change: read when the source changes, and twice a second
        /// while the source has none yet (a live fight sets them at its start); a place's fx are static for its fight. Told apart by their contents
        /// (SplashRules.Signature), as PlaceFxView.None is a new object on each call.
        /// </summary>
        private void PlaceFx(IFrameSource source)
        {
            _floorOf = source;
            bool newSource = !ReferenceEquals(source, _placeFxSource);
            if (!newSource && (_placeFxSign != 0 || ++_placeFxPoll % 30 != 0)) return;
            _placeFxSource = source;
            Hacs.Sim.Engine.PlaceFxView fx = source != null ? source.PlaceFx : null;
            int sign = global::Hacs.Viewer.Showcase.Fx.SplashRules.Signature(fx);
            if (sign == _placeFxSign) return;
            _placeFxSign = sign;
            if (fx == null) fx = Hacs.Sim.Engine.PlaceFxView.None;
            if (_splash != null)
            {
                _splash.Fords.Clear();
                _splash.Fords.AddRange(global::Hacs.Viewer.Showcase.Fx.SplashRules.FordsOf(fx, GroundAt, (_stage?.Works ?? _works) != null ? (float)Places.PlaceWorks.WaterTop : float.NaN));
            }
            if (_fire != null && fx != null)
            {
                _fire.ClearBlazes();
                foreach (Hacs.Sim.Engine.FirePointView p in fx.Fires) { var b = global::Hacs.Viewer.Showcase.Fx.FireRules.BlazeOf(p); _fire.AddBlaze(b.At, b.Size); }
            }
        }

        /// <summary>Lane 5 round 3 (FxBench's "nofx"): every effect of the showcase on or off at once (dust, smoke, weather, fire, water, hits, sparks, blood, blows).</summary>
        public void FxOn(bool on)
        {
            if (_dust != null) _dust.On = on;
            if (_smoke != null) _smoke.On = on;
            if (_weather != null) _weather.On = on;
            if (_fire != null) _fire.On = on;
            if (_splash != null) _splash.On = on;
            global::Hacs.Viewer.Showcase.Fx.WetBook.On = on;
            if (_hits != null) _hits.On = on;
            if (_sparks != null) _sparks.On = on;
            if (BloodFx != null) BloodFx.On = on;
            if (ImpactFx != null) ImpactFx.On = on;
            if (Extras != null) Extras.On = on;
        }
        private Light _fill;

        /// <summary>Plan the cut of the fight open (its cameras on the sun's side, kept off the ground and inside the floor's rail) and show it; null takes it off.</summary>
        public ShowcaseCut BeginCut(float clipSeconds = 21f)
        {
            if (viewer == null || viewer.Source == null) return null;
            // (F2: in the wood in mist the cut opens into the sun, as the video does)
            ShowcaseCut cut = ShowcaseCut.Plan(viewer.Source, -sun.transform.forward, clipSeconds, _look == ShowcaseLooks.Mist || _look == ShowcaseLooks.Dust);
            cut.Ground = GroundAt;
            cut.HalfX = viewer.Source.Arena.HalfX;
            cut.HalfZ = viewer.Source.Arena.HalfZ;
            SetCut(cut);
            _clear.Clear();
            for (float t = 0; t < cut.ClipSeconds; t += 0.2f) _clear.Add(cut.Camera(t, 1f / 30f).Eye);
            StandForest(viewer);
            return cut;
        }

        public void SetCut(ShowcaseCut cut)
        {
            Cut = cut;
            CutTime = 0;
            _sparks ??= new ShowcaseSparks(transform);
            _sparks.Load(cut != null ? cut.All : new System.Collections.Generic.List<ShowcaseCut.Moment>());
            if (_fill == null)
            {
                var o = new GameObject("Showcase fill light") { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(transform, false);
                _fill = o.AddComponent<Light>();
                _fill.type = LightType.Point;
                _fill.color = new Color(1f, 0.9f, 0.78f);
                _fill.intensity = 1.6f;
                _fill.range = 7f;
                _fill.shadows = LightShadows.None;
            }
            _fill.enabled = false;
            // (FX-A: the sparks, the dust and mud and the hit feel of this cut, from the record)
            ImpactFx?.Destroy(); ImpactFx = cut != null && Viewer != null && Viewer.Source != null ? global::Hacs.Viewer.Showcase.Fx.ImpactFx.Attach(this, cut) : null;
            if (cut == null && _motionBlur != null) _motionBlur.active = Profile.MotionBlur;
        }

        /// <summary>The view camera at <see cref="HoldEye"/> looking at <see cref="HoldAim"/>, at <see cref="HoldFov"/>, focused on the aim.</summary>
        private void PlaceHeld(Camera camera)
        {
            camera.transform.position = HoldEye;
            camera.transform.rotation = Quaternion.LookRotation(HoldAim - HoldEye, Vector3.up);
            camera.fieldOfView = HoldFov;
            if (_dof != null) _dof.focusDistance.Override(Mathf.Max(0.5f, Vector3.Distance(HoldEye, HoldAim)));
        }

        private void PlaceCut(BattleViewer v)
        {
            CutCamera c = Cut.Camera(CutTime, 1f / 30f);
            if (Holding) { c.Eye = HoldEye; c.Aim = HoldAim; c.Fov = HoldFov; c.Focus = Vector3.Distance(HoldEye, HoldAim); if (HoldAperture > 0f) c.Aperture = HoldAperture; c.First = HoldFirst; }
            Camera camera = v.ViewCamera;
            Transform t = camera.transform;
            t.position = c.Eye;
            t.rotation = Quaternion.LookRotation(c.Aim - c.Eye, Vector3.up);
            camera.fieldOfView = c.Fov;
            if (_dof != null)
            {
                _dof.focusDistance.Override(c.Focus);
                _dof.aperture.Override(Mathf.Clamp(c.Aperture * Profile.DofStop, 1f, 32f));
                _dof.focalLength.Override(c.Focal);
                _dofVolume.weight = Profile.Dof ? 1f : 0f;
            }
            // (the camera's motion blur reads the last frame's view: across a cut that is another shot, so the shot's first frame is not blurred)
            if (_motionBlur != null) _motionBlur.active = Profile.MotionBlur && !c.First;
            // a fill by the camera on the faces' shots: the far side of the faces, out of the low sun, readable
            if (_fill != null)
            {
                _fill.enabled = c.Fill;
                _fill.intensity = Profile.Fill;
                _fill.transform.position = c.Eye + t.up * 0.35f + t.right * 0.6f;
            }
            if (ImpactFx != null) { ImpactFx.Update(v.Playback.Time, v.Drawn); ImpactFx.ApplyFeel(camera, c); }
            _colosseum?.DrawAir(v.Playback.Time, camera, sun, ColosseumLook);
        }

        // (round 24: GroundAt as a delegate made once, not one a frame at each of its three uses)
        private static readonly System.Func<Vector3, float> GroundAtFn = GroundAt;

        /// <summary>The ground's height (m) at a Unity position: the open air's near map (its r: height, the JS's x and z over its span), 0 elsewhere.</summary>
        private static IFrameSource _floorOf;
        private static Terrain _floorOn;
        public static float GroundAt(Vector3 p)
        {
            // (the floor the men stand on, as their sim has it: Pyongyang, which has no land of the page's, was read as flat at 0 under men half a metre up, and no foot of theirs was ever down)
            if (_floorOf?.Floor is System.Func<double, double, double, double> floor)
            {
                double at = floor(p.x, SimDrawn.Z((double)p.z), p.y);
                if (!double.IsNaN(at)) return (float)at;
            }
            // (past the fight's own floor, or a replay file, which does not say: the land as it is drawn)
            if (_floorOn != null)
            {
                Vector3 corner = _floorOn.GetPosition(), size = _floorOn.terrainData.size;
                if (p.x >= corner.x && p.z >= corner.z && p.x <= corner.x + size.x && p.z <= corner.z + size.z) return _floorOn.SampleHeight(p) + corner.y;
            }
            if (!OpenAir) return 0f;
            var map = Shader.GetGlobalTexture(Hacs.Viewer.Env.EnvGlobals.Map) as Texture2D;
            if (map == null || map.width < 2 || !map.isReadable) return 0f;
            float span = 2f * (float)Hacs.Viewer.Env.EnvConfig.Terrain.MapHalf;
            float u = p.x / span + 0.5f, w = -p.z / span + 0.5f;
            if (u < 0 || u > 1 || w < 0 || w > 1) return 0f;
            return map.GetPixelBilinear(u, w).r;
        }

        // ---- watch live (slice LS2)

        /// <summary>The live watch (null: the recorded fights): the duel stepped by the game's own JS in the sidecar, drawn as it comes.</summary>
        public LiveWatch Live { get; private set; }
        /// <summary>The live watch's causal cameras: the shots below, changed every <see cref="LiveShotSeconds"/> of the fight (C picks one and stops the changes).</summary>
        public static readonly ShotKind[] LiveShots = { ShotKind.Tracking, ShotKind.LowClose, ShotKind.Wide };
        public const float LiveShotSeconds = 6f;
        private bool _liveShots;

        /// <summary>
        /// Watch the duel live (on) or go back to the recorded fights (off). Live, the fight is the sidecar's (<see cref="LiveWatch"/>: <paramref name="fight"/> at
        /// <paramref name="seed"/>), no cut is planned (ShowcaseCut plans on a whole record; the live cut is LS3's), and the cameras are the causal shots, which
        /// follow the fight from its frames as they come. <paramref name="lockstep"/> and <paramref name="fixedDt"/>: the clip's recording (each frame waits for its tick).
        /// </summary>
        public LiveWatch WatchLive(bool on, string fight = "duel-sengoku", int seed = 7, bool lockstep = false, float fixedDt = 0f)
        {
            if (Live != null) { if (Application.isPlaying) Destroy(Live); else DestroyImmediate(Live); Live = null; }
            if (Hud != null) { if (Application.isPlaying) Destroy(Hud); else DestroyImmediate(Hud); Hud = null; }
            if (Touch != null) { if (Application.isPlaying) Destroy(Touch.gameObject); else DestroyImmediate(Touch.gameObject); Touch = null; }
            if (!on)
            {
                if (_motionBlur != null) { _motionBlur.clamp.Override(0.06f); _motionBlur.intensity.Override(0.5f); _blurLowered = false; }
                _liveShots = false;
                SetShot(ShotKind.Orbit);
                if (viewer.ReplayCount > 0) viewer.Open(0);
                return null;
            }
            SetCut(null);
            // (slice V1: the live game's motion blur is the page's own 'subtle' (motionblur.js: a shutter of 1/120 s, a smear of 2.5% of the screen at most); the flagship clip's
            // 6% smeared the whole picture whenever the live camera moved to a new shot)
            if (_motionBlur != null) { _motionBlur.clamp.Override(0.025f); _blurLowered = false; }
            Live = gameObject.AddComponent<LiveWatch>();
            Live.Viewer = viewer;
            Live.Fight = fight;
            Live.Seed = seed;
            Live.Lockstep = lockstep;
            Live.FixedDt = fixedDt;
            Live.Pad.Ground = GroundAt;
            Hud = gameObject.AddComponent<LiveHud>();
            // (round 21: a click on the HUD is the HUD's: LiveMouse strikes with no click over it)
            LiveMouse.OverUi = OverUi;
            Hud.Watch = Live;
            // (lane 6: the touch controls, on a touch screen; their own panel over the HUD's. mac/ui-fit: not a child of this object, whose UIDocument
            // is the HUD's: a UIDocument under another's GameObject joins that one's panel, and the controls were drawn at the HUD's scale, not their own
            // constant physical size (in the editor, UIDocument's assertion on their own panel asset). In this object's scene, ended with it above)
            // (hud-rest: on a PC the same buttons with their keys beside them, as the web draws them for a mouse: LiveTouch.Pc)
            {
                var touch = new GameObject("LiveTouch");
                if (gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(touch, gameObject.scene);
                Touch = touch.AddComponent<LiveTouch>();
                Touch.Watch = Live;
                if (!LiveTouch.Wanted) Touch.UsePc();
            }
            // (hud-rest: the camera bar's state and its Frame all, and the language switch's relabelling of the touch controls)
            Hud.CameraMode = () => Held == MouseHold.Auto ? (Chasing ? 2 : 0) : Held == MouseHold.Follow ? 2 : 1;
            Hud.CameraFollowed = () => Held == MouseHold.Auto ? Chased : Followed;
            // (Frame all: the mouse's camera, or a battle card's chase, given to the battle's shots)
            Hud.FrameAll = () =>
            {
                Camera cam = Live?.Viewer?.ViewCamera;
                if (cam != null && Held != MouseHold.Auto) GiveBack(cam);
                else if (Chasing) { _chaseOff = true; Chasing = false; _snapShot = true; }
            };
            Hud.LanguageChanged = () => { if (Touch != null) Touch.Build(Touch.Scheme); };
            _liveShots = true;
            // (the place's look, as the captures and the clip set it: the wood in mist for Sekigahara)
            // (U-WEATHER: a custom battle's weather, or null for each place's own, set before the viewer opens the bout and Opened applies the look)
            // (a battle card's bout, "battle-KEY": its place under the card's own weather, as the web's enterLevel brings it (envWeatherOf: the level's fog as
            // the open air's mist, its sun, its variant). The look took no level here, so every card stood its place under the place's own day: Shiroyama's grey
            // morning after the bombardment, a 316 m mist under a 15-degree sun, was the wood's golden 31-degree day, its greens lit yellow)
            Live.Opening += w =>
            {
                // (a duel's weather and hour are picked beside its place, Deadliest Warrior's, as a custom battle's are)
                bool duel = w.Shown?.Key != null && w.Shown.Key.StartsWith("versus", System.StringComparison.Ordinal);
                Places.PlaceLookApplier.WeatherKey = w.Shown?.WeatherKey ?? (duel ? global::Hacs.Prefs.BattleSky.WeatherFor(w.Shown.PlaceKey) : null);
                // (12-25: a custom battle seen in the shared weather's storm, picked beside its own weather: the picture and the sound only)
                if (w.Shown?.Key != null && w.Shown.Key.StartsWith("custom", System.StringComparison.Ordinal) && global::Hacs.Prefs.BattleSky.StormFor(w.Shown.PlaceKey))
                    Places.PlaceLookApplier.WeatherKey = global::Hacs.Prefs.BattleSky.StormKey;
                Places.PlaceLookApplier.Level = Places.PlaceLookApplier.LevelOfBout(w.Shown?.Key);
                // (12-22: a custom battle's hour, picked beside its weather in the menu; every other battle's its own)
                Places.PlaceLookApplier.HourKey = duel || w.Shown?.Key != null && w.Shown.Key.StartsWith("custom", System.StringComparison.Ordinal) ? global::Hacs.Prefs.BattleSky.HourFor(w.Shown.PlaceKey) : null;
            };
            Live.Opened += w =>
            {
                SetLook(ShowcaseLooks.For(w.Shown));
                // (slice LS3: this bout's effects: an empty plan the fight's events and frames grow; the last bout's go)
                ImpactFx?.Destroy();
                ImpactFx = global::Hacs.Viewer.Showcase.Fx.ImpactFx.AttachLive(this);
                Extras ??= new global::Hacs.Viewer.Showcase.Fx.LiveExtras(transform);
                Extras.Clear();
                _ended = false;
                Live.Pad.World = CameraWorld();
                SoundSolids();
                _watchArm.Reset();
                _cutEvent = 0; _closeUntil = -1f; _shotSince = -10f;
            };
            SetShot(LiveShots[0]);
            return Live;
        }

        /// <summary>
        /// What stands in the camera's way (slice LS3, camerarig.js): the wood's trees as posts (occluders.js), the Colosseum's oval (followcam.js cameraRoom: the podium wall,
        /// the camera 0.4 m inside it). JS axes. Null where the place has neither. <see cref="PlaceCameraWorld"/>: what a mode's own ground adds (a story's
        /// rock, walls and vaults: StoryCameraWorld), asked each time a bout is stood.
        /// </summary>
        public static System.Func<ICameraWorld> PlaceCameraWorld;

        public ICameraWorld CameraWorld()
        {
            var worlds = new System.Collections.Generic.List<ICameraWorld>();
            ICameraWorld own = PlaceCameraWorld?.Invoke();
            if (own != null) worlds.Add(own);
            System.Collections.Generic.List<double[]> posts = ScenePosts();
            if (posts.Count > 0)
            {
                var grid = new OccluderGrid();
                foreach (double[] p in posts) grid.AddPost(p[0], p[1], p[2], p[3], p[4]);
                worlds.Add(grid);
            }
            if (_colosseum != null)
            {
                double rx = _colosseumRx - 0.4, rz = _colosseumRz - 0.4;
                worlds.Add(new RoomWorld((x, z, y) => (x / rx) * (x / rx) + (z / rz) * (z / rz) < 1));
            }
            return worlds.Count == 0 ? null : new JoinedWorld(worlds.ToArray());
        }

        /// <summary>The trunks the camera's arm and the sound keep to: the wood's, and a stood place's landscape trees near the field (PlaceStage.Posts). JS axes.</summary>
        private System.Collections.Generic.List<double[]> ScenePosts()
        {
            var posts = new System.Collections.Generic.List<double[]>();
            if (_forest != null) posts.AddRange(_forest.Posts);
            if (_stage != null) posts.AddRange(_stage.Posts);
            return posts;
        }

        private GameObject _soundSolids;

        /// <summary>
        /// (Slice V1) What the sound meets (HacsAudio's acoustics probe and its occlusion line cast at Unity's colliders): the wood's trunks, a capsule each from the
        /// same posts the camera's arm keeps clear of, at half the arm's radius (the arm's is a keep-out; a trunk is thinner). The scene had no collider.
        /// </summary>
        private void SoundSolids()
        {
            if (_soundSolids != null) Destroy(_soundSolids);
            _soundSolids = null;
            System.Collections.Generic.List<double[]> posts = ScenePosts();
            if (posts.Count == 0) { SteamAudioScene.Clear(); return; }
            // (slice V2: the same trunks, and the camps' fence, curtains and banners, as Steam Audio's geometry)
            SteamAudioScene.Mark(posts, _camps);
            _soundSolids = new GameObject("HACS sound solids");
            _soundSolids.transform.SetParent(transform, false);
            foreach (double[] p in posts)
            {
                var trunk = _soundSolids.AddComponent<CapsuleCollider>();
                float low = (float)p[3], high = (float)p[4];
                trunk.direction = 1;
                trunk.radius = Mathf.Clamp((float)p[2] * 0.5f, 0.15f, 0.6f);
                trunk.height = Mathf.Max(high - low, trunk.radius * 2f);
                trunk.center = new Vector3((float)p[0], (low + high) * 0.5f, -(float)p[1]);
            }
        }

        private readonly CameraArm _watchArm = new CameraArm();

        /// <summary>The wanted camera of a watch kept clear of the scenery by the page's spring arm (camerarig.js update), in Unity axes; held where it is without a world.</summary>
        private Vector3 WatchArm(Vector3 eye, Vector3 aim, Vector3 subject)
        {
            ICameraWorld world = Live?.Pad.World;
            if (world == null) return eye;
            // (JS axes: z negated; the arm is an orbit about the look point)
            Vector3 d = eye - aim;
            double dist = d.magnitude;
            if (dist < 1e-4) return eye;
            var input = new CameraArm.Input
            {
                Target = new double[] { aim.x, aim.y, -aim.z },
                Subject = new double[] { subject.x, subject.y, -subject.z },
                Yaw = Math.Atan2(-d.z, d.x),
                Pitch = Math.Asin(Math.Max(-1, Math.Min(1, d.y / dist))),
                Distance = dist,
            };
            CameraArm.Result r = _watchArm.Solve(input, world, Time.unscaledDeltaTime, false);
            return new Vector3((float)r.Position[0], (float)r.Position[1], -(float)r.Position[2]);
        }

        // (slice V1) The watch camera's place among the trees. LS3 put the page's follow arm (cameraarm.js) on the watch shots; in the wood it pulled a camera 22 m off to within
        // arm's reach of the winner's sword hand (the banner still of LS7) and took its steep ways round a trunk (the high angle at the knockout). The arm is the played man's
        // camera; a watched fight's camera picks its side instead: the wanted eye turned about the men by the least angle that leaves the line from them to it clear
        // (the place's own occluders, a ball of 0.3 m), kept while it stays clear so the camera does not hop from side to side.
        private static readonly float[] EyeTurns = { 0f, 22f, -22f, 45f, -45f, 70f, -70f, 180f, 158f, -158f, 135f, -135f, 100f, -100f };
        private int _eyeTurn;
        private readonly double[] _sightFrom = new double[3], _sightDir = new double[3];

        private float Sight(ICameraWorld world, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-3f) return 1f;
            d /= length;
            _sightFrom[0] = from.x; _sightFrom[1] = from.y; _sightFrom[2] = -from.z;
            _sightDir[0] = d.x; _sightDir[1] = d.y; _sightDir[2] = -d.z;
            return (float)(world.Reach(_sightFrom, _sightDir, length, 0.3) / length);
        }

        private Vector3 ClearEye(Vector3 subject, Vector3 eye, bool fresh)
        {
            ICameraWorld world = Live?.Pad.World;
            if (world == null) return eye;
            if (fresh) _eyeTurn = 0;
            Vector3 arm = eye - subject;
            Vector3 Turned(int k) { Vector3 p = subject + Quaternion.AngleAxis(EyeTurns[k], Vector3.up) * arm; p.y = Mathf.Max(p.y, GroundAt(p) + 1.15f); return p; }
            Vector3 kept = Turned(_eyeTurn);
            if (Sight(world, subject, kept) > 0.98f) return kept;
            int best = _eyeTurn; float most = -1f;
            for (int k = 0; k < EyeTurns.Length; k++)
            {
                float clear = Sight(world, subject, Turned(k));
                if (clear > 0.98f) { _eyeTurn = k; return Turned(k); }
                if (clear > most) { most = clear; best = k; }
            }
            // (no side is open: the most open one, the camera short of what stands in it, never nearer than 2.4 m)
            _eyeTurn = best;
            Vector3 far = Turned(best);
            return subject + (far - subject) * Mathf.Max(most - 0.05f, Mathf.Min(1f, 2.4f / Mathf.Max(0.01f, (far - subject).magnitude)));
        }

        /// <summary>The page's drama camera (drama.js dramaCamera) for the live watch and play: pushed in on the moment's body part and shaken, then looking a share of the way to it.</summary>
        private void LiveDrama(Camera camera, Vector3 aim)
        {
            if (Live == null || Viewer.Drawn == null) return;
            FrameBuffer drawn = Viewer.Drawn;
            bool pushed = Live.Feel.Lens(Live.Now, (man, part) =>
            {
                if (man < 0 || man >= drawn.FighterCount) return null;
                Vector3 p = drawn.Particle(man, part);
                return new double[] { p.x, p.y, p.z };
            }, out double amount, out double depth, out double[] focus, out double[] shake);
            if (!pushed) return;
            var f = new Vector3((float)focus[0], (float)focus[1], (float)focus[2]);
            Transform t = camera.transform;
            t.position = Vector3.Lerp(t.position, f, (float)(depth * amount));
            t.position += new Vector3((float)shake[0], (float)shake[1], -(float)shake[2]);
            t.LookAt(Vector3.Lerp(aim, f, (float)(LiveFeel.LookShare * amount)), Vector3.up);
        }

        // (slice V1) The page's camera breath (motionblur.js CAMERA_BREATH, breathOffset, breathFade; motionblurview.js breathBegin): a hand-held drift of a centimetre and a
        // fifth of a degree, summed sines, shown in full while the camera is still and standing aside as it moves (fadeSpeed 1.5 m/s, fadeTurn 0.6 rad/s) over settle 0.6 s.
        private static readonly double[][] BreathX = { new[] { 0.13, 0.012 }, new[] { 0.29, 0.005 } }, BreathY = { new[] { 0.21, 0.010 }, new[] { 0.11, 0.004 } }, BreathZ = { new[] { 0.17, 0.008 } },
            BreathYaw = { new[] { 0.11, 0.0022 }, new[] { 0.23, 0.0009 } }, BreathPitch = { new[] { 0.19, 0.0018 }, new[] { 0.27, 0.0007 } }, BreathRoll = { new[] { 0.15, 0.0004 } };
        private Vector3 _breathEye;
        private Quaternion _breathLook = Quaternion.identity;
        private double _breathTime = -1, _breathShare;

        public static double BreathSum(double[][] waves, double phase, double t)
        {
            double sum = 0;
            for (int i = 0; i < waves.Length; i++) sum += waves[i][1] * Math.Sin(2 * Math.PI * waves[i][0] * t + phase * (1 + waves[i][0]));
            return sum;
        }

        // Settings' camera choices, read as the fight begins and again every half second (a change made meanwhile takes hold): the viewpoint is the follow camera's, the breath this director's.
        private float _prefsAt = -1f;
        private bool _breathOn = true;
        private LivePad _prefsPad;

        private void KeepCameraPrefs()
        {
            float now = Time.realtimeSinceStartup;
            bool fresh = !ReferenceEquals(_prefsPad, Live?.Pad);
            if (!fresh && _prefsAt >= 0f && now - _prefsAt < 0.5f) return;
            _prefsAt = now;
            _prefsPad = Live?.Pad;
            _breathOn = CameraPrefs.Breath();
            if (_prefsPad == null) return;
            int view = CameraPrefs.View();
            if (_prefsPad.Follow.View != view) _prefsPad.Follow.SetView(view);
        }

        private void Breathe(Camera camera)
        {
            if (Live == null) return;
            KeepCameraPrefs();
            if (!_breathOn) return;
            Transform t = camera.transform;
            double now = Live.Now;
            double dt = _breathTime < 0 ? 0 : Math.Min(0.1, now - _breathTime);
            double want = 1;
            if (dt > 0)
            {
                double speed = Vector3.Distance(t.position, _breathEye) / dt;
                double turn = 2 * Math.Acos(Math.Min(1.0, Math.Abs(Quaternion.Dot(t.rotation, _breathLook)))) / dt;
                want = Math.Max(0, Math.Min(1, 2 - Math.Max(speed / 1.5, turn / 0.6)));
            }
            _breathShare += (want - _breathShare) * (dt > 0 ? 1 - Math.Exp(-dt / 0.6) : 0);
            _breathEye = t.position;
            _breathLook = t.rotation;
            _breathTime = now;
            if (_breathShare < 1e-3) return;
            float share = (float)_breathShare;
            // (the page's camera looks down its own -z; Unity's down +z)
            t.position += t.rotation * new Vector3((float)BreathSum(BreathX, 0.3, now) * share, (float)BreathSum(BreathY, 1.7, now) * share, -(float)BreathSum(BreathZ, 2.9, now) * share);
            const float deg = 180f / Mathf.PI;
            t.rotation *= Quaternion.Euler((float)BreathSum(BreathPitch, 5.3, now) * share * deg, (float)BreathSum(BreathYaw, 4.1, now) * share * deg, (float)BreathSum(BreathRoll, 0.9, now) * share * deg);
        }

        private readonly double[] _artShake = new double[3];

        /// <summary>
        /// The page's art drama on the played man's camera (slice V1; artdramaview.js apply, after the hit feel): pushed along its own line by a share of its reach to what it
        /// looks at, shaken by the art's contact, and rolled about its line (the page's rotateZ; a camera placed afresh each frame needs no undoing).
        /// </summary>
        private void ArtDrama(Camera camera)
        {
            if (Live == null || !Live.Played || !Live.Pad.Placed) return;
            double now = Live.Now;
            LiveFeel feel = Live.Feel;
            Transform t = camera.transform;
            double share = feel.ArtPush(now);
            if (share > 0) t.position += t.forward * (Vector3.Distance(t.position, Live.Pad.Target) * (float)share);
            feel.ArtShake(now, _artShake);
            t.position += new Vector3((float)_artShake[0], (float)_artShake[1], -(float)_artShake[2]);
            double roll = feel.ArtRoll(now);
            // (three's rotateZ turns the camera counter-clockwise about its own +z, which points back at the viewer; Unity's forward is the other way)
            if (roll != 0) t.Rotate(0f, 0f, -(float)(roll * 180 / Math.PI), Space.Self);
        }

        // (arenasize.js COLOSSEUM rx, rz)
        private const double _colosseumRx = 22.0, _colosseumRz = 13.0;

        // (slice LS4: a man played: the page's follow camera, as LiveWatch's pad placed it, the page's 40 degrees, no depth of field: it is a game's view)
        private void PlayCamera(BattleViewer v)
        {
            Camera camera = v.ViewCamera;
            KeepCameraPrefs();
            if (Live.Pad.Placed)
            {
                camera.transform.position = Live.Pad.Eye;
                camera.transform.LookAt(Live.Pad.Target, Vector3.up);
                LiveDrama(camera, Live.Pad.Target);
            }
            camera.fieldOfView = LivePad.Fov;
            // (round 21: the follow camera no nearer than 1.6 m to what it looks at nor farther than 12 (main.js zoomView's play clamp), whatever the wheel made of it)
            if (Live.Pad.Placed)
            {
                Vector3 back = camera.transform.position - Live.Pad.Target;
                float far = back.magnitude, kept = Mathf.Clamp(far, MouseCamera.PlayNearest, MouseCamera.PlayFarthest);
                if (far > 1e-3f && kept != far) camera.transform.position = Live.Pad.Target + back * (kept / far);
                // (12-25: the man played out, or the battle over: the same rise as a watched battle's)
                FrameBuffer frame = v.Drawn;
                int me = Live.Pad.Player;
                if (frame != null && me >= 0 && me < frame.FighterCount)
                {
                    bool over = Live.Shown != null && Live.Shown.Banner != null;
                    Vector3 eye = camera.transform.position, aim = Live.Pad.Target;
                    // (the player leading the camera himself at the end keeps it)
                    bool led = over && Live.Pad.Follow.WasManual;
                    Rise(frame, me, frame.Particle(me, P.Pelvis), !led && (FrameFlags.State(frame.Flags[me]) == FrameFlags.Out || over), over && !led, false, Time.unscaledDeltaTime, ref eye, ref aim);
                    if (_rise > 0f && _riseStep > 0) { camera.transform.position = eye; camera.transform.LookAt(aim, Vector3.up); }
                }
            }
            if (_dofVolume != null) _dofVolume.weight = 0f;
            Meter(camera, _snapShot);
            _snapShot = false;
        }

        // ---- 12-25: the camera rises when the man followed is down for good, and at the battle's end

        /// <summary>The rise (the follow cameras, watched and played): seconds it takes, the first stand back from and above where he lies (m), the most it climbs, and how tall a man on his feet counts (a rider's head).</summary>
        public static float RiseSeconds = 2.2f, RiseBack = 4.5f, RiseUp = 3.4f, RiseMost = 15f, RiseManTall = 2.5f;
        /// <summary>The climb at the battle's end, which is made whatever stands in the line (the end card stands over this picture while it is read): seconds, slower than a fall's.</summary>
        public static float RiseEndSeconds = 4.5f;
        /// <summary>Off: the follow cameras stay where the page's rule leaves them (where he lies).</summary>
        public static bool RiseOn = true;
        /// <summary>How far the camera has risen (0: the follow camera's own place; 1: the risen one), for a proof's log.</summary>
        public float Risen => _rise;
        private float _rise;
        private int _riseStep;
        private object _riseBout;
        private float _riseDown;
        /// <summary>Seconds off his feet (crawling, kneeling) after which the man followed is taken as fallen for the rise.</summary>
        public static float RiseDownAfter = 1f;
        /// <summary>How far below the ground on both sides of him (m, 5 m off) a man stands to count as in a ditch: taken as the fallen are.</summary>
        public static float RiseManDeep = 1.7f;
        /// <summary>The day decided (a defeat called, the verdict): the camera high over where the most men still stand turns this many degrees a second.</summary>
        public static float RiseTurn = 4f;
        private bool _riseField;
        private float _riseFieldAge;
        private Vector3 _riseFieldAt, _riseFieldWant, _riseBack;
        private bool _riseHave;
        private Vector3 _riseEye, _riseAim;
        private readonly System.Collections.Generic.List<Vector4> _riseMen = new System.Collections.Generic.List<Vector4>();

        // Whether the line from an eye to what it looks at is open: the place's solids, the ground (a ditch's sides, a bank) and the men (to their heads when up, low when
        // down), all but the last stretch before the look point, where the men looked at stand.
        private bool RiseClear(Vector3 eye, Vector3 aim)
        {
            Vector3 d = aim - eye;
            float length = d.magnitude;
            if (length < 0.5f) return false;
            float open = Mathf.Max(0.3f, 1f - 3.2f / length);
            ICameraWorld world = Live?.Pad.World;
            if (world != null && Sight(world, eye, eye + d * open) < 0.98f) return false;
            const int n = 14;
            for (int k = 0; k <= n; k++)
            {
                Vector3 q = eye + d * (open * k / n);
                if (q.y < GroundAt(q) + (k == 0 ? 0.5f : 0.25f)) return false;
                for (int i = 0; i < _riseMen.Count; i++)
                {
                    Vector4 m = _riseMen[i];
                    float dx = q.x - m.x, dz = q.z - m.z;
                    if (q.y < m.w && dx * dx + dz * dz < 0.49f) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// The follow camera's eye and look point taken up when the man it follows is out, or the battle over: it stays where it is if nothing stands between it and him;
        /// otherwise it goes back and up, the least that leaves the line open (the place's solids, the ground, men and riders), looking between where he lies and the men
        /// still on their feet about him. Height first on the way up, so it leaves a ditch before it moves back; it comes down again when it follows a man on his feet.
        /// </summary>
        private void Rise(FrameBuffer frame, int man, Vector3 lies, bool want, bool ended, bool field, float dt, ref Vector3 eye, ref Vector3 aim)
        {
            // (a new bout, "Fight again" too, opens with the camera down: the last one's rise is not carried into it; and a battle only: a story's camera is its own)
            object bout = Live?.Shown;
            if (!ReferenceEquals(bout, _riseBout)) { _riseBout = bout; _rise = 0f; _riseHave = false; _riseStep = 0; _riseDown = 0f; _riseField = false; }
            string key = Live?.Shown?.Key;
            bool battle = IsBattleCard(key) || key != null && (key.StartsWith("custom", StringComparison.Ordinal) || key.StartsWith("versus", StringComparison.Ordinal));
            if (!RiseOn || !battle || frame == null) { _rise = 0f; _riseHave = false; _riseStep = 0; return; }
            // (seen at Cerignola 12-25: the next man followed crawled along the ditch's bottom, not out, and the camera came down to him behind a horse's belly. A man
            // who stays off his feet this long is taken as the fallen are)
            _riseDown = man >= 0 && man < frame.FighterCount && FrameFlags.State(frame.Flags[man]) != FrameFlags.Up ? _riseDown + dt : 0f;
            want |= _riseDown > RiseDownAfter;
            if (!field) _riseField = false;
            if (field)
            {
                // (the day decided: nobody is followed any more. The camera stays high over the place where the most men still stand, found twice a second among a
                // sample of them, and turns slowly about it)
                want = true; ended = true;
                _riseFieldAge += dt;
                if (!_riseField || _riseFieldAge > 0.5f)
                {
                    _riseFieldAge = 0f;
                    int n = frame.FighterCount, stride = Mathf.Max(1, n / 48), most = -1;
                    Vector3 best = lies;
                    for (int c = 0; c < n; c += stride)
                    {
                        if (FrameFlags.State(frame.Flags[c]) != FrameFlags.Up) continue;
                        Vector3 p = frame.Particle(c, P.Pelvis), sum = Vector3.zero; int near = 0;
                        for (int i = 0; i < n; i++)
                        {
                            if (FrameFlags.State(frame.Flags[i]) != FrameFlags.Up) continue;
                            Vector3 q = frame.Particle(i, P.Pelvis);
                            float dx = q.x - p.x, dz = q.z - p.z;
                            if (dx * dx + dz * dz < 12f * 12f) { sum += q; near++; }
                        }
                        if (near > most) { most = near; best = sum / near; }
                    }
                    _riseFieldWant = best;
                    if (!_riseField)
                    {
                        _riseField = true; _riseFieldAt = lies;
                        Vector3 b = Flat(eye - lies);
                        _riseBack = b.sqrMagnitude > 0.04f ? b.normalized : Vector3.back;
                    }
                }
                _riseFieldAt = Vector3.Lerp(_riseFieldAt, _riseFieldWant, 1f - Mathf.Exp(-0.7f * Mathf.Max(0f, dt)));
                _riseBack = Quaternion.AngleAxis(RiseTurn * dt, Vector3.up) * _riseBack;
                lies = _riseFieldAt; man = -1;
            }
            else if (!want)
            {
                // (a man on his feet at the bottom of a ditch: the ground higher than a man on both sides of him, on any of four axes)
                float g0 = GroundAt(lies);
                for (int a = 0; a < 4 && !want; a++)
                {
                    Vector3 off = Quaternion.AngleAxis(45f * a, Vector3.up) * Vector3.right * 5f;
                    want = Mathf.Min(GroundAt(lies + off), GroundAt(lies - off)) - g0 > RiseManDeep;
                }
            }
            _rise = Mathf.Clamp01(_rise + (want ? dt : -dt) / Mathf.Max(0.1f, ended && _riseStep <= 1 ? RiseEndSeconds : RiseSeconds));
            if (_rise <= 0f) { _riseHave = false; _riseStep = 0; return; }
            if (want || !_riseHave)
            {
                // (the men near: x, z, and the height they stand to; the men up about him, for the look point)
                _riseMen.Clear();
                Vector3 up = Vector3.zero; int ups = 0;
                for (int i = 0; i < frame.FighterCount; i++)
                {
                    if (i == man) continue;
                    Vector3 p = frame.Particle(i, P.Pelvis);
                    float dx = p.x - lies.x, dz = p.z - lies.z, apart = dx * dx + dz * dz;
                    if (apart > 30f * 30f) continue;
                    bool stands = FrameFlags.State(frame.Flags[i]) == FrameFlags.Up;
                    _riseMen.Add(new Vector4(p.x, p.y, p.z, stands ? GroundAt(p) + RiseManTall : p.y + 0.45f));
                    if (stands && apart < 18f * 18f) { up += p; ups++; }
                }
                float ground = GroundAt(lies);
                Vector3 at = new Vector3(lies.x, ground + 1.0f, lies.z);
                if (ups > 0 && !field)
                {
                    Vector3 to = Flat(up / ups - lies);
                    at += Vector3.ClampMagnitude(to * 0.5f, 7f);
                    at.y = GroundAt(at) + 1.0f;
                }
                Vector3 back = Flat(eye - at);
                back = field ? _riseBack : back.sqrMagnitude > 0.04f ? back.normalized : Vector3.back;
                Vector3 Stand(int k)
                {
                    Vector3 p = at + back * (RiseBack + 0.5f * (k - 1));
                    p.y = Mathf.Max(ground + RiseUp + 1.4f * (k - 1), GroundAt(p) + RiseManTall + 0.4f);
                    return p;
                }
                int most = 1 + Mathf.Max(0, Mathf.CeilToInt((RiseMost - RiseUp) / 1.4f));
                // (never down again while it holds: a camera that sank whenever a man stepped out of the line would bob)
                int step = _riseStep;
                // (it stops under what is overhead: a roof, eaves, the Colosseum's arcades. A stand is taken only if the way up to it from the one below, or from the
                // camera's own place, is open of the place's solids; under a ceiling it stays where it is, though the line is shut)
                ICameraWorld solid = Live?.Pad.World;
                bool Way(Vector3 from, Vector3 to) => solid == null || Sight(solid, from, to) > 0.98f;
                // (the battle over: always the climb, the field and those who hold it in the picture)
                if (step == 0 && (ended || !RiseClear(eye, aim)) && Way(eye, Stand(1))) step = 1;
                while (step > 0 && step < most && !RiseClear(Stand(step), at) && Way(Stand(step), Stand(step + 1))) step++;
                _riseStep = step;
                Vector3 wantEye = step == 0 ? eye : Stand(step), wantAim = step == 0 ? aim : at;
                if (!_riseHave) { _riseEye = wantEye; _riseAim = wantAim; _riseHave = true; }
                else
                {
                    float near = 1f - Mathf.Exp(-3f * Mathf.Max(0f, dt));
                    _riseEye = Vector3.Lerp(_riseEye, wantEye, near);
                    _riseAim = Vector3.Lerp(_riseAim, wantAim, near);
                }
            }
            if (_riseStep == 0) return;
            // (height first: out of the ditch and over the heads, then back)
            float t = _rise, flat = t * t * (3f - 2f * t), high = 1f - (1f - t) * (1f - t) * (1f - t);
            Vector3 e = Vector3.Lerp(eye, _riseEye, flat);
            e.y = Mathf.Lerp(eye.y, _riseEye.y, high);
            e.y = Mathf.Max(e.y, GroundAt(e) + 0.4f);
            eye = e;
            aim = Vector3.Lerp(aim, _riseAim, flat);
        }

        // ---- 12-20 (the owner): a battle card opens behind the general

        /// <summary>A battle card's bout key ("battle-KEY": LiveHost's mode and key).</summary>
        public static bool IsBattleCard(string boutKey) => boutKey != null && boutKey.StartsWith("battle-", StringComparison.Ordinal);

        /// <summary>The corner a battle card gives the player (GameRequest.Battle's playAs 0: the red, the page's "you").</summary>
        public const int CardCorner = 0;

        /// <summary>The chase is on: a watched battle card's camera is the follow camera behind its general (the camera bar's "following"), until Frame all gives it to the shots.</summary>
        public bool Chasing { get; private set; }
        /// <summary>The man the chase stands behind (-1: none).</summary>
        public int Chased => Chasing ? _chaseMan : -1;

        /// <summary>The chase's state for a proof's log (empty when not chasing): the man, his pelvis, the orbit's look point, distance and pitch, and what the arm took.</summary>
        public string ChaseReport()
        {
            if (!Chasing || !_chase.Placed) return "";
            FollowCam.Orbit o = _chase.Orbit;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "chase man {0} at {1:F2} {2:F2} {3:F2}, look point {4:F2} {5:F2} {6:F2}, distance {7:F2} pitch {8:F3}, arm pulled {9:F2} way {10}",
                _chaseMan, _chaseLast.x, _chaseLast.y, _chaseLast.z, o.Target[0], o.Target[1], -o.Target[2], o.Distance, o.Pitch, _chase.Pulled, _chase.Arm.Key);
        }

        private readonly LivePad _chase = new LivePad();
        private LiveJsFrames _chaseBout;
        private int _chaseMan = -1;
        private bool _chaseOff, _chaseHave;
        private Vector3 _chaseLast;
        private double _chaseVx, _chaseVz;
        /// <summary>Seconds (the bout's own, as it plays) the man chased has lain out (-1: up), for the hand-off (<see cref="HandOffFaint"/>).</summary>
        private double _chaseOut = -1;
        /// <summary>Seconds this bout has played under the chase camera, for the opening view of a place on the water (Places.WaterView).</summary>
        private double _chaseAge;

        /// <summary>main.js HAND_OFF.faint: the man played's death is seen this long (s) before he wakes as the next man of his side.</summary>
        public const double HandOffFaint = 5;

        /// <summary>
        /// battlegeneral.js handOffTarget, read from a frame: the man of the fallen's side still on his feet nearest where he fell, not one who commands
        /// (the page passes over the side's commander and the AI's successor: the HUD packet's generals); -1 for nobody. (The frames carry neither the
        /// fled nor the crawling, whom the page also passes over: a crawler is down, a man fled is out of the frames' field soon enough.)
        /// </summary>
        public static int HandOffTarget(FrameBuffer frame, int fallen, Func<int, int> cornerOf, Func<int, bool> commands)
        {
            Vector3 at = frame.Particle(fallen, P.Pelvis);
            int corner = cornerOf(fallen), best = -1;
            float least = float.PositiveInfinity;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (i == fallen || cornerOf(i) != corner || FrameFlags.State(frame.Flags[i]) != FrameFlags.Up || commands(i)) continue;
                Vector3 p = frame.Particle(i, P.Pelvis);
                float apart = new Vector2(p.x - at.x, p.z - at.z).magnitude;
                if (apart < least) { least = apart; best = i; }
            }
            return best;
        }

        /// <summary>
        /// 12-20 (the owner): a battle card watched opens as the page's level view does, on the follow camera (followcam.js FOLLOW_CAM: 4.2 m back, 0.26 rad up, over his
        /// right shoulder, the page's 40 degrees, kept above the ground and clear of the scenery by the arm) behind the general of the side the card gives the player;
        /// its input read from the frames, as the sidecar gives it for a man played: his pelvis, down or not, his velocity on the floor, and the way he faces taken as
        /// the way to the enemy's men still up (the frames carry no heading). The mouse's own camera goes over it; Frame all gives the camera to the battle's shots
        /// for the rest of the bout; the man followed out, it holds on where he lies for the page's faint and then stands behind the next man of his side (main.js
        /// keepHandOff, battlegeneral.js handOffTarget: <see cref="HandOffTarget"/>). Custom battles, the sandbox and the duels keep the shots. Whether it placed the camera.
        /// </summary>
        private bool ChaseCamera(BattleViewer v)
        {
            LiveJsFrames bout = Live?.Shown;
            FrameBuffer frame = v.Drawn;
            Camera camera = v.ViewCamera;
            if (Live == null || Live.Played || bout == null || frame == null || camera == null || Cut != null || !IsBattleCard(bout.Key)) { Chasing = false; return false; }
            if (!ReferenceEquals(bout, _chaseBout))
            {
                _chaseBout = bout; _chaseMan = -1; _chaseOff = false; _chaseHave = false; _chaseOut = -1; _chaseAge = 0;
                _chase.Begin(-1);
            }
            if (_chaseOff || Held != MouseHold.Auto) { Chasing = false; _chaseHave = false; return false; }
            if (_chaseMan < 0 || _chaseMan >= frame.FighterCount)
            {
                _chaseMan = -1;
                // (the card side's general as the bout was set up, the page's man played (state.lead): the first its HUD packets named, though he has fallen since)
                if (bout.Hud != null)
                    foreach (int i in bout.Hud.Named)
                        if (i >= 0 && i < frame.FighterCount && bout.Fighter(i).Corner == CardCorner) { _chaseMan = i; break; }
                if (_chaseMan < 0) { Chasing = false; return false; }
            }
            float dt = v.Playback.Playing ? Time.unscaledDeltaTime : 0f;
            int state = FrameFlags.State(frame.Flags[_chaseMan]);
            // (12-25: the day decided, a defeat called or the verdict given: the camera passes to nobody any more, it stays high over the field: Rise)
            bool decided = bout.Banner != null || bout.Hud != null && bout.Hud.VerdictPending;
            // (main.js keepHandOff: the man followed falls; his death is seen HAND_OFF.faint s, the camera where he lies; then it stands behind the
            //  nearest man of his side still up, and again at each later fall; with nobody left to wake as it stays where he lies)
            if (state != FrameFlags.Out) _chaseOut = -1;
            else
            {
                _chaseOut = _chaseOut < 0 ? 0 : _chaseOut + dt;
                if (_chaseOut >= HandOffFaint && !decided)
                {
                    int next = HandOffTarget(frame, _chaseMan, i => bout.Fighter(i).Corner, i => bout.Hud != null && bout.Hud.IsGeneral(i));
                    if (next >= 0)
                    {
                        _chaseMan = next; _chaseOut = -1; _chaseHave = false;
                        _chase.Begin(-1);
                        state = FrameFlags.State(frame.Flags[_chaseMan]);
                    }
                }
            }
            Vector3 me = frame.Particle(_chaseMan, P.Pelvis);
            // (the way he faces: to the middle of the enemy's men still up)
            Vector3 foes = Vector3.zero; int up = 0;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (bout.Fighter(i).Corner == CardCorner || FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                foes += frame.Particle(i, P.Pelvis); up++;
            }
            Vector3 way = up > 0 ? Flat(foes / up - me) : Vector3.forward;
            if (way.sqrMagnitude < 1e-4f) way = Vector3.forward;
            if (_chaseHave && dt > 1e-4f)
            {
                // (JS axes: z negated)
                _chaseVx = (me.x - _chaseLast.x) / dt;
                _chaseVz = -(me.z - _chaseLast.z) / dt;
            }
            else if (!_chaseHave) { _chaseVx = 0; _chaseVz = 0; }
            _chaseLast = me; _chaseHave = true;
            double speed = Math.Sqrt(_chaseVx * _chaseVx + _chaseVz * _chaseVz);
            _chase.Ground = GroundAt;
            _chase.World = Live.Pad.World;
            _chase.Aspect = camera.aspect;
            bool fresh = !_chase.Placed;
            _chase.StepOn(new FollowCam.Input
            {
                Me = new double[] { me.x, me.y, -me.z },
                Facing = Math.Atan2(way.z, way.x),
                Down = state != FrameFlags.Up,
                Speed = speed,
                Velocity = new[] { _chaseVx, 0, _chaseVz },
                Room = _chase.Room,
                Moving = speed > 0.5,
                Aspect = camera.aspect,
            }, Live.Now, dt);
            Chasing = true;
            Vector3 chaseEye = _chase.Eye, chaseAim = _chase.Target;
            // (12-22: on the canal town and the coasts the battle opens behind him from higher, the water in the frame, and comes down to the chase camera: Places.WaterView)
            if (Places.WaterView.Has(_stage?.Key))
            {
                _chaseAge += dt;
                float open = (float)Places.WaterView.Share(_chaseAge);
                if (open > 0f)
                {
                    (Places.P3 over, Places.P3 to) = Places.WaterView.Opening(_stage.Key, new Places.P3(me.x, me.y, me.z), way.x, way.z);
                    chaseEye = Vector3.Lerp(chaseEye, new Vector3((float)over.X, (float)over.Y, (float)over.Z), open);
                    chaseAim = Vector3.Lerp(chaseAim, new Vector3((float)to.X, (float)to.Y, (float)to.Z), open);
                }
            }
            // (12-25: the man followed out, or the battle over: the camera rises until nothing stands between it and the field)
            bool battleOver = bout.Banner != null;
            Rise(frame, _chaseMan, me, state == FrameFlags.Out || battleOver, battleOver, decided, battleOver ? Time.unscaledDeltaTime : dt, ref chaseEye, ref chaseAim);
            camera.transform.position = chaseEye;
            camera.transform.LookAt(chaseAim, Vector3.up);
            camera.fieldOfView = LivePad.Fov;
            if (_dofVolume != null) _dofVolume.weight = 0f;
            // (the shots and the mouse take the camera from here)
            _eye = chaseEye; _aim = chaseAim; _eyeVelocity = Vector3.zero; _aimVelocity = Vector3.zero;
            Meter(camera, fresh || _snapShot);
            _snapShot = false;
            return true;
        }

        // ---- round 21: the mouse's camera

        private readonly MouseCamera _mouse = new MouseCamera();
        /// <summary>Round 21: the mouse's camera gestures (the click-versus-drag rule is <see cref="LiveMouse"/>'s: it strikes on a tap in play, this turns on a drag).</summary>
        public MouseCamera Mouse => _mouse;
        /// <summary>Round 21: the mouse turns and zooms the camera (off in a batch run: the proofs and captures place it themselves).</summary>
        public bool MouseInput { get => _mouseInput ?? !Application.isBatchMode; set => _mouseInput = value; }
        private bool? _mouseInput;
        /// <summary>Round 21: whose the watching camera is: the battle's shots (Auto), the mouse's orbit about a point (Free), or about a man (Follow).</summary>
        public enum MouseHold { Auto, Free, Follow }
        public MouseHold Held { get; private set; } = MouseHold.Auto;
        /// <summary>Round 21: the man a tap follows (-1: none).</summary>
        public int Followed { get; private set; } = -1;
        private float _mouseAt = -100f, _mouseYaw, _mousePitch, _mouseDistance;
        private Vector3 _mouseTarget, _mouseTargetVelocity;

        /// <summary>A gamepad's share of the watching camera this frame, as a drag (px) and a wheel (z); null: none (the player's assembly sets it).</summary>
        public static Func<Vector3> PadLook;
        /// <summary>Photo mode's free camera (the player's assembly sets it while the mode is on): given the camera and the ground's height, it places the camera and says so.</summary>
        public static Func<Camera, Func<Vector3, float>, bool> PhotoEye;

        // The lens focused on the man nearest the picture's middle.
        private void PhotoFocus(Camera camera, FrameBuffer frame)
        {
            if (_dof == null || frame == null) return;
            float best = float.MaxValue, far = 12f, first = float.MaxValue, last = 0f;
            for (int man = 0; man < frame.FighterCount; man++)
            {
                Vector3 at = camera.WorldToViewportPoint(frame.Particle(man, P.Pelvis));
                if (at.z <= 0.3f) continue;
                if (at.x > -0.1f && at.x < 1.1f && at.z < 40f) { first = Mathf.Min(first, at.z); last = Mathf.Max(last, at.z); }
                float off = (at.x - 0.5f) * (at.x - 0.5f) + (at.y - 0.5f) * (at.y - 0.5f) + at.z * 0.0004f;
                if (off < best) { best = off; far = at.z; }
            }
            // (a lens of its own, a light blur behind the men. A duel's men are all sharp, however far one stands behind the other: the focus between the nearest and the farthest of them,
            // half a metre of each man's own depth allowed, and the stop closed till neither's blur is a pixel wide. In a battle, the one in the picture's middle)
            float focal = 12f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad), stop = PhotoAperture;
            if (frame.FighterCount <= 4 && last > 0f)
            {
                float a = Mathf.Max(0.35f, first - 0.5f), b = last + 0.5f, metres = focal * 0.001f;
                far = 2f * a * b / (a + b);
                stop = Mathf.Clamp(metres * metres / far * ((far - a) / a) / SharpCircle, PhotoAperture, 32f);
            }
            // (moved over, not jumped, as men come and go)
            float dt = Live != null && Live.FixedDt > 0f ? Live.FixedDt : Time.unscaledDeltaTime;
            bool jump = Mathf.Abs(far - _photoFar) > 6f;
            _photoFar = jump ? far : Mathf.Lerp(_photoFar, far, 1f - Mathf.Exp(-6f * dt));
            _photoStop = jump ? stop : Mathf.Lerp(_photoStop, stop, 1f - Mathf.Exp(-6f * dt));
            // (what he photographs is what the walls give way to (ClearView), not the point the fight's own camera last looked at: at Pyongyang that lay in the city wall, whose run was gone from the picture, the bank behind it bare)
            _aim = camera.transform.position + camera.transform.forward * _photoFar;
            _dof.focusDistance.Override(Mathf.Max(0.5f, _photoFar));
            _dof.focalLength.Override(focal);
            _dof.aperture.Override(_photoStop);
        }
        private float _photoFar, _photoStop = PhotoAperture;
        /// <summary>Photo mode's widest stop; the blur on the film (m, of a picture 24 mm high) still sharp at 1080 lines.</summary>
        private const float PhotoAperture = 4f, SharpCircle = 0.00002f;

        /// <summary>A gamepad's step to the next man to follow (+1) or the one before (-1) this frame; 0: none.</summary>
        public static Func<int> PadStep;

        // The next man standing after (or before) the one followed; from nobody, the one nearest the picture's middle.
        private int StepMan(Camera camera, FrameBuffer frame, int step)
        {
            int count = frame.FighterCount;
            if (Held == MouseHold.Follow && Followed >= 0 && Followed < count)
            {
                for (int n = 1; n < count; n++)
                {
                    int man = ((Followed + step * n) % count + count) % count;
                    if (FrameFlags.State(frame.Flags[man]) != FrameFlags.Out) return man;
                }
                return Followed;
            }
            int near = -1;
            float best = float.MaxValue;
            for (int man = 0; man < count; man++)
            {
                if (FrameFlags.State(frame.Flags[man]) == FrameFlags.Out) continue;
                Vector3 at = camera.WorldToViewportPoint(frame.Particle(man, P.Pelvis));
                if (at.z <= 0f) continue;
                float off = (at.x - 0.5f) * (at.x - 0.5f) + (at.y - 0.5f) * (at.y - 0.5f) + at.z * 0.0005f;
                if (off < best) { best = off; near = man; }
            }
            return near;
        }
        private Vector2 _padDrag;

        /// <summary>Round 21: the mouse this frame (the page's wheel deltaY: a notch of the Input System's uniform scroll is the page's 100).</summary>
        private MouseCamera.Pointer ReadPointer()
        {
            Vector3 pad = PadLook != null ? PadLook() : Vector3.zero;
            if (pad != Vector3.zero)
            {
                _mouse.PagePixel = LiveMouse.DisplayScale;
                _padDrag += new Vector2(pad.x, pad.y);
                return new MouseCamera.Pointer { View = pad.x != 0f || pad.y != 0f, Position = _padDrag, Wheel = pad.z };
            }
            if (ReadGlass(out MouseCamera.Pointer glass)) return glass;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return default;
            var keys = UnityEngine.InputSystem.Keyboard.current;
            _mouse.PagePixel = LiveMouse.DisplayScale;
            Vector2 at = mouse.position.ReadValue();
            bool down = mouse.leftButton.isPressed;
            // (a press that starts on the HUD is the HUD's: neither a turn of the camera nor a tap on a man)
            if (down && !_pressSeen) _hudPress = OverHud(at);
            _pressSeen = down;
            return new MouseCamera.Pointer
            {
                Down = down && !_hudPress,
                View = mouse.rightButton.isPressed || mouse.middleButton.isPressed,
                Position = at,
                Wheel = -mouse.scroll.ReadValue().y * 100f,
                Ctrl = keys != null && keys.ctrlKey.isPressed,
            };
        }

        private bool _pressSeen, _hudPress;

        // (the fingers on the glass, each with whether it came down on the HUD, whose it then is until it lifts)
        private readonly System.Collections.Generic.Dictionary<int, bool> _fingers = new System.Collections.Generic.Dictionary<int, bool>();
        private bool _glassHeld;
        private Vector2 _glassAt;

        /// <summary>
        /// The fingers as the watching camera's pointer (main.js's canvas takes a finger as it takes the mouse): one drags or taps, two pinch. False with no finger
        /// on the glass, and while he plays, when the touch controls have them (LiveTouch). The lift is given once, where the finger was, for the tap.
        /// </summary>
        private bool ReadGlass(out MouseCamera.Pointer pointer)
        {
            pointer = default;
            var screen = UnityEngine.InputSystem.Touchscreen.current;
            if (screen == null || Live != null && Live.Played) { _fingers.Clear(); _glassHeld = false; return false; }
            int down = 0, ours = 0;
            Vector2 first = default, second = default;
            var touches = screen.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (!touch.isInProgress) continue;
                down++;
                int id = touch.touchId.ReadValue();
                if (!_fingers.TryGetValue(id, out bool hud)) _fingers[id] = hud = OverHud(touch.startPosition.ReadValue());
                if (hud) continue;
                ours++;
                if (ours == 1) first = touch.position.ReadValue(); else if (ours == 2) second = touch.position.ReadValue();
            }
            if (down == 0) _fingers.Clear();
            if (ours == 0 && !_glassHeld) return down > 0;
            _mouse.PagePixel = Mathf.Max(1e-3f, HudPanelScale.WebScale(Screen.dpi, HudPanelScale.Phone));
            if (ours > 0) _glassAt = first;
            _glassHeld = ours > 0;
            pointer = new MouseCamera.Pointer { Down = ours > 0, Position = _glassAt, Apart = ours >= 2 ? Mathf.Max(1f, (second - first).magnitude) : 0f };
            return true;
        }

        /// <summary>Round 21: whether a screen point (pixels, y up) is over one of the HUD's own elements.</summary>
        private bool OverHud(Vector2 at) => OverUi(new Vector2(at.x, Screen.height - at.y));

        /// <summary>
        /// Round 21: whether a screen point (px, top-left origin: <see cref="LiveMouse.OverUi"/>'s) is over a HUD control or panel (the HUD's Keys, Menu,
        /// the speeds, its cards; the touch controls): an element under it, below the HUD's full-screen root, that is a button or draws a background. Its
        /// click is the control's: no blow (LiveMouse), no tap on a man and no turn (MouseCamera).
        /// </summary>
        public bool OverUi(Vector2 topLeft)
        {
            if (Over(Hud != null ? Hud.Root : null, topLeft) || Over(Touch != null ? Touch.Root : null, topLeft)) return true;
            foreach (UnityEngine.UIElements.VisualElement root in LiveHud.OtherRoots) if (Over(root, topLeft)) return true;
            return false;
        }

        private static bool Over(UnityEngine.UIElements.VisualElement root, Vector2 topLeft)
        {
            var panel = root?.panel;
            if (panel == null || root.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None) return false;
            Vector2 local = UnityEngine.UIElements.RuntimePanelUtils.ScreenToPanel(panel, topLeft);
            for (var e = panel.Pick(local); e != null && e != root; e = e.parent)
            {
                if (!root.Contains(e)) return false;
                if (e is UnityEngine.UIElements.Button || e.resolvedStyle.backgroundColor.a > 0.05f || e.resolvedStyle.backgroundImage.texture != null) return true;
            }
            return false;
        }

        /// <summary>
        /// Round 21: the played man's camera turned and zoomed by the mouse (main.js fightControls look and zoom: the follow camera's own Look and Zoom, kept
        /// a while and eased back), and held while he dies (main.js handOffHolds: here, while the man played is out).
        /// </summary>
        private void PlayMouse(BattleViewer v, MouseCamera.Gesture g)
        {
            FrameBuffer frame = v.Drawn;
            int me = Live.Pad.Player;
            bool dying = frame != null && me >= 0 && me < frame.FighterCount && FrameFlags.State(frame.Flags[me]) == FrameFlags.Out;
            if (dying) { _mouse.Cancel(); return; }
            if (g.Yaw != 0f || g.Pitch != 0f) Live.Pad.Follow.Look(g.Yaw, g.Pitch, Live.Now);
            if (g.Zoom != 1f) Live.Pad.Follow.Zoom(g.Zoom);
        }

        /// <summary>
        /// Round 21: watching, the mouse's own camera (main.js 3266-3345 with watchcam.js): a drag turns it about what it looks at and the wheel zooms, the
        /// battle's shots paused; a tap on a man follows him, a tap on nobody lets him go, a double tap gives the camera back to the shots, and so does
        /// <see cref="MouseCamera.IdleSeconds"/> with no input. Whether it placed the camera this frame.
        /// </summary>
        private bool WatchMouse(BattleViewer v, MouseCamera.Gesture g)
        {
            FrameBuffer frame = v.Drawn;
            Camera camera = v.ViewCamera;
            // (the viewer's own orbit (ShotKind.Orbit) is turned by BattleViewer's controls already)
            if (frame == null || camera == null || Cut != null || _shot == ShotKind.Orbit) { Held = MouseHold.Auto; return false; }
            float now = Time.unscaledTime;
            if (g.Tap == 2)
            {
                // (frameAll: the shots take the camera again from where it stands, eased back to their pair, not cut)
                if (Held != MouseHold.Auto) GiveBack(camera);
                return false;
            }
            int stepped = PadStep != null ? PadStep() : 0;
            if (stepped != 0)
            {
                int man = StepMan(camera, frame, stepped);
                if (man >= 0) { Take(camera); Held = MouseHold.Follow; Followed = man; _mouseAt = now; }
            }
            if (g.Tap == 1)
            {
                int man = _mouse.ManAt(camera, frame, g.TapAt);
                if (man >= 0) { Take(camera); Held = MouseHold.Follow; Followed = man; _mouseAt = now; }
                else if (Held == MouseHold.Follow) { Held = MouseHold.Free; Followed = -1; _mouseAt = now; }
            }
            if (g.Yaw != 0f || g.Pitch != 0f || g.Zoom != 1f)
            {
                Take(camera);
                _mouseYaw += g.Yaw;
                _mousePitch = Mathf.Clamp(_mousePitch + g.Pitch, MouseCamera.PitchLeast, MouseCamera.PitchMost);
                // (watchcam.js zoomLimits: 1.1 m to 12, or to the whole field framed with its slack where the men are strewn wider)
                float spread = _trackSpread > 0f ? _trackSpread : 0f;
                float most = Mathf.Max(MouseCamera.WatchFarthest, Mathf.Max(5.2f, 3.4f + spread * 2.2f) * 1.25f);
                _mouseDistance = Mathf.Clamp(_mouseDistance * g.Zoom, MouseCamera.WatchNearest, most);
                _mouseAt = now;
            }
            if (Held == MouseHold.Auto) return false;
            if (Held == MouseHold.Follow && (Followed < 0 || Followed >= frame.FighterCount)) { Held = MouseHold.Free; Followed = -1; }
            // (idle: the shots take it back; a man followed is kept while he stands, a man down given back as the idle runs out)
            bool standing = Held == MouseHold.Follow && FrameFlags.State(frame.Flags[Followed]) != FrameFlags.Out;
            if (!_mouse.Dragging && now - _mouseAt > MouseCamera.IdleSeconds && !standing) { GiveBack(camera); return false; }
            if (Held == MouseHold.Follow)
            {
                Vector3 at = frame.Particle(Followed, P.Pelvis) + Vector3.up * 0.3f;
                _mouseTarget = Vector3.SmoothDamp(_mouseTarget, at, ref _mouseTargetVelocity, 0.15f, float.MaxValue, Time.unscaledDeltaTime);
            }
            float flat = Mathf.Cos(_mousePitch) * _mouseDistance;
            // (the page's orbit, JS axes x, y, z with z mirrored: yaw from +x toward the JS +z)
            Vector3 eye = _mouseTarget + new Vector3(Mathf.Cos(_mouseYaw) * flat, Mathf.Sin(_mousePitch) * _mouseDistance, -Mathf.Sin(_mouseYaw) * flat);
            eye.y = Mathf.Max(eye.y, GroundAt(eye) + (float)LivePad.Clearance);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(_mouseTarget - eye, Vector3.up);
            if (_dof != null) _dof.focusDistance.Override(Mathf.Max(0.5f, Vector3.Distance(eye, _mouseTarget)));
            // (the battle's lens eased from here when the shots take it back)
            _eye = eye; _aim = _mouseTarget; _eyeVelocity = Vector3.zero; _aimVelocity = Vector3.zero;
            Meter(camera, false);
            return true;
        }

        /// <summary>Round 21: the mouse takes the camera where it stands: its orbit read from the camera and what it looks at (takeCamera).</summary>
        private void Take(Camera camera)
        {
            if (Held != MouseHold.Auto) return;
            Vector3 eye = camera.transform.position;
            Vector3 target = _shot != ShotKind.Orbit ? _aim : eye + camera.transform.forward * 6f;
            Vector3 d = eye - target;
            float dist = Mathf.Max(MouseCamera.WatchNearest, d.magnitude);
            _mouseTarget = target; _mouseTargetVelocity = Vector3.zero;
            _mouseYaw = Mathf.Atan2(-d.z, d.x);
            _mousePitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.y / Mathf.Max(1e-3f, d.magnitude), -1f, 1f)), MouseCamera.PitchLeast, MouseCamera.PitchMost);
            _mouseDistance = dist;
            Held = MouseHold.Free;
        }

        /// <summary>Round 21: the camera given back to the battle's shots (frameAll), eased from where the mouse left it.</summary>
        private void GiveBack(Camera camera)
        {
            Held = MouseHold.Auto; Followed = -1;
            _eye = camera.transform.position; _eyeVelocity = Vector3.zero; _aimVelocity = Vector3.zero;
        }

        /// <summary>The live duel's HUD (slice LS4), up while the duel is live.</summary>
        public LiveHud Hud { get; private set; }
        /// <summary>The touch controls (lane 6), or null where there is no touch screen.</summary>
        public LiveTouch Touch { get; private set; }

        // (the live watch's causal cut, slice LS3: what the camera shows follows what has happened, never the fight's clock alone. The tracking shot alongside is the
        // base; a blow of weight (the page's own strength, hitfeel.js hitStrength >= 0.45), a clash or a deflect cuts to the close two-shot for a moment; the verdict, once
        // the moment playing out has finished, draws back to the wide. A shot is held at least ShotHold s of the fight so a flurry is not a flicker.)
        private int _cutEvent;
        private float _closeUntil = -1f, _shotSince = -10f;
        public const float ShotHold = 2.5f, CloseHold = 2.2f, CloseFrom = 0.45f;

        // (slice V2: the bout is over and its moment played out: the shot alongside closes to a held picture of the fallen man and the winner)
        private bool _ended;

        private void LiveShot(BattleViewer v)
        {
            if (!_liveShots || Live == null || v.Source == null || !v.Source.Live) return;
            float now = v.Playback.Time;
            if (now < _shotSince) { _cutEvent = 0; _closeUntil = -1f; _shotSince = -10f; }
            var events = v.Source.Events;
            for (; _cutEvent < events.Count && events[_cutEvent].Frame * v.Source.FrameSeconds <= now; _cutEvent++)
            {
                FightEvent e = events[_cutEvent];
                bool meets = e.Kind == "landed" || e.Kind == "clash" || e.Kind == "deflect" || e.Kind == "blocked";
                if (meets && (e.Kind != "landed" || Fx.ImpactRules.HitStrength(e.Impulse, e.Edge) >= CloseFrom)) _closeUntil = now + CloseHold;
            }
            bool ended = v.Source is LiveJsFrames bout && bout.Banner != null && !Live.MomentPlaying;
            // (slice V1: the page has no ending camera: its watch camera keeps both men framed, the fallen one too. The end stays on the shot alongside (the wide from 22 m is
            // the open field's: in the wood the trees stand in it), and no cut is made while a moment's slow motion plays: the knockout is seen through in one shot)
            _ended = ended;
            ShotKind want = ended || Live.MomentPlaying ? (ended ? ShotKind.Tracking : _shot) : now < _closeUntil ? ShotKind.LowClose : ShotKind.Tracking;
            if (want != _shot && now - _shotSince >= ShotHold) { SetShot(want); _shotSince = now; }
        }

        // ---- the controls (the viewer draws its own; these sit below them)

        private void OnGUI()
        {
            // (nothing drawn: Unity is told to lay nothing out for it either, which it does and allocates for at every event; shown again, from the next frame)
            if (viewer == null || viewer.Source == null || (Live != null && (Live.Played || Live.Game))) { useGUILayout = false; return; }
            if (!useGUILayout) { useGUILayout = true; return; }
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            _button ??= new GUIStyle(GUI.skin.button) { fontSize = 12 };
            GUILayout.BeginArea(new Rect(8, 36, 760, 28));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < ShowcaseLooks.Count; i++)
                if (GUILayout.Toggle(_look == i, ShowcaseLooks.Spec(i).Name, _button, GUILayout.Width(120))) { if (_look != i) SetLook(i); }
            GUILayout.Space(12);
            for (int i = 0; i < ShotNames.Length; i++)
                if (GUILayout.Toggle((int)_shot == i, ShotNames[i], _button, GUILayout.Width(i == 2 ? 120 : 84))) { if ((int)_shot != i) { _liveShots = false; SetShot((ShotKind)i); } }
            GUILayout.Space(12);
            bool post = GUILayout.Toggle(_post, "Post", _button, GUILayout.Width(48));
            if (post != _post) SetPost(post);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            // (slice LS2: the live watch, on its own row; its status line sits beside it)
            GUILayout.BeginArea(new Rect(8, 66, 96, 26));
            bool live = GUILayout.Toggle(Live != null, "Watch live", _button, GUILayout.Width(90));
            if (live != (Live != null)) WatchLive(live);
            GUILayout.EndArea();
            Event e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.L) { NextLook(); e.Use(); }
                else if (e.keyCode == KeyCode.C) { _liveShots = false; NextShot(); e.Use(); }
                else if (e.keyCode == KeyCode.P) { SetPost(!_post); e.Use(); }
            }
        }
    }
}
