using System;
using System.Collections.Generic;
using System.Threading;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 26, the live frame's tail) The viewer's own worker threads for its builds in play (the hand meshes): a few long-lived threads, below normal
    /// priority, instead of the thread pool, so they never take more cores than the machine has to spare. The main thread and the sim's worker
    /// (CSharpSim, one busy thread) each keep one: <see cref="Count"/> is the processor count less two, at least one, at most four. Long-lived threads also keep
    /// their builds' scratch warm (HandForm's kept vectors and rows): a new pool thread grew its own afresh. <see cref="Parallel"/> is the same cap for a
    /// Parallel.For the viewer runs while a battle may be live.
    /// </summary>
    public static class ViewerWorkers
    {
        /// <summary>
        /// (a bench's switch, <c>-hacsFrameAsBefore</c> on the command line) Round 26's frame work as it was: the hands on the thread pool, the
        /// blood run whole on the main thread, the sound packets read in the sim's pump. For before-and-after runs on one build.
        /// </summary>
        public static readonly bool AsBefore = Array.IndexOf(Environment.GetCommandLineArgs(), "-hacsFrameAsBefore") >= 0;

        /// <summary>The cores the viewer's builds may use at once: the processor count less the main thread and the sim's worker, from 1 to 4.</summary>
        public static readonly int Count = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 2));

        /// <summary>The same cap for a Parallel.For or ForEach.</summary>
        public static readonly System.Threading.Tasks.ParallelOptions Parallel = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Count };

        /// <summary>
        /// A frame's own split work (the blood's men, every frame of the record): the main thread and one more, so a frame's burst never takes
        /// the cores the sim's worker steps on (four took a few per cent off its steps).
        /// </summary>
        public static readonly System.Threading.Tasks.ParallelOptions InFrame = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Min(2, Count) };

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
                        _threads[i] = new Thread(Loop) { IsBackground = true, Name = "HACS viewer worker " + i, Priority = ThreadPriority.BelowNormal };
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
                try { next.work(next.state); }
                catch (Exception e) { UnityEngine.Debug.LogError("[viewer workers] " + e); }
            }
        }
    }
}
