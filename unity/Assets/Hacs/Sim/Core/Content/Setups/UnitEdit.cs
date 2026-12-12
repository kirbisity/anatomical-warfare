// src/unitedit.js (slice B6d), line for line: the setup screen's unit editor: a man's unit key (manUnitKeyOf), the fed slider (fedRange,
// fedCalories, fedOf), a side's men with one unit edited (applyUnitEdit, editFighter), the share of women (womenOf), the kit a man wears and the
// kits a unit may be put in (kitArmourOf, armourChoices), a man's arm (armOf) and a Deadliest Warrior fighter as he goes in (boutFighter).
// UNIT_EDIT is UnitEditTables' (gen-setups.mjs). Not ported: draftCode (savedsetups.js fighterCode, the page's copy code) and soundInputs (a
// pasted code made safe), both the page's own and reached by no battle.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>An armour set: `{ kind, key }` (and `name`, `kit` in armourChoices' list).</summary>
    public sealed class ArmourSet
    {
        public string Kind, Key, Name;
        public double Kit;

        public ArmourSet(string kind, string key)
        {
            Kind = kind;
            Key = key;
        }
    }

    /// <summary>An edit of a unit: `{ fed, armour, women }`, each null where it is left out.</summary>
    public sealed class UnitEditChange
    {
        public double? Fed;
        public ArmourSet Armour;
        public double? Women;
    }

    public sealed class UnitEditor
    {
        private readonly Tables _t;
        private readonly ArmyCost _cost;
        private readonly CastMakers _cast;
        private readonly DataNode _e;
        private readonly MemoTables _memo = new MemoTables();

        public UnitEditor(Tables t, ArmyCost cost, CastMakers cast, UnitEditTables tables)
        {
            _t = t;
            _cost = cost;
            _cast = cast;
            _e = tables.Tables["UNIT_EDIT"];
        }

        private double E(string key) => _e[key].Number();

        /// <summary>:39 manUnitKeyOf(inputs): his rank's unit, else his roster key (".horse" on his horse, a robot bolted to its legs aside); null for neither.</summary>
        public string ManUnitKeyOf(BodyInputs inputs)
        {
            if (!string.IsNullOrEmpty(inputs?.RankUnit)) return inputs.RankUnit;
            if (string.IsNullOrEmpty(inputs?.RosterKey)) return null;
            return HorsesFns.IsMounted(_t, _memo, inputs) && !HorsesFns.BoltedOn(_t, _memo, inputs) ? inputs.RosterKey + ".horse" : inputs.RosterKey;
        }

        /// <summary>:46 fedRange(): the fed slider's ends as `fed` values: [starving (below 0), fat (above 1)].</summary>
        public double[] FedRange()
        {
            double span = E("fedBmi") - E("starvedBmi");
            return new[] { (E("leastBmi") - E("starvedBmi")) / span, (E("mostBmi") - E("starvedBmi")) / span };
        }

        /// <summary>:51 clampFed(fed).</summary>
        private double ClampFed(double fed)
        {
            double[] range = FedRange();
            return Js.Max(range[0], Js.Min(range[1], fed));
        }

        /// <summary>:60 fedCalories(inputs, fed): the daily calories that settle this man at the slider's `fed`, to the nearest calorieStep.</summary>
        public double FedCalories(BodyInputs inputs, double fed)
        {
            BodyInputs body = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs));
            double height = body.HeightCm / 100;
            double bmi = E("starvedBmi") + ClampFed(fed) * (E("fedBmi") - E("starvedBmi"));
            double calories = Physiology.CaloriesForWeight(_t, body, bmi * height * height, (JsObj.At(_t.Body.Frames, body.Frame) ?? _t.Body.Frames["medium"]).Lean);
            return Js.Round(calories / E("calorieStep")) * E("calorieStep");
        }

        /// <summary>:69 fedOf(inputs): where a man's calories put him on the fed slider (found by halving, 24 times).</summary>
        public double FedOf(BodyInputs inputs)
        {
            double calories = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs)).Calories ?? double.NaN;
            double[] range = FedRange();
            double low = range[0], high = range[1];
            for (int step = 0; step < 24; step += 1)
            {
                double mid = (low + high) / 2;
                if (FedCalories(inputs, mid) < calories) low = mid;
                else high = mid;
            }
            return (low + high) / 2;
        }

        /// <summary>:82 wearKit(inputs, armour): the man (changed in place) in another kit, its first design and its own headgear.</summary>
        private void WearKit(BodyInputs inputs, ArmourSet armour)
        {
            string banner = inputs.Outfit?.Banner;
            double? design = Outfits.FirstDesignOf(_t, _memo, armour.Kind, armour.Key);
            // `{ kind, design: firstDesignOf(...), ...(banner ? { banner } : {}) }` (a set of no design: `design` holds undefined).
            BodyOutfit outfit = !string.IsNullOrEmpty(banner)
                ? BodyOutfit.JsLiteral(("kind", armour.Kind), ("design", design.HasValue ? (object)design.Value : JsValue.Undefined), ("banner", banner))
                : BodyOutfit.JsLiteral(("kind", armour.Kind), ("design", design.HasValue ? (object)design.Value : JsValue.Undefined));
            inputs.Outfit = outfit;
            inputs.SetKey("outfit");
            inputs.Accessories = Outfits.DefaultHeadgear(_t, armour.Kind);
            inputs.SetKey("accessories");
        }

        /// <summary>:89 setSex(inputs, woman): a man made a woman or a man (in place); a woman's face shaved of the beard a man's kit gave it.</summary>
        private static void SetSex(BodyInputs inputs, bool woman)
        {
            if (woman == (inputs.Sex == "female")) return;
            inputs.Sex = woman ? "female" : "male";
            inputs.SetKey("sex");
            if (woman && inputs.Look != null)
            {
                inputs.Look = BodyLook.JsWith(inputs.Look, ("facialHair", "none"));
                inputs.SetKey("look");
            }
        }

        /// <summary>:97 womanRank(unitKey, at): FNV-1a over the code points of "unitKey:at" (each one's first UTF-16 unit), `>>> 0`.</summary>
        private static uint WomanRank(string unitKey, int at)
        {
            string text = unitKey + ":" + Js.NumberToString(at);
            uint hash = 0x811c9dc5;
            for (int i = 0; i < text.Length; i++)
            {
                hash = unchecked((hash ^ text[i]) * 0x01000193u);
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
            }
            return hash;
        }

        private static bool Finite(double? x) => x.HasValue && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value);

        /// <summary>
        /// :105 applyUnitEdit(men, unitKey, edit, keyOf): a side's men with one unit edited: `fed` sets his calories, `armour` puts him in that
        /// kit, `women` makes that share of the unit's men women (picked the same way each time). Every other man is the same object; the
        /// edited are new ones (the list is not changed).
        /// </summary>
        public List<BodyInputs> ApplyUnitEdit(IReadOnlyList<BodyInputs> men, string unitKey, UnitEditChange edit = null, Func<BodyInputs, string> keyOf = null)
        {
            edit ??= new UnitEditChange();
            keyOf ??= ManUnitKeyOf;
            var ours = new List<int>();
            for (int index = 0; index < men.Count; index++) if (keyOf(men[index]) == unitKey) ours.Add(index);
            OrderedSet<int> womenAt = null;
            if (Finite(edit.Women))
            {
                var queue = new List<(int Index, uint Rank)>();
                for (int at = 0; at < ours.Count; at++) queue.Add((ours[at], WomanRank(unitKey, at)));
                Js.StableSort(queue, (a, b) => (double)a.Rank - b.Rank);
                double take = Js.Round(Js.Max(0, Js.Min(1, edit.Women.Value)) * ours.Count);
                womenAt = new OrderedSet<int>();
                for (int i = 0; i < queue.Count && i < take; i++) womenAt.Add(queue[i].Index);
            }
            var edited = new OrderedSet<int>();
            for (int i = 0; i < ours.Count; i++) edited.Add(ours[i]);
            ArmourSet kit = edit.Armour != null && JsObj.At(_t.Outfits.Outfits, edit.Armour.Kind) != null ? edit.Armour : null;
            var made = new List<BodyInputs>(men.Count);
            for (int index = 0; index < men.Count; index++)
            {
                BodyInputs inputs = men[index];
                if (!edited.Contains(index))
                {
                    made.Add(inputs);
                    continue;
                }
                BodyInputs next = BodyInputsClone.Of(inputs);
                // (Sex first: a woman's body settles at other calories.)
                if (womenAt != null) SetSex(next, womenAt.Contains(index));
                if (kit != null) WearKit(next, kit);
                if (Finite(edit.Fed))
                {
                    next.Calories = FedCalories(next, edit.Fed.Value);
                    next.SetKey("calories");
                }
                made.Add(next);
            }
            return made;
        }

        /// <summary>:126 editFighter(inputs, edit): one fighter edited (a unit of him alone: a women share a switch).</summary>
        public BodyInputs EditFighter(BodyInputs inputs, UnitEditChange edit = null) => ApplyUnitEdit(new List<BodyInputs> { inputs }, "fighter", edit, _ => "fighter")[0];

        /// <summary>
        /// :143 boutFighter(inputs, { mounted, ownKit, random }): a Deadliest Warrior fighter as he goes in: in one of his kit's designs at random
        /// (his very kit where the player edited or pasted him, `ownKit`), on horseback where he asked and can, or where his legs are the machine's.
        /// </summary>
        public BodyInputs BoutFighter(BodyInputs inputs, bool mounted, bool ownKit, Rng random)
        {
            BodyInputs man = Bodies.NormaliseInputs(_t, ownKit ? BodyInputsClone.Of(inputs) : _cast.Redress(BodyInputsClone.Of(inputs), random));
            return CastMakers.Assign(man, "mounted", (mounted || HorsesFns.BoltedOn(_t, _memo, man)) && HorsesFns.CanRide(_t, _memo, man));
        }

        /// <summary>:150 womenOf(men): the share of the men who are women (0 for none).</summary>
        public static double WomenOf(IReadOnlyList<BodyInputs> men)
        {
            if (men.Count == 0) return 0;
            double women = 0;
            for (int i = 0; i < men.Count; i++) if (men[i].Sex == "female") women += 1;
            return women / men.Count;
        }

        /// <summary>:155 kitArmourOf(inputs): the armour set a man wears ({ kind, key }).</summary>
        public ArmourSet KitArmourOf(BodyInputs inputs)
        {
            string kind = JsObj.At(_t.Outfits.Outfits, inputs.Outfit?.Kind) != null ? inputs.Outfit.Kind : "boxing";
            return new ArmourSet(kind, Outfits.SetOfDesign(_t, _memo, kind, inputs.Outfit?.Design ?? 0).Key);
        }

        /// <summary>:166 armourChoices(kits, sample) with `kits` the outfit kinds his faction wears (custombattle.js kitKindsOf).</summary>
        public List<ArmourSet> ArmourChoices(IReadOnlyList<string> kits, BodyInputs sample) => ArmourChoices(set => Includes(kits, set.Kind), sample);

        /// <summary>:166 armourChoices(kits, sample) with `kits` a kit people's key (outfits.js FACTIONS).</summary>
        public List<ArmourSet> ArmourChoices(string people, BodyInputs sample) => ArmourChoices(set => set.Faction == people, sample);

        private static bool Includes(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return true;
            return false;
        }

        /// <summary>:166 armourChoices: the kits a unit may be put in, cheapest to best by what each costs this man; his own first among them if another faction's.</summary>
        private List<ArmourSet> ArmourChoices(Func<PickableSet, bool> worn, BodyInputs sample)
        {
            ArmourSet own = KitArmourOf(sample);
            PickableSet[] pickable = Outfits.PickableSets(_t, _memo);
            var sets = new List<ArmourSet>();
            bool hasOwn = false;
            for (int i = 0; i < pickable.Length; i++)
            {
                PickableSet set = pickable[i];
                if (!worn(set) || _t.Outfits.Outfits[set.Kind].Machine == true) continue;
                sets.Add(new ArmourSet(set.Kind, set.Key) { Name = set.Name });
                if (set.Kind == own.Kind && set.Key == own.Key) hasOwn = true;
            }
            if (!hasOwn) sets.Insert(0, new ArmourSet(own.Kind, own.Key) { Name = _t.Outfits.Outfits[own.Kind].Label });
            var costed = new List<ArmourSet>(sets.Count);
            for (int i = 0; i < sets.Count; i++)
            {
                BodyInputs man = BodyInputsClone.Of(sample);
                WearKit(man, sets[i]);
                costed.Add(new ArmourSet(sets[i].Kind, sets[i].Key) { Name = sets[i].Name, Kit = _cost.ManCostOf(_memo, man).Kit });
            }
            Js.StableSort(costed, (a, b) => a.Kit - b.Kit);
            return costed;
        }

        /// <summary>:183 armOf(inputs): 'bow', 'crossbow', 'gun', 'spear', 'blade' or 'glove', for his unit card's icon.</summary>
        public string ArmOf(BodyInputs inputs)
        {
            string key = inputs.Style != null && _t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec style) ? style.Weapon : null;
            WeaponSpec weapon = JsObj.At(_t.Weapons.Weapons, key);
            if (weapon == null) return "glove";
            if (weapon.Bow == true) return "bow";
            if (weapon.Ranged == true)
            {
                if (weapon.Shot?.Bolt != true) return "gun";
                return weapon.Shot.Thrown == true || weapon.Shot.Dart == true ? "spear" : "crossbow";
            }
            return !weapon.IsUndefined("pointFrom") || (weapon.Length ?? 0) >= 1.4 ? "spear" : "blade";
        }
    }
}
