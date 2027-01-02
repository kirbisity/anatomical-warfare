using System;
using System.Collections.Generic;

namespace Hacs.Prefs
{
    /// <summary>The player-prefs the game keeps, the part of the store <see cref="PrefKeys"/> reads and writes (the UI hands PlayerPrefs in, a test a dictionary).</summary>
    public interface IPrefsStore
    {
        bool HasKey(string key);
        string GetString(string key);
        void SetString(string key, string value);
        int GetInt(string key);
        void SetInt(string key, int value);
    }

    /// <summary>Whether a pref is kept as a string or as an int (PlayerPrefs holds the two apart).</summary>
    public enum PrefKind { String, Int }

    /// <summary>One pref the game keeps: its key now and the key the game was named for before.</summary>
    public readonly struct PrefKey
    {
        public PrefKey(string name, string legacy, PrefKind kind) { Name = name; Legacy = legacy; Kind = kind; }
        public string Name { get; }
        public PrefKind Kind { get; }
        public string Current => PrefKeys.Prefix + Name;
        /// <summary>The key the pref was kept under before the rename.</summary>
        public string Legacy { get; }
    }

    /// <summary>
    /// The keys of the player's prefs under the game's name (Anatomical Warfare), and the one-time copy from the keys of the old names (`gladiator.*`, `hacs.*`, the audio's two).
    /// The old keys are kept, never removed.
    /// </summary>
    public static class PrefKeys
    {
        public const string Prefix = "anatomical-warfare.";
        public const string LegacyPrefix = "gladiator.";

        public const string BattleBranch = Prefix + "battleBranch";
        public const string CustomBattle = Prefix + "customBattle.v1";
        public const string StoryLang = Prefix + "story.lang";
        public const string StoryLife = Prefix + "story.v1";
        public const string TutorialDone = Prefix + "tutorialDone";
        public const string Lang = Prefix + "lang";
        public const string Motion = Prefix + "motion";
        public const string Audio = Prefix + "audio";
        public const string AudioPageMix = Prefix + "audioPageMix";
        // The picture and controls settings (Settings screen). Each a string; the values and defaults are Menu's DisplaySettings.
        public const string Quality = Prefix + "quality";
        /// <summary>The step "auto" has come to on this PC ("high", "medium", "low": AutoQuality); absent: not measured down yet.</summary>
        public const string QualityAuto = Prefix + "qualityAuto";
        public const string DynamicResolution = Prefix + "dynamicResolution";
        public const string MotionBlur = Prefix + "motionBlur";
        public const string CameraBreath = Prefix + "cameraBreath";
        public const string CameraView = Prefix + "cameraView";
        /// <summary>The lightning's flashes: "full" or "soft" (a quarter of their height). New here: nothing older to copy.</summary>
        public const string Flashes = Prefix + "flashes";
        public const string FightControls = Prefix + "fightControls";
        /// <summary>Who wears simulated cloth: "off", "one" (the man played), "two" (and his opponent). New here: nothing older to copy.</summary>
        public const string Cloth = Prefix + "cloth";
        /// <summary>The picture's brightness ("1" to "7", <see cref="Comfort"/>), and whether the brightness has been asked for before a dark story ("1"). New here.</summary>
        public const string Brightness = Prefix + "brightness";
        public const string BrightnessAsked = Prefix + "brightnessAsked";
        /// <summary>The hit feel (<see cref="HitFeelSettings"/>: hitfeel.js's JSON).</summary>
        public const string HitFeel = Prefix + "hitfeel";

        /// <summary>The player's own keys (Menu's KeyBook: "guard=q|roll=t") and the hints he has learnt (HintBook). New with the battle screen: nothing older to copy.</summary>
        public const string Keys = Prefix + "keys";
        public const string HintsLearnt = Prefix + "hintsLearnt";
        /// <summary>The mouse strikes where it clicks ("on", the default, or "off"), and the battle screen's size (a percentage: "85", "100", "115", "130").</summary>
        public const string MouseStrikes = Prefix + "mouseStrikes";
        public const string HudSize = Prefix + "hudSize";
        /// <summary>In a battle: the emblem over each general ("on", the default, or "off"), and a ring in his side's colour at each man's feet ("off", the default, as on the web).</summary>
        public const string GeneralMarks = Prefix + "generalMarks";
        public const string SideRings = Prefix + "sideRings.v1";
        /// <summary>The lessons done besides the basics ("battle|arms"), and how many battles he has fought to their end (NewcomerPath: 0 to 3).</summary>
        public const string Lessons = Prefix + "lessons";
        public const string FoughtBattle = Prefix + "foughtBattle";
        /// <summary>The gamepad's own buttons (Menu's PadBook) and its sticks' settings (PadSettings).</summary>
        public const string PadKeys = Prefix + "padKeys";
        public const string PadSticks = Prefix + "padSticks";

        /// <summary>Every pref that was kept under the old prefix.</summary>
        public static readonly IReadOnlyList<PrefKey> All = new[]
        {
            new PrefKey("battleBranch", LegacyPrefix + "battleBranch", PrefKind.String),
            new PrefKey("customBattle.v1", LegacyPrefix + "customBattle.v1", PrefKind.String),
            new PrefKey("story.lang", LegacyPrefix + "story.lang", PrefKind.String),
            new PrefKey("story.v1", LegacyPrefix + "story.v1", PrefKind.String),
            new PrefKey("tutorialDone", LegacyPrefix + "tutorialDone", PrefKind.Int),
            new PrefKey("lang", "hacs.lang", PrefKind.String),
            new PrefKey("motion", "hacs.motion", PrefKind.Int),
            new PrefKey("audio", "gladiator-audio", PrefKind.String),
            new PrefKey("audioPageMix", "hacs-audio-page-mix", PrefKind.Int),
        };

        /// <summary>The picture and controls settings, with the keys the web kept them under (copied once like <see cref="All"/>; listed apart so <see cref="All"/> stays as it was).</summary>
        public static readonly IReadOnlyList<PrefKey> Display = new[]
        {
            new PrefKey("quality", LegacyPrefix + "quality", PrefKind.String),
            new PrefKey("dynamicResolution", LegacyPrefix + "dynamicResolution", PrefKind.String),
            new PrefKey("motionBlur", "hacs.motionBlur", PrefKind.String),
            new PrefKey("cameraBreath", "hacs.cameraBreath", PrefKind.String),
            new PrefKey("cameraView", "hacs.cameraView", PrefKind.String),
            new PrefKey("fightControls", LegacyPrefix + "fightControls", PrefKind.String),
        };

        /// <summary>The hit feel, with the key the web kept it under (hitfeel.js HITFEEL.key; copied once like <see cref="All"/>, listed apart so the other lists stay as they were).</summary>
        public static readonly IReadOnlyList<PrefKey> Feel = new[]
        {
            new PrefKey("hitfeel", "gladiator-hitfeel", PrefKind.String),
        };

        /// <summary>
        /// For each key: if the new key is absent and the old one present, copy the old value over; otherwise nothing. Never overwrites, never removes,
        /// so running it again changes nothing. Run once at startup, before any read. Returns how many keys it copied.
        /// </summary>
        public static int Migrate(IPrefsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            int copied = 0;
            foreach (PrefKey key in All) copied += CopyOne(store, key);
            foreach (PrefKey key in Display) copied += CopyOne(store, key);
            foreach (PrefKey key in Feel) copied += CopyOne(store, key);
            return copied;
        }

        private static int CopyOne(IPrefsStore store, PrefKey key)
        {
            if (store.HasKey(key.Current) || !store.HasKey(key.Legacy)) return 0;
            if (key.Kind == PrefKind.Int) store.SetInt(key.Current, store.GetInt(key.Legacy));
            else store.SetString(key.Current, store.GetString(key.Legacy));
            return 1;
        }
    }
}
