using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The live watch in Play, driven from the live loop (slice LS2). <c>"play": "live"</c> in <c>unity/Live/look.json</c> opens the showcase, enters Play,
    /// and watches duel-sengoku live in the wood (<see cref="ShowcaseDirector.WatchLive"/>: the sidecar steps it, the causal cameras follow it); each frame
    /// is rendered at <c>"size"</c> and, with <c>"record": "name"</c>, written to <c>Live/out/name.mp4</c> (H.264, 30 fps, as <see cref="ShowcaseClip"/>
    /// writes the flagship). The run is in lockstep at 1/30 s a frame (each frame's tick answered before it is drawn), so the clip is the same whatever the
    /// machine's pace. <c>"play": "replay"</c> plays the replay duel-sengoku.bytes the same way (no sidecar): the bench's other half.
    /// When <c>"seconds"</c> of fight have been drawn it stops the bout (its recording comes back), leaves Play, checks that no sidecar is left, and writes
    /// <c>Live/done.txt</c>: the world's hash at step 900 from the status (and from the recording), the frames' cost, the round trips, the orphans.
    /// Keys: "play", "record", "seconds" (20), "size" ([1920,1080]), "seed" (7), "mbps" (24), "id".
    /// <c>"play": "keys"</c> (slice LS4) plays the knight live with the scripted keys of live-check.mjs's session (<see cref="LiveKeyScript.KnightCloses"/>:
    /// he walks in, locks on, guards, strikes, steps out, runs and strikes again) behind the page's follow camera, the play HUD laid over each frame;
    /// <c>"lockstep": false</c> runs it at the machine's own pace on the real clock instead (the bench of input to picture), and <c>"stills"</c> writes
    /// those frames as Live/out/name-k.png.
    /// <c>"play": "sidecar"</c> starts a sidecar in edit mode and leaves it open, for the proof that a domain reload (a script change) closes it.
    /// </summary>
    [InitializeOnLoad]
    public static class LivePlay
    {
        private const string AskKey = "hacs.live.play";
        private const int Fps = 30;

        [Serializable]
        private class Ask
        {
            public string id = "", play = "live", record = "";
            public float seconds = 20f, mbps = 24f;
            public int seed = 7;
            public int[] size = { 1920, 1080 };
            public bool lockstep = true;
            public int[] stills = new int[0];
            public string duel = "duel-sengoku";
            public int playAs = -1;
            public bool script;
            /// <summary>(lane 6) "target" or "buttons": the touch controls of that scheme laid over the HUD in "keys" (the screenshots of each scheme).</summary>
            public string touch = "";
            /// <summary>(lane 6) "en" or "zh": the touch controls' labels in that language (empty: the game's).</summary>
            public string lang = "";
            /// <summary>(lane 6) Report the game's memory at the run's end (textures, render targets, meshes, audio: the objects of the project's own assets and those made at run time).</summary>
            public bool memory;
            /// <summary>(lane 6) Tuning laid over the place's own before the run, as look.json's values ("{\"colosseum\":{\"BodyNearPhone\":17}}"): the phone bench's levers.</summary>
            public string tune = "";
            /// <summary>(lane 6) The look's quality for the run ("low", "phonelow", "medium", "high"; empty: as chosen), and the post on or off (the bench's levers).</summary>
            public string quality = "";
            public bool post = true;
            /// <summary>(lane 6) The look's switches turned off for the run, by ShowcaseProfile's field names ("Sweat,ClearCoat"): the bench's way to find which draws wrong.</summary>
            public string off = "";
            /// <summary>(lane 6) Shader globals set each frame, "name=value,..." ("_HacsPhone=0"): the bench's way to switch a shader's branch.</summary>
            public string globals = "";
        }

        private static Session _session;
        private static LiveSim _held;
        private static MenuDriver _driver;

        /// <summary>
        /// The menu's screens pressed as a player would (a submit sent to the card, the mode and Start), with a still of the duel cards and of the start screen
        /// drawn from the menu's panel into a texture. True when the live scene's bout is up.
        /// </summary>
        private sealed class MenuDriver
        {
            private readonly Ask _ask;
            private Hacs.Menu.UI.MenuRouter _router;
            private UnityEngine.UIElements.PanelSettings _panel;
            private RenderTexture _target;
            private int _stage, _wait;

            public MenuDriver(Ask ask) { _ask = ask; }

            private UnityEngine.UIElements.VisualElement Root => _router.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;

            private static void Submit(UnityEngine.UIElements.VisualElement e)
            {
                using var ev = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
                ev.target = e;
                e.SendEvent(ev);
            }

            private void Still(string name)
            {
                RenderTexture.active = _target;
                var tex = new Texture2D(_target.width, _target.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                RenderTexture.active = null;
                string folder = Path.Combine(LiveRefresh.Folder, "out");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, (_ask.record.Length > 0 ? _ask.record : "game") + "-" + name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }

            public bool Step()
            {
                if (_wait > 0) { _wait--; return false; }
                var inv = CultureInfo.InvariantCulture;
                switch (_stage)
                {
                    case 0:
                        _router = UnityEngine.Object.FindAnyObjectByType<Hacs.Menu.UI.MenuRouter>();
                        if (_router == null || _router.Backdrop == null) return false;
                        var doc = _router.GetComponent<UnityEngine.UIElements.UIDocument>();
                        _panel = UnityEngine.Object.Instantiate(doc.panelSettings);
                        _target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                        _panel.targetTexture = _target;
                        doc.panelSettings = _panel;
                        _router.OnHomeChosen(Hacs.Menu.UI.HomeAction.Battle);
                        _stage = 1; _wait = 12;
                        return false;
                    case 1:
                        Still("1-battle-mode");
                        var card = Root.Q("duel-" + _ask.duel) ?? throw new InvalidOperationException("no card for " + _ask.duel);
                        Submit(card);
                        _stage = 2; _wait = 12;
                        return false;
                    case 2:
                        if (_ask.playAs >= 0) Submit(Root.Q(_ask.playAs == 0 ? "mode-red" : "mode-blue"));
                        _stage = 3; _wait = 8;
                        return false;
                    case 3:
                        Still("2-start");
                        LiveGame.Configure = live =>
                        {
                            live.Lockstep = _ask.lockstep;
                            live.FixedDt = _ask.lockstep ? 1f / Fps : 0f;
                            if (_ask.script) live.Script = LiveKeyScript.KnightCloses();
                        };
                        Submit(Root.Q("start"));
                        _stage = 4;
                        return false;
                    default:
                        var director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>();
                        if (director == null || director.Live == null || LiveGame.Started == null) return false;
                        LiveGame.Configure = null;
                        if (_target != null) _target.Release();
                        return true;
                }
            }
        }

        static LivePlay()
        {
            if (!LiveRefresh.Active) return;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += Changed;
        }

        /// <summary>Whether a look.json asks for a run in Play (its "play" key).</summary>
        public static bool Asks(string json) => json.Contains("\"play\"");

        /// <summary>Open the showcase and enter Play with the run <paramref name="json"/> asks for.</summary>
        public static void Begin(string json)
        {
            var ask = JsonUtility.FromJson<Ask>(json);
            if (ask.play == "sidecar") { Hold(ask.id); return; }
            if (ask.play != "live" && ask.play != "replay" && ask.play != "keys" && ask.play != "game") throw new ArgumentException("play: 'live', 'keys', 'game' or 'replay', not '" + ask.play + "'");
            SessionState.SetString(AskKey, JsonUtility.ToJson(ask));
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ask.play == "game" ? "Assets/Hacs/Menu/Scenes/Menu.unity" : ShowcaseBuilder.ScenePath);
            EditorApplication.EnterPlaymode();
        }

        private static void Hold(string id)
        {
            _held?.Dispose();
            _held = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-held.log"));
            bool hello = _held.WaitHello(10000);
            Done(id, (hello ? "ok" : "error") + " sidecar " + _held.Pid + " open in edit mode (node " + _held.NodeVersion + ", sidecars held " + LiveSim.Running + ")");
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || _session != null) return;
            string kept = SessionState.GetString(AskKey, "");
            if (kept.Length == 0) return;
            try
            {
                var ask = JsonUtility.FromJson<Ask>(kept);
                if (ask.play == "game")
                {
                    // (slice LS5: from the menu scene, through its screens, to the live scene; the run is made when the bout is up)
                    _driver ??= new MenuDriver(ask);
                    if (!_driver.Step()) return;
                    _driver = null;
                }
                SessionState.EraseString(AskKey);
                _session = new Session(ask);
            }
            catch (Exception e)
            {
                SessionState.EraseString(AskKey);
                _driver = null;
                Done(JsonUtility.FromJson<Ask>(kept).id, "error\n" + e);
                EditorApplication.ExitPlaymode();
            }
        }

        private static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || _session == null) return;
            Session s = _session;
            _session = null;
            s.AfterPlay();
        }

        private static void Done(string id, string text)
        {
            File.WriteAllText(Path.Combine(LiveRefresh.Folder, "done.txt"), id + " " + text + "\n");
        }

        /// <summary>One run in Play: its frames rendered (and recorded), timed, and its proof gathered.</summary>
        private sealed class Session
        {
            private readonly Ask _ask;
            private readonly ShowcaseDirector _director;
            private readonly BattleViewer _viewer;
            private readonly RenderTexture _target;
            private readonly Texture2D _frame;
            private readonly UnityEditor.Media.MediaEncoder _encoder;
            private readonly LiveWatch _live;
            private readonly int _total;
            private readonly Stopwatch _clock = Stopwatch.StartNew(), _all = Stopwatch.StartNew();
            private readonly StringBuilder _report = new StringBuilder();
            private readonly List<double> _update = new List<double>(), _render = new List<double>(), _liveMs = new List<double>(), _trip = new List<double>(), _sidecar = new List<double>();
            private readonly List<int> _pids = new List<int>();
            private double _started;
            private int _k = -6;
            private string _statusHash900;
            private int _replayFrame;
            private bool _ending;
            private string _clipPath;
            private RenderTexture _hud;
            private LiveTouch _touch;

            public Session(Ask ask)
            {
                _ask = ask;
                _director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>() ?? throw new InvalidOperationException("no ShowcaseDirector in the scene in Play");
                _viewer = _director.Viewer;
                _director.ProbeSync = true;
                int width = ask.size != null && ask.size.Length == 2 ? ask.size[0] : 1920, height = ask.size != null && ask.size.Length == 2 ? ask.size[1] : 1080;
                _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                _viewer.ViewCamera.targetTexture = _target;
                _viewer.ViewCamera.aspect = width / (float)height;
                _frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
                if (ask.lockstep) Time.captureDeltaTime = 1f / Fps;
                _total = Mathf.RoundToInt(ask.seconds * Fps);
                UnityEngine.Random.InitState(1234);
                if (ask.play == "live" || ask.play == "keys" || ask.play == "game")
                {
                    _live = ask.play == "game" ? _director.Live : _director.WatchLive(true, "duel-sengoku", ask.seed, lockstep: ask.lockstep, fixedDt: ask.lockstep ? 1f / Fps : 0f);
                    _live.Opened += w => w.Shown.StatusArrived += OnStatus;
                    if (ask.play == "game") _director.Hud.RenderInto(_hud = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32));
                    if (ask.play == "keys")
                    {
                        // (the knight played from the bout's start, his keys the script's; the HUD drawn into its own texture and laid over each frame)
                        _live.PlayAs = 0;
                        _live.Script = LiveKeyScript.KnightCloses();
                        _hud = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); // (24: with a stencil, which rounded clipping needs)
                        _director.Hud.RenderInto(_hud);
                        if (!string.IsNullOrEmpty(ask.touch))
                        {
                            LiveTouch.LanguageOverride = ask.lang == "zh" ? Hacs.Menu.Lang.Zh : ask.lang == "en" ? Hacs.Menu.Lang.En : (Hacs.Menu.Lang?)null;
                            var holder = new GameObject("LiveTouch (capture)");
                            holder.transform.SetParent(_director.transform, false);
                            _touch = holder.AddComponent<LiveTouch>();
                            _touch.Watch = _live;
                            _touch.Build(ask.touch);
                            _touch.RenderInto(_hud);
                        }
                    }
                }
                else
                {
                    var replay = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + _ask.duel + ".bytes") ?? throw new FileNotFoundException("no replay duel-sengoku");
                    _viewer.Open(RecordedJsFrames.FromBytes(replay.bytes));
                    _director.SetLook(ShowcaseLooks.For(_viewer.Source));
                    if (!string.IsNullOrEmpty(_ask.quality) && Fx.QualityRules.Parse(_ask.quality, out Fx.LookQuality look))
                    {
                        Fx.QualityChoice choice = Fx.ShowcaseQuality.Choice;
                        choice.Quality = look; choice.GradingOnly = Fx.QualityRules.IsPhoneLow(_ask.quality); choice.DynamicResolution = false;
                        Fx.ShowcaseQuality.Choice = choice;
                    }
                    if (!string.IsNullOrEmpty(_ask.tune) || !string.IsNullOrEmpty(_ask.quality)) _director.Retune(_ask.tune);
                    if (!_ask.post) _director.SetPost(false);
                    foreach (string name in (_ask.off ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var field = typeof(ShowcaseProfile).GetField(name.Trim(), System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
                        if (field == null || field.FieldType != typeof(bool)) throw new ArgumentException("no showcase switch " + name);
                        field.SetValue(_director.Profile, false);
                    }
                    // (the live watch's cameras, for a like-for-like bench: the causal shots by the fight's clock)
                    _director.SetShot(ShowcaseDirector.LiveShots[0]);
                }
                if (!string.IsNullOrEmpty(ask.record))
                {
                    string folder = Path.Combine(LiveRefresh.Folder, "out");
                    Directory.CreateDirectory(folder);
                    _clipPath = Path.Combine(folder, ask.record + ".mp4");
                    if (File.Exists(_clipPath)) File.Delete(_clipPath);
                    var h264 = new UnityEditor.Media.H264EncoderAttributes { gopSize = Fps, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High };
                    var video = new UnityEditor.Media.VideoTrackEncoderAttributes(h264) { frameRate = new UnityEditor.Media.MediaRational(Fps), width = (uint)width, height = (uint)height, includeAlpha = false, bitRateMode = VideoBitrateMode.High, targetBitRate = (uint)(ask.mbps * 1e6f) };
                    _encoder = new UnityEditor.Media.MediaEncoder(_clipPath, video);
                }
                _director.gameObject.AddComponent<FrameClock>();
                FrameClock.Started += Started;
                FrameClock.Drawn += Drawn;
                Debug.Log("[liveplay] " + ask.play + ": " + _total + " frames at " + width + "x" + height + (_clipPath != null ? " to " + _clipPath : ""));
                _report.Append("tier ").Append(Places.PlaceLookApplier.Tier).Append(", tune ").Append(string.IsNullOrEmpty(ask.tune) ? "none" : ask.tune)
                    .Append(", quality ").Append(Fx.ShowcaseQuality.Choice.Quality).Append(Fx.ShowcaseQuality.Choice.GradingOnly ? " (grading only)" : "").Append(", post ").Append(ask.post ? "on" : "off").Append('\n');
            }

            private void OnStatus(LiveJsFrames bout)
            {
                LiveStatus s = bout.Status;
                if (s.Frames == 901 && _statusHash900 == null) _statusHash900 = s.HashText + " (status after frame " + (s.Frames - 1) + ", world.time " + s.Time.ToString("0.000", CultureInfo.InvariantCulture) + " s)";
                _sidecar.Add(s.Ms);
            }

            private void Started()
            {
                _started = _clock.Elapsed.TotalMilliseconds;
                // (the replay's playhead: two steps a frame, as the live run's lockstep ticks step it)
                if (_live == null && _viewer.Source != null)
                {
                    _viewer.Playback.Playing = false;
                    _viewer.Playback.Seek(Mathf.Max(0, _replayFrame) / (float)Fps);
                }
            }

            private void Drawn()
            {
                if (_ending) return;
                double update = _clock.Elapsed.TotalMilliseconds - _started;
                if (_live != null && _live.Failure != null) { End("the live watch failed: " + _live.Failure); return; }
                if (_viewer.Source == null || (_live != null && _live.Shown == null)) return;
                _director.Tick();
                // (the ask's shader globals, laid over each frame after the director's own: "name=value,..." (the bench's way to switch a shader's branch))
                foreach (string pair in (_ask.globals ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] kv = pair.Split('=');
                    if (kv.Length == 2 && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) Shader.SetGlobalFloat(kv[0].Trim(), value);
                }
                double before = _clock.Elapsed.TotalMilliseconds;
                _viewer.ViewCamera.Render();
                RenderTexture.active = _target;
                if (_hud != null)
                {
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0, _target.width, _target.height, 0);
                    Graphics.DrawTexture(new Rect(0, 0, _target.width, _target.height), _hud);
                    GL.PopMatrix();
                }
                _frame.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                double render = _clock.Elapsed.TotalMilliseconds - before;
                if (_k >= 0)
                {
                    if (_encoder != null)
                    {
                        _frame.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                        _frame.Apply(false);
                        _encoder.AddFrame(_frame);
                    }
                    if (Array.IndexOf(_ask.stills, _k) >= 0)
                    {
                        // (the ambient the fight's probe gave at the still, and its texels left out as not numbers: round 5's white-out on the iPhone target)
                        var seen = _director.AmbientSeen;
                        _report.Append("still ").Append(_k).Append(": ambient up ").Append(seen.up.ToString("F2")).Append(" down ").Append(seen.down.ToString("F2"))
                            .Append(", probe texels left out ").Append(_director.ProbeBadTexels).Append(", ambient mode ").Append(RenderSettings.ambientMode)
                            .Append(", probe takes ").Append(_director.ProbeTakes).Append(" (blown ").Append(_director.ProbeBlown).Append(')').Append(" last texels mean ").Append(_director.ProbeTexels.mean.ToString("F2")).Append(" brightest ").Append(_director.ProbeTexels.brightest.ToString("F2")).Append(' ').Append(_director.ProbeTexels.format).Append(", sky ").Append(RenderSettings.skybox != null ? RenderSettings.skybox.shader.name : "none").Append('\n');
                        if (_touch != null)
                        {
                            // (the target scheme's proof: the foe's head, chest and knee as drawn, each hit-tested as a tap would be)
                            _report.Append("touch ").Append(_touch.Scheme).Append(" at frame ").Append(_k).Append(':');
                            foreach ((string name, int p) in new[] { ("head", 0), ("chest", 1), ("knee", 11) })
                            {
                                Vector2? at = _touch.FoePoint(p);
                                Vector2 point = at ?? Vector2.zero;
                                if (p == 1 && at.HasValue && _touch.FoePoint(8) is Vector2 pelvis) point = (point + pelvis) * 0.5f;
                                _report.Append(' ').Append(name).Append(at.HasValue ? " (" + point.x.ToString("0") + "," + point.y.ToString("0") + ") -> " + _touch.ZoneAtPanel(point) : " not drawn");
                            }
                            _report.Append('\n');
                        }
                        _frame.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                        _frame.Apply(false);
                        string folder = Path.Combine(LiveRefresh.Folder, "out");
                        Directory.CreateDirectory(folder);
                        File.WriteAllBytes(Path.Combine(folder, (_ask.record.Length > 0 ? _ask.record : _ask.play) + "-" + _k + ".png"), _frame.EncodeToPNG());
                    }
                    if (_k >= 10)
                    {
                        _update.Add(update);
                        _render.Add(render);
                        if (_live != null) { _liveMs.Add(_live.LiveMs); _trip.Add(_live.Sim.RoundTripMs); }
                    }
                }
                RenderTexture.active = null;
                if (_k == -1) { _director.Dust?.Clear(); _director.Leaves?.Clear(); }
                _k++;
                _replayFrame++;
                if (_k >= _total) End(null);
            }

            private void End(string failure)
            {
                _ending = true;
                FrameClock.Started -= Started;
                FrameClock.Drawn -= Drawn;
                var inv = CultureInfo.InvariantCulture;
                _encoder?.Dispose();
                if (failure != null) _report.Append("FAILED: ").Append(failure).Append('\n');
                if (_ask.memory) _report.Append(MemoryReport());
                _report.Append(_ask.play).Append(": ").Append(Math.Max(0, _k)).Append(" frames at ").Append(_target.width).Append('x').Append(_target.height).Append(" in ").Append(_all.Elapsed.TotalSeconds.ToString("0.0", inv)).Append(" s");
                if (_clipPath != null) _report.Append("; clip ").Append(_clipPath).Append(" (").Append(File.Exists(_clipPath) ? (new FileInfo(_clipPath).Length / 1048576.0).ToString("0.0", inv) + " MB" : "missing").Append(')');
                _report.Append('\n');
                _report.Append("frame (ms, p50/p90/max): update ").Append(Stats(_update)).Append("; render+readback ").Append(Stats(_render));
                if (_live == null) _report.Append('\n');
                if (_live != null)
                {
                    ILiveHost sim = _live.Sim;
                    LiveJsFrames bout = _live.Shown;
                    _report.Append("; of the update, the live watch (pump, tick, wait) ").Append(Stats(_liveMs)).Append('\n');
                    _report.Append("sidecar: round trip ").Append(Stats(_trip)).Append(", its tick ").Append(Stats(_sidecar)).Append(", node ").Append(sim?.NodeVersion).Append(" V8 ").Append(sim?.V8Version).Append(", loaded in ").Append((sim?.LoadMs ?? 0).ToString("0", inv)).Append(" ms, rss ").Append((bout?.Status?.Rss ?? 0).ToString("0", inv)).Append(" MB\n");
                    _report.Append("hash at step 900: ").Append(_statusHash900 ?? "no status at frame 900").Append('\n');
                    if (_live.Played || _live.KeyLatencyMs.Count > 0)
                        _report.Append("played: fighter ").Append(_live.Pad.Player).Append(", keys to picture (ms, key's time to the frame drawing its tick's answer) ").Append(Stats(_live.KeyLatencyMs)).Append(" over ").Append(_live.KeyLatencyMs.Count).Append(" key ticks; last status hash ").Append(bout?.Status?.HashText).Append(", lock ").Append(bout?.Status?.Lock).Append(", banner ").Append(bout?.Banner?.text ?? "none").Append('\n');
                    if (bout != null)
                    {
                        _report.Append("bout ").Append(bout.Bout).Append(": ").Append(bout.FrameCount).Append(" frames, ").Append(bout.Events.Count).Append(" events, ").Append(bout.Wounds.Events.Length).Append(" wounds, ").Append(bout.Statuses).Append(" statuses; verdict ").Append(bout.Status.Winner).Append(' ').Append(bout.Status.How).Append('\n');
                        if (sim != null && !sim.Exited)
                        {
                            sim.StopBout();
                            string recording = sim.WaitRecording(5000);
                            _report.Append("its recording: ").Append(recording == null ? "did not come" : recording.Length + " chars, hash at step 900 " + HashAt(recording, 900)).Append('\n');
                        }
                    }
                    if (sim != null) _pids.Add(sim.Pid);
                }
                Debug.Log("[liveplay] " + _report.ToString().Replace("\n", " | "));
                EditorApplication.ExitPlaymode();
            }

            /// <summary>Out of Play: the sidecar must be gone (LiveSim's hooks: leaving Play kills it), and no node.exe of ours left.</summary>
            public void AfterPlay()
            {
                Time.captureDeltaTime = 0;
                if (_target != null) _target.Release();
                if (_hud != null) _hud.Release();
                var sw = Stopwatch.StartNew();
                foreach (int pid in _pids)
                {
                    bool gone = Gone(pid);
                    while (!gone && sw.ElapsedMilliseconds < 3000) { System.Threading.Thread.Sleep(50); gone = Gone(pid); }
                    _report.Append("after Play: sidecar ").Append(pid).Append(gone ? " gone" : " STILL RUNNING").Append(" (").Append(sw.ElapsedMilliseconds).Append(" ms)\n");
                }
                _report.Append("sidecars this editor holds: ").Append(LiveSim.Running).Append('\n');
                Done(_ask.id, (_report.ToString().Contains("FAILED") ? "error" : "ok") + " " + (long)_all.Elapsed.TotalMilliseconds + " ms\n" + _report);
            }

            private static bool Gone(int pid)
            {
                try { using Process p = Process.GetProcessById(pid); return p.HasExited; }
                catch (ArgumentException) { return true; }
                catch (InvalidOperationException) { return true; }
            }

            /// <summary>The run's memory by kind (lane 6): the project's assets and the objects made at run time, the editor's own left out.</summary>
        private static string MemoryReport()
        {
            var inv = CultureInfo.InvariantCulture;
            string Mb(long b) => (b / 1048576.0).ToString("0.0", inv) + " MB";
            bool Ours(UnityEngine.Object o)
            {
                if (o == null) return false;
                string path = AssetDatabase.GetAssetPath(o);
                if (string.IsNullOrEmpty(path)) return (o.hideFlags & HideFlags.HideAndDontSave) != HideFlags.HideAndDontSave || o.name.StartsWith("Hacs", StringComparison.Ordinal);
                return path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/com.unity.render-pipelines", StringComparison.Ordinal);
            }
            long Sum<T>(out int count, Func<T, bool> also = null) where T : UnityEngine.Object
            {
                long sum = 0; count = 0;
                foreach (T o in Resources.FindObjectsOfTypeAll<T>())
                    if (Ours(o) && (also == null || also(o))) { sum += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o); count++; }
                return sum;
            }
            long textures = Sum<Texture>(out int nt, t => !(t is RenderTexture));
            long targets = Sum<RenderTexture>(out int nr);
            long meshes = Sum<Mesh>(out int nm);
            long audio = Sum<AudioClip>(out int na);
            long text = Sum<TextAsset>(out int nx);
            return "memory: textures " + Mb(textures) + " (" + nt + "), render targets " + Mb(targets) + " (" + nr + "), meshes " + Mb(meshes) + " (" + nm + "), audio " + Mb(audio) + " (" + na + "), text assets " + Mb(text) + " (" + nx + "); sum " + Mb(textures + targets + meshes + audio + text)
                + "; the editor's process: allocated " + Mb(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()) + ", graphics driver " + Mb(UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver()) + ", managed heap used " + Mb(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()) + "\n";
        }

        private static string Stats(List<double> values)
            {
                if (values.Count == 0) return "-";
                var sorted = new List<double>(values);
                sorted.Sort();
                var inv = CultureInfo.InvariantCulture;
                double mean = 0;
                foreach (double v in values) mean += v;
                mean /= values.Count;
                return sorted[sorted.Count / 2].ToString("0.00", inv) + "/" + sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.9))].ToString("0.00", inv) + "/" + sorted[sorted.Count - 1].ToString("0.0", inv) + " (mean " + mean.ToString("0.00", inv) + ")";
            }

            // (the recording's { h } entry after `step` steps: sim.js createRecorder hashes every 60)
            private static string HashAt(string recording, int step)
            {
                int steps = 0, at = recording.IndexOf("\"stream\"", StringComparison.Ordinal);
                while (at >= 0 && at < recording.Length)
                {
                    int s = recording.IndexOf("{\"s\"", at, StringComparison.Ordinal), h = recording.IndexOf("{\"h\":\"", at, StringComparison.Ordinal);
                    if (h < 0) return "none";
                    if (s >= 0 && s < h) { steps++; at = s + 4; continue; }
                    if (steps == step) return recording.Substring(h + 6, 8);
                    at = h + 6;
                }
                return "none";
            }
        }
    }
}
