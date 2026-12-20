using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The Hit feel section of Settings (the page's hitFeelPanel, hitfeelview.js): each effect a switch and an intensity slider (0..200%, steps of 5), kept as they change
    /// (<see cref="HitFeelPrefs.Save"/>: hitfeel.js saveHitFeel) in the one settings object the fight reads, so the next blow feels the change. The menu cannot see the
    /// fight's feel, so this is handed to <see cref="SettingsScreen.HitFeelSection"/> before any scene loads (as <see cref="AudioSettingsRows"/> is).
    /// Only the effects the Unity fight draws are offered: <see cref="Shown"/>. The page's Vibration and Body thump have no counterpart here yet (no haptics, no thump
    /// sound), so they are kept in the settings as the page keeps them but not shown (a switch that changes nothing is not offered).
    /// </summary>
    public static class HitFeelSettingsRows
    {
        /// <summary>The effects shown, in HITFEEL.effects' order: those the fight reads (LiveFeel, ImpactFx, BladeTrail, LiveExtras).</summary>
        public static readonly IReadOnlyList<string> Shown = new[] { "kick", "hitStop", "puff", "vignette", "dim", "fov", "sparks", "trail", "screen", "frame" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SettingsScreen.HitFeelSection = Build;

        private static VisualElement Build(Strings strings)
        {
            HitFeelSettings settings = HitFeelPrefs.Current;
            var section = new VisualElement { name = "row-hitfeel" };
            section.AddToClassList("row-block");
            var title = new Label(strings.T("settings.hitfeel").ToUpperInvariant());
            title.AddToClassList("row-title");
            section.Add(title);
            foreach (string effect in Shown)
            {
                string name = effect;
                string label = strings.T("settings.hitfeel.effect." + name);
                var line = new VisualElement { name = "hitfeel-" + name, tooltip = strings.T("settings.hitfeel.effect." + name + ".note") };
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;
                line.style.marginBottom = 6;
                var box = new Toggle(label) { value = settings.On(name), name = "hitfeel-on-" + name };
                box.style.width = 190;
                box.style.marginBottom = 0;
                var slider = new SliderInt(0, (int)(HitFeelSettings.MostIntensity * 100)) { value = Mathf.RoundToInt((float)settings.Intensity(name) * 100f), name = "hitfeel-intensity-" + name };
                slider.style.flexGrow = 1;
                slider.SetEnabled(box.value);
                var shown = new Label(slider.value + "%");
                shown.AddToClassList("row-note");
                shown.style.width = 48;
                shown.style.marginBottom = 0;
                shown.style.unityTextAlign = TextAnchor.MiddleRight;
                // (the percentage greys with its slider when the switch is off)
                shown.SetEnabled(box.value);
                box.RegisterValueChangedCallback(e =>
                {
                    settings.SetOn(name, e.newValue);
                    slider.SetEnabled(e.newValue);
                    shown.SetEnabled(e.newValue);
                    HitFeelPrefs.Save();
                });
                slider.RegisterValueChangedCallback(e =>
                {
                    // (the page's slider steps by 5)
                    int stepped = Mathf.RoundToInt(e.newValue / 5f) * 5;
                    if (stepped != e.newValue) { slider.SetValueWithoutNotify(stepped); }
                    shown.text = stepped + "%";
                    settings.SetIntensity(name, stepped / 100.0);
                    HitFeelPrefs.Save();
                });
                line.Add(box);
                line.Add(slider);
                line.Add(shown);
                section.Add(line);
            }
            var note = new Label(strings.T("settings.hitfeel.game"));
            note.AddToClassList("row-note");
            section.Add(note);
            return section;
        }
    }
}
