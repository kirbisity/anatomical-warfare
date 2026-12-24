using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The armour lore pop-up (menu.js versus' armour button: the worn kit's card, setcard.js, in infopop.js): over the screen, the kit's portrait, its name and
    /// story (selectable), its weight, movement and helm, its radar and what it is. Closed by a press outside the card, the cross, or Escape.
    /// </summary>
    public static class ArmourPop
    {
        private static VisualElement _open;

        /// <summary>Opens the card of <paramref name="card"/> (null: he wears none) over <paramref name="host"/>; returns the function that closes it.</summary>
        public static Action Open(VisualElement host, Strings strings, PortraitSheets portraits, ArmourCard card, string fighter)
        {
            Close();
            var veil = new VisualElement { name = "armour-pop", focusable = true }.Pad(PadMarks.Modal);
            veil.style.position = Position.Absolute;
            veil.style.left = veil.style.top = veil.style.right = veil.style.bottom = 0;
            veil.style.alignItems = Align.Center;
            veil.style.justifyContent = Justify.Center;
            veil.style.paddingTop = veil.style.paddingBottom = veil.style.paddingLeft = veil.style.paddingRight = 16;
            veil.style.backgroundColor = new Color(0.047f, 0.043f, 0.035f, 0.72f);
            veil.tooltip = strings.T("menu.versus.armourLabel", One("name", strings.Name(fighter)));

            var panel = new VisualElement { name = "armour-card" };
            panel.style.maxWidth = 560;
            panel.style.width = Length.Percent(100);
            panel.style.maxHeight = Length.Percent(100);
            panel.style.backgroundColor = new Color(0.07f, 0.06f, 0.05f, 1f);
            PickerStyle.Border(panel.style, 1, new Color(0.93f, 0.86f, 0.7f, 0.5f));
            panel.style.paddingTop = panel.style.paddingBottom = panel.style.paddingLeft = panel.style.paddingRight = 16;
            var body = new ScrollView(ScrollViewMode.Vertical);
            body.Add(card == null ? Plain(PickerWords.Of(strings, "noArmour"), 15, PickerStyle.Dim) : Card(strings, portraits, card));
            panel.Add(body);

            var shut = PickerStyle.Flat("armour-close", 15);
            shut.text = "✕";
            shut.tooltip = strings.T("cards.close");
            shut.style.position = Position.Absolute;
            shut.style.right = 6;
            shut.style.top = 6;
            panel.Add(shut);
            veil.Add(panel);

            Action close = () => { if (_open == veil) _open = null; veil.RemoveFromHierarchy(); };
            shut.clicked += close;
            veil.RegisterCallback<PointerDownEvent>(e => { if (e.target == veil) close(); });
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

        public static void Close()
        {
            if (_open == null) return;
            VisualElement veil = _open;
            _open = null;
            veil.RemoveFromHierarchy();
        }

        private static VisualElement Card(Strings strings, PortraitSheets portraits, ArmourCard card)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            var picture = new VisualElement { name = "armour-portrait", pickingMode = PickingMode.Ignore };
            picture.style.marginRight = 12;
            picture.style.flexShrink = 0;
            picture.style.width = 150;
            picture.style.height = 190;
            picture.style.backgroundColor = new Color(0.15f, 0.13f, 0.11f);
            portraits?.Show(picture, card.PortraitKey, 150f);
            row.Add(picture);

            var text = new VisualElement();
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.paddingRight = 30;
            text.Add(Plain(strings.Name(card.Name), 20, PickerStyle.Gold));
            if (card.Blurb.HasValue)
                foreach (string line in card.Blurb.Value.Pick(strings.Lang).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) text.Add(Plain(line, 13, PickerStyle.Dim));
            string helmet = !string.IsNullOrEmpty(card.Helm) ? strings.Name(card.Helm) + ", " + card.HelmetKgText + " kg"
                : card.HelmetKg >= 0.5 ? strings.T("cards.helmetKg", One("kg", card.HelmetKgText)) : "";
            text.Add(Plain(card.WeightText ?? strings.T("cards.noWeight"), 13, PickerStyle.Gold));
            text.Add(Plain(strings.T("cards.movement", One("move", Move(strings, card.Movement))), 13, PickerStyle.Gold));
            text.Add(Plain(strings.T("cards.face." + card.Face) + (helmet.Length > 0 ? " · " + helmet : ""), 13, PickerStyle.Gold));
            string[] axes =
            {
                strings.T("cards.blunt"), strings.T("cards.cut"), strings.T("cards.pierce"), strings.T("cards.head"), strings.T("cards.axisMove"), strings.T("cards.axisLight"),
            };
            var radar = new RadarElement(card.Radar, axes, false);
            radar.style.alignSelf = Align.Center;
            radar.style.marginTop = 20;
            radar.style.marginBottom = 20;
            text.Add(radar);
            text.Add(Plain(Join(" · ", strings.T(card.TierKey), strings.Name(card.FactionLabel), strings.T("roster.armour.era." + card.Era), strings.T("roster.armour.price", One("n", card.Price))), 12, PickerStyle.Dim));
            row.Add(text);
            return row;
        }

        private static string Move(Strings strings, string movement) =>
            movement == "excellent" || movement == "good" || movement == "limited" || movement == "slow" ? strings.T("cards.move." + movement) : movement;

        private static string Join(string separator, params string[] parts)
        {
            var kept = new List<string>();
            foreach (string part in parts) if (!string.IsNullOrEmpty(part)) kept.Add(part);
            return string.Join(separator, kept);
        }

        private static Label Plain(string text, int size, Color colour)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 6;
            label.selection.isSelectable = true; // his words can be selected and copied
            return label;
        }

        private static Dictionary<string, string> One(string key, string value) => new Dictionary<string, string> { [key] = value };
    }
}
