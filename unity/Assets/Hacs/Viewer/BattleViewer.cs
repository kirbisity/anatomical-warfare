using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The battle viewer: plays a fight from an <see cref="IFrameSource"/> (the recorded JS fights in Replays/ now), drawn instanced
    /// (<see cref="FigureRenderer"/>), with the JS camera's orbit (<see cref="OrbitRig"/>), play/pause, 0.25x to 4x, a scrub bar, single steps, a
    /// fight picker and an event ticker. Controls are IMGUI (no UI assets): left drag orbits, wheel zooms, Space plays or pauses,
    /// comma and period step a frame back and forward, [ and ] change the speed, R restarts, F toggles following the fight, Home resets the camera,
    /// Tab picks the next fight, T hides the ticker.
    /// The scene is built by Hacs.Viewer.Editor.ViewerSceneBuilder (Assets/Hacs/Viewer/Battle.unity).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleViewer : MonoBehaviour
    {
        [SerializeField] private TextAsset[] replays = Array.Empty<TextAsset>();
        [SerializeField] private Material material;
        [SerializeField] private Camera viewCamera;

        private readonly Playback _playback = new Playback();
        private readonly OrbitRig _rig = new OrbitRig();
        private IFrameSource[] _loaded;
        private IFrameSource _source;
        private FrameBuffer _a, _b, _mix;
        private FigureRenderer _figures;
        private ArenaView _arena;
        private int _current = -1;
        private int _lastFrame = -1;
        private bool _showTicker = true;
        private bool _snap;
        private float _fps = 60f;
        private string _status = "";
        private readonly StringBuilder _text = new StringBuilder();
        private GUIStyle _label, _ticker;
        private Vector2 _tickerScroll;

        public IFrameSource Source => _source;
        public Playback Playback => _playback;
        public OrbitRig Rig => _rig;
        public FigureRenderer Figures => _figures;
        public int ReplayCount => replays.Length;
        public string ReplayName(int index) => replays[index].name;
        public Camera ViewCamera => viewCamera;

        /// <summary>The blended frame the last <see cref="DrawFrame"/> drew (for the editor's captures and tests).</summary>
        public FrameBuffer Drawn => _mix;

        // ---- setup

        public void Configure(TextAsset[] fights, Material mat, Camera cam)
        {
            replays = fights;
            material = mat;
            viewCamera = cam;
        }

        private void Awake() => Prepare();

        private void Prepare()
        {
            if (_figures != null) return;
            if (material == null) material = new Material(Shader.Find("Hacs/Instanced"));
            material.enableInstancing = true;
            if (viewCamera == null) viewCamera = Camera.main;
            _figures = new FigureRenderer(material);
            _arena = new ArenaView(transform, material);
            _loaded = new IFrameSource[replays.Length];
            viewCamera.fieldOfView = OrbitRig.FieldOfView;
            viewCamera.nearClipPlane = 0.1f;
            viewCamera.farClipPlane = 4000f;
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        private void Start()
        {
            // a replay named on the command line (-replay <file>), for the editor's bench and for trying a recording not in the project
            string[] args = Environment.GetCommandLineArgs();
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
            _current = index;
            Open(_loaded[index], keepIndex: true);
        }

        /// <summary>Show any source (a recording read from a file; later a live sim).</summary>
        public void Open(IFrameSource source, bool keepIndex = false)
        {
            Prepare();
            if (!keepIndex) _current = -1;
            _source = source;
            _a = source.CreateBuffer();
            _b = source.CreateBuffer();
            _mix = source.CreateBuffer();
            _playback.Open(source.FrameCount, source.FrameSeconds);
            _arena.Build(source.Arena);
            viewCamera.backgroundColor = source.Arena.Sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = source.Arena.Ring ? new Color(0.30f, 0.32f, 0.38f) : new Color(0.46f, 0.47f, 0.50f);
            _rig.Reset();
            _snap = true;
            _lastFrame = -1;
            _status = source.Title;
        }

        // ---- a frame

        private void Update()
        {
            if (_source == null) return;
            float dt = Time.unscaledDeltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(dt, 1e-4f), 0.05f);
            Tick(dt);
            DrawFrame();
        }

        /// <summary>Advance the playhead by <paramref name="dt"/> s of real time.</summary>
        public void Tick(float dt)
        {
            if (_source == null) return;
            if (_source.Live) _playback.Extend(_source.FrameCount);
            _playback.Advance(dt);
        }

        /// <summary>Read the frames at the playhead, blend, place the camera, draw the figures (instanced).</summary>
        public void DrawFrame()
        {
            if (_source == null) return;
            int frame = _playback.Frame;
            if (Mathf.Abs(frame - _lastFrame) > 90 && _lastFrame >= 0) _snap = true;
            _lastFrame = frame;
            _source.ReadFrame(frame, _a);
            _source.ReadFrame(Mathf.Min(frame + 1, _source.FrameCount - 1), _b);
            _mix.Blend(_a, _b, _playback.Fraction);
            OrbitRig.Frame(_mix, out Vector2 centre, out float spread);
            _rig.Update(Time.unscaledDeltaTime, centre, spread, _snap);
            _snap = false;
            _rig.Place(viewCamera.transform);
            _figures.Draw(_source, _mix);
        }

        /// <summary>The camera put on the fight at once, as a new fight's (the captures use it after a seek).</summary>
        public void SnapCamera() => _snap = true;

        // ---- the controls

        private void OnGUI()
        {
            if (_source == null) return;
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
                string name = _loaded[i]?.Key ?? replays[i].name;
                if (GUILayout.Toggle(_current == i, name, "Button", GUILayout.Width(88))) { if (_current != i) Open(i); }
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("<color=#cccccc>" + _status + "</color>", _label);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // bottom: the transport
            GUILayout.BeginArea(new Rect(8, h - 64, w - 16, 58), GUI.skin.box);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_playback.Playing ? "Pause" : "Play", GUILayout.Width(64))) TogglePlay();
            if (GUILayout.Button("|<", GUILayout.Width(32))) _playback.Restart();
            if (GUILayout.Button("<", GUILayout.Width(32))) _playback.Step(-1);
            if (GUILayout.Button(">", GUILayout.Width(32))) _playback.Step(1);
            foreach (float s in Playback.Speeds)
                if (GUILayout.Toggle(Mathf.Abs(_playback.Speed - s) < 1e-4f, s + "x", "Button", GUILayout.Width(44))) _playback.SetSpeed(s);
            GUILayout.Space(10);
            _rig.Follow = GUILayout.Toggle(_rig.Follow, "Follow", GUILayout.Width(60));
            if (GUILayout.Button("Reset view", GUILayout.Width(80))) { _rig.Reset(); _snap = true; }
            _showTicker = GUILayout.Toggle(_showTicker, "Ticker", GUILayout.Width(60));
            GUILayout.FlexibleSpace();
            GUILayout.Label(string.Format("{0:0.0} / {1:0.0} s   frame {2}/{3}   {4:0} fps   {5} instances, {6} calls", _playback.Time, _playback.Duration, _playback.Frame, _source.FrameCount - 1, _fps, _figures.Instances, _figures.Calls), _label);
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
                GUILayout.Label(TickerText(10), _ticker);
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
                case KeyCode.R: _playback.Restart(); _snap = true; e.Use(); break;
                case KeyCode.F: _rig.Follow = !_rig.Follow; e.Use(); break;
                case KeyCode.Home: _rig.Reset(); _snap = true; e.Use(); break;
                case KeyCode.T: _showTicker = !_showTicker; e.Use(); break;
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
                _text.Append(string.Format("<color=#9aa0a6>{0,5:0.0}s</color>  ", e.Frame * _source.FrameSeconds));
                _text.Append(Name(e.A)).Append(' ');
                _text.Append("<b>").Append(e.Kind).Append("</b> ");
                if (e.B >= 0) _text.Append(Name(e.B)).Append(' ');
                if (!string.IsNullOrEmpty(e.Text)) _text.Append("<color=#cfd3d8>").Append(e.Text).Append("</color>");
                _text.Append('\n');
            }
            return _text.ToString();
        }

        private string Name(int fighter)
        {
            if (fighter < 0 || fighter >= _source.FighterCount) return "";
            FighterInfo info = _source.Fighter(fighter);
            return string.Format("<color={0}>{1}</color>", info.Corner == 0 ? "#ff6b6f" : "#6f9bff", info.Name);
        }
    }
}
