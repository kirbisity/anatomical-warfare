using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A faction a custom side may be (custombattle.js customFactions): its key, label, glyph, region and colour (factions.js POLITIES).</summary>
    public sealed class FactionOption
    {
        public readonly string Key, Label, Glyph, Region, Colour;

        public FactionOption(string key, string label, string glyph, string region, string colour = null)
        {
            Key = key;
            Label = label;
            Glyph = glyph;
            Region = region;
            Colour = colour;
        }
    }

    /// <summary>A region of the custom picker's tabs (factions.js FACTION_REGIONS): its key, label, glyph and colour; only regions holding a faction a side may be.</summary>
    public sealed class RegionOption
    {
        public readonly string Key, Label, Glyph, Colour;

        public RegionOption(string key, string label, string glyph, string colour)
        {
            Key = key;
            Label = label;
            Glyph = glyph;
            Colour = colour;
        }
    }

    /// <summary>The factions a custom battle's side may be, in the source's order (those with fighters or a period army), and the regions that hold them.</summary>
    public sealed class CustomFactions
    {
        public readonly IReadOnlyList<FactionOption> Factions;

        /// <summary>The regions that hold a faction a side may be, in factions.js order (REGION_KEYS).</summary>
        public readonly IReadOnlyList<RegionOption> Regions;

        private CustomFactions(IReadOnlyList<FactionOption> factions, IReadOnlyList<RegionOption> regions)
        {
            Factions = factions;
            Regions = regions;
        }

        /// <summary>A faction by key, null where a side may not be it.</summary>
        public FactionOption Find(string key)
        {
            foreach (FactionOption faction in Factions) if (faction.Key == key) return faction; // js-for-of
            return null;
        }

        /// <summary>The factions of a region, in the content's order.</summary>
        public List<FactionOption> In(string region)
        {
            var list = new List<FactionOption>();
            foreach (FactionOption faction in Factions) if (faction.Region == region) list.Add(faction); // js-for-of
            return list;
        }

        public static CustomFactions Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var list = new List<FactionOption>();
            var book = content.Factions;
            foreach (CustomFaction faction in content.Custom.CustomFactions()) // js-for-of
            {
                var spec = book.Polities[faction.Key];
                list.Add(new FactionOption(faction.Key, faction.Label, faction.Glyph, faction.Region, spec.Has("colour") && !spec["colour"].IsNull ? spec["colour"].Text() : null));
            }
            var regions = new List<RegionOption>();
            foreach (string key in book.RegionKeys) // js-for-of
            {
                bool held = false;
                foreach (FactionOption faction in list) held |= faction.Region == key;
                if (!held) continue;
                var spec = book.Regions[key];
                regions.Add(new RegionOption(key, spec["label"].Text(), spec["glyph"].Text(), spec["colour"].Text()));
            }
            return new CustomFactions(list, regions);
        }
    }
}
