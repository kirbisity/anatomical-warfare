using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>The few plain widgets the setup and picker screens are built of (buttons, labels, rows), styled from the theme's colours in code.</summary>
    public static class SetupKit
    {
        public static readonly Color Ink = new Color(0.93f, 0.9f, 0.83f, 1f);
        public static readonly Color Muted = new Color(0.72f, 0.69f, 0.61f, 1f);
        public static readonly Color Gold = new Color(0.85f, 0.7f, 0.37f, 1f);
        public static readonly Color OnGold = new Color(0.11f, 0.08f, 0.03f, 1f);
        public static readonly Color Plate = new Color(0.1f, 0.09f, 0.07f, 0.92f);
        public static readonly Color Line = new Color(0.93f, 0.9f, 0.83f, 0.25f);

        public static Label Text(string text, float size = 14f, bool bold = false, Color? colour = null)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = colour ?? Ink;
            label.style.whiteSpace = WhiteSpace.Normal;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        public static VisualElement Row(float gap = 6f)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            return row;
        }

        public static VisualElement Column()
        {
            var column = new VisualElement();
            column.style.flexDirection = FlexDirection.Column;
            return column;
        }

        /// <summary>A pressable plate: a label in a bordered box; <see cref="Mark"/> lights it as chosen.</summary>
        public static Button Pill(string text, Action pressed, float size = 14f)
        {
            var button = new Button(pressed) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.fontSize = size;
            button.style.color = Ink;
            button.style.backgroundColor = Plate;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.style.paddingLeft = 12;
            button.style.paddingRight = 12;
            button.style.paddingTop = 7;
            button.style.paddingBottom = 7;
            button.style.marginRight = 6;
            button.style.marginBottom = 6;
            button.style.marginLeft = 0;
            button.style.marginTop = 0;
            Border(button, Line);
            return button;
        }

        /// <summary>Lights (or dims) a plate as the chosen one.</summary>
        public static void Mark(Button button, bool on)
        {
            button.style.backgroundColor = on ? Gold : Plate;
            button.style.color = on ? OnGold : Ink;
            // (dark on gold reads thin: the chosen one is bold)
            button.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
            button.EnableInClassList(PadMarks.On, on);
        }

        public static void Border(VisualElement element, Color colour)
        {
            element.style.borderTopWidth = 1;
            element.style.borderBottomWidth = 1;
            element.style.borderLeftWidth = 1;
            element.style.borderRightWidth = 1;
            element.style.borderTopColor = colour;
            element.style.borderBottomColor = colour;
            element.style.borderLeftColor = colour;
            element.style.borderRightColor = colour;
        }

        public static void Pad(VisualElement element, float all)
        {
            element.style.paddingLeft = all;
            element.style.paddingRight = all;
            element.style.paddingTop = all;
            element.style.paddingBottom = all;
        }

        /// <summary>The Back button every screen has (ScreenHead's look: Theme.uss .kit-back).</summary>
        public static Button BackButton(string words, Action goBack)
        {
            var button = new Button(goBack) { name = "back" };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("kit-back");
            SayBack(button, words);
            return button.Pad(PadMarks.Back);
        }

        public static void SayBack(Button button, string words) => button.text = (words.StartsWith("←", StringComparison.Ordinal) ? words : "← " + words).ToUpperInvariant();

        /// <summary>A screen's title, in the menus' title face (Theme.uss .kit-title).</summary>
        public static Label Title(string words)
        {
            var label = new Label(words) { name = "kit-title" };
            label.AddToClassList("kit-title");
            return label;
        }

        /// <summary>The screen's frame: a full-size dark column with a title row (Back, the title).</summary>
        public static VisualElement Screen(string title, string back, Action goBack, out VisualElement body)
        {
            var root = new VisualElement { name = "setup-screen" };
            root.StretchToParentSize();
            root.style.flexDirection = FlexDirection.Column;
            Pad(root, 18);
            root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 0.82f);
            VisualElement head = Row();
            head.style.flexWrap = Wrap.NoWrap;
            head.style.marginBottom = 10;
            head.Add(BackButton(back, goBack));
            Label heading = Title(title);
            heading.style.marginLeft = 18;
            heading.style.whiteSpace = WhiteSpace.Normal;
            heading.style.flexShrink = 1;
            head.Add(heading);
            root.Add(head);
            body = new VisualElement();
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            root.Add(body);
            return root;
        }
    }
}
