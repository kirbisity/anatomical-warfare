// src/armycost.js (slice C9m): what a man cost to put in the field, the part createWorld reaches (sidegeneral.js defaultGeneralIndex reads
// kitLevel) and its source tests read: eraOf (:170), buyingPower (:178), weaponKind (:183), armourPrice (:197), weaponsPrice (:212), horsePrice
// (:223), manCost (:239), kitLevel (:256), armyCost (:268); and factions.js polityKey (:362) and pricesOfPeople (:438), which eraOf reads.
// Line for line, in the source's order of calls; the prices are ArmyCostTables (gen-armycost.mjs). HACS's content: the engine takes the measure
// as WorldOptions.KitLevel (Engine/WorldOptions.cs), never naming this class.
// The memos: every outfits.js and horses.js call here takes the memos it is handed, which are the world's (WorldOptions.Memo) when createWorld
// asks: the source's module-wide memos are its process's, so its kitLevel warms outfitOf's set specs for the world being made, as this does.
// Not ported: armourCost and weaponCost (the armour and weapon rosters' prices) and noBetterKit; nothing the engine runs reads them.
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>manCost's result: `{ kit, food, wage, total, nominal }` (silver ounces, PPP; `nominal` in his own period's ounces).</summary>
    public sealed class ManCost
    {
        public readonly double Kit;
        public readonly double Food;
        public readonly double Wage;
        public readonly double Total;
        public readonly double Nominal;

        public ManCost(double kit, double food, double wage, double total, double nominal)
        {
            Kit = kit;
            Food = food;
            Wage = wage;
            Total = total;
            Nominal = nominal;
        }
    }

    /// <summary>armycost.js over one run's tables: the engine's (outfits, weapons, styles, horses) and the prices (ArmyCostTables).</summary>
    public sealed class ArmyCost
    {
        private readonly Tables _t;
        private readonly ArmyCostTables _p;

        public ArmyCost(Tables t, ArmyCostTables prices)
        {
            _t = t;
            _p = prices;
        }

        /// <summary>The prices this reads.</summary>
        public ArmyCostTables Prices => _p;

        // ---- factions.js -------------------------------------------------------------------------------------------------------------------

        /// <summary>polityKey(key) (factions.js:362): the faction a key names, itself or what an old key stands for now; null for neither.</summary>
        public string PolityKey(string key)
        {
            if (key != null && _p.PolityPrices.ContainsKey(key)) return key;
            return At(_p.FactionAliases, key);
        }

        /// <summary>pricesOfPeople(people) (factions.js:438): `POLITIES[polityKey(people)]?.prices ?? null`.</summary>
        public string PricesOfPeople(string people)
        {
            string polity = PolityKey(people);
            return polity != null && _p.PolityPrices.TryGetValue(polity, out string prices) ? prices : null;
        }

        // ---- armycost.js -------------------------------------------------------------------------------------------------------------------

        /// <summary>eraOf(inputs) (:170): his kit's period if it is of another than his faction's (KIT_ERA), else his faction's, else 'medieval'.</summary>
        public string EraOf(MemoTables memo, BodyInputs inputs)
        {
            string kit = At(_p.KitEra, inputs.Outfit?.Kind);
            if (kit != null) return kit;
            return PricesOfPeople(Outfits.FactionOf(_t, memo, inputs)) ?? "medieval";
        }

        /// <summary>buyingPower(inputs) (:178): ARMY_COST.pppGrain over his period's grain price.</summary>
        public double BuyingPower(MemoTables memo, BodyInputs inputs) => _p.ArmyCost.PppGrain / _p.EraPrices[EraOf(memo, inputs)].Grain;

        /// <summary>weaponKind(key) (:183): 'bow', 'crossbow', 'gun', 'blade' or 'haft' for a weapon's price; null for no weapon.</summary>
        public string WeaponKind(string key)
        {
            WeaponSpec weapon = JsObj.At(_t.Weapons.Weapons, key);
            if (weapon == null) return null;
            if (weapon.Bow == true) return "bow";
            if (weapon.Ranged == true)
            {
                if (weapon.Shot?.Bolt != true) return "gun";
                return weapon.Shot.Thrown == true || weapon.Shot.Dart == true ? "haft" : "crossbow";
            }
            // (A sword has a guard or a curve to its edge; a glaive-like polearm whose edge leads is as much steel as a sword.)
            return weapon.CrossGuard != null || Truthy(weapon.Curve) || weapon.EdgeLeads == true || Truthy(weapon.Ricasso) ? "blade" : "haft";
        }

        /// <summary>armourPrice's `priced(share, of)`: by the kilo at a kit's own grade (cloth under CLOTH_CUT of a cut, else metal at METAL_GRADE).</summary>
        private double Priced(double share, OutfitSpec of, EraPricesEntry prices)
        {
            // (`of.protection?.cut ?? 0`.)
            OutfitProtection protection = of.Protection;
            double cut = protection != null && !protection.IsUndefined("cut") ? protection.Cut : 0;
            return share * _p.ArmyCost.KitBodyKg * (cut < _p.ClothCut ? prices.Cloth : prices.Metal * (At(_p.MetalGrade, of.Metal) ?? 1));
        }

        /// <summary>armourPrice(inputs, prices) (:197): his kit's armour by the kilo at its grade, the arm slot's piece at its own, and any layer under it.</summary>
        private double ArmourPrice(MemoTables memo, BodyInputs inputs, EraPricesEntry prices)
        {
            OutfitSpec spec = Outfits.OutfitOf(_t, memo, inputs).Spec;
            // The arm slot (outfits.js armSlotPieces): another kit's arm guard priced at its own kit's grade, in place of this one's.
            ArmSlotPieces arms = Outfits.ArmSlotPiecesOf(_t, memo, inputs);
            double swapped = arms != null ? Priced(arms.Worn.ExtraMass, arms.Worn.Spec ?? spec, prices) - Priced(arms.Own.ExtraMass, spec, prices) : 0;
            double own = Priced(spec.ExtraMass ?? 0, spec, prices) + swapped;
            UnderArmourSpec under = JsObj.At(_t.Outfits.UnderArmour, inputs.Outfit?.Under ?? spec.Under);
            return Js.Max(0, own) + (under != null ? under.ExtraMass * _p.ArmyCost.KitBodyKg * prices.Metal : 0);
        }

        /// <summary>weaponsPrice(inputs, prices) (:212): his style's arm, the one in his other hand or his shield, his kit's sidearm, a pistol at his belt.</summary>
        private double WeaponsPrice(MemoTables memo, BodyInputs inputs, EraPricesEntry prices)
        {
            // (`STYLES[inputs.style] ?? {}`: no style holds no weapon and no shield.)
            StyleSpec style = Arms.StyleOf(_t, inputs.Style);
            OutfitSpec spec = Outfits.OutfitOf(_t, memo, inputs).Spec;
            var arms = new List<string>(3);
            string[] carried = { style?.Weapon, style?.OffWeapon, spec.Sidearm };
            for (int i = 0; i < carried.Length; i++)
            {
                string kind = WeaponKind(carried[i]);
                if (kind != null) arms.Add(kind);
            }
            double shield = JsObj.Truthy(style?.Shield) ? Price(prices.Weapons, "shield") : 0;
            // A pistol at the belt (his own, `inputs.pistol`, else his kit's: a kit has no `pistol`, so undefined), at its period's price
            // (`pistol`; else a gun's). (Only a weapon key finds a weapon: null or undefined finds none.)
            string belt = inputs.Pistol.Kind == JsKind.String ? inputs.Pistol.Text : null;
            double pistol = JsObj.At(_t.Weapons.Weapons, belt)?.Belt == true ? (At(prices.Weapons, "pistol") ?? Price(prices.Weapons, "gun")) : 0;
            double sum = 0;
            for (int i = 0; i < arms.Count; i++) sum = sum + Price(prices.Weapons, arms[i]);
            return sum + shield + pistol;
        }

        /// <summary>horsePrice(inputs, prices) (:223): his horse by its breed's worth and its armour, if he rides (a machine's mount is the machine's).</summary>
        private double HorsePrice(MemoTables memo, BodyInputs inputs, EraPricesEntry prices)
        {
            OutfitSpec spec = Outfits.OutfitOf(_t, memo, inputs).Spec;
            if (!HorsesFns.IsMounted(_t, memo, inputs) || spec.Machine == true) return 0;
            BardingKit bard = JsObj.At(_t.Horses.Barding, spec.Barding);
            double bardPrice = bard != null && Truthy(bard.Mass) ? bard.Mass * prices.Metal * (spec.Barding == "plate" ? Price(_p.MetalGrade, "hardenedSteel") : 1) : 0;
            return prices.Horse * (At(_p.BreedWorth, HorsesFns.BreedKeyOf(_t, memo, inputs)) ?? 1) + bardPrice;
        }

        /// <summary>
        /// manCost(raw) (:239): what a man cost to field for a campaign season, in silver ounces at purchasing-power parity: his kit (armour,
        /// weapons, horse), his food and his horse's fodder delivered, his wage by his training and standing, their total, and the nominal total.
        /// </summary>
        public ManCost ManCostOf(MemoTables memo, BodyInputs raw)
        {
            BodyInputs inputs = Bodies.NormaliseInputs(_t, raw);
            EraPricesEntry prices = _p.EraPrices[EraOf(memo, inputs)];
            OutfitWorn worn = Outfits.OutfitOf(_t, memo, inputs);
            OutfitSpec spec = worn.Spec;
            string kind = worn.Kind;
            double days = _p.ArmyCost.Days;
            double? machine = At(_p.MachineKits, kind);
            double kit = (machine ?? 0) + prices.Clothes + ArmourPrice(memo, inputs, prices) + WeaponsPrice(memo, inputs, prices) + HorsePrice(memo, inputs, prices);
            double fodder = HorsesFns.IsMounted(_t, memo, inputs) && spec.Machine != true ? _p.ArmyCost.FodderKcal * _p.ArmyCost.FodderPrice : 0;
            double eats = spec.Machine == true ? 0 : inputs.Calories ?? double.NaN;
            double food = ((eats * prices.Ration + fodder) / 1000) * prices.Grain * _p.ArmyCost.Haul * days;
            double daily = spec.Machine == true ? 0 : prices.Wage * JsMath.Pow(2, ((inputs.Skill ?? double.NaN) - _p.ArmyCost.WageSkill) / prices.Doubling) * (At(_p.Status, kind) ?? 1);
            double wage = daily * days;
            double nominal = kit + food + wage;
            double ppp = BuyingPower(memo, inputs);
            return new ManCost(kit * ppp, food * ppp, wage * ppp, nominal * ppp, nominal);
        }

        /// <summary>
        /// armourCost(raw) (:275, lane E-MODES): what his armour cost (silver ounces, PPP): a machine's kit, else his outfit's armour by the kilo
        /// at its grade (armourPrice), at his period's buying power. The armour roster's price (armourroster.js).
        /// </summary>
        public double ArmourCost(MemoTables memo, BodyInputs raw)
        {
            BodyInputs inputs = Bodies.NormaliseInputs(_t, raw);
            string kind = Outfits.OutfitOf(_t, memo, inputs).Kind;
            return ((At(_p.MachineKits, kind) ?? 0) + ArmourPrice(memo, inputs, _p.EraPrices[EraOf(memo, inputs)])) * BuyingPower(memo, inputs);
        }

        /// <summary>
        /// weaponCost(key, raw) (:286, lane E-MODES): what a weapon cost (silver ounces, PPP): its kind's price (weaponKind; 'shield' for a shield)
        /// in the price table of the man who carries it (his period), at that period's buying power. The weapon roster's price (weaponroster.js).
        /// </summary>
        public double WeaponCost(MemoTables memo, string key, BodyInputs raw)
        {
            BodyInputs inputs = Bodies.NormaliseInputs(_t, raw);
            string kind = key == "shield" ? "shield" : WeaponKind(key);
            return (At(_p.EraPrices[EraOf(memo, inputs)].Weapons, kind) ?? 0) * BuyingPower(memo, inputs);
        }

        /// <summary>kitLevel(inputs) (:256): what his kit cost (manCost's `kit`): one measure for every man.</summary>
        public double KitLevel(MemoTables memo, BodyInputs inputs) => ManCostOf(memo, inputs).Kit;

        /// <summary>noBetterKit(inputs, than) (:262, slice B5s): whether `inputs` are no better equipped (kitLevel) than `than`'s, within KIT_LEVEL_SLACK.</summary>
        public bool NoBetterKit(MemoTables memo, BodyInputs inputs, BodyInputs than) => KitLevel(memo, inputs) <= KitLevel(memo, than) * (1 + _p.KitLevelSlack);

        /// <summary>armyCost(cast) (:268): its men's manCost totals, summed in the cast's order.</summary>
        public double ArmyCostOf(MemoTables memo, IReadOnlyList<BodyInputs> cast)
        {
            double sum = 0;
            for (int i = 0; i < cast.Count; i++) sum = sum + ManCostOf(memo, cast[i]).Total;
            return sum;
        }

        // ---- lookups -----------------------------------------------------------------------------------------------------------------------

        /// <summary>`map[key]` of a table of numbers: null where it has none (JS undefined), as `?? x` reads it.</summary>
        private static double? At(OrderedMap<string, double> map, string key) => key != null && map.TryGetValue(key, out double value) ? value : (double?)null;

        private static string At(OrderedMap<string, string> map, string key) => key != null && map.TryGetValue(key, out string value) ? value : null;

        /// <summary>`map[key]` read as a number in a sum: NaN where it has none (`x + undefined`).</summary>
        private static double Price(OrderedMap<string, double> map, string key) => At(map, key) ?? double.NaN;

        /// <summary>JS truthiness of a number that may be undefined (null).</summary>
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);
    }
}
