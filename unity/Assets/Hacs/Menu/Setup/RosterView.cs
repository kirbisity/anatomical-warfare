using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// One choice of a roster's filter (rosterview.js `options: [[value, label]]`): the value entries are matched on, and its label either a UI string's key
    /// (the roster's own words: a tier, a kind, a period, a type) or a proper name kept English in the data (a people's, a faction's), for the screen to put in
    /// the language in force.
    /// </summary>
    public sealed class RosterOption
    {
        public readonly string Value, UiKey, Name;

        public RosterOption(string value, string uiKey, string name)
        {
            Value = value;
            UiKey = uiKey;
            Name = name;
        }
    }

    /// <summary>A roster's filter (rosterview.js `filters`): a select by `Key` with its label's UI string, its options after the 'all' one.</summary>
    public sealed class RosterFilter
    {
        public readonly string Key, LabelKey;
        public readonly IReadOnlyList<RosterOption> Options;

        public RosterFilter(string key, string labelKey, IReadOnlyList<RosterOption> options)
        {
            Key = key;
            LabelKey = labelKey;
            Options = options;
        }
    }

    /// <summary>What every roster entry has (rosterview.js `entries: [{ id, filters }]`): its id and the value it has for each filter.</summary>
    public abstract class RosterEntry
    {
        public string Id;
        public readonly Dictionary<string, string> Filters = new Dictionary<string, string>();
    }

    /// <summary>A roster page's data (rosterview.js): its entries and its filters, plain data for the screen.</summary>
    public sealed class RosterView<T> where T : RosterEntry
    {
        public readonly IReadOnlyList<T> Entries;
        public readonly IReadOnlyList<RosterFilter> Filters;

        public RosterView(IReadOnlyList<T> entries, IReadOnlyList<RosterFilter> filters)
        {
            Entries = entries;
            Filters = filters;
        }

        /// <summary>rosterview.js filterEntries: the entries that pass every filter (`picked`: key to value, 'all' or an absent key passing everything).</summary>
        public List<T> Filtered(IReadOnlyDictionary<string, string> picked)
        {
            var shown = new List<T>();
            foreach (T entry in Entries)
            {
                bool passes = true;
                foreach (var pick in picked)
                {
                    if (pick.Value == "all") continue;
                    if (!entry.Filters.TryGetValue(pick.Key, out string value) || value != pick.Value) { passes = false; break; }
                }
                if (passes) shown.Add(entry);
            }
            return shown;
        }

        /// <summary>The values of <paramref name="key"/> that some entry has, of <paramref name="order"/> in its order (the roster's filters offer only what it holds).</summary>
        internal static List<string> Held(IReadOnlyList<T> entries, string key, IEnumerable<string> order)
        {
            var held = new List<string>();
            foreach (string value in order)
            {
                foreach (T entry in entries)
                    if (entry.Filters.TryGetValue(key, out string have) && have == value) { held.Add(value); break; }
            }
            return held;
        }
    }
}
