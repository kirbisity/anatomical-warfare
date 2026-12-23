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
            _rows.Add(Row(_strings.T("settings.language"), null, new[] { "English", "中文" }, _strings.Lang == Lang.Zh ? 1 : 0, i => LangPicked?.Invoke(i == 1 ? Lang.Zh : Lang.En)));
            var options = new string[MotionOptions.Length];
            for (int i = 0; i < options.Length; i++) options[i] = MotionOptions[i].Pick(_strings.Lang);
            _rows.Add(Row(MotionTitle.Pick(_strings.Lang), MotionNote.Pick(_strings.Lang), options, (int)_motion, i =>
            {
                _motion = (MotionSetting)i;
                MotionPicked?.Invoke(_motion);
                Bind();
            }));
            foreach (DisplaySetting setting in DisplaySettings.All) _rows.Add(DisplayRow(setting));
            VisualElement keys = KeysSection?.Invoke(_strings);
            if (keys != null) _rows.Add(keys);
            VisualElement audio = AudioSection?.Invoke(_strings);
            if (audio != null) _rows.Add(audio);
            VisualElement hitFeel = HitFeelSection?.Invoke(_strings);
            if (hitFeel != null) _rows.Add(hitFeel);
            var bench = new Button { text = BenchLabel.Pick(_strings.Lang), name = "bench-open" };
            bench.RemoveFromClassList(Button.ussClassName);
            bench.AddToClassList("option");
            bench.clicked += () => BenchChosen?.Invoke();
            _rows.Add(bench);
            var face = new Button { text = FaceLabel.Pick(_strings.Lang), name = "face-open" };
            face.RemoveFromClassList(Button.ussClassName);
            face.AddToClassList("option");
            face.clicked += () => FaceChosen?.Invoke();
            _rows.Add(face);
        }

        // One of the page's quality-row sections: the title, the values as a segmented choice, the note of the value held.
        private VisualElement DisplayRow(DisplaySetting setting)
        {
            string held = _read(setting);
            var options = new string[setting.Values.Count];
            int on = 0;
            for (int i = 0; i < options.Length; i++)
            {
                options[i] = _strings.T(DisplaySettings.NameKey(setting, setting.Values[i]));
                if (setting.Values[i] == held) on = i;
            }
            VisualElement row = Row(_strings.T(setting.TitleKey), _strings.T(setting.NoteKeyOf(held)), options, on, i =>
            {
                DisplayPicked?.Invoke(setting, setting.Values[i]);
                Bind();
            });
            row.name = "row-" + setting.Id;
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
