using System;
using System.Collections.Generic;
using System.Threading;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 26, the live frame's tail) The viewer's own worker threads for its builds in play (the hand meshes): a few long-lived threads, below normal
    /// priority, instead of the thread pool, so they never take more cores than the machine has to spare. The main thread and the sim's worker
    /// (CSharpSim, one busy thread) each keep one: <see cref="Count"/> is the processor count less two, at least one, at most two (round 28: the hub's 24-core laptop ran best with two). Long-lived threads also keep
    /// their builds' scratch warm (HandForm's kept vectors and rows): a new pool thread grew its own afresh. <see cref="Parallel"/> is the same cap for a
    /// Parallel.For the viewer runs while a battle may be live.
    /// </summary>
    public static class ViewerWorkers
    {
        /// <summary>
        /// (a bench's switch, <c>-hacsFrameAsBefore</c> on the command line) Round 26's frame work as it was: the hands on the thread pool, the
        /// blood run whole on the main thread, the sound packets read in the sim's pump. For before-and-after runs on one build.
        /// </summary>
        public static readonly bool AsBefore = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFrameAsBefore") >= 0;

        /// <summary>
        /// (round 30) A live battle's blood: the next frame's men made ahead on the workers between draws (BloodPlayer.RunLive), unless
        /// <c>-noBloodAhead</c> is on the command line (round 26's one frame a draw on the main thread, for before-and-after runs).
        /// </summary>
        public static readonly bool BloodAhead = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-noBloodAhead") < 0;

        /// <summary>
        /// (round 30) The workers a live frame's blood is made ahead on: one (it has a whole draw to be done in; two at once took the sim's worker's
        /// core on a quiet Mac), or <c>-bloodAheadWorkers N</c> (1 to 16). The main thread takes what is left when it must wait.
        /// </summary>
        public static readonly int BloodAheadWorkers = Argument("-bloodAheadWorkers", 1, 16) ?? 1;

        /// <summary>The cores the viewer's builds may use at once: the processor count less the main thread and the sim's worker, from 1 to 2.</summary>
        /// (round 27: <c>-viewerWorkers N</c> on the command line sets it, from 1 to 16, for trying counts on a machine without a rebuild)
        public static readonly int Count = Argument("-viewerWorkers", 1, 16) ?? Math.Max(1, Math.Min(2, Environment.ProcessorCount - 2));

        /// <summary>
        /// (round 27) The threads a frame's blood step splits its men over, the main thread among them (1: all on the main thread): two, or
        /// <c>-bloodThreads N</c> (1 to 16) on the command line.
        /// </summary>
        public static readonly int BloodThreads = Argument("-bloodThreads", 1, 16) ?? Math.Min(2, Count);

        /// <summary>A whole-number command-line value after <paramref name="name"/>, clamped; null when not given or not a number.</summary>
        private static int? Argument(string name, int least, int most)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            if (at < 0 || at + 1 >= args.Length || !int.TryParse(args[at + 1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n)) return null;
            return Math.Max(least, Math.Min(most, n));
        }

        /// <summary>(round 27) The workers' priority: below normal, or <c>-viewerWorkerPriority normal|below</c> on the command line.</summary>
        public static readonly ThreadPriority Priority = PriorityAsked();

        private static ThreadPriority PriorityAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-viewerWorkerPriority");
            return at >= 0 && at + 1 < args.Length && string.Equals(args[at + 1], "normal", StringComparison.OrdinalIgnoreCase) ? ThreadPriority.Normal : ThreadPriority.BelowNormal;
        }

        /// <summary>The counts in force and what the machine reports, for the log at a battle's open.</summary>
        public static string Describe() => "[viewer workers] " + Count + " viewer worker(s), " + BloodThreads + " blood thread(s), priority " + Priority + (BloodAhead ? ", blood made ahead on " + BloodAheadWorkers : ", blood on the main thread") + "; Environment.ProcessorCount "
            + Environment.ProcessorCount + ", SystemInfo.processorCount " + UnityEngine.SystemInfo.processorCount + (AsBefore ? "; -hacsFrameAsBefore" : "");

        /// <summary>The same cap for a Parallel.For or ForEach.</summary>
        public static readonly System.Threading.Tasks.ParallelOptions Parallel = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Count };

        /// <summary>
        /// A frame's own split work (the blood's men, every frame of the record): the main thread and one more, so a frame's burst never takes
        /// the cores the sim's worker steps on (four took a few per cent off its steps).
        /// </summary>
        public static readonly System.Threading.Tasks.ParallelOptions InFrame = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = BloodThreads };

        private static readonly Queue<(WaitCallback work, object state)> Waiting = new Queue<(WaitCallback, object)>();
        private static Thread[] _threads;

        /// <summary>Work queued for the next free viewer worker (first come, first served).</summary>
        public static void Queue(WaitCallback work, object state)
        {
            if (AsBefore) { ThreadPool.QueueUserWorkItem(work, state); return; }
            lock (Waiting)
            {
                if (_threads == null)
                {
                    _threads = new Thread[Count];
                    for (int i = 0; i < Count; i++)
                    {
                        _threads[i] = new Thread(Loop) { IsBackground = true, Name = "HACS viewer worker " + i, Priority = Priority };
                        _threads[i].Start();
                    }
                }
                Waiting.Enqueue((work, state));
                Monitor.Pulse(Waiting);
            }
        }

        private static void Loop()
        {
            // (seen by the profiler as their own threads: SlowFrameProbe's other threads' busy time)
            UnityEngine.Profiling.Profiler.BeginThreadProfiling("HACS", Thread.CurrentThread.Name);
            while (true)
            {
                (WaitCallback work, object state) next;
                lock (Waiting)
                {
                    while (Waiting.Count == 0) Monitor.Wait(Waiting);
                    next = Waiting.Dequeue();
                }
                FrameBytes.Enter();
                try { next.work(next.state); }
                catch (Exception e) { UnityEngine.Debug.LogError("[viewer workers] " + e); }
                finally { FrameBytes.Leave(); }
            }
        }
    }
}
