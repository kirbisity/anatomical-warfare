using System;
using System.Collections.Generic;
using System.Text;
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
        /// <summary>What Stand still can be (the step's standStill): nobody, a side, or a side down on its knees.</summary>
        public static readonly string[] StillChoices = new[] { "", "red", "blue", "crawl:red", "crawl:blue" };

        private readonly Dictionary<string, SandboxUnit> _byKey = new Dictionary<string, SandboxUnit>();
        private readonly List<KeyValuePair<string, int>> _red = new List<KeyValuePair<string, int>>(), _blue = new List<KeyValuePair<string, int>>();

        /// <summary>Every unit the roster offers, in the roster's order.</summary>
        public IReadOnlyList<SandboxUnit> Units { get; }
        public string Place;
        public bool Mounted;
        public string Still = "";
        /// <summary>0 plays red, 1 plays blue, -1 watches.</summary>
        public int PlayAs = -1;

        private readonly SandboxDefaults _defaults;
        private readonly GameContent _content;
        // The fighters made or kept (My fighters, the builder) a side holds besides its roster men: name, the fighter, and how many.
        private readonly List<Held> _redMade = new List<Held>(), _blueMade = new List<Held>();

        private sealed class Held
        {
            public string Name;
            public SavedFighter Fighter;
            public int Count;
        }

        /// <summary>The places the sandbox offers, in the content's order (tables/sandbox.json).</summary>
        public IReadOnlyList<string> Places => _defaults.Places;

        /// <summary>The roster's fighters, by people.</summary>
        public PickList UnitPicks => PickBook.Of(_content).Units(_byKey.ContainsKey);

        /// <summary>A side's most men (tables/sandbox.json caps.side; the sim itself has none).</summary>
        public int MaxPerSide => _defaults.MaxPerSide;

        private SandboxSetup(List<SandboxUnit> units, SandboxDefaults defaults, GameContent content)
        {
            _content = content;
            Units = units;
            _defaults = defaults;
            foreach (SandboxUnit unit in units) _byKey[unit.Key] = unit;
            Reset();
        }

        /// <summary>Back to the opening the content gives (tables/sandbox.json default): its place, men, Mounted, Stand still and side played.</summary>
        public void Reset()
        {
            _red.Clear();
            _blue.Clear();
            _redMade.Clear();
            _blueMade.Clear();
            foreach (KeyValuePair<string, int> row in _defaults.Red) _red.Add(row);
            foreach (KeyValuePair<string, int> row in _defaults.Blue) _blue.Add(row);
            Place = _defaults.Place;
            Mounted = _defaults.Mounted;
            Still = _defaults.Still;
            PlayAs = _defaults.PlayAs;
        }

        /// <summary>Whether the setup is still the opening the content gives.</summary>
        public bool IsDefault
        {
            get
            {
                if (_redMade.Count > 0 || _blueMade.Count > 0) return false;
                if (Place != _defaults.Place || Mounted != _defaults.Mounted || Still != _defaults.Still || PlayAs != _defaults.PlayAs) return false;
                return Same(_red, _defaults.Red) && Same(_blue, _defaults.Blue);
            }
        }

        private static bool Same(List<KeyValuePair<string, int>> a, IReadOnlyList<KeyValuePair<string, int>> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i].Key != b[i].Key || a[i].Value != b[i].Value) return false;
            return true;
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

        /// <summary>The sandbox as it opens: the roster's warriors, and the opening the content gives (tables/sandbox.json: its place, men, Mounted and side played).</summary>
        public static SandboxSetup Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var units = new List<SandboxUnit>();
            foreach (RosterCard card in content.Roster.Warriors)
                units.Add(new SandboxUnit(card.Key, card.Title, content.CanRide(card.Key)));
            return new SandboxSetup(units, content.Sandbox, content);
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

        /// <summary>The men on the side (its counts summed, the fighters made or kept included).</summary>
        public int Total(string corner)
        {
            int total = 0;
            foreach (KeyValuePair<string, int> row in Side(corner)) total += row.Value;
            foreach (Held held in Made(corner)) total += held.Count;
            return total;
        }

        private List<Held> Made(string corner)
        {
            Side(corner);
            return corner == "red" ? _redMade : _blueMade;
        }

        /// <summary>The names and counts of the fighters made or kept the side holds (My fighters, the builder), in the order added.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> FighterRows(string corner)
        {
            var rows = new List<KeyValuePair<string, int>>();
            foreach (Held held in Made(corner)) rows.Add(new KeyValuePair<string, int>(held.Name, held.Count));
            return rows;
        }

        /// <summary>
        /// Puts one more of a saved fighter (a pick from <see cref="MyFighters.Kept"/>) on the side, as the web's builder gives a corner a man of its own. A roster
        /// pick, or a side already at <see cref="MaxPerSide"/>, changes nothing. Returns how many of him the side holds now.
        /// </summary>
        public int AddFighter(string corner, FighterPick pick)
        {
            if (pick == null || !pick.IsSaved) return 0;
            return ChangeFighter(corner, pick.Saved.Title, 1, pick.Saved);
        }

        /// <summary>One more (1) or fewer (-1) of the made fighter called <paramref name="name"/> on the side; 0 drops him.</summary>
        public int ChangeFighter(string corner, string name, int delta) => ChangeFighter(corner, name, delta, null);

        private int ChangeFighter(string corner, string name, int delta, SavedFighter fighter)
        {
            List<Held> side = Made(corner);
            Held held = side.Find(each => each.Name == name);
            if (held == null)
            {
                if (fighter == null || delta <= 0 || Total(corner) >= MaxPerSide) return 0;
                held = new Held { Name = name, Fighter = fighter, Count = 0 };
                side.Add(held);
            }
            int room = MaxPerSide - (Total(corner) - held.Count);
            int count = held.Count + delta;
            held.Count = count < 0 ? 0 : count > room ? room : count;
            if (held.Count == 0) side.Remove(held);
            return held.Count;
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
        public bool Ready => Total("red") > 0 && Total("blue") > 0;

        /// <summary>The sandbox's request: each side's keys repeated by their counts, the place, the side played, Mounted and Stand still as chosen.</summary>
        public GameRequest ToRequest(int seed = 1)
        {
            if (!Ready) throw new InvalidOperationException("each side needs a man");
            bool redOwn = _redMade.Count > 0, blueOwn = _blueMade.Count > 0;
            GameRequest request = GameRequest.Sandbox(redOwn ? new List<string>() : Keys(_red), blueOwn ? new List<string>() : Keys(_blue), Place, seed, PlayAs,
                Mounted ? true : (bool?)null, string.IsNullOrEmpty(Still) ? null : Still);
            if (!redOwn && !blueOwn) return request;
            // A side that holds a fighter of its own goes as inputs, every man of it (the host reads a side's `fighters` in place of its keys): its roster men first, then his own.
            var fighters = new StringBuilder("{");
            var faces = new StringBuilder("{");
            bool anyFace = false;
            if (redOwn) Own(fighters, faces, "red", _red, _redMade, ref anyFace, true);
            if (blueOwn) Own(fighters, faces, "blue", _blue, _blueMade, ref anyFace, !redOwn);
            request.FightersJson = fighters.Append('}').ToString();
            if (anyFace) request.FacesJson = faces.Append('}').ToString();
            return request;
        }

        private void Own(StringBuilder fighters, StringBuilder faces, string corner, List<KeyValuePair<string, int>> roster, List<Held> made, ref bool anyFace, bool first)
        {
            var men = new List<SavedFighter>();
            foreach (KeyValuePair<string, int> row in roster)
            {
                SavedFighter man = SavedFighters.OfRoster(_content, row.Key);
                for (int i = 0; i < row.Value; i++) men.Add(man);
            }
            foreach (Held held in made) for (int i = 0; i < held.Count; i++) men.Add(held.Fighter);
            var inputs = new StringBuilder();
            var looks = new StringBuilder();
            bool any = false;
            for (int i = 0; i < men.Count; i++)
            {
                string face = FighterCreator.FaceJsonOf(men[i]);
                any |= face != null;
                inputs.Append(i > 0 ? "," : "").Append(SavedFighters.JsonOf(men[i]));
                looks.Append(i > 0 ? "," : "").Append(face ?? "null");
            }
            fighters.Append(first ? "" : ",").Append("\"").Append(corner).Append("\":[").Append(inputs).Append(']');
            if (!any) return;
            faces.Append(anyFace ? "," : "").Append("\"").Append(corner).Append("\":[").Append(looks).Append(']');
            anyFace = true;
        }

        private static List<string> Keys(List<KeyValuePair<string, int>> side)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, int> row in side) for (int i = 0; i < row.Value; i++) keys.Add(row.Key);
            return keys;
        }
    }
}
