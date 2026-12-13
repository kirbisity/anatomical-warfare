using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The sandbox's setup (U-SB; the page's sandbox bar): the place, each side's men (a unit picker and a count for each), Mounted, Stand still,
    /// and Watch or Play red or blue, then Fight. A first pass in the Settings screen's row style; the state is <see cref="SandboxSetup"/>, and Fight
    /// hands back its <see cref="GameRequest"/>.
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
        private static readonly Localized StillNote = new Localized("That side stands still with no guard (a target), or crawls on its knees.", "该方站着不动、不设防（当靶子），或跪地爬行。");

        private readonly SandboxSetup _setup;
        private readonly Strings _strings;
        private readonly ScreenHead _head;
        private readonly VisualElement _rows;
        private readonly Button _fight;
        private readonly Label _note;

        public SandboxScreen(VisualTreeAsset layout, Strings strings, SandboxSetup setup)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _strings = strings;
            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _rows = Root.Q("rows");
            _fight = Root.Q<Button>("fight");
            _fight.RemoveFromClassList(Button.ussClassName);
            _fight.clicked += () => { if (_setup.Ready) Fight?.Invoke(_setup.ToRequest(Environment.TickCount & 0x7fffffff)); };
            _note = Root.Q<Label>("fight-note");
            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _head.Layout(e.newRect.width, e.newRect.height);
                Root.Q("body").style.marginTop = ScreenLayout.Gap(e.newRect.width, e.newRect.height);
            });
            _strings.LangChanged += Bind;
            Bind();
        }

        public VisualElement Root { get; }

        public SandboxSetup Setup => _setup;

        public event Action Back;

        /// <summary>Fight was pressed with both sides manned: the sandbox's request.</summary>
        public event Action<GameRequest> Fight;

        public void Dispose() => _strings.LangChanged -= Bind;

        private void Bind()
        {
            _head.Bind(_strings.T("page.sandbox"), null);
            _rows.Clear();
            _rows.Add(PlaceRow());
            _rows.Add(SideRow("red"));
            _rows.Add(SideRow("blue"));
            _rows.Add(MountRow());
            _rows.Add(StillRow());
            _rows.Add(PlayRow());
            _fight.Q<Label>().text = FightWord.Pick(_strings.Lang);
            _fight.SetEnabled(_setup.Ready);
            _note.text = _setup.Ready ? "" : NeedMen.Pick(_strings.Lang);
        }

        private VisualElement PlaceRow()
        {
            var places = new List<string>();
            foreach (string key in SandboxSetup.PlaceKeys) places.Add(_strings.T("page.place." + key));
            int on = Array.IndexOf(SandboxSetup.PlaceKeys, _setup.Place);
            return Row(_strings.T("page.scene"), null, places, on, i => { _setup.Place = SandboxSetup.PlaceKeys[i]; Bind(); });
        }

        private VisualElement PlayRow()
        {
            var words = new List<string> { _strings.T("page.watch"), _strings.T("page.playRed"), _strings.T("page.playBlue") };
            return Row(null, null, words, _setup.PlayAs + 1, i => { _setup.PlayAs = i - 1; Bind(); });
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
                line.Add(Step("−", () => { _setup.Change(corner, key, -1); Bind(); }));
                line.Add(Text("unit-count", men.Value.ToString()));
                line.Add(Step("+", () => { _setup.Change(corner, key, 1); Bind(); }));
                block.Add(line);
            }
            var names = new List<string>();
            foreach (SandboxUnit unit in _setup.Units) names.Add(_strings.Name(unit.Name));
            var add = new DropdownField(names, -1) { label = "", value = AddWord.Pick(_strings.Lang) };
            add.AddToClassList("unit-add");
            add.RegisterValueChangedCallback(_ =>
            {
                int at = add.index;
                if (at < 0 || at >= _setup.Units.Count) return;
                _setup.Change(corner, _setup.Units[at].Key, 1);
                Bind();
            });
            block.Add(add);
            return block;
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

        private static Button Step(string sign, Action click)
        {
            var button = new Button(click) { text = sign };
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
