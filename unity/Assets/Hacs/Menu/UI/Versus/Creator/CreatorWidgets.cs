using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>The creator's small widgets (flat buttons, chips, swatches, rows, headings), built in code in the menus' own colours.</summary>
    internal static class CreatorWidgets
    {
        public static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        public static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        public static readonly Color On = SetupKit.Gold, OnInk = SetupKit.OnGold;
        public static readonly Color Off = new Color(0, 0, 0, 0.2f);

        public static Button Flat(string name)
        {
            var button = new Button { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.backgroundColor = new Color(0, 0, 0, 0.35f);
            button.style.color = Gold;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.style.fontSize = 15;
            button.style.paddingTop = button.style.paddingBottom = 8;
            button.style.paddingLeft = button.style.paddingRight = 18;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = 0;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.5f);
            return button;
        }

        public static Button Chip(string name, string text, bool on, Action pressed)
        {
            Button chip = Flat(name);
            chip.text = text;
            chip.style.fontSize = 13;
            chip.style.paddingTop = chip.style.paddingBottom = 4;
            chip.style.paddingLeft = chip.style.paddingRight = 10;
            chip.style.marginRight = 6;
            chip.style.marginBottom = 4;
            chip.style.backgroundColor = on ? On : Off;
            chip.style.color = on ? OnInk : Gold;
            chip.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
            chip.clicked += pressed;
            return chip;
        }

        public static Label Heading(string text)
        {
            var label = new Label(text);
            label.style.color = Gold;
            label.style.fontSize = 14;
            label.style.marginTop = 10;
            label.style.marginBottom = 4;
            return label;
        }

        public static Label Note(string text, string name = null)
        {
            var label = new Label(text);
            if (name != null) label.name = name;
            label.style.color = Dim;
            label.style.fontSize = 13;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = label.style.marginBottom = 2;
            return label;
        }

        public static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        /// <summary>A round colour swatch (a hair colour, a cloth colour); the one worn is ringed. <paramref name="hex"/> null: the kit's own, drawn as a hollow ring.</summary>
        public static Button Swatch(string name, string hex, string title, bool on, Action pressed)
        {
            var swatch = new Button { name = name, tooltip = title };
            swatch.RemoveFromClassList(Button.ussClassName);
            swatch.text = hex == null ? "∅" : "";
            swatch.style.color = Gold;
            swatch.style.width = swatch.style.height = 28;
            swatch.style.marginRight = 6;
            swatch.style.marginBottom = 4;
            swatch.style.paddingLeft = swatch.style.paddingRight = swatch.style.paddingTop = swatch.style.paddingBottom = 0;
            swatch.style.borderTopWidth = swatch.style.borderBottomWidth = swatch.style.borderLeftWidth = swatch.style.borderRightWidth = on ? 3 : 1;
            swatch.style.borderTopColor = swatch.style.borderBottomColor = swatch.style.borderLeftColor = swatch.style.borderRightColor = on ? Gold : new Color(0.93f, 0.86f, 0.7f, 0.4f);
            swatch.style.backgroundColor = hex == null ? new Color(0, 0, 0, 0.3f) : Parse(hex);
            swatch.clicked += pressed;
            return swatch;
        }

        public static Color Parse(string hex)
        {
            return hex != null && ColorUtility.TryParseHtmlString(hex, out Color colour) ? colour : Color.gray;
        }

        /// <summary>A list that opens as a dropdown (what the web's native selects are): its choices' words and the index shown; <paramref name="chosen"/> hears the index picked.</summary>
        public static DropdownField Drop(string name, List<string> words, int index, Action<int> chosen)
        {
            var field = new DropdownField(words, index < 0 ? 0 : index) { name = name };
            field.style.marginLeft = field.style.marginRight = 0;
            field.RegisterValueChangedCallback(e =>
            {
                int at = words.IndexOf(e.newValue);
                if (at >= 0) chosen(at);
            });
            return field;
        }
    }
}
