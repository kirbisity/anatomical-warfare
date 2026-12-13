using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>One man the sandbox may put on a side (a roster warrior): the key he is told by, his name, and whether his kit rides.</summary>
    public sealed class SandboxUnit
    {
        public readonly string Key, Name;
        public readonly bool CanRide;

        public SandboxUnit(string key, string name, bool canRide)
        {
            Key = key;
            Name = name;
            CanRide = canRide;
        }
    }

    /// <summary>
    /// The sandbox's setup as its screen edits it (main.js: the place, each side's men, Mounted, Stand still, Watch / Play): plain data over the
    /// roster. Each side is a list of (unit, count) in the order added; <see cref="ToRequest"/> is what Fight hands the game.
    /// </summary>
    public sealed class SandboxSetup
    {
        /// <summary>A side's most men (a cap for a first screen; the sim itself has none).</summary>
        public const int MaxPerSide = 20;

        /// <summary>The places the sandbox offers (the page's Scene list), in its order: each a place the engine makes a floor for.</summary>
        public static readonly string[] PlaceKeys = new[]
        {
            "ring", "colosseum", "subway", "meadow", "stadium", "town", "port", "sengoku", "plain", "coastFort", "coastVillage", "field",
        };

        /// <summary>What Stand still can be (the step's standStill): nobody, a side, or a side down on its knees.</summary>
        public static readonly string[] StillChoices = new[] { "", "red", "blue", "crawl:red", "crawl:blue" };

        private readonly Dictionary<string, SandboxUnit> _byKey = new Dictionary<string, SandboxUnit>();
        private readonly List<KeyValuePair<string, int>> _red = new List<KeyValuePair<string, int>>(), _blue = new List<KeyValuePair<string, int>>();

        /// <summary>Every unit the roster offers, in the roster's order.</summary>
        public IReadOnlyList<SandboxUnit> Units { get; }
        public string Place = GameEntries.DefaultPlace;
        public bool Mounted;
        public string Still = "";
        /// <summary>0 plays red, 1 plays blue, -1 watches.</summary>
        public int PlayAs = -1;

        private SandboxSetup(List<SandboxUnit> units)
        {
            Units = units;
            foreach (SandboxUnit unit in units) _byKey[unit.Key] = unit;
        }

        /// <summary>
        /// The sandbox as the menu opens it, from the sim data files alone (<paramref name="readData"/>: a file of Sim/Data by its name), so a screen
        /// names no engine type: the game's content made as the live host makes it, then <see cref="Of"/>.
        /// </summary>
        public static SandboxSetup Open(Func<string, string> readData)
        {
            if (readData == null) throw new ArgumentNullException(nameof(readData));
            return Of(GameContent.Open(readData));
        }

        /// <summary>The sandbox as it opens: the roster's warriors, the Colosseum, a murmillo against a retiarius, watched.</summary>
        public static SandboxSetup Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var units = new List<SandboxUnit>();
            foreach (RosterCard card in content.Roster.Warriors)
                units.Add(new SandboxUnit(card.Key, card.Title, content.CanRide(card.Key)));
            var setup = new SandboxSetup(units);
            if (setup._byKey.ContainsKey("murmillo")) setup.Set("red", "murmillo", 1);
            if (setup._byKey.ContainsKey("retiarius")) setup.Set("blue", "retiarius", 1);
            return setup;
        }

        private List<KeyValuePair<string, int>> Side(string corner)
        {
            if (corner == "red") return _red;
            if (corner == "blue") return _blue;
            throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
        }

        public SandboxUnit Unit(string key) => key != null && _byKey.TryGetValue(key, out SandboxUnit unit) ? unit : null;

        /// <summary>The side's (unit key, count) rows, in the order added.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Rows(string corner) => Side(corner);

        /// <summary>The men on the side (its counts summed).</summary>
        public int Total(string corner)
        {
            int total = 0;
            foreach (KeyValuePair<string, int> row in Side(corner)) total += row.Value;
            return total;
        }

        public int Count(string corner, string key)
        {
            foreach (KeyValuePair<string, int> row in Side(corner)) if (row.Key == key) return row.Value;
            return 0;
        }

        /// <summary>
        /// Sets how many men of <paramref name="key"/> the side has: 0 drops his row, and a count that would take the side past
        /// <see cref="MaxPerSide"/> is cut to what fits. An unknown unit is thrown. Returns the count now held.
        /// </summary>
        public int Set(string corner, string key, int count)
        {
            List<KeyValuePair<string, int>> side = Side(corner);
            if (Unit(key) == null) throw new ArgumentException("no sandbox unit '" + key + "'");
            int at = side.FindIndex(row => row.Key == key);
            int others = Total(corner) - (at >= 0 ? side[at].Value : 0);
            int room = MaxPerSide - others;
            count = count < 0 ? 0 : count > room ? room : count;
            if (count == 0)
            {
                if (at >= 0) side.RemoveAt(at);
            }
            else if (at >= 0) side[at] = new KeyValuePair<string, int>(key, count);
            else side.Add(new KeyValuePair<string, int>(key, count));
            return count;
        }

        /// <summary>One more (<paramref name="delta"/> 1) or one fewer (-1) of the unit on the side.</summary>
        public int Change(string corner, string key, int delta) => Set(corner, key, Count(corner, key) + delta);

        /// <summary>Whether any man chosen can ride (Mounted does something).</summary>
        public bool AnyoneRides
        {
            get
            {
                foreach (string corner in new[] { "red", "blue" })
                    foreach (KeyValuePair<string, int> row in Side(corner))
                        if (Unit(row.Key).CanRide) return true;
                return false;
            }
        }

        /// <summary>Both sides have men: the fight can start.</summary>
        public bool Ready => _red.Count > 0 && _blue.Count > 0;

        /// <summary>The sandbox's request: each side's keys repeated by their counts, the place, the side played, Mounted and Stand still as chosen.</summary>
        public GameRequest ToRequest(int seed = 1)
        {
            if (!Ready) throw new InvalidOperationException("each side needs a man");
            return GameRequest.Sandbox(Keys(_red), Keys(_blue), Place, seed, PlayAs, Mounted ? true : (bool?)null, string.IsNullOrEmpty(Still) ? null : Still);
        }

        private static List<string> Keys(List<KeyValuePair<string, int>> side)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, int> row in side) for (int i = 0; i < row.Value; i++) keys.Add(row.Key);
            return keys;
        }
    }
}
