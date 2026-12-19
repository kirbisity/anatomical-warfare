using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Hacs.Sim;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The live loop (slice F4): one editor kept open watches <c>unity/Live/look.json</c>. When the file changes, its values are put over the kept look
    /// (<see cref="ShowcaseDirector.Retune"/>: profile.*, look.*, forest.*, grade.*) and the flagship's fight is rendered at a shot of the cut to
    /// <c>Live/out/NAME.png</c>, with <c>NAME.json</c> beside it (luma percentiles, clipped and crushed shares, the men against their surround, the milliseconds)
    /// and, when "ref" names a picture, <c>NAME-ab.png</c>: the frame beside the reference. Keys beside the values:
    ///   "shot": "intosun" | "faces" | "slowblow" | "wideend" | any part of a still's name | "all"; or "clip": seconds of the cut
    ///   "record": "name" (the whole cut to Live/out/name.mp4, "mbps": 24), "size": [960, 540], "out": "name", "ref": "path.jpg", "id": anything (echoed in Live/done.txt when the frames are written)
    /// It also renders again after a script or shader change came in (<see cref="LiveRefresh"/>).
    /// A look.json with "play" is a run in Play instead (slice LS2: <see cref="LivePlay"/>, the live watch recorded), run once.
    /// </summary>
    [InitializeOnLoad]
    public static class LiveLook
    {
        private static ShowcaseDirector _director;
        private static BattleViewer _viewer;
        private static ShowcaseCut _cut;
        private static List<ShowcaseClip.Still> _stills;
        private static RenderTexture _target;
        private static string _stamp = "";
        private static double _next;
        private static int _stage = -1, _shot;
        private static readonly List<(string name, float time)> Shots = new List<(string, float)>();
        private static Stopwatch _watch;
        private static float _fightAt = -1f;
        private struct View { public Vector3 Eye, Aim; public float Fov, At, Aperture; }
        // (C1: "takes": { name: { "from", "to" (the fight's seconds), "speed", "eye", "eye2", "aim", "aim2" (m from the men's middle; "world": true: the eye's in the place's own axes),
        // "fov", "fov2", "aperture" } }: the clip recorded as these takes in their names' order, each camera eased from its first place to its second, in place of the planned cut)
        private sealed class Take { public string Name; public float From, To, Speed = 1f, Fov = 40f, Fov2 = -1f, Aperture = 8f; public Vector3 Eye, Eye2, Aim, Aim2; public bool Has2, HasAim2, World; public float Seconds => Mathf.Max(0.05f, (To - From) / Mathf.Max(0.05f, Speed)); }
        private static readonly List<Take> Takes = new List<Take>();
        private static FrameBuffer _probe;
        private static bool _byTake;

        private static void ReadTakes()
        {
            Takes.Clear();
            var named = new SortedDictionary<string, Take>(StringComparer.Ordinal);
            foreach (var pair in ShowcaseTuning.Under("takes"))
            {
                int dot = pair.Key.LastIndexOf('.');
                if (dot <= 0) continue;
                string name = pair.Key.Substring(0, dot), field = pair.Key.Substring(dot + 1);
                if (!named.TryGetValue(name, out Take take)) named[name] = take = new Take { Name = name };
                Vector3 V() { var a = (double[])pair.Value; return new Vector3((float)a[0], (float)a[1], (float)a[2]); }
                float F() => (float)(double)pair.Value;
                switch (field)
                {
                    case "from": take.From = F(); break;
                    case "to": take.To = F(); break;
                    case "speed": take.Speed = F(); break;
                    case "fov": take.Fov = F(); break;
                    case "fov2": take.Fov2 = F(); break;
                    case "aperture": take.Aperture = F(); break;
                    case "eye": take.Eye = V(); break;
                    case "eye2": take.Eye2 = V(); take.Has2 = true; break;
                    case "aim": take.Aim = V(); break;
                    case "aim2": take.Aim2 = V(); take.HasAim2 = true; break;
                    case "world": take.World = pair.Value is bool b && b; break;
                }
            }
            Takes.AddRange(named.Values);
        }

        // the men's middle on the ground at a second of the fight, eased over a second of it
        private static Vector3 Middle(float seconds)
        {
            IFrameSource source = _viewer.Source;
            _probe ??= source.CreateBuffer();
            Vector3 sum = Vector3.zero; int n = 0;
            for (int k = -3; k <= 3; k++)
            {
                int frame = Mathf.Clamp(Mathf.RoundToInt((seconds + k * 0.18f) / source.FrameSeconds), 0, source.FrameCount - 1);
                source.ReadFrame(frame, _probe);
                for (int i = 0; i < source.FighterCount; i++) { Vector3 p = _probe.Particle(i, P.Pelvis); sum += new Vector3(p.x, 0f, p.z); n++; }
            }
            return n > 0 ? sum / n : Vector3.zero;
        }

        // the take the clip is in at its second t, the director's camera held as the take has it; the fight's second shown
        private static float HoldTake(float t)
        {
            float start = 0f;
            for (int i = 0; i < Takes.Count; i++)
            {
                Take take = Takes[i];
                if (t < start + take.Seconds || i == Takes.Count - 1)
                {
                    float u = Mathf.Clamp01((t - start) / take.Seconds), ease = u * u * (3f - 2f * u);
                    float fight = Mathf.Lerp(take.From, take.To, u);
                    Vector3 middle = Middle(fight);
                    Vector3 eye = Vector3.Lerp(take.Eye, take.Has2 ? take.Eye2 : take.Eye, ease), aim = Vector3.Lerp(take.Aim, take.HasAim2 ? take.Aim2 : take.Aim, ease);
                    _director.Holding = true;
                    _director.HoldEye = take.World ? eye : middle + eye;
                    _director.HoldAim = middle + aim;
                    _director.HoldFov = Mathf.Lerp(take.Fov, take.Fov2 > 0f ? take.Fov2 : take.Fov, ease);
                    _director.HoldAperture = take.Aperture;
                    _director.HoldFirst = t - start < 1.5f / Fps;
                    return fight;
                }
                start += take.Seconds;
            }
            return 0f;
        }
        private static readonly Dictionary<string, View> Views = new Dictionary<string, View>();
        private static string _id = "", _ref, _out, _replay = "duel-sengoku";
        private static int _width = 960, _height = 540;
        private static readonly StringBuilder Report = new StringBuilder();
        // the clip being recorded ("record": "name"): its encoder, the frame it is at, the frames' cost
        private static UnityEditor.Media.MediaEncoder _encoder;
        private static Texture2D _frame;
        private static int _k, _total;
        private static double _drawMs, _renderMs, _worstMs;
        private const int Fps = 30;

        static LiveLook()
        {
            ShowcaseForest.Load = LoadAsset;
            if (!LiveRefresh.Active) return;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Close;
        }

        /// <summary>Render the current look.json again (a shader or a script has changed).</summary>
        public static void Rerun() => _stamp = "";

        /// <summary>
        /// A bridge look is over: its look.json is set aside as look.json.off (so no later reload or start of the editor applies it again) and the
        /// showcase it opened is closed, its quality level and URP state given back, so the next job (UnitSheets on the Battle scene) draws as it would
        /// without it. Before this, the file stayed and was applied again at every reload: the showcase's quality level left on, every UnitSheets cell came
        /// out black or white with a NullReferenceException in URP's DecalScreenSpaceRenderPass.
        /// </summary>
        internal static void Consume()
        {
            _stage = -1;
            if (_encoder != null) { try { _encoder.Dispose(); } catch (Exception e) { Debug.LogWarning("[live] encoder: " + e.Message); } _encoder = null; }
            Close();
            _replay = "duel-sengoku";
            string file = Path.Combine(LiveRefresh.Folder, "look.json"), off = file + ".off";
            try
            {
                if (File.Exists(file))
                {
                    if (File.Exists(off)) File.Delete(off);
                    File.Move(file, off);
                }
            }
            catch (IOException e) { Debug.LogWarning("[live] look.json not set aside: " + e.Message); }
            _stamp = "";
        }

        // an asset by its path, its import put right first (a normal map as one, a packed map linear, the sky's picture whole)
        internal static UnityEngine.Object LoadAsset(string path, Type type)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool normal = path.Contains("_nor_"), packed = path.Contains("_arm_"), sky = path.EndsWith(".hdr", StringComparison.Ordinal);
                bool changed = false;
                if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
                if (packed && importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
                if (sky && importer.maxTextureSize < 4096) { importer.maxTextureSize = 4096; importer.wrapModeU = TextureWrapMode.Repeat; importer.wrapModeV = TextureWrapMode.Clamp; changed = true; }
                if (!sky && importer.anisoLevel < 8) { importer.anisoLevel = 8; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath(path, type);
        }

        private static void Close()
        {
            try
            {
                if (_viewer != null && _viewer.ViewCamera != null) _viewer.ViewCamera.targetTexture = null;
                if (_director != null) { _director.SetCut(null); _director.End(); }
                if (_target != null) _target.Release();
            }
            catch (Exception e) { Debug.LogWarning("[live] closing: " + e.Message); }
            _director = null; _viewer = null; _target = null;
        }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (_stage >= 0)
            {
                try { Step(); }
                catch (Exception e) { Fail(e); }
                return;
            }
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.1;
            string file = Path.Combine(LiveRefresh.Folder, "look.json");
            if (!File.Exists(file)) return;
            string stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString();
            if (stamp == _stamp) return;
            _stamp = stamp;
            try
            {
                string json = File.ReadAllText(file);
                if (LivePlay.Asks(json))
                {
                    // (a run in Play: once for this file, not again after the reload Play brings, nor after a refresh)
                    if (SessionState.GetString("hacs.live.played", "") == stamp) return;
                    SessionState.SetString("hacs.live.played", stamp);
                    Close();
                    LivePlay.Begin(json);
                    return;
                }
                Start(json);
            }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            _stage = -1;
            Debug.LogError("[live] " + e);
            File.WriteAllText(Path.Combine(LiveRefresh.Folder, "done.txt"), _id + " error\n" + e + "\n");
        }

        private static void Start(string json)
        {
            _watch = Stopwatch.StartNew();
            Report.Clear();
            // (C1: "replay": the fight shown, the flagship's own unless named; another one opens the scene again)
            {
                var m = System.Text.RegularExpressions.Regex.Match(json, "\"replay\"\\s*:\\s*\"([^\"]+)\"");
                string replayWanted = m.Success ? m.Groups[1].Value : "duel-sengoku";
                if (replayWanted != _replay) { Close(); _replay = replayWanted; }
            }
            if (_director == null)
            {
                _director = ShowcaseCapture.OpenScene();
                _viewer = _director.Viewer;
                var replay = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + _replay + ".bytes") ?? throw new FileNotFoundException("no replay " + _replay);
                UnityEngine.Random.InitState(1234);
                _viewer.Open(RecordedJsFrames.FromBytes(replay.bytes));
                _viewer.Playback.Playing = false;
                _director.SetLook(ShowcaseLooks.ForPlace(ShowcaseLooks.PlaceOf(_viewer.Source)));
                _director.ProbeSync = true;
                _cut = _director.BeginCut(21f);
                _stills = ShowcaseClip.StillsOf(_cut);
                Debug.Log("[live] " + _cut.Describe());
                for (int i = 0; i < _viewer.Source.FighterCount; i++) if (_viewer.Bodies != null && _viewer.Bodies.ArmourNote(i) != null) Debug.Log("[live] man " + i + " undressed: " + _viewer.Bodies.ArmourNote(i));
                Report.Append("opened in ").Append(_watch.ElapsedMilliseconds).Append(" ms; ");
            }
            _director.Retune(json);
            object Value(string key) => ShowcaseTuning.Values.TryGetValue(key, out object v) ? v : null;
            _id = Value("id")?.ToString() ?? "";
            _ref = Value("ref") as string;
            _out = Value("out") as string;
            if (Value("size") is double[] size && size.Length == 2) { _width = (int)size[0]; _height = (int)size[1]; }
            if (_target == null || _target.width != _width || _target.height != _height)
            {
                if (_target != null) { _viewer.ViewCamera.targetTexture = null; _target.Release(); }
                _target = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32);
            }
            _viewer.ViewCamera.targetTexture = _target;
            _viewer.ViewCamera.aspect = _width / (float)_height;
            Shots.Clear();
            // (C1: "eye", "aim", "fov": the camera held there over the cut's; "at": the fight's second shown, with them)
            _director.Holding = Value("eye") is double[] && Value("aim") is double[];
            if (_director.Holding)
            {
                double[] eye = (double[])Value("eye"), aim = (double[])Value("aim");
                _director.HoldEye = new Vector3((float)eye[0], (float)eye[1], (float)eye[2]);
                _director.HoldAim = new Vector3((float)aim[0], (float)aim[1], (float)aim[2]);
                _director.HoldFov = Value("fov") is double fov ? (float)fov : 40f;
                _director.HoldAperture = Value("aperture") is double stop ? (float)stop : 0f;
            }
            _fightAt = Value("at") is double at ? (float)at : -1f;
            if (Value("record") is string record)
            {
                // the whole cut as an H.264 MP4 (the editor's own encoder), frame by frame; its frames' cost (draw, render) goes in done.txt
                string folder = Path.Combine(LiveRefresh.Folder, "out");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, record + ".mp4");
                if (File.Exists(path)) File.Delete(path);
                float mbps = Value("mbps") is double rate ? (float)rate : 24f;
                var h264 = new UnityEditor.Media.H264EncoderAttributes { gopSize = Fps, numConsecutiveBFrames = 2, profile = UnityEditor.VideoEncodingProfile.H264High };
                var video = new UnityEditor.Media.VideoTrackEncoderAttributes(h264) { frameRate = new UnityEditor.Media.MediaRational(Fps), width = (uint)_width, height = (uint)_height, includeAlpha = false, bitRateMode = UnityEditor.VideoBitrateMode.High, targetBitRate = (uint)(mbps * 1e6f) };
                _encoder = new UnityEditor.Media.MediaEncoder(path, video);
                _frame = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
                _director.Holding = false; _fightAt = -1f;
                ReadTakes();
                float seconds = _cut.ClipSeconds;
                if (Takes.Count > 0) { seconds = 0f; foreach (Take take in Takes) seconds += take.Seconds; }
                _total = Mathf.RoundToInt(seconds * Fps);
                _k = -3; _drawMs = _renderMs = _worstMs = 0;
                _stage = 10;
                return;
            }
            // (C1: "views": { name: { "eye", "aim", "fov", "at" } }: stills of the fight's second "at" from a held camera; "shot" picks among them by name, or all)
            Views.Clear();
            foreach (var pair in ShowcaseTuning.Under("views"))
            {
                int dot = pair.Key.LastIndexOf('.');
                if (dot <= 0) continue;
                string view = pair.Key.Substring(0, dot), field = pair.Key.Substring(dot + 1);
                if (!Views.TryGetValue(view, out View held)) held = new View { Fov = 40f, At = 0f };
                if (field == "eye" && pair.Value is double[] e) held.Eye = new Vector3((float)e[0], (float)e[1], (float)e[2]);
                else if (field == "aim" && pair.Value is double[] a) held.Aim = new Vector3((float)a[0], (float)a[1], (float)a[2]);
                else if (field == "fov" && pair.Value is double f) held.Fov = (float)f;
                else if (field == "at" && pair.Value is double s) held.At = (float)s;
                else if (field == "aperture" && pair.Value is double p) held.Aperture = (float)p;
                Views[view] = held;
            }
            string shot = Value("shot") as string ?? (Views.Count > 0 ? "all" : "intosun");
            if (Views.Count > 0 && !(Value("clip") is double) && !_director.Holding)
            {
                foreach (var pair in Views) if (shot == "all" || pair.Key.Contains(shot)) Shots.Add((pair.Key, -1f));
                if (Shots.Count == 0) throw new ArgumentException("no view named like " + shot);
                _shot = 0; _stage = 0;
                return;
            }
            ReadTakes();
            _byTake = Value("clip") is double && Takes.Count > 0 && !_director.Holding;
            if (Value("clip") is double clip) Shots.Add((_out ?? "clip" + clip.ToString("0.00", CultureInfo.InvariantCulture), (float)clip));
            else
                foreach (ShowcaseClip.Still s in _stills)
                {
                    bool wanted = shot == "all" ? s.Name.Contains("intosun") || s.Name.Contains("faces") || s.Name.Contains("slowblow") || s.Name.Contains("wideend") : s.Name.Contains(shot);
                    if (wanted) Shots.Add((shot == "all" || _out == null ? s.Name : _out, s.Time));
                }
            if (Shots.Count == 0) throw new ArgumentException("no still named like " + shot + " (the cut has: " + string.Join(", ", _stills.ConvertAll(s => s.Name)) + ")");
            _shot = 0;
            _stage = 0;
        }

        private static void Draw(float t)
        {
            if (_stage == 10) _fightAt = Takes.Count > 0 ? HoldTake(t) : -1f;
            _viewer.Playback.Seek(_fightAt >= 0f ? _fightAt : _cut.FightAt(t));
            _director.CutTime = t;
            _viewer.DrawFrame();
            _director.Tick();
        }

        private static void Step()
        {
            if (_stage == 10) { Record(); return; }
            (string name, float time) = Shots[_shot];
            if (_byTake) { _fightAt = HoldTake(time); _director.HoldFirst = true; }
            if (time < 0f && Views.TryGetValue(name, out View view))
            {
                _director.HoldFirst = true; _director.Holding = true; _director.HoldEye = view.Eye; _director.HoldAim = view.Aim; _director.HoldFov = view.Fov; _director.HoldAperture = view.Aperture;
                _fightAt = view.At; time = 0f;
            }
            Draw(time);
            // (two frames for the fight's probe to be taken and read at this shot, the third rendered)
            if (_stage < 2) { _stage++; return; }
            _viewer.ViewCamera.Render();
            var frame = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
            RenderTexture.active = _target;
            // (F5: the frame's cost: rendered five times more, each waited for by reading a pixel back)
            frame.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            var cost = Stopwatch.StartNew();
            for (int i = 0; i < 5; i++) { _viewer.ViewCamera.Render(); RenderTexture.active = _target; frame.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); }
            Report.Append("render ").Append((cost.Elapsed.TotalMilliseconds / 5).ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms; ");
            frame.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
            frame.Apply(false);
            RenderTexture.active = null;
            string folder = Path.Combine(LiveRefresh.Folder, "out");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            string metrics = Metrics(frame, name);
            File.WriteAllText(Path.Combine(folder, name + ".json"), metrics);
            if (!string.IsNullOrEmpty(_ref) && File.Exists(_ref)) Beside(frame, _ref, Path.Combine(folder, name + "-ab.png"));
            UnityEngine.Object.DestroyImmediate(frame);
            Report.Append(name).Append(' ').Append(metrics.Replace("\n", " ")).Append('\n');
            _shot++;
            _stage = 0;
            if (_shot < Shots.Count) return;
            _stage = -1;
            string unknown = ShowcaseTuning.Unknown.Count > 0 ? "UNKNOWN PATHS: " + string.Join(", ", ShowcaseTuning.Unknown) + "\n" : "";
            File.WriteAllText(Path.Combine(LiveRefresh.Folder, "done.txt"), _id + " ok " + _watch.ElapsedMilliseconds + " ms\n" + unknown + Report);
        }

        private static void Record()
        {
            float t = Mathf.Max(0, _k) / (float)Fps;
            var one = Stopwatch.StartNew();
            Draw(t);
            double draw = one.Elapsed.TotalMilliseconds;
            if (_k < 0)
            {
                _k++;
                if (_k == 0) { _director.Dust?.Clear(); _director.Sparks?.Clear(); _director.Leaves?.Clear(); }
                return;
            }
            _viewer.ViewCamera.Render();
            RenderTexture.active = _target;
            _frame.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            double all = one.Elapsed.TotalMilliseconds;
            _frame.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
            _frame.Apply(false);
            RenderTexture.active = null;
            _encoder.AddFrame(_frame);
            if (_k >= 5) { _drawMs += draw; _renderMs += all - draw; _worstMs = Math.Max(_worstMs, all); }
            _k++;
            if (_k < _total) return;
            _encoder.Dispose(); _encoder = null;
            UnityEngine.Object.DestroyImmediate(_frame);
            _stage = -1;
            int n = Mathf.Max(1, _total - 5);
            File.WriteAllText(Path.Combine(LiveRefresh.Folder, "done.txt"), _id + " ok " + _watch.ElapsedMilliseconds + " ms\nrecorded " + _total + " frames at " + _width + "x" + _height + "; a frame: draw " + (_drawMs / n).ToString("0.0", CultureInfo.InvariantCulture)
                + " ms, render " + (_renderMs / n).ToString("0.0", CultureInfo.InvariantCulture) + " ms, the slowest " + _worstMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms\n");
        }

        // luma (of the picture's own sRGB values) percentiles, the clipped and crushed shares, the mean colour, and the men against the ground round them
        private static string Metrics(Texture2D frame, string name)
        {
            Color32[] pixels = frame.GetPixels32();
            var histogram = new int[256];
            double r = 0, g = 0, b = 0;
            var luma = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                byte y = (byte)Mathf.Clamp(Mathf.RoundToInt(0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b), 0, 255);
                luma[i] = y; histogram[y]++;
                r += c.r; g += c.g; b += c.b;
            }
            float Percentile(float share)
            {
                long want = (long)(pixels.Length * share), seen = 0;
                for (int v = 0; v < 256; v++) { seen += histogram[v]; if (seen >= want) return v / 255f; }
                return 1f;
            }
            long clipped = 0, crushed = 0, sum = 0;
            for (int v = 0; v < 256; v++) { if (v >= 250) clipped += histogram[v]; if (v <= 5) crushed += histogram[v]; sum += (long)v * histogram[v]; }
            // the men: a box round each (pelvis to head, as wide as tall / 2) against the ring of twice the box
            double men = 0, round = 0; long menCount = 0, roundCount = 0;
            Camera camera = _viewer.ViewCamera;
            FrameBuffer drawn = _viewer.Drawn;
            if (drawn != null)
                for (int i = 0; i < drawn.FighterCount; i++)
                {
                    Vector3 pelvis = camera.WorldToViewportPoint(drawn.Particle(i, P.Pelvis)), head = camera.WorldToViewportPoint(drawn.Particle(i, P.Pelvis) + Vector3.up * 0.75f);
                    if (pelvis.z <= 0) continue;
                    float half = Mathf.Abs(head.y - pelvis.y) * frame.height;
                    int cx = (int)(pelvis.x * frame.width), cy = (int)(pelvis.y * frame.height);
                    for (int y = cy - (int)(half * 2.4f); y <= cy + (int)(half * 2.4f); y++)
                        for (int x = cx - (int)(half * 1.4f); x <= cx + (int)(half * 1.4f); x++)
                        {
                            if (x < 0 || y < 0 || x >= frame.width || y >= frame.height) continue;
                            bool inside = Mathf.Abs(x - cx) <= half * 0.45f && Mathf.Abs(y - cy) <= half * 1.2f;
                            if (inside) { men += luma[y * frame.width + x]; menCount++; } else { round += luma[y * frame.width + x]; roundCount++; }
                        }
                }
            var inv = CultureInfo.InvariantCulture;
            string F(double v) => v.ToString("0.000", inv);
            double menLuma = menCount > 0 ? men / menCount / 255 : 0, roundLuma = roundCount > 0 ? round / roundCount / 255 : 0;
            return "{\"name\":\"" + name + "\",\"mean\":" + F(sum / 255.0 / pixels.Length) + ",\"p1\":" + F(Percentile(0.01f)) + ",\"p5\":" + F(Percentile(0.05f)) + ",\"p50\":" + F(Percentile(0.5f)) + ",\"p95\":" + F(Percentile(0.95f)) + ",\"p99\":" + F(Percentile(0.99f))
                + ",\"clipped\":" + F(clipped / (double)pixels.Length) + ",\"crushed\":" + F(crushed / (double)pixels.Length)
                + ",\"rgb\":[" + F(r / 255 / pixels.Length) + "," + F(g / 255 / pixels.Length) + "," + F(b / 255 / pixels.Length) + "]"
                + ",\"eye\":[" + F(camera.transform.position.x) + "," + F(camera.transform.position.y) + "," + F(camera.transform.position.z) + "]" + ",\"at\":\"" + Where(drawn) + "\"" + ",\"men\":" + F(menLuma) + ",\"round\":" + F(roundLuma) + ",\"menContrast\":" + F(menLuma - roundLuma) + "}\n";
        }

        // where the men's hips are (x z, a man after another), for planning the cameras
        private static string Where(FrameBuffer drawn)
        {
            if (drawn == null) return "";
            var text = new StringBuilder();
            for (int i = 0; i < drawn.FighterCount && i < 4; i++) { Vector3 p = drawn.Particle(i, P.Pelvis); text.Append(p.x.ToString("0.0", CultureInfo.InvariantCulture)).Append(' ').Append(p.z.ToString("0.0", CultureInfo.InvariantCulture)).Append(i + 1 < drawn.FighterCount ? " | " : ""); }
            return text.ToString();
        }

        // the frame beside a reference picture (the reference cropped to the frame's shape)
        private static void Beside(Texture2D frame, string reference, string path)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!source.LoadImage(File.ReadAllBytes(reference))) { UnityEngine.Object.DestroyImmediate(source); return; }
            int w = frame.width, h = frame.height;
            var scaled = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            float want = w / (float)h, have = source.width / (float)source.height;
            Vector2 scale = have > want ? new Vector2(want / have, 1f) : new Vector2(1f, have / want);
            Graphics.Blit(source, scaled, scale, (Vector2.one - scale) * 0.5f);
            var both = new Texture2D(w * 2, h, TextureFormat.RGBA32, false);
            both.SetPixels32(0, 0, w, h, frame.GetPixels32());
            RenderTexture.active = scaled;
            both.ReadPixels(new Rect(0, 0, w, h), w, 0);
            RenderTexture.active = null;
            both.Apply(false);
            File.WriteAllBytes(path, both.EncodeToPNG());
            RenderTexture.ReleaseTemporary(scaled);
            UnityEngine.Object.DestroyImmediate(source);
            UnityEngine.Object.DestroyImmediate(both);
        }
    }
}
