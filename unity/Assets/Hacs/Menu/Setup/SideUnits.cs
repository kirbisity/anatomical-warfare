using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A side's units on a level (muster.js unitsOf: each kind of man its armies have), as the battle setup's unit strip lists them.</summary>
    public sealed class SideUnits
    {
        public readonly string Battle, Corner;
        public readonly IReadOnlyList<UnitOption> Units;

        private SideUnits(string battle, string corner, IReadOnlyList<UnitOption> units)
        {
            Battle = battle;
            Corner = corner;
            Units = units;
        }

        /// <summary>The units of <paramref name="corner"/> ("red" or "blue") in the battle card <paramref name="battle"/> (an unknown key is thrown).</summary>
        public static SideUnits Of(GameContent content, string battle, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrEmpty(battle)) throw new ArgumentException("a side's units are of a battle (its key)");
            return Of(content, content.Scenarios.BattleOf(battle), corner);
        }

        /// <summary>The units of <paramref name="corner"/> on <paramref name="level"/>.</summary>
        public static SideUnits Of(GameContent content, ScenarioLevel level, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (corner != "red" && corner != "blue") throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
            return new SideUnits(level.Key, corner, UnitOption.All(content, content.Muster.UnitsOf(level, corner)));
        }
    }
}
