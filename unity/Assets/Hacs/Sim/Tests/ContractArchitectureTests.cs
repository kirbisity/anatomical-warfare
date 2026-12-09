using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The engine contract's two ratchets (the engine director's review 1, F4; ENGINE-ARCHITECTURE.md 9.2): the frame producer reaches the
    /// engine only through the contract, and the contract names no engine type. Keyed by namespace and assembly, not by file path, so K1's move
    /// of the contract (D1: Core/Contract) and any split of a file leave them standing:
    /// - the engine's types are the Hacs.Sim assembly's types in Hacs.Sim and its namespaces, Foundation's apart (reflection);
    /// - the contract is every source that declares a public `interface I…View` that implements none (BoutViews.cs, and a view added in a file of
    ///   its own: the arms', a missile's), and its types are the types declared there (the engine director's review 4, section 3, C3);
    /// - the producer is every source file that declares the namespace Hacs.Game.Frames (Core/Game/Frames today), and the body's shape it makes
    ///   the base records with (Hacs.Game.Shape, Core/Game/Shape: B2b), which reaches the engine through nothing at all.
    /// Each is a ratchet on a listed baseline (EngineArchitectureTests' form): a name new to it fails, and so does a baseline entry no longer
    /// found. (EngineArchitectureTests.cs is other lanes' file; this one is B2's.)
    /// </summary>
    public class ContractArchitectureTests
    {
        private static string CoreRoot => Path.Combine(SimFiles.Root, "Core");

        private sealed class SourceFile
        {
            public string Relative; // under Core/, forward slashes
            public string Code; // comments and string contents blanked
        }

        private static SourceFile Lexed(string relative, string source) => new SourceFile { Relative = relative.Replace('\\', '/'), Code = Lex(source) };

        private static List<SourceFile> CoreFiles()
        {
            string root = CoreRoot;
            var files = new List<SourceFile>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                files.Add(Lexed(path.Substring(root.Length + 1), File.ReadAllText(path)));
            return files;
        }

        /// <summary>Source with comments and the contents of string and char literals blanked (newlines kept): EngineArchitectureTests' lexer.</summary>
        private static string Lex(string s)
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
                    while (at < s.Length)
                    {
                        if (verbatim && s[at] == '"' && at + 1 < s.Length && s[at + 1] == '"') { at += 2; continue; }
                        if (!verbatim && s[at] == '\\' && at + 1 < s.Length) { at += 2; continue; }
                        if (s[at] == '"') break;
                        at++;
                    }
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

        // ---- what is the engine, the contract, the producer -----------------------------------------------------------------------------

        /// <summary>
        /// The types ENGINE-ARCHITECTURE.md's map (section 1, the Hacs.Sim.Foundation row) puts in Foundation that do not stand in its namespace
        /// yet: JsValue and its JsKind (Engine/JsValue.cs, namespace Hacs.Sim.Engine) and the table records (Records/, namespace Hacs.Sim), which
        /// R1 moves there. Foundation's, not the engine's: the contract and the producer may name them (a content record is read by its keys).
        /// </summary>
        private static string[] FoundationByTheMap() => new[] { "JsKind", "JsValue", "TableLinks", "TableMap", "TableRead", "TableRecord" };

        /// <summary>The engine's type names: the Hacs.Sim assembly's types in Hacs.Sim or a namespace under it, Foundation's apart (nested ones too).</summary>
        private static List<string> EngineTypes(Assembly sim)
        {
            var names = new List<string>();
            string[] foundation = FoundationByTheMap();
            foreach (Type type in sim.GetTypes())
            {
                string ns = type.Namespace ?? "";
                if (ns != "Hacs.Sim" && !ns.StartsWith("Hacs.Sim.", StringComparison.Ordinal)) continue;
                if (ns == "Hacs.Sim.Foundation" || ns.StartsWith("Hacs.Sim.Foundation.", StringComparison.Ordinal)) continue;
                if (type.DeclaringType == null && foundation.Contains(type.Name)) continue;
                if (type.Name.IndexOf('<') >= 0) continue; // compiler-made
                int tick = type.Name.IndexOf('`');
                string name = tick < 0 ? type.Name : type.Name.Substring(0, tick);
                if (!names.Contains(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static readonly Regex TypeDeclaration = new Regex(@"\b(?:class|struct|interface|enum)\s+([A-Z]\w*)");
        private static readonly Regex NamespaceLine = new Regex(@"^\s*namespace\s+([A-Za-z_][\w.]*)", RegexOptions.Multiline);

        private static List<string> Declared(IEnumerable<SourceFile> files)
        {
            var names = new List<string>();
            foreach (SourceFile file in files)
                foreach (Match match in TypeDeclaration.Matches(file.Code))
                    if (!names.Contains(match.Groups[1].Value)) names.Add(match.Groups[1].Value);
            return names;
        }

        /// <summary>A view: a public interface named I…View that implements none (RACE's implementations are classes; a view that extended another
        /// would be a second face of it, not a view of its own).</summary>
        private static readonly Regex ContractView = new Regex(@"\bpublic\s+interface\s+(I\w*View)\b(?!\s*(?:<[^>]*>\s*)?:)");

        /// <summary>
        /// The contract: the file that declares `interface IBoutView`, and every file declaring a view (ContractView) that the contract's files name,
        /// to the closure: Engine/BoutViews.cs, and a second file of views it reaches (the arms', Engine/ArmsViews.cs; a missile's). A view no
        /// contract file reaches is not the contract's: an engine seam that happens to be named a view (Physics/TableDuel.cs IPerceptionView, the
        /// table duel's handle on ai.js perceptionOf) stays an engine type, so the producer naming it fails ratchet (i).
        /// </summary>
        private static List<SourceFile> Contract(IEnumerable<SourceFile> files)
        {
            List<SourceFile> all = files.ToList();
            var views = new List<(string name, SourceFile file)>();
            foreach (SourceFile file in all)
                foreach (Match match in ContractView.Matches(file.Code)) views.Add((match.Groups[1].Value, file));
            var contract = all.Where(file => Regex.IsMatch(file.Code, @"\binterface\s+IBoutView\b")).ToList();
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var view in views)
                {
                    if (contract.Contains(view.file)) continue;
                    if (!contract.Any(file => Regex.IsMatch(file.Code, @"\b" + view.name + @"\b"))) continue;
                    contract.Add(view.file);
                    grew = true;
                }
            }
            return all.Where(contract.Contains).ToList();
        }

        /// <summary>The producer: the files that declare the namespace Hacs.Game.Frames, or Hacs.Game.Shape (the body's shape the producer reads).</summary>
        private static List<SourceFile> Producer(IEnumerable<SourceFile> files) =>
            files.Where(file => NamespaceLine.Matches(file.Code).Cast<Match>().Any(m => m.Groups[1].Value == "Hacs.Game.Frames" || m.Groups[1].Value == "Hacs.Game.Shape")).ToList();

        /// <summary>
        /// Each engine type a file names as a type (bare, or qualified by Hacs.Sim's namespaces), as "file|Type"; `own` (the contract's and the
        /// scanned code's own types) never counts. A bare name counts where a type stands: after `new`, `is`, `as`, an opening `&lt;` or inside
        /// `( )` (a cast, typeof), or before a member access, an array's `[]`, a generic's closing `&gt;` or a declared name. So a member that
        /// shares an engine type's name (a field `Kind`, a method `Head(`, an initialiser's `Place =`) is not taken for the type.
        /// </summary>
        private static IEnumerable<string> EngineNames(SourceFile file, IEnumerable<string> engine, ICollection<string> own)
        {
            foreach (string type in engine)
            {
                if (own.Contains(type)) continue;
                string name = Regex.Escape(type);
                string bare = @"(?<![\w.])" + name + @"\b";
                bool asType = Regex.IsMatch(file.Code, @"(?:(?<=\bnew\s+)|(?<=\bis\s+)|(?<=\bas\s+)|(?<=<))" + bare)
                    || Regex.IsMatch(file.Code, @"(?<=\(\s*)" + bare + @"(?=\s*\))")
                    || Regex.IsMatch(file.Code, bare + @"(?=\s*(?:\.\s*[A-Za-z_]|\[\s*\]|>|\?\s*[A-Za-z_]|[A-Za-z_]))");
                if (asType || Regex.IsMatch(file.Code, @"\bHacs\s*\.\s*Sim(?:\s*\.\s*\w+)*?\s*\.\s*" + name + @"\b"))
                    yield return file.Relative + "|" + type;
            }
        }

        /// <summary>The names found, as "Type" (the baseline is by type, not by file: a split of a file moves no row).</summary>
        private static List<string> Found(IEnumerable<SourceFile> files, IEnumerable<string> engine, ICollection<string> own) =>
            files.SelectMany(file => EngineNames(file, engine, own)).Select(entry => entry.Substring(entry.IndexOf('|') + 1)).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();

        private static string Ratchet(string what, List<string> found, string[] baseline)
        {
            var added = found.Where(entry => !baseline.Contains(entry)).ToList();
            var gone = baseline.Where(entry => !found.Contains(entry)).ToList();
            if (added.Count == 0 && gone.Count == 0) return null;
            return what + (added.Count > 0 ? "\n  new (read it through a view of the contract, BoutViews.cs; a fact a second core could give, or an optional one):\n    " + string.Join("\n    ", added) : "")
                + (gone.Count > 0 ? "\n  no longer named (take it off the baseline):\n    " + string.Join("\n    ", gone) : "");
        }

        // ---- the baselines ----------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The engine types the producer names beyond the contract (F4 (i)): `SimEvent` (the event stream, K2's), `P` (the Rig's particle
        /// order: the Rig is shared, 9.1), `Tables` and `MoveSpec` (a spec type and its tables, 9.2 bullet 1: HrplFeel's windup and duration;
        /// the crowd's keys read OUTFITS' kits and designs by their keys), and `NotPortedException` (the port's stop for a record not ported
        /// yet: it goes when the producer is whole).
        /// </summary>
        private static string[] ProducerBaseline() => new[] { "MoveSpec", "NotPortedException", "P", "SimEvent", "Tables" };

        /// <summary>The engine types the contract names (F4 (ii)): `SimEvent` (IBoutView.Events: K2 replaces it with the contract's own event).</summary>
        private static string[] ContractBaseline() => new[] { "SimEvent" };

        // ---- the rules, on samples ----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheScans_BadAndGoodSamples()
        {
            var engine = new[] { "Fighter", "World", "P", "SimEvent" };
            var own = new List<string> { "IFighterView" };
            SourceFile bad = Lexed("Game/Frames/X.cs", "namespace Hacs.Game.Frames { class X { int A(IFighterView v) => ((Fighter)v).Id; Hacs.Sim.Engine.World w; } }");
            Assert.That(EngineNames(bad, engine, own), Is.EqualTo(new[] { "Game/Frames/X.cs|Fighter", "Game/Frames/X.cs|World" }));
            SourceFile good = Lexed("Game/Frames/Y.cs", "namespace Hacs.Game.Frames { class Y { // Fighter in a comment\n string s = \"World\"; int B(IFighterView v) => v.Id + P.Head; double C(object o) => o.World; } }");
            Assert.That(EngineNames(good, engine, own), Is.EqualTo(new[] { "Game/Frames/Y.cs|P" }));
            // A member sharing an engine type's name is not the type; each place a type stands is.
            var named = new[] { "Kind", "Head", "Place", "Arena" };
            SourceFile members = Lexed("Game/Frames/Z.cs", "class Z { public string Kind; static int Head(int x) => x; object M() => new Q { Place = 1 }; int N() => Head(2); string O(Z z) => z.Kind; static Z Arena(int a) => null; }");
            Assert.That(EngineNames(members, named, own), Is.Empty);
            foreach (string use in new[] { "Kind k;", "var a = new Kind();", "if (o is Kind) {}", "var b = o as Kind;", "var c = (Kind)o;", "List<Kind> d;", "Kind[] e;", "Kind? f = null;", "int g = Kind.Size;", "void H(Kind k) {}" })
                Assert.That(EngineNames(Lexed("Game/Frames/U.cs", "class U { " + use + " }"), named, own), Is.EqualTo(new[] { "Game/Frames/U.cs|Kind" }), use);
            Assert.That(Producer(new[] { bad, good, Lexed("Game/BoutSetup.cs", "namespace Hacs.Game { }") }).Select(f => f.Relative), Is.EqualTo(new[] { "Game/Frames/X.cs", "Game/Frames/Y.cs" }));
            Assert.That(Contract(new[] { bad, Lexed("Engine/BoutViews.cs", "namespace Hacs.Sim.Engine { public interface IBoutView { } }") }).Select(f => f.Relative), Is.EqualTo(new[] { "Engine/BoutViews.cs" }));
            // (C3: the contract is IBoutView's file and every file of public views (implementing none) that it reaches, not only the one file)
            var views = new[]
            {
                Lexed("Engine/BoutViews.cs", "namespace Hacs.Sim.Engine { public interface IBoutView { IHeldView H { get; } } public interface IHeldView { IWieldView W { get; } } }"),
                Lexed("Engine/ArmsViews.cs", "namespace Hacs.Sim.Engine { public interface IWieldView\n { IGripView G { get; } } }"),
                Lexed("Engine/GripViews.cs", "namespace Hacs.Sim.Engine { public interface IGripView { } }"),
                Lexed("Engine/Views.cs", "namespace Hacs.Sim.Engine { public sealed partial class World : IBoutView { ISeamView S; } }"),
                Lexed("Physics/Seam.cs", "namespace Hacs.Sim.Physics { public interface ISeamView { } }"),
                Lexed("Engine/Wider.cs", "namespace Hacs.Sim.Engine { public interface IWiderView : IBoutView { } }"),
                Lexed("Engine/Hidden.cs", "namespace Hacs.Sim.Engine { interface IHiddenView { } }"),
                Lexed("Engine/Said.cs", "namespace Hacs.Sim.Engine { // public interface ISaidView { }\n class Said { string s = \"public interface IStringView { }\"; } }"),
            };
            Assert.That(Contract(views).Select(f => f.Relative), Is.EqualTo(new[] { "Engine/BoutViews.cs", "Engine/ArmsViews.cs", "Engine/GripViews.cs" }));
            Assert.That(Ratchet("r", new List<string> { "P", "World" }, new[] { "P", "Tables" }), Does.Contain("World").And.Contain("Tables"));
            Assert.That(Ratchet("r", new List<string> { "P" }, new[] { "P" }), Is.Null);
        }

        // ---- the rules, on the tree ---------------------------------------------------------------------------------------------------------

        [Test]
        public void Ratchet_TheProducerReachesTheEngineOnlyThroughTheContract()
        {
            List<SourceFile> files = CoreFiles();
            List<SourceFile> producer = Producer(files);
            List<SourceFile> contract = Contract(files);
            Assert.That(producer, Is.Not.Empty, "no file declares Hacs.Game.Frames");
            Assert.That(contract, Is.Not.Empty, "no file declares a view of the contract");
            // (the contract's types and the producer's own never count: a producer type that shares an engine type's name is its own)
            List<string> found = Found(producer, EngineTypes(typeof(World).Assembly), Declared(contract).Concat(Declared(producer)).ToList());
            TestContext.WriteLine("the producer (" + string.Join(", ", producer.Select(f => f.Relative)) + ") names: " + string.Join(", ", found));
            string problem = Ratchet("the frame producer names engine types beyond the contract", found, ProducerBaseline());
            Assert.That(problem, Is.Null, problem);
        }

        [Test]
        public void Ratchet_TheContractNamesNoEngineType()
        {
            List<SourceFile> contract = Contract(CoreFiles());
            Assert.That(contract.Select(f => f.Relative), Does.Contain("Engine/BoutViews.cs"), "the contract is found where IBoutView is declared");
            List<string> declared = Declared(contract);
            Assert.That(declared, Does.Contain("IFighterView").And.Contain("ShieldFace"), "the contract's types are found where IBoutView is declared");
            List<string> found = Found(contract, EngineTypes(typeof(World).Assembly), declared);
            TestContext.WriteLine("the contract (" + string.Join(", ", contract.Select(f => f.Relative)) + ") declares " + string.Join(", ", declared) + "; names: " + string.Join(", ", found));
            string problem = Ratchet("the contract names engine types", found, ContractBaseline());
            Assert.That(problem, Is.Null, problem);
        }
    }
}
