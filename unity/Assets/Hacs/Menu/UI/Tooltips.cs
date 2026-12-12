using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The `title` attributes of the page, as tooltips (D9). A UI Toolkit element's `tooltip` raises a TooltipEvent after the pointer rests on it, but a game panel draws
    /// nothing for it (only the editor's does): this answers the event with a small box under the element, kept inside the panel and taken away when the pointer
    /// leaves, presses or the wheel turns. One per panel root.
    /// </summary>
    public sealed class Tooltips
    {
        private readonly VisualElement _root;
        private readonly Label _box;

        public Tooltips(VisualElement root)
        {
            _root = root;
            _box = new Label { pickingMode = PickingMode.Ignore, name = "tooltip-box" };
            _box.AddToClassList("tooltip-box");
            _box.style.position = Position.Absolute;
            _box.style.display = DisplayStyle.None;
            root.Add(_box);
            root.RegisterCallback<TooltipEvent>(OnTip, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerOutEvent>(e => Hide(), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(e => Hide(), TrickleDown.TrickleDown);
            root.RegisterCallback<WheelEvent>(e => Hide(), TrickleDown.TrickleDown);
        }

        /// <summary>Brings the box to the front (a screen pushed over it would hide it).</summary>
        public void ToFront() => _box.BringToFront();

        private void OnTip(TooltipEvent e)
        {
            if (string.IsNullOrEmpty(e.tooltip)) return;
            string text = e.tooltip;
            Rect target = e.rect;                      // the element's bounds in panel space
            e.rect = default;                          // (the editor's own tip is not wanted)
            e.tooltip = string.Empty;
            e.StopImmediatePropagation();
            Show(text, target);
        }

        private void Show(string text, Rect target)
        {
            if (string.IsNullOrEmpty(text)) return;
            _box.text = text;
            _box.style.display = DisplayStyle.Flex;
            _box.BringToFront();
            Rect panel = _root.worldBound;
            const float margin = 6f, maxWidth = 320f;
            _box.style.maxWidth = maxWidth;
            // under the element, its left edge; kept inside the panel (above it when there is no room below)
            float left = Mathf.Clamp(target.x - panel.x, margin, Mathf.Max(margin, panel.width - maxWidth - margin));
            float top = target.yMax - panel.y + 4f;
            _box.style.left = left;
            _box.style.top = top;
            _box.schedule.Execute(() =>
            {
                float height = _box.resolvedStyle.height;
                if (top + height > panel.height - margin) _box.style.top = Mathf.Max(margin, target.y - panel.y - height - 4f);
            });
        }

        private void Hide() => _box.style.display = DisplayStyle.None;
    }
}
