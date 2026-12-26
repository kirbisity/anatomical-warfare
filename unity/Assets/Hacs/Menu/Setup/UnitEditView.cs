using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>An armour a unit may be put in (unitedit.js armourChoices): the kit's kind and key (what the file keeps), its name, what it costs a man (silver oz).</summary>
    public sealed class UnitArmour
    {
        public readonly string Kind, Key, Name;
        public readonly double Cost;

        public UnitArmour(string kind, string key, string name, double cost)
        {
            Kind = kind;
            Key = key;
            Name = name;
            Cost = cost;
        }

        /// <summary>One string for a picker to hold: kind and key.</summary>
        public string Id => Kind + "/" + Key;
    }

    /// <summary>
    /// What the unit editor shows of one unit on a side (unitedit.js: fed, armour, women): how many men of it are on the field, where the slider stands now (as
    /// edited so far), the ends of the fed slider, the armours it may wear, and the share of its men who are women. Plain data.
    /// </summary>
    public sealed class UnitEditView
    {
        public string Unit;
        public int OnField;
        /// <summary>Where the unit's men stand on the fed slider (0 starved, 1 well fed; below and above are starving and fat) and the slider's ends.</summary>
        public double Fed, FedMin, FedMax;
        /// <summary>The share of the unit's men who are women (0 to 1).</summary>
        public double Women;
        /// <summary>The armour worn now (kind and key) and those it may wear, cheapest first.</summary>
        public string ArmourKind, ArmourKey;
        public IReadOnlyList<UnitArmour> Armours;
        /// <summary>The armour of an <see cref="UnitArmour.Id"/>, or null.</summary>
        public UnitArmour Armour(string id)
        {
            foreach (UnitArmour armour in Armours) if (armour.Id == id) return armour; // js-for-of
            return null;
        }
        /// <summary>Whether the player has edited the unit.</summary>
        public bool Edited;
    }
}
