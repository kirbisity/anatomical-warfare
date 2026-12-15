using System.Diagnostics;
using System.Globalization;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 27) The main thread's time on the work each applied sim frame brings: the blood's steps (ShowcaseBlood → BloodPlayer.RunTo) and the
    /// sound packets heard (HacsAudio), summed over the frames since <see cref="Reset"/>, with their counts and each frame's worst, so a live
    /// run's p50 can be put down to them or not (PlayerProof's battle summary). Main thread only; nothing is allocated while counting.
    /// </summary>
    public static class AppliedCost
    {
        private static readonly Stopwatch Watch = Stopwatch.StartNew();
        private static double _bloodMs, _bloodNow, _bloodWorst, _hearMs, _hearNow, _hearWorst, _steelNow, _steelWorst;
        private static int _bloodSteps, _packets, _frames, _arrivedFrames, _arrivedNow, _steelShots, _steelFaces;

        public static long Now => Watch.ElapsedTicks;
        private static double Ms(long since) => (Watch.ElapsedTicks - since) * 1000.0 / Stopwatch.Frequency;

        /// <summary>A frame begins (BattleViewer, before its draw): the last frame's sums close; <paramref name="arrived"/> sim frames came in this one.</summary>
        public static void Frame(int arrived)
        {
            Close();
            _arrivedNow = arrived;
        }

        private static void Close()
        {
            if (_bloodNow > _bloodWorst) _bloodWorst = _bloodNow;
            if (_hearNow > _hearWorst) _hearWorst = _hearNow;
            if (_steelNow > _steelWorst) _steelWorst = _steelNow;
            _steelNow = 0;
            _bloodMs += _bloodNow; _hearMs += _hearNow;
            _bloodNow = _hearNow = 0;
            _frames++;
            if (_arrivedNow > 0) _arrivedFrames++;
            _arrivedNow = 0;
        }

        public static void Blood(long since, int steps) { _bloodNow += Ms(since); _bloodSteps += steps; }
        public static void Hear(long since, int packets) { _hearNow += Ms(since); _packets += packets; }
        /// <summary>(round 32) The steel's cube shot (EnvSteel: <paramref name="faces"/> of its faces), for its worst frame.</summary>
        public static void Steel(long since, int faces) { _steelNow += Ms(since); _steelShots++; _steelFaces += faces; }

        public static void Reset() { _bloodMs = _bloodNow = _bloodWorst = _hearMs = _hearNow = _hearWorst = 0; _bloodSteps = _packets = _frames = _arrivedFrames = _arrivedNow = 0; _steelNow = _steelWorst = 0; _steelShots = _steelFaces = 0; }

        public static string Summary()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            int frames = System.Math.Max(1, _frames);
            return string.Format(c, "applied-frame work on the main thread over {0} frames ({1} took in sim frames): the blood {2:F2} ms a frame (worst {3:F1}), {4} steps at {5:F2} ms; the sound packets heard {6:F2} ms a frame (worst {7:F1}), {8} at {9:F2} ms; the steel's cube shot {10} times ({11} faces), worst {12:F1} ms a frame",
                _frames, _arrivedFrames, _bloodMs / frames, _bloodWorst, _bloodSteps, _bloodSteps > 0 ? _bloodMs / _bloodSteps : 0, _hearMs / frames, _hearWorst, _packets, _packets > 0 ? _hearMs / _packets : 0, _steelShots, _steelFaces, _steelWorst);
        }
    }
}
