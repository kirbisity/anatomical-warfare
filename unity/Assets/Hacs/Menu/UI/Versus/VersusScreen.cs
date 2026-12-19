using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// Deadliest Warrior (src/menu.js versus), the basic Unity version (D61): two corners, red and blue, each a list of the roster's fighters (name,
    /// short line of kit) with a Random button; Fight starts the bout with the two picked. Each corner also has a fighter's kit (riding, armour, weapons: a
    /// <see cref="VersusKitPanel"/>), My fighters and fighter codes, and the screen the character creator (a <see cref="VersusCreatorPanel"/>: Make a fighter).
    /// Built in code from the shared theme's colours.
    /// </summary>
    public sealed class VersusScreen : IDisposable
    {
        private const float PortraitWidth = 96f;
        /// <summary>A corner narrower than this (px) is laid out tight: the portrait goes, as the web's narrow pick drops its glyph.</summary>
        private const float TightBelow = 260f;
        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color Panel = new Color(0.07f, 0.06f, 0.05f, 0.82f);
        private static readonly Color RedSide = new Color(0.75f, 0.22f, 0.2f);
        private static readonly Color BlueSide = new Color(0.25f, 0.45f, 0.8f);

        private readonly Strings _strings;
        private readonly VersusFighters _fighters;
        private readonly Corner[] _corners = new Corner[2];
        private readonly Button _back, _fight;
        private readonly System.Random _dice;
        private readonly VersusStagePanel _panel;
        private readonly VersusMatchPanel.RandomFightButton _randomFight;

        private readonly MyFighters _mine;
        private readonly PortraitSheets _portraits;
        private readonly VersusKits _kits;
        private readonly VersusCreatorPanel _creator;
        private readonly Button _create;

        /// <param name="creator">The character creator (Make a fighter), or null for a screen without it; needs <paramref name="mine"/> too.</param>
        /// <param name="kits">What each fighter brings (riding, armour, adjusting his weapons: a <see cref="VersusKitPanel"/> in each corner), or null for a screen without.</param>
        /// <param name="mine">The saved fighters (My fighters), or null for a screen without them.</param>
        /// <param name="portraits">The portrait sheets (each pick's picture, as the rosters show it), or null for a screen without pictures.</param>
        public VersusScreen(Strings strings, VersusFighters fighters, int seed, MyFighters mine = null, PortraitSheets portraits = null, VersusStage stage = null, VersusKits kits = null, FighterCreator creator = null)
        {
            Stage = stage ?? new VersusStage();
            _kits = kits;
            _mine = mine;
            _portraits = portraits;
            _strings = strings;
            _fighters = fighters;
            _dice = new System.Random(seed);
            Root = new VisualElement { name = "versus" };
            Root.StretchToParentSize();
            Root.style.paddingTop = 24;
            Root.style.paddingBottom = 24;
            Root.style.paddingLeft = 24;
            Root.style.paddingRight = 24;

            _back = Flat("back");
            _back.clicked += () => Back?.Invoke();
            _back.style.alignSelf = Align.FlexStart;
            _back.style.flexShrink = 0;
            var top = new VisualElement { name = "top" };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.flexShrink = 0;
            top.Add(_back);
            _create = Flat("create-fighter");
            _create.style.display = creator == null || mine == null ? DisplayStyle.None : DisplayStyle.Flex;
            top.Add(_create);
            Root.Add(top);

            var row = new VisualElement { name = "corners" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexGrow = 1;
            row.style.flexShrink = 1;
            row.style.flexBasis = 0;   // the corners take the height the buttons leave; their lists scroll
            row.style.minHeight = 0;
            row.style.marginTop = 12;
            for (int i = 0; i < 2; i++)
            {
                _corners[i] = new Corner(this, i);
                row.Add(_corners[i].Root);
                if (i == 0) row.Add(Vs());
            }
            Root.Add(row);

            _panel = new VersusStagePanel(strings, Stage);
            _panel.Root.style.flexShrink = 0;
            Root.Add(_panel.Root);

            _fight = Flat("fight");
            _fight.style.alignSelf = Align.Center;
            _fight.style.flexShrink = 0;
            _fight.style.marginTop = 14;
            _fight.style.paddingLeft = 48;
            _fight.style.paddingRight = 48;
            _fight.style.fontSize = 22;
            _fight.style.color = Gold;
            _fight.style.borderTopColor = _fight.style.borderBottomColor = _fight.style.borderLeftColor = _fight.style.borderRightColor = Gold;
            _fight.clicked += () => Fought?.Invoke(_corners[0].Choice, _corners[1].Choice);
            _randomFight = new VersusMatchPanel.RandomFightButton(strings, () => RandomFight());
            _randomFight.style.alignSelf = Align.Center;
            _randomFight.style.flexShrink = 0;
            _randomFight.style.marginTop = 8;
            Root.Add(_fight);
            Root.Add(_randomFight);

            // the corners start with the home's old default (the plate knight against the Tosei samurai), else the list's first two
            _corners[0].Pick(AtLeastZero(_fighters.IndexOf("plate")));
            _corners[1].Pick(AtLeastZero(_fighters.IndexOf("tosei")));
            Keep(0, Stage.Red);   // a return from a fight finds the last picks kept
            Keep(1, Stage.Blue);
            _strings.LangChanged += Bind;
            Bind();

            if (creator != null && mine != null)
            {
                _creator = new VersusCreatorPanel(strings, fighters, creator);
                _creator.MineChanged += () => { foreach (Corner corner in _corners) corner.ShowKeptList(); };
                _creator.Saved += (name, corner) =>
                {
                    FighterPick made = mine.Kept(name);
                    if (made != null) PickKept(corner, made);
                };
                _create.clicked += () => _creator.Open();
                Root.Add(_creator.Root);
            }
        }

        public VisualElement Root { get; }

        /// <summary>How the bout is played (side and place) and the last picks; the router hands it to <see cref="VersusStage.Request"/>.</summary>
        public VersusStage Stage { get; }

        /// <summary>The panel's own pressing (tests): the side played, the place.</summary>
        public VersusStagePanel StagePanel => _panel;

        public event Action Back;

        /// <summary>Fight was pressed: the red corner's fighter and the blue's (a roster fighter or a saved or pasted one; VersusFighters.Request).</summary>
        public event Action<FighterPick, FighterPick> Fought;

        /// <summary>The fighter picked in a corner (0 red, 1 blue), by index.</summary>
        public int Picked(int corner) => _corners[corner].Index;

        /// <summary>Picks a fighter in a corner (what pressing him does).</summary>
        public void Pick(int corner, int index) => _corners[corner].Pick(index);

        /// <summary>Random: draws a fighter for the corner.</summary>
        public void Randomise(int corner) => _corners[corner].Pick(_fighters.Draw(_dice.Next()));

        /// <summary>
        /// Random fight: two fighters of about the same cost and period are drawn (the same two for the same seed), put in the corners, and the bout starts
        /// at once. False where the roster has no fair pair.
        /// </summary>
        public bool RandomFight(int? seed = null)
        {
            int[] pair = _fighters.Match.RandomPair(seed ?? _dice.Next());
            if (pair == null) return false;
            _corners[0].Pick(pair[0]);
            _corners[1].Pick(pair[1]);
            Fought?.Invoke(_corners[0].Choice, _corners[1].Choice);
            return true;
        }

        /// <summary>Puts a saved or pasted fighter in a corner (what pressing him in My fighters, or Use code, does).</summary>
        public void PickKept(int corner, FighterPick fighter) => _corners[corner].PickKept(fighter);

        /// <summary>What a corner fights with now.</summary>
        public FighterPick Choice(int corner) => _corners[corner].Choice;

        /// <summary>The character creator's panel (tests): null for a screen without one.</summary>
        public VersusCreatorPanel Creator => _creator;

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            _creator?.Dispose();
        }

        private void Bind()
        {
            _back.text = _strings.T("common.back");
            _create.text = CreatorWords.Of(_strings, "create");
            _fight.text = _strings.T("menu.versus.fight");
            _panel.Bind();
            _randomFight.Refresh();
            foreach (Corner corner in _corners) corner.Bind();
        }

        private void Keep(int corner, FighterPick pick)
        {
            if (pick == null) return;
            if (pick.IsSaved) _corners[corner].PickKept(pick);
            else _corners[corner].Pick(pick.Index);
        }

        private static int AtLeastZero(int index) => index < 0 ? 0 : index;

        private static Button Flat(string name)
        {
            var button = new Button { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.backgroundColor = new Color(0, 0, 0, 0.35f);
            button.style.color = Gold;
            button.style.fontSize = 15;
            button.style.paddingTop = button.style.paddingBottom = 8;
            button.style.paddingLeft = button.style.paddingRight = 18;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = 0;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.5f);
            return button;
        }

        private Label Vs()
        {
            var vs = new Label(_strings.T("menu.versus.vs")) { name = "vs" };
            vs.style.alignSelf = Align.Center;
            vs.style.color = Gold;
            vs.style.fontSize = 26;
            vs.style.marginLeft = vs.style.marginRight = 14;
            return vs;
        }

        // One corner: its colour and title, the fighter picked (name, faction, line of kit), Random, and the list.
        private sealed class Corner
        {
            private readonly VersusScreen _owner;
            private readonly int _side;
            private readonly Label _title, _name, _line;
            private readonly VisualElement _portrait;
            private readonly Button _random;
            private readonly Button[] _rows;
            private readonly ScrollView _list;
            private FighterPick _custom;
            private string _keptName;
            private readonly Label _note;
            private readonly VersusMatchPanel.RatingLine _rating;
            private readonly VisualElement _kept;
            private readonly TextField _code;
            private readonly VersusKitPanel _kitPanel;

            private bool _tight;

            /// <summary>A corner under <see cref="TightBelow"/> wide (a phone upright): no portrait beside the name, a smaller name, less padding, so what is left reads.</summary>
            private void Fit(float width)
            {
                bool tight = width > 0 && width < TightBelow;
                if (tight == _tight) return;
                _tight = tight;
                float pad = tight ? 8 : 14;
                Root.style.paddingLeft = Root.style.paddingRight = pad;
                _name.style.fontSize = tight ? 18 : 26;
                _portrait.style.display = !tight && _owner._portraits != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            public Corner(VersusScreen owner, int side)
            {
                _owner = owner;
                _side = side;
                Color colour = side == 0 ? RedSide : BlueSide;
                Root = new VisualElement { name = side == 0 ? "corner-red" : "corner-blue" };
                Root.style.flexGrow = 1;
                Root.style.flexBasis = 0;
                Root.style.backgroundColor = Panel;
                Root.style.borderTopWidth = 3;
                Root.style.borderTopColor = colour;
                Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 14;
                // (a phone upright, 393 px: the two corners are ~160 px each, and a 96 px portrait leaves the name 24 px: the web's narrow pick drops its glyph and line)
                Root.RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.width));

                _title = new Label { name = "corner-title" };
                _title.style.color = colour;
                _title.style.fontSize = 14;
                _name = new Label { name = "fighter-name" };
                _name.style.color = Gold;
                _name.style.fontSize = 26;
                _line = new Label { name = "fighter-line" };
                _line.style.color = Dim;
                _line.style.fontSize = 14;
                _line.style.whiteSpace = WhiteSpace.Normal;
                _line.style.marginBottom = 8;
                _random = Flat("random");
                _random.style.alignSelf = Align.FlexStart;
                _random.style.marginBottom = 8;
                _random.clicked += () => owner.Randomise(side);

                // the pick's portrait (the card sheet's cell, 300x380) beside his name and line, when the screen has the sheets
                var head = new VisualElement { name = "pick" };
                head.style.flexDirection = FlexDirection.Row;
                head.style.alignItems = Align.FlexStart;
                _portrait = new VisualElement { name = "portrait", pickingMode = PickingMode.Ignore };
                _portrait.style.width = PortraitWidth;
                _portrait.style.height = PortraitWidth * 380f / 300f;
                _portrait.style.marginRight = 12;
                _portrait.style.flexShrink = 0;
                _portrait.style.display = owner._portraits == null ? DisplayStyle.None : DisplayStyle.Flex;
                var words = new VisualElement();
                words.style.flexGrow = 1;
                words.style.flexShrink = 1;
                words.Add(_name);
                words.Add(_line);
                head.Add(_portrait);
                head.Add(words);
                Root.Add(_title);
                Root.Add(head);
                _rating = new VersusMatchPanel.RatingLine(owner._strings, owner._fighters.Match);
                Root.Add(_rating);
                Root.Add(_random);

                if (owner._kits != null)
                {
                    _kitPanel = new VersusKitPanel(owner._strings, owner._kits);
                    _kitPanel.Adjusted += fighter => { PickKept(fighter); if (owner._mine != null) SaveThis(); };
                    Root.Add(_kitPanel.Root);
                }

                if (owner._mine != null)
                {
                    _note = new Label { name = "saved-note" };
                    _note.style.color = Dim;
                    _note.style.fontSize = 12;
                    var keep = new VisualElement { name = "my-fighters" };
                    keep.style.marginBottom = 8;
                    var heading = new Label { name = "my-fighters-title" };
                    heading.style.color = Gold;
                    heading.style.fontSize = 13;
                    keep.Add(heading);
                    var keptList = new ScrollView(ScrollViewMode.Vertical) { name = "kept" };
                    keptList.style.maxHeight = 72;
                    _kept = keptList.contentContainer;
                    keep.Add(keptList);
                    var buttons = new VisualElement();
                    buttons.style.flexDirection = FlexDirection.Row;
                    buttons.style.flexWrap = Wrap.Wrap;
                    buttons.Add(Small("save-fighter", SaveThis));
                    buttons.Add(Small("delete-fighter", DeleteKept));
                    buttons.Add(Small("copy-code", CopyCode));
                    keep.Add(buttons);
                    _code = new TextField { name = "fighter-code", value = "" };
                    keep.Add(_code);
                    keep.Add(Small("use-code", UseCode));
                    keep.Add(_note);
                    Root.Add(keep);
                }

                var list = _list = new ScrollView(ScrollViewMode.Vertical) { name = "fighters" };
                list.style.flexGrow = 1;
                list.style.flexShrink = 1;
                _rows = new Button[owner._fighters.Fighters.Count];
                for (int i = 0; i < _rows.Length; i++)
                {
                    int at = i;
                    Button row = Flat("fighter-" + owner._fighters.Fighters[i].Key);
                    row.style.unityTextAlign = TextAnchor.MiddleLeft;
                    row.style.borderTopWidth = row.style.borderLeftWidth = row.style.borderRightWidth = 0;
                    row.style.fontSize = 14;
                    row.clicked += () => Pick(at);
                    _rows[i] = row;
                    list.Add(row);
                }
                Root.Add(list);
            }

            public VisualElement Root { get; }

            public int Index { get; private set; } = -1;

            /// <summary>What the corner fights with: a saved or pasted fighter, else the roster's one picked.</summary>
            public FighterPick Choice => _kitPanel?.Pick ?? _custom ?? FighterPick.Roster(Index);

            private static Button Small(string name, Action pressed)
            {
                Button button = Flat(name);
                button.clicked += pressed;
                button.style.fontSize = 12;
                button.style.paddingTop = button.style.paddingBottom = 4;
                button.style.paddingLeft = button.style.paddingRight = 10;
                button.style.marginRight = 6;
                button.style.marginBottom = 4;
                return button;
            }

            private string W(string key) => SetupWords.Of(_owner._strings, key);

            private void Say(string text) => _note.text = text;

            public void PickKept(FighterPick fighter)
            {
                _custom = fighter;
                _kitPanel?.Set(fighter);
                Show();
            }

            // Save this fighter: the one shown (roster or saved or pasted) is kept under his title.
            private void SaveThis()
            {
                string name = _owner._mine.Save(Choice);
                if (name == null) { Say(W("saveFailed")); return; }
                _keptName = name;
                Say(W("fighterSaved"));
                ShowKept();
            }

            private void DeleteKept()
            {
                if (_keptName == null) { Say(W("pickSaved")); return; }
                _owner._mine.Delete(_keptName);
                _keptName = null;
                ShowKept();
            }

            private void CopyCode()
            {
                if (Choice.Index < 0 && !Choice.IsSaved) return;
                string code = _owner._mine.Code(Choice);
                _code.value = code;
                GUIUtility.systemCopyBuffer = code;
                Say(W("copied"));
            }

            // Use code: the field's code if it holds one, else the clipboard's; the fighter it holds fights in this corner.
            private void UseCode()
            {
                string code = string.IsNullOrWhiteSpace(_code.value) ? GUIUtility.systemCopyBuffer : _code.value;
                FighterPick fighter = _owner._mine.FromCode(code);
                if (fighter == null) { Say(W("notFighter")); return; }
                _code.value = "";
                PickKept(fighter);
            }

            public void ShowKeptList() => ShowKept();

            private void ShowKept()
            {
                if (_kept == null) return;
                _kept.Clear();
                bool found = false;
                foreach (string kept in _owner._mine.Names()) // js-for-of
                {
                    string each = kept;
                    found |= each == _keptName;
                    Button row = Small("kept-" + each, () => { _keptName = each; PickKept(_owner._mine.Kept(each)); ShowKept(); });
                    row.text = _owner._strings.Name(each);
                    row.style.backgroundColor = each == _keptName ? new Color(0.93f, 0.86f, 0.7f, 0.25f) : new Color(0, 0, 0, 0.2f);
                    _kept.Add(row);
                }
                if (!found) _keptName = null;
            }

            public void Bind()
            {
                _title.text = _owner._strings.T(_side == 0 ? "menu.versus.red" : "menu.versus.blue");
                _random.text = W("randomFighter");
                if (_kept != null)
                {
                    Root.Q<Label>("my-fighters-title").text = W("myFighters");
                    Root.Q<Button>("save-fighter").text = W("saveFighter");
                    Root.Q<Button>("delete-fighter").text = W("delete");
                    Root.Q<Button>("copy-code").text = W("copyCode");
                    Root.Q<Button>("use-code").text = W("useCode");
                    ShowKept();
                }
                for (int i = 0; i < _rows.Length; i++) _rows[i].text = _owner._strings.Name(_owner._fighters.Fighters[i].Name);
                _kitPanel?.Bind();
                Show();
            }

            public void Pick(int index)
            {
                if (index < 0 || index >= _rows.Length) return;
                Index = index;
                _custom = null;
                _kitPanel?.Set(FighterPick.Roster(index));
                Show();
                if (_list.panel != null) _list.ScrollTo(_rows[index]);
            }

            private void Show()
            {
                for (int i = 0; i < _rows.Length; i++) _rows[i].style.backgroundColor = i == Index && _custom == null ? new Color(0.93f, 0.86f, 0.7f, 0.25f) : new Color(0, 0, 0, 0.2f);
                if (_custom != null)
                {
                    _name.text = _owner._strings.Name(_owner._mine.TitleOf(_custom));
                    _line.text = W("myFighter");
                    ShowPortrait(null);
                    _rating.Show(-1);
                    return;
                }
                if (Index < 0) return;
                FighterOption fighter = _owner._fighters.Fighters[Index];
                _name.text = _owner._strings.Name(fighter.Name);
                _line.text = fighter.Line;
                ShowPortrait(fighter.PortraitKey);
                _rating.Show(Index);
            }

            // A roster fighter's picture; a saved or pasted man has none (he is drawn from his own inputs, which the sheets do not hold): the frame is emptied.
            private void ShowPortrait(string key)
            {
                if (_owner._portraits == null) return;
                _portrait.style.backgroundImage = StyleKeyword.None;
                if (key != null) _owner._portraits.Show(_portrait, key, PortraitWidth);
            }
        }
    }
}
