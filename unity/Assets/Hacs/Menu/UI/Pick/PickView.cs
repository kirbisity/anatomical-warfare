using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A choice in two steps, the one way a unit, an armour, a helm or a weapon is picked anywhere: the groups (peoples, or classes of weapon), then the entries of the
    /// group pressed, a long group in parts. It opens on the group of what is chosen. What the groups are is <see cref="PickBook"/>'s; this only draws a <see cref="PickList"/>.
    /// Beside each other where there is width, the groups over the entries where there is not (or always, <c>stacked</c>); every target is a finger's size.
    /// </summary>
    public sealed class PickView : VisualElement
    {
        private const float Finger = 44f, SideFrom = 560f;

        private readonly Strings _strings;
        private readonly PickList _list;
        private readonly PortraitSheets _portraits;
        private readonly Func<PickEntry, VisualElement> _card;
        private readonly Action<string> _picked;
        private readonly bool _stacked;
        private readonly ScrollView _rail, _entries;
        private readonly VisualElement _groups, _parts;
        private readonly List<Button> _groupButtons = new List<Button>();
        private string _chosen;
        private int _group, _part;

        /// <param name="card">Draws an entry in place of the picker's own line (the setup's unit cards, a roster's cards); it is then the caller's to press.</param>
        /// <param name="stacked">The groups over the entries whatever the width (a narrow panel), and no scrolling of its own.</param>
        public PickView(Strings strings, PickList list, string chosen, Action<string> picked, PortraitSheets portraits = null, Func<PickEntry, VisualElement> card = null, bool stacked = false)
        {
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _list = list ?? throw new ArgumentNullException(nameof(list));
            _chosen = chosen;
            _picked = picked;
            _portraits = portraits;
            _card = card;
            _stacked = stacked;
            name = "pick-view";
            style.flexGrow = stacked ? 0 : 1;
            style.flexShrink = stacked ? 0 : 1;
            style.minHeight = 0;

            _groups = Wrapped("pick-groups").Pad(PadMarks.Tabs);
            _parts = Wrapped("pick-parts");
            Entries = new VisualElement { name = "pick-entries" };
            if (stacked)
            {
                Add(_groups);
                Add(_parts);
                Add(Entries);
            }
            else
            {
                _rail = Scroll("pick-rail");
                _rail.Add(_groups);
                Add(_rail);
                _entries = Scroll("pick-list");
                _entries.Add(_parts);
                _entries.Add(Entries);
                _entries.style.flexGrow = 1;
                _entries.style.flexBasis = 0;
                Add(_entries);
                Lay(false);
                RegisterCallback<GeometryChangedEvent>(e => Lay(e.newRect.width >= SideFrom));
            }
            _list.Find(chosen, out _group, out _part);
            DrawGroups();
            DrawEntries();
        }

        /// <summary>What holds the entries now shown.</summary>
        public VisualElement Entries { get; }

        /// <summary>Another group or part was opened: the entries were drawn anew.</summary>
        public event Action Opened;

        public PickGroup Group => _group < _list.Groups.Count ? _list.Groups[_group] : null;

        /// <summary>Opens the group (and part) that holds the entry, and marks it as the one chosen.</summary>
        public void Choose(string id)
        {
            _chosen = id;
            if (_list.Find(id, out int group, out int part)) { _group = group; _part = part; }
            MarkGroups();
            DrawEntries();
        }

        /// <summary>Opens a group by its place (what a press on it does).</summary>
        public void OpenGroup(int at)
        {
            _group = at;
            _part = 0;
            if (_list.Find(_chosen, out int group, out int part) && group == at) _part = part;
            MarkGroups();
            DrawEntries();
        }

        private void OpenPart(int at)
        {
            _part = at;
            DrawEntries();
        }

        private void Lay(bool side)
        {
            style.flexDirection = side ? FlexDirection.Row : FlexDirection.Column;
            bool one = _list.Groups.Count < 2;
            _rail.style.display = one ? DisplayStyle.None : DisplayStyle.Flex;
            _rail.style.width = side ? Length.Percent(38f) : Length.Percent(100f);
            _rail.style.maxWidth = side ? 520 : new StyleLength(StyleKeyword.None);
            _rail.style.maxHeight = side ? new StyleLength(StyleKeyword.None) : Length.Percent(40f);
            _rail.style.flexShrink = 0;
            _rail.style.marginRight = side ? 14 : 0;
            _rail.style.marginBottom = side ? 0 : 8;
        }

        private static ScrollView Scroll(string called)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = called, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.minHeight = 0;
            return scroll;
        }

        private static VisualElement Wrapped(string called)
        {
            VisualElement row = CreatorWidgets.Row();
            row.name = called;
            return row;
        }

        private static Button Key(string called, string text, Action pressed)
        {
            Button button = CreatorWidgets.Chip(called, text, false, pressed);
            button.style.minHeight = Finger;
            button.style.maxWidth = Length.Percent(100f);
            button.style.whiteSpace = WhiteSpace.Normal;
            return button;
        }

        private static void Mark(Button button, bool on)
        {
            button.style.backgroundColor = on ? CreatorWidgets.On : CreatorWidgets.Off;
            button.style.color = on ? CreatorWidgets.OnInk : CreatorWidgets.Gold;
            button.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
            button.EnableInClassList(PadMarks.On, on);
        }

        private void DrawGroups()
        {
            _groups.style.display = _list.Groups.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            string heading = null;
            for (int i = 0; i < _list.Groups.Count; i++)
            {
                int at = i;
                PickGroup group = _list.Groups[i];
                string under = group.Heading(_strings);
                if (under != null && under != heading && !_stacked)
                {
                    Label word = CreatorWidgets.Note(under);
                    word.style.width = Length.Percent(100f);
                    word.style.marginTop = 6;
                    _groups.Add(word);
                }
                heading = under;
                Button button = Key("group-" + group.Key, group.Label(_strings) + "  " + group.Count, () => OpenGroup(at));
                _groupButtons.Add(button);
                _groups.Add(button);
            }
            MarkGroups();
        }

        private void MarkGroups()
        {
            for (int i = 0; i < _groupButtons.Count; i++) Mark(_groupButtons[i], i == _group);
        }

        private void DrawEntries()
        {
            _parts.Clear();
            Entries.Clear();
            if (_entries != null) _entries.scrollOffset = Vector2.zero;
            PickGroup group = Group;
            if (group == null) { Entries.Add(CreatorWidgets.Note("—")); return; }
            for (int i = 0; group.Parts.Count > 1 && i < group.Parts.Count; i++)
            {
                int at = i;
                Button part = Key("part-" + i, group.Parts[i].Label(_strings) + "  " + group.Parts[i].Entries.Count, () => OpenPart(at));
                Mark(part, i == _part);
                _parts.Add(part);
            }
            foreach (PickEntry entry in group.Parts[_part].Entries) Entries.Add(_card != null ? _card(entry) : Line(entry));
            Opened?.Invoke();
            VisualElement on = Entries.Q(className: PadMarks.First);
            // (nothing chosen yet: a pad starts on the first entry; the shoulders, or a step to the side, are the groups)
            if (on == null && _entries != null) Entries.Q<Button>()?.Pad(PadMarks.First);
            if (on != null && _entries != null) on.RegisterCallbackOnce<GeometryChangedEvent>(_ => { if (on.panel != null) _entries.ScrollTo(on); });
        }

        private VisualElement Line(PickEntry entry)
        {
            bool on = entry.Id == _chosen;
            Button line = Key("pick-" + entry.Id, "", () => _picked?.Invoke(entry.Id));
            Mark(line, on);
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.marginRight = 0;
            if (on) line.Pad(PadMarks.First);
            if (_portraits != null && entry.PortraitKey != null)
            {
                var picture = new VisualElement { name = "pick-picture", pickingMode = PickingMode.Ignore };
                picture.style.width = 40;
                picture.style.height = 50;
                picture.style.marginRight = 10;
                picture.style.flexShrink = 0;
                // (one not pictured yet keeps its place, so the names stand in one line)
                if (!_portraits.Show(picture, entry.PortraitKey, 40f)) picture.style.backgroundColor = new Color(0.102f, 0.122f, 0.173f);
                line.Add(picture);
            }
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexShrink = 1;
            Label called = CreatorWidgets.Note(entry.Name(_strings));
            called.style.color = on ? CreatorWidgets.OnInk : CreatorWidgets.Gold;
            called.style.fontSize = 14;
            called.pickingMode = PickingMode.Ignore;
            words.Add(called);
            string detail = entry.Detail(_strings);
            if (detail.Length > 0)
            {
                Label more = CreatorWidgets.Note(detail);
                more.style.fontSize = 12;
                if (on) more.style.color = CreatorWidgets.OnInk;
                more.style.marginTop = 0;
                more.pickingMode = PickingMode.Ignore;
                words.Add(more);
            }
            line.Add(words);
            return line;
        }
    }
}
