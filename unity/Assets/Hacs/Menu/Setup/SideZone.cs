using System;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A side's deployment zone on a level (muster.js zoneOf): x from MinX to MaxX, z from MinZ to MaxZ (m), in the arena's own frame.</summary>
    public sealed class SideZone
    {
        public readonly double MinX, MaxX, MinZ, MaxZ;

        public SideZone(double minX, double maxX, double minZ, double maxZ)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        /// <summary>The zone of <paramref name="corner"/> in the battle card <paramref name="battle"/> (an unknown key is thrown).</summary>
        public static SideZone Of(GameContent content, string battle, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrEmpty(battle)) throw new ArgumentException("a zone is of a battle (its key)");
            return Of(content, content.Scenarios.BattleOf(battle), corner);
        }

        /// <summary>The zone of <paramref name="corner"/> on <paramref name="level"/>.</summary>
        public static SideZone Of(GameContent content, ScenarioLevel level, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (corner != "red" && corner != "blue") throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
            SetupZone zone = content.Muster.ZoneOf(level, corner);
            return new SideZone(zone.X[0], zone.X[1], zone.Z[0], zone.Z[1]);
        }
    }
}
