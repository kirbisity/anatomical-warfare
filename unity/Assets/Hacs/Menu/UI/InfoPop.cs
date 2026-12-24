using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A choice's details in a pop-up over the screen (src/infopop.js openInfoPop): opened over the panel's root, closed by a press outside the card, the cross, or
    /// Escape (taken before the screen under it sees the key); opening one closes any other. (The page blurs what is behind it, 3px; the pop's dark veil is all
    /// it has here: the blur is not drawn, PARITY D12.)
    /// </summary>
    public static class InfoPop
    {
        private static VisualElement _open;

        /// <summary>The story popup of menu.js `withStory`: the kicker, the title and the paragraphs (the empty ones left out).</summary>
        public static VisualElement Story(string kicker, string title, IEnumerable<string> lines)
        {
            var story = new VisualElement();
            story.AddToClassList("story-info");
            if (!string.IsNullOrEmpty(kicker)) story.Add(Text("kicker", kicker.ToUpperInvariant()));
            story.Add(Text("story-title", title));
            foreach (string line in lines) if (!string.IsNullOrEmpty(line)) story.Add(Text("story-line", line));
            return story;
        }

        private static Label Text(string className, string text)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        /// <summary>Opens <paramref name="content"/> over <paramref name="host"/> (the panel's root). Returns the function that closes it.</summary>
        public static Action Open(VisualElement host, VisualElement content, string label, string closeLabel, StyleSheet sheet = null)
        {
            Close();
            var veil = new VisualElement { name = "info-pop", focusable = true }.Pad(PadMarks.Modal);
            veil.AddToClassList("info-pop");
            veil.tooltip = label;
            if (sheet != null) veil.styleSheets.Add(sheet);
            var card = new VisualElement();
            card.AddToClassList("info-pop-card");
            var shut = new Button { text = "✕", tooltip = closeLabel };
            shut.RemoveFromClassList(Button.ussClassName);
            shut.AddToClassList("info-pop-close");
            shut.Pad(PadMarks.Back);
            card.Add(content);
            card.Add(shut);
            veil.Add(card);

            Action close = () => { if (_open == veil) _open = null; veil.RemoveFromHierarchy(); };
            shut.clicked += close;
            // a press on the veil itself (outside the card) closes it, as `click.target === backdrop`
            veil.RegisterCallback<PointerDownEvent>(e => { if (e.target == veil) close(); });
            // Escape: caught on the way down, so the screen under never sees it
            veil.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Escape) return;
                e.StopImmediatePropagation();
                close();
            }, TrickleDown.TrickleDown);
            host.Add(veil);
            _open = veil;
            veil.schedule.Execute(() => shut.Focus());
            return close;
        }

        /// <summary>Closes the one open, if any.</summary>
        public static void Close()
        {
            if (_open == null) return;
            VisualElement veil = _open;
            _open = null;
            veil.RemoveFromHierarchy();
        }
    }
}
