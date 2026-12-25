using System;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The pad's two panels of its own: a drop-down's choices in a list (Unity's own menu cannot be worked by a pad), and a keyboard for a line of text. Both are plain buttons, so the
    /// same layer works them.
    /// </summary>
    public sealed partial class PadScreens
    {
        private VisualElement _sheet;

        private VisualElement Sheet(string name, string title, float width)
        {
            CloseSheet();
            _sheet = new VisualElement { name = name }.Pad(PadMarks.Modal);
            _sheet.StretchToParentSize();
            _sheet.style.backgroundColor = new Color(Pit.r, Pit.g, Pit.b, 0.82f);
            _sheet.style.alignItems = Align.Center;
            _sheet.style.justifyContent = Justify.Center;
            var plate = new VisualElement();
            plate.style.width = width;
            plate.style.maxWidth = Length.Percent(94);
            plate.style.maxHeight = Length.Percent(84);
            plate.style.backgroundColor = new Color(0.094f, 0.082f, 0.063f, 0.98f);
            plate.style.paddingTop = plate.style.paddingBottom = 18;
            plate.style.paddingLeft = plate.style.paddingRight = 20;
            Border(plate, 1f, new Color(Gold.r, Gold.g, Gold.b, 0.5f), 4f);
            if (!string.IsNullOrEmpty(title))
            {
                var head = new Label(title);
                head.style.color = Gold;
                head.style.fontSize = 18;
                head.style.marginBottom = 10;
                plate.Add(head);
            }
            _sheet.Add(plate);
            _host.Add(_sheet);
            return plate;
        }

        private void CloseSheet()
        {
            _sheet?.RemoveFromHierarchy();
            _sheet = null;
        }

        private static Button Key(string text, Action pressed, float width = 0f)
        {
            var b = new Button(pressed) { text = text, focusable = false };
            b.RemoveFromClassList(Button.ussClassName);
            b.style.color = Ink;
            b.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f);
            b.style.fontSize = 17;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.paddingTop = b.style.paddingBottom = 9;
            b.style.paddingLeft = b.style.paddingRight = 12;
            b.style.marginRight = b.style.marginBottom = 6;
            b.style.marginLeft = b.style.marginTop = 0;
            if (width > 0f) { b.style.width = width; b.style.paddingLeft = b.style.paddingRight = 0; }
            Border(b, 1f, new Color(Ink.r, Ink.g, Ink.b, 0.25f), 3f);
            return b;
        }

        // ---- a drop-down's choices ---------------------------------------------------------------------------------------------------------------

        private void OpenList(DropdownField field)
        {
            List<string> choices = field.choices;
            if (choices == null || choices.Count == 0) return;
            VisualElement plate = Sheet("pad-list", !string.IsNullOrEmpty(field.label) ? field.label : Plain(field.tooltip), 460f);
            var view = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            view.style.flexShrink = 1;
            plate.Add(view);
            for (int i = 0; i < choices.Count; i++)
            {
                int at = i;
                Button row = Key(choices[i], () =>
                {
                    CloseSheet();
                    if (field.panel == null) return;
                    // (one that only adds, its index never kept, is asked again for the same: put off it first)
                    if (field.index == at) field.SetValueWithoutNotify("");
                    field.index = at;
                });
                row.name = "choice-" + i;
                row.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.style.marginRight = 0;
                row.style.fontSize = 16;
                if (i == Mathf.Max(0, field.index)) row.Pad(PadMarks.First);
                if (i == field.index) { row.style.color = Pit; row.style.backgroundColor = Gold; }
                view.Add(row);
            }
            _memory.Forget("pad-list");
        }

        // ---- a line of text ----------------------------------------------------------------------------------------------------------------------

        private void OpenBoard(TextField field)
        {
            Lang lang = LiveTouch.Language();
            string W(string key) => HudWords.Of(lang, key);
            var line = new PadText(field.value, field.maxLength);
            VisualElement plate = Sheet("pad-board", W("pad.writeTitle"), 640f);
            var shown = new Label();
            shown.style.color = Ink;
            shown.style.fontSize = 24;
            shown.style.minHeight = 44;
            shown.style.paddingLeft = shown.style.paddingRight = 10;
            shown.style.marginBottom = 12;
            shown.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f);
            shown.style.unityTextAlign = TextAnchor.MiddleLeft;
            shown.style.overflow = Overflow.Hidden;
            shown.enableRichText = false;
            plate.Add(shown);
            var letters = new List<(char Key, Button Button)>();
            void Draw()
            {
                // (a long code shows its end, where the writing is)
                shown.text = (line.Text.Length > 44 ? "…" + line.Text.Substring(line.Text.Length - 43) : line.Text) + "|";
                foreach ((char key, Button button) in letters) button.text = line.Shown(key).ToString();
            }
            foreach (string keys in PadText.Rows)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.Center;
                foreach (char each in keys)
                {
                    char key = each;
                    Button b = Key("", () => { line.Type(key); Draw(); }, 50f);
                    b.name = "letter-" + key;
                    if (key == 'q') b.Pad(PadMarks.First);
                    letters.Add((key, b));
                    row.Add(b);
                }
                plate.Add(row);
            }
            var foot = new VisualElement();
            foot.style.flexDirection = FlexDirection.Row;
            foot.style.flexWrap = Wrap.Wrap;
            foot.style.justifyContent = Justify.Center;
            foot.style.marginTop = 8;
            foot.Add(Key(W("pad.capital"), () => { line.Shift(); Draw(); }));
            foot.Add(Key(W("pad.space"), () => { line.Type(' '); Draw(); }).Pad(PadMarks.Y));
            foot.Add(Key(W("pad.delete"), () => { line.Delete(); Draw(); }).Pad(PadMarks.X));
            foot.Add(Key(W("pad.clear"), () => { line.Put(""); Draw(); }));
            // (a man's name by the dice; a code from the clipboard)
            if (field.name == "creator-name") foot.Add(Key(W("pad.random"), () => { line.Put(PadNames.Draw(UnityEngine.Random.value, UnityEngine.Random.value)); Draw(); }));
            foot.Add(Key(W("pad.paste"), () => { line.Put((GUIUtility.systemCopyBuffer ?? "").Trim()); Draw(); }));
            Button done = Key(W("pad.done"), () => { CloseSheet(); if (field.panel != null) { field.value = line.Text; PadMarks.SettledOf(field)?.Invoke(); } }).Pad(PadMarks.Start);
            done.style.color = Pit;
            done.style.backgroundColor = Gold;
            foot.Add(done);
            plate.Add(foot);
            _memory.Forget("pad-board");
            Draw();
        }
    }
}
