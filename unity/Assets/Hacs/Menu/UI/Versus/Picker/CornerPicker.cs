using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// One corner's picker (menu.js versus): a row of region tabs, under it the chosen region's faction tabs, under that the faction's <see cref="FighterCarousel"/>
    /// opening on its flagship. The tab rows scroll sideways (the mouse wheel too) where they do not fit. Over a <see cref="PickerCorner"/> (the state) and a
    /// <see cref="VersusPicker"/> (the content's regions and factions).
    /// </summary>
    public sealed class CornerPicker
    {
        private readonly Strings _strings;
        private readonly VersusPicker _picker;
        private readonly PickerCorner _state;
        private readonly ScrollView _regions, _factions;
        private readonly FighterCarousel _carousel;

        public CornerPicker(Strings strings, VersusPicker picker, PickerCorner state, PortraitSheets portraits)
        {
            _strings = strings;
            _picker = picker;
            _state = state;
            Root = new VisualElement { name = "picker" };
            _regions = Row("regions").Pad(PadMarks.Tabs);
            _factions = Row("factions");
            _carousel = new FighterCarousel(strings, state, portraits);
            _carousel.Changed += () => Changed?.Invoke();
            Root.Add(_regions);
            Root.Add(_factions);
            Root.Add(_carousel);
        }

        public VisualElement Root { get; }

        public FighterCarousel Carousel => _carousel;

        /// <summary>A tab or the carousel moved the corner to another card.</summary>
        public event Action Changed;

        /// <summary>The title of the man made, on the portrait made for him (set before <see cref="Refresh"/>).</summary>
        public string MadeTitle { set => _carousel.MadeTitle = value; }

        /// <summary>Redraws the tabs and the carousel from the corner's state, in the language in force.</summary>
        public void Refresh()
        {
            _regions.Clear();
            foreach (PickerRegion region in _picker.Regions) // js-for-of
            {
                PickerRegion each = region;
                _regions.Add(Tab("region-" + each.Key, _strings.Name(each.Label), each.Colour, each.Key == _state.Region.Key, _strings.Name(each.Blurb), EmblemMarks.Make(EmblemMarks.RegionKey(each.Key), each.Glyph, EmblemMarks.TabSize), () =>
                {
                    if (!_state.PickRegion(each.Key)) return;
                    Refresh();
                    Changed?.Invoke();
                }));
            }
            _factions.Clear();
            foreach (PickerFaction faction in _state.Region.Factions) // js-for-of
            {
                PickerFaction each = faction;
                _factions.Add(Tab("faction-" + each.Key, _strings.Name(each.Label), each.Colour, each.Key == _state.Faction.Key, _strings.Name(each.Blurb), EmblemMarks.Make(each.Key, each.Glyph, EmblemMarks.TabSize), () =>
                {
                    _state.PickFaction(each.Key);
                    Refresh();
                    Changed?.Invoke();
                }));
            }
            _carousel.Bind(_strings);
            _carousel.Refresh();
            // a row scrolls when its tabs do not fit: the chosen one is brought into view
            _regions.schedule.Execute(() => Reveal(_regions));
            _factions.schedule.Execute(() => Reveal(_factions));
        }

        internal static void Reveal(ScrollView row)
        {
            VisualElement chosen = row.Q(className: "tab-on");
            if (chosen != null && row.panel != null) row.ScrollTo(chosen);
        }

        internal static ScrollView Row(string name)
        {
            var row = new ScrollView(ScrollViewMode.Horizontal) { name = name };
            row.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            row.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            row.style.flexShrink = 0;
            row.style.marginBottom = 4;
            row.contentContainer.style.flexDirection = FlexDirection.Row;
            // a wheel turned over a row scrolls it sideways (a vertical turn too)
            row.RegisterCallback<WheelEvent>(wheel =>
            {
                if (Mathf.Abs(wheel.delta.x) >= Mathf.Abs(wheel.delta.y)) return;
                row.scrollOffset += new Vector2(wheel.delta.y * 12f, 0f);
                wheel.StopPropagation();
            });
            return row;
        }

        internal static Button Tab(string name, string label, string colour, bool on, string tip, VisualElement mark, Action pressed)
        {
            Color accent = PickerStyle.Parse(colour, PickerStyle.Gold);
            Button tab = PickerStyle.Flat(name, 13);
            if (mark != null)
            {
                // the mark ahead of the name, as the web's tab (emblem, then the label); the label inherits the tab's colour and size
                tab.style.flexDirection = FlexDirection.Row;
                tab.style.alignItems = Align.Center;
                tab.Add(mark);
                tab.Add(new Label(label) { name = "tab-label", pickingMode = PickingMode.Ignore });
            }
            else tab.text = label;
            tab.tooltip = tip;
            tab.style.flexShrink = 0;
            tab.style.borderTopWidth = tab.style.borderLeftWidth = tab.style.borderRightWidth = 0;
            tab.style.borderBottomWidth = 3;
            tab.style.borderBottomColor = accent;
            tab.style.backgroundColor = on ? new Color(accent.r, accent.g, accent.b, 0.35f) : new Color(0, 0, 0, 0.3f);
            tab.style.color = on ? Color.white : PickerStyle.Dim;
            if (on) tab.AddToClassList("tab-on");
            tab.clicked += pressed;
            return tab;
        }
    }
}
