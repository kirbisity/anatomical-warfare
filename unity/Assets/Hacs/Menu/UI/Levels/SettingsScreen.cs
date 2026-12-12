using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The rows of the page's Settings that the Unity menu has (menu.js settings(); the rest of that screen is the next slices'): the language (English or Chinese,
    /// the page's `settings.language`) and the reduced-motion choice (Auto follows the system, as `prefers-reduced-motion` does on the page; the player can also set it).
    /// Both take effect at once; the router stores them.
    /// </summary>
    public sealed class SettingsScreen : IDisposable
    {
        private readonly Strings _strings;
        private readonly ScreenHead _head;
        private readonly VisualElement _rows;
        private MotionSetting _motion;
        private readonly bool _systemReduced;

        // The words of the motion row: the page has none (it only follows the system), so they are this port's, in both languages.
        private static readonly Localized MotionTitle = new Localized("Reduced motion", "减弱动态效果");
        private static readonly Localized MotionNote = new Localized("Still pictures and no embers behind the menus. Auto follows the system's setting.", "菜单背景只显示静止画面，没有火星。“自动”跟随系统设置。");
        private static readonly Localized[] MotionOptions =
        {
            new Localized("Auto", "自动"), new Localized("Reduced", "减弱"), new Localized("Full", "完整"),
        };

        public SettingsScreen(VisualTreeAsset layout, Strings strings, MotionSetting motion, bool systemReduced)
        {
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
