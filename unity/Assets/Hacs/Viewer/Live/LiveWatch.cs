using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight watched live (slice LS2): a producer steps it (B4: <see cref="ILiveHost"/>, the C# in this process by default, or the game's own JS
    /// simulation in the sidecar, <see cref="LiveSim"/>, or both compared, <see cref="LiveTwin"/>), and the viewer draws it as its
    /// frames come (<see cref="LiveJsFrames"/>), at newest − 1 + since. Each frame: the packets that have come are applied, and a tick goes out with the
    /// frame's seconds at the viewer's speed (paused: 0), one in flight at a time. R starts a new bout at the next seed, as the page's Restart does.
    /// It runs before the viewer each frame (the playhead is pinned before the frame is drawn). The sidecar is closed when this is disabled or destroyed,
    /// and by <see cref="LiveSim"/>'s hooks.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LiveWatch : MonoBehaviour
    {
        public BattleViewer Viewer;
        /// <summary>The named fight (livesim.mjs NAMED) and its seed (7: the replay duel-sengoku's).</summary>
        public string Fight = "duel-sengoku";
        public int Seed = 7;
        /// <summary>Wait for each tick's answer before the frame is drawn: the clip's recording, whose frames are then the same whatever the machine's pace. Else one tick in flight, as the page.</summary>
        public bool Lockstep;
        /// <summary>Seconds a frame (0: the frame's real time). With it the clock starts half a step in, so that each tick steps the same whole number of steps.</summary>
        public float FixedDt;

        /// <summary>The live game (slice LS5): started from the menu, so the viewer's and this watch's own panels stay away (the HUD has the controls) and the bout is picked (PlayAs) before it begins.</summary>
        public bool Game;
        /// <summary>The man played (slice LS4: the page's keyboard, the follow camera) or, Player −1, the fight watched.</summary>
        public LivePad Pad { get; } = new LivePad();
        public bool Played => Pad.Played;
        /// <summary>The man a bout started from now is played by (−1: watched); <see cref="Play"/> switches the bout going.</summary>
        public int PlayAs = -1;
        /// <summary>The keyboard read into the pad each frame (the Input System's, set by Hacs.Viewer.Showcase's LiveKeyboard); null: none.</summary>
        public static Action<LiveKeys, double> KeyboardPoll;
        /// <summary>Keys pressed by a script instead of the keyboard (the clip, the tests): their times from the bout's opening.</summary>
        public LiveKeyScript Script;
        /// <summary>The player's clock (s): real time, or with a fixed dt the frames' own time (the clip's, the same on any machine).</summary>
        public double Now => FixedDt > 0 ? _clock : Time.realtimeSinceStartupAsDouble;
        /// <summary>Input to picture (ms): a key's time to the frame that first draws the answer of the tick that carried it.</summary>
        public readonly System.Collections.Generic.List<double> KeyLatencyMs = new System.Collections.Generic.List<double>();

        /// <summary>The page's pace (slice LS3): the moments' slow motion, with a man played the hit-stop and the weapon art's, as main.js fightPace; handed to the sidecar's tick as speed.</summary>
        public LiveFeel Feel { get; } = new LiveFeel();
        /// <summary>The pace the last tick went at (the share of real time: 1 at full).</summary>
        public double Pace { get; private set; } = 1;
        /// <summary>A moment (a knockout's slow motion) is still playing out: the page holds the verdict's banner until it has.</summary>
        public bool MomentPlaying => Feel.MomentPlaying(Now);

        /// <summary>Slice B4: who steps the fight (the C# in this process by default; the JS sidecar; or both, compared). Read when the watch begins: the command line's <c>-hacsProducer</c>, else HACS_PRODUCER, unless a caller set it first (<see cref="ProducerSet"/>).</summary>
        public LiveProducer Producer = LiveProducer.CSharp;
        /// <summary>The producer was chosen by a caller (a test, the clip): the command line is not read.</summary>
        public bool ProducerSet;
        /// <summary>No tick cut by the budget (a proof's run: the steps hang on the input alone). The twin is always clock-free.</summary>
        public bool ClockFree;
        public ILiveHost Sim { get; private set; }
        /// <summary>The bout the viewer shows.</summary>
        public LiveJsFrames Shown { get => _putting != null && !LoadSteps.Stepping ? null : _shown; private set => _shown = value; }
        private LiveJsFrames _shown;
        // (the open under way in steps, while a card is watched: the bout is nobody's yet but its builders')
        private LoadSteps _putting;
        private int _seen;
        private bool _blind;
        private void SeeAgain() { if (_blind && Viewer != null && Viewer.ViewCamera != null) Viewer.ViewCamera.cullingMask = _seen; _blind = false; }
        /// <summary>A bout is being put on the screen, a piece a frame (LoadSteps.BudgetMs).</summary>
        public bool Putting => _putting != null;
        /// <summary>Raised when the viewer has opened a bout (the first, or a new one).</summary>
        public event Action<LiveWatch> Opened;
        /// <summary>(U-WEATHER) Raised just before the viewer opens a bout, with <see cref="Shown"/> already the bout: the showcase sets PlaceLookApplier.WeatherKey from <c>Shown.WeatherKey</c> here, so the place's look is applied under it.</summary>
        public event Action<LiveWatch> Opening;
        /// <summary>The last frame's cost (ms): the packets applied and the tick sent (and waited for, in lockstep).</summary>
        public double LiveMs;
        public string Failure => _startFailure ?? Sim?.Failure;
        /// <summary>The moment of the fight shown (s) while it is watched again (photo mode's replay, where Shown.Whole); null: the fight as it goes on.</summary>
        public Func<double> Replay;
        private bool _replayed;
        /// <summary>
        /// (lane smooth-near) The playhead runs on by real time between the sim's answers (<see cref="LiveSmooth"/>), so a big battle whose tick takes
        /// longer than a frame still moves at the display's rate, and the follow camera follows the man where he is drawn (<see cref="PlayerTrail"/>).
        /// Off in lockstep and with a fixed dt (the clip's recording: every frame has its answer), and with <c>-hacsNoSmooth</c> (to compare).
        /// </summary>
        public bool Smooth = true;
        public LiveSmooth Smoothing { get; } = new LiveSmooth();
        public PlayerTrail Trail { get; } = new PlayerTrail();
        private int _trailStatuses = -1;

        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private bool _midStep;
        private string _startFailure;
        // (-hacsFailStart: the first start of the run throws, for the walk that proves the way back to the menu)
        private static bool _failedOnce;
        private double _clock, _opened, _keyAt = double.NaN;
        private int _awaitStatuses;
        private GUIStyle _style;

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveWatch.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            FrameCost.Begin();
            double begin = _watch.Elapsed.TotalMilliseconds;
            if (Sim == null && _startFailure == null) Begin();
            if (Sim == null) return;
            Sim.Pump();
            FrameCost.Lap("live pump");
            LiveJsFrames bout = Sim.Frames;
            if (_putting != null || bout != null && bout != Shown && bout.Opened && bout.Failure == null)
            {
                // (U-WEATHER: raised with Shown set, before Open: Open raises the viewer's Opened, where the showcase stands the place and applies its look)
                try
                {
                    if (_putting == null)
                    {
                        Shown = bout;
                        Opening?.Invoke(this);
                        var steps = new LoadSteps(Viewer.OpenSteps(bout));
                        _putting = steps;
                        // (behind the card nothing half built is drawn: the frames are the load's)
                        if (LoadSteps.BudgetMs > 0 && Viewer.ViewCamera != null) { _seen = Viewer.ViewCamera.cullingMask; Viewer.ViewCamera.cullingMask = 0; _blind = true; }
                    }
                    // (a card is watched: some of it a frame, and nothing else of the fight moves meanwhile; else all of it now)
                    if (!(LoadSteps.BudgetMs > 0)) _putting.Finish();
                    else if (!_putting.Run(LoadSteps.BudgetMs)) { FrameCost.Lap("live open"); return; }
                    UnityEngine.Debug.Log("[load] opened in " + _putting.Summary());
                    _putting = null;
                    SeeAgain();
                }
                catch (Exception e)
                {
                    // (thrown out of the loading itself: this fight will not stand, whoever waits for it is told)
                    if (_putting != null) UnityEngine.Debug.LogError("[load] failed " + _putting.Where());
                    _putting?.Abandon();
                    _putting = null;
                    SeeAgain();
                    _startFailure = "live: the fight could not be put on the screen: " + e.Message;
                    UnityEngine.Debug.LogException(e);
                    return;
                }
                Smoothing.Reset();
                Trail.Clear();
                _trailStatuses = -1;
                _opened = Now;
                Script?.Rewind();
                Opened?.Invoke(this);
            }
            FrameCost.Lap("live open");
            if (Shown != null && !double.IsNaN(_keyAt) && Shown.Statuses >= _awaitStatuses)
            {
                KeyLatencyMs.Add((Now - _keyAt) * 1000);
                _keyAt = double.NaN;
            }
            AdoptPlayer();
            Viewer.Played = Pad.Played || Game;
            if (Shown != null && Sim.Frames == Shown && !Sim.Exited)
            {
                double dt = FixedDt > 0 ? FixedDt : Time.unscaledDeltaTime;
                if (_midStep) { dt += 0.5 * Shown.FrameSeconds; _midStep = false; }
                float speed = Viewer.Playback.Playing && Replay == null ? Viewer.Playback.Speed : 0f;
                _clock += dt;
                double now = Now;
                // (what the page's frame does: the events the last tick made are heard first, then fightPace is read; pacing only scales the seconds handed to the sim)
                while (Shown.Feel.Count > 0) Feel.Hear(Shown.Feel.Dequeue(), Pad.Played ? Pad.Player : -1, Shown.FighterCount, now);
                if (Pad.Played) Feel.Frame(now);
                Pace = speed > 0 ? Feel.Pace(now) : 1;
                speed *= (float)Pace;
                if (Pad.Played)
                {
                    if (Script != null) Script.Feed(Pad.Keys, _opened, now);
                    else KeyboardPoll?.Invoke(Pad.Keys, now);
                }
                if (Pad.Played && !Pad.Placed && Viewer.ViewCamera != null)
                {
                    Transform eye = Viewer.ViewCamera.transform;
                    Pad.Look(eye.position, eye.position + eye.forward * 4f);
                }
                else if (!Pad.Played && Viewer.ViewCamera != null)
                {
                    // (watching: the camera's view goes with the tick all the same, so the battle's AI has its detail tiers)
                    Transform eye = Viewer.ViewCamera.transform;
                    Pad.Aspect = Viewer.ViewCamera.aspect;
                    Pad.Watch(eye.position, eye.forward);
                }
                double keyAt = Pad.Keys.OldestPending;
                int statuses = Shown.Statuses;
                FrameCost.Lap("live feel+keys");
                bool sent = Pad.Tick(Sim, dt, speed, now);
                FrameCost.Lap("live tick");
                if (sent && !double.IsNaN(keyAt) && double.IsNaN(_keyAt)) { _keyAt = keyAt; _awaitStatuses = statuses + 1; }
                if (sent && Lockstep && !Sim.WaitStatus(5000) && Sim.Failure == null) UnityEngine.Debug.LogError("[live] a tick's answer took over 5 s");
                if (sent && Lockstep) Sim.Pump();
                FrameCost.Lap("live pump");
                // (lane smooth-near: the playhead run on between answers, pinned for the viewer's frame; the man played kept at each answer's newest frame)
                LivePlayer me = Shown.Player;
                if (Smooth && !Lockstep && !(FixedDt > 0))
                {
                    int newest = Math.Min(Shown.Status?.Frames ?? 0, Shown.FrameCount) - 1;
                    double at = Smoothing.Frame(dt, speed / Shown.FrameSeconds, Shown.Statuses, newest, Shown.Status?.Since ?? 0);
                    if (at >= 0) Viewer.PinLive(Shown, at);
                    if (me != null && Shown.Statuses != _trailStatuses) { Trail.Add(newest, me); _trailStatuses = Shown.Statuses; }
                    if (at >= 0 && Trail.Count > 0) me = Trail.At(at);
                }
                // (the follow camera, from him as he is drawn (his newest state with no smoothing); held while paused, as the page's cameraDt is 0)
                Pad.Aspect = Viewer.ViewCamera != null ? Viewer.ViewCamera.aspect : 16.0 / 9.0;
                Pad.Step(me, now, speed > 0 ? dt : 0);
            }
            if (Hacs.Viewer.Audio.HacsAudio.Current != null) Hacs.Viewer.Audio.HacsAudio.Current.Replay = Shown != null ? Replay : null;
            // (watched again: the playhead where the replay says, what lay loose with it; the fight itself stands)
            if (Shown != null && Replay != null && Shown.FrameCount > 0)
            {
                double at = Math.Max(0, Math.Min(Shown.FrameCount - 1, Replay() / Shown.FrameSeconds));
                Viewer.PinLive(Shown, at);
                Shown.LooseAt((int)at);
                _replayed = true;
            }
            else if (_replayed)
            {
                _replayed = false;
                if (Shown != null) Shown.LooseAt(int.MaxValue);
            }
            LiveMs = _watch.Elapsed.TotalMilliseconds - begin;
            FrameCost.Lap("live");
        }

        private void Begin()
        {
            try
            {
                string log = Path.Combine(Path.GetTempPath(), "hacs-livesim-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".log");
                if (!ProducerSet)
                {
                    Producer = LiveProducers.Asked(out bool clockFree);
                    ClockFree |= clockFree;
                }
                if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoSmooth") >= 0) Smooth = false;
                Sim = LiveProducers.Make(Producer, log, ClockFree);
                if (!_failedOnce && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFailStart") >= 0) { _failedOnce = true; throw new InvalidOperationException("asked to fail (-hacsFailStart)"); }
                StartBout(Seed);
                _midStep = FixedDt > 0;
                if (Viewer != null) Viewer.LiveRestart = _ => NewBout(Seed + 1);
            }
            catch (Exception e)
            {
                _startFailure = "live: the " + Producer + " producer would not start: " + e.Message;
                UnityEngine.Debug.LogError("[live] " + _startFailure);
            }
        }

        /// <summary>A new bout of the fight at <paramref name="seed"/> (the bout before ends; its recording comes back to it).</summary>
        public void NewBout(int seed)
        {
            Seed = seed;
            if (Sim == null) return;
            StartBout(seed);
            _midStep = FixedDt > 0;
        }

        // (a bout played from its start: the command's player in its start, as the page's newBout sets state.command.player)
        // (lane B4c) A Fight that is a JSON object is a game entry (the menu's GameRequest.FightOrEntry: one of the menu's modes, made by the host's
        // one path, Hacs.Game.Host.GameEntries): its start is `{ entry, seed, playAs }`, PlayAs the side played (0 red, 1 blue: in a battle its
        // general), and the man played is the one the producer names (its player packet), adopted by the pad when he is first named.
        public bool IsEntry => Fight != null && Fight.StartsWith("{", StringComparison.Ordinal);
        private bool _adoptPlayer;

        private void StartBout(int seed)
        {
            bool entry = IsEntry;
            if (Pad.Played && !entry) PlayAs = Pad.Player;
            Pad.Begin(entry ? -1 : PlayAs);
            _adoptPlayer = entry && PlayAs >= 0;
            Feel.Reset();
            Feel.Settings = HitFeelPrefs.Current;
            _keyAt = double.NaN;
            Sim.StartBout(LiveStart.Json(Fight, seed, PlayAs));
        }

        /// <summary>(lane B4c) An entry's man played, once the producer names him: the pad plays him (his id is the host's: a battle's general).</summary>
        private void AdoptPlayer()
        {
            if (!_adoptPlayer || Shown?.Player == null) return;
            _adoptPlayer = false;
            Pad.Begin(Shown.Player.Fighter);
        }

        /// <summary>Play the man <paramref name="player"/> (−1: watch) in the bout going (main.js segmented('#modes')); later bouts start so.</summary>
        public void Play(int player)
        {
            PlayAs = player;
            Pad.Switch(player);
        }

        /// <summary>Close the sidecar and stop the watch (the way back to the menu): the bout's process is gone when this returns.</summary>
        public void Stop()
        {
            Close();
            enabled = false;
        }

        private void OnDisable() => Close();
        private void OnDestroy() => Close();

        private void Close()
        {
            if (Viewer != null) { Viewer.LiveRestart = null; Viewer.Played = false; }
            // (left while the bout was still being put up: what stands of it is the viewer's and the showcase's to take down, as with a whole one)
            if (_putting != null) { _putting.Abandon(); _putting = null; SeeAgain(); if (Viewer != null) Viewer.LeaveOff(); }
            Sim?.Dispose();
            Sim = null;
            Shown = null;
        }

        private void OnGUI()
        {
            // (nothing drawn: Unity is told to lay nothing out for it either, which it does and allocates for at every event; shown again, from the next frame)
            if (Viewer == null || Pad.Played || Game) { useGUILayout = false; return; }
            if (!useGUILayout) { useGUILayout = true; return; }
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            _style ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
            GUILayout.BeginArea(new Rect(110, 68, 1000, 44));
            GUILayout.Label(Line(), _style);
            GUILayout.EndArea();
        }

        /// <summary>The status line: the fight, its clock and hash, the verdict, the sidecar's round trip and memory; an error in red.</summary>
        public string Line()
        {
            if (Failure != null) return "<color=#ff6b6f>" + Failure.Split('\n')[0] + "</color>";
            if (Shown == null || Shown.Status == null) return "<color=#cccccc>Live: starting the simulation…</color>";
            LiveStatus s = Shown.Status;
            var inv = CultureInfo.InvariantCulture;
            string verdict = s.Winner == 0 ? "" : "   " + (s.Winner == 1 ? "red wins" : s.Winner == 2 ? "blue wins" : "a draw") + (s.How.Length > 0 ? " (" + s.How + ")" : "");
            return "<color=#e8e8e8><b>LIVE</b> " + Fight + ", seed " + Seed + "   " + s.Time.ToString("0.0", inv) + " s, frame " + (s.Frames - 1) + ", hash " + s.HashText + verdict
                + "   " + Sim.Producer + ", round trip " + Sim.RoundTripMs.ToString("0.0", inv) + " ms, " + s.Rss.ToString("0", inv) + " MB   R: a new bout</color>";
        }
    }
}
