using System;
using System.Collections.Generic;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A faction's units in a custom battle (custombattle.js customUnitsOf): its period armies' ranks, then its fighters, on foot and mounted.</summary>
    public sealed class CustomUnits
    {
        public readonly string Faction;
        public readonly IReadOnlyList<UnitOption> Units;

        private CustomUnits(string faction, IReadOnlyList<UnitOption> units)
        {
            Faction = faction;
            Units = units;
        }

        public static CustomUnits Of(GameContent content, string faction)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrEmpty(faction)) throw new ArgumentException("a custom side's units are of a faction (its key)");
            return new CustomUnits(faction, UnitOption.All(content, content.Custom.CustomUnitsOf(faction)));
        }
    }
}
