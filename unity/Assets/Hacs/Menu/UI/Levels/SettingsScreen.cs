using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The rows of the page's Settings that the Unity menu has (menu.js settings()): the language (English or Chinese, the page's `settings.language`), the
    /// reduced-motion choice (Auto follows the system, as `prefers-reduced-motion` does on the page; the player can also set it), the picture, camera and controls
    /// rows (<see cref="DisplaySettings"/>), the sound mixer (made by the player's assembly, which sees the sound: <see cref="AudioSection"/>), the hit feel (<see cref="HitFeelSection"/>), and the buttons to the
    /// test bench and the face screen. Each takes effect at once; the router stores them (the mixer keeps its own).
    /// </summary>
    public sealed class SettingsScreen : IDisposable
    {
        private readonly Strings _strings;
        private readonly ScreenHead _head;
        private readonly VisualElement _rows;
        private MotionSetting _motion;
        private readonly bool _systemReduced;
        private readonly Func<DisplaySetting, string> _read;

        // The bench link: the page's button opens the sound bench (settings.bench), which Unity has no counterpart of; this port's opens the test bench, so its words are its own.
        private static readonly Localized BenchLabel = new Localized("Open the test bench", "打开测试台");

        // The words of the motion row: the page has none (it only follows the system), so they are this port's, in both languages.
        private static readonly Localized FaceLabel = new Localized("My face", "我的面孔");

        private static readonly Localized MotionTitle = new Localized("Reduced motion", "减弱动态效果");
        private static readonly Localized MotionNote = new Localized("Still pictures and no embers behind the menus. Auto follows the system's setting.", "菜单背景只显示静止画面，没有火星。“自动”跟随系统设置。");
        private static readonly Localized[] MotionOptions =
        {
            new Localized("Auto", "自动"), new Localized("Reduced", "减弱"), new Localized("Full", "完整"),
        };

        /// <summary>
        /// The sound mixer's section (the page's Audio: master, effects, voices, ambience, music, speakers, mute), made by the player's assembly (this one cannot see the
        /// sound) from the strings, null where there is none. Set once before the menu opens; read each time the rows are drawn.
        /// </summary>
        public static Func<Strings, VisualElement> AudioSection;

        /// <summary>
        /// The Hit feel section (the page's hitFeelPanel: each effect a switch and an intensity), made by the player's assembly (this one cannot see the fight's feel) from the
        /// strings, null where there is none. Set once before the menu opens; read each time the rows are drawn.
        /// </summary>
        public static Func<Strings, VisualElement> HitFeelSection;

        /// <summary>The step the quality "auto" stands at on this machine ("high", "medium", "low"), told by the player's assembly; null: not told (a phone).</summary>
        public static Func<string> AutoNow;

        /// <summary>The fight's keys and the battle screen's choices, made by the player's assembly (this one cannot see the fight's input), null where there is none.</summary>
        public static Func<Strings, VisualElement> KeysSection;

        public SettingsScreen(VisualTreeAsset layout, Strings strings, MotionSetting motion, bool systemReduced, Func<DisplaySetting, string> read = null)
        {
            _read = read ?? (setting => setting.Fallback);
            _strings = strings;
            _motion = motion;
            _systemReduced = systemReduced;
            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _rows = Root.Q("rows");
            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _head.Layout(e.newRect.width, e.newRect.height);
                Root.Q("body").style.marginTop = ScreenLayout.Gap(e.newRect.width, e.newRect.height);
            });
            _strings.LangChanged += Bind;
            Bind();
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>A language was picked.</summary>
        public event Action<Lang> LangPicked;

        /// <summary>A motion setting was picked.</summary>
        public event Action<MotionSetting> MotionPicked;

        /// <summary>A picture or controls choice was picked: the setting and its value (the router keeps it in the prefs).</summary>
        public event Action<DisplaySetting, string> DisplayPicked;

        /// <summary>The test-bench button was pressed.</summary>
        public event Action BenchChosen;

        /// <summary>The "My face" button was pressed (the face customiser: the player's assembly opens it).</summary>
        public event Action FaceChosen;

        public void Dispose() => _strings.LangChanged -= Bind;

        private void Bind()
        {
            _head.Bind(_strings.T("menu.home.settings"), null);
            _rows.Clear();
            // (forty rows in one column: five short pages instead, each named after what it holds, "tab-" and the key)
            var bar = new VisualElement { name = "settings-tabs" }.Pad(PadMarks.Tabs);
            bar.AddToClassList("options");
            bar.style.marginBottom = 14;
            bar.style.justifyContent = Justify.Center;
            _rows.Add(bar);
            VisualElement game = Tab(bar, "game"), picture = Tab(bar, "picture"), controls = Tab(bar, "controls"), sound = Tab(bar, "sound"), feel = Tab(bar, "feel");
            game.Add(Row(_strings.T("settings.language"), null, new[] { "English", "中文" }, _strings.Lang == Lang.Zh ? 1 : 0, i => LangPicked?.Invoke(i == 1 ? Lang.Zh : Lang.En)));
            var options = new string[MotionOptions.Length];
            for (int i = 0; i < options.Length; i++) options[i] = MotionOptions[i].Pick(_strings.Lang);
            VisualElement motion;
            game.Add(motion = Row(MotionTitle.Pick(_strings.Lang), MotionNote.Pick(_strings.Lang), options, (int)_motion, i =>
            {
                _motion = (MotionSetting)i;
                MotionPicked?.Invoke(_motion);
                Bind();
            }));
            motion.name = "row-motion";
            foreach (DisplaySetting setting in DisplaySettings.All) (setting == DisplaySettings.Controls || setting == DisplaySettings.CameraView ? controls : picture).Add(DisplayRow(setting));
            VisualElement keys = KeysSection?.Invoke(_strings);
            if (keys != null) controls.Add(keys);
            VisualElement audio = AudioSection?.Invoke(_strings);
            if (audio != null) sound.Add(audio);
            VisualElement hitFeel = HitFeelSection?.Invoke(_strings);
            if (hitFeel != null) feel.Add(hitFeel);
            var bench = new Button { text = BenchLabel.Pick(_strings.Lang), name = "bench-open" };
            bench.RemoveFromClassList(Button.ussClassName);
            bench.AddToClassList("option");
            bench.clicked += () => BenchChosen?.Invoke();
            game.Add(bench);
            var face = new Button { text = FaceLabel.Pick(_strings.Lang), name = "face-open" };
            face.RemoveFromClassList(Button.ussClassName);
            face.AddToClassList("option");
            face.clicked += () => FaceChosen?.Invoke();
            face.style.marginTop = 8;
            game.Add(face);
            // (a build with no sound or feel of its own has no page for it)
            foreach (VisualElement page in new[] { game, picture, controls, sound, feel }) if (page.childCount == 0) bar.Q<Button>("show-" + page.name).style.display = DisplayStyle.None;
            ShowTab(_tab);
        }

        // The page last looked at, kept while the game runs (a choice draws the rows again, and Back and in again finds it).
        private static string _tab = "game";

        private VisualElement Tab(VisualElement bar, string key)
        {
            var page = new VisualElement { name = "tab-" + key };
            page.AddToClassList("settings-tab");
            var button = new Button(() => { ShowTab(key); Root.Q<ScrollView>("settings").scrollOffset = Vector2.zero; }) { name = "show-tab-" + key, text = HudWords.Of(_strings.Lang, "tab." + key) };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("option");
            button.style.marginBottom = 6;
            bar.Add(button);
            _rows.Add(page);
            return page;
        }

        /// <summary>Opens one of the pages: "game", "picture", "controls", "sound" or "feel".</summary>
        public void ShowTab(string key)
        {
            _tab = key;
            // (the controls have two books and a picture side by side: the head's width, the others a column to read)
            _rows.style.maxWidth = key == "controls" ? 980f : new StyleLength(StyleKeyword.Null);
            foreach (VisualElement page in _rows.Query(className: "settings-tab").ToList())
            {
                bool on = page.name == "tab-" + key;
                page.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                _rows.Q<Button>("show-" + page.name).EnableInClassList("on", on);
            }
        }

        // One of the page's quality-row sections: the title, the values as a segmented choice, the note of the value held.
        private VisualElement DisplayRow(DisplaySetting setting)
        {
            string held = _read(setting);
            IReadOnlyList<string> values = DisplaySettings.Offered(setting, Application.isMobilePlatform, held);
            var options = new string[values.Count];
            int on = 0;
            for (int i = 0; i < options.Length; i++)
            {
                options[i] = _strings.T(DisplaySettings.NameKey(setting, values[i]));
                if (values[i] == held) on = i;
            }
            string note = _strings.T(setting.NoteKeyOf(held));
            // (what auto has come to on this machine: said here, never in a fight)
            string auto = setting == DisplaySettings.Quality && held == "auto" ? AutoNow?.Invoke() : null;
            if (auto != null) note += " " + HudWords.Of(_strings.Lang, "quality.auto." + auto);
            VisualElement row = Row(_strings.T(setting.TitleKey), note, options, on, i =>
            {
                DisplayPicked?.Invoke(setting, values[i]);
                Bind();
            });
            row.name = "row-" + setting.Id;
            // (the brightness by its test picture, between the note that says what to see and the steps)
            if (setting == DisplaySettings.Brightness) row.Insert(row.childCount - 1, new BrightnessMarks(held) { style = { marginBottom = 12 } });
            return row;
        }

        private static VisualElement Row(string title, string note, IReadOnlyList<string> options, int on, Action<int> pick)
        {
            var row = new VisualElement();
            row.AddToClassList("row-block");
            row.Add(Text("row-title", title.ToUpperInvariant()));
            if (!string.IsNullOrEmpty(note)) row.Add(Text("row-note", note));
            var choices = new VisualElement();
            choices.AddToClassList("options");
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var button = new Button { text = options[i] };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("option");
                button.EnableInClassList("on", i == on);
                button.clicked += () => pick(index);
                choices.Add(button);
            }
            row.Add(choices);
            return row;
        }

        private static Label Text(string className, string text)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
