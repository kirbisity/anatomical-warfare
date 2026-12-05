using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>One BATTLE_BRANCHES entry (src/battlebranches.js), its battles already filtered to those that exist.</summary>
    public sealed class War
    {
        internal War(string key, Localized title, Localized years, Localized blurb, IReadOnlyList<string> battleKeys, IReadOnlyList<string> emblems, string poster)
        {
            Key = key;
            Title = title;
            Years = years;
            Blurb = blurb;
            BattleKeys = battleKeys;
            Emblems = emblems;
            Poster = poster;
        }

        public string Key { get; }
        public Localized Title { get; }
        public Localized Years { get; }
        public Localized Blurb { get; }
        public IReadOnlyList<string> BattleKeys { get; }
        public IReadOnlyList<string> Emblems { get; }
        /// <summary>A battlethumbs.js key for when none of the battles has a poster yet; null when the war has none.</summary>
        public string Poster { get; }
    }
}
