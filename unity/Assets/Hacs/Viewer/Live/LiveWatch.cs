using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight watched live (slice LS2): the game's own JS simulation steps it in the sidecar (<see cref="LiveSim"/>), and the viewer draws it as its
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

        public LiveSim Sim { get; private set; }
        /// <summary>The bout the viewer shows.</summary>
        public LiveJsFrames Shown { get; private set; }
        /// <summary>Raised when the viewer has opened a bout (the first, or a new one).</summary>
        public event Action<LiveWatch> Opened;
        /// <summary>The last frame's cost (ms): the packets applied and the tick sent (and waited for, in lockstep).</summary>
        public double LiveMs;
        public string Failure => Sim?.Failure ?? _startFailure;

        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private bool _midStep;
        private string _startFailure;
        private GUIStyle _style;

        private void Update()
        {
            double begin = _watch.Elapsed.TotalMilliseconds;
            if (Sim == null && _startFailure == null) Begin();
            if (Sim == null) return;
            Sim.Pump();
            LiveJsFrames bout = Sim.Frames;
            if (bout != null && bout != Shown && bout.Opened && bout.Failure == null)
            {
                Shown = bout;
                Viewer.Open(bout);
                Opened?.Invoke(this);
            }
            if (Shown != null && Sim.Frames == Shown && !Sim.Exited)
            {
                double dt = FixedDt > 0 ? FixedDt : Time.unscaledDeltaTime;
                if (_midStep) { dt += 0.5 * Shown.FrameSeconds; _midStep = false; }
                float speed = Viewer.Playback.Playing ? Viewer.Playback.Speed : 0f;
                bool sent = Sim.Tick(dt, speed, Time.realtimeSinceStartupAsDouble);
                if (sent && Lockstep && !Sim.WaitStatus(5000) && Sim.Failure == null) UnityEngine.Debug.LogError("[live] a tick's answer took over 5 s");
            }
            LiveMs = _watch.Elapsed.TotalMilliseconds - begin;
        }

        private void Begin()
        {
            try
            {
                string log = Path.Combine(Path.GetTempPath(), "hacs-livesim-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".log");
                Sim = new LiveSim(log);
                Sim.StartBout(Fight, Seed);
                _midStep = FixedDt > 0;
                if (Viewer != null) Viewer.LiveRestart = _ => NewBout(Seed + 1);
            }
            catch (Exception e)
            {
                _startFailure = "live: the sidecar would not start: " + e.Message;
                UnityEngine.Debug.LogError("[live] " + _startFailure);
            }
        }

        /// <summary>A new bout of the fight at <paramref name="seed"/> (the bout before ends; its recording comes back to it).</summary>
        public void NewBout(int seed)
        {
            Seed = seed;
            if (Sim == null) return;
            Sim.StartBout(Fight, seed);
            _midStep = FixedDt > 0;
        }

        private void OnDisable() => Close();
        private void OnDestroy() => Close();

        private void Close()
        {
            if (Viewer != null) Viewer.LiveRestart = null;
            Sim?.Dispose();
            Sim = null;
            Shown = null;
        }

        private void OnGUI()
        {
            if (Viewer == null) return;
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
                + "   round trip " + Sim.RoundTripMs.ToString("0.0", inv) + " ms, sidecar " + s.Rss.ToString("0", inv) + " MB   R: a new bout</color>";
        }
    }
}
