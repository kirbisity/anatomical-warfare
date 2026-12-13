using System;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// What one Deadliest Warrior corner's fighter brings (menu.js versus, the buttons under his name): ride or fight on foot (offered where he can ride), his
    /// armour (a row of chips of what his people wear), and Adjust, a small editor of his main and second weapon that keeps him in My fighters and puts him on
    /// this side. Built in code like the screen it sits in. The panel holds the fighter's <see cref="Pick"/> (the screen asks it for what the corner fights
    /// with); the screen hands it the fighter picked with <see cref="Set"/> and hears an adjusted one by <see cref="Adjusted"/>.
    /// </summary>
    public sealed class VersusKitPanel
    {
        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color On = new Color(0.93f, 0.86f, 0.7f, 0.25f);
        private static readonly Color Off = new Color(0, 0, 0, 0.2f);

        private readonly Strings _strings;
        private readonly VersusKits _kits;
        private readonly Button _mount, _adjust, _use;
        private readonly Label _armourTitle, _firstTitle, _secondTitle;
        private readonly VisualElement _armours, _firsts, _seconds, _editor;
        private string _style, _second;
        private bool _editing;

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
            _adjust = Small("adjust", () => { _editing = !_editing; Refresh(); });
            buttons.Add(_mount);
            buttons.Add(_adjust);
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
            _use = Small("use-adjusted", () => UseAdjusted());
            _editor.Add(_firstTitle);
            _editor.Add(_firsts);
            _editor.Add(_secondTitle);
            _editor.Add(_seconds);
            _editor.Add(_use);
            Root.Add(_editor);
        }

        public VisualElement Root { get; }

        /// <summary>The fighter as the corner now fights with him: the one handed in, with what was chosen for him.</summary>
        public FighterPick Pick { get; private set; }

        /// <summary>An adjusted fighter was made (Use this fighter): he is a saved fighter, for the corner to put on its side and keep in My fighters.</summary>
        public event Action<FighterPick> Adjusted;

        /// <summary>Hands the panel the fighter the corner now has (a pick of the roster or a saved one); what was chosen for the last one is let go.</summary>
        public void Set(FighterPick pick)
        {
            Pick = pick;
            _style = _second = null;
            _editing = false;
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
        public bool Wear(ArmourOption armour)
        {
            if (Pick == null || armour == null) return false;
            Pick = _kits.Wear(Pick, armour);
            _style = _second = null; // (his weapons are his kit's)
            Refresh();
            return Current.Worn.Is(armour.Kind, armour.Key);
        }

        /// <summary>The adjusted fighter made of the weapons picked in the editor (what Use this fighter does); null before there is a pick.</summary>
        public FighterPick UseAdjusted()
        {
            if (Pick == null) return null;
            FighterPick made = _kits.Adjust(Pick, _style, _second);
            Adjusted?.Invoke(made);
            return made;
        }

        /// <summary>The words in the language in force; call again when it changes.</summary>
        public void Bind() => Refresh();

        private FighterKitView Current => _kits.View(Pick);

        private string T(string key) => _strings.T(key);

        private void Refresh()
        {
            if (Pick == null) return;
            FighterKitView view = Current;
            Root.style.display = DisplayStyle.Flex;

            // On foot or mounted: where he cannot ride the button says so and does nothing.
            _mount.SetEnabled(view.CanRide && !view.Bolted);
            if (!view.CanRide) _mount.text = T("menu.versus.footOnly");
            else if (view.Bolted) _mount.text = _strings.Name(view.Breed);
            else if (view.Mounted)
            {
                string text = Fill(T("menu.versus.mounted"), "breed", _strings.Name(view.Breed));
                if (view.Barding != null && view.Barding != "bare") text += Fill(T("menu.versus.barding"), "barding", _strings.Name(view.Barding));
                _mount.text = text;
            }
            else _mount.text = T("menu.versus.onFoot");
            _mount.tooltip = !view.CanRide ? T("menu.versus.noRide") : T("menu.versus.rideTitle");
            _mount.style.backgroundColor = view.Mounted ? On : Off;

            _adjust.text = T("menu.versus.edit");
            _adjust.tooltip = T("menu.versus.editTitle");
            _adjust.style.backgroundColor = _editing ? On : Off;

            _armourTitle.text = T("menu.versus.armour");
            _armours.Clear();
            foreach (ArmourOption option in view.Armours) // js-for-of
            {
                ArmourOption each = option;
                _armours.Add(Chip("armour-" + each.Key, _strings.Name(each.Name), each.Is(view.Worn.Kind, view.Worn.Key), () => Wear(each)));
            }

            _editor.style.display = _editing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_editing) return;
            _style ??= view.Style;
            _second ??= view.Second;
            _firstTitle.text = T("wizard.first");
            _firsts.Clear();
            foreach (KitWeapon weapon in view.Styles) // js-for-of
            {
                KitWeapon each = weapon;
                _firsts.Add(Chip("first-" + each.Key, _strings.Name(each.Name), each.Key == _style, () => { _style = each.Key; Refresh(); }));
            }
            _secondTitle.style.display = _seconds.style.display = view.Seconds.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _secondTitle.text = T("wizard.second");
            _seconds.Clear();
            foreach (KitWeapon weapon in view.Seconds) // js-for-of
            {
                KitWeapon each = weapon;
                string name = each.Key == "none" ? T("wizard.nothing") : _strings.Name(each.Name);
                _seconds.Add(Chip("second-" + each.Key, name, each.Key == _second, () => { _second = each.Key; Refresh(); }));
            }
            _use.text = T("menu.versus.use");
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
            button.style.color = chosen ? Gold : Dim;
            return button;
        }

        private static Button Small(string name, Action pressed)
        {
            var button = new Button { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.clicked += pressed;
            button.style.backgroundColor = Off;
            button.style.color = Gold;
            button.style.fontSize = 12;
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
