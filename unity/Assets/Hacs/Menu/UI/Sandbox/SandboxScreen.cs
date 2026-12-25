using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The sandbox's setup (U-SB; the page's sandbox bar), opening ready to fight (U-SANDBOX2): the setup is already the content's default, so Fight
    /// is the one thing to press. Up front only the choices that matter: where, who and how many on each side, and Mounted (when anyone can ride).
    /// Stand still, who is played and Back to the default are behind More. The state is <see cref="SandboxSetup"/>, and Fight hands back its
    /// <see cref="GameRequest"/>.
    /// </summary>
    public sealed class SandboxScreen : IDisposable
    {
        private static readonly Localized FightWord = new Localized("Fight", "开战");
        private static readonly Localized AddWord = new Localized("Add a unit…", "添加兵种…");
        private static readonly Localized SideWord = new Localized("men", "人");
        private static readonly Localized MountTitle = new Localized("Mounted", "骑乘");
        private static readonly Localized MountNote = new Localized("Everyone whose kit rides goes on horseback.", "所有装备允许骑乘的人都骑上马。");
        private static readonly Localized NobodyRides = new Localized("Nobody chosen can ride.", "所选的人都不能骑乘。");
        private static readonly Localized OnWord = new Localized("On", "开");
        private static readonly Localized OffWord = new Localized("Off", "关");
        private static readonly Localized NeedMen = new Localized("Each side needs at least one man.", "双方各需至少一人。");
        private static readonly Localized MoreWord = new Localized("More", "更多");
        private static readonly Localized LessWord = new Localized("Less", "收起");
        private static readonly Localized ResetWord = new Localized("Back to the default", "恢复默认");
        private static readonly Localized VersusWord = new Localized("v", "对");
        private static readonly Localized StillNote = new Localized("That side stands still with no guard (a target), or crawls on its knees.", "该方站着不动、不设防（当靶子），或跪地爬行。");

        private readonly SandboxSetup _setup;
        private readonly Strings _strings;
        private readonly ScreenHead _head;
        private readonly VisualElement _rows;
        private readonly Button _fight;
        private readonly Label _note;
        private bool _moreOpen;

        private static readonly Localized MineWord = new Localized("My fighters…", "我的战士…");
        private static readonly Localized BuildWord = new Localized("Build a fighter", "捏战士");

        private readonly MyFighters _mine;
        private readonly VersusCreatorPanel _creator;

        /// <summary>
        /// <paramref name="fighters"/>, <paramref name="mine"/> and <paramref name="creator"/> (all three, or none) give each side the fighter builder (the
        /// Deadliest Warrior creator) and My fighters, the one store of fighters kept; without them only roster units go on a side.
        /// </summary>
        public SandboxScreen(VisualTreeAsset layout, Strings strings, SandboxSetup setup, VersusFighters fighters = null, MyFighters mine = null, FighterCreator creator = null, PortraitSheets portraits = null)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _strings = strings;
            if (fighters != null && mine != null && creator != null)
            {
                _mine = mine;
                _creator = new VersusCreatorPanel(strings, fighters, creator);
                // (the picture of what is worn and the fighters to start from, as Deadliest Warrior hands them)
                VersusPicker picker = VersusPicker.Of(fighters);
                _creator.ArmourOf = picker.ArmourOf;
                _creator.Portraits = portraits;
                _creator.Peoples = picker;
                _creator.FactionColour = key => picker.Faction(key)?.Colour;
                _creator.Saved += (name, corner) =>
                {
                    _setup.AddFighter(corner == 1 ? "blue" : "red", _mine.Kept(name));
                    Bind();
                };
            }
            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _rows = Root.Q("rows");
            _fight = Root.Q<Button>("fight");
            _fight.RemoveFromClassList(Button.ussClassName);
            _fight.Pad(PadMarks.Start);
            _fight.clicked += () => { if (_setup.Ready) Fight?.Invoke(_setup.ToRequest(Environment.TickCount & 0x7fffffff)); };
            _note = Root.Q<Label>("fight-note");
            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _head.Layout(e.newRect.width, e.newRect.height);
                Root.Q("body").style.marginTop = ScreenLayout.Gap(e.newRect.width, e.newRect.height);
            });
            if (_creator != null) Root.Add(_creator.Root);
            _strings.LangChanged += Bind;
            Bind();
        }

        public VisualElement Root { get; }

        /// <summary>The face the player keeps and wears (the face customiser's), put on a man the builder starts new; the router hands it in.</summary>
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

        /// <summary>The fighter builder's panel (tests); null on a screen without one.</summary>
        public VersusCreatorPanel Creator => _creator;

        public SandboxSetup Setup => _setup;

        public event Action Back;

        /// <summary>Fight was pressed with both sides manned: the sandbox's request.</summary>
        public event Action<GameRequest> Fight;

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            _creator?.Dispose();
        }

        private void Bind()
        {
            _head.Bind(_strings.T("page.sandbox"), null);
            _rows.Clear();
            _rows.Add(PlaceRow());
            _rows.Add(SideRow("red"));
            _rows.Add(SideRow("blue"));
            if (_setup.AnyoneRides) _rows.Add(MountRow());
            _rows.Add(MoreRow());
            _fight.Q<Label>().text = FightWord.Pick(_strings.Lang) + "  ·  " + _setup.Total("red") + " " + VersusWord.Pick(_strings.Lang) + " " + _setup.Total("blue");
            _fight.SetEnabled(_setup.Ready);
            _note.text = _setup.Ready ? "" : NeedMen.Pick(_strings.Lang);
        }

        // Where: one dropdown over the content's places (tables/sandbox.json), not a button for each.
        private VisualElement PlaceRow()
        {
            var block = new VisualElement();
            block.AddToClassList("row-block");
            block.Add(Text("row-title", _strings.T("page.scene").ToUpperInvariant()));
            var places = new List<string>();
            foreach (string key in _setup.Places) places.Add(_strings.T("page.place." + key));
            int on = IndexOf(_setup.Places, _setup.Place);
            var pick = new DropdownField(places, on < 0 ? 0 : on) { name = "sandbox-place" };
            pick.AddToClassList("unit-add");
            pick.RegisterValueChangedCallback(_ =>
            {
                if (pick.index < 0 || pick.index >= _setup.Places.Count || _setup.Places[pick.index] == _setup.Place) return;
                _setup.Place = _setup.Places[pick.index];
                Bind();
            });
            block.Add(pick);
            return block;
        }

        private static int IndexOf(IReadOnlyList<string> list, string key)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == key) return i;
            return -1;
        }

        // The less common choices, folded away: Stand still, who is played, and back to the default.
        private VisualElement MoreRow()
        {
            var block = new VisualElement();
            block.AddToClassList("row-block");
            var toggle = new Button { name = "sandbox-more", text = (_moreOpen ? LessWord : MoreWord).Pick(_strings.Lang) + (_moreOpen ? "  \u25B4" : "  \u25BE") };
            toggle.RemoveFromClassList(Button.ussClassName);
            toggle.AddToClassList("option");
            toggle.clicked += () => { _moreOpen = !_moreOpen; Bind(); };
            block.Add(toggle);
            if (!_moreOpen) return block;
            block.Add(StillRow());
            block.Add(PlayRow());
            var reset = new Button(() => { _setup.Reset(); Bind(); }) { name = "sandbox-reset", text = ResetWord.Pick(_strings.Lang) };
            reset.RemoveFromClassList(Button.ussClassName);
            reset.AddToClassList("option");
            reset.SetEnabled(!_setup.IsDefault);
            block.Add(reset);
            return block;
        }

        private VisualElement PlayRow()
        {
            var words = new List<string> { _strings.T("page.watch"), _strings.T("page.playRed"), _strings.T("page.playBlue") };
            return Row(_strings.T("page.mode"), null, words, _setup.PlayAs + 1, i => { _setup.PlayAs = i - 1; Bind(); });
        }

        private VisualElement StillRow()
        {
            var words = new List<string>
            {
                _strings.T("page.nobody"), _strings.T("page.red"), _strings.T("page.blue"), _strings.T("page.redCrawls"), _strings.T("page.blueCrawls"),
            };
            int on = Array.IndexOf(SandboxSetup.StillChoices, _setup.Still ?? "");
            return Row(_strings.T("page.standStill"), StillNote.Pick(_strings.Lang), words, on < 0 ? 0 : on, i => { _setup.Still = SandboxSetup.StillChoices[i]; Bind(); });
        }

        private VisualElement MountRow()
        {
            bool rides = _setup.AnyoneRides;
            VisualElement row = Row(MountTitle.Pick(_strings.Lang), (rides ? MountNote : NobodyRides).Pick(_strings.Lang),
                new List<string> { OffWord.Pick(_strings.Lang), OnWord.Pick(_strings.Lang) }, _setup.Mounted ? 1 : 0, i => { _setup.Mounted = i == 1; Bind(); });
            row.SetEnabled(rides);
            return row;
        }

        // One side: its men by unit, each with a count that goes up and down, and a picker to add another unit.
        private VisualElement SideRow(string corner)
        {
            var block = new VisualElement();
            block.AddToClassList("row-block");
            block.Add(Text("row-title", (_strings.T(corner == "red" ? "page.red" : "page.blue") + "  ·  " + _setup.Total(corner) + " " + SideWord.Pick(_strings.Lang)).ToUpperInvariant()));
            foreach (KeyValuePair<string, int> men in _setup.Rows(corner))
            {
                string key = men.Key;
                var line = new VisualElement();
                line.AddToClassList("unit-line");
                SandboxUnit unit = _setup.Unit(key);
                line.Add(Text("unit-name", _strings.Name(unit.Name)));
                line.Add(Step("−10", () => { _setup.Change(corner, key, -10); Bind(); }, "step-" + corner + "-" + key + "-10"));
                line.Add(Step("−", () => { _setup.Change(corner, key, -1); Bind(); }, "step-" + corner + "-" + key + "-1"));
                line.Add(Text("unit-count", men.Value.ToString()));
                line.Add(Step("+", () => { _setup.Change(corner, key, 1); Bind(); }, "step-" + corner + "-" + key + "+1"));
                line.Add(Step("+10", () => { _setup.Change(corner, key, 10); Bind(); }, "step-" + corner + "-" + key + "+10"));
                block.Add(line);
            }
            foreach (KeyValuePair<string, int> made in _setup.FighterRows(corner))
            {
                string name = made.Key;
                var line = new VisualElement();
                line.AddToClassList("unit-line");
                line.Add(Text("unit-name", _strings.Name(name)));
                line.Add(Step("−10", () => { _setup.ChangeFighter(corner, name, -10); Bind(); }, "step-" + corner + "-my-" + name + "-10"));
                line.Add(Step("−", () => { _setup.ChangeFighter(corner, name, -1); Bind(); }, "step-" + corner + "-my-" + name + "-1"));
                line.Add(Text("unit-count", made.Value.ToString()));
                line.Add(Step("+", () => { _setup.ChangeFighter(corner, name, 1); Bind(); }, "step-" + corner + "-my-" + name + "+1"));
                line.Add(Step("+10", () => { _setup.ChangeFighter(corner, name, 10); Bind(); }, "step-" + corner + "-my-" + name + "+10"));
                block.Add(line);
            }
            var names = new List<string>();
            foreach (SandboxUnit unit in _setup.Units) names.Add(_strings.Name(unit.Name));
            var add = new DropdownField(names, -1) { name = "add-" + corner, tooltip = AddWord.Pick(_strings.Lang), label = "", value = AddWord.Pick(_strings.Lang) };
            add.AddToClassList("unit-add");
            add.RegisterValueChangedCallback(_ =>
            {
                int at = add.index;
                if (at < 0 || at >= _setup.Units.Count) return;
                _setup.Change(corner, _setup.Units[at].Key, 1);
                Bind();
            });
            block.Add(add);
            if (_creator != null) AddMade(block, corner);
            return block;
        }

        // The fighters of the player's own: one kept before (My fighters) goes on the side with a press, or the builder makes a new one for it.
        private void AddMade(VisualElement block, string corner)
        {
            IReadOnlyList<string> kept = _mine.Names();
            if (kept.Count > 0)
            {
                var names = new List<string>();
                foreach (string name in kept) names.Add(_strings.Name(name));
                var pick = new DropdownField(names, -1) { name = "add-mine-" + corner, tooltip = MineWord.Pick(_strings.Lang), label = "", value = MineWord.Pick(_strings.Lang) };
                pick.AddToClassList("unit-add");
                pick.RegisterValueChangedCallback(_ =>
                {
                    if (pick.index < 0 || pick.index >= kept.Count) return;
                    _setup.AddFighter(corner, _mine.Kept(kept[pick.index]));
                    Bind();
                });
                block.Add(pick);
            }
            var build = new Button { text = BuildWord.Pick(_strings.Lang), name = "build-" + corner };
            build.RemoveFromClassList(Button.ussClassName);
            build.AddToClassList("option");
            build.clicked += () => _creator.Open();
            block.Add(build);
        }

        private static VisualElement Row(string title, string note, IReadOnlyList<string> options, int on, Action<int> pick)
        {
            var row = new VisualElement();
            row.AddToClassList("row-block");
            if (!string.IsNullOrEmpty(title)) row.Add(Text("row-title", title.ToUpperInvariant()));
            if (!string.IsNullOrEmpty(note)) row.Add(Text("row-note", note));
            var choices = new VisualElement();
            choices.AddToClassList("options");
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var button = new Button { text = options[i] };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("option");
                button.EnableInClassList("on", i == on);
                button.clicked += () => pick(index);
                choices.Add(button);
            }
            row.Add(choices);
            return row;
        }

        private static Button Step(string sign, Action click, string name)
        {
            var button = new Button(click) { text = sign, name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("option");
            button.AddToClassList("step");
            return button;
        }

        private static Label Text(string cls, string text)
        {
            var label = new Label(text);
            label.AddToClassList(cls);
            return label;
        }
    }
}
