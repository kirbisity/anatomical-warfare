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
    public sealed class PlayerProof : MonoBehaviour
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
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hacsProof");
            if (at < 0 || at + 1 >= args.Length) return;
            var go = new GameObject("HACS player proof");
            DontDestroyOnLoad(go);
            var proof = go.AddComponent<PlayerProof>();
            proof._dir = Path.GetFullPath(args[at + 1]);
            string fight = Array.IndexOf(args, "-hacsDuel") is int d && d >= 0 && d + 1 < args.Length ? args[d + 1] : "duel-colosseum";
            Directory.CreateDirectory(proof._dir);
            proof._play = Array.IndexOf(args, "-hacsPlay") >= 0;
            proof._noVsync = Array.IndexOf(args, "-hacsNoVsync") >= 0;
            proof._wav = Array.IndexOf(args, "-hacsWav") >= 0;
            FrameCost.On = true;
            int every = Array.IndexOf(args, "-hacsStills");
            if (every >= 0 && every + 1 < args.Length) float.TryParse(args[every + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out proof._stillEvery);
            proof.StartCoroutine(proof.Run(fight));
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

        private void Update()
        {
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
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return null;
            Line("still " + name + ".png at " + Screen.width + "x" + Screen.height);
        }

        // (Mono's Process reports 0 for the player's own working set: the run's memory is sampled from outside, memory.csv, and here is what Unity itself holds)
        private void Memory(string when)
        {
            Line(string.Format(CultureInfo.InvariantCulture, "memory {0}: unity allocated {1:F0} MB (reserved {2:F0}), graphics driver {3:F0} MB, mono heap {4:F0} MB",
                when, Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, Profiler.GetTotalReservedMemoryLong() / 1048576.0, Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576.0, GC.GetTotalMemory(false) / 1048576.0));
        }

        private static int NodeCount()
        {
            int n = 0;
            foreach (Process p in Process.GetProcessesByName("node")) { n++; p.Dispose(); }
            return n;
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
            IEnumerator body = Body(fight);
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
            Application.Quit(ok ? 0 : 1);
        }

        private IEnumerator Body(string fight)
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + " " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), " + Screen.width + "x" + Screen.height + ", vsync " + QualitySettings.vSyncCount + ", sidecar node " + LiveSim.NodePath + ", script " + LiveSim.ScriptPath);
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
            // (slice P1b: a battle's proof is lockstep, one step a tick, and a large battle's camera stands at its stations: the anchor is that fight)
            LiveGame.Configure = watch =>
            {
                if (_play) watch.Script = LiveKeyScript.KnightCloses();
                if (duel.Battle && !_play)
                {
                    watch.ProofLock = true;
                    var d = Object.FindAnyObjectByType<ShowcaseDirector>();
                    if (d != null) d.Stations = duel.ProofStations;
                }
            };
            Submit(start);

            // the bout
            ShowcaseDirector director = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.LiveScene && LiveGame.Started != null && (director = Object.FindAnyObjectByType<ShowcaseDirector>())?.Live?.Shown != null, 180, "the live scene's first bout");
            LiveWatch live = director.Live;
            _live = live;
            _director = director;
            // (-hacsSet Field=value,Field=value: fields of the showcase's profile set for this run, to find what a frame's time is spent on; the look is the kept one without it)
            string[] args = Environment.GetCommandLineArgs();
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
            Line("bout started: " + duel.Key + ", seed " + live.Seed + ", sidecar pid " + live.Sim.Pid + ", node " + live.Sim.NodeVersion + ", V8 " + live.Sim.V8Version + ", sidecars running " + LiveSim.Running);
            int pid = live.Sim.Pid;
            if (duel.Battle && director.Viewer.Bodies != null)
            {
                Line("the men's kit, opening: " + director.Viewer.Bodies.CrowdKitShapes + " kits built for " + director.Viewer.Bodies.CrowdKitLooks + " looks; " + director.Viewer.Bodies.OpenTimes);
                Line("the men's kit: " + director.Viewer.Bodies.CrowdKits + " crowd templates drawn in their kit, " + live.Shown.FighterCount + " men; not made: " + (director.Viewer.Bodies.CrowdKitNotes.Count == 0 ? "none" : string.Join("; ", director.Viewer.Bodies.CrowdKitNotes)));
            }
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
            // (a battle is sampled to its banner or to its proof's step, whichever comes first: the largest is not decided by then, and steps slower than real time)
            double limit = duel.Battle ? 600 + duel.ProofStep * 0.25 : 300;
            double paceSum = 0; int paceFrames = 0;
            while (live.Failure == null && !(live.Shown?.Banner != null && (live.Shown.Banner.battle || !string.IsNullOrEmpty(live.Shown.Banner.text))) && !(duel.Battle && !_play && live.Shown?.Status != null && live.Shown.Status.Frames > duel.ProofStep))
            {
                double now = Time.realtimeSinceStartupAsDouble;
                paceSum += live.Pace; paceFrames++;
                if (now - began > limit) throw new TimeoutException("the bout did not reach its banner in " + limit + " s");
                // (a played bout is measured for 40 s of play: the scripted keys do not see it to its end)
                if (_play && now - began > 40) break;
                if (_stillEvery > 0 && now >= nextStill) { nextStill += _stillEvery; _sampling = false; yield return Shot("bout-" + (stills++).ToString("00", CultureInfo.InvariantCulture)); _sampling = true; }
                if (live.Shown?.Status != null) _peakSidecarMb = Math.Max(_peakSidecarMb, live.Shown.Status.Rss);
                if (director.Hud != null)
                {
                    if (director.Hud.Bleeding[0] || director.Hud.Bleeding[1]) _bleedingSeen++;
                    if (duel.Battle && now >= nextMemory) Line("the sides standing: " + director.Hud.Sides[0] + " " + director.Hud.Standing[0] + "/" + director.Hud.Strength[0] + ", " + director.Hud.Sides[1] + " " + director.Hud.Standing[1] + "/" + director.Hud.Strength[1]);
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
            Line(string.Format(CultureInfo.InvariantCulture, "the fight's pace: {0} ticks sent, {1} frames of the fight in {2:F1} s (world time {3:F2} s: {4:F2}x real time), the feel's pace mean {5:F3}, proof lock {6} ({7} steps asked)",
                live.Sim.Ticks, status.Frames, Time.realtimeSinceStartupAsDouble - began, status.Time, status.Time / Math.Max(1e-6, Time.realtimeSinceStartupAsDouble - began), paceFrames > 0 ? paceSum / paceFrames : 1, live.ProofLock, live.ProofSteps));
            Line("script time by part, mean/worst ms: " + FrameCost.Summary());
            Line("played: " + live.Played + (live.Played ? " (fighter " + live.Pad.Player + ", scripted keys)" : "") + "; blood on: " + (director.BloodFx != null && director.BloodFx.On) + ", stains " + (director.BloodFx?.Player?.Blood.StainCount ?? -1) + "; icons heard " + live.Feel.IconList.Count);
            Hacs.Viewer.Showcase.Fx.LiveExtras extras = director.Extras;
            if (extras != null) Line(string.Format(CultureInfo.InvariantCulture, "small effects: sweat drops thrown {0}, blade glints drawn {1} (strongest {2:F2}), mists {3}, blades bloodied {4}, art gleams {5} and bursts {6}; bleeding bars seen {7}, icon plates lifted clear {8}, peril marks {9}, execution marks {10}, the fade's most {11:F2}",
                extras.SweatThrown, extras.GlintsSeen, extras.GlintBrightest, extras.MistsThrown, extras.BladeBloods, extras.Gleams, extras.Bursts, _bleedingSeen, _liftedSeen, _perilSeen, _executeSeen, _fadeMost));
            if (_play)
            {
                yield return Shot("5-played");
                LiveGame.Menu();
                yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 60, "back at the menu");
                yield return new WaitForSecondsRealtime(1.5f);
                Line("back at the menu: sidecars " + LiveSim.Running + ", node.exe processes " + NodeCount());
                if (LiveSim.Running != 0) throw new InvalidOperationException("the sidecar is not gone at the menu");
                yield break;
            }
            Line("banner: " + (live.Shown.Banner != null ? "'" + live.Shown.Banner.text + "'" : "none yet") + "; the status at the banner: world time " + status.Time.ToString("R", CultureInfo.InvariantCulture) + " s, hash " + status.HashText + ", frames " + status.Frames + ", winner " + status.Winner + " (" + status.How + "), sidecar RSS " + status.Rss.ToString("F0", CultureInfo.InvariantCulture) + " MB, round trip " + live.Sim.RoundTripMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");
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
            yield return Until(() => live.Failure != null || live.Shown.Status.Frames > duel.ProofStep, 90 + duel.ProofStep / (duel.Battle ? 4 : 20), "step " + duel.ProofStep + " of the bout");
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);
            Line("the bout has run " + live.Shown.Status.Frames + " frames; stopping it");

            // the recording: the bout stopped, its hashes on the way and the last
            live.Sim.StopBout();
            string recording = live.Sim.WaitRecording(15000);
            if (string.IsNullOrEmpty(recording)) throw new InvalidOperationException("no recording came with the stop");
            File.WriteAllText(Path.Combine(_dir, "recording.json"), recording);
            Line("the bout's recording: " + recording.Length + " characters, written to recording.json");
            Line("sidecars alive before the way back: " + LiveSim.Running + ", node.exe processes on the machine: " + NodeCount());

            // the way back
            LiveGame.Menu();
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 60, "back at the menu");
            yield return new WaitForSecondsRealtime(1.5f);
            bool gone;
            try { using Process p = Process.GetProcessById(pid); gone = p.HasExited; } catch (ArgumentException) { gone = true; } catch (InvalidOperationException) { gone = true; }
            Line("back at the menu: sidecars " + LiveSim.Running + ", the sidecar's process " + pid + (gone ? " gone" : " STILL ALIVE") + ", node.exe processes " + NodeCount());
            if (!gone || LiveSim.Running != 0) throw new InvalidOperationException("the sidecar is not gone at the menu");
            Memory("back at the menu");
            Line(string.Format(CultureInfo.InvariantCulture, "peak sidecar RSS (its own status) {0:F0} MB", _peakSidecarMb));
        }
    }
}
