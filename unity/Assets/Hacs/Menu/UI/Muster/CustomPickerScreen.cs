using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The custom battle's picker (custombattle.js, first pass): the ground, the red side's faction and the blue side's, each from a row of plates, then
    /// "Set up the armies" hands the three keys to the router, which opens the battle setup on them (where the units are picked and placed).
    /// </summary>
    public sealed class CustomPickerScreen : IDisposable
    {
        private readonly Strings _strings;
        private string _map, _red, _blue, _weather;
        private readonly List<string> _redAllies = new List<string>(), _blueAllies = new List<string>();
        private readonly SetupDesk _desk;
        private VisualElement _weathers, _redAllyRow, _blueAllyRow;
        private Label _weatherHeading;
        private readonly Dictionary<string, Button> _maps = new Dictionary<string, Button>(), _reds = new Dictionary<string, Button>(), _blues = new Dictionary<string, Button>();

        public CustomPickerScreen(SetupDesk desk, Strings strings, bool hasLast = false)
        {
            if (desk == null) throw new ArgumentNullException(nameof(desk));
            _desk = desk;
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Root = SetupKit.Screen(W("custom"), W("back"), () => Back?.Invoke(), out VisualElement body);
            body.Add(SetupKit.Text(W("customNote"), 14f, false, SetupKit.Muted));
            if (hasLast)
            {
                Button last = SetupKit.Pill(W("lastCustom"), () => LastChosen?.Invoke(), 16f);
                last.style.alignSelf = Align.FlexStart;
                last.style.marginTop = 8;
                body.Add(last);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 10;
            body.Add(scroll);
            VisualElement page = scroll.contentContainer;

            page.Add(Heading("ground"));
            VisualElement grounds = SetupKit.Row();
            foreach (string key in desk.Grounds) // js-for-of
            {
                string map = key;
                Button button = SetupKit.Pill(strings.Name(desk.MapLabel(key)), () => { _map = map; Mark(_maps, map); ShowWeathers(); });
                _maps[key] = button;
                grounds.Add(button);
            }
            page.Add(grounds);

            // the ground's weather (the weathers its content allows; none shown where it has none of its own)
            _weatherHeading = Heading("battle.weather", true);
            page.Add(_weatherHeading);
            _weathers = SetupKit.Row();
            page.Add(_weathers);

            page.Add(Heading("redFaction"));
            page.Add(FactionRow(desk, _reds, key => { _red = key; _redAllies.Remove(key); ShowAllies(); }));
            _redAllyRow = SetupKit.Row();
            page.Add(_redAllyRow);
            page.Add(Heading("blueFaction"));
            page.Add(FactionRow(desk, _blues, key => { _blue = key; _blueAllies.Remove(key); ShowAllies(); }));
            _blueAllyRow = SetupKit.Row();
            page.Add(_blueAllyRow);

            Button next = SetupKit.Pill(W("next"), () => Chosen?.Invoke(_map, _red, _blue), 20f);
            next.style.marginTop = 14;
            next.style.alignSelf = Align.FlexStart;
            page.Add(next);

            IReadOnlyList<FactionOption> factions = desk.Factions.Factions;
            _map = desk.Grounds.Count > 0 ? desk.Grounds[0] : null;
            _red = factions.Count > 0 ? factions[0].Key : null;
            _blue = factions.Count > 1 ? factions[1].Key : _red;
            Mark(_maps, _map);
            Mark(_reds, _red);
            Mark(_blues, _blue);
            ShowWeathers();
            ShowAllies();
        }

        /// <summary>The weather picked (a key of the ground's weathers), or null where the ground has none.</summary>
        public string Weather => _weather;

        /// <summary>The factions picked as allies of the red side and of the blue (none by default).</summary>
        public IReadOnlyList<string> RedAllies => _redAllies;

        public IReadOnlyList<string> BlueAllies => _blueAllies;

        private void ShowWeathers()
        {
            _weathers.Clear();
            CustomWeathers weathers = _map == null ? null : _desk.WeathersOf(_map);
            if (weathers == null || !weathers.Has(_weather)) _weather = weathers?.Default;
            _weatherHeading.style.display = weathers != null && weathers.Options.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (weathers == null) return;
            var buttons = new Dictionary<string, Button>();
            foreach (WeatherOption option in weathers.Options) // js-for-of
            {
                string key = option.Key;
                Button button = SetupKit.Pill(_strings.Name(option.Label), () => { _weather = key; Mark(buttons, key); }, 13f);
                buttons[key] = button;
                _weathers.Add(button);
            }
            Mark(buttons, _weather);
        }

        // each side's allies: the other factions as plates to add to the side or take off, the content's most a side (battle.ally)
        private void ShowAllies()
        {
            Allies(_redAllyRow, _red, _redAllies);
            Allies(_blueAllyRow, _blue, _blueAllies);
        }

        private void Allies(VisualElement row, string own, List<string> allies)
        {
            row.Clear();
            if (_desk.MaxAllies < 1) return;
            row.Add(SetupKit.Text(_strings.T("battle.ally") + ":", 12f, true, SetupKit.Muted));
            foreach (FactionOption faction in _desk.Factions.Factions) // js-for-of
            {
                if (faction.Key == own) continue;
                string key = faction.Key;
                Button button = SetupKit.Pill(_strings.Name(faction.Label), () =>
                {
                    if (!allies.Remove(key) && allies.Count < _desk.MaxAllies) allies.Add(key);
                    ShowAllies();
                }, 12f);
                SetupKit.Mark(button, allies.Contains(key));
                row.Add(button);
            }
            row.Add(SetupKit.Text(_strings.T("battle.allyHint"), 11f, false, SetupKit.Muted));
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>"Continue the last custom battle" was pressed (shown only where one was kept).</summary>
        public event Action LastChosen;

        /// <summary>"Set up the armies" was pressed: the ground's key, the red side's faction and the blue side's.</summary>
        public event Action<string, string, string> Chosen;

        public void Dispose()
        {
        }

        private string W(string key) => SetupWords.Of(_strings, key);

        private Label Heading(string key, bool shared = false)
        {
            Label label = SetupKit.Text(shared ? _strings.T(key) : W(key), 12f, true, SetupKit.Gold);
            label.style.marginTop = 12;
            label.style.marginBottom = 4;
            return label;
        }

        private VisualElement FactionRow(SetupDesk desk, Dictionary<string, Button> into, Action<string> set)
        {
            VisualElement row = SetupKit.Row();
            foreach (FactionOption faction in desk.Factions.Factions) // js-for-of
            {
                string key = faction.Key;
                Button button = SetupKit.Pill(_strings.Name(faction.Label), () => { set(key); Mark(into, key); }, 13f);
                into[key] = button;
                row.Add(button);
            }
            return row;
        }

        private static void Mark(Dictionary<string, Button> plates, string key)
        {
            foreach (KeyValuePair<string, Button> each in plates) SetupKit.Mark(each.Value, each.Key == key); // js-for-of
        }
    }
}
