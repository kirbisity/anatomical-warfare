using System;
using System.Text;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Lane 5, round 4: the showcase's laps (<see cref="FrameCost"/>) and the managed bytes each one allocates on the main thread
    /// (the Mono heap's used size, <see cref="UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong"/>: it grows by what is allocated between collections; Mono's GC.GetAllocatedBytesForCurrentThread reads 0). <see cref="Lap"/> always takes FrameCost's lap; the bytes
    /// only while <see cref="On"/> (FxBench). The first lap of a frame also carries what ran before the showcase's work (the viewer's frames).
    /// </summary>
    public static class FxCost
    {
        public static bool On;
        private const int Most = 24;
        private static readonly string[] Names = new string[Most];
        private static readonly long[] Now = new long[Most], Sum = new long[Most], Worst = new long[Most];
        // (round 7: the frames a lap allocated more than OverBytes in; the heap's size moves in 4 KB steps, so a lap's single frame reads 0 or 4096 and up)
        public const long OverBytes = 1024;
        private static readonly int[] Over = new int[Most];
        private static int _count, _frames;
        private static long _last;

        public static void Begin()
        {
            if (!On) return;
            for (int i = 0; i < _count; i++) { Sum[i] += Now[i]; if (Now[i] > Worst[i]) Worst[i] = Now[i]; if (Now[i] > OverBytes) Over[i]++; Now[i] = 0; }
            _frames++;
            _last = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        }

        public static void Lap(string name)
        {
            FrameCost.Lap(name);
            if (!On) return;
            long t = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name || Names[i] == name) { at = i; break; }
            if (at < 0) { if (_count == Most) { _last = t; return; } at = _count++; Names[at] = name; }
            Now[at] += t - _last;
            _last = t;
        }

        /// <summary>Round 7: <see cref="Lap"/>'s bytes without a timing lap (inside the render callbacks, where FrameCost's laps do not belong).</summary>
        public static void Bytes(string name)
        {
            if (!On) return;
            long t = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name || Names[i] == name) { at = i; break; }
            if (at < 0) { if (_count == Most) { _last = t; return; } at = _count++; Names[at] = name; }
            Now[at] += t - _last;
            _last = t;
        }

        public static void Skip()
        {
            FrameCost.Skip();
            if (On) _last = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        }

        /// <summary>Each lap's bytes a frame, mean and worst, and in how many frames it allocated over <see cref="OverBytes"/>, since <see cref="Reset"/>;
        /// only laps that allocated, the most a frame first.</summary>
        public static string Summary()
        {
            var order = new int[_count];
            for (int i = 0; i < _count; i++) order[i] = i;
            Array.Sort(order, (a, b) => Sum[b].CompareTo(Sum[a]));
            var s = new StringBuilder();
            foreach (int i in order)
                if (Worst[i] > 0 || Sum[i] > 0) s.Append(Names[i]).Append(' ').Append(Sum[i] / Math.Max(1, _frames)).Append('/').Append(Worst[i]).Append(" B (").Append(Over[i]).Append(" over 1 KB)  ");
            return s.Length == 0 ? "none" : s.ToString();
        }

        public static void Reset() { for (int i = 0; i < Most; i++) { Now[i] = 0; Sum[i] = 0; Worst[i] = 0; Over[i] = 0; } _frames = 0; }
    }
}
