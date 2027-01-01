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
        // ---- style ----

        private void DrawStyle()
        {
            PickList styles = _creator.StylePicks();
            _body.Add(new PickView(_strings, styles, _creator.Style, key => { _creator.ChooseStyle(key); Draw(); }, null, null, true));
        }

        // ---- arms ----

        private static List<string> Keys(List<CreatorChoice> choices) => choices.ConvertAll(choice => choice.Key);

        /// <summary>The weapons a slot may hold: a few as buttons side by side, more behind the two-step picker (class, then weapon).</summary>
        private void AddWeapons(string name, List<string> offered, bool none, string now, Action<string> set)
        {
            PickList list = _creator.WeaponPicks(offered);
            string Word(string key) => key == "none" ? Wiz("nothing") : list.Entry(key)?.Name(_strings) ?? key;
            if (offered.Count > PickRule.Short)
            {
                _body.Add(PickField(name, _strings.T("roster.weapons.browse"), Word(now), list, now, set, none ? new[] { ("none", Wiz("nothing")) } : null));
                return;
            }
            VisualElement row = Row();
            foreach (string each in offered) // js-for-of
            {
                string key = each;
                row.Add(Choice(name + "-" + key, Word(key), key == now, () => set(key)));
            }
            _body.Add(row);
        }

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
                AddWeapons("first-weapon", arms.FirstWeapons, false, arms.FirstWeapon, key => _creator.SetFirstWeapon(key));
            }
            if (arms.Seconds.Count > 0)
            {
                any = true;
                _body.Add(Heading(Wiz("second")));
                AddWeapons("second", Keys(arms.Seconds), true, arms.Second, key => _creator.SetSecond(key));
            }
            if (arms.Thirds.Count > 0)
            {
                any = true;
                _body.Add(Heading(Wiz("third")));
                AddWeapons("third", Keys(arms.Thirds), true, arms.Third, key => _creator.SetThird(key));
            }
            if (!any) _body.Add(Note(Wiz("weaponsNone")));
        }

        // ---- gear ----

        private string Kg(double kg) => CreatorWords.Of(_strings, "kg", "n", kg.ToString("0.0", CultureInfo.InvariantCulture));

        /// <summary>The helms (or arm guards) of other kits: the set's own, none, then every people's (menu.js helmPicker, armPicker).</summary>
        private void AddSlot(string name, string heading, string own, string none, PickList list, string now, Action<string> set)
        {
            _body.Add(Heading(heading));
            PickEntry worn = list.Entry(now);
            string word = now == "own" ? own : now == "none" ? none : worn == null ? now : worn.Name(_strings) + "  ·  " + worn.Detail(_strings);
            _body.Add(PickField(name, heading, word, list, now, set, new[] { ("own", own), ("none", none) }));
        }

        private void DrawGear()
        {
            CreatorGear gear = _creator.Gear;
            // The set, from the armour roster.
            _body.Add(Heading(_strings.T("menu.versus.armour")));
            _body.Add(PickField("browse-armour", _strings.T("roster.armour.browse"), _strings.Name(gear.SetName), _creator.ArmourPicks(), gear.Kind + "/" + gear.Set, id =>
            {
                int cut = id.IndexOf('/');
                _creator.WearSet(id.Substring(0, cut), id.Substring(cut + 1));
            }));
            AddSlot("gear-helm", Wiz("helmet"), Wiz("helmet.own"), Wiz("helmet.none"), _creator.HelmPicks(), gear.Helm, _creator.SetHelm);
            if (gear.ArmSlotOpen) AddSlot("gear-arms", Wiz("arms"), Wiz("arms.own"), Wiz("arms.none"), _creator.ArmGuardPicks(), gear.Arms, _creator.SetArmGuard);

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
