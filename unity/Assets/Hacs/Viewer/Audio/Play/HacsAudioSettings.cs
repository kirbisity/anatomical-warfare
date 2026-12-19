using System;
using System.Globalization;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The page's sound settings (engine.js AUDIO_SETTINGS: master 0.8, effects 1, ambience 0.8, music 0.6, voices 1, speakers null, muted false),
    /// kept as the page keeps them (its localStorage key 'gladiator-audio', the same JSON) in PlayerPrefs; and the port's own switch, the page mix
    /// (A/B against the Unity rendering), kept under its own key. A bus's level is its slider; master and mute are over every bus.
    /// </summary>
    public sealed class HacsAudioSettings
    {
        public const string Key = Hacs.Prefs.PrefKeys.Audio, PageMixKey = Hacs.Prefs.PrefKeys.AudioPageMix;

        private sealed class PlayerPrefsStore : Hacs.Prefs.IPrefsStore
        {
            public bool HasKey(string key) => PlayerPrefs.HasKey(key);
            public string GetString(string key) => PlayerPrefs.GetString(key, "");
            public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
            public int GetInt(string key) => PlayerPrefs.GetInt(key, 0);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        }

        public float Master = 0.8f, Effects = 1, Ambience = 0.8f, Music = 0.6f, Voices = 1;
        /// <summary>The page's `speakers`: null for the machine's own (HRTF on a desktop), true for stereo speakers, false for headphones.</summary>
        public bool? Speakers;
        public bool Muted;
        /// <summary>The page mix: the page's own placement (its stereo pan by azimuth, its behind-dulling, its open-air tail) instead of Unity's 3D sources.</summary>
        public bool PageMix;

        /// <summary>A bus's slider (engine.js buses: effects, voices, ambience, music).</summary>
        public float Bus(string bus)
        {
            switch (bus)
            {
                case "voices": return Voices;
                case "ambience": return Ambience;
                case "music": return Music;
                default: return Effects;
            }
        }

        /// <summary>What every source is multiplied by: the master, or silence when muted.</summary>
        public float Out => Muted ? 0 : Mathf.Clamp01(Master);

        /// <summary>The settings kept (over the defaults), as engine.js loadAudioSettings reads them; the command line's -mute and -pagemix over them.</summary>
        public static HacsAudioSettings Load()
        {
            var settings = new HacsAudioSettings();
            Hacs.Prefs.PrefKeys.Migrate(new PlayerPrefsStore()); // the old keys' copy, before any read (idempotent; the menu does it too)
            try
            {
                string kept = PlayerPrefs.GetString(Key, null);
                if (!string.IsNullOrEmpty(kept)) settings.Read(AudioJson.Parse(kept));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[audio] the kept sound settings could not be read (" + e.Message + "): the page's defaults");
            }
            settings.PageMix = PlayerPrefs.GetInt(PageMixKey, 0) != 0;
            foreach (string arg in global::Hacs.Prefs.EditorArgs.Get())
            {
                if (arg == "-pagemix") settings.PageMix = true;
                else if (arg == "-unitymix") settings.PageMix = false;
                else if (arg == "-mute") settings.Muted = true;
            }
            return settings;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, ToJson());
            PlayerPrefs.SetInt(PageMixKey, PageMix ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void Read(AudioJson kept)
        {
            Master = Slider(kept, "master", Master);
            Effects = Slider(kept, "effects", Effects);
            Ambience = Slider(kept, "ambience", Ambience);
            Music = Slider(kept, "music", Music);
            Voices = Slider(kept, "voices", Voices);
            AudioJson speakers = kept["speakers"];
            Speakers = speakers != null && speakers.Kind == AudioJsonKind.Bool ? speakers.Bool : (bool?)null;
            AudioJson muted = kept["muted"];
            if (muted != null && muted.Kind == AudioJsonKind.Bool) Muted = muted.Bool;
        }

        private static float Slider(AudioJson kept, string key, float absent)
        {
            double value = kept.Num(key);
            return double.IsNaN(value) ? absent : Mathf.Clamp01((float)value);
        }

        /// <summary>The page's JSON (engine.js saveAudioSettings: JSON.stringify of the settings).</summary>
        public string ToJson()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return "{\"master\":" + Master.ToString("R", c) + ",\"effects\":" + Effects.ToString("R", c) + ",\"ambience\":" + Ambience.ToString("R", c) + ",\"music\":" + Music.ToString("R", c) +
                ",\"voices\":" + Voices.ToString("R", c) + ",\"speakers\":" + (Speakers.HasValue ? (Speakers.Value ? "true" : "false") : "null") + ",\"muted\":" + (Muted ? "true" : "false") + "}";
        }
    }
}
