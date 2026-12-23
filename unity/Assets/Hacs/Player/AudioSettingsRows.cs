using System;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The Audio section of Settings (the page's audioMixer, audio/controls.js): a slider each for master, effects, voices, ambience and music, the Speakers choice and
    /// Mute, kept as they change in the page's own sound settings (<see cref="HacsAudioSettings"/> Load and Save; the next fight reads them). The menu cannot see the
    /// sound, so this is handed to <see cref="SettingsScreen.AudioSection"/> before any scene loads (as FaceLauncher is). The silent runs stay silent: the settings
    /// are only read and written here, the defaults are the page's, and with `-mute` on the command line the section shows the mute and keeps nothing (the run's mute
    /// is not the player's choice to store).
    /// </summary>
    public static class AudioSettingsRows
    {
        private static readonly (string Name, string Key)[] Levels =
        {
            ("master", "settings.audio.master"), ("effects", "settings.audio.effects"), ("voices", "settings.audio.voices"),
            ("ambience", "settings.audio.ambience"), ("music", "settings.audio.music"),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SettingsScreen.AudioSection = Build;

        /// <summary>One slider's level by name (engine.js buses and master).</summary>
        public static float Get(HacsAudioSettings settings, string name)
        {
            switch (name)
            {
                case "master": return settings.Master;
                case "effects": return settings.Effects;
                case "voices": return settings.Voices;
                case "ambience": return settings.Ambience;
                default: return settings.Music;
            }
        }

        /// <summary>Sets one slider's level by name, held to 0..1.</summary>
        public static void Set(HacsAudioSettings settings, string name, float value)
        {
            value = Mathf.Clamp01(value);
            switch (name)
            {
                case "master": settings.Master = value; break;
                case "effects": settings.Effects = value; break;
                case "voices": settings.Voices = value; break;
                case "ambience": settings.Ambience = value; break;
                default: settings.Music = value; break;
            }
        }

        private static bool CommandLineMute()
        {
            foreach (string arg in Hacs.Prefs.EditorArgs.Get()) if (arg == "-mute") return true;
            return false;
        }

        private static VisualElement Build(Strings strings)
        {
            // (in a fight, its own settings, so a slider is heard at once)
            HacsAudioSettings settings = HacsAudio.Current != null && HacsAudio.Current.Settings != null ? HacsAudio.Current.Settings : HacsAudioSettings.Load();
            bool keep = !CommandLineMute();
            void Save() { if (keep) settings.Save(); }

            var section = new VisualElement { name = "row-audio" };
            section.AddToClassList("row-block");
            var title = new Label(strings.T("settings.audio").ToUpperInvariant());
            title.AddToClassList("row-title");
            section.Add(title);
            foreach ((string name, string key) in Levels)
            {
                string level = name;
                var line = new VisualElement { name = "audio-" + level };
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;
                line.style.marginBottom = 6;
                var words = new Label(strings.T(key));
                words.AddToClassList("row-note");
                words.style.width = 110;
                words.style.marginBottom = 0;
                var slider = new SliderInt(0, 100) { value = Mathf.RoundToInt(Get(settings, level) * 100f) };
                slider.style.flexGrow = 1;
                var shown = new Label(slider.value + "%");
                shown.AddToClassList("row-note");
                shown.style.width = 48;
                shown.style.marginBottom = 0;
                shown.style.unityTextAlign = TextAnchor.MiddleRight;
                slider.RegisterValueChangedCallback(e =>
                {
                    shown.text = e.newValue + "%";
                    Set(settings, level, e.newValue / 100f);
                    Save();
                });
                line.Add(words);
                line.Add(slider);
                line.Add(shown);
                section.Add(line);
            }
            var note = new Label();
            note.AddToClassList("row-note");
            void Explain(bool speakers) => note.text = strings.T(speakers ? "settings.audio.speakersOn" : "settings.audio.speakersOff");
            var toggles = new VisualElement();
            toggles.AddToClassList("options");
            var speakersBox = new Toggle(strings.T("settings.audio.speakers")) { value = settings.Speakers == true, name = "audio-speakers" };
            speakersBox.RegisterValueChangedCallback(e =>
            {
                settings.Speakers = e.newValue;
                Explain(e.newValue);
                Save();
            });
            var muteBox = new Toggle(strings.T("settings.audio.mute")) { value = settings.Muted, name = "audio-mute" };
            muteBox.RegisterValueChangedCallback(e =>
            {
                settings.Muted = e.newValue;
                Save();
            });
            muteBox.SetEnabled(keep);
            Explain(speakersBox.value);
            toggles.Add(speakersBox);
            toggles.Add(muteBox);
            section.Add(toggles);
            section.Add(note);
            return section;
        }
    }
}
