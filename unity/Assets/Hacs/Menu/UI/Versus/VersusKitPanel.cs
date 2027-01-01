using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// What one Deadliest Warrior corner's fighter brings (menu.js versus, the buttons under his name): ride or fight on foot (offered where he can ride), his
    /// main and second weapon and his armour (rows of chips: a press changes him at once). Built in code like the screen it sits in. The panel holds the fighter's <see cref="Pick"/> (the screen asks it for what the corner fights
    /// with); the screen hands it the fighter picked with <see cref="Set"/> and hears an adjusted one by <see cref="Adjusted"/>.
    /// </summary>
    public sealed class VersusKitPanel
    {
        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color On = CreatorWidgets.On;
        private static readonly Color Off = new Color(0, 0, 0, 0.2f);

        private readonly Strings _strings;
        private readonly VersusKits _kits;
        private readonly Button _mount;
        private readonly Label _armourTitle, _firstTitle, _secondTitle;
        private readonly VisualElement _armours, _firsts, _seconds, _editor;

        public VersusKitPanel(Strings strings, VersusKits kits)
        {
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _kits = kits ?? throw new ArgumentNullException(nameof(kits));
            Root = new VisualElement { name = "kit-panel" };
            Root.style.marginBottom = 8;

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            _mount = Small("mount", () => Ride(!Current.Mounted));
            buttons.Add(_mount);
            Root.Add(buttons);

            _armourTitle = Heading("armour-title");
            _armours = Chips("armours");
            Root.Add(_armourTitle);
            Root.Add(_armours);

            _editor = new VisualElement { name = "kit-editor" };
            _editor.style.marginTop = 4;
            _firstTitle = Heading("first-title");
            _firsts = Chips("firsts");
            _secondTitle = Heading("second-title");
            _seconds = Chips("seconds");
            _editor.Add(_firstTitle);
            _editor.Add(_firsts);
            _editor.Add(_secondTitle);
            _editor.Add(_seconds);
            // (his weapons before his armour: what he fights with is asked first, and neither is behind a button)
            Root.Insert(1, _editor);
        }

        public VisualElement Root { get; }

        /// <summary>The screen the armour picker opens over, and the sheets its pictures are in.</summary>
        public VisualElement Host;
        public PortraitSheets Portraits;

        /// <summary>The fighter as the corner now fights with him: the one handed in, with what was chosen for him.</summary>
        public FighterPick Pick { get; private set; }

        /// <summary>His weapons were changed: he is a saved fighter, for the corner to put on its side and keep in My fighters.</summary>
        public event Action<FighterPick> Adjusted;

        /// <summary>Hands the panel the fighter the corner now has (a pick of the roster or a saved one); what was chosen for the last one is let go.</summary>
        public void Set(FighterPick pick)
        {
            Pick = pick;
            Refresh();
        }

        /// <summary>Ride (true) or fight on foot (false); a fighter who cannot ride is left on foot.</summary>
        public void Ride(bool ride)
        {
            if (Pick == null) return;
            Pick = _kits.Ride(Pick, ride);
            Refresh();
        }

        /// <summary>Puts him in the armour of that name (one of his choices); false where it is not.</summary>
        public bool Wear(KitArmour armour)
        {
            if (Pick == null || armour == null) return false;
            Pick = _kits.WearArmour(Pick, armour);
            Refresh();
            return Current.Worn.Is(armour.Kind, armour.Key);
        }

        /// <summary>Arms him with a main weapon (a style of his kit) or a second one, each as he has it where null: he stands in the corner so at once. Null before there is a pick.</summary>
        public FighterPick Arm(string style, string second)
        {
            if (Pick == null) return null;
            FighterPick made = _kits.Adjust(Pick, style, second);
            Adjusted?.Invoke(made);
            return made;
        }

        /// <summary>The words in the language in force; call again when it changes.</summary>
        public void Bind() => Refresh();

        private KitLook Current => _kits.Look(Pick);

        private string T(string key) => _strings.T(key);

        private void Refresh()
        {
            if (Pick == null) return;
            KitLook view = Current;
            Root.style.display = DisplayStyle.Flex;

            // On foot or mounted: where he cannot ride the button says so and does nothing.
            _mount.SetEnabled(view.CanRide && !view.Bolted);
            if (!view.CanRide) _mount.text = T("menu.versus.footOnly");
            else if (view.Bolted) _mount.text = _strings.Name(view.Breed);
            else if (view.Mounted)
            {
                string text = Fill(T("menu.versus.mounted"), "breed", _strings.Name(view.Breed));
                if (view.Barding != null && view.Barding != "bare") text += Fill(T("menu.versus.barding"), "barding", CreatorWords.Option(_strings, view.Barding));
                _mount.text = text;
            }
            else _mount.text = T("menu.versus.onFoot");
            _mount.tooltip = !view.CanRide ? T("menu.versus.noRide") : T("menu.versus.rideTitle");
            _mount.style.backgroundColor = view.Mounted ? On : Off;
            _mount.style.color = view.Mounted ? CreatorWidgets.OnInk : Gold;

            _armourTitle.text = T("menu.versus.armour");
            _armours.Clear();
            if (view.Armours.Count > PickRule.Short)
            {
                string now = view.Worn == null ? null : view.Worn.Kind + "/" + view.Worn.Key;
                _armours.Add(PickSheet.Field("armour-pick", _strings.Name(view.Worn?.Name ?? ""), () => PickSheet.Open(Host ?? Root, _strings, T("menu.versus.armour"), _kits.ArmourPicks(view), now,
                    id => Wear(view.Armours.Find(armour => armour.Kind + "/" + armour.Key == id)), Portraits)));
            }
            else
                foreach (KitArmour option in view.Armours) // js-for-of
                {
                    KitArmour each = option;
                    _armours.Add(Chip("armour-" + each.Key, _strings.Name(each.Name), view.Worn != null && each.Is(view.Worn.Kind, view.Worn.Key), () => Wear(each)));
                }

            // (a man with one way to fight has nothing to choose)
            _firstTitle.style.display = _firsts.style.display = view.Styles.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _firstTitle.text = T("wizard.first");
            _firsts.Clear();
            foreach (KitArm weapon in view.Styles) // js-for-of
            {
                KitArm each = weapon;
                _firsts.Add(Chip("first-" + each.Key, _strings.Name(each.Name), each.Key == view.Style, () => Arm(each.Key, null)));
            }
            _secondTitle.style.display = _seconds.style.display = view.Seconds.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _secondTitle.text = T("wizard.second");
            _seconds.Clear();
            foreach (KitArm weapon in view.Seconds) // js-for-of
            {
                KitArm each = weapon;
                string name = each.Key == "none" ? T("wizard.nothing") : _strings.Name(each.Name);
                _seconds.Add(Chip("second-" + each.Key, name, each.Key == view.Second, () => Arm(null, each.Key)));
            }
        }

        private static string Fill(string template, string name, string value) => template.Replace("{" + name + "}", value);

        private static Label Heading(string name)
        {
            var label = new Label { name = name };
            label.style.color = Gold;
            label.style.fontSize = 13;
            label.style.marginTop = 4;
            return label;
        }

        private static VisualElement Chips(string name)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        private static Button Chip(string name, string text, bool chosen, Action pressed)
        {
            Button button = Small(name, pressed);
            button.text = text;
            button.style.backgroundColor = chosen ? On : Off;
            button.style.color = chosen ? CreatorWidgets.OnInk : Dim;
            return button;
        }

        private static Button Small(string name, Action pressed)
        {
            var button = new Button { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.clicked += pressed;
            button.style.backgroundColor = Off;
            button.style.color = Gold;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.style.fontSize = 13;
            button.style.paddingTop = button.style.paddingBottom = 4;
            button.style.paddingLeft = button.style.paddingRight = 10;
            button.style.marginLeft = 0;
            button.style.marginRight = 6;
            button.style.marginTop = 0;
            button.style.marginBottom = 4;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.5f);
            return button;
        }
    }
}
