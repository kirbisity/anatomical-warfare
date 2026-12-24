using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A roster as a picker over the creator (the web's unit, weapon and armour roster pickers): the roster's own filters as rows of chips ("all" and each option), the
    /// entries that pass them as a list, one tap to pick. The roster's data is <see cref="RosterView{T}"/>, the same the roster pages show; what an entry says of
    /// itself is the caller's (<paramref name="describe"/>), what may be picked its <paramref name="allow"/>.
    /// </summary>
    internal sealed class CreatorPicker
    {
        private readonly Strings _strings;
        private readonly VisualElement _filters, _list;
        private readonly Label _title;
        private readonly Button _close;
        private readonly Dictionary<string, string> _picked = new Dictionary<string, string>();
        private Action _redraw;

        public CreatorPicker(Strings strings)
        {
            _strings = strings;
            Root = new VisualElement { name = "creator-picker" }.Pad(PadMarks.Modal);
            Root.StretchToParentSize();
            Root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 0.98f);
            Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 24;
            Root.style.display = DisplayStyle.None;
            _title = new Label { name = "picker-title" };
            _title.style.color = CreatorWidgets.Gold;
            _title.style.fontSize = 22;
            _filters = new VisualElement { name = "picker-filters" };
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "picker-list" };
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.flexBasis = 0;
            scroll.style.marginTop = 8;
            _list = scroll.contentContainer;
            _close = CreatorWidgets.Flat("picker-close").Pad(PadMarks.Back);
            _close.clicked += Close;
            _close.style.alignSelf = Align.FlexStart;
            _close.style.marginTop = 10;
            Root.Add(_title);
            Root.Add(_filters);
            Root.Add(scroll);
            Root.Add(_close);
        }

        public VisualElement Root { get; }

        public bool IsOpen => Root.style.display != DisplayStyle.None;

        public void Close()
        {
            Root.style.display = DisplayStyle.None;
            _redraw = null;
        }

        /// <summary>Draws the picker again (the language changed).</summary>
        public void Redraw() => _redraw?.Invoke();

        /// <summary>
        /// Opens over <paramref name="view"/>: <paramref name="describe"/> gives an entry's line, <paramref name="allow"/> says which may be picked (the rest are not
        /// listed), <paramref name="chosen"/> the entry shown as worn, and <paramref name="picked"/> hears the one tapped (the picker closes).
        /// </summary>
        public void Open<T>(string title, RosterView<T> view, Func<T, string> describe, Func<T, bool> allow, string chosen, Action<T> picked) where T : RosterEntry
        {
            _picked.Clear();
            foreach (RosterFilter filter in view.Filters) _picked[filter.Key] = "all"; // js-for-of
            _redraw = () => Draw(title, view, describe, allow, chosen, picked);
            Root.style.display = DisplayStyle.Flex;
            _redraw();
        }

        private void Draw<T>(string title, RosterView<T> view, Func<T, string> describe, Func<T, bool> allow, string chosen, Action<T> picked) where T : RosterEntry
        {
            _title.text = title;
            _close.text = _strings.T("common.back");
            _filters.Clear();
            foreach (RosterFilter filter in view.Filters) // js-for-of
            {
                if (filter.Options.Count < 2) continue;
                string key = filter.Key;
                string what = _strings.T(filter.LabelKey);
                VisualElement row = CreatorWidgets.Row();
                var label = new Label(what);
                label.style.color = CreatorWidgets.Dim;
                label.style.minWidth = 90;
                label.style.alignSelf = Align.Center;
                row.Add(label);
                row.Add(CreatorWidgets.Chip("filter-" + key + "-all", _strings.T("roster.all", new Dictionary<string, string> { ["what"] = what }), _picked[key] == "all", () => { _picked[key] = "all"; Draw(title, view, describe, allow, chosen, picked); }));
                foreach (RosterOption option in filter.Options) // js-for-of
                {
                    string value = option.Value;
                    string words = option.UiKey != null ? _strings.T(option.UiKey) : _strings.Name(option.Name);
                    row.Add(CreatorWidgets.Chip("filter-" + key + "-" + value, words, _picked[key] == value, () => { _picked[key] = value; Draw(title, view, describe, allow, chosen, picked); }));
                }
                _filters.Add(row);
            }
            _list.Clear();
            int shown = 0;
            foreach (T entry in view.Filtered(_picked)) // js-for-of
            {
                if (!allow(entry)) continue;
                T each = entry;
                Button line = CreatorWidgets.Chip("pick-" + entry.Id, describe(entry), entry.Id == chosen, () => { Close(); picked(each); });
                line.style.fontSize = 14;
                line.style.unityTextAlign = TextAnchor.MiddleLeft;
                line.style.marginRight = 0;
                _list.Add(line);
                shown++;
            }
            if (shown == 0) _list.Add(CreatorWidgets.Note("—"));
        }
    }
}
