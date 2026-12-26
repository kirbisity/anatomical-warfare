using System;

namespace Hacs.Prefs
{
    /// <summary>
    /// The quality "auto" on a PC: a first guess by the graphics card, then what the fights themselves show (<see cref="Watch"/>). A fight that stays under <see cref="Least"/> frames a second takes it one
    /// step down, kept only if that helps (Auto chosen anew in Settings begins afresh). Pure: the card and the frames in, the step's word out.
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

        private static string Higher(string step) => step == Low ? Medium : High;

        /// <summary>
        /// One fight's measure. Two slow stretches of play, one after the other, take the picture a step down on trial; the step is kept only if the fight then runs faster. Where it does
        /// not, the picture was not what cost (a screen or a battery held at 30 frames, a slow processor): the picture is given back, and auto measures no more until it is chosen anew.
        /// </summary>
        public sealed class Watch
        {
            public const double Skip = 5, Stretch = 10;
            /// <summary>How much faster a step down must make a fight to be kept.</summary>
            public const double Helps = 1.1;

            public string Step { get; private set; }
            /// <summary>Nothing more to measure: in this fight, or (Settled) at all.</summary>
            public bool Done { get; private set; }
            public bool Settled { get; private set; }
            private double _seconds, _slowFps;   // (_slowFps: on trial, the frames a second it had a step higher)
            private int _frames, _slow;

            /// <param name="kept">What <see cref="Kept"/> gave before ("medium", "medium!" settled, "low?31.5" on trial), or null or "" for nothing measured.</param>
            public Watch(string kept, string guess)
            {
                string[] parts = (kept ?? "").TrimEnd('!').Split('?');
                bool known = parts[0] == High || parts[0] == Medium || parts[0] == Low;
                Step = known ? parts[0] : guess;
                Settled = Done = known && kept.EndsWith("!", StringComparison.Ordinal);
                if (known && parts.Length > 1) double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _slowFps);
            }

            public bool OnTrial => _slowFps > 0;

            /// <summary>What is to be remembered for the next fight.</summary>
            public string Kept => Step + (Settled ? "!" : OnTrial ? "?" + _slowFps.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "");

            /// <summary>One frame of play, its length in s (a stall of half a second and more is left out). True when something is to be remembered or the picture changed.</summary>
            public bool Frame(double seconds)
            {
                if (Done || !(seconds > 0) || seconds >= 0.5) return false;
                _seconds += seconds;
                if (_seconds <= Skip) return false;
                _frames++;
                if (_seconds < Skip + Stretch) return false;
                double fps = _frames / (_seconds - Skip);
                _seconds = Skip;
                _frames = 0;
                if (OnTrial)
                {
                    bool helps = fps >= _slowFps * Helps;
                    _slowFps = 0;
                    if (!helps) { Step = Higher(Step); Settled = Done = true; }
                    return true;
                }
                if (fps >= Least || Step == Low) { Done = true; return false; }
                if (++_slow < 2) return false;
                _slow = 0;
                _slowFps = fps;
                Step = Lower(Step);
                _seconds = 0;
                // (low draws with another pipeline: tried in the next fight)
                Done = Step == Low;
                return true;
            }
        }
    }
}
