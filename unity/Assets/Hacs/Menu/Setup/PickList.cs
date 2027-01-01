using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>One thing a man may be given or a side may field, as the picker lists it: its id, what it is by each key it is grouped on, and its words in the language in force.</summary>
    public sealed class PickEntry
    {
        public readonly string Id, PortraitKey;
        internal readonly IReadOnlyDictionary<string, string> By;
        private readonly Func<Strings, string> _name, _detail;

        public PickEntry(string id, IReadOnlyDictionary<string, string> by, Func<Strings, string> name, Func<Strings, string> detail = null, string portraitKey = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            By = by ?? throw new ArgumentNullException(nameof(by));
            _name = name ?? throw new ArgumentNullException(nameof(name));
            _detail = detail;
            PortraitKey = portraitKey;
        }

        public string Name(Strings strings) => _name(strings);
        public string Detail(Strings strings) => _detail?.Invoke(strings) ?? "";
    }

    /// <summary>A part of a group too long to read through at once: what its entries have in common, and they.</summary>
    public sealed class PickPart
    {
        private readonly IReadOnlyList<RosterOption> _words;
        public readonly IReadOnlyList<PickEntry> Entries;

        internal PickPart(IReadOnlyList<RosterOption> words, IReadOnlyList<PickEntry> entries)
        {
            _words = words;
            Entries = entries;
        }

        /// <summary>"Battle units · Foot"; empty for a group in one part.</summary>
        public string Label(Strings strings)
        {
            var parts = new string[_words.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = _words[i].Words(strings);
            return string.Join(" · ", parts);
        }
    }

    /// <summary>The picker's first step: a people, or a class of weapon; its entries in one part, or in several where it is long.</summary>
    public sealed class PickGroup
    {
        private readonly RosterOption _option;
        public readonly IReadOnlyList<PickPart> Parts;
        public readonly int Count;

        internal PickGroup(RosterOption option, IReadOnlyList<PickPart> parts)
        {
            _option = option;
            Parts = parts;
            foreach (PickPart part in parts) Count += part.Entries.Count;
        }

        public string Key => _option.Value;
        public string Label(Strings strings) => _option.Words(strings);
        /// <summary>What the group stands under among the others (a people's part of the world), or null.</summary>
        public string Heading(Strings strings) => _option.Heading == null ? null : strings.Name(_option.Heading);
    }

    /// <summary>How a kind of thing is picked: the key of the first step, the keys a long group is split on in turn, and every key's values in order with their words.</summary>
    public sealed class PickRule
    {
        /// <summary>The most entries read through at once: a longer group is split.</summary>
        public const int Most = 20;
        /// <summary>The most choices shown side by side with no first step.</summary>
        public const int Short = 8;

        public readonly string By;
        private readonly string[] _splits;
        private readonly Dictionary<string, IReadOnlyList<RosterOption>> _options;

        public PickRule(string by, string[] splits, Dictionary<string, IReadOnlyList<RosterOption>> options)
        {
            By = by;
            _splits = splits;
            _options = options;
        }

        /// <summary>The entries in their groups, each in exactly one, none empty. A value the rule has no words for is a group of its own, last.</summary>
        public PickList List(IEnumerable<PickEntry> entries)
        {
            var groups = new List<PickGroup>();
            foreach ((RosterOption option, List<PickEntry> held) in Apart(new List<PickEntry>(entries), By))
            {
                var parts = new List<PickPart>();
                Split(held, 0, new List<RosterOption>(), parts);
                groups.Add(new PickGroup(option, parts));
            }
            return new PickList(groups);
        }

        private void Split(List<PickEntry> entries, int at, List<RosterOption> words, List<PickPart> into)
        {
            if (entries.Count <= Most || at >= _splits.Length) { into.Add(new PickPart(words, entries)); return; }
            List<(RosterOption Option, List<PickEntry> Held)> apart = Apart(entries, _splits[at]);
            foreach ((RosterOption option, List<PickEntry> held) in apart)
                Split(held, at + 1, apart.Count == 1 ? words : new List<RosterOption>(words) { option }, into);
        }

        private List<(RosterOption Option, List<PickEntry> Held)> Apart(List<PickEntry> entries, string key)
        {
            var held = new Dictionary<string, List<PickEntry>>();
            var met = new List<string>();
            foreach (PickEntry entry in entries)
            {
                string value = entry.By.TryGetValue(key, out string own) && own != null ? own : "";
                if (!held.TryGetValue(value, out List<PickEntry> list)) { held[value] = list = new List<PickEntry>(); met.Add(value); }
                list.Add(entry);
            }
            var apart = new List<(RosterOption, List<PickEntry>)>();
            foreach (RosterOption option in _options[key])
                if (held.TryGetValue(option.Value, out List<PickEntry> own)) { apart.Add((option, own)); met.Remove(option.Value); }
            foreach (string value in met) apart.Add((RosterOption.Other(value), held[value]));
            return apart;
        }
    }

    /// <summary>What a picker shows: groups first, then the entries of one.</summary>
    public sealed class PickList
    {
        public readonly IReadOnlyList<PickGroup> Groups;
        public readonly int Count;

        internal PickList(IReadOnlyList<PickGroup> groups)
        {
            Groups = groups;
            foreach (PickGroup group in groups) Count += group.Count;
        }

        /// <summary>The list of choices the content has under headings already (the origins by part of the world).</summary>
        public static PickList Of(IReadOnlyList<CreatorGroup> groups)
        {
            var list = new List<PickGroup>();
            foreach (CreatorGroup group in groups)
            {
                var entries = new List<PickEntry>();
                foreach (CreatorChoice choice in group.Choices)
                {
                    string name = choice.Name;
                    entries.Add(new PickEntry(choice.Key, None, strings => strings.Name(name)));
                }
                if (entries.Count > 0) list.Add(new PickGroup(new RosterOption(group.Key, null, group.Name), new[] { new PickPart(new RosterOption[0], entries) }));
            }
            return new PickList(list);
        }

        private static readonly Dictionary<string, string> None = new Dictionary<string, string>();

        /// <summary>Where the entry stands (the group and part to open on it); false, and the first of each, for one not listed.</summary>
        public bool Find(string id, out int group, out int part)
        {
            for (group = 0; group < Groups.Count; group++)
                for (part = 0; part < Groups[group].Parts.Count; part++)
                    foreach (PickEntry entry in Groups[group].Parts[part].Entries)
                        if (entry.Id == id) return true;
            group = part = 0;
            return false;
        }

        public PickEntry Entry(string id)
        {
            if (!Find(id, out int group, out int part)) return null;
            foreach (PickEntry entry in Groups[group].Parts[part].Entries) if (entry.Id == id) return entry;
            return null;
        }
    }
}
