namespace Hacs.Menu
{
    /// <summary>The custom battle's card (CUSTOM_BATTLE): its key (it names the card's poster) and its English title.</summary>
    public sealed class CustomBattle
    {
        internal CustomBattle(string key, string title)
        {
            Key = key;
            Title = title;
        }

        public string Key { get; }
        public string Title { get; }
    }

    /// <summary>One SCENARIOS entry, as the menu reads it (title, place, whether it has a cast).</summary>
    public sealed class Battle
    {
        internal Battle(string key, string title, string place, bool hasCast)
        {
            Key = key;
            Title = title;
            Place = place;
            HasCast = hasCast;
        }

        public string Key { get; }
        public string Title { get; }
        public string Place { get; }
        public bool HasCast { get; }
    }
}
