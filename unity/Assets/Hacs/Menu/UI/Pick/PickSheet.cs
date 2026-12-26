using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>The two-step picker (<see cref="PickView"/>) over a screen, and the button a screen shows in its place: what is chosen now, a press opening the picker on it.</summary>
    public static class PickSheet
    {
        private static VisualElement _open;

        /// <summary>Opens the picker over <paramref name="host"/> (a whole screen's root). <paramref name="plain"/>: choices of no group, over the rest ("his own", "none").</summary>
        public static void Open(VisualElement host, Strings strings, string title, PickList list, string chosen, Action<string> picked, PortraitSheets portraits = null,
            IReadOnlyList<(string Id, string Words)> plain = null)
        {
            Close();
            var root = new VisualElement { name = "pick-sheet" }.Pad(PadMarks.Modal);
            root.style.position = Position.Absolute;
            root.style.left = root.style.top = root.style.right = root.style.bottom = 0;
            root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 1f);
            root.style.paddingTop = root.style.paddingBottom = 12;
            root.style.paddingLeft = root.style.paddingRight = 24;
            void Take(string id) { Close(); picked(id); }

            var head = new VisualElement { name = "pick-head" };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.flexShrink = 0;
            head.style.marginBottom = 10;
            Button back = SetupKit.BackButton(strings.T("common.back"), Close);
            back.name = "pick-close";
            head.Add(back);
            Label words = SetupKit.Title(title);
            words.name = "pick-title";
            words.style.marginLeft = 18;
            words.style.flexShrink = 1;
            words.style.whiteSpace = WhiteSpace.Normal;
            head.Add(words);
            root.Add(head);
            if (plain != null)
            {
                VisualElement row = CreatorWidgets.Row();
                row.style.flexShrink = 0;
                foreach ((string id, string text) in plain)
                {
                    Button one = CreatorWidgets.Chip("pick-" + id, text, id == chosen, () => Take(id));
                    one.style.minHeight = 44;
                    if (id == chosen) one.Pad(PadMarks.First);
                    row.Add(one);
                }
                root.Add(row);
            }
            root.Add(new PickView(strings, list, chosen, Take, portraits));
            host.Add(root);
            _open = root;
        }

        public static void Close()
        {
            VisualElement open = _open;
            _open = null;
            open?.RemoveFromHierarchy();
        }

        /// <summary>The button that stands for a choice: what is chosen, and a mark that a press opens it.</summary>
        public static Button Field(string name, string now, Action open)
        {
            Button field = CreatorWidgets.Flat(name);
            field.text = now + "  \u25BE";
            field.style.fontSize = 14;
            field.style.minHeight = 44;
            field.style.alignSelf = Align.FlexStart;
            field.style.maxWidth = Length.Percent(100f);
            field.style.whiteSpace = WhiteSpace.Normal;
            field.style.unityTextAlign = TextAnchor.MiddleLeft;
            field.clicked += open;
            return field;
        }
    }
}
