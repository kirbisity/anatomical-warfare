using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// Deadliest Warrior (src/menu.js versus): two corners, red and blue, each with region tabs, the region's faction tabs and the faction's portrait carousel
    /// (a <see cref="CornerPicker"/>, opening on the faction's flagship), the fighter's name, stars and kit, and a Random button; Fight starts the bout with the two picked. Each corner also has a fighter's kit (riding, armour, weapons: a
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
        private readonly VersusPicker _picker;
        private readonly VisualElement _row, _fightBar;
        private readonly Label _vs;
        private ScrollView _page;
        private bool _narrow;

        private readonly MyFighters _mine;
        private readonly PortraitSheets _portraits;
        private readonly VersusKits _kits;
        private readonly VersusCreatorPanel _creator;
        private readonly Button _create;
        private readonly Label _heading;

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
            _picker = VersusPicker.Of(fighters);
            _dice = new System.Random(seed);
            Root = new VisualElement { name = "versus" };
            Root.StretchToParentSize();
            Root.style.paddingTop = 24;
            Root.style.paddingBottom = 24;
            Root.style.paddingLeft = 24;
            Root.style.paddingRight = 24;

            _back = SetupKit.BackButton(strings.T("common.back"), () => Back?.Invoke());
            _back.style.flexShrink = 0;
            var top = new VisualElement { name = "top" };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.flexShrink = 0;
            top.Add(_back);
            _heading = SetupKit.Title("");
            _heading.style.flexShrink = 1;
            top.style.alignItems = Align.Center;
            top.Add(_heading);
            _create = Flat("create-fighter").Pad(PadMarks.Y);
            _create.style.display = creator == null || mine == null ? DisplayStyle.None : DisplayStyle.Flex;
            top.Add(_create);
            Root.Add(top);

            var row = _row = new VisualElement { name = "corners" };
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
                if (i == 0) row.Add(_vs = Vs());
            }
            Root.Add(row);

            _panel = new VersusStagePanel(strings, Stage, fighters.WeathersOf);
            _panel.Root.style.flexShrink = 0;
            Root.Add(_panel.Root);

            _fight = Flat("fight").Pad(PadMarks.Start);
            _fight.style.alignSelf = Align.Center;
            _fight.style.flexShrink = 0;
            _fight.style.marginTop = 14;
            _fight.style.paddingLeft = 48;
            _fight.style.paddingRight = 48;
            _fight.style.fontSize = 22;
            _fight.style.color = Gold;
            _fight.style.borderTopColor = _fight.style.borderBottomColor = _fight.style.borderLeftColor = _fight.style.borderRightColor = Gold;
            _fight.clicked += () => Fight();
            _randomFight = new VersusMatchPanel.RandomFightButton(strings, () => RandomFight());
            _randomFight.style.alignSelf = Align.Center;
            _randomFight.style.flexShrink = 0;
            _randomFight.style.marginTop = 14;
            _fight.style.marginRight = 14;
            // (Fight and Random fight sit in a bar of their own: on a phone it stays at the bottom while the rest scrolls. Side by side: one over the other they took the line that the corners
            // need for a kit with many armours, Japan's)
            _fightBar = new VisualElement { name = "fight-bar" };
            _fightBar.style.flexShrink = 0;
            _fightBar.style.flexDirection = FlexDirection.Row;
            _fightBar.style.justifyContent = Justify.Center;
            _fightBar.style.alignItems = Align.Center;
            _fightBar.Add(_fight);
            _fightBar.Add(_randomFight);
            Root.Add(_fightBar);
            // a phone upright (the web's narrow width): one scroll, the corners stacked, the bar kept (Breakpoints.Narrow, as the setup screen)
            Root.RegisterCallback<GeometryChangedEvent>(e => Narrow(e.newRect.width, e.newRect.height));

            // the corners start on the web's factions (England against the Japanese), each carousel on its faction's flagship
            Keep(0, Stage.Red, Stage.RedCard);   // a return from a fight finds the last picks kept
            Keep(1, Stage.Blue, Stage.BlueCard);
            _strings.LangChanged += Bind;
            Bind();

            if (creator != null && mine != null)
            {
                _creator = new VersusCreatorPanel(strings, fighters, creator);
                _creator.ArmourOf = _picker.ArmourOf;
                _creator.Portraits = portraits;
                _creator.Peoples = _picker;
                _creator.FactionColour = key => _picker.Faction(key)?.Colour;
                _creator.MineChanged += () => { foreach (Corner corner in _corners) corner.ShowKeptList(); };
                _creator.Saved += (name, corner) =>
                {
                    FighterPick made = mine.Kept(name);
                    if (made != null) PickKept(corner, made);
                };
                _create.clicked += () => _creator.Open();
                // Copy: the creator opens on the corner's fighter as he stands (FighterCreator.Copy, the one FromFighter makes it by), the one this panel's creator keeps.
                SeedCreator = pick => { _creator.OpenFrom(pick); return true; };
                Root.Add(_creator.Root);
                Bind();   // (the Copy buttons show now that the creator is here)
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

        /// <summary>Picks a roster fighter in a corner (his faction's carousel turns to him).</summary>
        public void Pick(int corner, int index) => _corners[corner].Pick(index);

        /// <summary>Random: draws a fighter for the corner.</summary>
        public void Randomise(int corner) => _corners[corner].Pick(_fighters.Draw(_dice.Next()));

        /// <summary>
        /// Opens the character creator seeded from a corner's fighter (the Copy button): set in the constructor to the creator's own Copy
        /// (<see cref="VersusCreatorPanel.OpenFrom"/>), true where it took him. Null (the Copy button hidden) on a screen without a creator.
        /// </summary>
        public Func<FighterPick, bool> SeedCreator { get; set; }

        /// <summary>The face the player keeps and wears (the face customiser's), put on a man the creator starts new; the router hands it in. Left null, a new man has his own face.</summary>
        public Func<CustomFace> KeptFace
        {
            get => _creator?.KeptFace;
            set { if (_creator != null) _creator.KeptFace = value; }
        }

        /// <summary>The router's way to the face customiser for a fighter's face (see <see cref="VersusCreatorPanel.EditFace"/>).</summary>
        public Action<CustomFace, Action<CustomFace>> EditFace
        {
            get => _creator?.EditFace;
            set { if (_creator != null) _creator.EditFace = value; }
        }

        /// <summary>The Copy button pressed on a corner: the creator opens on that corner's fighter. False where there is no creator or it would not take him.</summary>
        /// <summary>Opens the character creator on a new man wearing a face (the face customiser's "Copy to a new fighter"); false where this screen has no creator.</summary>
        public bool MakeFighterWith(CustomFace face)
        {
            if (_creator == null) return false;
            _creator.OpenWith(face);
            return true;
        }

        public bool CopyFighter(int corner) => _creator != null && SeedCreator != null && SeedCreator(_corners[corner].Choice);

        /// <summary>The picker's structure (the regions, factions and cards the carousels turn through).</summary>
        public VersusPicker Picker => _picker;

        /// <summary>A corner's state: its faction, card and the fighter in his place (tests).</summary>
        public PickerCorner State(int corner) => _corners[corner].State;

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
            Fight();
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
            SetupKit.SayBack(_back, _strings.T("common.back"));
            _heading.text = _strings.T("menu.home.versus.title");
            _create.text = CreatorWords.Of(_strings, "create");
            _fight.text = _strings.T("menu.versus.fight");
            _panel.Bind();
            _randomFight.Refresh();
            foreach (Corner corner in _corners) corner.Bind();
        }

        // The bout begins: where each corner stands on its carousel is noted for the return, then the router is told.
        private void Fight()
        {
            Stage.RedCard = _corners[0].CardMark();
            Stage.BlueCard = _corners[1].CardMark();
            Fought?.Invoke(_corners[0].Choice, _corners[1].Choice);
        }

        private void Keep(int corner, FighterPick pick, string card)
        {
            if (pick == null) return;
            if (card != null && _corners[corner].RestoreCard(card, pick)) return;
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

        private void Narrow(float width, float height)
        {
            bool narrow = width > 0 && Hacs.Menu.Breakpoints.Narrow(width, height);
            if (narrow == _narrow) return;
            _narrow = narrow;
            _heading.style.fontSize = narrow ? 20 : new StyleLength(StyleKeyword.Null);
            Root.style.paddingLeft = Root.style.paddingRight = narrow ? 12 : 24;
            Root.style.paddingTop = Root.style.paddingBottom = narrow ? 12 : 24;
            if (narrow)
            {
                if (_page == null)
                {
                    _page = new ScrollView(ScrollViewMode.Vertical) { name = "versus-page" };
                    _page.style.flexGrow = 1;
                    _page.style.flexShrink = 1;
                    _page.style.flexBasis = 0;
                    _page.style.minHeight = 0;
                }
                Root.Insert(Root.IndexOf(_row), _page);
                _page.Add(_row);
                _page.Add(_panel.Root);
            }
            else if (_page != null && _page.parent != null)
            {
                int at = Root.IndexOf(_page);
                _page.RemoveFromHierarchy();
                Root.Insert(at, _row);
                Root.Insert(at + 1, _panel.Root);
            }
            // the corners stacked at full width (red, VS, blue), each as tall as its words; beside each other they take the height the bar leaves
            _row.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            _row.style.flexGrow = narrow ? 0 : 1;
            _row.style.flexShrink = narrow ? 0 : 1;
            _row.style.flexBasis = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            _vs.style.marginLeft = _vs.style.marginRight = narrow ? 0 : 14;
            _vs.style.marginTop = _vs.style.marginBottom = narrow ? 4 : 0;
            _fightBar.style.flexWrap = narrow ? Wrap.Wrap : Wrap.NoWrap;
            _fight.style.marginTop = narrow ? 8 : 14;
            _fight.style.paddingLeft = _fight.style.paddingRight = narrow ? 28 : 48;
            _fight.style.marginRight = narrow ? 8 : 14;
            _randomFight.style.marginTop = narrow ? 8 : 14;
            foreach (Corner corner in _corners) corner.Narrow(narrow);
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

        // One corner: its colour and title, the picker (regions, factions, the faction's carousel), the fighter's name, stars and kit, Random, and My fighters.
        private sealed class Corner
        {
            private readonly VersusScreen _owner;
            private readonly int _side;
            private readonly PickerCorner _state;
            private readonly CornerPicker _tabs;
            private readonly Label _title, _name, _line, _em, _period;
            private readonly Button _random, _armour, _copy;
            private string _keptName;
            private readonly Label _note;
            private readonly VersusMatchPanel.RatingLine _rating;
            private readonly VisualElement _kept;
            private readonly TextField _code;
            private readonly VersusKitPanel _kitPanel;

            private bool _tight;
            private ScrollView _scroll;
            private VisualElement _content;

            /// <summary>From this width (a desk's screen of 1080 lines and more) who he is stands beside what he brings, so his weapons and armour are seen without scrolling.</summary>
            private const float HalvesFrom = 640f;
            private VisualElement _halves, _who;

            private void Halve(bool on)
            {
                _halves.style.flexDirection = on ? FlexDirection.Row : FlexDirection.Column;
                _who.style.width = on ? Length.Percent(37) : new StyleLength(StyleKeyword.Auto);
                _who.style.marginRight = on ? 16 : 0;
                if (_kitPanel == null) return;
                _kitPanel.Root.style.flexGrow = on ? 1 : 0;
                _kitPanel.Root.style.flexBasis = on ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);
            }

            /// <summary>A corner under <see cref="TightBelow"/> wide (a phone upright): no portrait beside the name, a smaller name, less padding, so what is left reads.</summary>
            private void Fit(float width)
            {
                Halve(width >= HalvesFrom);
                bool tight = width > 0 && width < TightBelow;
                if (tight == _tight) return;
                _tight = tight;
                float pad = tight ? 8 : 14;
                Root.style.paddingLeft = Root.style.paddingRight = pad;
                _name.style.fontSize = tight ? 18 : 26;
            }

            /// <summary>
            /// A phone upright: the corner is full width and as tall as its words, and the screen scrolls as one (no scroll of its own);
            /// the carousel is smaller to fit. Beside the other corner (the desk) it scrolls by itself, as before.
            /// </summary>
            public void Narrow(bool narrow)
            {
                Root.style.flexGrow = narrow ? 0 : 1;
                Root.style.flexShrink = 0;
                Root.style.flexBasis = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
                if (narrow) { _scroll.RemoveFromHierarchy(); Root.Add(_content); }
                else { _scroll.Add(_content); Root.Add(_scroll); }
                _tabs.Carousel.Compact = narrow;
                _name.style.whiteSpace = WhiteSpace.Normal;
                _period.style.whiteSpace = WhiteSpace.Normal;
            }

            public Corner(VersusScreen owner, int side)
            {
                _owner = owner;
                _side = side;
                _state = new PickerCorner(owner._picker, owner._picker.StartFactions[side]);
                Color colour = side == 0 ? RedSide : BlueSide;
                Root = new VisualElement { name = side == 0 ? "corner-red" : "corner-blue" };
                Root.style.flexGrow = 1;
                Root.style.flexBasis = 0;
                Root.style.minWidth = 0;
                Root.style.backgroundColor = Panel;
                Root.style.borderTopWidth = 3;
                Root.style.borderTopColor = colour;
                Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 14;
                // (a phone upright, 393 px: the two corners are ~160 px each, and a 96 px portrait leaves the name 24 px: the web's narrow pick drops its glyph and line)
                Root.RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.width));

                // (the corner scrolls where the screen is short: the carousel, kit and My fighters are taller than the old list was)
                _scroll = new ScrollView(ScrollViewMode.Vertical) { name = "corner-body" };
                _scroll.style.flexGrow = 1;
                _scroll.style.flexShrink = 1;
                Root.Add(_scroll);
                var body = _content = new VisualElement { name = "corner-content" };
                _scroll.Add(body);

                _title = new Label { name = "corner-title" };
                _title.style.color = colour;
                _title.style.fontSize = 14;
                _tabs = new CornerPicker(owner._strings, owner._picker, _state, owner._portraits);
                _tabs.Changed += OnPicked;
                _em = new Label { name = "fighter-em" };
                _em.style.color = Dim;
                _em.style.fontSize = 12;
                _em.style.unityFontStyleAndWeight = FontStyle.Italic;
                _name = new Label { name = "fighter-name" };
                _name.style.color = Gold;
                _name.style.fontSize = 26;
                _line = new Label { name = "fighter-line" };
                _line.style.color = Dim;
                _line.style.fontSize = 14;
                _line.style.whiteSpace = WhiteSpace.Normal;
                _line.style.marginBottom = 4;
                _period = new Label { name = "fighter-period" };
                _period.style.color = Dim;
                _period.style.fontSize = 12;
                _period.style.marginBottom = 6;
                _random = Flat("random").Pad(PadMarks.X);
                _random.clicked += () => owner.Randomise(side);
                _random.style.marginRight = 6;
                _armour = Flat("armour");
                _armour.clicked += OpenArmour;
                _armour.style.marginRight = 6;
                _copy = Flat("copy-fighter");
                _copy.clicked += () => owner.CopyFighter(side);
                var buttons = new VisualElement { name = "pick-buttons" };
                buttons.style.flexDirection = FlexDirection.Row;
                buttons.style.flexWrap = Wrap.Wrap;
                buttons.style.marginBottom = 8;
                buttons.Add(_random);
                buttons.Add(_armour);
                buttons.Add(_copy);

                body.Add(_title);
                body.Add(_tabs.Root);
                _halves = new VisualElement { name = "corner-halves" };
                _who = new VisualElement { name = "corner-who" };
                _who.style.flexShrink = 0;
                _halves.Add(_who);
                body.Add(_halves);
                _who.Add(_em);
                _who.Add(_name);
                _rating = new VersusMatchPanel.RatingLine(owner._strings);
                _who.Add(_rating);
                _who.Add(_line);
                _who.Add(_period);
                _who.Add(buttons);

                if (owner._kits != null)
                {
                    _kitPanel = new VersusKitPanel(owner._strings, owner._kits) { Host = owner.Root, Portraits = owner._portraits };
                    // An adjusted fighter stands in his card's place; he is kept in My fighters only when the player presses Keep (web: setFighter, not saveFighter).
                    _kitPanel.Adjusted += fighter => { _state.Adjust(fighter); _kitPanel.Set(fighter); Redraw(); };
                    _halves.Add(_kitPanel.Root);
                    _kitPanel.Set(_state.Choice);
                }

                if (owner._mine != null)
                {
                    _note = new Label { name = "saved-note" };
                    _note.style.color = Dim;
                    _note.style.fontSize = 13;
                    _note.style.whiteSpace = WhiteSpace.Normal;
                    var keep = new VisualElement { name = "my-fighters" };
                    keep.style.marginBottom = 8;
                    // (folded: the fighters kept and their codes are asked for less often than what this one carries)
                    VisualElement folded = _folded = new VisualElement { name = "my-fighters-body" };
                    folded.style.display = DisplayStyle.None;
                    keep.Add(Small("my-fighters-title", () => { _foldAsked = true; Unfold(folded.style.display == DisplayStyle.None); }));
                    keep.Add(folded);
                    var keptList = new ScrollView(ScrollViewMode.Vertical) { name = "kept" };
                    keptList.style.maxHeight = 72;
                    _kept = keptList.contentContainer;
                    folded.Add(keptList);
                    var keepButtons = new VisualElement();
                    keepButtons.style.flexDirection = FlexDirection.Row;
                    keepButtons.style.flexWrap = Wrap.Wrap;
                    keepButtons.Add(Small("save-fighter", SaveThis));
                    keepButtons.Add(Small("delete-fighter", DeleteKept));
                    keepButtons.Add(Small("copy-code", CopyCode));
                    folded.Add(keepButtons);
                    _code = new TextField { name = "fighter-code", value = "" };
                    folded.Add(_code);
                    folded.Add(Small("use-code", UseCode));
                    folded.Add(_note);
                    _who.Add(keep);
                }
            }

            public VisualElement Root { get; }

            public PickerCorner State => _state;

            /// <summary>The roster fighter the corner has (his index in the roster), -1 where he stands on a card of his faction's own look, or a kept or pasted man does.</summary>
            public int Index => _state.Custom == null ? _state.Card.Warrior : _state.Custom.Index;

            /// <summary>What the corner fights with: what was chosen for him (kit), else the fighter in the card's place, else the card's.</summary>
            public FighterPick Choice => _kitPanel?.Pick ?? _state.Choice;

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

            private void Say(string text, bool good = true) { if (_note != null) CodeWords.Show(_note, text, good); }

            // A tab or the carousel moved the corner: its kit panel is handed the fighter now standing, and the words follow.
            private void OnPicked()
            {
                _kitPanel?.Set(_state.Choice);
                Show();
            }

            private void OpenArmour()
            {
                FighterPick pick = Choice;
                ArmourPop.Open(_owner.Root, _owner._strings, _owner._portraits, _owner._picker.ArmourOf(pick), TitleShown());
            }

            /// <summary>"faction/card" of the card the carousel stands on, or null where a saved, pasted or made man stands in its place.</summary>
            public string CardMark() => !_state.OnCard ? null : _state.Faction.Key + "/" + _state.Card.Key;

            /// <summary>Stands the carousel on a card noted by <see cref="CardMark"/>, keeping the kit chosen for him (<paramref name="pick"/>); false where the card is gone.</summary>
            public bool RestoreCard(string mark, FighterPick pick)
            {
                int cut = mark.IndexOf('/');
                if (cut < 0 || !_state.PickFaction(mark.Substring(0, cut))) return false;
                string key = mark.Substring(cut + 1);
                int at = -1;
                for (int i = 0; i < _state.Faction.Cards.Count; i++) if (_state.Faction.Cards[i].Key == key) { at = i; break; }
                if (at < 0 || !_state.PickCard(at)) return false;
                if (pick.IsSaved) _state.Adjust(pick);   // (his weapons were changed)
                _kitPanel?.Set(pick.HasKit || pick.IsSaved ? pick : _state.Choice);
                Redraw();
                return true;
            }

            public void PickKept(FighterPick fighter)
            {
                _state.PickKept(fighter);
                _kitPanel?.Set(fighter);
                Redraw();
            }

            // Save this fighter (the player's Keep): the one shown (roster, adjusted, saved or pasted) is kept under his title.
            private void SaveThis()
            {
                string name = _state.Keep(_owner._mine, Choice);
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
                string wrong = CodeWords.Wrong(code, CodeKind.Fighter, fighter != null);
                Say(W(wrong ?? "codeTaken"), wrong == null);
                if (wrong != null) return;
                _code.value = "";
                PickKept(fighter);
            }

            public void ShowKeptList() => ShowKept();

            private VisualElement _folded;
            private bool _foldAsked;

            // My fighters opened or folded: open by itself once there is one kept, till the player says otherwise.
            private void Unfold(bool open)
            {
                _folded.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                Root.Q<Button>("my-fighters-title").style.backgroundColor = open ? new Color(0.93f, 0.86f, 0.7f, 0.25f) : new Color(0, 0, 0, 0.35f);
            }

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
                if (!_foldAsked) Unfold(_kept.childCount > 0);
            }

            public void Bind()
            {
                _title.text = _owner._strings.T(_side == 0 ? "menu.versus.red" : "menu.versus.blue");
                _random.text = W("randomFighter");
                _armour.text = _owner._strings.T("menu.versus.armour");
                _armour.tooltip = _owner._strings.T("menu.versus.armourTitle");
                _copy.text = _owner._strings.T("menu.versus.copy");
                _copy.tooltip = _owner._strings.T("menu.versus.copyTitle");
                if (_kept != null)
                {
                    Root.Q<Button>("my-fighters-title").text = W("myFighters");
                    Root.Q<Button>("save-fighter").text = W("saveFighter");
                    Root.Q<Button>("delete-fighter").text = W("delete");
                    Root.Q<Button>("copy-code").text = W("copyCode");
                    Root.Q<Button>("use-code").text = W("useCode");
                    ShowKept();
                }
                _kitPanel?.Bind();
                Redraw();
            }

            /// <summary>A roster fighter put in the corner (his faction's carousel turns to him; a man no faction shows stands as his own).</summary>
            public void Pick(int index)
            {
                if (index < 0 || index >= _owner._fighters.Fighters.Count) return;
                if (_state.PickWarrior(_owner._fighters.Fighters[index].Key)) _kitPanel?.Set(_state.Choice);
                else { _state.PickKept(FighterPick.Roster(index)); _kitPanel?.Set(FighterPick.Roster(index)); }
                Redraw();
            }

            // The tabs and the carousel drawn again from the state, then the words.
            private void Redraw()
            {
                _tabs.MadeTitle = _state.Custom != null ? _owner._mine?.TitleOf(_state.Custom) ?? _owner._fighters.SavedTitle(_state.Custom.Index) : null;
                _tabs.Refresh();
                Show();
            }

            private string TitleShown() => _state.Custom != null ? _owner._mine?.TitleOf(_state.Custom) ?? "" : _state.Card.Title;

            private void Show()
            {
                _copy.style.display = _owner.SeedCreator == null || _owner._creator == null ? DisplayStyle.None : DisplayStyle.Flex;
                Strings strings = _owner._strings;
                FighterPick pick = Choice;
                if (_state.Custom != null)
                {
                    _em.text = strings.T(_state.Adjusted ? "menu.versus.edited" : "menu.versus.yours");
                    _name.text = strings.Name(_state.OnCard ? _state.Card.Title : TitleShown());
                    _line.text = _state.OnCard ? strings.NameLine(_state.Card.Line) : W("myFighter");
                    _period.text = "";
                }
                else
                {
                    PickerCard card = _state.Card;
                    _em.text = "";
                    _name.text = strings.Name(card.Title);
                    _line.text = strings.NameLine(card.Line);
                    PickerPeriod period = card.Period;
                    _period.text = period == null ? "" : strings.Name(period.Label) + (string.IsNullOrEmpty(period.Years) ? "" : " " + strings.Years(period.Years));
                }
                _em.style.display = _em.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                // his strength in stars (the number behind them on hover or a long press), and what he costs
                _rating.Show(_owner._picker.Stars(pick), _owner._picker.RatingText(pick), _state.Custom == null ? _owner._picker.CostText(_state.Card) : "");
            }
        }
    }
}
