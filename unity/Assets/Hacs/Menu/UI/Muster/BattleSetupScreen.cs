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
        private readonly Button[] _plays = new Button[3];
        private Button _stands;
        private readonly VisualElement _units;
        private readonly Button _erase, _fight;
        private Button _general;
        private VisualElement _pick;
        private Label _lines;
        private readonly Dictionary<string, Button> _unitButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, VisualElement> _unitAdds = new Dictionary<string, VisualElement>();
        private readonly Dictionary<string, Label> _unitCounts = new Dictionary<string, Label>();
        private readonly PortraitSheets _portraits;
        private const float CardPortrait = 40f;
        private string _corner = "red";

        private readonly SideSaves _saves;
        private TextField _name, _code;
        private Label _codeNote;
        private VisualElement _kept;
        private string _picked;
        private CustomTools _tools;

        private const float SideWidth = 372f;
        private readonly VisualElement _side, _foot;
        private readonly ScrollView _scroll;
        private bool _stacked;
        private ScrollView _page;

        // A phone on its side: the sides and the tools are fixed rows over the units, Fight stands in the head, and what is less used is behind More, so the units have the height.
        private bool _low, _rested;
        private VisualElement _rest, _tabs, _toolRow, _unitsWord, _bar;
        private ScrollView _unitScroll;
        private Button _more;

        private void Low(bool on)
        {
            if (on == _low) return;
            _low = on;
            _rested = false;
            VisualElement panel = _scroll.contentContainer, head = Root[0];
            if (_bar == null)
            {
                _bar = SetupKit.Column();
                _bar.style.flexShrink = 0;
            }
            if (on)
            {
                var row = new ScrollView(ScrollViewMode.Horizontal) { name = "setup-tools", horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
                row.Add(_toolRow);
                _bar.Clear();
                _bar.Add(_tabs);
                _bar.Add(row);
                _side.Insert(0, _bar);
                head.Add(_fight);
            }
            else
            {
                panel.Insert(0, _tabs);
                panel.Insert(panel.IndexOf(_rest), _toolRow);
                _bar.RemoveFromHierarchy();
                _foot.Insert(0, _fight);
            }
            Root.style.paddingTop = Root.style.paddingBottom = on ? 8 : 18;
            head.style.marginBottom = on ? 6 : 10;
            _tabs.style.flexWrap = _toolRow.style.flexWrap = on ? Wrap.NoWrap : Wrap.Wrap;
            foreach (Button side in _sides) { side.style.fontSize = on ? 12 : 14; side.style.paddingLeft = side.style.paddingRight = on ? 8 : 12; }
            foreach (VisualElement tool in _toolRow.Children()) tool.style.flexShrink = 0;
            _fight.style.marginLeft = on ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            _fight.style.paddingTop = _fight.style.paddingBottom = on ? 6 : 12;
            _fight.style.paddingLeft = _fight.style.paddingRight = on ? 36 : 12;
            _lines.style.display = _unitsWord.style.display = _foot.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            _more.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _unitScroll.style.maxHeight = on ? new StyleLength(StyleKeyword.None) : new StyleLength(420f);
            ShowRest();
            PickSide(_corner);
        }

        private void ShowRest()
        {
            _unitScroll.style.display = _low && _rested ? DisplayStyle.None : DisplayStyle.Flex;
            _rest.style.display = _low && !_rested ? DisplayStyle.None : DisplayStyle.Flex;
            _scroll.scrollOffset = Vector2.zero;
            SetupKit.Mark(_more, _rested);
        }

        private void Stack(VisualElement body, VisualElement panel, float width, float height)
        {
            Low(Hacs.Menu.Breakpoints.VeryShort(Root.layout.width, Root.layout.height));
            bool narrow = !_low && width > 0 && Hacs.Menu.Breakpoints.Narrow(width, height);
            if (narrow == _stacked) return;
            _stacked = narrow;
            body.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            panel.style.width = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(SideWidth);
            panel.style.marginLeft = narrow ? 0 : 14;
            panel.style.marginTop = narrow ? 10 : 0;
            _floor.style.minHeight = narrow ? 380 : 240;   // (upright the map is tall, as the web's: the floor is turned to stand along it)
            _floor.style.flexShrink = 1;
            _units.parent.parent.style.maxHeight = narrow ? new StyleLength(320f) : new StyleLength(420f);
            // a phone upright: the whole panel (the floor, the lists, the saves, Copy / Paste, Fight and the hint) is one scroll, so nothing is off the bottom
            VisualElement root = _page != null && _page.parent != null ? _page.parent : body.parent;
            if (narrow)
            {
                if (_page == null)
                {
                    _page = new ScrollView(ScrollViewMode.Vertical) { name = "setup-page", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                    _page.style.flexGrow = 1;
                    _page.style.flexShrink = 1;
                    _page.style.minHeight = 0;
                }
                root.Insert(root.IndexOf(body), _page);
                _page.Add(body);
                body.style.flexGrow = 0;
                body.style.flexShrink = 0;
                // (one scroll for all; the foot stays under it)
                _scroll.style.flexGrow = _scroll.style.flexShrink = 0;
                _scroll.style.flexBasis = new StyleLength(StyleKeyword.Auto);
                root.Add(_foot);
            }
            else if (_page != null && _page.parent != null)
            {
                root.Insert(root.IndexOf(_page), body);
                _page.RemoveFromHierarchy();
                body.style.flexGrow = 1;
                body.style.flexShrink = 1;
                _scroll.style.flexGrow = _scroll.style.flexShrink = 1;
                _scroll.style.flexBasis = 0;
                _side.Add(_foot);
            }
        }

        /// <param name="saves">The saved sides of this setup (SideSaves), or null for a screen without them.</param>
        /// <param name="portraits">The pre-drawn portraits for the unit cards, or null for cards without a picture.</param>
        public BattleSetupScreen(MusterSheet sheet, Strings strings, string title, SideSaves saves = null, PortraitSheets portraits = null)
        {
            _portraits = portraits;
            _saves = saves;
            Sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Root = SetupKit.Screen(title, W("back"), () => Back?.Invoke(), out VisualElement body);
            body.style.flexDirection = FlexDirection.Row;

            _floor = new FloorView(sheet, strings);
            _floor.GroundWords = GroundWords;
            _floor.Changed += Refresh;
            _floor.Said += Say;
            _floor.PickedChanged += () => { ShowPick(); ShowEdit(); };
            _floor.ChosenChanged += () => { ShowPick(); ShowEdit(); };
            _floor.Asks = () => _pick != null && _pick.style.display == DisplayStyle.Flex ? _pick : null;
            _floor.SideAsked += _ => PickSide(_corner == "red" ? "blue" : "red");
            _floor.UnitAsked += step =>
            {
                IReadOnlyList<UnitOption> units = Sheet.Units(_corner);
                if (units.Count == 0) return;
                int at = 0;
                for (int i = 0; i < units.Count; i++) if (units[i].Key == _floor.Unit) at = i;
                UnitOption next = units[((at + step) % units.Count + units.Count) % units.Count];
                PickUnit(next.Key);
                _pickView.Choose(next.Key);
                Say(_strings.Name(next.Name));
            };
            body.Add(_floor);
            _pick = SetupKit.Column();
            _pick.style.position = Position.Absolute;
            _pick.style.left = 6;
            _pick.style.bottom = 24;
            _pick.style.backgroundColor = SetupKit.Plate;
            SetupKit.Border(_pick, SetupKit.Line);
            SetupKit.Pad(_pick, 6);
            _pick.style.display = DisplayStyle.None;
            _floor.Add(_pick);

            // (the panel scrolls: at 1280 by 720 its rows were squeezed under their words and drawn over each other, the walk's still of 12-20; the units' list keeps a height of its own)
            var panelScroll = new ScrollView(ScrollViewMode.Vertical) { name = "setup-panel", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            // (320 wide in words of 11 and 12 could hardly be read at a desk's distance: the owner's 2560 by 1440 stills)
            // (the panel scrolls over a foot that does not: Fight and what the last press did are always seen)
            var side = _side = new VisualElement { name = "setup-side" };
            side.style.width = SideWidth;
            side.style.flexShrink = 0;
            side.style.marginLeft = 14;
            panelScroll.style.flexGrow = 1;
            panelScroll.style.flexShrink = 1;
            panelScroll.style.flexBasis = 0;
            panelScroll.style.minHeight = 0;
            side.Add(panelScroll);
            _foot = new VisualElement { name = "setup-foot" };
            _foot.style.flexShrink = 0;
            _foot.style.paddingTop = 8;
            _foot.style.borderTopWidth = 1;
            _foot.style.borderTopColor = SetupKit.Line;
            side.Add(_foot);
            body.Add(side);
            _scroll = panelScroll;
            VisualElement panel = panelScroll.contentContainer;
            // (a phone upright, 393 px: the floor and a 320 px panel side by side left the floor 11 px; at the web's narrow width (760) the panel goes under the floor, full width)
            body.RegisterCallback<GeometryChangedEvent>(e => Stack(body, side, e.newRect.width, e.newRect.height));

            // the sides: each a tab (its colour, its men and cost); the one picked is the one the clicks place for
            VisualElement tabs = SetupKit.Row().Pad(PadMarks.Tabs);
            _sides[0] = SetupKit.Pill("", () => PickSide("red"));
            _sides[1] = SetupKit.Pill("", () => PickSide("blue"));
            tabs.Add(_sides[0]);
            tabs.Add(_sides[1]);
            _tabs = tabs;
            panel.Add(tabs);
            // what the side picked costs, and the caps on its men (muster.costOf, capSide, capTotal)
            _lines = SetupKit.Text("", 13f, false, SetupKit.Muted);
            _lines.style.marginBottom = 6;
            panel.Add(_lines);

            _unitsWord = SetupKit.Text(W("units"), 14f, true, SetupKit.Gold);
            panel.Add(_unitsWord);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 120;
            scroll.style.maxHeight = 420;
            scroll.style.marginBottom = 8;
            _unitScroll = scroll;
            _units = scroll.contentContainer;
            panel.Add(scroll);

            VisualElement tools = _toolRow = SetupKit.Row();
            if (sheet.IsCustom)
            {
                // (first, and lit while a man is picked or some are chosen: what most come here for)
                _editChosen = SetupKit.Pill("", EditSelected, 13f);
                _editChosen.name = "edit-chosen";
                tools.Add(_editChosen);
            }
            _more = SetupKit.Pill(W("more"), () => { _rested = !_rested; ShowRest(); }, 13f);
            _more.name = "setup-more";
            _more.style.display = DisplayStyle.None;
            tools.Add(_more);
            _erase = SetupKit.Pill(W("erase"), ToggleErase, 13f).Pad(PadMarks.X);
            tools.Add(_erase);
            if (sheet.IsCustom)
            {
                // a custom battle: a click on one of the side's men makes him its general (the man played where it is the player's side)
                _general = SetupKit.Pill(W("general"), ToggleGeneral, 13f);
                tools.Add(_general);
                _choose = SetupKit.Pill(W("choose"), ToggleChoose, 13f);
                _choose.name = "choose-men";
                tools.Add(_choose);
            }
            tools.Add(SetupKit.Pill(W("clear"), () => { Sheet.Clear(_corner); Refresh(); }, 13f));
            tools.Add(SetupKit.Pill(W("reset"), () => { Sheet.Reset(_corner); Refresh(); }, 13f));
            panel.Add(tools);
            _rest = SetupKit.Column();
            panel.Add(_rest);
            panel = _rest;

            panel.Add(SetupKit.Text(W("formation"), 14f, true, SetupKit.Gold));
            VisualElement formations = SetupKit.Row();
            foreach (FormationOption formation in sheet.Formations) // js-for-of
            {
                string key = formation.Key;
                formations.Add(SetupKit.Pill(strings.Name(formation.Label), () => { Sheet.DrawUp(_corner, key); Refresh(); }, 13f));
            }
            panel.Add(formations);

            VisualElement play = SetupKit.Row();
            Label playWord = SetupKit.Text(W("play"), 13f, false, SetupKit.Muted);
            playWord.style.marginRight = 8;
            play.Add(playWord);
            _plays[0] = SetupKit.Pill(W("red"), () => PickPlay(0), 13f);
            _plays[1] = SetupKit.Pill(W("blue"), () => PickPlay(1), 13f);
            _plays[2] = SetupKit.Pill(W("watch"), () => PickPlay(MusterSheet.Watch), 13f);
            play.Add(_plays[0]);
            play.Add(_plays[1]);
            play.Add(_plays[2]);
            _stands = SetupKit.Pill(W("enemyStands"), () => { Sheet.EnemyStands = !Sheet.EnemyStands; SetupKit.Mark(_stands, Sheet.EnemyStands); }, 13f);
            _stands.name = "enemy-stands";
            play.Add(_stands);
            panel.Add(play);

            if (sheet.IsCustom)
            {
                // a custom battle's own tools: the weather, a random army by tier and budget, the unit picked to edit
                _tools = new CustomTools(sheet, strings, () => _corner, () => _floor.Unit, unit => Edit(_corner, unit, null));
                _tools.Changed += () => { _floor.Deselect(); PickPlay(Sheet.PlayAs); Refresh(); _tools.Update(); };
                panel.Add(_tools);
            }

            if (_saves != null) BuildSaves(panel);

            _fight = SetupKit.Pill(W("fight"), PressFight, 20f).Pad(PadMarks.Start);
            // (the one thing this screen is for: in the menus' gold)
            SetupKit.Mark(_fight, true);
            _fight.style.marginRight = 0;
            _fight.style.paddingTop = 12;
            _fight.style.paddingBottom = 12;
            _fight.style.marginBottom = 0;
            _foot.Add(_fight);
            _note = SetupKit.Text(strings.T("muster.hint"), 13f, false, SetupKit.Muted);
            _note.style.marginTop = 6;
            _foot.Add(_note);

            PickPlay(sheet.PlayAs);
            PickSide("red");
        }

        public VisualElement Root { get; }

        public MusterSheet Sheet { get; }

        /// <summary>Back was pressed.</summary>
        public event Action Back;

        /// <summary>Fight was pressed with men on both sides: the sheet, ready to send (<see cref="MusterSheet.Request"/>).</summary>
        public event Action<MusterSheet> Fight;

        public void Dispose() => _editor?.Dispose();

        private string W(string key) => SetupWords.Of(_strings, key);

        // ---- Saved sides: keep the side being edited under a name, load or forget one, copy it as a code, paste a code ----

        private void BuildSaves(VisualElement panel)
        {
            panel.Add(SetupKit.Text(W("saved"), 14f, true, SetupKit.Gold));
            panel.Add(SetupKit.Text(W("sideName"), 13f, false, SetupKit.Muted));
            _name = new TextField { value = "" };
            _name.style.marginBottom = 4;
            panel.Add(_name);
            VisualElement keep = SetupKit.Row();
            keep.Add(SetupKit.Pill(W("saveSide"), SaveSide, 13f));
            keep.Add(SetupKit.Pill(W("load"), LoadSide, 13f));
            keep.Add(SetupKit.Pill(W("delete"), DeleteSide, 13f));
            panel.Add(keep);
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.maxHeight = 84;
            list.style.minHeight = 28;
            list.style.marginBottom = 6;
            _kept = list.contentContainer;
            panel.Add(list);
            panel.Add(SetupKit.Text(W("sideCode"), 13f, false, SetupKit.Muted));
            _code = new TextField { value = "" };
            _code.style.marginBottom = 4;
            panel.Add(_code);
            VisualElement codes = SetupKit.Row();
            codes.Add(SetupKit.Pill(W("copyCode"), CopyCode, 13f));
            codes.Add(SetupKit.Pill(W("pasteCode"), PasteCode, 13f));
            panel.Add(codes);
            _codeNote = CodeWords.Line();
            panel.Add(_codeNote);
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
            CodeWords.Show(_codeNote, W("copied"), true);
        }

        // Paste: the text field's code if it holds one, else the clipboard's.
        private void PasteCode()
        {
            string code = string.IsNullOrWhiteSpace(_code.value) ? GUIUtility.systemCopyBuffer : _code.value;
            int men = _saves.LoadCode(_corner, code);
            string wrong = CodeWords.Wrong(code, CodeKind.Side, men > 0);
            CodeWords.Show(_codeNote, W(wrong ?? "loaded") + (wrong == null ? " " + men + " " + W("men") : ""), wrong == null);
            if (wrong != null) return;
            _code.value = "";
            Say(_codeNote.text);
            Refresh();
        }

        private void Say(string text)
        {
            _note.text = text;
            _floor?.Note(text);
        }

        private void ToggleErase()
        {
            _floor.Erase = !_floor.Erase;
            SetupKit.Mark(_erase, _floor.Erase);
            if (_floor.Erase) { EndGeneral(); EndChoose(); }
        }

        private void EndGeneral()
        {
            _floor.Leader = false;
            if (_general != null) SetupKit.Mark(_general, false);
        }

        // ---- The fighter editor: one man, those chosen, or a unit; this battle's only ----

        private Button _choose, _editChosen;
        private VersusCreatorPanel _editor;

        /// <summary>Makes the fighter editor (the creator's own panel) the first time a man is edited; null: a screen without one.</summary>
        public Func<VersusCreatorPanel> MakeEditor;

        /// <summary>The router's way to the face customiser (<see cref="VersusCreatorPanel.EditFace"/>), for one man at a time; null: none in this build.</summary>
        public Action<CustomFace, Action<CustomFace>> EditFace;

        /// <summary>The editor once made (the walks').</summary>
        public VersusCreatorPanel Editor => _editor;

        private void ToggleChoose()
        {
            bool on = !_floor.Choosing;
            if (!on) { EndChoose(); return; }
            _floor.Erase = false;
            SetupKit.Mark(_erase, false);
            EndGeneral();
            _floor.Deselect();
            _floor.Choosing = true;
            SetupKit.Mark(_choose, true);
            Say(W("chooseHint"));
        }

        private void EndChoose()
        {
            if (_choose == null) return;
            _floor.Choosing = false;
            SetupKit.Mark(_choose, false);
            _floor.ChooseNone();
        }

        // Edit: those chosen, else the man picked, else the unit picked in the list.
        private void ShowEdit()
        {
            if (_editChosen == null) return;
            int n = _floor.Chosen.Count;
            bool some = n > 0 || _floor.Picked.HasValue;
            _editChosen.text = n > 0 ? W("editChosen") + "  " + n : W(some ? "editHim" : "editTool");
            _editChosen.SetEnabled(some || _floor.Unit != null);
            SetupKit.Mark(_editChosen, some);
        }

        private void EditSelected()
        {
            IReadOnlyList<int> men = _floor.Chosen;
            if (men.Count > 0) Edit(_corner, Sheet.Men(_corner)[men[0]].Unit, men);
            else if (_floor.Picked is (string corner, int at)) Edit(corner, Sheet.Men(corner)[at].Unit, new[] { at });
            else if (_floor.Unit != null) Edit(_corner, _floor.Unit, null);
        }

        private static Button EditPill(string text, Action pressed, string name)
        {
            Button edit = SetupKit.Pill(text, pressed, 13f);
            edit.name = name;
            SetupKit.Mark(edit, true);
            return edit;
        }

        /// <summary>Opens the editor on the men named of the side, or on a whole unit (<paramref name="men"/> null).</summary>
        public void Edit(string corner, string unit, IReadOnlyList<int> men)
        {
            FighterPick man = Sheet.BuildOf(corner, unit, men);
            if (man == null || MakeEditor == null) return;
            if (_editor == null)
            {
                _editor = MakeEditor();
                Root.Add(_editor.Root);
            }
            _editor.EditFace = men != null && men.Count == 1 ? EditFace : null;
            string name = unit;
            foreach (UnitOption option in Sheet.Units(corner)) if (option.Key == unit) name = _strings.Name(option.Name); // js-for-of
            int n = men?.Count ?? Sheet.CountOf(corner, unit);
            void Done(string word) { _floor.Deselect(); Refresh(); _tools?.Update(); Say(W(word)); }
            _editor.OpenOn(man, men != null && men.Count > 1 ? n + " " + W("men") : n > 1 ? name + "  ·  " + n + " " + W("men") : name,
                (was, now, said) => { if (Sheet.Rebuild(corner, unit, men, was, now, said)) Done("edited"); },
                Sheet.IsRebuilt(corner, unit, men) ? () => { Sheet.AsMade(corner, unit, men); Done("restored"); } : (Action)null);
        }

        private void ToggleGeneral()
        {
            _floor.Leader = !_floor.Leader;
            if (_floor.Leader) { EndChoose(); _floor.Erase = false; SetupKit.Mark(_erase, false); Say(W("generalHint")); }
            SetupKit.Mark(_general, _floor.Leader);
        }

        private void PickPlay(int side)
        {
            Sheet.PlayAs = side;
            _stands.style.display = Sheet.IsCustom ? DisplayStyle.Flex : DisplayStyle.None;   // (a battle card keeps its own battle)
            SetupKit.Mark(_stands, Sheet.EnemyStands);
            SetupKit.Mark(_plays[0], side == 0);
            SetupKit.Mark(_plays[1], side == 1);
            SetupKit.Mark(_plays[2], side == MusterSheet.Watch);
            _tools?.Refresh();
            _floor.Redraw();
        }

        private void PickSide(string corner)
        {
            _corner = corner;
            _floor.Corner = corner;
            _floor.Erase = false;
            SetupKit.Mark(_erase, false);
            EndGeneral();
            EndChoose();
            _floor.Unit = null;
            _floor.Deselect();
            _unitButtons.Clear();
            _unitAdds.Clear();
            _unitCounts.Clear();
            _units.Clear();
            var options = new Dictionary<string, UnitOption>();
            foreach (UnitOption unit in Sheet.Units(corner)) options[unit.Key] = unit; // js-for-of
            // (the peoples of a side of several, then the units of the one opened: a side of three peoples has a hundred and more)
            _picks = Sheet.UnitPicks(corner);
            _pickView = null;
            _pickView = new PickView(_strings, _picks, null, null, null, entry => UnitCard(corner, options[entry.Id]), true);
            _pickView.Opened += () => { MarkUnits(); CountUnits(); };
            _units.Add(_pickView);
            if (_picks.Count > 0) PickUnit(_picks.Groups[0].Parts[0].Entries[0].Id);
            Refresh();
        }

        // A unit's card (musterpanel.js stripCard): its picture, name, what one man costs, a horse or shooter mark, how many are on the side; the one picked has
        // +5 and +50 to put more on open ground.
        private PickList _picks;
        private PickView _pickView;

        private VisualElement UnitCard(string corner, UnitOption unit)
        {
            string key = unit.Key;
            var card = SetupKit.Row();
            card.style.flexWrap = Wrap.NoWrap;
            card.style.marginBottom = 2;
            Button pick = SetupKit.Pill("", () => PickUnit(key), 13f);
            pick.style.marginRight = 6;
            pick.style.marginBottom = 0;
            pick.style.unityTextAlign = TextAnchor.MiddleLeft;
            pick.style.flexGrow = 1;
            pick.style.flexShrink = 1;
            pick.style.flexDirection = FlexDirection.Row;
            pick.style.alignItems = Align.Center;
            pick.style.paddingTop = 4;
            pick.style.paddingBottom = 4;
            pick.style.paddingLeft = 6;
            var pic = new VisualElement { name = "unit-portrait" };
            float wide = _low ? 30f : CardPortrait;
            pic.style.width = wide;
            pic.style.height = wide * 1.25f;
            pic.style.marginRight = 8;
            pic.style.flexShrink = 0;
            pic.style.backgroundColor = new Color(0.15f, 0.13f, 0.11f, 1f);
            pic.pickingMode = PickingMode.Ignore;
            if (_portraits != null && unit.PortraitKey != null) _portraits.Show(pic, unit.PortraitKey, wide);
            pick.Add(pic);
            VisualElement text = SetupKit.Column();
            text.pickingMode = PickingMode.Ignore;
            text.style.flexShrink = 1;
            Label name = SetupKit.Text(_strings.Name(unit.Name), 12f, true, SetupKit.Ink);
            name.pickingMode = PickingMode.Ignore;
            name.name = "unit-name";
            text.Add(name);
            string marks = (unit.Mounted ? "  " + _strings.T("muster.horse") : "") + (unit.Shoots ? "  " + _strings.T("muster.arm.bow") : "");
            Label cost = SetupKit.Text(unit.Cost.ToString("0") + " " + _strings.T("muster.ozUnit") + marks, 11f, false, SetupKit.Muted);
            cost.pickingMode = PickingMode.Ignore;
            cost.name = "unit-cost";
            text.Add(cost);
            pick.Add(text);
            Label count = SetupKit.Text("", 12f, true, SetupKit.Gold);
            count.pickingMode = PickingMode.Ignore;
            count.name = "unit-count";
            count.style.marginLeft = 6;
            count.style.flexShrink = 0;
            pick.Add(count);
            pick.tooltip = _strings.Name(unit.Name);
            card.Add(pick);
            VisualElement adds = SetupKit.Row();
            adds.style.flexWrap = Wrap.NoWrap;
            // (the adds keep their width: the card gives way. With the list's scrollbar in the panel the two squeezed to one character a line, "+" over "5")
            adds.style.flexShrink = 0;
            adds.style.display = DisplayStyle.None;
            adds.Add(AddButton(corner, key, 5));
            adds.Add(AddButton(corner, key, 50));
            card.Add(adds);
            _unitButtons[key] = pick;
            _unitAdds[key] = adds;
            _unitCounts[key] = count;
            return card;
        }

        private Button AddButton(string corner, string key, int n)
        {
            Button add = SetupKit.Pill("+" + n, () => AddMen(corner, key, n), 13f);
            add.style.marginRight = 4;
            add.style.marginBottom = 0;
            add.style.paddingLeft = 8;
            add.style.paddingRight = 8;
            add.tooltip = W("addMany");
            add.style.flexShrink = 0;
            add.style.whiteSpace = WhiteSpace.NoWrap;
            return add;
        }

        // +5 / +50: more men of the unit on open ground of the side's zone, as many as the caps and the room allow.
        private void AddMen(string corner, string key, int n)
        {
            int put = Sheet.AddMany(corner, key, n);
            if (put < n) Say(Sheet.Room(corner) < 1 ? CapWords(corner) : W("noRoomHere"));
            if (put > 0) Refresh();
        }

        private string CapWords(string corner)
        {
            bool sideFull = Sheet.Count(corner) >= Sheet.SideCap;
            double cap = sideFull ? Sheet.SideCap : Sheet.TotalCap;
            return T(sideFull ? "muster.capSide" : "muster.capTotal", "n", Math.Round(cap).ToString());
        }

        /// <summary>The picked card is gold: its name, cost and count take the dark ink on gold (they are light, muted and gold on the plate).</summary>
        private static void InkCard(Button card, bool on)
        {
            Label name = card.Q<Label>("unit-name"), cost = card.Q<Label>("unit-cost"), count = card.Q<Label>("unit-count");
            if (name != null) name.style.color = on ? SetupKit.OnGold : SetupKit.Ink;
            if (cost != null) cost.style.color = on ? SetupKit.OnGold : SetupKit.Muted;
            if (count != null) count.style.color = on ? SetupKit.OnGold : SetupKit.Gold;
        }

        private void PickUnit(string key)
        {
            _floor.Unit = key;
            _floor.Erase = false;
            SetupKit.Mark(_erase, false);
            EndGeneral();
            EndChoose();
            MarkUnits();
            ShowEdit();
            _tools?.Update();
        }

        // The unit picked is lit with its adds, where its group is the one open.
        private void MarkUnits()
        {
            string key = _floor.Unit;
            foreach (KeyValuePair<string, Button> each in _unitButtons) { SetupKit.Mark(each.Value, each.Key == key); InkCard(each.Value, each.Key == key); } // js-for-of
            foreach (KeyValuePair<string, VisualElement> each in _unitAdds) each.Value.style.display = each.Key == key ? DisplayStyle.Flex : DisplayStyle.None; // js-for-of
        }

        private void CountUnits()
        {
            foreach (KeyValuePair<string, Label> each in _unitCounts) // js-for-of
            {
                int n = Sheet.CountOf(_corner, each.Key);
                each.Value.text = n > 0 ? n.ToString() : "";
            }
        }

        // The tabs say each side's men and cost; the floor is drawn again; Fight is lit when both sides have men.
        private void Refresh()
        {
            string[] corners = { "red", "blue" };
            for (int i = 0; i < 2; i++)
            {
                SideCost cost = Sheet.Cost(corners[i]);
                _sides[i].text = W(corners[i]) + "  " + cost.Men + " " + W("men") + " · " + T("muster.oz", "n", Ounces(cost.Total));
                if (_low) _sides[i].text = W(corners[i]) + " " + cost.Men + " · " + Ounces(cost.Total) + " " + _strings.T("muster.ozUnit");
                _sides[i].tooltip = T("muster.costOf", "side", W(corners[i]), "n", Ounces(cost.Total)) + "\n" + _strings.T("muster.ppp");
                SetupKit.Mark(_sides[i], corners[i] == _corner);
            }
            // under the tabs: what the side picked costs, its men, and the caps (muster.costOf, capSide, capTotal)
            SideCost mine = Sheet.Cost(_corner);
            string line = T("muster.costOf", "side", W(_corner), "n", Ounces(mine.Total)) + "\n" + T("muster.men", "n", mine.Men.ToString());
            if (!double.IsInfinity(Sheet.SideCap)) line += " · " + T("muster.capSide", "n", Math.Round(Sheet.SideCap).ToString());
            if (!double.IsInfinity(Sheet.TotalCap))
                line += T("muster.inAll", "n", (Sheet.Count("red") + Sheet.Count("blue")).ToString(), "total", Math.Round(Sheet.TotalCap).ToString());
            _lines.text = line;
            CountUnits();
            ShowEdit();
            _tools?.Refresh();
            _fight.style.opacity = Sheet.CanFight ? 1f : 0.5f;
            _floor.Redraw();
        }

        private static string Ounces(double value) => Math.Round(value).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private string T(string key, params string[] vars)
        {
            var map = new Dictionary<string, string>();
            for (int i = 0; i + 1 < vars.Length; i += 2) map[vars[i]] = vars[i + 1];
            return _strings.T(key, map);
        }

        // The words on a side's ground on the map: whose ground it is; the side not picked adds its men (muster.yourGround, enemyGround, groundMen).
        private string GroundWords(string corner)
        {
            string word = T(corner == Sheet.PlayerCorner ? "muster.yourGround" : "muster.enemyGround");
            return corner == _corner ? word : T("muster.groundMen", "ground", word, "n", Sheet.Count(corner).ToString());
        }

        // ---- A man picked on the map (muster drawPick): who he is, play as him, make him general, take him out ----

        private void ShowPick()
        {
            _pick.Clear();
            var picked = _floor.Picked;
            if (!picked.HasValue)
            {
                int n = _floor.Chosen.Count;
                _pick.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (n == 0) return;
                _pick.Add(SetupKit.Text(n + " " + W("men"), 12f, true, SetupKit.Ink));
                VisualElement several = SetupKit.Row();
                several.Add(EditPill(W("edit"), EditSelected, "edit-several"));
                several.Add(SetupKit.Pill(W("chooseNone"), _floor.ChooseNone, 12f));
                _pick.Add(several);
                return;
            }
            string corner = picked.Value.Corner;
            int index = picked.Value.Index;
            IReadOnlyList<PlacedMan> men = Sheet.Men(corner);
            if (index >= men.Count) { _pick.style.display = DisplayStyle.None; return; }
            string unit = men[index].Unit;
            foreach (UnitOption option in Sheet.Units(corner)) if (option.Key == unit) { unit = _strings.Name(option.Name); break; } // js-for-of
            int general = Sheet.General(corner);
            bool leads = general == index;
            bool played = Sheet.Played(corner) == index;
            _pick.style.display = DisplayStyle.Flex;
            _pick.Add(SetupKit.Text((played ? "* " : "") + (leads ? T("muster.isGeneral") + ": " : "") + unit + " (" + W(corner) + ")", 12f, true, SetupKit.Ink));
            VisualElement row = SetupKit.Row();
            if (Sheet.IsCustom && MakeEditor != null)
            {
                string his = men[index].Unit;
                row.Add(EditPill(W("editHim"), () => Edit(corner, his, new[] { index }), "edit-him"));
                row.Add(SetupKit.Pill(W("editUnit"), () => Edit(corner, his, null), 12f));
            }
            if (Sheet.IsCustom)
            {
                if (!played)
                    row.Add(SetupKit.Pill(T("muster.playAs"), () =>
                    {
                        // (the man played and the general are two things, as the web's: playing as him leaves the general as he was)
                        Sheet.SetPlayed(corner, index);
                        PickPlay(corner == "red" ? 0 : 1);
                        _floor.Deselect();
                        Refresh();
                    }, 12f));
                else row.Add(SetupKit.Text(T("muster.playing"), 12f, true, SetupKit.Gold));
                if (!leads) row.Add(SetupKit.Pill(T("muster.makeGeneral"), () => { Sheet.SetGeneral(corner, index); _floor.Deselect(); Refresh(); }, 12f));
            }
            row.Add(SetupKit.Pill(T("muster.remove"), () => { Sheet.RemoveAt(corner, index); _floor.Deselect(); Refresh(); }, 12f));
            _pick.Add(row);
        }

        private void PressFight()
        {
            if (!Sheet.CanFight) { Say(W("needBoth")); return; }
            Fight?.Invoke(Sheet);
        }
    }
}
