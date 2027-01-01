using System;
using System.Collections.Generic;
using Hacs.Prefs;

namespace Hacs.Menu
{
    /// <summary>
    /// One choice of the Settings screen that is kept as a word in the prefs (src/menu.js settings()): its pref, its values in the page's order, the
    /// default, and the keys of its words (title, each value's name and note) in the string table.
    /// </summary>
    public sealed class DisplaySetting
    {
        public DisplaySetting(string id, string prefKey, string[] values, string fallback, string titleKey, string valueKeyPrefix, string noteKey)
        {
            Id = id; PrefKey = prefKey; Values = values; Fallback = fallback; TitleKey = titleKey; ValueKeyPrefix = valueKeyPrefix; NoteKey = noteKey;
        }

        public string Id { get; }
        public string PrefKey { get; }
        public IReadOnlyList<string> Values { get; }
        /// <summary>The value when none is kept (the page's default; the breath's also follows reduced motion, see <see cref="DisplaySettings.Read"/>).</summary>
        public string Fallback { get; }
        public string TitleKey { get; }
        public string ValueKeyPrefix { get; }
        /// <summary>The note under the row: null when it is each value's own (`prefix.value.text`), else one key for all.</summary>
        public string NoteKey { get; }

        /// <summary>The string key of a value's name.</summary>
        public string NameKeyOf(string value) => ValueKeyPrefix + "." + value;

        /// <summary>The string key of the note shown with a value held.</summary>
        public string NoteKeyOf(string value) => NoteKey ?? ValueKeyPrefix + "." + value + ".text";

        public bool Has(string value) => Array.IndexOf((string[])Values, value) >= 0;
    }

    /// <summary>
    /// The picture and control settings the page's Settings screen has beyond the language: the quality (levelmode/quality.js QUALITY_MODES), adaptive resolution
    /// (adaptres.js), motion blur (motionblur.js), the camera's breath, the follow camera's view (followcam.js CAMERA_VIEWS) and how the player attacks (fightui/
    /// FIGHT_UI_DESIGNS). Each is a pref (PrefKeys) holding the value's word, as the page's storage does; an unknown or absent one is the default.
    /// Applying them to the picture is the viewer's, to the controls the hub's: they read the pref.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>auto | high | low | phonelow (Low with the post cut to the colour grade and a plain upscale, for phones); default auto (the frame times pick).</summary>
        public static readonly DisplaySetting Quality = new DisplaySetting("quality", PrefKeys.Quality, new[] { "auto", "high", "low", "phonelow" }, "auto", "settings.quality", "settings.quality", null);

        /// <summary>on | off; default on.</summary>
        public static readonly DisplaySetting DynamicResolution = new DisplaySetting("dynres", PrefKeys.DynamicResolution, new[] { "on", "off" }, "on", "settings.dynres", "settings.dynres", null);

        /// <summary>off | subtle | cinematic; default subtle (the page's default on a desk; its phones and tablets start off, a Unity player has no such device here).</summary>
        public static readonly DisplaySetting MotionBlur = new DisplaySetting("motionblur", PrefKeys.MotionBlur, new[] { "off", "subtle", "cinematic" }, "subtle", "settings.motionblur", "settings.motionblur", null);

        /// <summary>on | off; default on, off when reduced motion is in force (motionblur.js breathDefault).</summary>
        public static readonly DisplaySetting CameraBreath = new DisplaySetting("breath", PrefKeys.CameraBreath, new[] { "on", "off" }, "on", "settings.breath", "settings.breath", null);

        /// <summary>full | soft; default full, soft when reduced motion is in force. The storm's lightning (the owner's brief, 12-25: "a setting to soften
        /// flashes"): soft is a quarter of each flash's height, a glow in the cloud; the thunder and the storm's course are the same.</summary>
        public static readonly DisplaySetting Flashes = new DisplaySetting("flashes", PrefKeys.Flashes, new[] { "full", "soft" }, "full", "settings.flashes", "settings.flashes", null);

        /// <summary>off | one (the man played) | two (and his opponent): whose clothes move as simulated cloth; default off.</summary>
        public static readonly DisplaySetting Cloth = new DisplaySetting("cloth", PrefKeys.Cloth, new[] { "off", "one", "two" }, "off", "settings.cloth", "settings.cloth", null);

        /// <summary>left | behind | right; default left.</summary>
        public static readonly DisplaySetting CameraView = new DisplaySetting("view", PrefKeys.CameraView, new[] { "left", "behind", "right" }, "left", "settings.view", "settings.view", null);

        /// <summary>target (Body) | buttons; default target. The names are `menu.controls.body` and `menu.controls.buttons`, the note one for both.</summary>
        public static readonly DisplaySetting Controls = new DisplaySetting("controls", PrefKeys.FightControls, new[] { "target", "buttons" }, "target", "settings.controls", "menu.controls", "menu.controls.title");

        /// <summary>1 to 7; default 4, the picture as it was made (<see cref="Comfort"/>). Unity's own, for the dark stories.</summary>
        public static readonly DisplaySetting Brightness = new DisplaySetting("brightness", PrefKeys.Brightness, new[] { "1", "2", "3", "4", "5", "6", "7" }, "4", "settings.brightness", "settings.brightness", "settings.brightness.text");

        /// <summary>The values a row offers: a PC has no use for the phone's lowest picture, unless it is what stands.</summary>
        public static IReadOnlyList<string> Offered(DisplaySetting setting, bool phone, string held)
        {
            if (setting != Quality || phone || held == "phonelow") return setting.Values;
            var values = new List<string>(setting.Values);
            values.Remove("phonelow");
            return values;
        }

        /// <summary>The settings in the page's order.</summary>
        public static readonly IReadOnlyList<DisplaySetting> All = new[] { Brightness, Quality, DynamicResolution, MotionBlur, Cloth, CameraBreath, Flashes, CameraView, Controls };

        /// <summary>The key of a Controls value's name (`target` is `menu.controls.body`).</summary>
        public static string ControlsNameKey(string value) => value == "target" ? "menu.controls.body" : "menu.controls.buttons";

        /// <summary>The key of a value's name for any setting.</summary>
        public static string NameKey(DisplaySetting setting, string value) => setting == Controls ? ControlsNameKey(value) : setting.NameKeyOf(value);

        /// <summary>The value kept, else the default (an unknown word is the default too, as the page treats it). `reducedMotion` turns the breath's default off and the flashes' soft.</summary>
        public static string Read(IPrefsStore store, DisplaySetting setting, bool reducedMotion = false)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (store.HasKey(setting.PrefKey))
            {
                string kept = store.GetString(setting.PrefKey);
                if (setting.Has(kept)) return kept;
            }
            if (reducedMotion && setting == Flashes) return "soft";
            return setting == CameraBreath && reducedMotion ? "off" : setting.Fallback;
        }

        /// <summary>Keeps a value; one the setting does not have is refused (false).</summary>
        public static bool Write(IPrefsStore store, DisplaySetting setting, string value)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (!setting.Has(value)) return false;
            store.SetString(setting.PrefKey, value);
            return true;
        }
    }
}
