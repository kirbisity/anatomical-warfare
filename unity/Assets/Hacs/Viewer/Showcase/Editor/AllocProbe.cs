using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 24, the per-frame garbage) Where a frame's managed allocations come from: Unity's profiler records some frames with allocation call stacks
    /// (editor profiling), then each GC.Alloc sample is charged to its thread, to the profiler markers above it, and to its managed call site (the first
    /// frames of its stack). FxBench -allocProbe N: N steady frames recorded. Editor bench tool only; nothing in play.
    /// </summary>
    public static class AllocProbe
    {
        public static bool Recording { get; private set; }

        public static void Start()
        {
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = true;
            Profiler.enableAllocationCallstacks = true;
            ProfilerDriver.enabled = true;
            Profiler.enabled = true;
            Recording = true;
        }

        public static void Stop()
        {
            Profiler.enabled = false;
            ProfilerDriver.enabled = false;
            Recording = false;
        }

        private sealed class Tally { public double Bytes; public long Count; }

        private static void Add(Dictionary<string, Tally> d, string key, double bytes, long count)
        {
            if (!d.TryGetValue(key, out Tally t)) d[key] = t = new Tally();
            t.Bytes += bytes; t.Count += count;
        }

        /// <summary>The recorded frames' allocations: by thread, by marker path, by call site (bytes a frame), the most first.</summary>
        public static string Report(int top = 40, int depth = 6)
        {
            var byThread = new Dictionary<string, Tally>();
            var byPath = new Dictionary<string, Tally>();
            var bySite = new Dictionary<string, Tally>();
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex, frames = 0;
            // (the first frame recorded may be partial)
            for (int f = first + 1; f <= last; f++)
            {
                frames++;
                for (int t = 0; t < 256; t++)
                {
                    using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, t, HierarchyFrameDataView.ViewModes.Default, HierarchyFrameDataView.columnGcMemory, false);
                    if (view == null || !view.valid) break;
                    string thread = view.threadGroupName + "/" + view.threadName;
                    Walk(view, view.GetRootItemID(), "", thread, byThread, byPath, bySite, depth);
                }
            }
            frames = Math.Max(1, frames);
            var s = new StringBuilder();
            s.Append("[alloc] ").Append(frames).Append(" frames recorded; bytes a frame (allocations a frame)\n");
            Section(s, "by thread", byThread, frames, top);
            Section(s, "by marker path", byPath, frames, top);
            Section(s, "by call site (innermost managed frames first)", bySite, frames, top);
            return s.ToString();
        }

        private static void Section(StringBuilder s, string title, Dictionary<string, Tally> d, int frames, int top)
        {
            double all = d.Values.Sum(v => v.Bytes);
            s.Append("  ").Append(title).Append(": ").Append((all / frames).ToString("0")).Append(" B a frame in all\n");
            foreach (var kv in d.OrderByDescending(kv => kv.Value.Bytes).Take(top))
                s.Append("    ").Append((kv.Value.Bytes / frames).ToString("0").PadLeft(9)).Append(" B  ").Append((kv.Value.Count / (double)frames).ToString("0.0").PadLeft(7)).Append("  ").Append(kv.Key).Append('\n');
        }

        private static void Walk(HierarchyFrameDataView view, int id, string path, string thread, Dictionary<string, Tally> byThread, Dictionary<string, Tally> byPath,
            Dictionary<string, Tally> bySite, int depth)
        {
            var children = new List<int>();
            view.GetItemChildren(id, children);
            foreach (int child in children)
            {
                string name = view.GetItemName(child);
                if (name == "GC.Alloc")
                {
                    double bytes = view.GetItemColumnDataAsDouble(child, HierarchyFrameDataView.columnGcMemory);
                    int samples = Math.Max(1, view.GetItemMergedSamplesCount(child));
                    Add(byThread, thread, bytes, samples);
                    Add(byPath, thread + " | " + path, bytes, samples);
                    var stack = new List<ulong>();
                    for (int k = 0; k < samples; k++)
                    {
                        stack.Clear();
                        view.GetItemMergedSampleCallstack(child, k, stack);
                        Add(bySite, Site(view, stack, depth), bytes / samples, 1);
                    }
                    continue;
                }
                Walk(view, child, path.Length == 0 ? name : path + " > " + name, thread, byThread, byPath, bySite, depth);
            }
        }

        private static string Site(HierarchyFrameDataView view, List<ulong> stack, int depth)
        {
            if (stack.Count == 0) return "(no managed stack)";
            var s = new StringBuilder();
            int shown = 0;
            foreach (ulong address in stack)
            {
                FrameDataView.MethodInfo m = view.ResolveMethodInfo(address);
                if (string.IsNullOrEmpty(m.methodName)) continue;
                if (shown > 0) s.Append(" <- ");
                s.Append(m.methodName);
                if (!string.IsNullOrEmpty(m.sourceFileName) && m.sourceFileLine > 0)
                    s.Append(" (").Append(System.IO.Path.GetFileName(m.sourceFileName)).Append(':').Append(m.sourceFileLine).Append(')');
                if (++shown >= depth) break;
            }
            return shown == 0 ? "(unresolved)" : s.ToString();
        }
    }
}
