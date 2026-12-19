using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The rules of unity/Docs~/lead/ENGINE-ARCHITECTURE.md as checks (the engine/content split; ArchitectureTests.cs holds CORE-SEAMS.md's).
    /// Each rule is a function over text or types, tried on bad and good samples, then run on the tree.
    /// Where today's code breaks a rule there are two tests: a ratchet that passes on the recorded baseline and fails on anything new, and the
    /// strict rule, [Ignore]d with the refactor slice that makes it pass. A baseline only shrinks: an entry that no longer matches fails too.
    /// </summary>
    public class EngineArchitectureTests
    {
        // ---- where things are ---------------------------------------------------------------------------------------------------------------

        private static string CoreRoot => Path.Combine(SimFiles.Root, "Core");
        private static string HacsRoot => Path.GetDirectoryName(SimFiles.Root);
        private static string UnityRoot => Path.GetDirectoryName(Path.GetDirectoryName(HacsRoot));

        private sealed class SourceFile
        {
            public string Relative; // under Core/, forward slashes
            public string Source;
            public string Code; // comments and string contents blanked
            public List<string> Literals; // the string literals outside comments
            public string Module => Relative.IndexOf('/') < 0 ? "" : Relative.Substring(0, Relative.IndexOf('/'));
            // A table file: generated (.g.cs), or once generated and hand-owned since D57 (CONTENT-PACK.md section 5: its first line says so).
            public bool Generated => Relative.EndsWith(".g.cs", StringComparison.Ordinal) || Source.StartsWith("// Hand-owned since D57", StringComparison.Ordinal);
        }

        private static SourceFile Lexed(string relative, string source)
        {
            var file = new SourceFile { Relative = relative.Replace('\\', '/'), Source = source, Literals = new List<string>() };
            file.Code = Lex(source, file.Literals);
            return file;
        }

        private static List<SourceFile> CoreFiles()
        {
            string root = CoreRoot;
            var files = new List<SourceFile>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                files.Add(Lexed(path.Substring(root.Length + 1), File.ReadAllText(path)));
            return files;
        }

        /// <summary>Source with comments and the contents of string and char literals blanked (newlines kept); the string literals are added to <paramref name="literals"/>.</summary>
        private static string Lex(string s, List<string> literals)
        {
            var code = new StringBuilder(s.Length);
            int i = 0;
            void Blank(int from, int to) { for (int k = from; k < to && k < s.Length; k++) code.Append(s[k] == '\n' ? '\n' : ' '); }
            while (i < s.Length)
            {
                char c = s[i];
                char next = i + 1 < s.Length ? s[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    int end = s.IndexOf('\n', i);
                    if (end < 0) end = s.Length;
                    Blank(i, end);
                    i = end;
                }
                else if (c == '/' && next == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    end = end < 0 ? s.Length : end + 2;
                    Blank(i, end);
                    i = end;
                }
                else if (c == '"')
                {
                    bool verbatim = (i > 0 && s[i - 1] == '@') || (i > 1 && s[i - 1] == '$' && s[i - 2] == '@');
                    int at = i + 1;
                    var text = new StringBuilder();
                    while (at < s.Length)
                    {
                        if (verbatim && s[at] == '"' && at + 1 < s.Length && s[at + 1] == '"') { text.Append('"'); at += 2; continue; }
                        if (!verbatim && s[at] == '\\' && at + 1 < s.Length) { text.Append(s[at + 1]); at += 2; continue; }
                        if (s[at] == '"') break;
                        text.Append(s[at]);
                        at++;
                    }
                    literals.Add(text.ToString());
                    code.Append('"');
                    Blank(i + 1, at);
                    if (at < s.Length) code.Append('"');
                    i = at + 1;
                }
                else if (c == '\'')
                {
                    int end = next == '\\' ? s.IndexOf('\'', i + 3) : i + 2;
                    if (end < 0 || end >= s.Length || s[end] != '\'' || end - i > 8) { code.Append(c); i++; continue; }
                    code.Append('\'');
                    Blank(i + 1, end);
                    code.Append('\'');
                    i = end + 1;
                }
                else
                {
                    code.Append(c);
                    i++;
                }
            }
            return code.ToString();
        }

        [Test]
        public void LexBlanksCommentsAndKeepsTheStringLiterals()
        {
            SourceFile file = Lexed("Physics/X.cs", "var a = \"sumo\"; // \"maximus\"\n/* \"rags\" */ var b = @\"a\"\"b\"; char c = '\"'; var d = \"x\\\"y\"; var e = $\"k{a}\";");
            Assert.That(file.Literals, Is.EqualTo(new[] { "sumo", "a\"b", "x\"y", "k{a}" }));
            Assert.That(file.Code.Contains("sumo") || file.Code.Contains("maximus") || file.Code.Contains("rags"), Is.False);
            Assert.That(file.Code.Contains("var b ="), Is.True);
            Assert.That(file.Module, Is.EqualTo("Physics"));
            Assert.That(Lexed("Moves.cs", "").Module, Is.EqualTo(""));
        }

        // ---- rule 1: assemblies point one way ----------------------------------------------------------------------------------------------
        // Foundation < the engine < content < the game. An assembly of the simulation references only lower ones, and nothing of Unity.

        /// <summary>The simulation's assemblies and their layer (ENGINE-ARCHITECTURE.md, module map). Today only Hacs.Sim exists; the others come with slice R5.</summary>
        private static readonly string[] Layers = { "Hacs.Sim.Foundation", "Hacs.Sim", "Hacs.Content", "Hacs.Game" };

        private static int LayerOf(string assembly) => Array.IndexOf(Layers, assembly);

        private static IEnumerable<string> ReferenceViolations(string assembly, IEnumerable<string> references)
        {
            int layer = LayerOf(assembly);
            if (layer < 0) yield break;
            foreach (string reference in references)
            {
                int to = LayerOf(reference);
                if (to < 0) yield return assembly + " references " + reference + ": a simulation assembly references only simulation assemblies";
                else if (to >= layer) yield return assembly + " references " + reference + ": references point down (" + string.Join(" < ", Layers) + ")";
            }
        }

        private static string AsmdefName(string json) => Regex.Match(json, @"""name""\s*:\s*""([^""]+)""").Groups[1].Value;

        private static List<string> AsmdefReferences(string json)
        {
            Match list = Regex.Match(json, @"""references""\s*:\s*\[([^\]]*)\]");
            return Regex.Matches(list.Groups[1].Value, @"""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        }

        private static IEnumerable<string> AsmdefViolations(string path, string json)
        {
            string name = AsmdefName(json);
            bool underSim = path.Replace('\\', '/').Contains("/Hacs/Sim/");
            bool tests = name.EndsWith(".Tests", StringComparison.Ordinal);
            if (underSim && !tests && LayerOf(name) < 0) yield return name + " is under Hacs/Sim but is not in the module map (EngineArchitectureTests.Layers)";
            if (LayerOf(name) < 0) yield break;
            if (!Regex.IsMatch(json, @"""noEngineReferences""\s*:\s*true")) yield return name + " must set noEngineReferences: no Unity type in the simulation";
            foreach (string violation in ReferenceViolations(name, AsmdefReferences(json))) yield return violation;
        }

        [Test]
        public void AssemblyRule_BadAndGoodSamples()
        {
            string Asmdef(string name, string references, bool noEngine = true) =>
                "{ \"name\": \"" + name + "\", \"references\": [" + references + "], \"noEngineReferences\": " + (noEngine ? "true" : "false") + " }";
            const string sim = "C:/x/Assets/Hacs/Sim/Core/a.asmdef";
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "")), Is.Empty);
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "\"Hacs.Sim.Foundation\"")), Is.Empty);
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Content", "\"Hacs.Sim\", \"Hacs.Sim.Foundation\"")), Is.Empty);
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Game", "\"Hacs.Content\", \"Hacs.Sim\"")), Is.Empty);
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim.Tests", "\"Hacs.Sim\", \"Hacs.Content\"", false)), Is.Empty, "tests may see everything");
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "\"Hacs.Content\"")).Count(), Is.EqualTo(1), "the engine never references content");
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim.Foundation", "\"Hacs.Sim\"")).Count(), Is.EqualTo(1));
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Content", "\"Hacs.Game\"")).Count(), Is.EqualTo(1));
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "\"Hacs.Menu\"")).Count(), Is.EqualTo(1), "nor the presentation");
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "\"GUID:abc\"")).Count(), Is.EqualTo(1), "a reference is by name");
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim", "", false)).Count(), Is.EqualTo(1), "no Unity");
            Assert.That(AsmdefViolations(sim, Asmdef("Hacs.Sim.Scenarios", "")).Count(), Is.EqualTo(1), "an assembly the map does not know");
            Assert.That(AsmdefViolations("C:/x/Assets/Hacs/Menu/a.asmdef", Asmdef("Hacs.Menu.UI", "\"Hacs.Sim\", \"Hacs.GameAssets\"", false)), Is.Empty, "the layers above are not this rule's");
        }

        [Test]
        public void SimulationAssembliesReferenceOnlyLowerLayers_AsmdefsAndDotnetProjects()
        {
            string[] asmdefs = Directory.GetFiles(HacsRoot, "*.asmdef", SearchOption.AllDirectories);
            Assert.That(asmdefs.Any(path => AsmdefName(File.ReadAllText(path)) == "Hacs.Sim"), Is.True);
            Assert.That(asmdefs.SelectMany(path => AsmdefViolations(path, File.ReadAllText(path))), Is.Empty);

            // unity/dotnet-sim: the same assemblies as projects (a project is named as its assembly).
            var violations = new List<string>();
            string dotnetSim = Path.Combine(UnityRoot, "dotnet-sim");
            foreach (string path in Directory.GetFiles(dotnetSim, "*.csproj", SearchOption.AllDirectories))
            {
                string normal = path.Replace('\\', '/');
                if (normal.Contains("/bin/") || normal.Contains("/obj/")) continue;
                var references = Regex.Matches(File.ReadAllText(path), @"<ProjectReference\s+Include=""([^""]+)""").Cast<Match>()
                    .Select(m => Path.GetFileNameWithoutExtension(m.Groups[1].Value.Replace('\\', '/'))).ToList();
                violations.AddRange(ReferenceViolations(Path.GetFileNameWithoutExtension(path), references));
            }
            Assert.That(violations, Is.Empty);
        }

        // ---- rule 2: every folder is a module of the map -----------------------------------------------------------------------------------

        /// <summary>
        /// Core's folders: each is a module of ENGINE-ARCHITECTURE.md's map with the namespaces its files may declare. "Content" is the one
        /// content module and "Game" the one game module (until slice R5 gives each an assembly); every other is the engine's. Peoples is
        /// content that still sits in the engine's namespace (slice S4 moves it).
        /// </summary>
        private static readonly string[][] Modules =
        {
            new[] { "Foundation", "Hacs.Sim.Foundation" },
            new[] { "Records", "Hacs.Sim" },
            new[] { "Engine", "Hacs.Sim.Engine" },
            new[] { "Body", "Hacs.Sim.Body", "Hacs.Sim", "Hacs.Sim.Engine" },
            new[] { "Armour", "Hacs.Sim.Armour" },
            new[] { "Gear", "Hacs.Sim" },
            new[] { "Horses", "Hacs.Sim" },
            new[] { "Peoples", "Hacs.Sim" },
            new[] { "Physics", "Hacs.Sim.Physics", "Hacs.Sim", "Hacs.Sim.Engine" },
            new[] { "AI", "Hacs.Sim.AI" },
            new[] { "Moves", "Hacs.Sim" }, // slice R1 moves Core's root files here
            new[] { "Content", "Hacs.Content" }, // and any Hacs.Content.X: a game's data, roster and battles
            new[] { "Game", "Hacs.Game" }, // and any Hacs.Game.X: a game's modes and its boundary (sim.js)
            new[] { "", "Hacs.Sim" }, // files at Core's root: only the four below
        };

        /// <summary>The files at Core's root today (slice R1 moves them to Core/Moves/). No new file goes there.</summary>
        private static readonly string[] RootFiles = { "Moves.cs", "MovesTap.cs", "MovesTapData.cs", "MovesTypes.cs" };

        private static readonly Regex NamespaceLine = new Regex(@"^\s*namespace\s+([A-Za-z_][\w.]*)", RegexOptions.Multiline);

        private static IEnumerable<string> ModuleViolations(SourceFile file)
        {
            string[] module = Modules.FirstOrDefault(m => m[0] == file.Module);
            if (module == null)
            {
                yield return file.Relative + ": Core/" + file.Module + "/ is not a module of the map. Engine mechanism: name it in ENGINE-ARCHITECTURE.md and in Modules. A game's data, roster or battles: Core/Content/. A game's modes: Core/Game/";
                yield break;
            }
            if (file.Module == "" && Array.IndexOf(RootFiles, file.Relative) < 0) yield return file.Relative + ": no new file at Core's root; put it in its module's folder";
            foreach (Match match in NamespaceLine.Matches(file.Code))
            {
                string ns = match.Groups[1].Value;
                bool above = file.Module == "Content" || file.Module == "Game";
                bool allowed = above ? ns == module[1] || ns.StartsWith(module[1] + ".", StringComparison.Ordinal) : Array.IndexOf(module, ns, 1) >= 1;
                if (!allowed) yield return file.Relative + ": namespace " + ns + " is not one of Core/" + file.Module + "/ (" + string.Join(", ", module.Skip(1)) + ")";
            }
        }

        [Test]
        public void ModuleRule_BadAndGoodSamples()
        {
            Assert.That(ModuleViolations(Lexed("Physics/Solver.cs", "namespace Hacs.Sim.Physics { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("AI/Think.cs", "namespace Hacs.Sim.AI { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("Content/Scenarios/Scenarios.cs", "namespace Hacs.Content.Scenarios { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("Content/Cast.cs", "namespace Hacs.Content { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("Moves.cs", "namespace Hacs.Sim { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("Game/LastGate/LastGate.cs", "namespace Hacs.Game.LastGate { }")), Is.Empty);
            Assert.That(ModuleViolations(Lexed("Game/LastGate.cs", "namespace Hacs.Content { }")).Count(), Is.EqualTo(1), "a mode declares Hacs.Game");
            Assert.That(ModuleViolations(Lexed("AI/Content/Doctrine.cs", "namespace Hacs.Sim.AI.Content { }")).Count(), Is.EqualTo(1), "content has one home, Core/Content");
            Assert.That(ModuleViolations(Lexed("Scenarios/Scenarios.cs", "namespace Hacs.Sim.Scenarios { }")).Count(), Is.EqualTo(1), "a folder the map does not know");
            Assert.That(ModuleViolations(Lexed("Content/Cast.cs", "namespace Hacs.Sim { }")).Count(), Is.EqualTo(1), "content declares Hacs.Content");
            Assert.That(ModuleViolations(Lexed("AI/Think.cs", "namespace Hacs.Sim { }")).Count(), Is.EqualTo(1), "a new module's namespace is its folder");
            Assert.That(ModuleViolations(Lexed("Physics/Solver.cs", "namespace Hacs.Content { }")).Count(), Is.EqualTo(1), "the engine never declares into content");
            Assert.That(ModuleViolations(Lexed("Cast.cs", "namespace Hacs.Sim { }")).Count(), Is.EqualTo(1), "no new file at the root");
            Assert.That(ModuleViolations(Lexed("Physics/Solver.cs", "// namespace Hacs.Content\nnamespace Hacs.Sim.Physics { }")), Is.Empty, "comments are not code");
        }

        [Test]
        public void EveryCoreFolderIsAModuleOfTheMapAndDeclaresItsNamespaces()
        {
            List<SourceFile> files = CoreFiles();
            Assert.That(files.Count, Is.GreaterThan(100));
            Assert.That(files.SelectMany(ModuleViolations), Is.Empty);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slice R1 (move-only, after Track A merges) takes Moves*.cs off Core's root; slice R6 (names, after the port, the user's call) gives every folder one namespace: today Gear, Horses, Peoples, Records and Moves share Hacs.Sim, and Body/BodyModel*.cs, Physics/CrowdGridEngine.cs and Physics/Mounted.Seams.cs declare into another module's.")]
        public void Strict_EveryFolderDeclaresOneNamespaceAndCoreHasNoRootFiles()
        {
            var violations = new List<string>();
            foreach (SourceFile file in CoreFiles())
            {
                if (file.Module == "") { violations.Add(file.Relative + ": at Core's root"); continue; }
                string own = file.Module == "Content" ? "Hacs.Content" : file.Module == "Game" ? "Hacs.Game" : "Hacs.Sim." + file.Module;
                foreach (Match match in NamespaceLine.Matches(file.Code))
                    if (match.Groups[1].Value != own && !match.Groups[1].Value.StartsWith(own + ".", StringComparison.Ordinal)) violations.Add(file.Relative + ": namespace " + match.Groups[1].Value);
            }
            Assert.That(violations, Is.Empty);
        }

        // ---- rule 3: the engine never names content ----------------------------------------------------------------------------------------

        /// <summary>0 the engine, 1 content, 2 the game: a file names only its own level and those below.</summary>
        private static int Level(SourceFile file) => file.Module == "Game" ? 2 : file.Module == "Content" ? 1 : 0;

        private static bool IsContent(SourceFile file) => Level(file) > 0;

        private static readonly Regex TypeDeclaration = new Regex(@"\b(?:class|struct|interface|enum)\s+([A-Z]\w*)|\bdelegate\s+[\w<>\[\]?.,\s]+?\s+([A-Z]\w*)\s*\(");
        private static readonly Regex[] UpperNamespaceUse = { null, new Regex(@"\bHacs\s*\.\s*Content\b"), new Regex(@"\bHacs\s*\.\s*Game\b") };
        private static readonly string[] LevelNames = { "the engine", "Hacs.Content", "Hacs.Game" };

        private static List<string> DeclaredTypes(IEnumerable<SourceFile> files)
        {
            var names = new List<string>();
            foreach (SourceFile file in files)
                foreach (Match match in TypeDeclaration.Matches(file.Code))
                {
                    string name = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                    if (!names.Contains(name)) names.Add(name);
                }
            return names;
        }

        /// <summary>A file may not use the namespace of a level above its own (game above content above the engine) nor name a type declared there.</summary>
        private static IEnumerable<string> UpperUses(SourceFile file, IReadOnlyList<string>[] typesOfLevel)
        {
            for (int level = Level(file) + 1; level <= 2; level++)
            {
                if (UpperNamespaceUse[level].IsMatch(file.Code)) yield return file.Relative + ": names the " + LevelNames[level] + " namespace (game -> content -> engine, never back)";
                foreach (string type in typesOfLevel[level])
                    if (Regex.IsMatch(file.Code, @"(?<![\w.])" + Regex.Escape(type) + @"\b")) yield return file.Relative + ": names " + type + ", a type of " + LevelNames[level];
            }
        }

        private static IEnumerable<string> ContentUses(SourceFile engineFile, IReadOnlyList<string> contentTypes) =>
            UpperUses(engineFile, new IReadOnlyList<string>[] { null, contentTypes, new string[0] });

        [Test]
        public void EngineNeverNamesContent_BadAndGoodSamples()
        {
            var content = new[] { Lexed("Content/Scenarios/Scenarios.cs", "namespace Hacs.Content.Scenarios { public sealed class Scenario { } public static class HacsRoster { } public delegate Scenario MakeScenario(string key); }") };
            List<string> types = DeclaredTypes(content);
            Assert.That(types, Is.EqualTo(new[] { "Scenario", "HacsRoster", "MakeScenario" }));
            Assert.That(ContentUses(Lexed("Physics/Solver.cs", "namespace Hacs.Sim.Physics { class Solver { void Step(World world) { } } }"), types), Is.Empty);
            Assert.That(ContentUses(Lexed("Physics/Solver.cs", "// a Scenario makes the world\nclass Solver { string s = \"Scenario\"; int Scenarios; }"), types), Is.Empty, "comments, strings and longer names are not uses");
            Assert.That(ContentUses(Lexed("Physics/Solver.cs", "class Solver { double x = world.Scenario; }"), types), Is.Empty, "a member of that name is not the type");
            Assert.That(ContentUses(Lexed("Engine/Sim.cs", "using Hacs.Content.Scenarios;\nclass Sim { }"), types).Count(), Is.EqualTo(1));
            Assert.That(ContentUses(Lexed("Engine/Sim.cs", "class Sim { Hacs.Content.Scenarios.Scenario s; }"), types).Count(), Is.EqualTo(1));
            Assert.That(ContentUses(Lexed("Engine/Sim.cs", "class Sim { void Run(Scenario s) { } }"), types).Count(), Is.EqualTo(1));
            Assert.That(ContentUses(Lexed("AI/Think.cs", "class Think { object r = HacsRoster.All; }"), types).Count(), Is.EqualTo(1));
            var levels = new IReadOnlyList<string>[] { null, types, new[] { "LastGate" } };
            Assert.That(UpperUses(Lexed("Content/Cast.cs", "using Hacs.Sim.Engine;\nclass Cast { Scenario s; World w; }"), levels), Is.Empty, "content names itself and the engine");
            Assert.That(UpperUses(Lexed("Content/Cast.cs", "using Hacs.Game;\nclass Cast { }"), levels).Count(), Is.EqualTo(1), "content never names the game");
            Assert.That(UpperUses(Lexed("Content/Cast.cs", "class Cast { LastGate g; }"), levels).Count(), Is.EqualTo(1));
            Assert.That(UpperUses(Lexed("Physics/Solver.cs", "class Solver { LastGate g; }"), levels).Count(), Is.EqualTo(1), "nor does the engine");
            Assert.That(UpperUses(Lexed("Game/Sim.cs", "using Hacs.Content;\nclass SimBoundary { LastGate g; Scenario s; World w; }"), levels), Is.Empty, "the game names all three");
        }

        [Test]
        public void EngineNeverNamesContent_NoFileNamesANamespaceOrATypeOfALevelAboveItsOwn()
        {
            List<SourceFile> files = CoreFiles();
            var types = new IReadOnlyList<string>[] { null, DeclaredTypes(files.Where(f => Level(f) == 1)), DeclaredTypes(files.Where(f => Level(f) == 2)) };
            Assert.That(files.SelectMany(f => UpperUses(f, types)), Is.Empty);
        }

        // ---- rule 3, the legacy: content that is still inside the engine ----------------------------------------------------------------

        /// <summary>
        /// The registries whose keys are a game's own (the roster's weapons, kits, styles, breeds, battles, men). MOVES, DEFENCES, MATERIALS,
        /// body parts and armour kinds are the mechanisms' vocabulary and are not listed.
        /// </summary>
        private static readonly string[][] Registries =
        {
            new[] { "tables/weapons.json", "WEAPONS" }, new[] { "tables/weapons.json", "SHIELDS" }, new[] { "tables/weapons.json", "THROWABLES" },
            new[] { "tables/outfits.json", "OUTFITS" }, new[] { "tables/outfits.json", "FACTIONS" }, new[] { "tables/outfits.json", "HEADGEAR" },
            new[] { "moves.json", "STYLES" }, new[] { "tables/horses.json", "HORSES" }, new[] { "scenarios.json", "SCENARIOS" },
            new[] { "cast.json", "PERIOD_BUILD" },
        };

        /// <summary>A registry's file: tables/... the content pack's (K-PACK), else Sim/Data's.</summary>
        private static string RegistryText(string file) => file.StartsWith("tables/", StringComparison.Ordinal) ? DataFolder.Content().Read(file) : SimFiles.Read("Data", file);

        private static List<string> ContentKeys()
        {
            var keys = new List<string>();
            var seen = new OrderedSet<string>();
            void Add(string key) { if (!seen.Contains(key)) { seen.Add(key); keys.Add(key); } }
            foreach (string[] registry in Registries)
                foreach (KeyValuePair<string, DataNode> member in Data.Parse(RegistryText(registry[0]), registry[0])["tables"][registry[1]].Members) // js-for-of
                    Add(member.Key);
            foreach (DataNode warrior in Data.Parse(SimFiles.Read("Data", "roster.json"), "roster.json")["tables"]["WARRIORS"].Items) Add(warrior["key"].Text());
            return keys;
        }

        /// <summary>The content keys an engine file holds as string literals ("file|key"), generated files aside (their data moves with slice S3).</summary>
        private static IEnumerable<string> ContentKeyLiterals(SourceFile file, ICollection<string> keys)
        {
            if (IsContent(file) || file.Generated || file.Module == "Peoples") yield break;
            var found = new List<string>();
            foreach (string literal in file.Literals)
                if (keys.Contains(literal) && !found.Contains(literal)) { found.Add(literal); yield return file.Relative + "|" + literal; }
        }

        /// <summary>
        /// Today's content keys in engine code: "file | keys | what removes them". Ported exactly from the source, which mixes the two there
        /// (ENGINE-ARCHITECTURE.md, "Parity with structure"). "vocabulary" marks a word of a mechanism (a sound, an event, a part) that only
        /// coincides with a registry key and stays.
        /// </summary>
        private static readonly string[] KeyBaseline =
        {
            "AI/AiFns.Feet.cs | ringen handgun | S1: roles Styles.Wrestler (ai.js:2391 goForWeapon: a man who let his weapon fall to wrestle takes none up), Styles.Gun (ai.js:2418 goForWeapon: STYLES.handgun.ranged.flee, a gun's room)",
            "AI/AiFns.World.cs | brawler mix | S1: roles Strategies.Finishing (ai.js:871 chooseStrategy's finishing plans), Styles.Fallback (ai.js:2709, :2787 STYLES.mix)",
            "AI/DoctrineFns.Ride.cs | bow pike | vocabulary: pike, a rank's word (doctrine.js:133 RANK_PODS, rankUnit's middle word, not exported so not generated); bow, a list of the doctrine's picture (doctrine.js:409 gammaPrey's picture[kind], DOCTRINE.pods.gamma.order)",
            "Armour/Coverage.cs | plate | vocabulary: an armour kind (it is also a roster key)",
            "Engine/Tables.Wounds.cs | cataphract ironPagoda oyoroi | S2: armour kinds' make table to data",
            "Gear/Loadout.cs | armingSword flangedMace gladius mace macuahuitl saladin sayf templar | S2: loadout.js drawnStyle's table to data",
            "Gear/Outfits.Slots.cs | boxing plate | boxing: S1 role Outfits.Fallback; plate: vocabulary, an armour kind",
            "Gear/Outfits.cs | boxing headset ring | S1: roles Outfits.Fallback, Outfits.FallbackFaction; headset: S2",
            "Horses/HorsesFns.cs | machines primates warhorse | S1: roles Mounts.Horseless, Mounts.FallbackBreed (horses.js:190, :209)",
            "Moves.cs | boxing | S1: role Styles.Fallback (physics.js:319)",
            "Physics/Afflictions.cs |  | none left: AFFLICT.cold.dress's outfit keys (commodus hoplomachus joseonCivilian lorarius maximus mexicaElite mma monkeyFur murmillo rags retiarius secutor silverback sports sumo thraex; S2: to data, afflictions.js:73-76) are generated data since GT2: Physics/AfflictionsTables.g.cs (S3)",
            "Physics/Arms.cs | boxing | S1: role Styles.Fallback (armFighter physics.js:321-322)",
            "Physics/Arms.Hands.cs | mix | S1: role Styles.Fallback (rearm physics.js:711, the style of a man with nothing left to draw)",
            "Physics/Artillery.cs | matchlock | vocabulary: the sound's kind (artillery.js:370)",
            "Physics/Flame.cs | torch | torch: vocabulary (carriesLight.kind). FLAME.sidearm's handgun (flame.js:115, S1 role) is generated data since GT: Physics/FlameTables.g.cs (S3)",
            "Physics/Fighters.cs | boxing | S1: role Styles.Fallback (createFighter physics.js:180)",
            "Physics/Gaps.cs | cap | vocabulary: a helmet's part",
            "Physics/Hands.cs | dagger mix ringen | S1: roles Styles.Grappling (goToGrips physics.js:490 ringen), Styles.Fallback (changeHands :654 mix), Sidearms.Archer (sidearmKindOf :851 dagger)",
            "Physics/IntentDisplay.cs | boxing | S1: role Styles.Fallback (life.js:41 idleMotion's STYLES.boxing.idle)",
            "Physics/Mounted.Seat.cs | plate | vocabulary: a barding's kind",
            "Physics/Net.cs | tridentTwo | S1: role, the net-thrower's style after the cast (net.js:25)",
            "Physics/Props.cs | headset | S2: the prop's headgear key to data",
            "Physics/Ranged.cs | bow crossbow matchlock plate | vocabulary: the sound's kind (ranged.js:450, :1140); plate: the lead, 2026-12-09, A5a-null-2b: plate is the shot event's key, vocabulary, not content (ranged.js:1341)",
            "Physics/SoundLog.cs | plate | vocabulary: a covering, coveringAt's answer (audio/log.js:110, :113; it is also a roster key)",
            "Physics/Throwable.cs | frag | vocabulary: the wound event's weapon (throwable.js:289)",
            "Physics/Whip.cs | whip | vocabulary: the event's weapon (whip.js:183, :211)",
            "Physics/Worlds.cs | ring | vocabulary: the arena's key `ring` in its key log (createWorld's default floor, physics.js:2321)",
        };

        private static List<string> Baseline(string[] rows)
        {
            var entries = new List<string>();
            foreach (string row in rows)
            {
                string[] parts = row.Split('|');
                foreach (string key in parts[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) entries.Add(parts[0].Trim() + "|" + key);
            }
            return entries;
        }

        private static string Ratchet(string what, List<string> found, List<string> baseline)
        {
            var added = found.Where(entry => !baseline.Contains(entry)).ToList();
            var gone = baseline.Where(entry => !found.Contains(entry)).ToList();
            if (added.Count == 0 && gone.Count == 0) return null;
            return what + (added.Count > 0 ? "\n  new (bind it by a role or move it to data, ENGINE-ARCHITECTURE.md \"The content seam\"; if the source mixes them there, port it exactly and add it to the baseline with its seam slice):\n    " + string.Join("\n    ", added) : "")
                + (gone.Count > 0 ? "\n  no longer there (take it off the baseline):\n    " + string.Join("\n    ", gone) : "");
        }

        [Test]
        public void ContentKeyScan_BadAndGoodSamples()
        {
            var keys = new[] { "sumo", "matchlock" };
            Assert.That(ContentKeyLiterals(Lexed("Physics/X.cs", "if (k == \"sumo\") return 1; // \"matchlock\"\nvar s = \"sumoX\"; var t = \"sumo\";"), keys), Is.EqualTo(new[] { "Physics/X.cs|sumo" }));
            Assert.That(ContentKeyLiterals(Lexed("Content/X.cs", "var k = \"sumo\";"), keys), Is.Empty, "content names its own");
            Assert.That(ContentKeyLiterals(Lexed("Gear/WeaponsTables.g.cs", "var k = \"matchlock\";"), keys), Is.Empty, "generated data: slice S3");
            Assert.That(Ratchet("x", new List<string> { "a|1" }, new List<string> { "a|1" }), Is.Null);
            Assert.That(Ratchet("x", new List<string> { "a|1", "a|2" }, new List<string> { "a|1" }), Does.Contain("a|2"));
            Assert.That(Ratchet("x", new List<string>(), new List<string> { "a|1" }), Does.Contain("no longer there"));
            Assert.That(Baseline(new[] { "A.cs | x y | why" }), Is.EqualTo(new[] { "A.cs|x", "A.cs|y" }));
        }

        [Test]
        public void Ratchet_EngineCodeHoldsNoNewContentKey()
        {
            List<string> keys = ContentKeys();
            Assert.That(keys.Count, Is.GreaterThan(200));
            var found = CoreFiles().SelectMany(f => ContentKeyLiterals(f, keys)).ToList();
            Assert.That(Ratchet("Content keys as string literals in engine code.", found, Baseline(KeyBaseline)), Is.Null);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slices S1 (roles) and S2 (content-keyed tables to data) empty KeyBaseline's non-vocabulary rows; then this test lists the vocabulary words and runs.")]
        public void Strict_EngineCodeHoldsNoContentKey()
        {
            List<string> keys = ContentKeys();
            Assert.That(CoreFiles().SelectMany(f => ContentKeyLiterals(f, keys)), Is.Empty);
        }

        /// <summary>
        /// A tables class's members that are one item of a registry by name (weapons.js MATCHLOCK is WEAPONS.matchlock.shot): a field whose type
        /// is a registry's value type or the type of one of its parts. Returned as "Accessor.Member", the accessor being Tables' member.
        /// </summary>
        private static List<string> NamedItems(Type tables)
        {
            var named = new List<string>();
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public;
            var accessors = new List<KeyValuePair<string, Type>>();
            foreach (FieldInfo field in tables.GetFields(instance)) accessors.Add(new KeyValuePair<string, Type>(field.Name, field.FieldType));
            foreach (PropertyInfo property in tables.GetProperties(instance)) accessors.Add(new KeyValuePair<string, Type>(property.Name, property.PropertyType));
            foreach (KeyValuePair<string, Type> accessor in accessors)
            {
                if (!accessor.Value.Name.EndsWith("Tables", StringComparison.Ordinal)) continue;
                FieldInfo[] members = accessor.Value.GetFields(instance);
                var parts = new List<Type>();
                foreach (FieldInfo member in members)
                {
                    if (!member.FieldType.IsGenericType || member.FieldType.GetGenericTypeDefinition() != typeof(TableMap<>)) continue;
                    Type item = member.FieldType.GetGenericArguments()[0];
                    if (!typeof(TableRecord).IsAssignableFrom(item)) continue;
                    if (!parts.Contains(item)) parts.Add(item);
                    foreach (FieldInfo part in item.GetFields(instance))
                        if (typeof(TableRecord).IsAssignableFrom(part.FieldType) && !part.FieldType.IsGenericType && !parts.Contains(part.FieldType)) parts.Add(part.FieldType);
                }
                foreach (FieldInfo member in members)
                    if (parts.Contains(member.FieldType)) named.Add(accessor.Key + "." + member.Name);
            }
            return named;
        }

        private static IEnumerable<string> NamedItemUses(SourceFile file, IEnumerable<string> named)
        {
            if (IsContent(file) || file.Generated) yield break;
            foreach (string item in named)
                if (Regex.IsMatch(file.Code, @"\." + Regex.Escape(item).Replace(@"\.", @"\s*\.\s*") + @"\b")) yield return file.Relative + "|" + item;
        }

        /// <summary>Engine code that reaches for one named item of a registry: "file | Accessor.Member ... | what removes it".</summary>
        private static readonly string[] NamedItemBaseline =
        {
            "Body/Body.cs | Body.DefaultInputs | a role already (body.js DEFAULT_INPUTS): S3 keeps it as the pack's default inputs, not a preset by name",
            "Physics/Artillery.cs | Weapons.Matchlock | S1: role Artillery.ReferenceShot (artillery.js:150, :516, :537, :543)",
            "Physics/Whip.cs | Weapons.Whip | S1: role Ropes.Thong, the rope mechanism's own table (whip.js:11, :100, :120)",
        };

        [Test]
        public void NamedItemScan_FindsTheShotsAndTheirUses()
        {
            List<string> named = NamedItems(typeof(Hacs.Sim.Engine.Tables));
            Assert.That(named, Does.Contain("Weapons.Matchlock"));
            Assert.That(named, Does.Contain("Weapons.Crossbow"));
            Assert.That(named, Does.Not.Contain("Weapons.Weapons"), "the registry itself is the seam");
            Assert.That(named, Does.Not.Contain("Weapons.Gun"), "a mechanism's parameters are the engine's");
            Assert.That(NamedItemUses(Lexed("Physics/X.cs", "var m = t.Weapons.Matchlock; // t.Weapons.Crossbow"), named), Is.EqualTo(new[] { "Physics/X.cs|Weapons.Matchlock" }));
            Assert.That(NamedItemUses(Lexed("Physics/X.cs", "var m = t.Weapons.Weapons[key]; var s = spec.Shot;"), named), Is.Empty);
            Assert.That(NamedItemUses(Lexed("Content/X.cs", "var m = t.Weapons.Matchlock;"), named), Is.Empty);
        }

        [Test]
        public void Ratchet_EngineCodeReachesForNoNewNamedItem()
        {
            List<string> named = NamedItems(typeof(Hacs.Sim.Engine.Tables));
            var found = CoreFiles().SelectMany(f => NamedItemUses(f, named)).ToList();
            Assert.That(Ratchet("Named registry items in engine code.", found, Baseline(NamedItemBaseline)), Is.Null);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slice S1: Artillery's reference shot becomes a role the content pack binds; slice S3 then takes the named members off the engine's tables.")]
        public void Strict_EngineTablesHaveNoNamedItems()
        {
            Assert.That(NamedItems(typeof(Hacs.Sim.Engine.Tables)), Is.Empty);
        }

        /// <summary>Peoples is content in the engine's namespace: the engine files that name its types today.</summary>
        private static readonly string[] PeoplesBaseline =
        {
            "Engine/Tables.Peoples.cs | PeoplesTables | S4: the pack hands the engine a registry of PeopleSpec",
            "Engine/Tables.cs | PeoplesTables | S4",
        };

        [Test]
        public void Ratchet_NoNewEngineFileNamesAPeoplesType()
        {
            List<SourceFile> files = CoreFiles();
            List<string> types = DeclaredTypes(files.Where(f => f.Module == "Peoples"));
            Assert.That(types, Does.Contain("PeoplesTables"));
            var found = new List<string>();
            foreach (SourceFile file in files)
            {
                if (file.Module == "Peoples" || IsContent(file) || file.Generated) continue;
                foreach (string type in types)
                    if (Regex.IsMatch(file.Code, @"(?<![\w.])" + Regex.Escape(type) + @"\b")) found.Add(file.Relative + "|" + type);
            }
            Assert.That(Ratchet("Engine files naming a type of Core/Peoples.", found, Baseline(PeoplesBaseline)), Is.Null);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slice S3: the generators write a game's data to its pack (Sim/Data), not into the engine's .g.cs as a C# string.")]
        public void Strict_GeneratedEngineCodeEmbedsNoData()
        {
            Assert.That(CoreFiles().Where(f => f.Generated && !IsContent(f) && Regex.IsMatch(f.Code, @"\bconst\s+string\s+Json\b")).Select(f => f.Relative), Is.Empty);
        }

        // ---- rule 4: Foundation stands alone -----------------------------------------------------------------------------------------------

        private static readonly Regex HacsUse = new Regex(@"\bHacs\s*\.\s*(?:Sim\s*\.\s*(\w+)|(\w+))");

        private static IEnumerable<string> UsesOutside(SourceFile file, params string[] allowed)
        {
            foreach (Match match in HacsUse.Matches(file.Code))
            {
                string ns = match.Groups[1].Success ? "Hacs.Sim." + match.Groups[1].Value : "Hacs." + match.Groups[2].Value;
                if (ns == "Hacs.Sim" || Array.IndexOf(allowed, ns) >= 0) continue;
                yield return file.Relative + ": " + ns;
            }
        }

        [Test]
        public void FoundationNamesNoOtherModule()
        {
            Assert.That(UsesOutside(Lexed("Foundation/X.cs", "using Hacs.Sim.Engine;\nnamespace Hacs.Sim.Foundation { }"), "Hacs.Sim.Foundation").Count(), Is.EqualTo(1));
            Assert.That(UsesOutside(Lexed("Foundation/X.cs", "namespace Hacs.Sim.Foundation { Hacs.Content.X y; }"), "Hacs.Sim.Foundation").Count(), Is.EqualTo(1));
            List<SourceFile> foundation = CoreFiles().Where(f => f.Module == "Foundation").ToList();
            Assert.That(foundation.Count, Is.GreaterThan(6));
            Assert.That(foundation.SelectMany(f => UsesOutside(f, "Hacs.Sim.Foundation")), Is.Empty);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slice R1 (after Track A): JsValue and JsKind move from Core/Engine to Foundation, so the table records (Core/Records) rest on Foundation alone and the two can become the assembly Hacs.Sim.Foundation (slice R5).")]
        public void Strict_RecordsRestOnFoundationAlone()
        {
            Assert.That(CoreFiles().Where(f => f.Module == "Records").SelectMany(f => UsesOutside(f, "Hacs.Sim.Foundation")), Is.Empty);
        }

        // ---- rule 6: the presentation reaches the simulation through the contract --------------------------------------------------------
        // ENGINE-ARCHITECTURE.md section 9.2. The contract (slice K1) does not exist yet, so today this is a ratchet on which of the engine's
        // namespaces the viewer and the menu name: no new one, and no new file reaching into the body or the physics.

        private static readonly string[] PresentationFolders = { "Viewer", "Menu", "GameAssets" };

        /// <summary>The engine's namespaces the presentation names today ("folder|namespace").</summary>
        private static readonly string[] PresentationNamespaceBaseline =
        {
            "Viewer|Hacs.Sim", "Viewer|Hacs.Sim.Foundation", "Viewer|Hacs.Sim.Engine", "Viewer|Hacs.Sim.Body", "Viewer|Hacs.Sim.Physics",
            // Menu.Setup (lane U-S0: the setup screens' sim readers, assembly Hacs.Menu.Setup -> Hacs.Sim, Hacs.Menu): its code names the game layer
            // only (Hacs.Game.Host, Hacs.Content); its tests (Menu/Setup/Tests) build the content and check the readers by their own doors.
            "Menu|Hacs.Sim", "Menu|Hacs.Sim.Foundation", "Menu|Hacs.Sim.Engine", "Menu|Hacs.Sim.Body", "Menu|Hacs.Sim.AI",
        };

        /// <summary>The presentation's files that reach into the engine's inner modules today: "file | namespaces | what removes it".</summary>
        private static readonly string[] PresentationInnerBaseline =
        {
            "Viewer/Armour/Loft/ArmourPipeline.cs | Hacs.Sim.Body | K1: the rig's build and proportions come through the contract",
            "Viewer/Editor/UnitSheets.cs | Hacs.Sim.Body | K1: the men's dress and proportions come through the contract",
            "Viewer/Head/HelmetLooks.cs | Hacs.Sim.Body | K1",
            "Viewer/Kit/HandsFeetDress.cs | Hacs.Sim.Body | K1",
            "Viewer/Land/EnvLie.cs | Hacs.Sim.Physics | K1: the ground a place lies on is the contract's",
            "Viewer/Tests/ArmourFeatureTests.cs | Hacs.Sim.Body | K1",
            "Viewer/Tests/HelmetLooksTests.cs | Hacs.Sim.Body | K1",
            "Viewer/Tests/HorseTackRosterTests.cs | Hacs.Sim.Body | K1",
            "Menu/Setup/Tests/MusterRequestTests.cs | Hacs.Sim.Body | K1: a test writes the men of a muster as the menu's hand-back carries them",
            "Menu/Setup/Tests/SetupFixture.cs | Hacs.Sim.AI | K1: a test makes the content as the live host does",
            "Menu/Setup/Tests/SetupViewModelTests.cs | Hacs.Sim.Body | K1: a test prices a man as the army's price list does",
            "Menu/Setup/Tests/FaceSculptTests.cs | Hacs.Sim.Body | K1: a test reads a made face as the host's BodyLook.ReadMade does, to prove the sculpt reaches the fight",
        };

        private static readonly Regex SimNamespaceUse = new Regex(@"\bHacs\s*\.\s*(Sim|Content|Game)(?:\s*\.\s*([A-Z]\w*))?");
        private static readonly string[] EngineNamespaces = { "Foundation", "Engine", "Body", "Armour", "Physics", "AI", "Tests" };

        /// <summary>The simulation namespaces a presentation file names (Hacs.Sim.P.Pelvis is the namespace Hacs.Sim: P is a type).</summary>
        private static List<string> SimNamespaces(string code)
        {
            var found = new List<string>();
            foreach (Match match in SimNamespaceUse.Matches(code))
            {
                string ns = "Hacs." + match.Groups[1].Value;
                if (match.Groups[1].Value == "Sim" && match.Groups[2].Success && Array.IndexOf(EngineNamespaces, match.Groups[2].Value) >= 0) ns += "." + match.Groups[2].Value;
                if (!found.Contains(ns)) found.Add(ns);
            }
            return found;
        }

        [Test]
        public void PresentationScan_BadAndGoodSamples()
        {
            Assert.That(SimNamespaces(Lexed("Viewer/X.cs", "using Hacs.Sim;\nusing Hacs.Sim.Engine;\n// using Hacs.Sim.AI;\nclass X { int p = Hacs.Sim.P.Pelvis; double r = Hacs.Sim.Foundation.JsMath.Sqrt(2); }").Code),
                Is.EqualTo(new[] { "Hacs.Sim", "Hacs.Sim.Engine", "Hacs.Sim.Foundation" }));
            Assert.That(SimNamespaces(Lexed("Viewer/X.cs", "using Hacs.Game;\nusing Hacs.Menu.UI;\nusing Hacs.Menu;").Code), Is.EqualTo(new[] { "Hacs.Game" }));
        }

        [Test]
        public void Ratchet_PresentationNamesNoNewEngineNamespaceAndNoNewFileReachesIntoBodyOrPhysics()
        {
            var namespaces = new List<string>();
            var inner = new List<string>();
            foreach (string folder in PresentationFolders)
            {
                string root = Path.Combine(HacsRoot, folder);
                if (!Directory.Exists(root)) continue;
                foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                {
                    string relative = folder + "/" + path.Substring(root.Length + 1).Replace('\\', '/');
                    foreach (string ns in SimNamespaces(Lexed(relative, File.ReadAllText(path)).Code))
                    {
                        if (!namespaces.Contains(folder + "|" + ns)) namespaces.Add(folder + "|" + ns);
                        if (ns != "Hacs.Sim" && ns != "Hacs.Sim.Foundation" && ns != "Hacs.Sim.Engine" && ns != "Hacs.Content" && ns != "Hacs.Game") inner.Add(relative + "|" + ns);
                    }
                }
            }
            var newNamespaces = namespaces.Where(entry => Array.IndexOf(PresentationNamespaceBaseline, entry) < 0 && !entry.EndsWith("|Hacs.Content", StringComparison.Ordinal) && !entry.EndsWith("|Hacs.Game", StringComparison.Ordinal)).ToList();
            Assert.That(newNamespaces, Is.Empty, "the presentation names a namespace of the engine it did not before: reach the simulation through the game layer and, from slice K1, the contract");
            Assert.That(Ratchet("Presentation files reaching into the engine's inner modules.", inner, Baseline(PresentationInnerBaseline)), Is.Null);
        }

        [Test]
        [Ignore("ENGINE-ARCHITECTURE.md slice K1 (after parity): the contract assembly exists and the viewer, the menu and the sound name only it, the game and the content: no Hacs.Sim.Engine, Body or Physics, no Fighter or World.")]
        public void Strict_PresentationReachesTheSimulationOnlyThroughTheContract()
        {
            var violations = new List<string>();
            foreach (string folder in PresentationFolders)
            {
                string root = Path.Combine(HacsRoot, folder);
                if (!Directory.Exists(root)) continue;
                foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                    foreach (string ns in SimNamespaces(Lexed(path, File.ReadAllText(path)).Code))
                        if (ns.StartsWith("Hacs.Sim", StringComparison.Ordinal) && ns != "Hacs.Sim.Foundation") violations.Add(path + ": " + ns);
            }
            Assert.That(violations, Is.Empty);
        }

        // ---- rule 7: the solver does not know combat ---------------------------------------------------------------------------------------
        // ENGINE-ARCHITECTURE.md section 9.5. The solver's files (slice R1 gives them Physics/Solver/) and the combat modules' types they name
        // today. The skiing simulator takes the first without the second, so this list only shrinks (slice K3).

        private static readonly string[] SolverFiles =
        {
            "Physics/Solver.cs", "Physics/SolverPhases.cs", "Physics/SolverPending.cs", "Physics/Motors.cs", "Physics/Ground.cs", "Physics/Capsules.cs",
            "Physics/ParticleInfo.cs", "Physics/SupportLimit.cs", "Physics/Terrain.cs", "Physics/Footing.cs", "Physics/Gait.cs",
        };

        /// <summary>Files whose types are combat's: the rest of Physics but the config and the JS helpers, and Gear, Armour, Horses, AI.</summary>
        private static bool IsCombat(SourceFile file)
        {
            if (file.Module == "Gear" || file.Module == "Armour" || file.Module == "Horses" || file.Module == "AI") return true;
            if (file.Module != "Physics" || Array.IndexOf(SolverFiles, file.Relative) >= 0) return false;
            string name = file.Relative.Substring("Physics/".Length);
            return !name.StartsWith("Config", StringComparison.Ordinal) && !name.StartsWith("Js", StringComparison.Ordinal) && !name.StartsWith("Roots", StringComparison.Ordinal)
                && name != "Feet.cs" && name != "Balance.cs" && name != "Jump.cs" && name != "Press.cs" && !name.StartsWith("CrowdGrid", StringComparison.Ordinal);
        }

        private static readonly string[] SolverCombatBaseline = 
        {
            "Physics/Capsules.cs | BladesNeckCut | K3: a table of the wounds read in the capsules' file",
            "Physics/Footing.cs | Contacts CrashStriker | K3",
            "Physics/Ground.cs | OutfitDamageDealt FaceExit FieldWorks Knocks | K3: the ground's contact hands a blow to a hook the mechanisms fill",
            "Physics/Motors.cs | HeatFns Mounted Overdraft Timers | K3: muscle tone takes fatigue, heat and the seat as inputs",
            "Physics/SolverPending.cs | RiseForces Arms DiveRoll Fighters Rising Wounding IntentFns SoundLog | K3: the solver's one seam file; physics.js's solver calls point, STYLES[style], diveRollTarget, riseTarget, riseForces and the wounds' knock-outs (I1a wired them here, not in the solver's own files), and, since A8a, the solver's calls of onKnees (physics.js:6644, standingTargetInto under integrate: Motors.cs), startCrawl (physics.js:7421, fightFromGround: Solver.cs) and holdPoseVelocity (physics.js:5182, stepWorld's finish loop: SolverPhases.Finish, the next row, where K3 looks for it), and, since AUD-b, its soundDown and soundWound under world.ear (physics.js's fall, landing and broken joint: audio/log.js, SoundLog)",
            "Physics/SolverPhases.cs | Knocks Mounted WeaponPose | K3: the phases call the mechanisms; the calls move to the mechanisms' side of the step table",
        };

        [Test]
        public void Ratchet_TheSolverFilesNameNoNewCombatType()
        {
            List<SourceFile> files = CoreFiles();
            List<string> combat = DeclaredTypes(files.Where(IsCombat));
            List<string> own = DeclaredTypes(files.Where(f => !IsCombat(f)));
            var found = new List<string>();
            foreach (SourceFile file in files)
            {
                if (Array.IndexOf(SolverFiles, file.Relative) < 0) continue;
                foreach (string type in combat)
                    if (!own.Contains(type) && Regex.IsMatch(file.Code, @"(?<![\w.])" + Regex.Escape(type) + @"\b")) found.Add(file.Relative + "|" + type);
            }
            Assert.That(SolverFiles.All(name => files.Any(f => f.Relative == name)), Is.True, "a solver file moved: update SolverFiles");
            Assert.That(Ratchet("Combat types named by the solver's files.", found, Baseline(SolverCombatBaseline)), Is.Null);
        }

        // ---- rule 5: no static state, in content either ------------------------------------------------------------------------------------
        // ArchitectureTests.NoMutableStaticStateInHacsSim covers the Hacs.Sim namespaces; this closes the door beside it.

        private static IEnumerable<string> NamespaceAndStaticViolations(IEnumerable<Type> types)
        {
            foreach (Type type in types)
            {
                string ns = type.Namespace ?? "";
                bool sim = ns == "Hacs.Sim" || ns.StartsWith("Hacs.Sim.", StringComparison.Ordinal);
                bool content = ns == "Hacs.Content" || ns.StartsWith("Hacs.Content.", StringComparison.Ordinal) || ns == "Hacs.Game" || ns.StartsWith("Hacs.Game.", StringComparison.Ordinal);
                if (!sim && !content) { if (type.DeclaringType == null) yield return type.FullName + ": a type of the simulation is in Hacs.Sim (engine), Hacs.Content (a game's data) or Hacs.Game (its modes)"; continue; }
                if (!content) continue;
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsLiteral && !type.IsEnum && !(field.IsInitOnly && (field.FieldType.IsPrimitive || field.FieldType == typeof(string))))
                        yield return type.FullName + "." + field.Name + ": content and game code hold no static but a const or a readonly number or string (tables are built by the pack's Load and live on Tables; a mode's state lives on the World)";
            }
        }

        [Test]
        public void EveryTypeIsEngineOrContent_AndContentHoldsNoStaticState()
        {
            IEnumerable<Type> types = typeof(Rng).Assembly.GetTypes().Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)
                && !(t.DeclaringType != null && t.DeclaringType.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)));
            Assert.That(NamespaceAndStaticViolations(types), Is.Empty);
            Assert.That(NamespaceAndStaticViolations(new[] { typeof(StringBuilder) }).Count(), Is.EqualTo(1), "a type outside both namespaces is caught");
        }
    }
}
