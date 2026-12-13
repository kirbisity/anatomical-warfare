// src/armourroster.js (lane E-MODES): every set the builders offer (outfits.js pickableSets), each with its card (setCard), its people and
// period, its tier, and its price in silver (PPP, armycost.js armourCost).
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>An armour roster entry (armourroster.js armourRoster's).</summary>
    public sealed class ArmourEntry
    {
        /// <summary>'kind/key'.</summary>
        public string Id, Kind, Key, Name;
        /// <summary>Its description: `{ en, zh }` (an OutfitBlurb) or a string.</summary>
        public JsValue Blurb;
        public string Faction, Era, Tier, Movement, Face;
        public double Kg, HelmetKg;
        public OutfitGuard Torso, Head, Arm;
        /// <summary>Silver oz, PPP.</summary>
        public double Price;
        public KitCard Card;
    }

    public sealed partial class Rosters
    {
        private List<ArmourEntry> _armour;

        /// <summary>armourroster.js:15 armourMailTrunk(kind, design): whether a kit's torso is mail on the outside (its armour kind's outermost trunk piece is woven rings).</summary>
        private bool ArmourMailTrunk(string kind, double? design)
        {
            OutfitSpec spec = T.Outfits.Outfits[kind];
            OutfitDesign look = spec != null && design.HasValue ? JsObj.At(spec.Designs, design.Value) : null;
            DataNode armour = T.LeafBody.ArmorKinds.Kind(look?.Armor?.Kind);
            DataNode trunk = armour != null && armour.Has("trunk") ? armour["trunk"] : null;
            if (trunk == null || !trunk.IsArray) return false;
            DataNode outer = trunk.Items.Count > 0 && trunk.Items[0].IsArray ? trunk.Items[trunk.Items.Count - 1] : trunk;
            DataNode fourth = outer.IsArray && outer.Items.Count > 3 ? outer.Items[3] : null;
            return fourth != null && fourth.IsObject && fourth.Has("mail") && fourth["mail"].IsBool && fourth["mail"].Bool();
        }

        /// <summary>armourroster.js:24 setTier(kind, key, card): outfits.js armourTier of the card's trunk guard (a bare trunk under armoured arms: the arms' tier).</summary>
        public string SetTier(string kind, string key, KitCard card = null)
        {
            card ??= Outfits.SetCard(T, Memo, kind, key);
            OutfitSpec spec = Outfits.SetSpec(T, Memo, kind, key);
            // (`protection.regions?.torso?.deflects ?? protection.deflects ?? spec.deflects`: the protection holds no `deflects` of its own.)
            OutfitGuard torso = spec.Protection?.Regions != null ? JsObj.At(spec.Protection.Regions, "torso") : null;
            bool deflects = (torso?.Deflects ?? spec.Deflects) == true;
            double? design = Outfits.FirstDesignOf(T, Memo, kind, key);
            string trunk = Outfits.ArmourTier(OutfitGuard.JsWith(card.Torso, ("deflects", deflects)), ArmourMailTrunk(kind, design) ? "mail" : null);
            return trunk == "none" ? Outfits.ArmPieceOf(T, Memo, kind, design ?? double.NaN).Tier : trunk;
        }

        /// <summary>armourroster.js:36 armourPricedOn(kind, key): the builder's default man in the set's first design.</summary>
        private BodyInputs ArmourPricedOn(string kind, string key) =>
            BodyInputs.JsWith(Preset("contender"), ("outfit", OutfitLiteral(kind, Outfits.FirstDesignOf(T, Memo, kind, key))));

        /// <summary>armourroster.js:43 armourRoster(): every set in pickableSets order, each priced on the default man in it.</summary>
        public IReadOnlyList<ArmourEntry> Armour()
        {
            if (_armour != null) return _armour;
            var entries = new List<ArmourEntry>();
            PickableSet[] sets = Outfits.PickableSets(T, Memo);
            for (int i = 0; i < sets.Length; i++)
            {
                string kind = sets[i].Kind, key = sets[i].Key;
                KitCard card = Outfits.SetCard(T, Memo, kind, key);
                BodyInputs inputs = ArmourPricedOn(kind, key);
                entries.Add(new ArmourEntry
                {
                    Id = kind + "/" + key, Kind = kind, Key = key, Name = card.Name, Blurb = card.Blurb, Faction = sets[i].Faction, Era = Cost.EraOf(Memo, inputs),
                    Tier = SetTier(kind, key, card), Kg = card.Kg, Movement = card.Movement, Torso = card.Torso, Head = card.Head, Arm = card.Arm, Face = card.Face,
                    HelmetKg = card.HelmetKg, Price = Cost.ArmourCost(Memo, inputs), Card = card,
                });
            }
            _armour = entries;
            return _armour;
        }

        /// <summary>armourroster.js:56 priceText(oz): a price as the roster shows it: tenths under ten, whole ounces above.</summary>
        public static string PriceText(double oz) => oz < 10 ? Js.ToFixed(oz, 1) : Js.NumberToString(Js.Round(oz));
    }
}
