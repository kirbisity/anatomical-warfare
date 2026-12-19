using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The versus screen's match-choosing pieces (lane DW-C), kept apart from the screen: <see cref="RatingLine"/>, the line on a corner giving the
    /// fighter's rating and cost, and <see cref="RandomFightButton"/>, the button that draws two fighters of about the same cost and period and goes
    /// straight to the bout.
    /// </summary>
    public static class VersusMatchPanel
    {
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);

        /// <summary>
        /// The corner's strength line, as the web draws it: the fighter's rating in five stars (drawn by <see cref="StarRow"/>, as the menu fonts hold no ★) with the cost beside, the number behind the stars on hover (the
        /// web's "Fighting rating 87 (Maximus 100)") and, for a touch screen, on a long press (the number stands in the line for a few seconds).
        /// </summary>
        public sealed class RatingLine : VisualElement
        {
            private const long LongPressMs = 500, ShownMs = 3000;
            private readonly Strings _strings;
            private readonly StarRow _starRow = new StarRow();
            private readonly Label _line = new Label { pickingMode = PickingMode.Ignore };
            private int _stars;
            private string _rating = "", _cost = "";
            private bool _numberShown;
            private IVisualElementScheduledItem _press, _hide;

            public RatingLine(Strings strings)
            {
                _strings = strings;
                name = "fighter-rating";
                style.flexDirection = FlexDirection.Row;
                style.flexWrap = Wrap.Wrap;
                style.alignItems = Align.Center;
                style.marginBottom = 6;
                _line.style.color = Dim;
                _line.style.fontSize = 13;
                _line.style.whiteSpace = WhiteSpace.Normal;
                _starRow.style.marginRight = 6;
                Add(_starRow);
                Add(_line);
                RegisterCallback<PointerDownEvent>(_ =>
                {
                    if (_rating.Length == 0) return;
                    _press?.Pause();
                    _press = schedule.Execute(() => { _numberShown = true; Refresh(); (_hide = schedule.Execute(() => { _numberShown = false; Refresh(); })).ExecuteLater(ShownMs); });
                    _press.ExecuteLater(LongPressMs);
                });
                RegisterCallback<PointerUpEvent>(_ => _press?.Pause());
                RegisterCallback<PointerLeaveEvent>(_ => _press?.Pause());
            }

            /// <summary>Shows a fighter: his stars (0 for none), the rating behind them ("" where unrated) and his cost ("" for none: a saved or pasted man has none).</summary>
            public void Show(int stars, string rating, string cost)
            {
                _stars = stars;
                _rating = rating ?? "";
                _cost = cost ?? "";
                _numberShown = false;
                Refresh();
            }

            /// <summary>Rewrites the line in the language in force.</summary>
            public void Refresh()
            {
                string price = _cost.Length == 0 ? "" : _strings.T("roster.units.price", One("n", _cost));
                // the number stands in for the stars while shown; the stars are drawn, the price is text beside them
                string number = _numberShown ? _strings.T("roster.units.rating", One("n", _rating)) : "";
                bool drawn = !_numberShown && _stars > 0;
                _starRow.Show(drawn ? _stars : 0);
                _line.text = drawn ? (price.Length > 0 ? "\u00b7  " + price : "") : number.Length > 0 && price.Length > 0 ? number + "  \u00b7  " + price : number.Length > 0 ? number : price;
                tooltip = _rating.Length == 0 ? "" : _strings.T("menu.versus.rating", One("rating", _rating));
            }

            private static System.Collections.Generic.Dictionary<string, string> One(string key, string value) =>
                new System.Collections.Generic.Dictionary<string, string> { [key] = value };
        }

        /// <summary>The Random fight button, in the screen's flat style: its label and tooltip are the web's.</summary>
        public sealed class RandomFightButton : Button
        {
            private readonly Strings _strings;

            public RandomFightButton(Strings strings, System.Action pressed)
            {
                _strings = strings;
                name = "random-fight";
                RemoveFromClassList(ussClassName);
                style.backgroundColor = new Color(0, 0, 0, 0.35f);
                style.color = new Color(0.93f, 0.86f, 0.7f);
                style.fontSize = 15;
                style.paddingTop = style.paddingBottom = 8;
                style.paddingLeft = style.paddingRight = 18;
                style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0;
                style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1;
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.5f);
                clicked += pressed;
                Refresh();
            }

            public void Refresh()
            {
                text = _strings.T("menu.versus.random");
                tooltip = _strings.T("menu.versus.randomTitle");
            }
        }
    }
}
