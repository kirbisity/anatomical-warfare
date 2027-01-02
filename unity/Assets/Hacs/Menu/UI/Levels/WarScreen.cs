using System;
using System.Collections.Generic;
using Hacs.Prefs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A war's own screen (src/menu.js branchScreen()): the war's title and its line in the head, then each of its battles as a card (its poster, its glyph kicker
    /// and title, its blurb as the tooltip), with the info button that opens its story and, for a battle of armies, the Set up button. Pressing a card is
    /// `game.level(key)`; Set up is `muster(key)`; Back keeps no war (`keepBranch(null)`) and returns to the wars. The screen only raises the events; the router
    /// sends them where this port has a screen (<see cref="BattleRoutes"/>), and says so where it has none.
    /// </summary>
    public sealed class WarScreen : IDisposable
    {
        private readonly Strings _strings;
        private readonly MenuCatalog _catalog;
        private readonly War _war;
        private readonly IReadOnlyDictionary<string, Texture2D> _images;
        private readonly ScreenHead _head;
        private readonly VisualElement _battles;
        private readonly List<Label> _kickers = new List<Label>();
        private readonly List<(VisualElement Card, VisualElement Wrapper, VisualElement Thumb, Button Info)> _cards = new List<(VisualElement, VisualElement, VisualElement, Button)>();
        private float _width, _height;
        // (the battle a newcomer is offered, null once he has fought one)
        private readonly string _firstBattle;

        public WarScreen(VisualTreeAsset layout, Strings strings, MenuCatalog catalog, War war, IReadOnlyDictionary<string, Texture2D> images, string firstBattle = null)
        {
            _firstBattle = firstBattle;
            _strings = strings;
            _catalog = catalog;
            _war = war;
            _images = images;

            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _battles = Root.Q("battles");
            foreach (Button button in Root.Query<Button>().ToList()) button.RemoveFromClassList(Button.ussClassName);

            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _width = e.newRect.width;
                _height = e.newRect.height;
                Arrange();
            });
            _strings.LangChanged += Bind;
            Bind();
        }

        /// <summary>The element the router shows; it fills the panel.</summary>
        public VisualElement Root { get; }

        /// <summary>The war shown.</summary>
        public War War => _war;

        /// <summary>Back was pressed (the router clears the kept war and shows the wars).</summary>
        public event Action Back;

        /// <summary>A battle's card was pressed (menu.js `game.level(key)`).</summary>
        public event Action<string> BattleChosen;

        /// <summary>A battle's Set up was pressed (menu.js `muster(key)`).</summary>
        public event Action<string> SetupChosen;

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            InfoPop.Close();
        }

        /// <summary>Opens a note over the screen (the pop-up of the page's info button); the router uses it to say what this port cannot do yet.</summary>
        public void Note(string kicker, string title, params string[] lines) =>
            InfoPop.Open(Root, InfoPop.Story(kicker, title, lines), _strings.T("cards.details"), _strings.T("cards.close"));

        private void Bind()
        {
            InfoPop.Close();
            _head.Bind(_war.Title.Pick(_strings.Lang), _war.Blurb.Pick(_strings.Lang));
            _battles.Clear();
            _cards.Clear();
            _kickers.Clear();
            foreach (string key in _war.BattleKeys)
            {
                if (_catalog.Battles.TryGetValue(key, out Battle battle)) _battles.Add(Card(battle));
            }
            Arrange();
        }

        // One battle (branchScreen's `card`): the card button with its picture, kicker and title, the info button over it, and Set up if it has a cast.
        private VisualElement Card(Battle battle)
        {
            string title = _strings.Name(battle.Title);
            string place = _strings.Name(battle.Place);
            var wrapper = new VisualElement { name = "level-" + battle.Key };
            wrapper.AddToClassList("level-card");

            var card = new Button { name = "battle-" + battle.Key };
            card.RemoveFromClassList(Button.ussClassName);
            card.AddToClassList("card");
            card.tooltip = battle.Blurb.Pick(_strings.Lang);
            card.Add(Shadows.CardShadow());
            var corners = new CornerBrackets();
            corners.AddToClassList("corners");
            card.Add(corners);
            corners.GrowOn(card, 24f);
            card.clicked += () => BattleChosen?.Invoke(battle.Key);

            VisualElement thumb = null;
            if (_images.TryGetValue(battle.Key, out Texture2D picture))
            {
                thumb = Shadows.Picture(picture, 3f);                       // --r-plate
                card.AddToClassList("has-thumb");
                card.Add(thumb);
            }
            var glyph = new IconElement { icon = BattleRoutes.Glyph(battle.Key) };
            glyph.AddToClassList("glyph");
            card.Add(glyph);

            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("words");
            var kicker = new Label { userData = BattleRoutes.Kicker(place).ToUpperInvariant() };
            kicker.AddToClassList("kicker");
            _kickers.Add(kicker);
            words.Add(kicker);
            var name = new Label(title);
            name.AddToClassList("name");
            words.Add(name);
            if (battle.Key == _firstBattle)
            {
                var first = new Label(HudWords.Of(_strings.Lang, battle.Key == NewcomerPath.HarderBattle ? "battle.harder" : "battle.first")) { name = "first-battle", pickingMode = PickingMode.Ignore };
                first.AddToClassList("note");
                first.style.color = new Color(0.847f, 0.698f, 0.369f);
                first.style.marginTop = 2;
                words.Add(first);
                card.Pad(PadMarks.First);
            }
            card.Add(words);
            card.Add(Shadows.HoverBar());
            wrapper.Add(card);

            var info = new Button { name = "info-" + battle.Key, tooltip = _strings.T("cards.details") };
            info.RemoveFromClassList(Button.ussClassName);
            info.AddToClassList("info-btn");
            info.Pad(PadMarks.X);
            var mark = new IconElement { icon = "info", pickingMode = PickingMode.Ignore };
            mark.AddToClassList("info-glyph");
            info.Add(mark);
            info.clicked += () => Note(place, title, battle.Blurb.Pick(_strings.Lang), battle.Roster.Pick(_strings.Lang));
            wrapper.Add(info);

            if (battle.HasCast)
            {
                var setup = new Button { name = "setup-" + battle.Key, tooltip = _strings.T("menu.levels.setupTitle", new Dictionary<string, string> { { "title", title } }) };
                setup.RemoveFromClassList(Button.ussClassName);
                setup.AddToClassList("level-setup");
                setup.Pad(PadMarks.Y);
                var label = new Label { userData = _strings.T("menu.levels.setup").ToUpperInvariant() };
                label.AddToClassList("setup-label");
                _kickers.Add(label);
                setup.Add(label);
                setup.clicked += () => SetupChosen?.Invoke(battle.Key);
                wrapper.Add(setup);
            }

            _cards.Add((card, wrapper, thumb, info));
            return wrapper;
        }

        // The sizes that follow the panel: the head, the grid's block, each card's width, the pictures' height, the info buttons.
        private void Arrange()
        {
            if (_width <= 0f || _height <= 0f) return;
            _head.Layout(_width, _height);
            Root.Q("body").style.marginTop = ScreenLayout.Gap(_width, _height);
            int count = _cards.Count;
            if (count == 0) return;
            float gap = LevelsLayout.Gap(_width, _height);
            float card = WarLayout.CardWidth(_width, _height, count);
            int columns = WarLayout.Columns(_width, _height, count);
            _battles.style.width = WarLayout.BlockWidth(_width, _height, count);
            float size = WarLayout.InfoSize(_width, _height), inset = WarLayout.InfoInset(_width, _height);
            for (int i = 0; i < count; i++)
            {
                var (_, wrapper, thumb, info) = _cards[i];
                bool endOfRow = (i + 1) % columns == 0 || i == count - 1;
                int rows = (count + columns - 1) / columns;
                wrapper.style.width = card;
                wrapper.style.marginRight = endOfRow ? 0f : gap;
                wrapper.style.marginBottom = i / columns == rows - 1 ? 0f : gap;
                if (thumb != null) thumb.style.height = LevelsLayout.ThumbHeight(card);
                info.style.width = size;
                info.style.height = size;
                info.style.right = inset;
                info.style.bottom = inset;
            }
            Track();
        }

        // The tracked labels' text with its letter-spacing, at the font size they have now.
        private void Track()
        {
            float kicker = LevelsLayout.KickerTracking(_width, _height);
            foreach (Label label in _kickers)
                label.text = Tracking.Apply((string)label.userData, label.ClassListContains("setup-label") ? 0.08f : kicker, label.resolvedStyle.fontSize);
        }
    }
}
