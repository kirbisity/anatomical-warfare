using System;
using System.Collections.Generic;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>The grounds a custom battle may be fought on (custombattle.js CUSTOM_BATTLE.maps), by key, in the source's order.</summary>
    public sealed class CustomMaps
    {
        private readonly List<string> _keys;

        private CustomMaps(List<string> keys) => _keys = keys;

        public IReadOnlyList<string> Keys => _keys;

        public static CustomMaps Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            return new CustomMaps(content.Custom.MapKeys());
        }

        public bool Has(string key) => key != null && _keys.Contains(key);
    }
}
