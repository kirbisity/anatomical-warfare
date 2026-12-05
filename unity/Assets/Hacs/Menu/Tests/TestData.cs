using System;
using System.IO;

namespace Hacs.Menu.Tests
{
    /// <summary>Finds and reads the exported data (Assets/Hacs/Menu/Data), from the Unity project root or from unity/dotnet's output.</summary>
    internal static class TestData
    {
        private static readonly string Relative = Path.Combine("Assets", "Hacs", "Menu", "Data");

        public static string Directory { get; } = Find();

        public static string Read(string file) => File.ReadAllText(Path.Combine(Directory, file));

        /// <summary>A golden file the source's own code computed (Tests/Golden, written by unity/Tools~/export-menu-golden.mjs).</summary>
        public static string ReadGolden(string file) => File.ReadAllText(Path.Combine(Directory, "..", "Tests", "Golden", file));

        public static Strings LoadStrings(Lang lang) => Strings.FromJson(Read("ui-strings.json"), Read("names.json"), lang);

        public static MenuCatalog Catalog() => MenuCatalog.FromJson(Read("catalog.json"));

        private static string Find()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    foreach (string root in new[] { dir.FullName, Path.Combine(dir.FullName, "unity") })
                    {
                        string candidate = Path.Combine(root, Relative);
                        if (System.IO.Directory.Exists(candidate)) return candidate;
                    }
                }
            }
            throw new DirectoryNotFoundException("Assets/Hacs/Menu/Data not found above " + AppContext.BaseDirectory);
        }
    }
}
