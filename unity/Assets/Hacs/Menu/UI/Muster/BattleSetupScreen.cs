using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The battle setup (muster.js musterview.js, first pass): the floor from above with each side's zone, a side's units to pick from, each side's men and
    /// cost, a formation to draw a side up in, who the player is, and Fight. For a battle card or a custom battle alike: it holds a <see cref="MusterSheet"/> and
    /// says what the player did. `Back` leaves; `Fight` carries the sheet (its Request is the game's to start). Saved setups (S2) read `Sheet.Save()`.
    /// </summary>
    public sealed class BattleSetupScreen : IDisposable
    {
        private readonly Strings _strings;
        private readonly FloorView _floor;
        private readonly Label _note;
        private readonly Button[] _sides = new Button[2];
        private readonly Button[] _plays = new Button[2];
        private readonly VisualElement _units;
        private readonly Button _erase, _fight;
        private readonly Dictionary<string, Button> _unitButtons = new Dictionary<string, Button>();
        private string _corner = "red";

        public BattleSetupScreen(MusterSheet sheet, Strings strings, string title)
        {
            Sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Root = SetupKit.Screen(title, W("back"), () => Back?.Invoke(), out VisualElement body);
            body.style.flexDirection = FlexDirection.Row;

            _floor = new FloorView(sheet);
            _floor.Changed += Refresh;
            _floor.Refused += why => Say(W(why));
            body.Add(_floor);

            VisualElement panel = SetupKit.Column();
            panel.style.width = 320;
            panel.style.flexShrink = 0;
            panel.style.marginLeft = 14;
            body.Add(panel);

            // the sides: each a tab (its colour, its men and cost); the one picked is the one the clicks place for
            VisualElement tabs = SetupKit.Row();
            _sides[0] = SetupKit.Pill("", () => PickSide("red"));
            _sides[1] = SetupKit.Pill("", () => PickSide("blue"));
            tabs.Add(_sides[0]);
            tabs.Add(_sides[1]);
            panel.Add(tabs);

            panel.Add(SetupKit.Text(W("units"), 12f, true, SetupKit.Gold));
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 120;
            scroll.style.marginBottom = 8;
            _units = scroll.contentContainer;
            panel.Add(scroll);

            VisualElement tools = SetupKit.Row();
            _erase = SetupKit.Pill(W("erase"), ToggleErase, 13f);
            tools.Add(_erase);
            tools.Add(SetupKit.Pill(W("clear"), () => { Sheet.Clear(_corner); Refresh(); }, 13f));
            tools.Add(SetupKit.Pill(W("reset"), () => { Sheet.Reset(_corner); Refresh(); }, 13f));
            panel.Add(tools);

            panel.Add(SetupKit.Text(W("formation"), 12f, true, SetupKit.Gold));
            VisualElement formations = SetupKit.Row();
            foreach (FormationOption formation in sheet.Formations) // js-for-of
            {
                string key = formation.Key;
                formations.Add(SetupKit.Pill(strings.Name(formation.Label), () => { Sheet.DrawUp(_corner, key); Refresh(); }, 12f));
            }
            panel.Add(formations);

            VisualElement play = SetupKit.Row();
            Label playWord = SetupKit.Text(W("play"), 13f, false, SetupKit.Muted);
            playWord.style.marginRight = 8;
            play.Add(playWord);
            _plays[0] = SetupKit.Pill(W("red"), () => PickPlay(0), 13f);
            _plays[1] = SetupKit.Pill(W("blue"), () => PickPlay(1), 13f);
            play.Add(_plays[0]);
            play.Add(_plays[1]);
            panel.Add(play);

            _fight = SetupKit.Pill(W("fight"), PressFight, 20f);
            _fight.style.marginTop = 4;
            _fight.style.paddingTop = 12;
            _fight.style.paddingBottom = 12;
            panel.Add(_fight);
            _note = SetupKit.Text(W("hint"), 12f, false, SetupKit.Muted);
            _note.style.marginTop = 6;
            panel.Add(_note);

            PickPlay(sheet.PlayAs);
            PickSide("red");
        }

        public VisualElement Root { get; }

        public MusterSheet Sheet { get; }

        /// <summary>Back was pressed.</summary>
        public event Action Back;

        /// <summary>Fight was pressed with men on both sides: the sheet, ready to send (<see cref="MusterSheet.Request"/>).</summary>
        public event Action<MusterSheet> Fight;

        public void Dispose()
        {
        }

        private string W(string key) => SetupWords.Of(_strings, key);

        private void Say(string text) => _note.text = text;

        private void ToggleErase()
        {
            _floor.Erase = !_floor.Erase;
            SetupKit.Mark(_erase, _floor.Erase);
        }

        private void PickPlay(int side)
        {
            Sheet.PlayAs = side;
            SetupKit.Mark(_plays[0], side == 0);
            SetupKit.Mark(_plays[1], side == 1);
        }

        private void PickSide(string corner)
        {
            _corner = corner;
            _floor.Corner = corner;
            _floor.Erase = false;
            SetupKit.Mark(_erase, false);
            _floor.Unit = null;
            _unitButtons.Clear();
            _units.Clear();
            IReadOnlyList<UnitOption> options = Sheet.Units(corner);
            foreach (UnitOption unit in options) // js-for-of
            {
                string key = unit.Key;
                Button button = SetupKit.Pill(_strings.Name(unit.Name) + "  " + unit.Cost.ToString("0"), () => PickUnit(key), 13f);
                button.style.marginRight = 0;
                button.style.unityTextAlign = TextAnchor.MiddleLeft;
                _unitButtons[key] = button;
                _units.Add(button);
            }
            if (options.Count > 0) PickUnit(options[0].Key);
            Refresh();
        }

        private void PickUnit(string key)
        {
            _floor.Unit = key;
            _floor.Erase = false;
            SetupKit.Mark(_erase, false);
            foreach (KeyValuePair<string, Button> each in _unitButtons) SetupKit.Mark(each.Value, each.Key == key); // js-for-of
        }

        // The tabs say each side's men and cost; the floor is drawn again; Fight is lit when both sides have men.
        private void Refresh()
        {
            string[] corners = { "red", "blue" };
            for (int i = 0; i < 2; i++)
            {
                SideCost cost = Sheet.Cost(corners[i]);
                _sides[i].text = W(corners[i]) + "  " + cost.Men + " " + W("men") + " · " + W("cost") + " " + cost.Total.ToString("0");
                SetupKit.Mark(_sides[i], corners[i] == _corner);
            }
            _fight.style.opacity = Sheet.CanFight ? 1f : 0.5f;
            _floor.MarkDirtyRepaint();
        }

        private void PressFight()
        {
            if (!Sheet.CanFight) { Say(W("needBoth")); return; }
            Fight?.Invoke(Sheet);
        }
    }
}
