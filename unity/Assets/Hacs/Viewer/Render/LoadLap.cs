using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// Lane 5, the load split: the viewer's load path timed by part (a fight's open: the place, the bodies, heads, hands and feet, machines, horses, the
    /// showcase's own stands and effects, and the first frames' late builds). Each part's wall time is summed by name; a name with a ": " in it is a piece
    /// of the part before the colon (inside its time, not added to it). Stopwatch laps only, a few dozen a fight: always on, nothing a frame.
    /// </summary>
    public static class LoadLap
    {
        private static readonly Dictionary<string, double> Ms = new Dictionary<string, double>();
        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        private static readonly List<string> Order = new List<string>();
        private static readonly double TickMs = 1000.0 / Stopwatch.Frequency;

        /// <summary>The men of the fight last opened (for the per-man costs).</summary>
        public static int Men;

        public static long Now => Stopwatch.GetTimestamp();
        public static double MsSince(long lap) => (Stopwatch.GetTimestamp() - lap) * TickMs;

        /// <summary>Add the time since <paramref name="since"/> to <paramref name="name"/>; returns now, the next lap's start.</summary>
        public static long Add(string name, long since)
        {
            long now = Stopwatch.GetTimestamp();
            AddMs(name, (now - since) * TickMs);
            return now;
        }

        /// <summary>(round 22, the Mono heap) True (a bench's -census): each lap also adds the managed heap's growth over it (Mono's used size, live and
        /// garbage not yet collected), shown in the summary; off in play.</summary>
        public static bool MemoryOn;
        private static readonly Dictionary<string, long> Grew = new Dictionary<string, long>();
        private static long _heapAt;

        private static readonly object Gate = new object();
        private static int _main;

        /// <summary>Any thread's (a load's workers time their parts too); the heap is asked of the main thread alone.</summary>
        public static void AddMs(string name, double ms) { lock (Gate) AddHeld(name, ms); }

        private static void AddHeld(string name, double ms)
        {
            if (MemoryOn && _main == System.Threading.Thread.CurrentThread.ManagedThreadId)
            {
                long heap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                Grew.TryGetValue(name, out long g);
                Grew[name] = g + (_heapAt == 0 ? 0 : heap - _heapAt);
                _heapAt = heap;
            }
            if (!Ms.TryGetValue(name, out double had)) { Order.Add(name); had = 0; }
            Ms[name] = had + ms;
            Counts.TryGetValue(name, out int c);
            Counts[name] = c + 1;
        }

        /// <summary>A part timed until the scope's end: <c>using (LoadLap.Time("bodies")) { ... }</c>.</summary>
        public static Scope Time(string name) => new Scope(name);

        public readonly struct Scope : IDisposable
        {
            private readonly string _name;
            private readonly long _start;
            public Scope(string name) { _name = name; _start = Stopwatch.GetTimestamp(); }
            public void Dispose() => Add(_name, _start);
        }

        public static double Of(string name) => Ms.TryGetValue(name, out double ms) ? ms : 0;

        public static void Reset() { Ms.Clear(); Counts.Clear(); Order.Clear(); Grew.Clear(); }

        /// <summary>When the open now under way began (its place's build, the first thing BattleViewer.Open builds).</summary>
        public static long Began { get; private set; }
        private static bool _opening;

        /// <summary>A fight's open begins (ArenaView.Build): the laps of the last one cleared, unless this is a build inside an open already timed.</summary>
        public static void Opening()
        {
            _main = System.Threading.Thread.CurrentThread.ManagedThreadId;
            if (_opening) return;
            _opening = true;
            FramesLeft = 0;
            Began = Stopwatch.GetTimestamp();
        }

        /// <summary>The first frames after an open whose parts are timed (the late builds: helmets bound, plans made, meshes first drawn).</summary>
        public static int FramesLeft { get; private set; }
        private static Action<string> _chained;
        private static long _sectionAt, _frameAt;
        private static bool _hooked;
        private static readonly Action<string> Hook = Section;
        /// <summary>Raised when the first frames are done, with the summary (the showcase logs it).</summary>
        public static Action<string> Done;

        /// <summary>The open is over (the showcase's Opened): time the next <paramref name="frames"/> frames by part, then report.</summary>
        public static void FirstFrames(int frames)
        {
            if (!_opening) return;
            AddMs("viewer open (all, the place's build to Opened's end)", (Stopwatch.GetTimestamp() - Began) * TickMs);
            FramesLeft = frames;
            _frameAt = 0;
        }

        /// <summary>Each frame's camera placed (the showcase's AfterCameraPlaced, just before BattleViewer.Lapped's parts): the first frames' parts hooked.</summary>
        public static void FramePlaced()
        {
            if (FramesLeft <= 0 && !_hooked) return;
            long now = Stopwatch.GetTimestamp();
            if (_frameAt != 0) AddMs("first frames: wall time, one draw to the next", (now - _frameAt) * TickMs);
            _frameAt = now;
            if (FramesLeft <= 0)
            {
                // the frame after the first frames (their renders done too): unhooked, and the split reported
                if (BattleViewer.Lapped == Hook) BattleViewer.Lapped = _chained;
                _hooked = false;
                _opening = false;
                Done?.Invoke(Summary());
                // (cleared after the report, not at the open's start: what was built before it (the viewer's Prepare, the showcase's begin) is in it)
                Reset();
                return;
            }
            // (hooked ahead of whatever hook a bench has put on, which is still called; put on again if a bench replaced it)
            if (!_hooked || BattleViewer.Lapped != Hook)
            {
                _chained = BattleViewer.Lapped;
                BattleViewer.Lapped = Hook;
                _hooked = true;
            }
            FramesLeft--;
        }

        private static void Section(string name)
        {
            long now = Stopwatch.GetTimestamp();
            if (name != null) AddMs("first frames: " + name, (now - _sectionAt) * TickMs);
            _sectionAt = now;
            _chained?.Invoke(name);
        }

        /// <summary>Each part in seconds and per man (ms), in the order first timed, its pieces under it.</summary>
        public static string Summary()
        {
            var b = new StringBuilder();
            int men = Math.Max(1, Men);
            foreach (string name in Order)
            {
                double ms = Ms[name];
                bool piece = name.Contains(": ");
                b.Append(piece ? "\n      " : "\n  ").Append(name).Append(' ')
                    .Append((ms / 1000).ToString("0.000", CultureInfo.InvariantCulture)).Append(" s, ")
                    .Append((ms / men).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms a man");
                if (Counts[name] > 1) b.Append(" (").Append(Counts[name]).Append(" laps)");
                if (MemoryOn && Grew.TryGetValue(name, out long grew)) b.Append(", heap ").Append((grew / 1048576.0).ToString("+0.0;-0.0", CultureInfo.InvariantCulture)).Append(" MB");
            }
            return "(" + Men + " men)" + b;
        }
    }
}
