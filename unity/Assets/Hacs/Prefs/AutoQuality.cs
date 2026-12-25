using System;

namespace Hacs.Prefs
{
    /// <summary>
    /// The quality "auto" on a PC: a first guess by the graphics card, then what the fights themselves show. A fight that stays under <see cref="Least"/> frames a second takes it one
    /// step down, once a fight; never up again by itself (Auto chosen anew in Settings begins afresh). Pure: the card and the frames in, the step's word out.
    /// </summary>
    public static class AutoQuality
    {
        public const string High = "high", Medium = "medium", Low = "low";
        public const double Least = 40;
        /// <summary>The argument that makes a fight count as slow, and auto hold in an automated run too, beginning at high (the walk that shows the step down).</summary>
        public const string SlowArg = "-hacsSlowPicture";

        /// <summary>Before anything is measured: a processor's own graphics begin low or in the middle, a small card in the middle, any other high.</summary>
        public static string Guess(string card, int memoryMb)
        {
            string name = (card ?? "").ToLowerInvariant();
            if (name.Contains("uhd") || name.Contains("hd graphics") || name.Contains("iris")) return Low;
            if (name.EndsWith("radeon graphics", StringComparison.Ordinal) || name.EndsWith("radeon(tm) graphics", StringComparison.Ordinal) || name.Contains("vega")) return Medium;
            return memoryMb > 0 && memoryMb < 3500 ? Medium : High;
        }

        public static string Lower(string step) => step == High ? Medium : Low;

        /// <summary>One fight measured: its first seconds left out (the last of the loading), then a stretch of play; <see cref="Slow"/> once that stretch stayed under the least.</summary>
        public sealed class Meter
        {
            public const double Skip = 5, Stretch = 10;
            private double _seconds;
            private int _frames;
            public bool Done { get; private set; }
            public bool Slow { get; private set; }

            /// <summary>One frame of play, its length in s (a stall of half a second and more is no measure of the picture and is left out).</summary>
            public void Frame(double seconds)
            {
                if (Done || !(seconds > 0) || seconds >= 0.5) return;
                _seconds += seconds;
                if (_seconds <= Skip) return;
                _frames++;
                if (_seconds < Skip + Stretch) return;
                Done = true;
                Slow = _frames / (_seconds - Skip) < Least;
            }
        }
    }
}
