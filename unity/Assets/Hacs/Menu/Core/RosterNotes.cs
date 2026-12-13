using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// roster-notes.json: the two tables the roster pages' descriptions come from, as the game's own data (the content pack carries neither; D57: Unity-owned
    /// content). `units` is src/unitnotes.js UNIT_NOTES (a fighter's card key, or a Battle Mode rank's 'army.rank'; a string stands for another key's note);
    /// `styles` is src/stylenotes.js STYLE_NOTES (a style's one-line description, which the weapon roster gives its weapons by the style that fights with them).
    /// </summary>
    public sealed class RosterNotes
    {
        private readonly Dictionary<string, object> _units, _styles;

        private RosterNotes(Dictionary<string, object> units, Dictionary<string, object> styles)
        {
            _units = units;
            _styles = styles;
        }

        public static RosterNotes FromJson(string json)
        {
            Dictionary<string, object> root = Json.Object(Json.Parse(json), "roster-notes");
            return new RosterNotes(Json.Object(root["units"], "roster-notes.units"), Json.Object(root["styles"], "roster-notes.styles"));
        }

        /// <summary>No notes at all (a screen made without the file shows its cards without them).</summary>
        public static RosterNotes None { get; } = new RosterNotes(new Dictionary<string, object>(), new Dictionary<string, object>());

        public int UnitCount => _units.Count;

        /// <summary>Every key of the unit notes, in the file's order.</summary>
        public IEnumerable<string> UnitKeys => _units.Keys;

        /// <summary>The key a unit note stands for (a note that is a string), or null where the note is a note of its own.</summary>
        public string AliasOf(string key) => Get(_units, key) as string;

        /// <summary>Whether <paramref name="key"/> names a note of its own (not an alias) in the unit notes.</summary>
        public bool IsOwnNote(string key) => Get(_units, key) is Dictionary<string, object>;
        public int StyleCount => _styles.Count;

        /// <summary>unitnotes.js unitNote(id): by the unit's own id, else by its rank's 'army.rank' (its first two parts); a string note is followed to the note it stands for.</summary>
        public Localized? Unit(string id)
        {
            if (id == null) return null;
            object note = Get(_units, id);
            if (note == null)
            {
                string[] parts = id.Split('.');
                if (parts.Length > 2) note = Get(_units, parts[0] + "." + parts[1]);
            }
            // (the source's `while (typeof note === 'string')`, bounded: a cycle in the data is no note)
            for (int hops = 0; note is string key && hops < 16; hops++) note = Get(_units, key);
            return note is Dictionary<string, object> pair ? Read(pair) : (Localized?)null;
        }

        /// <summary>stylenotes.js STYLE_NOTES[style], or null.</summary>
        public Localized? Style(string style) => Get(_styles, style) is Dictionary<string, object> pair ? Read(pair) : (Localized?)null;

        private static object Get(Dictionary<string, object> table, string key) => key != null && table.TryGetValue(key, out object value) ? value : null;

        private static Localized Read(Dictionary<string, object> pair)
        {
            pair.TryGetValue("en", out object en);
            pair.TryGetValue("zh", out object zh);
            return new Localized(en as string, zh as string);
        }
    }
}
