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

        /// <summary>The corner's rating line: "Rating 87 · 12 oz silver (PPP) a season", its tooltip the web's "Fighting rating 87 (Maximus 100)".</summary>
        public sealed class RatingLine : Label
        {
            private readonly Strings _strings;
            private readonly VersusMatch _match;
            private int _index = -1;

            public RatingLine(Strings strings, VersusMatch match)
            {
                _strings = strings;
                _match = match;
                name = "fighter-rating";
                style.color = Dim;
                style.fontSize = 13;
                style.marginBottom = 6;
                style.whiteSpace = WhiteSpace.Normal;
            }

            /// <summary>Shows the roster fighter at <paramref name="index"/> (-1: a saved or pasted man, who has no rating: the line is empty).</summary>
            public void Show(int index)
            {
                _index = index;
                Refresh();
            }

            /// <summary>Rewrites the line in the language in force.</summary>
            public void Refresh()
            {
                if (_index < 0 || _match == null)
                {
                    text = "";
                    tooltip = "";
                    return;
                }
                string rating = _match.RatingText(_index);
                string cost = _strings.T("roster.units.price", One("n", _match.CostText(_index)));
                text = rating.Length == 0 ? cost : _strings.T("roster.units.rating", One("n", rating)) + "  ·  " + cost;
                tooltip = rating.Length == 0 ? "" : _strings.T("menu.versus.rating", One("rating", rating));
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
