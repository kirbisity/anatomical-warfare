using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Prefs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{

    /// <summary>
    /// Battle Mode (src/menu.js levels()): the head, the custom battle and the tutorial across the top, and the wars below, each a card
    /// with its picture, its sides' emblems and its number of battles. Built like HomeScreen: from its UXML, text bound from Strings,
    /// a `Root` and a `PosterGroup`, events for what the router should do. The war cards are built here, from the catalog.
    /// A war's own screen (menu.js branchScreen) is not in this slice: pressing a war raises `WarChosen`.
    /// </summary>
    public sealed class LevelsScreen : IDisposable
    {
        /// <summary>The backdrop's group of posters for this screen (menubackdrop.js SCREEN_POSTERS: levels-screen).</summary>
        public const string PosterGroup = "battles";

        private const float HoverCornerLength = 24f;   // .choice:hover { --corner-len: 24px }
        private const float PlateRadius = 3f;          // --r-plate

        private readonly Strings _strings;
        private readonly MenuCatalog _catalog;
        private readonly Emblems _emblems;
        private readonly Texture2D _emblemSheet;
        private readonly IReadOnlyDictionary<string, Texture2D> _images;
        private readonly ScreenHead _head;
        private readonly VisualElement _wars, _duels, _customCard, _tutorialCard;
        private readonly Label _tutorialKicker, _tutorialName, _tutorialNote;
        private readonly List<Label> _kickers = new List<Label>();
        private readonly List<Label> _counts = new List<Label>();
        private readonly List<VisualElement> _topCards = new List<VisualElement>();
        private readonly List<VisualElement> _duelCards = new List<VisualElement>();
        private readonly List<(VisualElement Card, VisualElement Thumb)> _warCards = new List<(VisualElement, VisualElement)>();
        private string _part;
        private readonly bool _warsFirst;
        private readonly string _firstBattle;
        private readonly Button[] _parts;
        private static readonly string[] Lessons = { NewcomerPath.Basics, NewcomerPath.BattleLesson, NewcomerPath.Arms };
        private float _width, _height;

        /// <param name="images">The posters by file name without extension (a battle's key, `custom`); a card whose key has none shows no picture.</param>
        /// <param name="part">The tutorial's part the card opens on: the session's (menu.js `tutorialPart`), which the owner keeps through `TutorialPartChanged`.</param>
        public LevelsScreen(VisualTreeAsset layout, Strings strings, MenuCatalog catalog, Emblems emblems, Texture2D emblemSheet,
            IReadOnlyDictionary<string, Texture2D> images, string part, bool basicsDone = true, string firstBattle = null)
        {
            _strings = strings;
            _catalog = catalog;
            _emblems = emblems;
            _emblemSheet = emblemSheet;
            _images = images;
            _part = part;
            _firstBattle = firstBattle;

            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _wars = Root.Q("wars");
            _duels = Root.Q("duels");
            _customCard = Root.Q("custom");
            _tutorialCard = Root.Q("tutorial");
            _parts = new[] { Root.Q<Button>("part-yard"), Root.Q<Button>("part-battle"), Root.Q<Button>("part-arms") };
            _tutorialKicker = _tutorialCard.Q<Label>(className: "kicker");
            _tutorialName = _tutorialCard.Q<Label>(className: "name");
            _tutorialNote = _tutorialCard.Q<Label>(className: "note");

            // The theme's own button look is not wanted: the cards and buttons are styled by LevelsScreen.uss alone.
            foreach (Button button in Root.Query<Button>().ToList()) button.RemoveFromClassList(Button.ussClassName);

            foreach (VisualElement top in new[] { _customCard, _tutorialCard })
            {
                top.Insert(0, Shadows.CardShadow());   // the hover shadow and the gold bar of .choice:hover (L2140), drawn
                top.Add(Shadows.HoverBar());
            }
            _customCard.Q<CornerBrackets>().GrowOn(_customCard, HoverCornerLength);
            _tutorialCard.Q<CornerBrackets>().GrowOn(_tutorialCard, HoverCornerLength);
            ((Button)_customCard).clicked += () => CustomChosen?.Invoke();
            for (int i = 0; i < _parts.Length; i++) { string lesson = Lessons[i]; _parts[i].clicked += () => SelectPart(lesson); }
            _parts[0].parent.Pad(PadMarks.Tabs);
            // (a pad starts at the tutorial until it is done, then at the war of his first battle, later at the first war)
            if (!basicsDone) Root.Q<Button>("start").Pad(PadMarks.First);
            _warsFirst = basicsDone;
            Root.Q<Button>("start").clicked += () => TutorialStarted?.Invoke(_part);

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

        /// <summary>Back was pressed.</summary>
        public event Action Back;

        /// <summary>The custom battle's card was pressed.</summary>
        public event Action CustomChosen;

        /// <summary>The tutorial's Start was pressed, for the part shown.</summary>
        public event Action<string> TutorialStarted;

        /// <summary>The tutorial card was switched to a part (menu.js: `tutorialPart = key`); the owner keeps it for the session.</summary>
        public event Action<string> TutorialPartChanged;

        /// <summary>A duel's card was pressed (its key in Duels): the live game's bouts (slice LS5).</summary>
        public event Action<string> DuelChosen;

        /// <summary>A war's card was pressed (its key in the catalog).</summary>
        public event Action<string> WarChosen;

        /// <summary>Stops following the language; the screen is not used after.</summary>
        public void Dispose() => _strings.LangChanged -= Bind;

        // The text, from Strings; the war cards are built again (their words and their count are the language's).
        private void Bind()
        {
            _head.Bind(_strings.T("menu.home.battle.title"), _strings.T("menu.levels.lede"));
            _kickers.Clear();
            _counts.Clear();

            _topCards.Clear();
            CustomBattle custom = _catalog.Custom;
            if (custom == null)
            {
                Debug.LogWarning("[menu] catalog has no custom battle: its card is left out");
                _customCard.style.display = DisplayStyle.None;
            }
            else
            {
                string note = _strings.T("menu.levels.custom.text");
                Label kicker = _customCard.Q<Label>(className: "kicker");
                kicker.userData = _strings.T("menu.levels.custom.kicker").ToUpperInvariant();
                _kickers.Add(kicker);
                _customCard.Q<Label>(className: "name").text = _strings.Name(custom.Title);
                _customCard.tooltip = note;
                bool picture = _images.TryGetValue(custom.Key, out Texture2D image);
                VisualElement thumb = _customCard.Q("custom-thumb");
                thumb.style.backgroundImage = image;
                thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);   // object-fit: cover
                thumb.style.borderTopLeftRadius = thumb.style.borderTopRightRadius = PlateRadius;   // L1303: the picture's top corners are the card's
                thumb.style.display = picture ? DisplayStyle.Flex : DisplayStyle.None;
                _customCard.Q("custom-glyph").style.display = picture ? DisplayStyle.None : DisplayStyle.Flex;   // .has-thumb .glyph { display: none }
                _topCards.Add(_customCard);
            }

            _kickers.Add(_tutorialKicker);
            _tutorialName.text = _strings.T("menu.levels.yard.title");
            for (int i = 0; i < _parts.Length; i++) _parts[i].Q<Label>().text = HudWords.Of(_strings.Lang, "lesson." + Lessons[i]);
            Root.Q<Button>("start").Q<Label>().text = _strings.T("menu.levels.tutorial.start");
            ShowPart();
            _topCards.Add(_tutorialCard);

            BuildDuels();
            BuildWars();
            Arrange();
        }

        // The live game's bouts (slice LS5), cards in the screen's own style between the tutorial and the wars: a duel opens its start screen; a
        // setup the live path cannot run yet says so on its card and does nothing.
        private void BuildDuels()
        {
            _duels.Clear();
            _duelCards.Clear();
            foreach (Duel duel in Duels.All)
            {
                var card = new Button { name = "duel-" + duel.Key };
                card.RemoveFromClassList(Button.ussClassName);
                card.AddToClassList("card");
                card.AddToClassList(duel.Live ? "gold" : "off");
                card.tooltip = duel.Live ? duel.NoteIn(_strings) : duel.Why;
                if (duel.Live) card.Add(Shadows.CardShadow());   // .choice.soon: box-shadow none
                var corners = new CornerBrackets();
                corners.AddToClassList("corners");
                card.Add(corners);
                corners.GrowOn(card, HoverCornerLength);
                var glyph = new IconElement { icon = duel.Live ? "swords" : "banner" };
                glyph.AddToClassList("glyph");
                card.Add(glyph);
                var words = new VisualElement { pickingMode = PickingMode.Ignore };
                words.AddToClassList("words");
                var kicker = new Label { userData = duel.KickerIn(_strings) };
                kicker.AddToClassList("kicker");
                _kickers.Add(kicker);
                words.Add(kicker);
                var name = new Label(duel.TitleIn(_strings));
                name.AddToClassList("name");
                words.Add(name);
                var note = new Label(duel.Live ? duel.NoteIn(_strings) : duel.Why);
                note.AddToClassList("note");
                words.Add(note);
                card.Add(words);
                if (duel.Live) card.Add(Shadows.HoverBar());
                if (duel.Live) { string key = duel.Key; card.clicked += () => DuelChosen?.Invoke(key); }
                _duels.Add(card);
                _duelCards.Add(card);
            }
        }

        // The tutorial card on its part: the glyph, the kicker and the note (PARTS in tutorialCard()), and which tab is on.
        private void ShowPart()
        {
            bool basics = _part == NewcomerPath.Basics, arms = _part == NewcomerPath.Arms;
            _tutorialCard.Q<IconElement>("tutorial-glyph").icon = basics ? "target" : arms ? "bow" : "banner";
            _tutorialKicker.userData = (basics ? _strings.T("menu.levels.yard.kicker") : arms ? HudWords.Of(_strings.Lang, "lesson.arms.kicker") : _strings.T("menu.levels.battleTutorial.title")).ToUpperInvariant();
            _tutorialNote.text = basics || arms ? HudWords.Of(_strings.Lang, "lesson." + _part + ".text") : _strings.T("menu.levels.battleTutorial.text");
            for (int i = 0; i < _parts.Length; i++) _parts[i].EnableInClassList("on", Lessons[i] == _part);
            Track();
        }

        private void SelectPart(string part)
        {
            _part = part;
            ShowPart();
            TutorialPartChanged?.Invoke(part);
        }

        // A war's card (branchCard): its picture (its first battle's with one, else its own poster), its sides' emblems, its years or its
        // number of battles, its title; the card's tooltip is the war's blurb.
        private void BuildWars()
        {
            _wars.Clear();
            _warCards.Clear();
            bool holdsFirst = _catalog.Wars().Any(each => each.BattleKeys.Contains(_firstBattle));
            foreach (War war in _catalog.Wars())
            {
                var card = new Button { name = "war-" + war.Key };
                card.RemoveFromClassList(Button.ussClassName);
                card.AddToClassList("card");
                card.tooltip = war.Blurb.Pick(_strings.Lang);
                card.Add(Shadows.CardShadow());
                var corners = new CornerBrackets();
                corners.AddToClassList("corners");
                card.Add(corners);
                corners.GrowOn(card, HoverCornerLength);
                if (_warsFirst && (_firstBattle != null && holdsFirst ? war.BattleKeys.Contains(_firstBattle) : _warCards.Count == 0)) card.Pad(PadMarks.First);
                card.clicked += () => WarChosen?.Invoke(war.Key);

                string count = _strings.T(war.BattleKeys.Count == 1 ? "menu.levels.count.one" : "menu.levels.count",
                    new Dictionary<string, string> { { "n", war.BattleKeys.Count.ToString() } });
                string years = war.Years.Pick(_strings.Lang);

                Texture2D picture = war.BattleKeys.Concat(new[] { war.Poster }).Where(key => key != null && _images.ContainsKey(key)).Select(key => _images[key]).FirstOrDefault();
                VisualElement thumb = null;
                if (picture != null)
                {
                    thumb = Shadows.Picture(picture, PlateRadius);   // the card's rounded top, as the page's border-radius on the picture
                    card.Add(thumb);
                }
                else Debug.LogWarning("[menu] war " + war.Key + " has no picture among its battles or its poster");

                VisualElement emblems = EmblemRow(war);
                emblems.EnableInClassList("plain", picture == null);   // .branch-card:not(.has-thumb) .branch-emblems { position: static }
                card.Add(emblems);

                var words = new VisualElement();
                words.AddToClassList("words");
                var kicker = new Label();
                kicker.AddToClassList("kicker");
                kicker.userData = (years.Length > 0 ? years : count).ToUpperInvariant();
                _kickers.Add(kicker);
                words.Add(kicker);
                var name = new Label(war.Title.Pick(_strings.Lang));
                name.AddToClassList("name");
                words.Add(name);
                card.Add(words);

                var pill = new Label();
                pill.AddToClassList("count");
                pill.userData = count.ToUpperInvariant();
                _counts.Add(pill);
                card.Add(pill);
                card.Add(Shadows.HoverBar());

                _wars.Add(card);
                _warCards.Add((card, thumb));
            }
        }

        // The war's emblems in a row, each its cell of the sheet; a faction with none (the source draws a plain shield) is left out.
        private VisualElement EmblemRow(War war)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("emblems");
            foreach (string key in war.Emblems)
            {
                if (_emblemSheet == null || !_emblems.TryCell(key, out int x, out int y))
                {
                    Debug.LogWarning("[menu] war " + war.Key + ": emblem " + key + " has no cell in the sheet: left out");
                    continue;
                }
                // uv is the texture's fraction from its bottom left; the sheet's cells count from its top. The emblem has its drop-shadow (Shadows.Emblem).
                row.Add(Shadows.Emblem(_emblemSheet, new Rect((float)x / _emblems.SheetWidth, 1f - (float)(y + _emblems.CellSize) / _emblems.SheetHeight,
                    (float)_emblems.CellSize / _emblems.SheetWidth, (float)_emblems.CellSize / _emblems.SheetHeight)));
            }
            return row;
        }

        // The sizes that follow the panel: the grid's columns (L290), each card's width, the pictures' height, the gap under the head.
        private void Arrange()
        {
            if (_width <= 0f || _height <= 0f) return;
            _head.Layout(_width, _height);
            VisualElement body = Root.Q("body");
            body.style.marginTop = ScreenLayout.Gap(_width, _height);

            float gap = LevelsLayout.Gap(_width, _height);
            float card = LevelsLayout.CardWidth(_width, _height);
            int columns = LevelsLayout.Columns(_width, _height);
            Flow(_topCards.Select(c => (c, c == _tutorialCard ? LevelsLayout.TutorialSpan(_width, _height) : 1)).ToList(), columns, card, gap);
            Flow(_duelCards.Select(c => (c, 1)).ToList(), columns, card, gap);
            Flow(_warCards.Select(c => (c.Card, 1)).ToList(), columns, card, gap);
            foreach (var war in _warCards)
                if (war.Thumb != null) war.Thumb.style.height = LevelsLayout.ThumbHeight(card);
            VisualElement custom = _customCard.Q("custom-thumb");
            custom.style.height = LevelsLayout.ThumbHeight(card);
            Track();
        }

        // Cards in rows of `columns` equal tracks: each `span` tracks wide, `gap` apart; no gap after the last row or at a row's end.
        private static void Flow(IReadOnlyList<(VisualElement Card, int Span)> cards, int columns, float track, float gap)
        {
            int column = 0, row = 0;
            var rowOf = new int[cards.Count];
            var atEnd = new bool[cards.Count];
            for (int i = 0; i < cards.Count; i++)
            {
                int span = Math.Min(cards[i].Span, columns);
                if (column + span > columns) { column = 0; row++; }
                rowOf[i] = row;
                cards[i].Card.style.width = span * track + (span - 1) * gap;
                column += span;
                atEnd[i] = column >= columns;
                if (atEnd[i]) { column = 0; row++; }
            }
            int last = cards.Count == 0 ? 0 : rowOf[cards.Count - 1];
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].Card.style.marginRight = atEnd[i] || i == cards.Count - 1 ? 0f : gap;
                cards[i].Card.style.marginBottom = rowOf[i] == last ? 0f : gap;
            }
        }

        // The tracked labels' text with its letter-spacing, at the font size they have now.
        private void Track()
        {
            float kicker = LevelsLayout.KickerTracking(_width, _height), count = LevelsLayout.CountTracking(_width, _height);
            foreach (Label label in _kickers) label.text = Tracking.Apply((string)label.userData, kicker, label.resolvedStyle.fontSize);
            foreach (Label label in _counts) label.text = Tracking.Apply((string)label.userData, count, label.resolvedStyle.fontSize);
        }
    }
}
