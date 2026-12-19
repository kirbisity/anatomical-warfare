using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 34, the long frames with no script in them) What the engine did in a frame: the time of each of its profiler markers whose name says render,
    /// shader, pipeline state, upload, load or present work, read by ProfilerRecorder on every thread, so a frame's "rest" (FrameCost) is put down to a
    /// compile, an upload or a wait. Markers are readable in a development player or the editor (a release player has none, and says so). On with
    /// <c>-renderProbe</c>; FrameCost hands it each frame's time, PlayerProof writes its report. Diagnostic only: a few hundred recorders read each frame.
    /// </summary>
    public static class RenderProbe
    {
        public static readonly bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-renderProbe") >= 0;

        private static readonly string[] Words =
        {
            "Gfx", "Shader", "PSO", "Pipeline", "Texture", "Mesh", "Upload", "Present", "Wait", "Compile", "Program", "GraphicsState", "Load", "Integrate", "Async",
            "Material", "Variant", "Keyword", "Warmup", "GC.", "Render", "Camera", "Batch", "Cull", "Shadow", "Buffer", "Metal", "Graphics", "Submit", "Flush",
            // (round 36: the player loop's own systems, so a frame's main-thread time is split by system: scripts, rendering, present)
            "PlayerLoop", "Update.", "Initialization.", "FixedUpdate.", "Drawable", "Semaphore",
            "UIR", "UIElements", "TextCore", "Font", "Glyph", "Panel", "IMGUI", "WaitForJob", "Hacs.",
        };

        private const int Kept = 5, Shown = 24, Most = 1200;
        private static ProfilerRecorder[] _recorders;
        private static string[] _names;
        private static double[] _sum, _worst;
        private static int[] _worstAt;
        private static int _frames;
        private static readonly double[] KeptMs = new double[Kept];
        private static readonly int[] KeptAt = new int[Kept];
        private static readonly List<(string, double)>[] KeptTop = new List<(string, double)>[Kept];
        private static int _kept;
        private static readonly double[] Now = new double[Most];

        private static void Start()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var recorders = new List<ProfilerRecorder>();
            var names = new List<string>();
            foreach (ProfilerRecorderHandle h in handles)
            {
                if (recorders.Count >= Most) break;
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                // (counters and handle registers that read as times: not a frame's work)
                if (d.Name.StartsWith("GfxResource.", StringComparison.Ordinal) || d.Name == "WaitForCompleted" || d.Name.StartsWith("Profiler.", StringComparison.Ordinal)) continue;
                bool wanted = false;
                foreach (string w in Words) if (d.Name.IndexOf(w, StringComparison.Ordinal) >= 0) { wanted = true; break; }
                if (!wanted) continue;
                recorders.Add(ProfilerRecorder.StartNew(d.Category, d.Name, 1));
                names.Add(d.Name);
            }
            _recorders = recorders.ToArray();
            _names = names.ToArray();
            _sum = new double[_names.Length];
            _worst = new double[_names.Length];
            _worstAt = new int[_names.Length];
        }

        /// <summary>A frame ended (<paramref name="ms"/>, the <paramref name="frame"/>th FrameCost counted): its markers' times read and summed, and kept if it is among the longest.</summary>
        public static void Frame(double ms, int frame)
        {
            if (_recorders == null) Start();
            _frames++;
            Timing(frame);
            MostCalls(frame);
            for (int i = 0; i < _recorders.Length; i++)
            {
                double v = _recorders[i].Valid ? _recorders[i].LastValue / 1e6 : 0;
                Now[i] = v;
                _sum[i] += v;
                if (v > _worst[i]) { _worst[i] = v; _worstAt[i] = frame; }
            }
            int at = _kept < Kept ? _kept++ : -1;
            if (at < 0)
            {
                at = 0;
                for (int k = 1; k < Kept; k++) if (KeptMs[k] < KeptMs[at]) at = k;
                if (KeptMs[at] >= ms) return;
            }
            KeptMs[at] = ms;
            KeptAt[at] = frame;
            var top = new List<(string, double)>();
            for (int i = 0; i < _recorders.Length; i++) if (Now[i] >= 0.5) top.Add((_names[i], Now[i]));
            top.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            if (top.Count > Shown) top.RemoveRange(Shown, top.Count - Shown);
            KeptTop[at] = top;
        }

        // ---- (round 35) the engine's draw counters and the viewer's own calls by kind: at the warm frames and at the battle's frame with the most draw calls
        private static readonly string[] CounterNames = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Visible Skinned Meshes Count", "Shadow Casters Count", "Triangles Count", "Vertices Count", "Render Textures Count" };
        private static ProfilerRecorder[] _counters;
        private static long _mostCalls = -1;
        private static string _mostAt;
        /// <summary>The viewer whose calls are counted (BattleViewer sets it).</summary>
        public static BattleViewer Viewer;

        /// <summary>The last frame's counters and the viewer's calls (instances) by kind.</summary>
        public static string Counts(BattleViewer viewer)
        {
            if (_counters == null)
            {
                _counters = new ProfilerRecorder[CounterNames.Length];
                for (int i = 0; i < CounterNames.Length; i++) _counters[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, CounterNames[i], 1);
            }
            var s = new StringBuilder();
            for (int i = 0; i < CounterNames.Length; i++)
                s.Append(CounterNames[i].Replace(" Count", "").ToLowerInvariant()).Append(' ').Append(_counters[i].Valid ? _counters[i].LastValue.ToString(CultureInfo.InvariantCulture) : "n/a").Append(", ");
            if (viewer != null)
            {
                s.Append("the viewer's calls (instances): bodies ").Append(viewer.Bodies?.Calls).Append(" (").Append(viewer.Bodies?.Instances).Append(")");
                s.Append(", heads ").Append(viewer.Heads?.Calls).Append(" (").Append(viewer.Heads?.Instances).Append(")");
                s.Append(", helmets ").Append(viewer.Helmets?.Calls).Append(" (").Append(viewer.Helmets?.Instances).Append(")");
                s.Append(", figures ").Append(viewer.Figures?.Calls).Append(" (").Append(viewer.Figures?.Instances).Append(")");
                s.Append(" of which hands and feet ").Append(viewer.Figures?.HandsFeet?.Calls);
                s.Append(", horses ").Append(viewer.Horses?.Calls).Append(" (").Append(viewer.Horses?.Instances).Append(")");
                // (w4s, mac/crowdlooks: the heads' and the hands' and feet's calls by kind)
                if (viewer.Heads != null) s.Append("; ").Append(viewer.Heads.CallsSaid());
                if (viewer.Figures?.HandsFeet != null) s.Append("; ").Append(viewer.Figures.HandsFeet.CallsSaid());
            }
            return s.ToString();
        }

        private static void MostCalls(int frame)
        {
            if (_counters == null) Counts(null);
            long calls = _counters[0].Valid ? _counters[0].LastValue : 0;
            if (calls <= _mostCalls) return;
            _mostCalls = calls;
            _mostAt = "frame " + frame + ": " + Counts(Viewer);
        }

        /// <summary>The battle's frames begin (FrameCost.Reset): the load's are dropped.</summary>
        public static void Reset()
        {
            if (_recorders == null) return;
            _mostCalls = -1; _mostAt = null; _frames = 0; _kept = 0; _gpuKept = 0; _gpuSeen = 0; _gpuSum = 0;
            Array.Clear(_sum, 0, _sum.Length); Array.Clear(_worst, 0, _worst.Length);
        }

        // ---- the GPU's own time a frame (FrameTimingManager: a player built with frame timing stats on), the 8 longest
        private static readonly FrameTiming[] Timings = new FrameTiming[1];
        private static readonly double[] GpuMs = new double[8], GpuRender = new double[8], GpuMain = new double[8], GpuWait = new double[8];
        private static readonly int[] GpuAt = new int[8];
        private static int _gpuKept, _gpuSeen;
        private static double _gpuSum;

        private static void Timing(int frame)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, Timings) < 1) return;
            FrameTiming t = Timings[0];
            _gpuSeen++;
            double gpu = t.gpuFrameTime;
            _gpuSum += gpu;
            int at = _gpuKept < 8 ? _gpuKept++ : -1;
            if (at < 0)
            {
                at = 0;
                for (int k = 1; k < 8; k++) if (GpuMs[k] < GpuMs[at]) at = k;
                if (GpuMs[at] >= gpu) return;
            }
            GpuMs[at] = gpu; GpuRender[at] = t.cpuRenderThreadFrameTime; GpuMain[at] = t.cpuMainThreadFrameTime; GpuWait[at] = t.cpuMainThreadPresentWaitTime; GpuAt[at] = frame;
        }

        public static string Report()
        {
            var ic = CultureInfo.InvariantCulture;
            var s = new StringBuilder();
            s.Append("render probe (-renderProbe; ProfilerRecorder on ").Append(_names?.Length ?? 0).Append(" engine markers, every thread; a release player has none): the longest frames' markers over 0.5 ms (nested markers counted in each)");
            if (_recorders == null || _recorders.Length == 0) return s.Append(": no markers").ToString();
            var order = new int[_kept];
            for (int k = 0; k < _kept; k++) order[k] = k;
            Array.Sort(order, (a, b) => KeptMs[b].CompareTo(KeptMs[a]));
            foreach (int k in order)
            {
                s.AppendLine().Append("  ").Append(KeptMs[k].ToString("F1", ic)).Append(" ms, frame ").Append(KeptAt[k]).Append(':');
                foreach ((string name, double v) in KeptTop[k]) s.Append("  ").Append(name).Append(' ').Append(v.ToString("F1", ic));
            }
            s.AppendLine().Append("  the GPU's longest frames (FrameTimingManager, ").Append(_gpuSeen).Append(" read, mean ").Append((_gpuSum / Math.Max(1, _gpuSeen)).ToString("F1", ic)).Append(" ms; the frame they were read in, a few after their own): gpu | render thread | main thread | main's present wait, ms");
            for (int k = 0; k < _gpuKept; k++)
                s.AppendLine().Append("    ").Append(GpuMs[k].ToString("F1", ic).PadLeft(6)).Append(" | ").Append(GpuRender[k].ToString("F1", ic)).Append(" | ").Append(GpuMain[k].ToString("F1", ic))
                    .Append(" | ").Append(GpuWait[k].ToString("F1", ic)).Append("  read at frame ").Append(GpuAt[k]);
            s.AppendLine().Append("  the battle's frame with the most draw calls, ").Append(_mostAt ?? "none");
            s.AppendLine().Append("  each marker's worst frame against its mean (the 30 with the most over their mean):");
            var idx = new List<int>();
            for (int i = 0; i < _names.Length; i++) idx.Add(i);
            idx.Sort((a, b) => (_worst[b] - _sum[b] / Math.Max(1, _frames)).CompareTo(_worst[a] - _sum[a] / Math.Max(1, _frames)));
            for (int j = 0; j < Math.Min(30, idx.Count); j++)
            {
                int i = idx[j];
                s.AppendLine().Append("    ").Append(_worst[i].ToString("F1", ic).PadLeft(7)).Append(" ms at frame ").Append(_worstAt[i]).Append(", mean ")
                    .Append((_sum[i] / Math.Max(1, _frames)).ToString("F2", ic)).Append("  ").Append(_names[i]);
            }
            return s.ToString();
        }
    }
}
