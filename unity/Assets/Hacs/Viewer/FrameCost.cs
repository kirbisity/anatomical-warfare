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
            FrameBytes.Begin();
            long t = Watch.ElapsedTicks;
            if (Longest && _frameAt != 0) { double ms = (t - _frameAt) * 1000.0 / Stopwatch.Frequency; Keep(ms); Collected(ms, System.GC.CollectionCount(0) - _gcAt); if (RenderProbe.On) RenderProbe.Frame(ms, _frames); }
            for (int i = 0; i < _count; i++) { Sum[i] += Now[i]; if (Now[i] > Worst[i]) Worst[i] = Now[i]; Last[i] = Now[i]; Now[i] = 0; }
            for (int i = 0; i < _partCount; i++) PartNow[i] = 0;
            _frames++;
            _frameAt = t;
            _gcAt = System.GC.CollectionCount(0);
            _last = t;
        }

        // ---- (w4p) the longest frames, each with its parts: Stopwatch laps, so in any build (the player's proof as the editor's) -------------------

        /// <summary>Whether the longest frames are kept (-slowProbe asks for them).</summary>
        public static bool Longest = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-slowProbe") >= 0;
        private const int Kept = 5;
        private static readonly string[] PartNames = new string[Most];
        private static readonly double[] PartNow = new double[Most];
        private static int _partCount, _gcAt;
        private static long _frameAt, _partAt;
        private static readonly double[] KeptMs = new double[Kept];
        private static readonly int[] KeptAt = new int[Kept], KeptGc = new int[Kept];
        private static readonly double[,] KeptLaps = new double[Kept, Most], KeptParts = new double[Kept, Most];
        private static int _kept;

        /// <summary>A part of the viewer's draw ends (null: they begin); its time goes to the frame's parts, not to its laps.</summary>
        public static void Part(string name)
        {
            if (On && name != null) FrameBytes.Mark(name);
            if (!On || !Longest) return;
            long t = Watch.ElapsedTicks;
            if (name != null)
            {
                int at = -1;
                for (int i = 0; i < _partCount; i++) if ((object)PartNames[i] == name || PartNames[i] == name) { at = i; break; }
                if (at < 0) { if (_partCount == Most) return; at = _partCount++; PartNames[at] = name; }
                PartNow[at] += (t - _partAt) * 1000.0 / Stopwatch.Frequency;
            }
            _partAt = t;
        }

        // (round 33) the frames a collection ran in, against the rest: the pause is about the difference of their times
        private static int _gcFrames, _plainFrames;
        private static double _gcSum, _gcWorst, _plainSum, _seconds;

        private static void Collected(double ms, int collections)
        {
            _seconds += ms / 1000.0;
            if (collections > 0) { _gcFrames++; _gcSum += ms; if (ms > _gcWorst) _gcWorst = ms; }
            else { _plainFrames++; _plainSum += ms; }
        }

        /// <summary>The frame just ended (<paramref name="ms"/>, one Begin to the next) kept if it is among the longest.</summary>
        private static void Keep(double ms)
        {
            int at = _kept < Kept ? _kept++ : -1;
            if (at < 0)
            {
                at = 0;
                for (int k = 1; k < Kept; k++) if (KeptMs[k] < KeptMs[at]) at = k;
                if (KeptMs[at] >= ms) return;
            }
            KeptMs[at] = ms;
            KeptAt[at] = _frames;
            KeptGc[at] = System.GC.CollectionCount(0) - _gcAt;
            for (int i = 0; i < Most; i++) { KeptLaps[at, i] = i < _count ? Now[i] : 0; KeptParts[at, i] = i < _partCount ? PartNow[i] : 0; }
        }

        /// <summary>
        /// The longest frames since <see cref="Reset"/>, longest first: each one's time (one frame's start to the next), its script laps and the viewer's
        /// draw parts over 0.5 ms, and the rest (render submit, present, the HUD, the engine's own work), with the collections that ran in it.
        /// </summary>
        public static string LongestFrames()
        {
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var s = new StringBuilder();
            s.Append("longest frames (Stopwatch laps, any build; the 5 longest of ").Append(_frames).Append(" frames, longest first):");
            if (!Longest) return s.Append(" not kept (-slowProbe not given)").ToString();
            var order = new int[_kept];
            for (int k = 0; k < _kept; k++) order[k] = k;
            System.Array.Sort(order, (a, b) => KeptMs[b].CompareTo(KeptMs[a]));
            foreach (int k in order)
            {
                double laps = 0;
                for (int i = 0; i < _count; i++) laps += KeptLaps[k, i];
                s.AppendLine();
                s.Append("  ").Append(KeptMs[k].ToString("F1", ic)).Append(" ms, frame ").Append(KeptAt[k]).Append(", collections in it ").Append(KeptGc[k]).Append(": laps ");
                for (int i = 0; i < _count; i++) if (KeptLaps[k, i] >= 0.5) s.Append(Names[i]).Append(' ').Append(KeptLaps[k, i].ToString("F1", ic)).Append("  ");
                s.Append("| draw parts ");
                for (int i = 0; i < _partCount; i++) if (KeptParts[k, i] >= 0.5) s.Append(PartNames[i]).Append(' ').Append(KeptParts[k, i].ToString("F1", ic)).Append("  ");
                s.Append("| the rest (render submit, present, HUD, engine) ").Append(System.Math.Max(0, KeptMs[k] - laps).ToString("F1", ic));
            }
            double plain = _plainSum / System.Math.Max(1, _plainFrames);
            s.AppendLine();
            s.Append("frames a collection ran in: ").Append(_gcFrames).Append(" (").Append((_gcFrames / System.Math.Max(1e-6, _seconds / 60)).ToString("F1", ic)).Append(" a minute), mean ")
                .Append((_gcSum / System.Math.Max(1, _gcFrames)).ToString("F1", ic)).Append(" ms, worst ").Append(_gcWorst.ToString("F1", ic)).Append(" ms; the other frames' mean ")
                .Append(plain.ToString("F1", ic)).Append(" ms (a collection's pause: about ").Append((_gcSum / System.Math.Max(1, _gcFrames) - plain).ToString("F1", ic)).Append(" ms on the mean, ")
                .Append((_gcWorst - plain).ToString("F1", ic)).Append(" at the worst)");
            return s.ToString();
        }

        /// <summary>The time since the last lap (or the frame's start) goes to <paramref name="name"/>.</summary>
        public static void Lap(string name)
        {
            if (!On) return;
            FrameBytes.Mark(name);
            long t = Watch.ElapsedTicks;
            int at = -1;
            for (int i = 0; i < _count; i++) if ((object)Names[i] == name) { at = i; break; }
            if (at < 0) for (int i = 0; i < _count; i++) if (Names[i] == name) { at = i; break; }
            if (at < 0) { if (_count == Most) return; at = _count++; Names[at] = name; }
            Now[at] += (t - _last) * 1000.0 / Stopwatch.Frequency;
            _last = t;
        }

        /// <summary>Skip the time since the last lap (work that is not this frame's script).</summary>
        public static void Skip() { if (On) { FrameBytes.Mark("between the parts"); _last = Watch.ElapsedTicks; } }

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

        public static void Reset() { FrameBytes.Reset(); for (int i = 0; i < Most; i++) { Now[i] = 0; Sum[i] = 0; Worst[i] = 0; } _frames = 0; _kept = 0; _frameAt = 0; _gcFrames = _plainFrames = 0; _gcSum = _gcWorst = _plainSum = _seconds = 0; if (RenderProbe.On) RenderProbe.Reset(); }
    }
}
