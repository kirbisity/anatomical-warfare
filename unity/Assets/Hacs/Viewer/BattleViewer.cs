using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The battle viewer: plays a fight from an <see cref="IFrameSource"/> (the recorded JS fights in Replays/ now): the men's lofted skins
    /// (<see cref="BodyRenderer"/>, slice G2) and the rest of them instanced (<see cref="FigureRenderer"/>), with the JS camera's orbit
    /// (<see cref="OrbitRig"/>), play/pause, 0.25x to 4x, a scrub bar, single steps, a fight picker and an event ticker. Controls are IMGUI (no UI
    /// assets): left drag orbits, wheel zooms, Space plays or pauses, comma and period step a frame back and forward, [ and ] change the speed,
    /// R restarts, F toggles following the fight, Home resets the camera, Tab picks the next fight, T hides the ticker.
    /// The scene is built by Hacs.Viewer.Editor.ViewerSceneBuilder (Assets/Hacs/Viewer/Battle.unity).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleViewer : MonoBehaviour
    {
        public const string InstancedShader = "Hacs/Instanced", SkinnedShader = "Hacs/Skinned", PropShader = "Hacs/Props";
        public const string HorseShader = "Hacs/SkinnedHorse";
        public const string ArmourShader = "Hacs/Armour";
        public const string FaceShader = "Hacs/Face";
        private static readonly float[] Speeds = Playback.Speeds;
        private static readonly string[] SpeedLabels = SpeedLabelsOf(Speeds);
        // (the controls' widths, made once: GUILayout.Width makes an option, and a params call an array, each time)
        private static readonly GUILayoutOption[] Wide32 = { GUILayout.Width(32) }, Wide44 = { GUILayout.Width(44) }, Wide60 = { GUILayout.Width(60) },
            Wide64 = { GUILayout.Width(64) }, Wide80 = { GUILayout.Width(80) }, Wide88 = { GUILayout.Width(88) };

        [SerializeField] private TextAsset[] replays = Array.Empty<TextAsset>();
        [SerializeField] private Material material;
        [SerializeField] private Material skinMaterial;
        [SerializeField] private Camera viewCamera;
        // (slice G6: the weapons' and shields' meshes and their material)
        [SerializeField] private Material propMaterial;
        [SerializeField] private TextAsset weaponMeshes;
        // the places' ground, overlay and sky (slice G8: Hacs/Ground, Hacs/Overlay, Hacs/Sky)
        [SerializeField] private Material groundMaterial, overlayMaterial, skyMaterial;
        [SerializeField] private Material horseMaterial;
        // (slice L1: the official look, the open air's sky, haze and film and the probe-lite light rig, is the default; L switches to the classic one)
        [SerializeField] private bool official = true;
        [SerializeField] private Shader[] envShaders = Array.Empty<Shader>();
        // the photo heads' (slice G5a: Hacs/Face, and its _PAINTED variant for a crowd's)
        [SerializeField] private Material faceMaterial, paintedFaceMaterial;
        // (slice G4-W1: the leads' lofted armour, Hacs/Armour; held so that a player build has it)
        [SerializeField] private Shader armourShader;
        private HeadRenderer _heads;

        private readonly Playback _playback = new Playback();
        private readonly OrbitRig _rig = new OrbitRig();
        private readonly WarmRender _warm = new WarmRender();
        /// <summary>A live battle's first frames are being drawn off the screen (WarmRender): there is nothing to see on it yet.</summary>
        public bool WarmingUp => _source != null && _source.Live && !WarmRender.Off && !_warm.Done;
        private IFrameSource[] _loaded;
        private IFrameSource _source;
        private FrameBuffer _a, _b, _mix;
        private FigureRenderer _figures;
        private HelmetDresser _helmets;
        private BodyRenderer _bodies;
        private HorseRenderer _horses;
        // (v14 REBUILT, Mac: a man remade mid-bout is built again through the path that first built him)
        private FighterRebuilder _rebuilder;
        private MachineRenderer _machines;
        private ArenaView _arena;
        /// <summary>The planting of the place open (its trees and rocks, where they stand), null where the place has none.</summary>
        public Hacs.Viewer.Env.Plants.PlantScene Plants => _arena?.Plants;
        private int _current = -1;
        private int _lastFrame = -1;
        private bool _showTicker = true;
        private bool _snap;
        private float _fps = 60f;
        private string _status = "";
        private readonly StringBuilder _text = new StringBuilder();
        private GUIStyle _label, _ticker;
        // the IMGUI's strings, made when what they say changes (not every OnGUI)
        private string[] _pickerLabels = Array.Empty<string>();
        private string[] _names = Array.Empty<string>();
        private string _statusLabel = "", _statsLabel = "", _tickerLabel = "";
        private readonly int[] _statsShown = new int[6];
        private bool _statsValid;
        private int _tickerEnd = -1, _tickerCount = -1;

        public IFrameSource Source => _putting && !LoadSteps.Stepping ? null : _source;
        public Playback Playback => _playback;
        public OrbitRig Rig => _rig;
        public FigureRenderer Figures => _figures;
        public HelmetDresser Helmets => _helmets;
        public BodyRenderer Bodies => _bodies;
        public HorseRenderer Horses => _horses;
        public FighterRebuilder Rebuilder => _rebuilder;
        /// <summary>The machines' shells, the exoframes and the robot dogs (<see cref="MachineRenderer"/>).</summary>
        public MachineRenderer Machines => _machines;
        public int ReplayCount => replays.Length;
        public string ReplayName(int index) => replays[index].name;
        public Camera ViewCamera => viewCamera;

        /// <summary>
        /// Hooks for a second look (the showcase, Hacs.Viewer.Showcase): <see cref="Opened"/> is raised when a fight has been opened and lit as the page lights it,
        /// and <see cref="AfterCameraPlaced"/> after each frame's camera is placed, before anything is drawn (it may move the camera). Both are null in the parity look.
        /// </summary>
        public event Action<BattleViewer> Opened;
        public Action<BattleViewer> AfterCameraPlaced;
        /// <summary>After each frame's men are posed: for what lies on their skin and must be where it is drawn.</summary>
        public Action<BattleViewer> AfterBodiesPosed;
        /// <summary>R on a live source (slice LS2): the live watch starts a new bout (a new seed), as the page's Restart does; a recording restarts its playhead.</summary>
        public Action<BattleViewer> LiveRestart;
        /// <summary>A man is played (slice LS4): the controls and their keys give way to the page's keyboard and the play HUD.</summary>
        public bool Played;

        /// <summary>The blended frame the last <see cref="DrawFrame"/> drew (for the editor's captures and tests).</summary>
        public FrameBuffer Drawn => _mix;

        /// <summary>
        /// Slice G10: the seconds the camera's easing takes a drawn frame to last, in place of the real time between frames (null: the real time).
        /// A clip made frame by frame in a batch editor sets it to the fight's time a clip frame covers, so the camera follows as it would at play speed.
        /// </summary>
        public float? CameraDt;

        // ---- setup

        public void Configure(TextAsset[] fights, Material mat, Material skinMat, Camera cam, Material propMat = null, TextAsset weaponMeshFile = null)
        {
            replays = fights;
            material = mat;
            skinMaterial = skinMat;
            viewCamera = cam;
            propMaterial = propMat;
            weaponMeshes = weaponMeshFile;
        }

        /// <summary>The places' materials (the scene's own, so that a player build has their shaders).</summary>
        public void ConfigurePlaces(Material ground, Material overlay, Material sky)
        {
            groundMaterial = ground;
            overlayMaterial = overlay;
            skyMaterial = sky;
        }
        /// <summary>The official look's shaders (slice L1: Hacs/SkyEnv, Hacs/EnvPost, Hacs/SteelCube), held so that a player build has them (the rig finds them by name).</summary>
        public void ConfigureEnv(Shader[] shaders) => envShaders = shaders;

        /// <summary>The horses' material (slice G7: Hacs/SkinnedHorse), kept apart from <see cref="Configure"/>.</summary>
        public void ConfigureHorses(Material mat) => horseMaterial = mat;
        /// <summary>The lofted armour's shader (slice G4-W1: Hacs/Armour), kept apart from <see cref="Configure"/>.</summary>
        public void ConfigureArmour(Shader shader) => armourShader = shader;
        /// <summary>The photo heads' materials (slice G5a: Hacs/Face, and the same with _PAINTED for a crowd's).</summary>
        public void ConfigureFaces(Material face, Material painted)
        {
            faceMaterial = face;
            paintedFaceMaterial = painted;
        }
        public HeadRenderer Heads => _heads;

        private void Awake() => Prepare();

        private void OnDestroy()
        {
            _bodies?.Dispose();
            _heads?.Dispose();
            _figures?.HandsFeet?.Dispose();
            _figures?.Free();
            _horses?.Dispose();
            _machines?.Dispose();
            _helmets?.Dispose();
            _arena?.Dispose();
        }

        private void Prepare()
        {
            if (_figures != null) return;
            // (The scene's own materials: a player has their shaders because the scene uses them. Made here only where the viewer was
            // put together without them, in the editor; a shader not in the build fails here, not as a blank screen.)
            if (material == null) material = new Material(FindShader(InstancedShader));
            if (skinMaterial == null) skinMaterial = new Material(FindShader(SkinnedShader));
            material.enableInstancing = true;
            skinMaterial.enableInstancing = true;
            if (viewCamera == null) viewCamera = Camera.main;
            WeaponRenderer arms = null;
            WeaponHold hold = null;
            if (weaponMeshes != null)
            {
                if (propMaterial == null) propMaterial = new Material(FindShader(PropShader));
                propMaterial.enableInstancing = true;
                WeaponMeshFile weapons = WeaponMeshFile.FromBytes(weaponMeshes.bytes);
                arms = new WeaponRenderer(new WeaponMeshes(weapons), propMaterial);
                hold = new WeaponHold(weapons);
            }
            _figures = new FigureRenderer(material, true, arms);
            // (G4-W2: the page's helmets, plumes, crests and scabbards, where the duel's men have them baked; the others keep G1's ellipsoid)
            HelmetMeshes helmets = HelmetMeshes.FromResources();
            if (helmets != null) _figures.Helmets = _helmets = new HelmetDresser(helmets);
            // (the hands and feet the page draws on the men drawn in full, slice G4-W3: lit as the props are)
            if (propMaterial == null) propMaterial = new Material(FindShader(PropShader));
            propMaterial.enableInstancing = true;
            // (a new posture is made on a worker while the hand keeps its mesh a few frames; the captures and tests make it at once)
            _figures.HandsFeet = new HandsFeetRenderer(propMaterial, material) { Background = true, Hold = hold };
            // (the machines' shells, exoframes and robot dogs, lit as the props are)
            _machines = new MachineRenderer(propMaterial);
            // (slice G4-W1: the leads in their lofted armour; a scene put together before it finds the shader by name, in the editor)
            if (armourShader == null) armourShader = ShaderLookup.Find(ArmourShader);
            _bodies = new BodyRenderer(skinMaterial, armourShader);
            _arena = new ArenaView(transform, material, groundMaterial, overlayMaterial, skyMaterial) { Official = official };
            if (horseMaterial == null) horseMaterial = new Material(FindShader(HorseShader));
            horseMaterial.enableInstancing = true;
            // (G7b: the horses' tack, bard and hair, baked by unity/Tools~/golden/horsetack.mjs; none where the file or the armour shader is not there)
            HorseTackRenderer tack = null;
            TextAsset tackBytes = Resources.Load<TextAsset>("hacs-horsetack");
            Shader armour = armourShader ?? ShaderLookup.Find(ArmourShader);
            if (tackBytes != null && armour != null) tack = new HorseTackRenderer(TackFile.FromBytes(tackBytes.bytes), armour);
            _horses = new HorseRenderer(horseMaterial, tack);
            // (slice G5a: the photo heads; a viewer put together without the face materials draws G1's balls)
            if (faceMaterial != null && paintedFaceMaterial != null)
            {
                faceMaterial.enableInstancing = true;
                paintedFaceMaterial.enableInstancing = true;
                _heads = new HeadRenderer(faceMaterial, paintedFaceMaterial);
            }

            _loaded = new IFrameSource[replays.Length];
            _pickerLabels = new string[replays.Length];
            for (int i = 0; i < replays.Length; i++) _pickerLabels[i] = replays[i].name;
            viewCamera.fieldOfView = OrbitRig.FieldOfView;
            viewCamera.nearClipPlane = 0.1f;
            viewCamera.farClipPlane = 4000f;
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        private static Shader FindShader(string name) =>
            Shader.Find(name) ?? throw new InvalidOperationException("shader " + name + " is not in this build: the Battle scene's materials (ViewerSceneBuilder) bring it in");

        private static string[] SpeedLabelsOf(float[] speeds)
        {
            var labels = new string[speeds.Length];
            for (int i = 0; i < speeds.Length; i++) labels[i] = speeds[i] + "x";
            return labels;
        }

        private void Start()
        {
            // a replay named on the command line (-replay <file>), for the editor's bench and for trying a recording not in the project
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-replay");
            if (at >= 0 && at + 1 < args.Length && File.Exists(args[at + 1])) Open(RecordedJsFrames.FromFile(args[at + 1]));
            else if (replays.Length > 0) Open(0);
        }

        /// <summary>Show fight number <paramref name="index"/> of the picker.</summary>
        public void Open(int index)
        {
            Prepare();
            if (index < 0 || index >= replays.Length) return;
            _loaded[index] ??= RecordedJsFrames.FromBytes(replays[index].bytes);
            _pickerLabels[index] = _loaded[index].Key;
            _current = index;
            Open(_loaded[index], keepIndex: true);
        }

        /// <summary>Show any source (a recording read from a file; later a live sim).</summary>
        public void Open(IFrameSource source, bool keepIndex = false) => LoadSteps.Drain(OpenSteps(source, keepIndex));

        /// <summary>Raised within an open, last: the showcase's own part of it (its stands), in steps (LoadSteps), before <see cref="Opened"/>.</summary>
        public Func<BattleViewer, System.Collections.IEnumerator> Dressing;

        // (an open under way in steps: between two of them there is no fight here for anybody)
        private bool _putting;

        /// <summary>An open left off half way: nothing is shown, and what was built goes with the next open or the viewer.</summary>
        public void LeaveOff() { _source = null; _putting = false; }

        /// <summary>The same open, a piece at a time (LoadSteps).</summary>
        public System.Collections.IEnumerator OpenSteps(IFrameSource source, bool keepIndex = false)
        {
            Prepare();
            _putting = true;
            if (source != null && source.Live) Leftovers.Log(_source != null && _source.Live);
            if (!keepIndex) _current = -1;
            _source = source;
            // (round 27: the worker counts in force and the processor count the machine reports, once a live battle opens)
            if (source != null && source.Live && !_workersLogged) { _workersLogged = true; Debug.Log(ViewerWorkers.Describe()); }
            _a = source.CreateBuffer();
            _b = source.CreateBuffer();
            _mix = source.CreateBuffer();
            _playback.Open(source.FrameCount, source.FrameSeconds);
            yield return "the buffers";
            _arena.Build(source.Arena);
            yield return "the place's own shapes";
            // (whose card each duellist is: his headgear may go by it, and it is asked here first)
            KitShelf.Men(source);
            if (_helmets != null) yield return _helmets.OpenSteps(source);
            LoadSteps.Mark(0.06f);
            yield return _bodies.BuildSteps(source);
            LoadSteps.Mark(0.38f);
            _heads?.Build(source, _bodies);
            // (watched, the crowd's heads are shaped beside the rest of the load; in one go they are made at the first draw that shows them, as ever)
            bool watched = LoadSteps.BudgetMs > 0;
            if (watched) _heads?.BeginCrowd();
            yield return "heads";
            yield return _figures.HandsFeet.BuildSteps(source, _bodies);
            LoadSteps.Mark(0.47f);
            _machines.Build(source, _bodies);
            yield return "machines";
            _horses.Build(source);
            yield return "horses";
            _rebuilder = new FighterRebuilder(_bodies, _heads, _figures.HandsFeet, _horses, _helmets, _machines);
            _rebuilder.Opened(source);
            _names = new string[source.FighterCount];
            for (int i = 0; i < _names.Length; i++)
            {
                FighterInfo info = source.Fighter(i);
                _names[i] = "<color=" + (info.Corner == 0 ? "#ff6b6f" : "#6f9bff") + ">" + info.Name + "</color>";
            }
            _tickerEnd = -1;
            _tickerCount = -1;
            _statsValid = false;
            // (a place of the pilot fights is lit as the page lights it, PlaceView; any other as G1 had it)
            yield return "names";
            yield return _arena.LightSteps(viewCamera);
            LoadSteps.Mark(0.6f);
            if (!_arena.Lit)
            {
                viewCamera.backgroundColor = source.Arena.Sky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = source.Arena.Ring ? new Color(0.30f, 0.32f, 0.38f) : new Color(0.46f, 0.47f, 0.50f);
            }
            // (what is mirrored where the place's steel has no cube of its own: its ambient, not Unity's default skybox)
            Env.AmbientReflection.Publish();
            _rig.Reset();
            _snap = true;
            _lastFrame = -1;
            _status = source.Title;
            _statusLabel = "<color=#cccccc>" + _status + "</color>";
            yield return "the viewer's light";
            if (Dressing != null) yield return Dressing(this);
            LoadSteps.Mark(0.94f);
            if (watched && _heads != null) yield return _heads.CrowdSteps();
            if (watched && _helmets != null) yield return _helmets.ReadySteps(source, _bodies, _heads);
            _putting = false;
            Opened?.Invoke(this);
        }

        // ---- a frame

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.BattleViewer.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_source == null || _putting) return;
            float dt = Time.unscaledDeltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(dt, 1e-4f), 0.05f);
            Tick(dt);
            DrawFrame();
        }

        private IFrameSource _pinSource;
        private double _pinAt = -1;
        private int _pinFrame = -1;

        /// <summary>
        /// (lane smooth-near) This frame's playhead for the live <paramref name="source"/> (a fractional frame), in place of its own
        /// <see cref="IFrameSource.DrawAt"/>: the live watch's <see cref="LiveSmooth"/>. Holds for the frame it was given in only.
        /// </summary>
        public void PinLive(IFrameSource source, double at)
        {
            _pinSource = source;
            _pinAt = at;
            _pinFrame = Time.frameCount;
        }

        /// <summary>Advance the playhead by <paramref name="dt"/> s of real time.</summary>
        public void Tick(float dt)
        {
            if (_source == null) return;
            if (_source.Live)
            {
                // (round 26: an empty profiler marker names the sim frames that arrived since the last frame, for SlowFrameProbe's buckets)
                int count = _source.FrameCount, arrived = _seenFrames < 0 ? 0 : Math.Max(0, count - _seenFrames);
                _seenFrames = count;
                AppliedCost.Frame(arrived);
                Unity.Profiling.ProfilerMarker mark = MarkArrived[Math.Min(arrived, MarkArrived.Length - 1)];
                mark.Begin();
                mark.End();
                _playback.Extend(_source.FrameCount);
                // (slice LS2: a live source pins the playhead where it says, newest − 1 + since; the speed and pause go to the sidecar's ticks)
                // (lane smooth-near: or where the live watch pinned it this frame, run on by real time between the sim's answers)
                double at = _pinSource == _source && _pinFrame == Time.frameCount ? _pinAt : _source.DrawAt;
                if (_source is LiveJsFrames shown) shown.DrawnFrame = at;
                if (at >= 0) { _playback.Seek((float)(at * _source.FrameSeconds)); return; }
            }
            _playback.Advance(dt);
        }

        /// <summary>Read the frames at the playhead, blend, place the camera, draw the men's skins (skinned, instanced) and the rest of them (instanced).</summary>
        public void DrawFrame()
        {
            if (_source == null) return;
            int frame = _playback.Frame;
            if (Mathf.Abs(frame - _lastFrame) > 90 && _lastFrame >= 0) _snap = true;
            _lastFrame = frame;
            FrameCost.Skip();
            _rebuilder?.Watch(_source);
            _source.ReadFrame(frame, _a);
            _source.ReadFrame(Mathf.Min(frame + 1, _source.FrameCount - 1), _b);
            _mix.Blend(_a, _b, _playback.Fraction);
            OrbitRig.Frame(_mix, out Vector2 centre, out float spread);
            _rig.Update(CameraDt ?? Time.unscaledDeltaTime, centre, spread, _snap);
            _snap = false;
            _rig.Place(viewCamera.transform);
            FrameCost.Lap("frames");
            AfterCameraPlaced?.Invoke(this);
            WeaponRenderer.Eye = viewCamera.transform.position;
            _warm.Place(this, _source, _mix);   // (round 35: a live battle's first frames drawn from where the whole army is seen, off the screen)
            FrameCost.Skip();
            FrameCost.Part(null);
            Lapped?.Invoke(null);
            // (lane 5, round 8, by the hub's leave: each part of the frame after the showcase's a profiler marker and a bench lap (Lapped); FrameCost keeps
            // its own laps, "arena" and "bodies" as before and "heads+figures" for the rest; no behaviour change)
            using (MarkArenaFollow.Auto()) _arena.Follow(viewCamera.transform.position);
            Section("arena follow");
            using (MarkArenaAir.Auto()) _arena.UpdateAir(viewCamera, frame * (double)_source.FrameSeconds, _rig.Target);
            Section("arena air");
            using (MarkArenaBodies.Auto()) _arena.UpdateBodies(_mix, viewCamera.transform.position);
            Section("arena bodies");
            FrameCost.Lap("arena");
            _bodies.FightSeconds = (frame + (double)_playback.Fraction) * _source.FrameSeconds;
            using (MarkBodies.Auto()) _bodies.Draw(_source, _mix, viewCamera);
            AfterBodiesPosed?.Invoke(this);
            Section("bodies");
            FrameCost.Lap("bodies");
            using (MarkHelmets.Auto()) _helmets?.Draw(_source, _bodies, _a.Frame, _heads);
            Section("helmets");
            using (MarkHorses.Auto()) _horses.Draw(_source, _bodies.Posed, _bodies, _a.Frame);
            Section("horses");
            using (MarkHeadsDrive.Auto()) _heads?.Drive(_source, _bodies, frame);
            Section("heads drive");
            using (MarkHeads.Auto()) _heads?.Draw(_source, _bodies, viewCamera);
            Section("heads");
            using (MarkFigures.Auto()) _figures.Draw(_source, _bodies.Posed, _bodies, _horses, _heads);
            Section("figures");
            using (MarkMachines.Auto()) _machines.Draw(_source, _bodies.Posed, _bodies);
            Section("machines");
            FrameCost.Lap("heads+figures");
        }

        /// <summary>
        /// After each part of <see cref="DrawFrame"/> past the camera's placing, with the part's name (null: the parts begin): a bench's hook to time each
        /// part and count what it allocated (FxBench, FxCost). Null in play.
        /// </summary>
        public static Action<string> Lapped;

        private static void Section(string name)
        {
            FrameCost.Part(name);   // (w4p: the parts of a long frame, in any build)
            Lapped?.Invoke(name);
        }

        /// <summary>(round 26) The empty markers' names (this, then 0, 1, 2 or 3+): the sim frames that arrived in a live frame.</summary>
        public const string ArrivedMarker = "Hacs.SimFramesArrived.";
        private static readonly Unity.Profiling.ProfilerMarker[] MarkArrived =
        {
            new Unity.Profiling.ProfilerMarker(ArrivedMarker + "0"), new Unity.Profiling.ProfilerMarker(ArrivedMarker + "1"),
            new Unity.Profiling.ProfilerMarker(ArrivedMarker + "2"), new Unity.Profiling.ProfilerMarker(ArrivedMarker + "3+"),
        };
        private int _seenFrames = -1;
        private static bool _workersLogged;

        private static readonly Unity.Profiling.ProfilerMarker MarkArenaFollow = new Unity.Profiling.ProfilerMarker("BattleViewer.ArenaFollow"),
            MarkArenaAir = new Unity.Profiling.ProfilerMarker("BattleViewer.ArenaAir"),
            MarkArenaBodies = new Unity.Profiling.ProfilerMarker("BattleViewer.ArenaBodies"),
            MarkBodies = new Unity.Profiling.ProfilerMarker("BattleViewer.Bodies"),
            MarkHelmets = new Unity.Profiling.ProfilerMarker("BattleViewer.Helmets"),
            MarkHorses = new Unity.Profiling.ProfilerMarker("BattleViewer.Horses"),
            MarkHeadsDrive = new Unity.Profiling.ProfilerMarker("BattleViewer.HeadsDrive"),
            MarkHeads = new Unity.Profiling.ProfilerMarker("BattleViewer.Heads"),
            MarkFigures = new Unity.Profiling.ProfilerMarker("BattleViewer.Figures"),
            MarkMachines = new Unity.Profiling.ProfilerMarker("BattleViewer.Machines");

        /// <summary>The official look (true) or the classic one: the place is built and lit again at once.</summary>
        public bool Official
        {
            get => _arena != null ? _arena.Official : official;
            set
            {
                official = value;
                if (_arena == null) return;
                _arena.Official = value;
                if (_source == null) return;
                _arena.Build(_source.Arena);
                if (!_arena.ApplyLight(viewCamera)) return;
                _arena.Follow(viewCamera.transform.position);
            }
        }

        /// <summary>The camera put on the fight at once, as a new fight's (the captures use it after a seek).</summary>
        public void SnapCamera() => _snap = true;

        // ---- the controls

        private void OnGUI()
        {
            // (nothing drawn: Unity is told to lay nothing out for it either, which it does and allocates for at every event; shown again, from the next frame)
            if (_source == null || _putting || Played) { useGUILayout = false; return; }
            if (!useGUILayout) { useGUILayout = true; return; }
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            _label ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13, wordWrap = false };
            _ticker ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12, wordWrap = false, normal = { textColor = new Color(0.92f, 0.92f, 0.92f) } };
            Event e = Event.current;

            // top: the fights
            GUILayout.BeginArea(new Rect(8, 6, w - 16, 28));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < replays.Length; i++)
            {
                if (GUILayout.Toggle(_current == i, _pickerLabels[i], "Button", Wide88)) { if (_current != i) Open(i); }
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(_statusLabel, _label);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // bottom: the transport
            GUILayout.BeginArea(new Rect(8, h - 64, w - 16, 58), GUI.skin.box);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_playback.Playing ? "Pause" : "Play", Wide64)) TogglePlay();
            if (GUILayout.Button("|<", Wide32)) _playback.Restart();
            if (GUILayout.Button("<", Wide32)) _playback.Step(-1);
            if (GUILayout.Button(">", Wide32)) _playback.Step(1);
            for (int s = 0; s < Speeds.Length; s++)
                if (GUILayout.Toggle(Mathf.Abs(_playback.Speed - Speeds[s]) < 1e-4f, SpeedLabels[s], "Button", Wide44)) _playback.SetSpeed(Speeds[s]);
            GUILayout.Space(10);
            _rig.Follow = GUILayout.Toggle(_rig.Follow, "Follow", Wide60);
            if (GUILayout.Button("Reset view", Wide80)) { _rig.Reset(); _snap = true; }
            _showTicker = GUILayout.Toggle(_showTicker, "Ticker", Wide60);
            GUILayout.FlexibleSpace();
            GUILayout.Label(StatsLabel(), _label);
            GUILayout.EndHorizontal();
            if (!_source.Live)
            {
                float t = GUILayout.HorizontalSlider(_playback.Time, 0f, Mathf.Max(_playback.Duration, 1e-3f));
                if (Mathf.Abs(t - _playback.Time) > 1e-4f) { _playback.Seek(t); _snap = true; }
            }
            GUILayout.EndArea();

            // right: the ticker
            if (_showTicker)
            {
                GUILayout.BeginArea(new Rect(w - 520, 40, 512, h - 120));
                GUILayout.Label(TickerLabel(10), _ticker);
                GUILayout.EndArea();
            }

            // the camera and the keys, after the controls, so a slider keeps its drag
            if (e.type == EventType.MouseDrag && e.button == 0) { _rig.Orbit(e.delta.x * 0.006f, e.delta.y * 0.006f); e.Use(); }
            else if (e.type == EventType.ScrollWheel) { _rig.ZoomBy(Mathf.Pow(1.12f, e.delta.y)); e.Use(); }
            else if (e.type == EventType.KeyDown) Key(e);

        }

        private void Key(Event e)
        {
            switch (e.keyCode)
            {
                case KeyCode.Space: TogglePlay(); e.Use(); break;
                case KeyCode.Comma: _playback.Step(-1); e.Use(); break;
                case KeyCode.Period: _playback.Step(1); e.Use(); break;
                case KeyCode.LeftBracket: StepSpeed(-1); e.Use(); break;
                case KeyCode.RightBracket: StepSpeed(1); e.Use(); break;
                case KeyCode.R: if (_source.Live && LiveRestart != null) LiveRestart(this); else _playback.Restart(); _snap = true; e.Use(); break;
                case KeyCode.F: _rig.Follow = !_rig.Follow; e.Use(); break;
                case KeyCode.Home: _rig.Reset(); _snap = true; e.Use(); break;
                case KeyCode.T: _showTicker = !_showTicker; e.Use(); break;
                case KeyCode.L: Official = !Official; e.Use(); break;
                case KeyCode.Tab: if (replays.Length > 0) Open((_current + 1) % replays.Length); e.Use(); break;
            }
        }

        private void TogglePlay()
        {
            if (!_playback.Playing && _playback.Time >= _playback.Duration) _playback.Restart();
            else _playback.Playing = !_playback.Playing;
        }

        private void StepSpeed(int by)
        {
            int at = Array.FindIndex(Playback.Speeds, s => Mathf.Abs(s - _playback.Speed) < 1e-4f);
            _playback.SetSpeed(Playback.Speeds[Mathf.Clamp(at + by, 0, Playback.Speeds.Length - 1)]);
        }

        /// <summary>The transport's line (time, frame, fps, what was drawn), made again only when one of its numbers as shown changes.</summary>
        private string StatsLabel()
        {
            int frame = _playback.Frame, fps = Mathf.RoundToInt(_fps);
            int[] shown = _statsShown;
            if (_statsValid && shown[0] == frame && shown[1] == fps && shown[2] == _bodies.Instances && shown[3] == _bodies.Calls && shown[4] == _figures.Instances && shown[5] == _figures.Calls) return _statsLabel;
            _statsValid = true;
            shown[0] = frame; shown[1] = fps; shown[2] = _bodies.Instances; shown[3] = _bodies.Calls; shown[4] = _figures.Instances; shown[5] = _figures.Calls;
            _text.Clear();
            _text.Append(_playback.Time.ToString("0.0")).Append(" / ").Append(_playback.Duration.ToString("0.0")).Append(" s   frame ").Append(frame).Append('/').Append(_source.FrameCount - 1)
                .Append("   ").Append(fps).Append(" fps   ").Append(_bodies.Instances).Append(" bodies in ").Append(_bodies.Calls).Append(" calls, ")
                .Append(_figures.Instances).Append(" pieces in ").Append(_figures.Calls).Append(" calls");
            _statsLabel = _text.ToString();
            return _statsLabel;
        }

        /// <summary>The ticker's text (<see cref="TickerText"/>), made again only when the events it shows change.</summary>
        private string TickerLabel(int count)
        {
            var events = _source.Events;
            int frame = _playback.Frame;
            int end = 0;
            while (end < events.Count && events[end].Frame <= frame) end++;
            if (end == _tickerEnd && count == _tickerCount) return _tickerLabel;
            _tickerEnd = end;
            _tickerCount = count;
            _tickerLabel = TickerText(count);
            return _tickerLabel;
        }

        /// <summary>The last <paramref name="count"/> events up to the playhead, newest last, as rich text.</summary>
        public string TickerText(int count)
        {
            _text.Clear();
            var events = _source.Events;
            int frame = _playback.Frame;
            int end = 0;
            while (end < events.Count && events[end].Frame <= frame) end++;
            for (int i = Math.Max(0, end - count); i < end; i++)
            {
                FightEvent e = events[i];
                _text.Append("<color=#9aa0a6>").Append((e.Frame * _source.FrameSeconds).ToString("0.0").PadLeft(5)).Append("s</color>  ");
                _text.Append(Name(e.A)).Append(' ');
                _text.Append("<b>").Append(e.Kind).Append("</b> ");
                if (e.B >= 0) _text.Append(Name(e.B)).Append(' ');
                if (!string.IsNullOrEmpty(e.Text)) _text.Append("<color=#cfd3d8>").Append(e.Text).Append("</color>");
                _text.Append('\n');
            }
            return _text.ToString();
        }

        private string Name(int fighter) => fighter < 0 || fighter >= _names.Length ? "" : _names[fighter];
    }
}
