namespace Hacs.Menu
{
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
