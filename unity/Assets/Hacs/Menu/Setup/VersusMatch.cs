using System;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// What choosing a Deadliest Warrior match asks of the content, for the versus screen: each fighter's rating and cost (shown on his corner) and the
    /// Random fight (randomfight.js): two fighters of about the same cost and period, drawn by weight, the same two for the same seed, and the request that
    /// starts their bout at once. Plain data; the screen names no sim type.
    /// </summary>
    public sealed class VersusMatch
    {
        private readonly GameContent _content;
        private readonly VersusFighters _fighters;

        public VersusMatch(GameContent content, VersusFighters fighters)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
        }

        /// <summary>The fighter's fighting rating (Maximus is 100), or 0 where his type was never rated.</summary>
        public double Rating(int index) => _content.WarriorRating(KeyAt(index)) ?? 0;

        /// <summary>What the fighter costs (the army cost reader's man cost, total).</summary>
        public double Cost(int index) => _content.WarriorCost(KeyAt(index));

        /// <summary>The fighter's rating as text for his corner ("" where unrated).</summary>
        public string RatingText(int index)
        {
            double rating = Rating(index);
            return rating == 0 ? "" : rating.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The fighter's cost as text for his corner, as the rosters write a price.</summary>
        public string CostText(int index) => Hacs.Game.Modes.Rosters.PriceText(Cost(index));

        /// <summary>
        /// The two fighters (red's and blue's indices in <see cref="VersusFighters.Fighters"/>) a Random fight draws for <paramref name="seed"/>: of about the same
        /// cost and the same period, never two of one unit. The same seed draws the same two. Null where the roster has no fair pair.
        /// </summary>
        public int[] RandomPair(int seed)
        {
            var dice = new System.Random(seed);
            string[] keys = _content.RandomFightPair(() => dice.NextDouble());
            if (keys == null) return null;
            return new[] { _fighters.IndexOf(keys[0]), _fighters.IndexOf(keys[1]) };
        }

        /// <summary>The request of a Random fight for <paramref name="seed"/> (the pair and the bout's dice both from it), or null where there is no pair.</summary>
        public GameRequest RandomRequest(int seed)
        {
            int[] pair = RandomPair(seed);
            return pair == null ? null : _fighters.Request(pair[0], pair[1], seed & 0x7fffffff);
        }

        private string KeyAt(int index)
        {
            if (index < 0 || index >= _fighters.Fighters.Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _fighters.Fighters[index].Key;
        }
    }
}
