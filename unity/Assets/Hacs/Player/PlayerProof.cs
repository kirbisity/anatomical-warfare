using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    /// <summary>
    /// The player build's own proof (slice LS7), run only when the exe is started with <c>-hacsProof &lt;dir&gt;</c>: it goes through the menu's own screens (Battle
    /// Mode, the Colosseum duel's card, its start screen, Start) as the user does, watches the bout to its banner at the page's speed, and writes into the
    /// directory what it saw: stills of every screen from this player, the frame times and memory on the way, the sidecar's recording at the bout's end (its
    /// world hashes, to be compared with the replay's), the way back to the menu with no sidecar left, and <c>proof.txt</c>. It quits when it is done.
    /// A player started without the flag is untouched by this class.
    /// </summary>
    public sealed partial class PlayerProof : MonoBehaviour
    {
        private string _dir;
        private readonly StringBuilder _report = new StringBuilder();
        private readonly List<float> _frames = new List<float>();
        private bool _sampling;
        private double _peakSidecarMb;
        // (slice V1) -hacsPlay: the red man played by the scripted keys (LiveKeyScript.KnightCloses) instead of watched; -hacsNoVsync: the frames' own cost, not the display's
        // beat; -hacsStills <s>: a still of the bout every so many seconds (bout-NN.png). Every frame over 25 ms is listed with what it held (a collection, the sidecar's share).
        private bool _play, _noVsync;
        private float _stillEvery;
        private LiveWatch _live;
        private double _began;
        private int _gcBefore, _hitches;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsProof");
            if (at < 0 || at + 1 >= args.Length) return;
            var go = new GameObject("Anatomical Warfare player proof");
            DontDestroyOnLoad(go);
            var proof = go.AddComponent<PlayerProof>();
            proof._dir = Path.GetFullPath(args[at + 1]);
            string fight = Array.IndexOf(args, "-hacsDuel") is int d && d >= 0 && d + 1 < args.Length ? args[d + 1] : "duel-colosseum";
            Directory.CreateDirectory(proof._dir);
            proof._play = Array.IndexOf(args, "-hacsPlay") >= 0;
            proof._noVsync = Array.IndexOf(args, "-hacsNoVsync") >= 0;
            proof._wav = Array.IndexOf(args, "-hacsWav") >= 0;
            // (owner 2026-12-15: the automated runs on this machine make no sound. A proof is silent unless -hacsSound asks for it; -hacsWav records the mix and keeps it)
            if (!proof._wav && Array.IndexOf(args, "-hacsSound") < 0) AudioListener.volume = 0f;
            FrameCost.On = true;
            int every = Array.IndexOf(args, "-hacsStills");
            if (every >= 0 && every + 1 < args.Length) float.TryParse(args[every + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out proof._stillEvery);
            // (story-1) -hacsStory <id>: the story begun by the menu's door and walked east by the keys, a still every -hacsStills s (Story/PlayerProof.Story.cs)
            int story = Array.IndexOf(args, "-hacsStory");
            if (story >= 0 && story + 1 < args.Length) proof._story = args[story + 1];
            // (lane B4c) -hacsModes all|battle,custom,versus,sandbox,bench,tutorial: every mode opened from the menu and played to its end instead of the duel
            int modes = Array.IndexOf(args, "-hacsModes");
            if (modes >= 0)
            {
                proof._modes = modes + 1 < args.Length && !args[modes + 1].StartsWith("-", StringComparison.Ordinal) ? args[modes + 1] : "all";
                int battle = Array.IndexOf(args, "-hacsBattle");
                if (battle >= 0 && battle + 1 < args.Length) proof._battle = args[battle + 1];
                int speed = Array.IndexOf(args, "-hacsSpeed");
                if (speed >= 0 && speed + 1 < args.Length) float.TryParse(args[speed + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out proof._speed);
                Application.logMessageReceived += proof.Heard;
            }
            // (gap items C3, D1, R4, T4) -hacsWalk [paths]: the main paths walked by their screens' own buttons, walk.md (PlayerProof.Walk.cs)
            int walk = Array.IndexOf(args, "-hacsWalk");
            // -hacsUi [KEY]: the battle screen's states, a still of each (PlayerProof.Ui.cs)
            int ui = Array.IndexOf(args, "-hacsUi");
            if (ui >= 0 && walk < 0)
            {
                proof._walk = "ui-" + (ui + 1 < args.Length && !args[ui + 1].StartsWith("-", StringComparison.Ordinal) ? args[ui + 1] : "tumu") + ",uiduel,uihands-" + (ui + 1 < args.Length && !args[ui + 1].StartsWith("-", StringComparison.Ordinal) ? args[ui + 1] : "tumu") + ",uifall,uicost,uipad";
                Application.logMessageReceived += proof.Heard;
            }
            if (walk >= 0)
            {
                proof._walk = walk + 1 < args.Length && !args[walk + 1].StartsWith("-", StringComparison.Ordinal) ? args[walk + 1] : "all";
                Application.logMessageReceived += proof.Heard;
            }
            // (slice U-BIGPROOF) -hacsBattle <key> [-hacsSeconds n] without -hacsModes: a large battle started directly, run live uncapped for n seconds, battle.txt written
            int big = Array.IndexOf(args, "-hacsBattle");
            if (modes < 0 && big >= 0 && big + 1 < args.Length)
            {
                proof._bigKey = args[big + 1];
                proof._noVsync = true;
                int secs = Array.IndexOf(args, "-hacsSeconds");
                if (secs >= 0 && secs + 1 < args.Length) float.TryParse(args[secs + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out proof._bigSeconds);
                if (proof._bigSeconds <= 0f) proof._bigSeconds = 60f;
                // (lane B3) -hacsToVerdict [cap s]: the battle played to its verdict (the cap, 330 s of wall time, only a guard); battle.txt gets the verdict,
                // the world time it came at and the winner. -hacsSpeed n: the watched playback's speed (1 by default)
                int toVerdict = Array.IndexOf(args, "-hacsToVerdict");
                if (toVerdict >= 0)
                {
                    proof._toVerdict = true;
                    proof._bigSeconds = 330f;
                    if (toVerdict + 1 < args.Length && float.TryParse(args[toVerdict + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float cap) && cap > 0f) proof._bigSeconds = cap;
                }
                int bigSpeed = Array.IndexOf(args, "-hacsSpeed");
                if (bigSpeed >= 0 && bigSpeed + 1 < args.Length) float.TryParse(args[bigSpeed + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out proof._speed);
                Application.logMessageReceived += proof.Heard;
            }
            // (slice P-MONO) -hacsSimBench <key> [-hacsSteps n]: the sim's step alone on the main thread, no viewer, simbench.txt (SimBench)
            int simBench = Array.IndexOf(args, "-hacsSimBench");
            if (modes < 0 && simBench >= 0 && simBench + 1 < args.Length)
            {
                proof._simBenchKey = args[simBench + 1];
                int steps = Array.IndexOf(args, "-hacsSteps");
                if (steps >= 0 && steps + 1 < args.Length) int.TryParse(args[steps + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out proof._simBenchSteps);
            }
            proof.StartCoroutine(proof.Run(fight));
        }

        private string _simBenchKey;
        private int _simBenchSteps;

        private IEnumerator SimBenchBody()
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + ", the sim bench of " + _simBenchKey + " (SimBench, main thread, no viewer)");
            yield return null;
            string text = SimBench.Execute(_dir, _simBenchKey, _simBenchSteps);
            Line("simbench.txt written (" + text.Length + " characters)");
        }

        // ---- slice U-BIGPROOF: a large battle, run live and measured, written to battle.txt -------------------------------------------------

        private string _bigKey;
        private float _bigSeconds = 60f;
        private bool _toVerdict;
        private readonly List<float> _liveMs = new List<float>();

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ProcessMemory
        {
            public uint Size, PageFaults;
            public UIntPtr PeakWorkingSet, WorkingSet, QuotaPeakPagedPool, QuotaPagedPool, QuotaPeakNonPagedPool, QuotaNonPagedPool, Pagefile, PeakPagefile;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] private static extern bool GetProcessMemoryInfo(IntPtr process, out ProcessMemory counters, uint size);
#endif

        /// <summary>The process's working set and its peak (MB), from the OS (Mono's Process reports 0 for the player's own); -1 where it cannot be read.</summary>
        private static void WorkingSet(out double now, out double peak)
        {
            now = peak = -1;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                ProcessMemory counters = default;
                counters.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(ProcessMemory));
                if (GetProcessMemoryInfo(GetCurrentProcess(), out counters, counters.Size)) { now = (double)(ulong)counters.WorkingSet / 1048576.0; peak = (double)(ulong)counters.PeakWorkingSet / 1048576.0; }
            }
            catch (Exception) { }
#endif
        }

        private static string Ms(List<float> sorted, double q) => sorted.Count == 0 ? "n/a" : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))].ToString("F2", CultureInfo.InvariantCulture);

        /// <summary>The verdict's winner: a battle's side ("red wins (rout)" gives red), a duel's man ("KO — Dre wins" gives Dre), "none (draw)" for a draw
        /// ("draw (time)"), or "none (...)" for an end with no side named.</summary>
        private static string WinnerOf(string outcome)
        {
            if (string.IsNullOrEmpty(outcome)) return "none";
            if (outcome.StartsWith("draw", StringComparison.OrdinalIgnoreCase)) return "none (draw)";
            int wins = outcome.IndexOf(" wins", StringComparison.Ordinal);
            if (wins <= 0) return "none (" + outcome + ")";
            string who = outcome.Substring(0, wins);
            // (a duel's line is "{how} — {name} wins": the name after the dash)
            int dash = who.LastIndexOf(" — ", StringComparison.Ordinal);
            return dash >= 0 ? who.Substring(dash + 3) : who;
        }

        private static int Over(List<float> values, float ms)
        {
            int n = 0;
            for (int i = 0; i < values.Count; i++) if (values[i] > ms) n++;
            return n;
        }

        private static string Standing(LiveWatch live)
        {
            LiveMan[] men = live.Shown?.Status?.Men;
            if (men == null || men.Length == 0) return "n/a";
            int up = 0, down = 0, outOf = 0;
            for (int i = 0; i < men.Length; i++) { if (men[i].State == 0) up++; else if (men[i].State == 1) down++; else outOf++; }
            return up + " up, " + down + " down, " + outOf + " out";
        }

        /// <summary>
        /// -hacsBattle <key>: the battle (BigBattle.Of: a card's key, customN, sandboxN) started by the menu's own request path, left to warm for 3 s, then
        /// measured live for -hacsSeconds (60) or until its verdict, whichever is first; the frame times, the sim's own ticks, the collections and the memory
        /// go to battle.txt. Uncapped (vsync off, as -hacsNoVsync).
        /// </summary>
        private IEnumerator BattleBody()
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + " " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), " + Screen.width + "x" + Screen.height + ", producer " + Asked + "; the battle " + _bigKey + " for " + _bigSeconds + " s");
            GameRequest request = BigBattle.Of(_bigKey);
            LiveGameFlow.ReturnAfterEnd = -1f;
            GameSession session = GameSession.Current;
            MenuRouter router = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && (router = Object.FindAnyObjectByType<MenuRouter>()) != null && router.Backdrop != null, 60, "the menu's router");
            yield return new WaitForSecondsRealtime(1f);
            double asked = Time.realtimeSinceStartupAsDouble;
            if (!MenuRouter.StartGame(request)) throw new InvalidOperationException("the battle '" + _bigKey + "' was refused");
            yield return Until(() => session.Phase != GamePhase.Loading, 600, "loading the battle");
            if (session.Phase != GamePhase.Playing && session.Phase != GamePhase.Ended) throw new InvalidOperationException("after loading, " + session.Phase + (session.Outcome != null ? " (" + session.Outcome + ")" : ""));
            LiveWatch live = LiveGameFlow.Running?.Watch;
            if (live == null) throw new InvalidOperationException("no live watch in the live scene");
            _live = live;
            if (_speed != 1f) live.Viewer.Playback.SetSpeed(_speed);
            double loadSeconds = Time.realtimeSinceStartupAsDouble - asked;
            int startMen = live.Shown?.FighterCount ?? -1;
            string startStanding = Standing(live);
            Line(string.Format(CultureInfo.InvariantCulture, "the battle '{0}' ({1}): loaded in {2:F1} s, {3} fighters ({4}), producer {5}", _bigKey, request.Title, loadSeconds, startMen, startStanding, live.Sim?.Producer));
            Memory("battle start");
            yield return new WaitForSecondsRealtime(3f);   // (the first seconds load and warm: not in the frame times)
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);

            CSharpSim cs = live.Sim as CSharpSim ?? (live.Sim as LiveTwin)?.CSharp;
            int tick0 = cs?.TickMs.Count ?? 0, cuts0 = cs?.Cuts ?? 0;
            LiveStatus s0 = live.Shown?.Status;
            double world0 = s0?.Time ?? 0;
            int frames0 = s0?.Frames ?? 0;
            _frames.Clear();
            _liveMs.Clear();
            FrameCost.Reset();
            AppliedCost.Reset();
            live.Smoothing.ResetCounts();
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long peakUnity = Profiler.GetTotalAllocatedMemoryLong();
            WorkingSet(out double ws0, out double peakWs);
            double peakWsSeen = ws0;
            _sampling = true;
            double began = Time.realtimeSinceStartupAsDouble;
            _began = began;
            double nextMemory = began + 10, nextWs = began;
            string stop = "the time was up";
            double verdictWorld = -1, verdictWall = -1;
            // (each long frame, with what of the close men and the hands was made since the frame before, and the collections)
            var spikes = new List<string>();
            int handsWas = 0, paintsWas = 0, gcWas = GC.CollectionCount(0);
            while (true)
            {
                int hands = Watched?.Figures?.HandsFeet?.Built ?? 0, paints = Watched?.Bodies?.ClosePaints ?? 0, collected = GC.CollectionCount(0);
                if (_frames.Count > 0 && _frames[_frames.Count - 1] > 26f && spikes.Count < 40)
                    spikes.Add(string.Format(CultureInfo.InvariantCulture, "  at {0:F2} s: {1:F1} ms; live {2:F1} ms, close paints uploaded {3} ({4:F1} ms), hands made {5}, collections {6}", Time.realtimeSinceStartupAsDouble - began, _frames[_frames.Count - 1],
                        live.LiveMs, paints - paintsWas, Watched?.Bodies?.CloseUploadLast ?? 0, hands - handsWas, collected - gcWas));
                handsWas = hands; paintsWas = paints; gcWas = collected;
                double now = Time.realtimeSinceStartupAsDouble;
                if (now - began >= _bigSeconds) break;
                if (live.Failure != null) { stop = "FAILED: " + live.Failure.Split('\n')[0]; break; }
                if (session.Phase != GamePhase.Playing)
                {
                    stop = "the fight ended: " + session.Outcome;
                    verdictWorld = live.Shown?.Status?.Time ?? -1;
                    verdictWall = now - asked;
                    break;
                }
                if (_liveMs.Count < _frames.Count) _liveMs.Add((float)live.LiveMs);
                peakUnity = Math.Max(peakUnity, Profiler.GetTotalAllocatedMemoryLong());
                if (now >= nextWs) { nextWs = now + 0.5; WorkingSet(out double w, out double p); peakWsSeen = Math.Max(peakWsSeen, w); peakWs = Math.Max(peakWs, p); }
                if (now >= nextMemory) { nextMemory += 10; Memory("battle +" + (now - began).ToString("F0", CultureInfo.InvariantCulture) + " s"); }
                yield return null;
            }
            _sampling = false;
            double wall = Time.realtimeSinceStartupAsDouble - began;
            WorkingSet(out double wsEnd, out double peakEnd);
            peakWsSeen = Math.Max(peakWsSeen, wsEnd);
            peakWs = Math.Max(peakWs, peakEnd);
            peakUnity = Math.Max(peakUnity, Profiler.GetTotalAllocatedMemoryLong());
            int endMen = live.Shown?.FighterCount ?? -1;
            LiveStatus s1 = live.Shown?.Status;

            var sorted = new List<float>(_frames);
            sorted.Sort();
            double p50 = sorted.Count > 0 ? sorted[Math.Min(sorted.Count - 1, (int)(0.5 * sorted.Count))] : 0;
            double sum = 0, liveSum = 0;
            for (int i = 0; i < _frames.Count; i++) sum += _frames[i];
            for (int i = 0; i < _liveMs.Count; i++) liveSum += _liveMs[i];
            double meanFrame = _frames.Count > 0 ? sum / _frames.Count : 0, meanLive = _liveMs.Count > 0 ? liveSum / _liveMs.Count : 0;
            var ticks = new List<float>();
            if (cs != null) for (int i = tick0; i < cs.TickMs.Count; i++) ticks.Add(cs.TickMs[i]);
            double tickSum = 0;
            for (int i = 0; i < ticks.Count; i++) tickSum += ticks[i];
            ticks.Sort();

            var r = new StringBuilder();
            void Out(string line) { r.AppendLine(line); Line(line); }
            Out("battle " + _bigKey + " (" + request.Title + ")");
            Out("player " + Application.version + ", unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), " + SystemInfo.processorType + ", " + Screen.width + "x" + Screen.height + (Screen.fullScreen ? " fullscreen" : " windowed"));
            Out("quality level in force: " + QualitySettings.names[QualitySettings.GetQualityLevel()] + " (" + QualitySettings.GetQualityLevel() + "), vsync " + QualitySettings.vSyncCount + ", target frame rate " + Application.targetFrameRate + ", producer " + live.Sim?.Producer);
            Out("fighters at start: " + startMen + " (" + startStanding + "); at end: " + endMen + " (" + Standing(live) + ")");
            Out(string.Format(CultureInfo.InvariantCulture, "ran {0:F1} s of the player's time after a 3 s warm-up (asked {1:F0} s); stopped because {2}; loaded in {3:F1} s", wall, _bigSeconds, stop, loadSeconds));
            Out(string.Format(CultureInfo.InvariantCulture, "frames: {0}; frame time ms: p50 {1}, p95 {2}, p99 {3}, max {4}, mean {5:F2}; fps from p50 {6:F1} (from the mean {7:F1})",
                _frames.Count, Ms(sorted, 0.5), Ms(sorted, 0.95), Ms(sorted, 0.99), sorted.Count > 0 ? sorted[sorted.Count - 1].ToString("F2", CultureInfo.InvariantCulture) : "n/a", meanFrame, p50 > 0 ? 1000.0 / p50 : 0, meanFrame > 0 ? 1000.0 / meanFrame : 0));
            if (spikes.Count > 0) Out("frames over 26 ms:\n" + string.Join("\n", spikes));
            Out("frames over 16.7 ms: " + Over(_frames, 16.7f) + ", over 33 ms: " + Over(_frames, 33f) + " (of " + _frames.Count + ")");
            Out(string.Format(CultureInfo.InvariantCulture, "main thread per frame, mean ms: {0:F2} in all, of which {1:F2} the live watch (packets applied, tick sent), {2:F2} the rest (script, render, present); script parts, mean/worst ms: {3}", meanFrame, meanLive, meanFrame - meanLive, FrameCost.Summary()));
            // (round 27: the main thread's time on the work each applied sim frame brings, and the worker counts in force)
            Out(AppliedCost.Summary());
            if (FrameBytes.On) Out(FrameBytes.Summary());
            Out(ViewerWorkers.Describe());
            // (w4p: -slowProbe, the 5 longest frames with their parts, Stopwatch laps that work in any build)
            if (FrameCost.Longest) Out(FrameCost.LongestFrames());
            if (RenderProbe.On) Out(RenderProbe.Report());
            if (cs != null)
                Out(string.Format(CultureInfo.InvariantCulture, "the sim's own steps, on its worker thread (CSharpSim.TickMs): {0} ticks, mean {1:F2} ms, p50 {2}, p95 {3}, p99 {4}, max {5}; cut by the budget {6}",
                    ticks.Count, ticks.Count > 0 ? tickSum / ticks.Count : 0, Ms(ticks, 0.5), Ms(ticks, 0.95), Ms(ticks, 0.99), ticks.Count > 0 ? ticks[ticks.Count - 1].ToString("F2", CultureInfo.InvariantCulture) : "n/a", cs.Cuts - cuts0));
            if (cs != null) lock (cs.Census) foreach (string c in cs.Census) Out("census " + c);
            // (lane pace: the pace level over the run, each change with the wall time, the share of real time kept and the sim's load then)
            if (cs != null) lock (cs.PaceLog) Out(cs.PaceLog.Count == 0 ? "pace: never adapted (clock-free, or not a large battle)" : "pace: " + string.Join("; ", cs.PaceLog));
            if (cs == null)
                Out("the sim's own steps: not measurable here (the producer is " + live.Sim?.Producer + ", not the C# worker); the status's last tick " + (s1 != null ? s1.Ms.ToString("F2", CultureInfo.InvariantCulture) + " ms, of which stepping " + s1.SimMs.ToString("F2", CultureInfo.InvariantCulture) : "n/a"));
            // (lane smooth-near: how often the drawn moment moved against how often the sim answered: without the smoothing the men move only on an answer)
            LiveSmooth sm = live.Smoothing;
            Out(sm.Frames == 0 ? "smoothing: off (" + (live.Smooth ? "lockstep or a fixed dt" : "-hacsNoSmooth") + "): the men are drawn as each answer comes"
                : string.Format(CultureInfo.InvariantCulture, "smoothing: {0} display frames, the drawn moment moved in {1} ({2:F1}%); the sim answered in {3} ({4:F1}%, {5:F1} answers/s: the men's update rate without it); mean lead {6:F2} frames behind the newest answer, held at the newest frame {7} times; the sim kept {8:F2} of real time",
                    sm.Frames, sm.Moved, 100.0 * sm.Moved / sm.Frames, sm.Answers, 100.0 * sm.Answers / sm.Frames, wall > 0 ? sm.Answers / wall : 0, sm.LeadSum / sm.Frames, sm.Held, sm.Keep));
            if (s1 != null) Out(string.Format(CultureInfo.InvariantCulture, "the world advanced {0:F1} s in {1:F1} s of wall time ({2:F2}x real time; below 1 the sim cannot keep up), {3} sim frames", s1.Time - world0, wall, wall > 0 ? (s1.Time - world0) / wall : 0, s1.Frames - frames0));
            Out("GC collections during the run: gen0 " + (GC.CollectionCount(0) - gc0) + ", gen1 " + (GC.CollectionCount(1) - gc1) + ", gen2 " + (GC.CollectionCount(2) - gc2));
            Out(string.Format(CultureInfo.InvariantCulture, "peak memory: unity allocated {0:F0} MB (Profiler.GetTotalAllocatedMemoryLong), reserved {1:F0} MB, mono heap {2:F0} MB; process working set {3} MB now, peak {4} MB (OS counters)",
                peakUnity / 1048576.0, Profiler.GetTotalReservedMemoryLong() / 1048576.0, GC.GetTotalMemory(false) / 1048576.0,
                peakWsSeen < 0 ? "n/a" : peakWsSeen.ToString("F0", CultureInfo.InvariantCulture), peakWs < 0 ? "n/a" : peakWs.ToString("F0", CultureInfo.InvariantCulture)));
            if (Watched != null && Watched.Bodies != null) Out(Watched.Bodies.CloseSummary() + (Watched.Figures?.HandsFeet != null ? "; " + Watched.Figures.HandsFeet.HandSummary() : ""));
            if (_toVerdict)
            {
                Out(verdictWorld >= 0
                    ? string.Format(CultureInfo.InvariantCulture, "verdict: {0}; at world time {1:F1} s, {2:F1} s of wall time after the start was asked; winner {3}", session.Outcome, verdictWorld, verdictWall, WinnerOf(session.Outcome))
                    : string.Format(CultureInfo.InvariantCulture, "verdict: none within {0:F0} s of wall time (world time {1:F1} s, {2})", _bigSeconds, s1?.Time ?? -1, Standing(live)));
                Out("speed asked " + _speed.ToString("0.##", CultureInfo.InvariantCulture) + "; exceptions logged " + _exceptions + ", errors " + _errors + (_thrown.Count > 0 ? ": " + string.Join(" | ", _thrown) : ""));
            }
            // (12-25: two faults went through every timing unseen: what the log held, each kind of warning counted, and whether the fight was heard)
            Out("the log: exceptions " + _exceptions + ", errors " + _errors + ", warnings " + _warnings + (_thrown.Count > 0 ? "; thrown: " + string.Join(" | ", _thrown) : ""));
            foreach (var warned in _warned) Out("  warned " + warned.Value + " times: " + warned.Key);
            var heard = global::Hacs.Viewer.Audio.HacsAudio.Current;
            Out(heard == null ? "sound: none" : "sound: " + heard.Packets + " packets heard, " + heard.TakesStarted + " takes and " + heard.ThudsStarted + " thuds started");
            File.WriteAllText(Path.Combine(_dir, "battle.txt"), r.ToString());
            if (stop.StartsWith("FAILED", StringComparison.Ordinal)) throw new InvalidOperationException(stop);
            if (_toVerdict) yield return new WaitForSecondsRealtime(1f);   // (the summary drawn)
            yield return Shot("battle-end");
            // -hacsStay n: the battle's end left standing n seconds more, a still every two (the camera and the card after the verdict)
            if (float.TryParse(Argument("-hacsStay"), NumberStyles.Float, CultureInfo.InvariantCulture, out float stay))
                for (int i = 2; i <= stay; i += 2) { yield return new WaitForSecondsRealtime(2f); yield return Shot("battle-end-" + i.ToString("00", CultureInfo.InvariantCulture)); }
        }

        // ---- lane B4c: every mode from the menu to its end ----------------------------------------------------------------------------------

        private string _modes;
        private string _battle = "port";
        private float _speed = 1f;
        private int _exceptions, _errors, _warnings;
        private readonly Dictionary<string, int> _warned = new Dictionary<string, int>();
        private readonly List<string> _thrown = new List<string>();

        private void Heard(string text, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert)
            {
                _exceptions++;
                if (_thrown.Count < 20) _thrown.Add(text.Split('\n')[0]);
            }
            else if (type == LogType.Error) _errors++;
            else if (type == LogType.Warning)
            {
                _warnings++;
                string line = text.Split('\n')[0];
                if (_warned.TryGetValue(line, out int before)) _warned[line] = before + 1;
                else if (_warned.Count < 20) _warned[line] = 1;
            }
        }

        /// <summary>The modes asked for, in the order played.</summary>
        private static List<string> ModesOf(string asked)
        {
            var all = new List<string> { GameModeKeys.Battle, GameModeKeys.Custom, GameModeKeys.Versus, GameModeKeys.Sandbox, GameModeKeys.Bench, GameModeKeys.Tutorial };
            if (asked == "all") return all;
            var list = new List<string>();
            foreach (string mode in asked.Split(',')) if (mode.Trim().Length > 0) list.Add(mode.Trim());
            return list;
        }

        /// <summary>
        /// A mode opened as the menu opens it: versus, the sandbox and the tutorial by their home plates (MenuRouter.OnHomeChosen); a battle card,
        /// the custom battle and the bench by the request their screen's press makes (MenuRouter.StartGame: the war screen's card, the levels
        /// screen's custom battle, the rosters' Test bench, whose screens are not driven here).
        /// </summary>
        private void OpenMode(MenuRouter router, string mode)
        {
            switch (mode)
            {
                case GameModeKeys.Versus: router.OnHomeChosen(HomeAction.Versus); break;
                // (the sandbox's plate opens its setup screen now: the proof starts the default request that screen's Fight would hand over)
                case GameModeKeys.Sandbox: MenuRouter.StartGame(MenuRouter.RequestOf(HomeAction.Sandbox)); break;
                case GameModeKeys.Tutorial: router.OnHomeChosen(HomeAction.Tutorial); break;
                case GameModeKeys.Battle: MenuRouter.StartGame(GameRequest.Battle(_battle, playAs: -1)); break;
                case GameModeKeys.Custom: MenuRouter.StartGame(GameRequest.Custom(playAs: -1)); break;
                case GameModeKeys.Bench: MenuRouter.StartGame(GameRequest.Bench("plate")); break;
                default: throw new ArgumentException("no mode '" + mode + "' (battle, custom, versus, sandbox, bench, tutorial)");
            }
        }

        private IEnumerator ModesBody()
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + " " + SystemInfo.graphicsDeviceName + ", " + Screen.width + "x" + Screen.height + ", producer " + Asked + "; the modes: " + _modes + ", the battle card " + _battle + ", speed " + _speed.ToString("0.##", CultureInfo.InvariantCulture));
            GameSession session = GameSession.Current;
            LiveGameFlow.ReturnAfterEnd = 2f;
            var phases = new List<GamePhase>();
            session.Changed += phases.Add;
            MenuRouter router = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && (router = Object.FindAnyObjectByType<MenuRouter>()) != null && router.Backdrop != null, 60, "the menu's router");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("modes-0-menu");

            // the modes on hold: refused by name, the menu kept
            // (12-25: the story's first night is in the making and opens; the Last Stand is still held)
            foreach (HomeAction held in new[] { HomeAction.Gate })
            {
                router.OnHomeChosen(held);
                yield return null;
                if (session.Phase != GamePhase.Menu || SceneManager.GetActiveScene().name != LiveLaunch.MenuScene) throw new InvalidOperationException(held + " (on hold) left the menu: " + session.Phase);
                Line(held + ": on hold, refused at the menu");
            }

            int index = 0;
            foreach (string mode in ModesOf(_modes))
            {
                index++;
                phases.Clear();
                int thrownBefore = _exceptions;
                double began = Time.realtimeSinceStartupAsDouble;
                router = Object.FindAnyObjectByType<MenuRouter>();
                OpenMode(router, mode);
                if (session.Phase != GamePhase.Loading) throw new InvalidOperationException(mode + ": the run did not begin (" + session.Phase + ")");
                string title = session.Request.Title;
                yield return Until(() => session.Phase != GamePhase.Loading, 240, mode + ": loading to the first frame");
                if (session.Phase != GamePhase.Playing && session.Phase != GamePhase.Ended) throw new InvalidOperationException(mode + ": after loading, " + session.Phase);
                double loaded = Time.realtimeSinceStartupAsDouble;
                LiveWatch live = LiveGameFlow.Running?.Watch;
                if (live == null) throw new InvalidOperationException(mode + ": no live watch in the live scene");
                if (_speed != 1f) live.Viewer.Playback.SetSpeed(_speed);
                Line(string.Format(CultureInfo.InvariantCulture, "{0} '{1}': loaded in {2:F1} s, {3} men, producer {4}", mode, title, loaded - began, live.Shown?.FighterCount ?? -1, live.Sim?.Producer));
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot("modes-" + index + "-" + mode);
                float limit = mode == GameModeKeys.Battle || mode == GameModeKeys.Custom ? 900f : 400f;
                yield return Until(() => session.Phase != GamePhase.Playing, limit, mode + ": playing to its end");
                if (session.Outcome != null && session.Outcome.StartsWith("failed", StringComparison.Ordinal)) throw new InvalidOperationException(mode + ": " + session.Outcome);
                LiveStatus status = live.Shown?.Status;
                Line(string.Format(CultureInfo.InvariantCulture, "{0}: ended '{1}' after {2:F1} s of play, world time {3:F1} s, frames {4}", mode, session.Outcome, Time.realtimeSinceStartupAsDouble - loaded, status?.Time ?? -1, status?.Frames ?? -1));
                yield return Shot("modes-" + index + "-" + mode + "-end");
                yield return Until(() => session.Phase == GamePhase.Menu && SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 60, mode + ": back at the menu");
                yield return new WaitForSecondsRealtime(1.5f);
                string path = string.Join(" > ", phases);
                Line(mode + ": back at the menu; phases " + path + "; exceptions in the run " + (_exceptions - thrownBefore));
                if (path != "Loading > Playing > Ended > Menu") throw new InvalidOperationException(mode + ": the phases were " + path);
                if (_exceptions != thrownBefore) throw new InvalidOperationException(mode + ": " + (_exceptions - thrownBefore) + " exception(s): " + string.Join(" | ", _thrown));
                Memory("after " + mode);
            }
            Line("every mode played to its end and back to the menu: " + _modes + "; exceptions " + _exceptions + ", errors logged " + _errors);
            if (_exceptions != 0) throw new InvalidOperationException(_exceptions + " exception(s): " + string.Join(" | ", _thrown));
        }

        private void Line(string text)
        {
            _report.AppendLine(text);
            Debug.Log("[proof] " + text);
            File.WriteAllText(Path.Combine(_dir, "proof.txt"), _report.ToString());
        }

        // (slice V1) -hacsWav: what the listener hears, written to sound.wav with the wall clock of its first sample (a clip's picture is laid beside it by that clock)
        private bool _wav;
        private WavTap _tap;

        private sealed class WavTap : MonoBehaviour
        {
            public static readonly List<float> Heard = new List<float>();
            public static int Channels = 2;
            public static double FirstAt = -1;

            private void OnAudioFilterRead(float[] data, int channels)
            {
                lock (Heard)
                {
                    if (FirstAt < 0) FirstAt = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - (double)data.Length / channels / AudioSettings.outputSampleRate;
                    Channels = channels;
                    Heard.AddRange(data);
                }
            }
        }

        private void WriteWav()
        {
            float[] heard;
            lock (WavTap.Heard) heard = WavTap.Heard.ToArray();
            int rate = AudioSettings.outputSampleRate, channels = WavTap.Channels;
            double sum = 0; float peak = 0;
            using (var w = new BinaryWriter(File.Create(Path.Combine(_dir, "sound.wav"))))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + heard.Length * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(heard.Length * 2);
                foreach (float v in heard) { w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f)); sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
            }
            Line(string.Format(CultureInfo.InvariantCulture, "sound heard: {0:F1} s at {1} Hz, {2} channels, rms {3:F4}, peak {4:F3}, first sample at wall clock {5:F3}", heard.Length / (double)channels / rate, rate, channels, heard.Length > 0 ? Math.Sqrt(sum / heard.Length) : 0, peak, WavTap.FirstAt));
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.PlayerProof.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_wav && (_tap == null || !_tap.isActiveAndEnabled))
                foreach (AudioListener ear in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) if (ear.enabled) { _tap = ear.GetComponent<WavTap>(); if (_tap == null) _tap = ear.gameObject.AddComponent<WavTap>(); break; }
            if (_noVsync && QualitySettings.vSyncCount != 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
            if (!_sampling) { _gcBefore = GC.CollectionCount(0); return; }
            float ms = Time.unscaledDeltaTime * 1000f;
            _frames.Add(ms);
            int gc = GC.CollectionCount(0);
            if (ms > 25f && _hitches++ < 40)
                Line(string.Format(CultureInfo.InvariantCulture, "  long frame {0:F1} ms at +{1:F2} s (fight {2:F2} s): collections {3}, the live watch {4:F1} ms", ms, Time.realtimeSinceStartupAsDouble - _began, _live?.Shown?.Status?.Time ?? -1, gc - _gcBefore, _live?.LiveMs ?? -1) + "; last frame's script: " + FrameCost.Line() + (_director != null ? "; shot " + _director.ShotNow + (_director.ProbeTaking ? ", a probe face" : "") + ", probe takes " + _director.ProbeTakes : ""));
            _gcBefore = gc;
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartupAsDouble > limit) throw new TimeoutException("timed out after " + seconds + " s: " + what);
                yield return null;
            }
        }

        private static void Submit(VisualElement element)
        {
            if (element == null) throw new InvalidOperationException("no element to press");
            using NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled();
            e.target = element;
            element.SendEvent(e);
        }

        private ShowcaseDirector _director;
        private int _bleedingSeen, _liftedSeen, _perilSeen, _executeSeen;
        private float _fadeMost;

        private IEnumerator Shot(string name)
        {
            // (the frame's exposure and light beside each still: a blown or dark still says which part did it)
            if (Object.FindAnyObjectByType<ShowcaseDirector>() is ShowcaseDirector lit)
            {
                Line(name + " " + lit.LookReport());
                // (the camera's pose, to shoot the web's page from the same eye: same distance, same haze)
                Camera eye = lit.Viewer != null ? lit.Viewer.ViewCamera : null;
                if (eye != null)
                {
                    Vector3 p = eye.transform.position, f = eye.transform.forward;
                    Line(string.Format(CultureInfo.InvariantCulture, "{0} camera at {1:F2} {2:F2} {3:F2} looking {4:F4} {5:F4} {6:F4} fov {7:F1}", name, p.x, p.y, p.z, f.x, f.y, f.z, eye.fieldOfView));
                }
                string chase = lit.ChaseReport();
                if (chase.Length > 0) Line(name + " " + chase);
            }
            // (batch mode, as under the live bridge: end-of-frame never comes, so the cameras are rendered into a texture; the UI overlay is not in it)
            if (Application.isBatchMode)
            {
                yield return null;
                BatchShot(Path.Combine(_dir, name + ".png"), 1280, 720);
                Line("still " + name + ".png at 1280x720 (cameras only, batch mode)");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return null;
            Line("still " + name + ".png at " + Screen.width + "x" + Screen.height);
        }

        private static void BatchShot(string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            Camera[] cameras = Camera.allCameras;
            System.Array.Sort(cameras, (a, b) => a.depth.CompareTo(b.depth));
            for (int i = 0; i < cameras.Length; i++)
            {
                if (!cameras[i].enabled || cameras[i].targetTexture != null) continue;
                cameras[i].targetTexture = target;
                cameras[i].Render();
                cameras[i].targetTexture = null;
            }
            var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path, shot.EncodeToPNG());
            Object.Destroy(shot);
            target.Release();
            Object.Destroy(target);
        }

        // (Mono's Process reports 0 for the player's own working set: the run's memory is sampled from outside, memory.csv, and here is what Unity itself holds)
        private void Memory(string when)
        {
            Line(string.Format(CultureInfo.InvariantCulture, "memory {0}: unity allocated {1:F0} MB (reserved {2:F0}), graphics driver {3:F0} MB, mono heap {4:F0} MB",
                when, Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, Profiler.GetTotalReservedMemoryLong() / 1048576.0, Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576.0, GC.GetTotalMemory(false) / 1048576.0));
        }

        // (slice B4) The producer asked for (-hacsProducer, HACS_PRODUCER; the C# by default) and, on the C#, the proof that no sidecar ran: LiveSim's
        // starts, a count that never falls, 0 at the end (by absence; the build has no node.exe either with -hacsNoSidecar). proctree.mjs watches
        // the process tree from outside as a second witness.
        private static LiveProducer Asked => LiveProducers.Asked(out _);

        private void NoSidecar(string when)
        {
            Line("sidecar starts " + when + ": " + LiveSim.Started + " (the producer asked: " + Asked + ")");
            if (Asked == LiveProducer.CSharp && LiveSim.Started != 0) throw new InvalidOperationException("a sidecar was started on the C# producer (" + LiveSim.Started + ")");
        }

        /// <summary>The C#'s cost per tick on its worker thread (slice B4b; B4 stepped it on the frame's), its warm-up, and its input with every status, written beside the recording (session.json).</summary>
        private void CSharpTicks(LiveWatch live)
        {
            CSharpSim cs = live.Sim as CSharpSim ?? (live.Sim as LiveTwin)?.CSharp;
            if (cs == null) return;
            var bytes = new List<float>();
            foreach (long b in cs.TickBytes) bytes.Add(b);
            Line("the C#'s ticks on its worker thread: " + Spread(cs.TickMs, " ms") + "; cut by the budget " + cs.Cuts + "; managed bytes per tick (" + cs.BytesMeasure + ") " + Spread(bytes, " B") + " (" + cs.Collected + " ticks with a collection inside, left out)");
            Line("the C#'s warm-up: " + cs.WarmUpLine() + "; the first tick that stepped: " + (cs.FirstSteppingTick() ?? "none"));
            string session = cs.SessionJson();
            if (session != null)
            {
                File.WriteAllText(Path.Combine(_dir, "session.json"), session);
                Line("the bout's input and statuses: " + cs.Ticks + " ticks, written to session.json (Tools~/live/replay-ticks.mjs gives them to the sidecar)");
            }
        }

        private static string Spread(List<float> values, string unit)
        {
            if (values.Count == 0) return "none";
            var sorted = new List<float>(values);
            sorted.Sort();
            float At(double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
            return string.Format(CultureInfo.InvariantCulture, "{0} ticks: median {1:F2}{4}, p99 {2:F2}{4}, worst {3:F2}{4}", values.Count, At(0.5), At(0.99), sorted[sorted.Count - 1], unit);
        }

        private static string Percentiles(List<float> values)
        {
            if (values.Count == 0) return "no frames";
            var sorted = new List<float>(values);
            sorted.Sort();
            float At(double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
            double sum = 0;
            foreach (float v in values) sum += v;
            return string.Format(CultureInfo.InvariantCulture, "{0} frames: mean {1:F2} ms, p50 {2:F2}, p90 {3:F2}, p99 {4:F2}, max {5:F2} (mean {6:F1} fps)", values.Count, sum / values.Count, At(0.5), At(0.9), At(0.99), sorted[sorted.Count - 1], 1000.0 / (sum / values.Count));
        }

        private IEnumerator Run(string fight)
        {
            bool ok = false;
            IEnumerator body = _story != null ? StoryBody() : _walk != null ? WalkBody() : _modes != null ? ModesBody() : _simBenchKey != null ? SimBenchBody() : _bigKey != null ? BattleBody() : Body(fight);
            while (true)
            {
                try { if (!body.MoveNext()) { ok = true; break; } }
                catch (Exception e) { Line("FAILED: " + e); break; }
                yield return body.Current;
            }
            if (_wav) { try { WriteWav(); } catch (Exception e) { Line("sound.wav not written: " + e.Message); } }
            Line(ok ? "PROOF DONE" : "PROOF FAILED");
            File.WriteAllText(Path.Combine(_dir, ok ? "proof.ok" : "proof.failed"), "");
            yield return null;
#if UNITY_EDITOR
            // (the live bridge's "play" job: Quit is ignored in the editor, so the run leaves Play instead)
            if (global::Hacs.Prefs.EditorArgs.Bridged) UnityEditor.EditorApplication.isPlaying = false;
#endif
            Application.Quit(ok ? 0 : 1);
        }

        private IEnumerator Body(string fight)
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + " " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), " + Screen.width + "x" + Screen.height + ", vsync " + QualitySettings.vSyncCount + ", producer " + Asked + (Asked == LiveProducer.CSharp ? " (in this process)" : ", sidecar node " + LiveSim.NodePath + ", script " + LiveSim.ScriptPath));
            Duel duel = Duels.Find(fight);
            if (duel == null || !duel.Live) throw new InvalidOperationException("no live duel " + fight);

            // the menu
            MenuRouter router = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && (router = Object.FindAnyObjectByType<MenuRouter>()) != null && router.Backdrop != null, 60, "the menu's router");
            if (LiveSim.Running != 0) throw new InvalidOperationException("a sidecar is running at the menu");
            yield return new WaitForSecondsRealtime(3f);
            Memory("at the menu");
            yield return Shot("1-menu");
            router.OnHomeChosen(HomeAction.Battle);
            yield return new WaitForSecondsRealtime(1.5f);
            VisualElement root = router.GetComponent<UIDocument>().rootVisualElement;
            VisualElement card = null;
            yield return Until(() => (card = root.Q("duel-" + duel.Key)) != null, 10, "the duel's card in Battle Mode");
            yield return Shot("2-battle-mode");
            Submit(card);
            VisualElement start = null;
            yield return Until(() => (start = root.Q("start")) != null && root.Q("mode-watch") != null, 10, "the duel's start screen");
            yield return new WaitForSecondsRealtime(1f);
            if (_play) { Submit(root.Q("mode-red")); yield return new WaitForSecondsRealtime(0.5f); }
            yield return Shot("3-start");
            if (_play) LiveGame.Configure = watch => watch.Script = LiveKeyScript.KnightCloses();
            Submit(start);

            // the bout
            ShowcaseDirector director = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.LiveScene && LiveGame.Started != null && (director = Object.FindAnyObjectByType<ShowcaseDirector>())?.Live?.Shown != null, 180, "the live scene's first bout");
            LiveWatch live = director.Live;
            _live = live;
            _director = director;
            // (-hacsSet Field=value,Field=value: fields of the showcase's profile set for this run, to find what a frame's time is spent on; the look is the kept one without it)
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int set = Array.IndexOf(args, "-hacsSet");
            if (set >= 0 && set + 1 < args.Length)
            {
                foreach (string pair in args[set + 1].Split(','))
                {
                    string[] kv = pair.Split('=');
                    System.Reflection.FieldInfo field = kv.Length == 2 ? typeof(ShowcaseProfile).GetField(kv[0]) : null;
                    if (field == null) { Line("no profile field " + pair); continue; }
                    object value = field.FieldType == typeof(bool) ? kv[1] == "true" || kv[1] == "1" : field.FieldType == typeof(int) ? int.Parse(kv[1], CultureInfo.InvariantCulture) : (object)float.Parse(kv[1], CultureInfo.InvariantCulture);
                    field.SetValue(director.Profile, value);
                }
                director.ApplyProfile();
                Line("profile set: " + args[set + 1]);
            }
            LiveGame.Configure = null;
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);
            Line("bout started: " + duel.Key + ", seed " + live.Seed + ", producer " + live.Sim.Producer + (live.Sim.Pid >= 0 ? ", sidecar pid " + live.Sim.Pid + ", node " + live.Sim.NodeVersion + ", V8 " + live.Sim.V8Version : ", runtime " + live.Sim.NodeVersion) + ", sidecars running " + LiveSim.Running);
            if (Asked == LiveProducer.CSharp && live.Sim.Producer != "csharp") throw new InvalidOperationException("the C# was asked for and the watch runs " + live.Sim.Producer);
            int pid = live.Sim.Pid;
            Memory("bout start");
            // (slice V2: the bout's first drawn frame and what its HUD's clock reads: the page's clock is the world's own time, main.js 2562, and so is this one)
            Line("the HUD's clock at the bout's first frame: '" + (director.Hud != null ? director.Hud.Root.Q<Label>(className: "clock")?.text : null) + "', world time " + (live.Shown.Status?.Time ?? -1).ToString("F3", CultureInfo.InvariantCulture) + " s");
            yield return Shot("bout-first");
            yield return new WaitForSecondsRealtime(3f);   // (the first seconds load and warm: not in the frame times)
            _frames.Clear();
            FrameCost.Reset();
            _sampling = true;
            double began = Time.realtimeSinceStartupAsDouble;
            _began = began;
            double nextMemory = began + 10, shotAt = began + 8, nextStill = began + 0.2;
            int stills = 0;
            bool shot = _stillEvery > 0;
            while (live.Failure == null && !(live.Shown?.Banner != null && !string.IsNullOrEmpty(live.Shown.Banner.text)))
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (now - began > 300) throw new TimeoutException("the bout did not reach its banner in 300 s");
                // (a played bout is measured for 40 s of play: the scripted keys do not see it to its end)
                if (_play && now - began > 40) break;
                if (_stillEvery > 0 && now >= nextStill) { nextStill += _stillEvery; _sampling = false; yield return Shot("bout-" + (stills++).ToString("00", CultureInfo.InvariantCulture)); _sampling = true; }
                if (live.Shown?.Status != null) _peakSidecarMb = Math.Max(_peakSidecarMb, live.Shown.Status.Rss);
                if (director.Hud != null)
                {
                    if (director.Hud.Bleeding[0] || director.Hud.Bleeding[1]) _bleedingSeen++;
                    Hacs.Viewer.Showcase.LiveScreenFx fx = director.Hud.Fx;
                    if (fx != null) { _liftedSeen += fx.IconsLifted; _perilSeen += fx.PerilsNow; _executeSeen += fx.ExecutesNow; _fadeMost = Mathf.Max(_fadeMost, fx.FadeNow); }
                }
                if (now >= nextMemory) { nextMemory += 10; Memory("bout +" + (now - began).ToString("F0", CultureInfo.InvariantCulture) + " s"); }
                if (!shot && now >= shotAt) { shot = true; _sampling = false; yield return Shot("4-bout-1080p"); _sampling = true; }
                yield return null;
            }
            _sampling = false;
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);
            Line("the bout ran " + (Time.realtimeSinceStartupAsDouble - began).ToString("F1", CultureInfo.InvariantCulture) + " s of the player's time; frame times while it ran: " + Percentiles(_frames));
            LiveStatus status = live.Shown.Status;
            Line("script time by part, mean/worst ms: " + FrameCost.Summary());
            Line("played: " + live.Played + (live.Played ? " (fighter " + live.Pad.Player + ", scripted keys)" : "") + "; blood on: " + (director.BloodFx != null && director.BloodFx.On) + ", stains " + (director.BloodFx?.Player?.Blood.StainCount ?? -1) + "; icons heard " + live.Feel.IconList.Count);
            Hacs.Viewer.Showcase.Fx.LiveExtras extras = director.Extras;
            if (extras != null) Line(string.Format(CultureInfo.InvariantCulture, "small effects: sweat drops thrown {0}, blade glints drawn {1} (strongest {2:F2}), mists {3}, blades bloodied {4}, art gleams {5} and bursts {6}; bleeding bars seen {7}, icon plates lifted clear {8}, peril marks {9}, execution marks {10}, the fade's most {11:F2}",
                extras.SweatThrown, extras.GlintsSeen, extras.GlintBrightest, extras.MistsThrown, extras.BladeBloods, extras.Gleams, extras.Bursts, _bleedingSeen, _liftedSeen, _perilSeen, _executeSeen, _fadeMost));
            if (_play)
            {
                yield return Shot("5-played");
                // (slice B4: the played bout stopped and its recording kept, so the pad in this player's runtime is compared: the JS fights it again)
                live.Sim.StopBout();
                string played = live.Sim.WaitRecording(15000);
                if (string.IsNullOrEmpty(played)) throw new InvalidOperationException("no recording came with the played bout's stop");
                File.WriteAllText(Path.Combine(_dir, "recording.json"), played);
                Line("the played bout's recording: " + played.Length + " characters, written to recording.json; last status hash " + live.Shown.Status.HashText + " at frame " + live.Shown.Status.Frames);
                CSharpTicks(live);
                LiveGame.Menu();
                yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 60, "back at the menu");
                yield return new WaitForSecondsRealtime(1.5f);
                Line("back at the menu: sidecars " + LiveSim.Running);
                if (LiveSim.Running != 0) throw new InvalidOperationException("the sidecar is not gone at the menu");
                NoSidecar("at the end");
                yield break;
            }
            Line("banner: '" + live.Shown.Banner.text + "'; the status at the banner: world time " + status.Time.ToString("R", CultureInfo.InvariantCulture) + " s, hash " + status.HashText + ", frames " + status.Frames + ", winner " + status.Winner + " (" + status.How + "), sidecar RSS " + status.Rss.ToString("F0", CultureInfo.InvariantCulture) + " MB, round trip " + live.Sim.RoundTripMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");
            Memory("at the banner");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("5-banner");
            // (slice V2: the end's held picture, once the knockout's slow motion has played out and the shot has come round)
            yield return Until(() => live.Failure != null || !live.MomentPlaying, 30, "the end of the last moment");
            yield return new WaitForSecondsRealtime(3f);
            Line("the end's shot: " + director.ShotNow);
            yield return Shot("6-end");

            // the replay's length (replay.mjs: duel-colosseum 1140 steps, hash eef58a47; duel-sengoku 900, 7bb1a04c): the bout is let run past it, as the sidecar goes on stepping
            // after the verdict, so that its recording holds the world's hash at that step
            yield return Until(() => live.Failure != null || live.Shown.Status.Frames > 1200, 90, "step 1200 of the bout");
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);
            Line("the bout has run " + live.Shown.Status.Frames + " frames; stopping it");

            // the recording: the bout stopped, its hashes on the way and the last
            live.Sim.StopBout();
            string recording = live.Sim.WaitRecording(15000);
            if (string.IsNullOrEmpty(recording)) throw new InvalidOperationException("no recording came with the stop");
            File.WriteAllText(Path.Combine(_dir, "recording.json"), recording);
            Line("the bout's recording: " + recording.Length + " characters, written to recording.json");
            CSharpTicks(live);
            Line("sidecars alive before the way back: " + LiveSim.Running);

            // the way back
            LiveGame.Menu();
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 60, "back at the menu");
            yield return new WaitForSecondsRealtime(1.5f);
            bool gone;
            if (pid < 0) gone = true;   // (no process of its own: the C# producer; Process.GetProcessById(-1) would throw)
            else try { using Process p = Process.GetProcessById(pid); gone = p.HasExited; } catch (ArgumentException) { gone = true; } catch (InvalidOperationException) { gone = true; }
            Line("back at the menu: sidecars " + LiveSim.Running + (pid >= 0 ? ", the sidecar's process " + pid + (gone ? " gone" : " STILL ALIVE") : ", no sidecar process (the C# ran in this one)"));
            if (!gone || LiveSim.Running != 0) throw new InvalidOperationException("the sidecar is not gone at the menu");
            NoSidecar("at the end");
            Memory("back at the menu");
            Line(string.Format(CultureInfo.InvariantCulture, "peak sidecar RSS (its own status) {0:F0} MB", _peakSidecarMb));
        }
    }
}
