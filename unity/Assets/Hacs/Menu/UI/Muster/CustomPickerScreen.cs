using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The custom battle's first screen (custombattleview.js picker): the ground as cards (icon and the battle's picture) in a row that scrolls sideways, the ground's own weathers
    /// beside it (shown where there is more than one), and for each side a header of its factions' emblems with its Ally button, a row of region tabs, that region's factions, and
    /// the side's men in a line. At the foot, "Fight as it is" and "Fighters &amp; placing". What is picked is a <see cref="CustomPick"/> (all of it read from the content);
    /// the region tabs and faction tabs are the Deadliest Warrior picker's (<see cref="CornerPicker.Tab"/>, <see cref="EmblemMarks"/>). On a phone each row scrolls sideways and the sides stack.
    /// </summary>
    public sealed class CustomPickerScreen : IDisposable
    {
        private const float CardWidth = 112f;
        private const float CardThumb = 62f;

        private readonly Strings _strings;
        private readonly SetupDesk _desk;
        private readonly CustomPick _pick;
        private readonly IReadOnlyDictionary<string, Texture2D> _images;
        private readonly bool _hasLast;
        private readonly Action<string> _keep;
        private VisualElement _ground, _sides;
        private readonly VisualElement[] _sideBox = new VisualElement[2];
        private ScrollView _maps;
        private VisualElement _weatherBox;
        private Button _quick;
        private bool _narrow;

        public CustomPickerScreen(SetupDesk desk, Strings strings, bool hasLast = false, IReadOnlyDictionary<string, Texture2D> images = null,
            string lastBattleJson = null, Action<string> keep = null)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _images = images;
            _hasLast = hasLast;
            _keep = keep;
            _pick = new CustomPick(desk, lastBattleJson);   // opens on the last battle's ground and sides
            Root = new VisualElement { name = "custom-picker" };
            Root.StretchToParentSize();
            Build();
            _strings.LangChanged += Rebuild;
        }

        // The screen's words are the language's: on a switch it is built again over the same picks.
        private void Rebuild()
        {
            Root.Clear();
            _narrow = false;
            Build();
        }

        private void Build()
        {
            VisualElement screen = SetupKit.Screen(W("custom"), W("back"), () => Back?.Invoke(), out VisualElement body);
            Root.Add(screen);
            body.Add(SetupKit.Text(_strings.T("battle.customLede"), 14f, false, SetupKit.Muted));
            if (_hasLast)
            {
                Button last = SetupKit.Pill(W("lastCustom"), () => LastChosen?.Invoke(), 16f);
                last.name = "last-custom";
                last.style.alignSelf = Align.FlexStart;
                last.style.marginTop = 8;
                body.Add(last);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.marginTop = 10;
            body.Add(scroll);
            VisualElement page = scroll.contentContainer;

            _ground = SetupKit.Column();
            _ground.style.flexShrink = 0;
            page.Add(_ground);
            _sides = new VisualElement();
            _sides.style.flexDirection = FlexDirection.Row;
            _sides.style.marginTop = 6;
            for (int i = 0; i < 2; i++)
            {
                _sideBox[i] = SetupKit.Column();
                _sideBox[i].style.flexGrow = 1;
                _sideBox[i].style.flexBasis = 0;
                _sideBox[i].style.minWidth = 0;
                _sideBox[i].style.marginRight = i == 0 ? 12 : 0;
                _sides.Add(_sideBox[i]);
            }
            _sides.style.flexShrink = 0;
            page.Add(_sides);

            // the foot: both buttons stay in view whatever the page's height
            VisualElement foot = SetupKit.Row();
            foot.style.flexShrink = 0;
            foot.style.marginTop = 10;
            _quick = SetupKit.Pill(_strings.T("battle.fightAsIs"), () => { if (_pick.CanFight) FightAsIs?.Invoke(_pick.Sheet()); }, 16f).Pad(PadMarks.Y);
            Button next = SetupKit.Pill(_strings.T("battle.placing"), () => Chosen?.Invoke(_pick.Sheet()), 18f).Pad(PadMarks.Start);
            SetupKit.Mark(next, true);
            foot.Add(_quick);
            foot.Add(next);
            body.Add(foot);

            screen.RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.width, e.newRect.height));
            Refresh();
        }

        /// <summary>The picks made (ground, weather, each side's factions).</summary>
        public CustomPick Pick => _pick;

        /// <summary>The weather picked (a key of the ground's weathers), or null where the ground has none.</summary>
        public string Weather => _pick.Weather;

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>"Continue the last custom battle" was pressed (shown only where one was kept).</summary>
        public event Action LastChosen;

        /// <summary>"Fighters and placing" was pressed: the battle as picked, for the setup screen.</summary>
        public event Action<MusterSheet> Chosen;

        /// <summary>"Fight as it is" was pressed (both sides have men): the battle as picked, to fight at once.</summary>
        public event Action<MusterSheet> FightAsIs;

        public void Dispose() => _strings.LangChanged -= Rebuild;

        // a phone (Breakpoints.Narrow) stacks the two sides and puts the weather under the ground; every row scrolls sideways at any width
        private void Fit(float width, float height)
        {
            bool narrow = Breakpoints.Narrow(width, height);
            if (narrow == _narrow) return;
            _narrow = narrow;
            _sides.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            for (int i = 0; i < 2; i++) _sideBox[i].style.marginRight = narrow ? 0 : (i == 0 ? 12 : 0);
            // stacked, each side is as tall as its content (a zero basis with grow would give it no height in a column) and the page scrolls
            for (int i = 0; i < 2; i++)
            {
                _sideBox[i].style.flexGrow = narrow ? 0 : 1;
                _sideBox[i].style.flexShrink = 0;
                _sideBox[i].style.flexBasis = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            }
            RefreshGround();
        }

        private string W(string key) => SetupWords.Of(_strings, key);

        private string Words(string english)
        {
            // a unit's label may join names with " · " (custombattleview.js: split(SEP).map(tname).join(SEP))
            string[] parts = english.Split(new[] { " · " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = _strings.Name(parts[i]);
            return string.Join(" · ", parts);
        }

        private Label Heading(string text)
        {
            Label label = SetupKit.Text(text, 12f, true, SetupKit.Gold);
            label.style.marginTop = 4;
            label.style.marginBottom = 4;
            return label;
        }

        // A pick changed: the battle is kept as it stands (custombattleview.js keep()), so it is the picker's again on the next visit.
        private void Changed()
        {
            Refresh();
            if (_keep != null && _pick.CanFight) _keep(_pick.Sheet().Save());
        }

        private void Refresh()
        {
            RefreshGround();
            RefreshSide(0, "red");
            RefreshSide(1, "blue");
            _quick.SetEnabled(_pick.CanFight);
            _quick.style.opacity = _pick.CanFight ? 1f : 0.45f;
        }

        // ---- The ground and its weather -----------------------------------------------------------------------------------------------------

        private void RefreshGround()
        {
            _ground.Clear();
            _ground.Add(Heading(_strings.T("battle.ground")));
            var line = new VisualElement();
            line.style.flexDirection = _narrow ? FlexDirection.Column : FlexDirection.Row;
            line.style.alignItems = _narrow ? Align.Stretch : Align.FlexStart;
            line.style.flexShrink = 0;
            _ground.Add(line);

            _maps = CornerPicker.Row("maps").Pad(PadMarks.Tabs);
            foreach (string key in _desk.Grounds) // js-for-of
            {
                string map = key;
                _maps.Add(Card(map, _pick.Map == map));
            }
            _maps.style.flexShrink = _narrow ? 0 : 1;
            _maps.style.flexGrow = _narrow ? 0 : 1;
            _maps.style.minWidth = 0;
            line.Add(_maps);

            _weatherBox = null;
            if (_pick.WeathersShown)
            {
                _weatherBox = SetupKit.Column();
                _weatherBox.style.flexShrink = 0;
                _weatherBox.style.marginLeft = _narrow ? 0 : 10;
                _weatherBox.Add(Heading(_strings.T("battle.weather")));
                ScrollView row = CornerPicker.Row("weathers");
                foreach (WeatherOption option in _pick.Weathers.Options) // js-for-of
                {
                    string key = option.Key;
                    VisualElement mark = EmblemMarks.Make(null, option.Icon, EmblemMarks.TabSize);
                    row.Add(CornerPicker.Tab("weather-" + key, _strings.Name(option.Label), "#D9B35E", _pick.Weather == key, "", mark, () =>
                    {
                        Hacs.Prefs.BattleSky.PickStorm(_pick.Map, false);
                        if (_pick.PickWeather(key)) Changed(); else RefreshGround();
                    }));
                }
                // (12-25: the shared weather's storm over the battle's own weather, on the grounds it is offered on: the picture and the sound only (Prefs' BattleSky),
                // the battle itself is fought under the ground's heaviest rain; picking one of the ground's own weathers puts the storm out)
                if (Hacs.Prefs.BattleSky.OffersStorm(_pick.Map))
                {
                    string map = _pick.Map;
                    bool on = Hacs.Prefs.BattleSky.StormFor(map);
                    row.Add(CornerPicker.Tab("weather-" + Hacs.Prefs.BattleSky.StormKey, _strings.T("weather.storm"), "#D9B35E", on, "", null, () =>
                    {
                        // (fought under the ground's heaviest rain, which goes into the battle's file as any weather does; the storm over it is the picture's)
                        if (!on && !_pick.PickWeather(Hacs.Prefs.BattleSky.StormRainOf(map))) return;
                        if (Hacs.Prefs.BattleSky.PickStorm(map, !on)) Changed();
                    }));
                }
                _weatherBox.Add(row);
                // (12-25: what the weather does to the fight, in one line: the simulation's rain is wet matches)
                if (_pick.Raining) _weatherBox.Add(SetupKit.Text(_strings.T("weather.rainNote"), 12f, false, new Color(0.85f, 0.7f, 0.37f)));
                line.Add(_weatherBox);
                row.schedule.Execute(() => CornerPicker.Reveal(row));
            }
            // (12-22: the hour the battle is seen at, beside its weather, on the grounds it works on (Prefs' BattleSky): the picture only, never the battle's file)
            if (Hacs.Prefs.BattleSky.Offers(_pick.Map))
            {
                VisualElement box = SetupKit.Column();
                box.style.flexShrink = 0;
                box.style.marginLeft = _narrow ? 0 : 10;
                box.Add(Heading(_strings.T("battle.hour")));
                ScrollView row = CornerPicker.Row("hours");
                string map = _pick.Map, picked = Hacs.Prefs.BattleSky.HourFor(map);
                void Hour(string key)
                {
                    row.Add(CornerPicker.Tab("hour-" + (key ?? "any"), _strings.T("hour." + (key ?? "any")), "#D9B35E", picked == key, "", null, () =>
                    {
                        if (Hacs.Prefs.BattleSky.Pick(map, key)) RefreshGround();
                    }));
                }
                Hour(null);
                foreach (string key in Hacs.Prefs.BattleSky.Hours) Hour(key); // js-for-of
                box.Add(row);
                line.Add(box);
                row.schedule.Execute(() => CornerPicker.Reveal(row));
            }
            _maps.schedule.Execute(() => CornerPicker.Reveal(_maps));
        }

        // a ground's card: its picture (the battle's thumbnail where the port has one, else its icon) over its name
        private Button Card(string map, bool on)
        {
            Button card = SetupKit.Pill("", () => { if (_pick.PickMap(map)) Changed(); }, 12f);
            card.name = "map-" + map;
            card.style.width = CardWidth;
            card.style.flexShrink = 0;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = card.style.paddingRight = 4;
            card.style.paddingTop = 4;
            card.style.paddingBottom = 6;
            SetupKit.Mark(card, on);
            if (on) card.Pad("tab-on", PadMarks.First);
            Texture2D image = null;
            bool picture = _images != null && _images.TryGetValue("map-" + map, out image) && image != null;
            if (picture)
            {
                VisualElement thumb = Shadows.Picture(image, 3f);
                thumb.style.borderBottomLeftRadius = thumb.style.borderBottomRightRadius = 3f;
                thumb.style.width = CardWidth - 8f;
                thumb.style.height = CardThumb;
                thumb.style.marginBottom = 4;
                card.Add(thumb);
            }
            string icon = _desk.MapIcon(map);
            if (icon != null && !picture)
            {
                var glyph = new IconElement { icon = icon };
                glyph.style.width = glyph.style.height = 28;
                glyph.style.marginBottom = 4;
                card.Add(glyph);
            }
            var name = new Label(_strings.Name(_desk.MapLabel(map))) { pickingMode = PickingMode.Ignore };
            name.style.whiteSpace = WhiteSpace.Normal;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.color = on ? SetupKit.OnGold : SetupKit.Ink;
            card.Add(name);
            return card;
        }

        // ---- A side ------------------------------------------------------------------------------------------------------------------------------

        private void RefreshSide(int index, string corner)
        {
            VisualElement box = _sideBox[index];
            box.Clear();
            string region = _pick.Region(corner);
            IReadOnlyList<string> held = _pick.Held(corner);
            bool adding = _pick.Adding(corner);

            // the head: the emblems of the factions held, the side's name, and its Ally button
            VisualElement top = SetupKit.Row();
            top.style.flexWrap = Wrap.NoWrap;
            top.style.justifyContent = Justify.SpaceBetween;
            VisualElement title = SetupKit.Row();
            title.style.flexWrap = Wrap.NoWrap;
            foreach (string key in held) // js-for-of
            {
                FactionOption faction = _desk.Factions.Find(key);
                VisualElement mark = EmblemMarks.Make(key, faction?.Glyph, EmblemMarks.TabSize);
                if (mark != null) title.Add(mark);
            }
            title.Add(SetupKit.Text(_strings.T(corner == "red" ? "battle.redSide" : "battle.blueSide"), 14f, true, SetupKit.Gold));
            top.Add(title);
            if (_desk.MaxAllies > 0)
            {
                Button ally = SetupKit.Pill(_strings.T("battle.ally"), () => { _pick.ToggleAdding(corner); RefreshSide(index, corner); }, 13f).Pad(PadMarks.X);
                ally.tooltip = _strings.T("battle.allyHint");
                ally.style.marginRight = 0;
                ally.style.marginBottom = 0;
                SetupKit.Mark(ally, adding);
                top.Add(ally);
            }
            box.Add(top);

            // the regions, then the open one's factions
            ScrollView regions = CornerPicker.Row("regions-" + corner).Pad(PadMarks.Tabs);
            regions.style.marginTop = 4;
            foreach (RegionOption each in _desk.Factions.Regions) // js-for-of
            {
                RegionOption r = each;
                regions.Add(CornerPicker.Tab("region-" + r.Key, _strings.Name(r.Label), r.Colour, r.Key == region, "", EmblemMarks.Make(EmblemMarks.RegionKey(r.Key), r.Glyph, EmblemMarks.TabSize), () =>
                {
                    _pick.ShowRegion(corner, r.Key);
                    RefreshSide(index, corner);
                }));
            }
            box.Add(regions);
            ScrollView factions = CornerPicker.Row("factions-" + corner);
            foreach (FactionOption each in _desk.Factions.In(region)) // js-for-of
            {
                FactionOption f = each;
                bool isHeld = _pick.Holds(corner, f.Key);
                Button tab = CornerPicker.Tab("faction-" + f.Key, _strings.Name(f.Label), f.Colour, isHeld, "", EmblemMarks.Make(f.Key, f.Glyph, EmblemMarks.TabSize), () =>
                {
                    if (_pick.PickFaction(corner, f.Key)) Changed();
                });
                if (adding && _pick.Full(corner) && !isHeld) { tab.SetEnabled(false); tab.style.opacity = 0.45f; }
                factions.Add(tab);
            }
            box.Add(factions);
            box.Add(SetupKit.Text(adding ? _strings.T("battle.allyHint") : SideLine(corner, held), 13f, false, SetupKit.Muted));
            regions.schedule.Execute(() => CornerPicker.Reveal(regions));
            factions.schedule.Execute(() => CornerPicker.Reveal(factions));
        }

        // "Romans & Goths · 12 men · 4 Noble Knight, 4 ..." (custombattleview.js sideLine and factionNames)
        private string SideLine(string corner, IReadOnlyList<string> held)
        {
            string comma = _strings.Lang == Lang.Zh ? "、" : ", ";
            var named = new List<string>();
            foreach (SideKind kind in _pick.Kinds(corner)) // js-for-of
                named.Add(kind.Count + " " + Words(kind.Name) + (kind.Mounted ? _strings.T("unit.mounted") : ""));
            var vars = new Dictionary<string, string>
            {
                ["n"] = _pick.Men(corner).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["named"] = named.Count > 0 ? " · " + string.Join(comma, named) : "",
            };
            string line = _strings.T("battle.sideLine", vars);
            if (held.Count < 2) return line;
            var names = new List<string>();
            foreach (string key in held) names.Add(_strings.Name(_desk.Factions.Find(key)?.Label ?? key)); // js-for-of
            return string.Join(_strings.Lang == Lang.Zh ? "与" : " & ", names) + " · " + line;
        }
    }
}
