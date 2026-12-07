using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A game's tables written into the engine's code (ENGINE-ARCHITECTURE.md section 3, "a number keyed by a game's items is a TableMap in the
    /// pack"; slice S2): a TableMap built in engine code from literal keys, not read from the pack's data. Slice SURF's two (audio/surface.js
    /// PLACE_SURFACE, keyed by the pack's places, and STYLE_SURFACE, keyed by its stages' drawn styles) are generated so (Tools~/gen-surface.mjs),
    /// as scratchpad engine-review/REVIEW-1.md 3.2 rules, and stand on this ratchet's baseline until S2 moves them to the pack. Kept apart from
    /// EngineArchitectureTests.cs (another lane's file); its form: a rule tried on samples, then a ratchet on the tree that fails on a new entry and
    /// on an entry gone.
    /// </summary>
    public class SurfaceArchitectureTests
    {
        private static string CoreRoot => Path.Combine(SimFiles.Root, "Core");

        /// <summary>`Member = new TableMap&lt;V&gt;(new[] { ...`: a table's keys written as code.</summary>
        private static readonly Regex LiteralTable = new Regex(@"(\w+)\s*=\s*new\s+TableMap\s*<[^>]+>\s*\(\s*new\s*(?:string\s*)?\[\s*\]\s*\{");

        /// <summary>The tables a file builds from literal keys, as "file|member" (Content/ aside: a game's own code may hold its own tables).</summary>
        private static IEnumerable<string> LiteralTables(string relative, string source)
        {
            relative = relative.Replace('\\', '/');
            if (relative.StartsWith("Content/", StringComparison.Ordinal)) yield break;
            foreach (Match match in LiteralTable.Matches(source)) yield return relative + "|" + match.Groups[1].Value;
        }

        /// <summary>Today's game tables written into the engine: "file | members | what removes them".</summary>
        private static readonly string[] LiteralTableBaseline =
        {
            "Physics/SurfaceTables.g.cs | StyleSurface PlaceSurface | S2: audio/surface.js's tables (STYLE_SURFACE by a stage's drawn style, PLACE_SURFACE by place) to the pack's data, read as TableMap<string>; Physics/Surface.cs's lookups unchanged",
        };

        private static List<string> Baseline(string[] rows)
        {
            var entries = new List<string>();
            foreach (string row in rows)
            {
                string[] parts = row.Split('|');
                foreach (string member in parts[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) entries.Add(parts[0].Trim() + "|" + member);
            }
            return entries;
        }

        [Test]
        public void GameTablesInEngineCode_BadAndGoodSamples()
        {
            Assert.That(LiteralTables("Physics/X.g.cs", "public readonly TableMap<string> Names = new TableMap<string>(\n  new[] { \"a\" },\n  new[] { \"b\" }, null);"), Is.EqualTo(new[] { "Physics/X.g.cs|Names" }));
            Assert.That(LiteralTables("Physics\\X.cs", "var m = new TableMap<double>(new string[] { \"a\" }, new[] { 1.0 }, null);"), Is.EqualTo(new[] { "Physics/X.cs|m" }));
            Assert.That(LiteralTables("Body/X.cs", "return Keep(a, new TableMap<string>(keys, values, undefinedKeys));"), Is.Empty, "a table copied from another (its keys data's) is not one");
            Assert.That(LiteralTables("Gear/X.g.cs", "KitRide = TableMap<string>.Read(v, links, read);"), Is.Empty, "a table read from the pack's data is not one");
            Assert.That(LiteralTables("Content/X.cs", "var m = new TableMap<string>(new[] { \"a\" }, new[] { \"b\" }, null);"), Is.Empty, "content holds its own");
            Assert.That(Baseline(new[] { "A.cs | X Y | why" }), Is.EqualTo(new[] { "A.cs|X", "A.cs|Y" }));
        }

        [Test]
        public void Ratchet_NoNewGameTableInEngineCode()
        {
            string root = CoreRoot;
            var found = new List<string>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                found.AddRange(LiteralTables(path.Substring(root.Length + 1), File.ReadAllText(path)));
            List<string> baseline = Baseline(LiteralTableBaseline);
            var added = found.Where(entry => !baseline.Contains(entry)).ToList();
            var gone = baseline.Where(entry => !found.Contains(entry)).ToList();
            Assert.That(added, Is.Empty, "a game's table built in engine code from literal keys: read it from the pack (ENGINE-ARCHITECTURE.md \"The content seam\"), or, ported exactly as the source mixes them, add it to the baseline with its seam slice");
            Assert.That(gone, Is.Empty, "no longer there: take it off the baseline");
        }
    }
}
