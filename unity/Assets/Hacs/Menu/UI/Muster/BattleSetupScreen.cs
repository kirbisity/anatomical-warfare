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
        private Button _general;
        private readonly Dictionary<string, Button> _unitButtons = new Dictionary<string, Button>();
        private string _corner = "red";

        private readonly SideSaves _saves;
        private TextField _name, _code;
        private VisualElement _kept;
        private string _picked;
        private CustomTools _tools;

        private bool _stacked;
        private ScrollView _page;

        private void Stack(VisualElement body, VisualElement panel, float width, float height)
        {
            bool narrow = width > 0 && Hacs.Menu.Breakpoints.Narrow(width, height);
            if (narrow == _stacked) return;
            _stacked = narrow;
            body.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            panel.style.width = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(320f);
            panel.style.marginLeft = narrow ? 0 : 14;
            panel.style.marginTop = narrow ? 10 : 0;
            _floor.style.minHeight = narrow ? 200 : 240;
            _floor.style.flexShrink = 1;
            _units.parent.parent.style.maxHeight = narrow ? new StyleLength(220f) : new StyleLength(StyleKeyword.None);
            // a phone upright: the whole panel (the floor, the lists, the saves, Copy / Paste, Fight and the hint) is one scroll, so nothing is off the bottom
            VisualElement root = _page != null && _page.parent != null ? _page.parent : body.parent;
            if (narrow)
            {
                if (_page == null)
                {
                    _page = new ScrollView(ScrollViewMode.Vertical) { name = "setup-page" };
                    _page.style.flexGrow = 1;
                    _page.style.flexShrink = 1;
                    _page.style.minHeight = 0;
                }
                root.Insert(root.IndexOf(body), _page);
                _page.Add(body);
                body.style.flexGrow = 0;
                body.style.flexShrink = 0;
            }
            else if (_page != null && _page.parent != null)
            {
                root.Insert(root.IndexOf(_page), body);
                _page.RemoveFromHierarchy();
                body.style.flexGrow = 1;
                body.style.flexShrink = 1;
            }
        }

        /// <param name="saves">The saved sides of this setup (SideSaves), or null for a screen without them.</param>
        public BattleSetupScreen(MusterSheet sheet, Strings strings, string title, SideSaves saves = null)
        {
            _saves = saves;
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
            // (a phone upright, 393 px: the floor and a 320 px panel side by side left the floor 11 px; at the web's narrow width (760) the panel goes under the floor, full width)
            body.RegisterCallback<GeometryChangedEvent>(e => Stack(body, panel, e.newRect.width, e.newRect.height));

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
            if (sheet.IsCustom)
            {
                // a custom battle: a click on one of the side's men makes him its general (the man played where it is the player's side)
                _general = SetupKit.Pill(W("general"), ToggleGeneral, 13f);
                tools.Add(_general);
            }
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

            if (sheet.IsCustom)
            {
                // a custom battle's own tools: the weather, a random army by tier and budget, the unit editor (fed, armour, women)
                _tools = new CustomTools(sheet, strings, () => _corner, () => _floor.Unit);
                _tools.Changed += () => { PickPlay(Sheet.PlayAs); Refresh(); _tools.Update(); };
                panel.Add(_tools);
            }

            if (_saves != null) BuildSaves(panel);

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

        // ---- Saved sides: keep the side being edited under a name, load or forget one, copy it as a code, paste a code ----

        private void BuildSaves(VisualElement panel)
        {
            panel.Add(SetupKit.Text(W("saved"), 12f, true, SetupKit.Gold));
            _name = new TextField { value = "" };
            _name.style.marginBottom = 4;
            panel.Add(_name);
            VisualElement keep = SetupKit.Row();
            keep.Add(SetupKit.Pill(W("saveSide"), SaveSide, 13f));
            keep.Add(SetupKit.Pill(W("load"), LoadSide, 13f));
            keep.Add(SetupKit.Pill(W("delete"), DeleteSide, 13f));
            panel.Add(keep);
            var list = new ScrollView(ScrollViewMode.Vertical);
            list.style.maxHeight = 84;
            list.style.minHeight = 28;
            list.style.marginBottom = 6;
            _kept = list.contentContainer;
            panel.Add(list);
            _code = new TextField { value = "" };
            _code.style.marginBottom = 4;
            panel.Add(_code);
            VisualElement codes = SetupKit.Row();
            codes.Add(SetupKit.Pill(W("copyCode"), CopyCode, 13f));
            codes.Add(SetupKit.Pill(W("pasteCode"), PasteCode, 13f));
            panel.Add(codes);
            ShowKept();
        }

        private void ShowKept()
        {
            _kept.Clear();
            bool found = false;
            foreach (SavedSide side in _saves.List()) // js-for-of
            {
                string name = side.Name;
                found |= name == _picked;
                Button row = SetupKit.Pill(name + "  " + side.Men + " " + W("men"), () => { _picked = name; _name.value = name; ShowKept(); }, 12f);
                row.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.style.marginRight = 0;
                row.style.marginBottom = 2;
                SetupKit.Mark(row, name == _picked);
                _kept.Add(row);
            }
            if (!found) _picked = null;
        }

        private void SaveSide()
        {
            string name = _name.value;
            if (_saves.Save(_corner, name)) { _picked = name.Trim(); Say(W("savedOk")); }
            else Say(W("saveFailed"));
            ShowKept();
        }

        private void LoadSide()
        {
            int men = _picked == null ? -1 : _saves.Load(_corner, _picked);
            if (men < 0) { Say(W("pickSaved")); return; }
            Say(W("loaded") + " " + men + " " + W("men"));
            Refresh();
        }

        private void DeleteSide()
        {
            if (_picked == null) { Say(W("pickSaved")); return; }
            _saves.Delete(_picked);
            _picked = null;
            ShowKept();
        }

        private void CopyCode()
        {
            string code = _saves.Code(_corner);
            _code.value = code;
            GUIUtility.systemCopyBuffer = code;
            Say(W("copied"));
        }

        // Paste: the text field's code if it holds one, else the clipboard's.
        private void PasteCode()
        {
            string code = string.IsNullOrWhiteSpace(_code.value) ? GUIUtility.systemCopyBuffer : _code.value;
            int men = _saves.LoadCode(_corner, code);
            if (men < 0) { Say(W("notCode")); return; }
            _code.value = "";
            Say(W("loaded") + " " + men + " " + W("men"));
            Refresh();
        }

        private void Say(string text) => _note.text = text;

        private void ToggleErase()
        {
            _floor.Erase = !_floor.Erase;
            SetupKit.Mark(_erase, _floor.Erase);
            if (_floor.Erase) EndGeneral();
        }

        private void EndGeneral()
        {
            _floor.Leader = false;
            if (_general != null) SetupKit.Mark(_general, false);
        }

        private void ToggleGeneral()
        {
            _floor.Leader = !_floor.Leader;
            if (_floor.Leader) { _floor.Erase = false; SetupKit.Mark(_erase, false); Say(W("generalHint")); }
            SetupKit.Mark(_general, _floor.Leader);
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
            EndGeneral();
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
            EndGeneral();
            foreach (KeyValuePair<string, Button> each in _unitButtons) SetupKit.Mark(each.Value, each.Key == key); // js-for-of
            _tools?.Update();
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
