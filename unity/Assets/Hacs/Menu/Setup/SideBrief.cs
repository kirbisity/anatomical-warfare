namespace Hacs.Menu.Setup
{
    /// <summary>One side as the side pick shows it (main.js labelSides): its leader, his faction, how many men it has. Plain data; the words are English, as the data has them.</summary>
    public sealed class SideBrief
    {
        public readonly string Lead, Faction;
        public readonly int Count;

        public SideBrief(string lead, string faction, int count)
        {
            Lead = lead ?? "";
            Faction = faction ?? "";
            Count = count;
        }
    }
}
