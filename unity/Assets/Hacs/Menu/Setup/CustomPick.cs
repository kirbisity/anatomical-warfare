using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>One kind of man in a side's line ("4 Noble Knight"): how many, the unit's name (English; a proper name goes through Strings.Name) and whether it rides.</summary>
    public readonly struct SideKind
    {
        public readonly int Count;
        public readonly string Name;
        public readonly bool Mounted;

        public SideKind(int count, string name, bool mounted)
        {
            Count = count;
            Name = name;
            Mounted = mounted;
        }
    }

    /// <summary>
    /// The custom battle's first screen as state (custombattleview.js picker): the ground and its weather, and for each side the factions it holds (its own first, then its
    /// allies), whether its Ally button is on, and the region tab open. Plain data over the <see cref="SetupDesk"/>: no Unity type, no sim type, nothing named per faction. The
    /// battle it stands for is made (<see cref="Sheet"/>) when asked and kept until a pick changes it.
    /// </summary>
    public sealed class CustomPick
    {
        private static readonly string[] Corners = { "red", "blue" };

        private readonly SetupDesk _desk;
        private readonly List<string>[] _held = { new List<string>(), new List<string>() };
        private readonly string[] _region = new string[2];
        private readonly bool[] _adding = new bool[2];
        private MusterSheet _sheet;

        public CustomPick(SetupDesk desk, string lastBattleJson = null)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            IReadOnlyList<FactionOption> factions = desk.Factions.Factions;
            Map = desk.Grounds.Count > 0 ? desk.Grounds[0] : null;
            if (factions.Count > 0) _held[0].Add(factions[0].Key);
            if (factions.Count > 0) _held[1].Add(factions.Count > 1 ? factions[1].Key : factions[0].Key);
            Settle();
            if (lastBattleJson != null) Restore(lastBattleJson);
        }

        // Opens on the last battle's ground, weather and sides (what the file holds that this desk still offers; the rest stays as the first battle's).
        private void Restore(string json)
        {
            if (!_desk.ReadPicks(json, out string map, out string weather, out string red, out string blue, out List<string> redAllies, out List<string> blueAllies)) return;
            if (map != null && new List<string>(_desk.Grounds).Contains(map)) { Map = map; Settle(); }
            if (weather != null) PickWeather(weather);
            string[] own = { red, blue };
            List<string>[] allies = { redAllies, blueAllies };
            for (int i = 0; i < 2; i++)
            {
                if (_desk.Factions.Find(own[i]) == null) continue;
                var held = new List<string> { own[i] };
                foreach (string ally in allies[i]) if (held.Count <= _desk.MaxAllies && _desk.Factions.Find(ally) != null && !held.Contains(ally)) held.Add(ally); // js-for-of
                _held[i] = held;
            }
            _sheet = null;
        }

        /// <summary>The ground's key.</summary>
        public string Map { get; private set; }

        /// <summary>The weather (a key of the ground's weathers), null where the ground has none.</summary>
        public string Weather { get; private set; }

        /// <summary>The weather picked is the simulation's rain (matches misfire).</summary>
        public bool Raining => Weather == Hacs.Content.CustomBattles.RainKey;

        /// <summary>The ground's weathers, its default first; the picker shows them only where there is more than one.</summary>
        public CustomWeathers Weathers => Map == null ? null : _desk.WeathersOf(Map);

        public bool WeathersShown => Weathers != null && Weathers.Options.Count > 1;

        private static int Side(string corner)
        {
            if (corner == "red") return 0;
            if (corner == "blue") return 1;
            throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
        }

        /// <summary>The factions a side holds, its own first (what its emblems in the header show).</summary>
        public IReadOnlyList<string> Held(string corner) => _held[Side(corner)];

        public bool Holds(string corner, string key) => _held[Side(corner)].Contains(key);

        /// <summary>The side's own faction.</summary>
        public string Faction(string corner) => _held[Side(corner)].Count > 0 ? _held[Side(corner)][0] : null;

        /// <summary>The factions fighting beside the side's own.</summary>
        public IReadOnlyList<string> AlliesOf(string corner)
        {
            List<string> held = _held[Side(corner)];
            return held.Count > 1 ? held.GetRange(1, held.Count - 1) : new List<string>();
        }

        public bool Adding(string corner) => _adding[Side(corner)];

        /// <summary>Whether the side holds all it may (its own and the content's most allies): no more factions can be added to it.</summary>
        public bool Full(string corner) => _held[Side(corner)].Count > _desk.MaxAllies;

        /// <summary>The Ally button: tapped factions are then added to the side or taken off it.</summary>
        public void ToggleAdding(string corner)
        {
            _adding[Side(corner)] = !_adding[Side(corner)];
        }

        /// <summary>The region tab open on a side: the one picked, until then its own faction's.</summary>
        public string Region(string corner)
        {
            int side = Side(corner);
            if (_region[side] != null) return _region[side];
            FactionOption own = _desk.Factions.Find(Faction(corner));
            if (own != null) return own.Region;
            return _desk.Factions.Regions.Count > 0 ? _desk.Factions.Regions[0].Key : null;
        }

        public void ShowRegion(string corner, string region) => _region[Side(corner)] = region;

        /// <summary>Picks the ground (the weather settles to one the ground has); false for a key that is not one.</summary>
        public bool PickMap(string key)
        {
            if (key == null || !_desk.Maps.Has(key) || !new List<string>(_desk.Grounds).Contains(key)) return false;
            Map = key;
            Settle();
            _sheet = null;
            return true;
        }

        /// <summary>Picks the weather; false where the ground has no such weather.</summary>
        public bool PickWeather(string key)
        {
            CustomWeathers weathers = Weathers;
            if (weathers == null || !weathers.Has(key)) return false;
            Weather = key;
            _sheet = null;
            return true;
        }

        /// <summary>
        /// A faction tapped on a side (custombattleview.js pickFaction): with Ally off it is the side's alone; with it on it is added (up to the content's allies), or, held already,
        /// taken off so long as one is left. False where nothing changed.
        /// </summary>
        public bool PickFaction(string corner, string key)
        {
            int side = Side(corner);
            if (_desk.Factions.Find(key) == null) return false;
            List<string> held = _held[side];
            if (!_adding[side])
            {
                if (held.Count == 1 && held[0] == key) return false;
                held.Clear();
                held.Add(key);
            }
            else if (held.Contains(key))
            {
                if (held.Count == 1) return false;
                held.Remove(key);
            }
            else
            {
                if (held.Count > _desk.MaxAllies) return false;
                held.Add(key);
            }
            _sheet = null;
            return true;
        }

        /// <summary>The battle as picked: its armies as the game rolls them (made once, until a pick changes it).</summary>
        public MusterSheet Sheet()
        {
            if (_sheet == null) _sheet = _desk.Custom(Map, Faction("red"), Faction("blue"), Weather, AlliesOf("red"), AlliesOf("blue"));
            return _sheet;
        }

        /// <summary>The men of a side in the battle as picked.</summary>
        public int Men(string corner) => Sheet().Count(corner);

        /// <summary>Whether both sides have men: "Fight as is" is there to press.</summary>
        public bool CanFight => Men("red") > 0 && Men("blue") > 0;

        /// <summary>A side's men by kind, the commonest first (custombattleview.js sideLine); equal counts keep the unit list's order.</summary>
        public List<SideKind> Kinds(string corner)
        {
            MusterSheet sheet = Sheet();
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (PlacedMan man in sheet.Men(corner)) // js-for-of
            {
                if (!counts.ContainsKey(man.Unit)) { counts[man.Unit] = 0; order.Add(man.Unit); }
                counts[man.Unit]++;
            }
            var kinds = new List<SideKind>();
            IReadOnlyList<UnitOption> units = sheet.Units(corner);
            foreach (string id in order) // js-for-of
            {
                string name = id;
                bool mounted = false;
                foreach (UnitOption unit in units) if (unit.Key == id) { name = unit.Name; mounted = unit.Mounted; break; } // js-for-of
                kinds.Add(new SideKind(counts[id], name, mounted));
            }
            // (a stable sort, as the web's: the count, the commonest first)
            for (int i = 1; i < kinds.Count; i++)
            {
                SideKind each = kinds[i];
                int at = i - 1;
                while (at >= 0 && kinds[at].Count < each.Count) { kinds[at + 1] = kinds[at]; at--; }
                kinds[at + 1] = each;
            }
            return kinds;
        }

        private void Settle()
        {
            CustomWeathers weathers = Weathers;
            if (weathers == null) { Weather = null; return; }
            if (!weathers.Has(Weather)) Weather = weathers.Default;
        }
    }
}
