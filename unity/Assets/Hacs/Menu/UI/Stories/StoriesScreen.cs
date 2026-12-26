using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The Story screen: the game's stories side by side (one over the other on a narrow window), each a large picture with its year and place, its name and a line or two, and its buttons:
    /// Continue where a night is kept, and New, which asks first where one would be lost. A dark story's card has no gold in it. The screen only says what was pressed; the router starts it.
    /// </summary>
    public sealed class StoriesScreen : IDisposable
    {
        private static readonly Color Bone = new Color(0.72f, 0.7f, 0.66f), Ash = new Color(0.5f, 0.49f, 0.46f);

        private readonly Strings _strings;
        private readonly IReadOnlyList<StoryCard> _cards;
        private VisualElement _shelf;
        private readonly List<(VisualElement Card, VisualElement Picture)> _drawn = new List<(VisualElement, VisualElement)>();
        private VisualElement _ask;

        public StoriesScreen(Strings strings, IReadOnlyList<StoryCard> cards)
        {
            _strings = strings;
            _cards = cards;
            Root = new VisualElement { name = "stories" };
            Root.StretchToParentSize();
            _strings.LangChanged += Build;
            Root.RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.width, e.newRect.height));
            Build();
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>A story's button: the card, and whether it begins anew.</summary>
        public event Action<StoryCard, bool> Chosen;

        public void Dispose() => _strings.LangChanged -= Build;

        private string W(string key) => HudWords.Of(_strings.Lang, key);

        private void Build()
        {
            Root.Clear();
            _drawn.Clear();
            _ask = null;
            VisualElement screen = SetupKit.Screen(_strings.T("menu.home.story.title"), _strings.T("common.back"), () => Back?.Invoke(), out VisualElement body);
            Root.Add(screen);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            body.Add(scroll);
            scroll.contentContainer.style.flexGrow = 1;
            scroll.contentContainer.style.justifyContent = Justify.Center;
            _shelf = new VisualElement { name = "shelf" };
            _shelf.style.justifyContent = Justify.Center;
            _shelf.style.alignSelf = Align.Center;
            _shelf.style.width = Length.Percent(100);
            _shelf.style.maxWidth = 1500;
            scroll.Add(_shelf);
            for (int i = 0; i < _cards.Count; i++) _shelf.Add(Card(_cards[i], i == 0));
            Label ears = SetupKit.Text(W("dark.headphones"), 14f, false, SetupKit.Muted);
            ears.style.unityTextAlign = TextAnchor.MiddleCenter;
            ears.style.marginTop = 12;
            body.Add(ears);
            if (Root.layout.width > 0f) Fit(Root.layout.width, Root.layout.height);
        }

        private VisualElement Card(StoryCard story, bool first)
        {
            var card = new VisualElement { name = "story-" + story.Id };
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.backgroundColor = story.Dark ? new Color(0.02f, 0.02f, 0.022f, 0.97f) : SetupKit.Plate;
            SetupKit.Border(card, story.Dark ? new Color(0.24f, 0.23f, 0.22f, 1f) : SetupKit.Line);

            var picture = new VisualElement { name = "picture", pickingMode = PickingMode.Ignore };
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            picture.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            picture.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            picture.style.backgroundColor = new Color(0.03f, 0.03f, 0.035f, 1f);
            Texture2D drawn = story.Picture == null ? null : Resources.Load<Texture2D>("Stories/" + story.Picture);
            if (drawn != null) picture.style.backgroundImage = drawn;
            card.Add(picture);

            var words = SetupKit.Column();
            words.style.flexGrow = 1;
            words.style.paddingLeft = words.style.paddingRight = 26;
            words.style.paddingTop = 18;
            words.style.paddingBottom = 20;
            Label when = SetupKit.Text(story.When.Pick(_strings.Lang), 13.5f, false, story.Dark ? Ash : SetupKit.Gold);
            words.Add(when);
            Label title = SetupKit.Title(story.Title.Pick(_strings.Lang));
            title.style.fontSize = 40;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.marginTop = 2;
            if (story.Dark) title.style.color = Bone;
            words.Add(title);
            Label line = SetupKit.Text(story.Lines.Pick(_strings.Lang), 16f, false, story.Dark ? Ash : SetupKit.Muted);
            line.style.marginTop = 8;
            line.style.marginBottom = 18;
            words.Add(line);

            var row = SetupKit.Row();
            row.style.marginTop = StyleKeyword.Auto;
            if (story.Saved)
            {
                Button on = Press(story, W("story.continue"), () => Chosen?.Invoke(story, false), "continue-" + story.Id, true);
                if (first) on.Pad(PadMarks.First);
                row.Add(on);
            }
            Button anew = Press(story, W("story.new"), () => { if (story.Saved) AskAnew(story); else Chosen?.Invoke(story, true); }, "new-" + story.Id, !story.Saved);
            if (first && !story.Saved) anew.Pad(PadMarks.First);
            row.Add(anew);
            words.Add(row);
            card.Add(words);
            _drawn.Add((card, picture));
            return card;
        }

        private static Button Press(StoryCard story, string words, Action pressed, string name, bool main)
        {
            if (story.Dark) return BrightnessScreen.Quiet(words, pressed, name);
            Button b = SetupKit.Pill(words, pressed, 17f);
            b.name = name;
            b.style.minWidth = 120;
            if (!main) return b;
            // (the gold of the chosen plate without its mark: it is a button, not a choice that is on)
            b.style.backgroundColor = SetupKit.Gold;
            b.style.color = SetupKit.OnGold;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            return b;
        }

        // New where a night is kept: what would be lost is said, and staying is what the choice stands on.
        private void AskAnew(StoryCard story)
        {
            _ask?.RemoveFromHierarchy();
            _ask = new VisualElement { name = "ask-anew" }.Pad(PadMarks.Modal);
            _ask.StretchToParentSize();
            _ask.style.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
            _ask.style.alignItems = Align.Center;
            _ask.style.justifyContent = Justify.Center;
            var box = SetupKit.Column();
            box.style.maxWidth = 520;
            box.style.backgroundColor = new Color(0.05f, 0.045f, 0.04f, 1f);
            SetupKit.Pad(box, 24);
            SetupKit.Border(box, SetupKit.Line);
            Label asked = SetupKit.Text(W("story.anewAsk"), 17f);
            asked.style.marginBottom = 18;
            box.Add(asked);
            var row = SetupKit.Row();
            void Away() { _ask?.RemoveFromHierarchy(); _ask = null; }
            Button stay = Press(story, W("story.anewNo"), Away, "anew-no", true).Pad(PadMarks.Back, PadMarks.First);
            row.Add(stay);
            row.Add(Press(story, W("story.anewYes"), () => { Away(); Chosen?.Invoke(story, true); }, "anew-yes", false));
            box.Add(row);
            _ask.Add(box);
            Root.Add(_ask);
            stay.Focus();
        }

        // Side by side with the pictures as tall as the window lets them be; on a narrow one, one over the other.
        private void Fit(float width, float height)
        {
            if (width <= 0f || _shelf == null) return;
            bool narrow = Breakpoints.Narrow(width, height);
            _shelf.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            float tall = narrow ? Mathf.Clamp(width * 0.5f, 140f, 260f) : Mathf.Clamp(height - 420f, 150f, 520f);
            for (int i = 0; i < _drawn.Count; i++)
            {
                (VisualElement card, VisualElement picture) = _drawn[i];
                card.style.flexBasis = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
                card.style.marginRight = !narrow && i < _drawn.Count - 1 ? 18 : 0;
                card.style.marginBottom = narrow ? 14 : 0;
                picture.style.height = tall;
            }
        }
    }
}
