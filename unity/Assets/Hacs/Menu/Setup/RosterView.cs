using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// One value entries are grouped on, and its label either a UI string's key
    /// (the roster's own words: a tier, a kind, a period, a type) or a proper name kept English in the data (a people's, a faction's), for the screen to put in
    /// the language in force.
    /// </summary>
    public sealed class RosterOption
    {
        public readonly string Value, UiKey, Name;
        /// <summary>What the option stands under among the others (a people's part of the world, English in the data), or null.</summary>
        public readonly string Heading;
        private Localized? _own;

        private static readonly Localized OtherWord = new Localized("Others", "其他");

        /// <summary>The option of a value the roster has no words for.</summary>
        internal static RosterOption Other(string value) => new RosterOption(value, null, null) { _own = OtherWord };

        public string Words(Strings strings) => _own.HasValue ? _own.Value.Pick(strings.Lang) : UiKey != null ? strings.T(UiKey) : strings.Name(Name);

        public RosterOption(string value, string uiKey, string name, string heading = null)
        {
            Heading = heading;
            Value = value;
            UiKey = uiKey;
            Name = name;
        }
    }

    /// <summary>What every roster entry has (rosterview.js `entries`): its id.</summary>
    public abstract class RosterEntry
    {
        public string Id;
    }

    /// <summary>A roster page's data (rosterview.js): its entries, plain data for the screen (how they are grouped is PickBook's).</summary>
    public sealed class RosterView<T> where T : RosterEntry
    {
        public readonly IReadOnlyList<T> Entries;

        public RosterView(IReadOnlyList<T> entries)
        {
            Entries = entries;
        }
    }
}
