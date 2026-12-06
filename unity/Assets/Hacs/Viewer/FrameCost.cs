using System.Diagnostics;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// Where a frame's script time goes (slice V1, the 60 fps work): laps of one stopwatch, named, summed over the frame; nothing is allocated. <see cref="Begin"/> at the
    /// frame's start (the first script to run), <see cref="Lap"/> after each stretch of work with its name (a literal: names are matched by reference first), and
    /// <see cref="Line"/> for a report. Off (<see cref="On"/> false) it costs a branch.
    /// </summary>
    public static class FrameCost
    {
        public static bool On;
        private const int Most = 24;
        private static readonly string[] Names = new string[Most];
        private static readonly double[] Now = new double[Most], Sum = new double[Most], Worst = new double[Most], Last = new double[Most];
        private static int _count, _frames;
        private static readonly Stopwatch Watch = Stopwatch.StartNew();
        private static long _last;

        /// <summary>A new frame: the laps of the last are added to the sums.</summary>
        public static void Begin()
        {
            if (!On) return;
            for (int i = 0; i < _count; i++) { Sum[i] += Now[i]; if (Now[i] > Worst[i]) Worst[i] = Now[i]; Last[i] = Now[i]; Now[i] = 0; }
            _frames++;
            _last = Watch.ElapsedTicks;
        }

        /// <summary>The time since the last lap (or the frame's start) goes to <paramref name="name"/>.</summary>
        public static void Lap(string name)
        {
            if (!On) return;
            long t = Watch.ElapsedTicks;
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name) { at = i; break; }
            if (at < 0) for (int i = 0; i < _count; i++) if (Names[i] == name) { at = i; break; }
            if (at < 0) { if (_count == Most) return; at = _count++; Names[at] = name; }
            Now[at] += (t - _last) * 1000.0 / Stopwatch.Frequency;
            _last = t;
        }

        /// <summary>Skip the time since the last lap (work that is not this frame's script).</summary>
        public static void Skip() { if (On) _last = Watch.ElapsedTicks; }

        /// <summary>The last whole frame's laps (ms), for a long frame's line.</summary>
        public static string Line()
        {
            var s = new StringBuilder();
            for (int i = 0; i < _count; i++) if (Last[i] >= 0.3) s.Append(Names[i]).Append(' ').Append(Last[i].ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append("  ");
            return s.ToString();
        }

        /// <summary>The mean and the worst of each lap over the frames since <see cref="Reset"/> (ms).</summary>
        public static string Summary()
        {
            var s = new StringBuilder();
            for (int i = 0; i < _count; i++) s.Append(Names[i]).Append(' ').Append((Sum[i] / System.Math.Max(1, _frames)).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append('/').Append(Worst[i].ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append("  ");
            return s.ToString();
        }

        public static void Reset() { for (int i = 0; i < Most; i++) { Now[i] = 0; Sum[i] = 0; Worst[i] = 0; } _frames = 0; }
    }
}
