using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using static Hacs.Menu.UI.CreatorWidgets;

namespace Hacs.Menu.UI
{
    // Style, arms and gear (menu.js stepStyle, stepArms, stepGear): every style by faction, his weapons by slot with the weapon roster as a picker, his armour from
    // the whole armour roster with its slots, finishes, cloth colours and headgear.
    public sealed partial class VersusCreatorPanel
    {
        private string _styleFaction;

        // ---- style ----

        private void DrawStyle()
        {
            List<CreatorGroup> groups = _creator.StyleGroups();
            if (groups.Count == 0) return;
            if (groups.Find(g => g.Key == _styleFaction) == null)
            {
                string own = _creator.StyleFaction(_creator.Style);
                _styleFaction = groups.Find(g => g.Key == own) != null ? own : groups[0].Key;
            }
            _body.Add(Heading(_strings.T("builder.faction")));
            var words = new List<string>();
            int shown = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                words.Add(_strings.Name(groups[i].Name) + " (" + groups[i].Choices.Count.ToString(CultureInfo.InvariantCulture) + ")");
                if (groups[i].Key == _styleFaction) shown = i;
            }
            _body.Add(Drop("style-faction", words, shown, at => { _styleFaction = groups[at].Key; Draw(); }));
            VisualElement styles = Row();
            styles.style.marginTop = 8;
            foreach (CreatorChoice choice in groups[shown].Choices) // js-for-of
            {
                string key = choice.Key;
                styles.Add(Chip("style-" + key, _strings.Name(choice.Name), key == _creator.Style, () => { _creator.ChooseStyle(key); Draw(); }));
            }
            _body.Add(styles);
        }

        // ---- arms ----

        private string WeaponWord(CreatorChoice weapon) => weapon.Key == "none" ? Wiz("nothing") : _strings.Name(weapon.Name);

        private void DrawArms()
        {
            CreatorArms arms = _creator.Arms;
            bool any = false;
            if (arms.FirstStyles.Count > 1)
            {
                any = true;
                _body.Add(Heading(Wiz("first")));
                VisualElement first = Row();
                foreach (CreatorChoice style in arms.FirstStyles) // js-for-of
                {
                    string key = style.Key;
                    first.Add(Choice("first-" + key, _strings.Name(style.Name), key == arms.Style, () => _creator.SetStyle(key)));
                }
                _body.Add(first);
            }
            if (arms.FirstWeapons.Count > 1)
            {
                any = true;
                if (arms.FirstStyles.Count <= 1) _body.Add(Heading(Wiz("first")));
                _body.Add(Browse("browse-first", _strings.T("roster.weapons.browse"), () => _picker.Open(_strings.T("roster.weapons.browse"), _creator.Rosters.Weapons,
                    card => _strings.Name(card.Name) + "  ·  " + _strings.T(card.KindKey), card => arms.FirstWeapons.Contains(card.Id), arms.FirstWeapon,
                    card => { _creator.SetFirstWeapon(card.Key); Draw(); })));
            }
            if (arms.Seconds.Count > 0)
            {
                any = true;
                _body.Add(Heading(Wiz("second")));
                VisualElement second = Row();
                foreach (CreatorChoice weapon in arms.Seconds) // js-for-of
                {
                    string key = weapon.Key;
                    second.Add(Choice("second-" + key, WeaponWord(weapon), key == arms.Second, () => _creator.SetSecond(key)));
                }
                _body.Add(second);
                if (arms.Seconds.Count > 2)
                {
                    var kinds = new List<string>();
                    foreach (CreatorChoice weapon in arms.Seconds) kinds.Add(weapon.Key); // js-for-of
                    _body.Add(Browse("browse-second", _strings.T("roster.weapons.browse"), () => _picker.Open(_strings.T("roster.weapons.browse"), _creator.Rosters.Weapons,
                        card => _strings.Name(card.Name) + "  ·  " + _strings.T(card.KindKey), card => kinds.Contains(card.Id), arms.Second,
                        card => { _creator.SetSecond(card.Key); Draw(); })));
                }
            }
            if (arms.Thirds.Count > 0)
            {
                any = true;
                _body.Add(Heading(Wiz("third")));
                VisualElement third = Row();
                foreach (CreatorChoice weapon in arms.Thirds) // js-for-of
                {
                    string key = weapon.Key;
                    third.Add(Choice("third-" + key, WeaponWord(weapon), key == arms.Third, () => _creator.SetThird(key)));
                }
                _body.Add(third);
            }
            if (!any) _body.Add(Note(Wiz("weaponsNone")));
        }

        // ---- gear ----

        private string Kg(double kg) => CreatorWords.Of(_strings, "kg", "n", kg.ToString("0.0", CultureInfo.InvariantCulture));

        /// <summary>The helms (or arm guards) of other kits as one list, by tier, lightest first: the set's own, none, then each with its tier and weight (menu.js helmPicker, armPicker).</summary>
        private void AddSlot(string name, string heading, string own, string none, List<CreatorGroup> tiers, string now, Action<string> set)
        {
            _body.Add(Heading(heading));
            var words = new List<string> { own, none };
            var keys = new List<string> { "own", "none" };
            foreach (CreatorGroup tier in tiers) // js-for-of
                foreach (CreatorChoice choice in tier.Choices) // js-for-of
                {
                    words.Add(_strings.T("builder.tier." + tier.Key) + " · " + _strings.Name(choice.Name) + " (" + Kg(choice.Kg) + ")");
                    keys.Add(choice.Key);
                }
            int at = keys.IndexOf(now);
            _body.Add(Drop(name, words, at < 0 ? 0 : at, picked => { set(keys[picked]); Draw(); }));
        }

        private void DrawGear()
        {
            CreatorGear gear = _creator.Gear;
            var worn = new Label(Wiz("wearing") + ": " + _strings.Name(gear.SetName)) { name = "gear-worn" };
            worn.style.color = Gold;
            worn.style.fontSize = 16;
            worn.style.marginBottom = 4;
            _body.Add(worn);
            AddSlot("gear-helm", Wiz("helmet"), Wiz("helmet.own"), Wiz("helmet.none"), gear.Helms, gear.Helm, _creator.SetHelm);
            if (gear.ArmSlotOpen) AddSlot("gear-arms", Wiz("arms"), Wiz("arms.own"), Wiz("arms.none"), gear.ArmGuards, gear.Arms, _creator.SetArmGuard);

            // The sets themselves are picked on the armour roster, its filters by tier and people.
            _body.Add(Browse("browse-armour", _strings.T("roster.armour.browse"), () => _picker.Open(_strings.T("roster.armour.browse"), _creator.Rosters.Armour,
                card => _strings.Name(card.Name) + "  ·  " + _strings.T(card.TierKey) + (card.ShortWeightText != null ? "  ·  " + card.ShortWeightText : ""), card => true,
                null, card => { _creator.WearSet(card.Kind, card.Key); Draw(); })));

            // The finishes, the clothes' colours and the headgear: folded away under one line, so the step is the set, its slots and the roster.
            var more = new Foldout { name = "gear-more", text = Wiz("gearMore"), value = _gearMoreOpen };
            more.RegisterValueChangedCallback(e => { if (e.target == more) _gearMoreOpen = e.newValue; });
            if (gear.Finishes.Count > 1)
            {
                more.Add(Heading(Wiz("finish")));
                VisualElement finishes = Row();
                foreach (CreatorChoice finish in gear.Finishes) // js-for-of
                {
                    string key = finish.Key;
                    finishes.Add(Choice("finish-" + key, _strings.Name(finish.Name), key == gear.Finish, () => _creator.SetFinish(key)));
                }
                more.Add(finishes);
            }
            AddMetal(more, "steel", Wiz("steel"), gear.Steels, gear.Steel);
            AddMetal(more, "decor", Wiz("decoration"), gear.Decors, gear.Decor);
            if (gear.Cloth)
            {
                more.Add(Heading(Wiz("top")));
                more.Add(ClothPicker("top", gear.Top));
                more.Add(Heading(Wiz("legs")));
                more.Add(ClothPicker("bottom", gear.Bottom));
            }
            more.Add(Heading(Wiz("head")));
            VisualElement heads = Row();
            foreach (CreatorChoice item in gear.Headgears) // js-for-of
            {
                string key = item.Key;
                heads.Add(Choice("head-" + key, key == "none" ? Wiz("nothing") : _strings.Name(item.Name), key == gear.Headgear, () => _creator.SetHeadgear(key)));
            }
            more.Add(heads);
            _body.Add(more);
        }

        private void AddMetal(VisualElement into, string field, string heading, List<CreatorChoice> choices, string now)
        {
            if (choices.Count < 2) return;
            into.Add(Heading(heading));
            VisualElement row = Row();
            foreach (CreatorChoice choice in choices) // js-for-of
            {
                string key = choice.Key;
                row.Add(Choice(field + "-" + key, _strings.Name(choice.Name), key == now, () => _creator.SetMetal(field, key)));
            }
            into.Add(row);
        }

        /// <summary>The colour of the clothes under the kit: its own (a hollow swatch), or one of the cloth colours (menu.js clothPicker).</summary>
        private VisualElement ClothPicker(string part, string now)
        {
            VisualElement row = Row();
            row.Add(Swatch("cloth-" + part + "-own", null, Opt("kit's own"), now == null, () => { _creator.SetCloth(part, FighterCreator.OwnCloth); Draw(); }));
            foreach (CreatorChoice colour in _creator.ClothColours()) // js-for-of
            {
                string hex = colour.Key;
                row.Add(Swatch("cloth-" + part + "-" + colour.Name, hex, Opt(colour.Name), hex == now, () => { _creator.SetCloth(part, hex); Draw(); }));
            }
            return row;
        }
    }
}
