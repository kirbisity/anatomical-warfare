using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 26, the live frame's tail) Where the main thread's slow frames go in the LIVE path (BigBattleProof <c>-slowProbe N</c>): Unity's profiler
    /// records the battle's frames once it is running (after <c>-slowProbeWait</c> s, 5), taken up and cleared every 200 frames so no frame falls out of
    /// the profiler's history. Each frame's main-thread time is charged to its marker paths (to <c>-slowProbeDepth</c>, 6), apart for the frames over
    /// 16.7 ms; and each frame is put in a bucket by the sim frames that arrived in it (<see cref="BattleViewer.ArrivedMarker"/>), to show whether a
    /// frame that takes in two or more of them does more work. Worker threads' busy time a frame is summed by thread name. Editor bench tool only.
    /// </summary>
    public static class SlowFrameProbe
    {
        private const float Slow = 16.7f;
        private static int Chunk = 200;
        // (-slowProbeRoots a,b: only the time under markers whose names hold one of these, by paths from them (a deep profile's call sites, kept cheap))
        private static string[] _roots;

        private static bool _on, _recording;
        private static int _want, _depth = 6, _taken;
        private static double _wait = 5, _readyAt = double.NaN;
        private static readonly List<float> Frames = new List<float>();
        private static readonly Dictionary<string, double> AllMs = new Dictionary<string, double>(), SlowMs = new Dictionary<string, double>();
        private static readonly Dictionary<string, double> Workers = new Dictionary<string, double>(), WorkersSlow = new Dictionary<string, double>();
        private static readonly Dictionary<int, List<float>> ByArrived = new Dictionary<int, List<float>>();
        private static int _slow;
        // (w4m) the longest frame taken: its time, its index among those taken, the realtime it was taken up at, and its marker paths
        // (w4o) the five longest, the first frame of each chunk taken up left out (the profiler's own clearing lands in it)
        private static readonly List<(float Ms, int At, Dictionary<string, double> Paths)> Worst = new List<(float, int, Dictionary<string, double>)>();

        /// <summary>Read the command line once (BigBattleProof.Run's editor, after the reload into play).</summary>
        public static void Configure()
        {
            string n = ShowcaseCapture.Argument("-slowProbe");
            _on = n != null;
            if (!_on) return;
            _want = int.Parse(n, CultureInfo.InvariantCulture);
            string d = ShowcaseCapture.Argument("-slowProbeDepth"), w = ShowcaseCapture.Argument("-slowProbeWait");
            if (d != null) _depth = int.Parse(d, CultureInfo.InvariantCulture);
            if (w != null) _wait = double.Parse(w, CultureInfo.InvariantCulture);
            string roots = ShowcaseCapture.Argument("-slowProbeRoots");
            if (roots != null) { _roots = roots.Split(','); Chunk = 40; }
        }

        public static bool On => _on;
        public static bool Done => _on && _taken >= _want;

        /// <summary>Each editor tick in play: start when the live battle is showing, take up full chunks, stop at the frames asked.</summary>
        public static void Tick()
        {
            if (!_on || Done) return;
            if (!_recording)
            {
                LiveWatch live = UnityEngine.Object.FindAnyObjectByType<LiveWatch>();
                if (live == null || live.Shown == null || live.Shown.Status == null || live.Shown.Status.Frames <= 0) return;
                if (double.IsNaN(_readyAt)) { _readyAt = Time.realtimeSinceStartupAsDouble + _wait; return; }
                if (Time.realtimeSinceStartupAsDouble < _readyAt) return;
                ProfilerDriver.ClearAllFrames();
                ProfilerDriver.profileEditor = false;
                Profiler.enableAllocationCallstacks = false;
                ProfilerDriver.enabled = true;
                Profiler.enabled = true;
                _recording = true;
                Debug.Log("[slowprobe] recording from frame " + Time.frameCount);
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-uiCensus") >= 0) Debug.Log(UiCensus());
                return;
            }
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (first < 0 || last - first < Chunk) return;
            TakeUp(first + 1, last - 1);
            ProfilerDriver.ClearAllFrames();
            if (Done) { Profiler.enabled = false; ProfilerDriver.enabled = false; _recording = false; Debug.Log(Report()); }
        }

        /// <summary>The battle ended before the frames asked: what was taken.</summary>
        public static void Finish()
        {
            if (!_on || !_recording) return;
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (first >= 0 && last - 1 > first) TakeUp(first + 1, last - 1);
            Profiler.enabled = false;
            ProfilerDriver.enabled = false;
            _recording = false;
            Debug.Log(Report());
        }

        private static void TakeUp(int from, int to)
        {
            for (int f = from; f <= to && _taken < _want; f++)
            {
                float frameMs = 0;
                int arrived = -1;
                var paths = new Dictionary<string, double>();
                var busy = new Dictionary<string, double>();
                for (int t = 0; t < 256; t++)
                {
                    using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, t, HierarchyFrameDataView.ViewModes.Default, HierarchyFrameDataView.columnTotalTime, false);
                    if (view == null || !view.valid) break;
                    if (t == 0)
                    {
                        frameMs = view.frameTimeMs;
                        Walk(view, view.GetRootItemID(), "", paths, 0, ref arrived, _roots == null);
                    }
                    else
                    {
                        double ms = 0;
                        var top = new List<int>();
                        view.GetItemChildren(view.GetRootItemID(), top);
                        foreach (int item in top)
                        {
                            string name = view.GetItemName(item);
                            if (name.StartsWith("Idle", StringComparison.Ordinal) || name.StartsWith("Semaphore.Wait", StringComparison.Ordinal)) continue;
                            ms += view.GetItemColumnDataAsDouble(item, HierarchyFrameDataView.columnTotalTime);
                        }
                        if (ms > 0) Add(busy, view.threadGroupName + "/" + view.threadName, ms);
                    }
                }
                if (frameMs <= 0) continue;
                _taken++;
                Frames.Add(frameMs);
                if (f != from)
                {
                    Worst.Add((frameMs, _taken, paths));
                    Worst.Sort((a, b) => b.Ms.CompareTo(a.Ms));
                    if (Worst.Count > 5) Worst.RemoveAt(5);
                }
                bool slow = frameMs > Slow;
                if (slow) _slow++;
                foreach (var kv in paths) { Add(AllMs, kv.Key, kv.Value); if (slow) Add(SlowMs, kv.Key, kv.Value); }
                foreach (var kv in busy) { Add(Workers, kv.Key, kv.Value); if (slow) Add(WorkersSlow, kv.Key, kv.Value); }
                int bucket = arrived < 0 ? -1 : Math.Min(arrived, 4);
                if (!ByArrived.TryGetValue(bucket, out List<float> list)) ByArrived[bucket] = list = new List<float>();
                list.Add(frameMs);
            }
        }

        private static void Walk(HierarchyFrameDataView view, int id, string path, Dictionary<string, double> into, int level, ref int arrived, bool inside)
        {
            if (level >= (inside ? _depth : 8)) return;
            var children = new List<int>();
            view.GetItemChildren(id, children);
            foreach (int child in children)
            {
                string name = view.GetItemName(child);
                // (BattleViewer's empty marker of the sim frames that arrived since its last frame: the frame's bucket, not a cost)
                if (name.StartsWith(BattleViewer.ArrivedMarker, StringComparison.Ordinal))
                {
                    int.TryParse(name.Substring(BattleViewer.ArrivedMarker.Length).TrimEnd('+'), NumberStyles.Integer, CultureInfo.InvariantCulture, out arrived);
                    continue;
                }
                bool under = inside, starts = false;
                if (!under && _roots != null) foreach (string root in _roots) if (name.Contains(root)) { under = starts = true; break; }
                if (!under) { Walk(view, child, path, into, level + 1, ref arrived, false); continue; }
                string here = starts || path.Length == 0 ? name : path + " > " + name;
                Add(into, here, view.GetItemColumnDataAsDouble(child, HierarchyFrameDataView.columnTotalTime));
                Walk(view, child, here, into, starts ? 1 : level + 1, ref arrived, true);
            }
        }

        private static void Add(Dictionary<string, double> d, string key, double ms) { d.TryGetValue(key, out double was); d[key] = was + ms; }

        private static string P(List<float> sorted, double q) => sorted.Count == 0 ? "n/a" : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))].ToString("F1", CultureInfo.InvariantCulture);

        /// <summary>
        /// (round 31, -uiCensus) The UI Toolkit documents in the scene at the battle: each one's object and component on or off, its panel settings and
        /// sort order, its root's display and visibility, and the elements under it (all, shown, text elements).
        /// </summary>
        public static string UiCensus()
        {
            var s = new StringBuilder("[uicensus] UI documents during the battle (frame " + Time.frameCount + ")\n");
            foreach (var doc in UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                int all = 0, shown = 0, texts = 0;
                if (root != null) Count(root, true, ref all, ref shown, ref texts);
                s.Append("  ").Append(doc.gameObject.name).Append(" (scene ").Append(doc.gameObject.scene.name).Append("): object ").Append(doc.gameObject.activeInHierarchy ? "on" : "off")
                    .Append(", component ").Append(doc.enabled ? "on" : "off").Append(", panel settings ").Append(doc.panelSettings != null ? doc.panelSettings.name : "none")
                    .Append(", sort ").Append(doc.sortingOrder.ToString(CultureInfo.InvariantCulture)).Append(", in a panel ").Append(root?.panel != null ? "yes" : "no")
                    .Append(", root display ").Append(root != null ? root.resolvedStyle.display.ToString() : "-").Append(", visibility ").Append(root != null ? root.resolvedStyle.visibility.ToString() : "-")
                    .Append("; elements ").Append(all).Append(", shown ").Append(shown).Append(", text ").Append(texts).Append('\n');
            }
            foreach (var settings in Resources.FindObjectsOfTypeAll<UnityEngine.UIElements.PanelSettings>())
                s.Append("  panel settings ").Append(settings.name).Append(": scale mode ").Append(settings.scaleMode).Append(", target texture ").Append(settings.targetTexture != null ? settings.targetTexture.name : "none").Append('\n');
            return s.ToString();
        }

        private static void Count(UnityEngine.UIElements.VisualElement e, bool shownAbove, ref int all, ref int shown, ref int texts)
        {
            all++;
            bool here = shownAbove && e.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None;
            if (here) shown++;
            if (e is UnityEngine.UIElements.TextElement) texts++;
            for (int i = 0; i < e.hierarchy.childCount; i++) Count(e.hierarchy[i], here, ref all, ref shown, ref texts);
        }

        public static string Report()
        {
            var s = new StringBuilder();
            var sorted = new List<float>(Frames);
            sorted.Sort();
            int n = Math.Max(1, Frames.Count), slow = Math.Max(1, _slow);
            s.Append("[slowprobe] ").Append(Frames.Count).Append(" frames profiled (main thread's frame time, profiler on): p50 ").Append(P(sorted, 0.5)).Append(" ms, p95 ").Append(P(sorted, 0.95))
                .Append(", p99 ").Append(P(sorted, 0.99)).Append("; ").Append(_slow).Append(" over 16.7 ms\n");
            foreach (var w in Worst)
            {
                s.Append("  a longest frame: ").Append(w.Ms.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms, the ").Append(w.At).Append("th taken; its marker paths over 2 ms:\n");
                foreach (var kv in w.Paths.Where(kv => kv.Value >= 2).OrderByDescending(kv => kv.Value).Take(40))
                    s.Append("    ").Append(kv.Value.ToString("F2", CultureInfo.InvariantCulture).PadLeft(8)).Append("  ").Append(kv.Key).Append('\n');
            }
            s.Append("  by sim frames arrived in the frame (BattleViewer's marker; -1: none seen): frames, mean ms, p95 ms\n");
            foreach (var kv in ByArrived.OrderBy(kv => kv.Key))
            {
                var l = new List<float>(kv.Value);
                l.Sort();
                s.Append("    ").Append(kv.Key == 4 ? "4+" : kv.Key.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(l.Count).Append(", ")
                    .Append(l.Average().ToString("F2", CultureInfo.InvariantCulture)).Append(", ").Append(P(l, 0.95)).Append('\n');
            }
            s.Append("  main thread by marker path: mean ms a frame in all frames | in the slow frames | the slow frames' excess (most first)\n");
            foreach (var kv in AllMs.Select(kv => (key: kv.Key, all: kv.Value / n, slowMean: (SlowMs.TryGetValue(kv.Key, out double v) ? v : 0) / slow))
                         .OrderByDescending(x => x.slowMean - x.all).Take(45))
                s.Append("    ").Append(kv.all.ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append(" | ").Append(kv.slowMean.ToString("F2", CultureInfo.InvariantCulture).PadLeft(7))
                    .Append(" | ").Append((kv.slowMean - kv.all).ToString("+0.00;-0.00", CultureInfo.InvariantCulture).PadLeft(7)).Append("  ").Append(kv.key).Append('\n');
            s.Append("  main thread by marker path, the most time in all frames\n");
            foreach (var kv in AllMs.OrderByDescending(kv => kv.Value).Take(30))
                s.Append("    ").Append((kv.Value / n).ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append("  ").Append(kv.Key).Append('\n');
            s.Append("  the live watch (the hub's: packets applied, tick sent), its paths: mean ms in all frames | in the slow frames\n");
            foreach (var kv in AllMs.Where(kv => kv.Key.Contains("LiveWatch")).OrderByDescending(kv => kv.Value).Take(30))
                s.Append("    ").Append((kv.Value / n).ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append(" | ")
                    .Append(((SlowMs.TryGetValue(kv.Key, out double v) ? v : 0) / slow).ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append("  ").Append(kv.Key).Append('\n');
            s.Append("  other threads' busy ms a frame (all | slow frames)\n");
            foreach (var kv in Workers.OrderByDescending(kv => kv.Value).Take(20))
                s.Append("    ").Append((kv.Value / n).ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append(" | ")
                    .Append(((WorkersSlow.TryGetValue(kv.Key, out double v) ? v : 0) / slow).ToString("F2", CultureInfo.InvariantCulture).PadLeft(7)).Append("  ").Append(kv.Key).Append('\n');
            return s.ToString();
        }
    }
}
