using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// Deadliest Warrior (src/menu.js versus), the basic Unity version (D61): two corners, red and blue, each a list of the roster's fighters (name,
    /// short line of kit) with a Random button; Fight starts the bout with the two picked. Built in code from the shared theme's colours: the
    /// character creator, a fighter's kit adjustments, My fighters and fighter codes are left for later slices.
    /// </summary>
    public sealed class VersusScreen : IDisposable
    {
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

        public VersusScreen(Strings strings, VersusFighters fighters, int seed)
        {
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
            Root.Add(_back);

            var row = new VisualElement { name = "corners" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexGrow = 1;
            row.style.flexShrink = 1;
            row.style.marginTop = 12;
            for (int i = 0; i < 2; i++)
            {
                _corners[i] = new Corner(this, i);
                row.Add(_corners[i].Root);
                if (i == 0) row.Add(Vs());
            }
            Root.Add(row);

            _fight = Flat("fight");
            _fight.style.alignSelf = Align.Center;
            _fight.style.marginTop = 14;
            _fight.style.paddingLeft = 48;
            _fight.style.paddingRight = 48;
            _fight.style.fontSize = 22;
            _fight.style.color = Gold;
            _fight.style.borderTopColor = _fight.style.borderBottomColor = _fight.style.borderLeftColor = _fight.style.borderRightColor = Gold;
            _fight.clicked += () => Fought?.Invoke(_corners[0].Index, _corners[1].Index);
            Root.Add(_fight);

            // the corners start with the home's old default (the plate knight against the Tosei samurai), else the list's first two
            _corners[0].Pick(AtLeastZero(_fighters.IndexOf("plate")));
            _corners[1].Pick(AtLeastZero(_fighters.IndexOf("tosei")));
            _strings.LangChanged += Bind;
            Bind();
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>Fight was pressed: the red fighter's index and the blue's, in <see cref="VersusFighters.Fighters"/>.</summary>
        public event Action<int, int> Fought;

        /// <summary>The fighter picked in a corner (0 red, 1 blue), by index.</summary>
        public int Picked(int corner) => _corners[corner].Index;

        /// <summary>Picks a fighter in a corner (what pressing him does).</summary>
        public void Pick(int corner, int index) => _corners[corner].Pick(index);

        /// <summary>Random: draws a fighter for the corner.</summary>
        public void Randomise(int corner) => _corners[corner].Pick(_fighters.Draw(_dice.Next()));

        public void Dispose() => _strings.LangChanged -= Bind;

        private void Bind()
        {
            _back.text = _strings.T("common.back");
            _fight.text = _strings.T("menu.versus.fight");
            foreach (Corner corner in _corners) corner.Bind();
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
            private readonly Button _random;
            private readonly Button[] _rows;
            private readonly ScrollView _list;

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

                Root.Add(_title);
                Root.Add(_name);
                Root.Add(_line);
                Root.Add(_random);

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

            public void Bind()
            {
                _title.text = _owner._strings.T(_side == 0 ? "menu.versus.red" : "menu.versus.blue");
                _random.text = _owner._strings.T("menu.versus.random");
                for (int i = 0; i < _rows.Length; i++) _rows[i].text = _owner._strings.Name(_owner._fighters.Fighters[i].Name);
                Show();
            }

            public void Pick(int index)
            {
                if (index < 0 || index >= _rows.Length) return;
                Index = index;
                Show();
                if (_list.panel != null) _list.ScrollTo(_rows[index]);
            }

            private void Show()
            {
                for (int i = 0; i < _rows.Length; i++) _rows[i].style.backgroundColor = i == Index ? new Color(0.93f, 0.86f, 0.7f, 0.25f) : new Color(0, 0, 0, 0.2f);
                if (Index < 0) return;
                FighterOption fighter = _owner._fighters.Fighters[Index];
                _name.text = _owner._strings.Name(fighter.Name);
                _line.text = fighter.Line;
            }
        }
    }
}
