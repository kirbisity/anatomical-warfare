using Hacs.Prefs;
using System;

namespace Hacs.Menu
{
    /// <summary>One ember's look at a moment: its opacity, how far across (percent of the width) it starts and how far it has risen and swayed (pixels), its size.</summary>
    public readonly struct EmberState
    {
        public EmberState(float alpha, float leftPercent, float rise, float sway, float size)
        {
            Alpha = alpha;
            LeftPercent = leftPercent;
            Rise = rise;
            Sway = sway;
            Size = size;
        }

        public float Alpha { get; }
        public float LeftPercent { get; }
        /// <summary>Pixels risen from the foot (positive is up).</summary>
        public float Rise { get; }
        /// <summary>Pixels moved sideways from its start.</summary>
        public float Sway { get; }
        public float Size { get; }
    }

    /// <summary>
    /// The embers rising behind the menus (menubackdrop.js, boxer.css `.mb-embers i` and `@keyframes mb-rise`): <see cref="Count"/> of them, each its own place, pace
    /// and start, drifting up 72vh while swaying, fading in over the first 12% of the way to 0.75, down to 0.3 at 75%, out at the top. A pure function of time,
    /// so a frame can be asked for at any moment. Not drawn when motion is reduced (the page makes none).
    /// </summary>
    public static class Embers
    {
        public const int Count = 14;
        /// <summary>`bottom: -12px`.</summary>
        public const float Below = 12f;
        /// <summary>The rise is `-72vh` (of the backdrop's height).</summary>
        public const float RiseShare = 0.72f;

        /// <summary>`left: (index * 37 + 11) % 100 %`.</summary>
        public static float LeftPercent(int index) => (index * 37 + 11) % 100;

        /// <summary>`--mb-rise`: `11 + (index * 7) % 9` seconds for one rise.</summary>
        public static float RiseSeconds(int index) => 11 + (index * 7) % 9;

        /// <summary>`--mb-delay`: `-((index * 2.3) % 13)` seconds: the ember is already that far into its rise at the start.</summary>
        public static float DelaySeconds(int index) => -(float)((index * 2.3) % 13);

        /// <summary>`--mb-sway`: alternately left and right by `14 + (index * 5) % 22` pixels.</summary>
        public static float SwayPixels(int index) => (index % 2 != 0 ? 1 : -1) * (14 + (index * 5) % 22);

        /// <summary>`--mb-size`: `2 + index % 3` pixels.</summary>
        public static float SizePixels(int index) => 2 + index % 3;

        /// <summary>The ember at <paramref name="seconds"/> after the backdrop's start, over a backdrop <paramref name="height"/> pixels high.</summary>
        public static EmberState At(int index, float seconds, float height)
        {
            float rise = RiseSeconds(index);
            float progress = (seconds - DelaySeconds(index)) / rise;
            progress -= (float)Math.Floor(progress);   // animation-iteration-count: infinite, linear
            float alpha = progress < 0.12f ? 0.75f * progress / 0.12f
                : progress < 0.75f ? 0.75f + (0.3f - 0.75f) * (progress - 0.12f) / (0.75f - 0.12f)
                : 0.3f * (1f - (progress - 0.75f) / 0.25f);
            return new EmberState(alpha, LeftPercent(index), progress * RiseShare * height, progress * SwayPixels(index), SizePixels(index));
        }
    }

    /// <summary>
    /// How much the menus move (prefers-reduced-motion): the player's choice, Auto following the system where the game can read it. Reduced: one still poster,
    /// no drift and no fade, no embers, no timer turning to the next poster (menubackdrop.js `still`).
    /// </summary>
    public enum MotionSetting { Auto, Reduced, Full }

    public static class Motion
    {
        /// <summary>Whether the menus are still: the player's setting, or for Auto what the system says.</summary>
        public static bool IsReduced(MotionSetting setting, bool systemReduced) =>
            setting == MotionSetting.Reduced || (setting == MotionSetting.Auto && systemReduced);

        /// <summary>The next setting round the cycle Auto, Reduced, Full (the settings screen's one button).</summary>
        public static MotionSetting Next(MotionSetting setting) => (MotionSetting)(((int)setting + 1) % 3);

        /// <summary>The stored form: the setting's number; anything else is Auto.</summary>
        public static MotionSetting FromStored(int stored) => Enum.IsDefined(typeof(MotionSetting), stored) ? (MotionSetting)stored : MotionSetting.Auto;
    }

    /// <summary>The language the game opens in: the player's stored choice, else Chinese when the system's language is Chinese (the page reads navigator.language).</summary>
    public static class LangChoice
    {
        public const string StorageKey = PrefKeys.Lang;

        /// <param name="stored">"en", "zh" or null/empty for none stored.</param>
        /// <param name="systemLanguage">The system's language by its English name ("Chinese", "ChineseSimplified", "English"...).</param>
        public static Lang Initial(string stored, string systemLanguage)
        {
            if (stored == "zh") return Lang.Zh;
            if (stored == "en") return Lang.En;
            return systemLanguage != null && systemLanguage.StartsWith("Chinese", StringComparison.OrdinalIgnoreCase) ? Lang.Zh : Lang.En;
        }

        public static string ToStored(Lang lang) => lang == Lang.Zh ? "zh" : "en";
    }
}
