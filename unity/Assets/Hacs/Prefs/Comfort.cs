using System;
using System.Globalization;

namespace Hacs.Prefs
{
    /// <summary>
    /// The two settings a dark story asks for, as the picture reads them (the settings screen, the pause and the start of the game hand them in, <see cref="Take"/>): how bright the player's own
    /// screen wants it, and whether a flash is softened. Pure (no Unity).
    /// </summary>
    public static class Comfort
    {
        /// <summary>The brightness's steps, "1" (darkest) to "7"; the middle one leaves the picture as it was made.</summary>
        public const int Darkest = 1, AsMade = 4, Brightest = 7;
        /// <summary>A step of it, in stops of light.</summary>
        public const double StopsAStep = 0.3;
        /// <summary>What a softened flash keeps of its light.</summary>
        public const double SoftFlash = 0.35;

        /// <summary>What the setting adds to the picture's exposure (stops); 0 as made.</summary>
        public static double Stops { get; private set; }
        /// <summary>What a flash of lightning keeps of its light: 1, or <see cref="SoftFlash"/>.</summary>
        public static double Flash { get; private set; } = 1;

        /// <summary>A setting as it is kept (its pref's key and value); one that is neither of the two is let by.</summary>
        public static void Take(string prefKey, string value)
        {
            if (prefKey == PrefKeys.Brightness) Stops = StopsOf(value);
            else if (prefKey == PrefKeys.SoftFlashes) Flash = value == "on" ? SoftFlash : 1;
        }

        public static double StopsOf(string value) => (StepOf(value) - AsMade) * StopsAStep;

        public static int StepOf(string value) =>
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int step) && step >= Darkest && step <= Brightest ? step : AsMade;

        /// <summary>
        /// The test picture's three marks as light (0..1) on black: the first plain to see, the second barely, the third not, where the screen shows the picture as it was made. (By the dark end of
        /// the game's own night: a wall by a fire, a doorway, a man in black in a black yard.)
        /// </summary>
        public static readonly double[] Marks = { 0.02, 0.0036, 0.0007 };

        /// <summary>A mark as the picture shows it at a step: its light times the step's stops, coded for the screen (sRGB, 0..1).</summary>
        public static double Shown(int mark, string value)
        {
            double light = Math.Min(1, Marks[mark] * Math.Pow(2, StopsOf(value)));
            return light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055;
        }
    }
}
