using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The faction's portrait carousel (menu.js versus' `dw-stage`): the card in the middle, one behind it on the left and the next two coming in on the right,
    /// smaller. It turns by the arrows, a swipe or drag across it (touch or mouse), the arrow keys (or A and D) while it has the focus, the mouse wheel over it, or
    /// pressing a card beside the middle one. A fighter kept, pasted, adjusted or made stands in the middle on a generated portrait in place of the card's.
    /// </summary>
    public sealed class FighterCarousel : VisualElement
    {
        private const float SwipeAt = 36f;
        private float Centre => Compact ? 104f : 128f;
        private float Beside => Compact ? 62f : 78f;

        private readonly PickerCorner _state;
        private readonly PortraitSheets _portraits;
        private readonly VisualElement _stage;
        private readonly GeneratedPortrait _made = new GeneratedPortrait();
        private readonly Button _prev, _next;
        private float? _downAt;
        private bool _swiped;
        private bool _compact;

        public FighterCarousel(Strings strings, PickerCorner state, PortraitSheets portraits)
        {
            _state = state;
            _portraits = portraits;
            name = "carousel";
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.marginTop = 6;
            style.marginBottom = 6;
            style.flexShrink = 0;

            _prev = Arrow("prev", "‹", strings.T("menu.versus.prev"), -1);
            _next = Arrow("next", "›", strings.T("menu.versus.next"), 1);
            _stage = new VisualElement { name = "stage", focusable = true, tabIndex = 0 };
            _stage.style.flexDirection = FlexDirection.Row;
            _stage.style.alignItems = Align.Center;
            _stage.style.justifyContent = Justify.Center;
            _stage.style.flexGrow = 1;
            _stage.style.minHeight = Centre * 380f / 300f + 12f;
            _stage.style.overflow = Overflow.Hidden;
            // (on a pad the stage is the stop, and left and right on it turn it: the arrows need none)
            _prev.Pad(PadMarks.Skip);
            _next.Pad(PadMarks.Skip);
            _stage.PadSides(Turn).Pad(PadMarks.First);
            Add(_prev);
            Add(_stage);
            Add(_next);

            // A swipe or a drag across the stage turns it; the click that ends it is the swipe's, not a pick.
            _stage.RegisterCallback<PointerDownEvent>(down => _downAt = down.position.x, TrickleDown.TrickleDown);
            _stage.RegisterCallback<PointerUpEvent>(up =>
            {
                if (_downAt == null) return;
                float moved = up.position.x - _downAt.Value;
                _downAt = null;
                _swiped = Mathf.Abs(moved) > SwipeAt;
                if (_swiped) Turn(moved < 0 ? 1 : -1);
            }, TrickleDown.TrickleDown);
            _stage.RegisterCallback<ClickEvent>(click =>
            {
                if (!_swiped) return;
                _swiped = false;
                click.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            _stage.RegisterCallback<KeyDownEvent>(key =>
            {
                int by = key.keyCode == KeyCode.LeftArrow || key.keyCode == KeyCode.A ? -1 : key.keyCode == KeyCode.RightArrow || key.keyCode == KeyCode.D ? 1 : 0;
                if (by == 0) return;
                Turn(by);
                key.StopPropagation();
            });
            _stage.RegisterCallback<NavigationMoveEvent>(move =>
            {
                if (move.direction != NavigationMoveEvent.Direction.Left && move.direction != NavigationMoveEvent.Direction.Right) return;
                Turn(move.direction == NavigationMoveEvent.Direction.Left ? -1 : 1);
                move.StopPropagation();
            });
            _stage.RegisterCallback<WheelEvent>(wheel =>
            {
                float along = Mathf.Abs(wheel.delta.x) > Mathf.Abs(wheel.delta.y) ? wheel.delta.x : wheel.delta.y;
                if (Mathf.Abs(along) < 0.01f) return;
                Turn(along > 0 ? 1 : -1);
                wheel.StopPropagation();
            });
        }

        /// <summary>The carousel was turned or a card pressed: the corner's card is another.</summary>
        public event Action Changed;

        /// <summary>The portrait made for the fighter standing in the middle in place of the card (null: the card's own); his people's colour tints it.</summary>
        public string MadeTitle { get; set; }

        /// <summary>A phone upright: the cards are smaller and one less is shown beside the middle one, so the carousel fits the corner's width.</summary>
        public bool Compact
        {
            get => _compact;
            set
            {
                if (_compact == value) return;
                _compact = value;
                _stage.style.minHeight = Centre * 380f / 300f + 12f;
                Refresh();
            }
        }

        public void Bind(Strings strings)
        {
            _prev.tooltip = strings.T("menu.versus.prev");
            _next.tooltip = strings.T("menu.versus.next");
        }

        /// <summary>The turn by <paramref name="by"/> cards (what the arrows and a swipe do).</summary>
        public void Turn(int by)
        {
            _state.Turn(by);
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Draws the carousel: the corner's cards around the one he stands on.</summary>
        public void Refresh()
        {
            _stage.Clear();
            var cards = _state.Faction.Cards;
            int count = cards.Count;
            bool single = count < 2;
            _prev.SetEnabled(!single);
            _next.SetEnabled(!single);
            var drawn = new System.Collections.Generic.HashSet<int>();
            for (int offset = -1; offset <= (Compact ? 1 : 2); offset++)
            {
                int index = ((_state.At + offset) % count + count) % count;
                if (!drawn.Add(index)) continue;
                _stage.Add(Frame(cards[index], index, offset));
            }
        }

        private VisualElement Frame(PickerCard card, int index, int offset)
        {
            bool centre = offset == 0;
            float width = centre ? Centre : Beside - Mathf.Max(0, offset - 1) * 10f;
            VisualElement frame;
            if (centre && _state.Custom != null)
            {
                _made.Show(MadeTitle, _state.Faction.Colour, width);
                _made.RemoveFromHierarchy();
                frame = _made;
            }
            else
            {
                frame = new VisualElement { name = "card-" + card.Key };
                if (!(_portraits != null && (_portraits.Show(frame, card.Key, width) || (card.Unit != null && _portraits.Show(frame, card.Unit, width)))))
                {
                    frame.style.width = width;
                    frame.style.height = width * 380f / 300f;
                    frame.style.backgroundColor = new Color(0.15f, 0.13f, 0.11f);
                }
            }
            frame.style.marginLeft = frame.style.marginRight = 5;
            frame.style.flexShrink = 0;
            frame.style.opacity = centre ? 1f : 0.55f;
            frame.pickingMode = PickingMode.Position;
            PickerStyle.Border(frame.style, centre ? 2 : 1, centre ? PickerStyle.Gold : new Color(0.93f, 0.86f, 0.7f, 0.3f));
            if (!centre)
            {
                int at = index;
                frame.RegisterCallback<ClickEvent>(_ =>
                {
                    if (_swiped) return;
                    _state.PickCard(at);
                    Refresh();
                    Changed?.Invoke();
                });
            }
            return frame;
        }

        private Button Arrow(string name, string glyph, string tip, int by)
        {
            Button button = PickerStyle.Flat(name, 26);
            button.text = glyph;
            button.tooltip = tip;
            button.style.marginRight = 0;
            button.style.paddingLeft = button.style.paddingRight = 8;
            button.focusable = false;
            button.clicked += () => Turn(by);
            return button;
        }
    }
}
