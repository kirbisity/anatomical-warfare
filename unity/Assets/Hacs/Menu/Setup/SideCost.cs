using System;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>What a side's army costs (armycost.js armyCost: its men's costs summed in order), and how many men it has.</summary>
    public sealed class SideCost
    {
        public readonly string Corner;
        public readonly int Men;
        public readonly double Total;

        public SideCost(string corner, int men, double total)
        {
            Corner = corner;
            Men = men;
            Total = total;
        }

        /// <summary>The cost of <paramref name="corner"/>'s men in <paramref name="cast"/> (a battle's men as set up, or a custom battle's).</summary>
        public static SideCost Of(GameContent content, CastSides cast, string corner)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (cast == null) throw new ArgumentNullException(nameof(cast));
            if (corner != "red" && corner != "blue") throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
            return new SideCost(corner, cast[corner]?.Count ?? 0, content.SideCost(cast, corner));
        }
    }
}
