using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A faction a custom side may be (custombattle.js customFactions): its key, label, glyph and region.</summary>
    public sealed class FactionOption
    {
        public readonly string Key, Label, Glyph, Region;

        public FactionOption(string key, string label, string glyph, string region)
        {
            Key = key;
            Label = label;
            Glyph = glyph;
            Region = region;
        }
    }

    /// <summary>The factions a custom battle's side may be, in the source's order (those with fighters or a period army).</summary>
    public sealed class CustomFactions
    {
        public readonly IReadOnlyList<FactionOption> Factions;

        private CustomFactions(IReadOnlyList<FactionOption> factions) => Factions = factions;

        public static CustomFactions Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var list = new List<FactionOption>();
            foreach (CustomFaction faction in content.Custom.CustomFactions()) list.Add(new FactionOption(faction.Key, faction.Label, faction.Glyph, faction.Region)); // js-for-of
            return new CustomFactions(list);
        }
    }
}
