using System;
using System.Globalization;
using System.IO;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    /// <summary>Finds the Sim folder (Core, Data, Tests/Golden) from the Unity project root or from unity/dotnet-sim's output, and reads golden files.</summary>
    internal static class SimFiles
    {
        public static string Root { get; } = Find();

        public static string Read(params string[] parts) => File.ReadAllText(Path.Combine(Root, Path.Combine(parts)));

        /// <summary>A golden file's tables (written by Tools~/golden/run.mjs).</summary>
        public static DataNode Golden(string name) => Data.Parse(Read("Tests", "Golden", name + ".json"), name + ".json")["tables"];

        /// <summary>
        /// A golden double, "&lt;JS text&gt; &lt;bits hex&gt;": the text must parse (on this runtime) to the bits, and the bits are returned. A NaN
        /// has no payload in JS, so every NaN is one value (the bits of double.NaN).
        /// </summary>
        public static long Bits(DataNode node)
        {
            string[] parts = node.Text().Split(' ');
            long bits = long.Parse(parts[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            double fromText = Js.ParseNumber(parts[0]);
            if (Canonical(fromText) != Canonical(BitConverter.Int64BitsToDouble(bits))) throw new FormatException(node.Path + ": " + parts[0] + " does not parse to bits " + parts[1]);
            return Canonical(fromText);
        }

        public static double Double(DataNode node) => BitConverter.Int64BitsToDouble(Bits(node));

        public static long Canonical(double x) => double.IsNaN(x) ? BitConverter.DoubleToInt64Bits(double.NaN) : BitConverter.DoubleToInt64Bits(x);

        private static string Find()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    foreach (string root in new[] { dir.FullName, Path.Combine(dir.FullName, "unity") })
                    {
                        string candidate = Path.Combine(root, "Assets", "Hacs", "Sim");
                        if (Directory.Exists(candidate)) return candidate;
                    }
                }
            }
            throw new DirectoryNotFoundException("Assets/Hacs/Sim not found above " + AppContext.BaseDirectory);
        }
    }
}
