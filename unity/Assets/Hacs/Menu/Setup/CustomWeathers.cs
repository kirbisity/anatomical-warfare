using System;
using System.Collections.Generic;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A weather a custom battle's ground allows (custombattle.js customWeathersOf): its key and its label (English; a proper name goes through Strings.Name).</summary>
    public sealed class WeatherOption
    {
        public readonly string Key, Label, Icon;

        public WeatherOption(string key, string label, string icon = null)
        {
            Key = key;
            Label = label;
            Icon = icon;
        }
    }

    /// <summary>The weathers a ground offers, in the content's order (the first is the content's default); none for a ground without weathers of its own.</summary>
    public sealed class CustomWeathers
    {
        public readonly IReadOnlyList<WeatherOption> Options;

        private CustomWeathers(IReadOnlyList<WeatherOption> options) => Options = options;

        public static CustomWeathers Of(GameContent content, string map)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var list = new List<WeatherOption>();
            foreach (var weather in content.Custom.CustomWeathersOf(map)) // js-for-of
            {
                string key = weather["key"].Text();
                list.Add(new WeatherOption(key, weather.Has("label") ? weather["label"].Text() : key, weather.Has("icon") && !weather["icon"].IsNull ? weather["icon"].Text() : null));
            }
            return new CustomWeathers(list);
        }

        /// <summary>The weather a battle on this ground starts with (the content's first), or null for none.</summary>
        public string Default => Options.Count > 0 ? Options[0].Key : null;

        public bool Has(string key)
        {
            foreach (WeatherOption option in Options) if (option.Key == key) return true; // js-for-of
            return false;
        }
    }
}
