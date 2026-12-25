using System;
using System.IO;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The game's content as a setup screen is handed it (Hacs.Game.Host.GameContent), made once from the sim's own data files
    /// (Assets/Hacs/Sim/Data) and the content pack, as the live host makes it (LiveHostData).
    /// </summary>
    internal static class SetupFixture
    {
        private static readonly Lazy<GameContent> Made = new Lazy<GameContent>(Make);

        public static GameContent Content => Made.Value;

        private static string SimData { get; } = FindSimData();

        public static string ReadData(string name) => File.ReadAllText(Path.Combine(SimData, name));

        /// <summary>The folder of the menu's exported data (Assets/Hacs/Menu/Data).</summary>
        public static string MenuDataPath => Path.GetFullPath(Path.Combine(SimData, "..", "..", "Menu", "Data"));

        /// <summary>A file of the menu's exported data (Assets/Hacs/Menu/Data), beside the sim's.</summary>
        public static string ReadMenuData(string name) => File.ReadAllText(Path.Combine(SimData, "..", "..", "Menu", "Data", name));

        private static GameContent Make()
        {
            Tables t = HacsPack.LoadTables(ReadData);
            AiData ai = AiData.Load(ReadData);
            var scenarios = new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()));
            return new GameContent(t, ai, ReadData, scenarios);
        }

        private static string FindSimData()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    foreach (string root in new[] { dir.FullName, Path.Combine(dir.FullName, "unity") })
                    {
                        string candidate = Path.Combine(root, "Assets", "Hacs", "Sim", "Data");
                        if (Directory.Exists(candidate)) return candidate;
                    }
                }
            }
            throw new DirectoryNotFoundException("Assets/Hacs/Sim/Data not found above " + AppContext.BaseDirectory);
        }
    }
}
