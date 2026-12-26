using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// One unit a side may field (muster.js unitsOf; custombattle.js customUnitsOf), as a setup screen lists it: the key it is told by, its name
    /// and what one man of it costs. Plain data: no Unity type, no sim object.
    /// </summary>
    public sealed class UnitOption
    {
        public readonly string Key, Name, PortraitKey;
        public readonly double Cost;
        public readonly bool Mounted, Shoots;

        public UnitOption(string key, string name, double cost, bool mounted, bool shoots, string portraitKey = null)
        {
            PortraitKey = portraitKey;
            Key = key;
            Name = name;
            Cost = cost;
            Mounted = mounted;
            Shoots = shoots;
        }

        // The unit's pre-drawn portrait (musterpanel.js portraitKeyOf): a named fighter's key, else its rank's "rank:army/rank".
        internal static string PortraitOf(SetupUnit unit) =>
            unit.Warrior ?? (!string.IsNullOrEmpty(unit.Army) && !string.IsNullOrEmpty(unit.Rank) ? "rank:" + unit.Army + "/" + unit.Rank : null);

        /// <summary>The units of <paramref name="units"/>, in order, each priced by the content.</summary>
        internal static List<UnitOption> All(GameContent content, IReadOnlyList<SetupUnit> units)
        {
            var list = new List<UnitOption>();
            for (int i = 0; i < units.Count; i++)
                list.Add(new UnitOption(units[i].Id, units[i].Label, content.UnitCost(units[i]), units[i].Mounted, units[i].Shoots, PortraitOf(units[i])));
            return list;
        }
    }
}
