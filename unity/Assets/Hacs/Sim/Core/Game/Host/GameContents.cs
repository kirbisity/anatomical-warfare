// The game's content made from the sim's data files alone, as the live host makes it (LiveHostData) but without a host: what a setup screen needs
// to list armies, price them and put them on the ground (Menu/Setup/SetupDesk), so the menu names no engine type to make it.
using System;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Game.Host
{
    public static class GameContents
    {
        /// <summary>The content made from <paramref name="readData"/> (a file of the sim's Data by its name).</summary>
        public static GameContent Load(Func<string, string> readData)
        {
            if (readData == null) throw new ArgumentNullException(nameof(readData));
            Tables t = HacsPack.LoadTables(readData);
            AiData ai = AiData.Load(readData);
            var scenarios = new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()), BakedFloors.Load());
            return new GameContent(t, ai, readData, scenarios);
        }
    }
}
