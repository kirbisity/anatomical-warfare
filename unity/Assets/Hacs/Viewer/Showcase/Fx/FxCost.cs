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
        private const int Most = 96;
        private static readonly string[] Names = new string[Most];
        private static readonly long[] Now = new long[Most], Sum = new long[Most], Worst = new long[Most];
        // (round 7: the frames a lap allocated more than OverBytes in; the heap's size moves in 4 KB steps, so a lap's single frame reads 0 or 4096 and up)
        public const long OverBytes = 1024;
        private static readonly int[] Over = new int[Most];
        private static int _count, _frames, _gcAt;
        /// <summary>Frames left out of the bytes (and times) since <see cref="Reset"/>: a collection ran in them.</summary>
        public static int Collected { get; private set; }
        private static long _last, _lastTicks;
        // (round 8: each name's time too, for the parts FrameCost has no room for (BattleViewer.Lapped's))
        private static readonly long[] TicksNow = new long[Most], TicksSum = new long[Most], TicksWorst = new long[Most];
        private static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();

        public static void Begin()
        {
            if (!On) return;
            // (round 24: a frame a collection ran in is left out of the bytes: the heap's used size fell in it, and a lap read a loss, not its allocations)
            int gc = GC.CollectionCount(0);
            bool collected = gc != _gcAt;
            _gcAt = gc;
            if (collected) Collected++;
            for (int i = 0; i < _count; i++)
            {
                if (collected) { Now[i] = 0; TicksNow[i] = 0; }
                Sum[i] += Now[i]; if (Now[i] > Worst[i]) Worst[i] = Now[i]; if (Now[i] > OverBytes) Over[i]++; Now[i] = 0;
                TicksSum[i] += TicksNow[i]; if (TicksNow[i] > TicksWorst[i]) TicksWorst[i] = TicksNow[i]; TicksNow[i] = 0;
            }
            if (!collected) _frames++;
            _last = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            _lastTicks = Watch.ElapsedTicks;
        }

        public static void Lap(string name)
        {
            FrameCost.Lap(name);
            Bytes(name);
        }

        /// <summary>Round 7: <see cref="Lap"/>'s bytes (and, round 8, its time) without FrameCost's lap (inside the render callbacks, and BattleViewer's parts,
        /// where FrameCost has no room).</summary>
        /// <summary>Whether a name came after the table was full (its cost went uncounted: the summaries say so).</summary>
        public static bool Dropped { get; private set; }

        public static void Bytes(string name)
        {
            FrameBytes.Mark(name);
            if (!On) return;
            long t = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(), ticks = Watch.ElapsedTicks;
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name || Names[i] == name) { at = i; break; }
            if (at < 0) { if (_count == Most) { Dropped = true; _last = t; _lastTicks = ticks; return; } at = _count++; Names[at] = name; }
            Now[at] += t - _last;
            _last = t;
            TicksNow[at] += ticks - _lastTicks;
            _lastTicks = ticks;
        }

        /// <summary>Round 8: the names starting <paramref name="prefix"/>, in the order first seen: ms a frame (mean/worst) and KB (mean/worst, frames over 1 KB).</summary>
        public static string Parts(string prefix)
        {
            var s = new StringBuilder();
            double ms = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            for (int i = 0; i < _count; i++)
            {
                if (!Names[i].StartsWith(prefix, StringComparison.Ordinal)) continue;
                s.Append(Names[i].Substring(prefix.Length)).Append(' ')
                 .Append((TicksSum[i] * ms / Math.Max(1, _frames)).ToString("0.00")).Append('/').Append((TicksWorst[i] * ms).ToString("0.0")).Append(" ms ")
                 .Append((Sum[i] / Math.Max(1, _frames) / 1024.0).ToString("0.0")).Append('/').Append((Worst[i] / 1024.0).ToString("0")).Append(" KB (").Append(Over[i]).Append(" over 1 KB)  ");
            }
            if (Dropped) s.Append("(and parts past the table's ").Append(Most).Append(" names, not counted)");
            return s.Length == 0 ? "none" : s.ToString();
        }

        public static void Skip()
        {
            FrameCost.Skip();
            if (On) { _last = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); _lastTicks = Watch.ElapsedTicks; }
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

        public static void Reset() { for (int i = 0; i < Most; i++) { Now[i] = 0; Sum[i] = 0; Worst[i] = 0; Over[i] = 0; TicksNow[i] = 0; TicksSum[i] = 0; TicksWorst[i] = 0; } _frames = 0; Collected = 0; _gcAt = GC.CollectionCount(0); }
    }
}
