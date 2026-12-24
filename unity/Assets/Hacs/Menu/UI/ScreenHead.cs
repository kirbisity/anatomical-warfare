using System;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The head every screen but the home has (src/menu.js screen(); ScreenHead.uxml): Back, the title between its half rules, the line
    /// under it. A screen puts the instance of ScreenHead.uxml in its tree, wraps it here, and calls Bind with its words and Layout as
    /// its size changes. The Back press is the `Back` event.
    /// </summary>
    public sealed class ScreenHead
    {
        private const float BackEm = 0.1f;        // .screen-head .back letter-spacing: 0.1em (L1830)
        private const int LedeCharacters = 52;    // .screen-head .lede max-width: 52ch (L283)

        private readonly Strings _strings;
        private readonly VisualElement _root;
        private readonly Button _back;
        private readonly Label _backLabel, _title, _lede;
        private readonly FlankRule _left, _right;
        private string _ledeText = "";

        public ScreenHead(VisualElement root, Strings strings)
        {
            _strings = strings;
            _root = root;
            _back = root.Q<Button>("back");
            _backLabel = root.Q<Label>("back-label");
            _title = root.Q<Label>("title");
            _lede = root.Q<Label>("lede");
            _left = root.Q<FlankRule>("flank-left");
            _right = root.Q<FlankRule>("flank-right");
            _back.RemoveFromClassList(Button.ussClassName);   // the theme's button look is not wanted: ScreenHead.uss alone styles it
            _back.clicked += () => Back?.Invoke();
            _back.Pad(PadMarks.Back);
        }

        /// <summary>Back was pressed.</summary>
        public event Action Back;

        /// <summary>Sets the title and the line under it (empty for none), and the Back button's words in the language in force.</summary>
        public void Bind(string title, string lede)
        {
            _title.text = title;
            _ledeText = lede ?? "";
            _lede.style.display = _ledeText.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _backLabel.text = Tracking.Apply(_strings.T("common.back").ToUpperInvariant(), BackEm, 13f);
            _lede.text = _ledeText;
        }

        /// <summary>The sizes that follow the panel: boxer.css clamp() (ScreenLayout), and the line's break (text-wrap: balance).</summary>
        public void Layout(float width, float height)
        {
            _root.style.paddingTop = ScreenLayout.HeadPaddingTop(width, height);
            _title.style.fontSize = ScreenLayout.TitleSize(width);
            float flank = ScreenLayout.FlankWidth(width, height), gap = ScreenLayout.FlankGap(width);
            _left.style.width = _right.style.width = flank;
            _left.style.marginRight = gap;
            _right.style.marginLeft = gap;

            // text-wrap: balance, as the browser computes it (TextBalance): the lines of the text within 52ch, at the narrowest width that keeps their number
            // (52ch is measured as 52 zeros: one "0" alone is rounded up to a whole pixel)
            float max = Measure(_lede, new string('0', LedeCharacters));
            if (max <= 0f) return;
            _lede.style.maxWidth = max;
            _lede.text = Measure(_lede, _ledeText) > max ? TextBalance.Balanced(_ledeText, line => Measure(_lede, line), max) : _ledeText;
        }

        private static float Measure(Label label, string text) =>
            label.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
    }
}
