using System;
using System.Text;
using System.Threading;

namespace Hacs.Viewer
{
    /// <summary>
    /// What each part of a live frame allocates on the main thread, in any build (<c>-hacsFrameBytes</c>, read by the proof's battle.txt). The marks are
    /// <see cref="FrameCost"/>'s laps and parts. Where the runtime counts a thread's own allocations they are the measure; where it does not (Boehm's
    /// collector, the player's), it is the managed heap's used size, which every thread moves: a stretch in which the sim's worker or a viewer's worker
    /// ran (<see cref="Enter"/>, <see cref="Leave"/>), or a collection, is left out, and the mean is over the stretches kept.
    /// </summary>
    public static class FrameBytes
    {
        public static readonly bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFrameBytes") >= 0;
        private const int Most = 64;
        private static readonly string[] Names = new string[Most];
        private static readonly long[] Sum = new long[Most], Worst = new long[Most];
        private static readonly int[] Kept = new int[Most], Seen = new int[Most];
        private static int _count, _others, _entered, _enteredAt, _gcAt, _frames;
        private static long _last;
        private static bool _alone, _own, _asked;

        /// <summary>Another thread's work that may allocate begins and ends.</summary>
        public static void Enter() { if (On) { Interlocked.Increment(ref _entered); Interlocked.Increment(ref _others); } }
        public static void Leave() { if (On) Interlocked.Decrement(ref _others); }

        private static long Used()
        {
            if (!_asked)
            {
                _asked = true;
                long a = GC.GetAllocatedBytesForCurrentThread();
                var probe = new byte[100000];
                _own = GC.GetAllocatedBytesForCurrentThread() - a >= probe.Length;
            }
            return _own ? GC.GetAllocatedBytesForCurrentThread() : UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        }

        /// <summary>What was allocated since the last mark goes to <paramref name="name"/>.</summary>
        public static void Mark(string name)
        {
            if (!On) return;
            long used = Used();
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name || Names[i] == name) { at = i; break; }
            if (at < 0 && _count < Most) { at = _count++; Names[at] = name; }
            int entered = Volatile.Read(ref _entered), gc = GC.CollectionCount(0);
            bool alone = Volatile.Read(ref _others) == 0;
            if (at >= 0)
            {
                Seen[at]++;
                if (_own || (_alone && alone && entered == _enteredAt && gc == _gcAt))
                {
                    long bytes = Math.Max(0, used - _last);
                    Kept[at]++;
                    Sum[at] += bytes;
                    if (bytes > Worst[at]) Worst[at] = bytes;
                }
            }
            _alone = alone;
            _enteredAt = entered;
            _gcAt = gc;
            _last = used;
        }

        /// <summary>A frame begins: what came since the last mark (the render, the panels, the scripts with no mark) is the rest's.</summary>
        public static void Begin()
        {
            if (!On) return;
            Mark("the rest (render, panels, other scripts)");
            _frames++;
        }

        public static void Reset()
        {
            for (int i = 0; i < Most; i++) { Sum[i] = 0; Worst[i] = 0; Kept[i] = 0; Seen[i] = 0; }
            _frames = 0;
        }

        /// <summary>Each part's bytes a frame, the most first.</summary>
        public static string Summary()
        {
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var order = new int[_count];
            var mean = new double[_count];
            double all = 0;
            for (int i = 0; i < _count; i++) { order[i] = i; mean[i] = Kept[i] == 0 ? 0 : Sum[i] / (double)Kept[i] * Seen[i] / Math.Max(1, _frames); all += mean[i]; }
            Array.Sort(order, (a, b) => mean[b].CompareTo(mean[a]));
            var s = new StringBuilder("main thread bytes a frame (").Append(_own ? "the thread's own allocations" : "the heap's growth where no worker ran").Append("): ").Append((all / 1024).ToString("F1", ic)).Append(" KB in all over ").Append(_frames).Append(" frames");
            foreach (int i in order)
                s.Append("\n  ").Append(Names[i]).Append(": ").Append((mean[i] / 1024).ToString("F2", ic)).Append(" KB a frame, worst ").Append((Worst[i] / 1024.0).ToString("F0", ic)).Append(" KB, ").Append(Kept[i]).Append(" of ").Append(Seen[i]).Append(" kept");
            return s.ToString();
        }
    }
}
