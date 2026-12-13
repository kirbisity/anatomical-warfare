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
        private string _map, _red, _blue;
        private readonly Dictionary<string, Button> _maps = new Dictionary<string, Button>(), _reds = new Dictionary<string, Button>(), _blues = new Dictionary<string, Button>();

        public CustomPickerScreen(SetupDesk desk, Strings strings, bool hasLast = false)
        {
            if (desk == null) throw new ArgumentNullException(nameof(desk));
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
                Button button = SetupKit.Pill(strings.Name(desk.MapLabel(key)), () => { _map = map; Mark(_maps, map); });
                _maps[key] = button;
                grounds.Add(button);
            }
            page.Add(grounds);

            page.Add(Heading("redFaction"));
            page.Add(FactionRow(desk, _reds, key => _red = key));
            page.Add(Heading("blueFaction"));
            page.Add(FactionRow(desk, _blues, key => _blue = key));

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

        private Label Heading(string key)
        {
            Label label = SetupKit.Text(W(key), 12f, true, SetupKit.Gold);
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
