// A5a-null-2 (A5a-null's scan, made a tool): the key log's first writes in Hacs.Sim's core, listed, and held as a gate.
//
// Why. A JS `o.k = v` adds k to o's keys, last, when o lacks it. The port keeps that order on the key-logged classes (Engine/JsKeyLog.cs: World,
// Fighter, Intent, Weapon ..., the IJsKeyLogged ones) by a log call beside the assignment (JsSet, JsSetUndefined, JsDelete, JsKeysFrom). A plain
// C# assignment with no log call is saved after every logged key (in the census' order), not where the source added it. One step from a record
// cannot show it; a fight chained across two such writes does (W2a's chain; A5a-null's cold and poseOwed).
//
// What it lists (Roslyn, the SDK's own, on unity/Assets/Hacs/Sim/Core, generated files aside):
//   - every write (`=`, `??=`) to a public field of a key-logged class whose census key is optional ([Js(Optional = true)]: the key comes and
//     goes with the fight's history), with no log call on the same receiver and key among the statements beside it (two before, four after, in
//     the same block or switch section): a value or nullish first write;
//   - every write that may be nullish (null, default, JsValue.Null or .Undefined, a conditional or a `??=` that may give one: any value but a
//     plain one) to a field of a census class that keeps no key log ([JsKeys], not IJsKeyLogged): a loaded object's null on a key its row
//     lacks writes no key, and an `= undefined` on a key holding a value writes null (A5a-null's finding 2).
// Each row: file:line, class, field, key, the value's kind, the method, the nearest `<file>.js:<line>` cited above it, the code.
//
// The gate. baseline.tsv beside this file holds the rows of the tree it was written on, each with its verdict (why it is left: a write the
// source does not make, a row for part 2, another lane's file). --check scans again and fails when a row appears that the baseline lacks,
// rows matched by file, class, key, method and code, not by line (an edit above a row does not move it). Rows gone pass and are counted:
// the count can only fall (--write lowers the baseline, each row kept keeping its verdict).
//
//   dotnet run -c Release --project "unity/Tools~/keylog-scan" -- --check        the gate: exit 1 on a row the baseline lacks
//   dotnet run -c Release --project "unity/Tools~/keylog-scan" -- --write        the baseline again (verdicts kept by row)
//   dotnet run -c Release --project "unity/Tools~/keylog-scan" -- --all <out.tsv> [<js.tsv>]
//       every write to a census class's field, logged or not, and the JS's own `.k = null`, `.k = undefined`, `delete ....k` of the keys the
//       C# writes (src/**/*.js), to read each row against
//   dotnet run -c Release --project "unity/Tools~/keylog-scan" -- --fix <decisions.tsv>
//       each line `site<TAB>key<TAB>call<TAB>field` (call: JsSet, JsSetUndefined, JsDelete): `<receiver>.<call>("<key>");` put after the
//       write of <field> on that line (Fix.cs)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hacs.Tools.KeyLogScan
{
    /// <summary>One write to a census class's field.</summary>
    internal sealed class Row
    {
        public string File;
        public int Line;
        public string Class;
        public string Field;
        public string Key;
        public bool Logged;
        public bool Optional;
        public bool Undefined;
        public string Rhs;
        public string Log;
        public string Method;
        public string Cites;
        public string Code;
        public string Verdict = "";

        public string Site => File + ":" + Line;

        /// <summary>A row's identity in the baseline: its file, class, key, method and code (whitespace folded), not its line.</summary>
        public string Identity => string.Join("\u0001", File, Class, Key, Method, Program.Fold(Code));

        /// <summary>Whether the gate holds this row (the two kinds the header lists).</summary>
        public bool Gated => Log.Length == 0 && (Logged ? Optional : Rhs != "value" && Rhs != "value??" && Rhs != "value?.");
    }

    internal static class Program
    {
        private const string Header = "site\tclass\tfield\tkey\tkind\trhs\tmethod\tcites\tcode\tverdict";

        public static int Main(string[] args)
        {
            string root = FindRoot();
            if (root == null)
            {
                Console.Error.WriteLine("keylog-scan: no unity/Assets/Hacs/Sim/Core above the current directory or the tool");
                return 2;
            }
            string core = Path.Combine(root, "unity", "Assets", "Hacs", "Sim", "Core");
            string baseline = Path.Combine(root, "unity", "Tools~", "keylog-scan", "baseline.tsv");
            string mode = args.Length > 0 ? args[0] : "--check";
            if (mode == "--fix") return Fixer.Run(core, args[1]);
            List<Row> rows = Scan(core, out int errors, out HashSet<string> keys);
            if (errors > 0)
            {
                // A write whose receiver does not bind is not seen: a compile error would hide rows, so it fails the run.
                Console.Error.WriteLine("keylog-scan: " + errors + " compile error(s) in Core under the scan's compilation; no row is trusted");
                return 2;
            }
            switch (mode)
            {
                case "--all":
                    System.IO.File.WriteAllLines(args[1], new[] { "site\tclass\tfield\tkey\tlogged\toptional\tundefined\trhs\tlog\tmethod\tcites\tcode" }
                        .Concat(rows.Select(r => string.Join("\t", r.Site, r.Class, r.Field, r.Key, r.Logged ? "logged" : "-", r.Optional ? "opt" : "-",
                            r.Undefined ? "und" : "-", r.Rhs, r.Log.Length == 0 ? "NOLOG" : r.Log, r.Method, r.Cites, r.Code))));
                    Console.WriteLine("keylog-scan: " + rows.Count + " writes to census fields, " + rows.Count(r => r.Log.Length == 0) + " with no log call beside them, "
                        + rows.Count(r => r.Gated) + " the gate holds -> " + args[1]);
                    if (args.Length > 2) JsWrites(Path.Combine(root, "src"), keys, args[2]);
                    return 0;
                case "--write":
                    return Write(rows.Where(r => r.Gated).ToList(), baseline);
                case "--check":
                    return Check(rows.Where(r => r.Gated).ToList(), baseline);
                default:
                    Console.Error.WriteLine("keylog-scan: --check | --write | --all <out.tsv> [<js.tsv>] | --fix <decisions.tsv>");
                    return 2;
            }
        }

        public static string Fold(string code) => Regex.Replace(code, @"\s+", " ").Trim();

        private static string FindRoot()
        {
            foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                    if (Directory.Exists(Path.Combine(dir.FullName, "unity", "Assets", "Hacs", "Sim", "Core"))) return dir.FullName;
            return null;
        }

        // ---- the scan --------------------------------------------------------------------------------------------------------------------

        private static readonly HashSet<string> LogCalls = new HashSet<string> { "JsSet", "JsSetUndefined", "JsDelete", "JsKeysFrom" };
        private static readonly Regex JsRef = new Regex(@"([\w/]+\.js):(\d+)");

        private static List<Row> Scan(string core, out int errors, out HashSet<string> keysSeen)
        {
            string[] files = Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(System.IO.File.ReadAllText(f), parse, f)).ToList();
            var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p)).ToList();
            var comp = CSharpCompilation.Create("keylogscan", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var diagnostics = comp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            errors = diagnostics.Count;
            foreach (var d in diagnostics.Take(10)) Console.Error.WriteLine("  " + d);
            INamedTypeSymbol logged = comp.GetTypeByMetadataName("Hacs.Sim.Engine.IJsKeyLogged");
            if (logged == null) throw new InvalidOperationException("Hacs.Sim.Engine.IJsKeyLogged not found");
            bool IsLogged(INamedTypeSymbol t) => t.AllInterfaces.Contains(logged, SymbolEqualityComparer.Default);
            bool Bound(INamedTypeSymbol t) => t != null && (t.GetAttributes().Any(a => a.AttributeClass?.Name == "JsKeysAttribute") || IsLogged(t));

            // The log helpers: a method whose body makes a log call with a key it is handed (Intent.Keys.cs Key(intent, key), Weapon's
            // Logged(key, undefined)), so a call of one with the write's key beside the write logs it as a log call itself does.
            var helpers = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
            foreach (var tree in trees)
            {
                var model = comp.GetSemanticModel(tree);
                foreach (var method in tree.GetRoot().DescendantNodes().Where(n => n is MethodDeclarationSyntax || n is LocalFunctionStatementSyntax))
                {
                    bool logs = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(inv => inv.Expression is MemberAccessExpressionSyntax call
                        && LogCalls.Contains(call.Name.Identifier.Text) && inv.ArgumentList.Arguments.Any(a => a.Expression is IdentifierNameSyntax));
                    if (logs && model.GetDeclaredSymbol(method) is IMethodSymbol symbol) helpers.Add(symbol);
                }
            }

            var rows = new List<Row>();
            keysSeen = new HashSet<string>();
            foreach (var tree in trees)
            {
                string rel = Path.GetRelativePath(core, tree.FilePath).Replace('\\', '/');
                if (rel.EndsWith(".g.cs", StringComparison.Ordinal)) continue;
                var model = comp.GetSemanticModel(tree);
                foreach (var asg in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
                {
                    if (!asg.IsKind(SyntaxKind.SimpleAssignmentExpression) && !asg.IsKind(SyntaxKind.CoalesceAssignmentExpression)) continue;
                    if (asg.Parent is InitializerExpressionSyntax) continue; // a new object's initializer: its making, not a write
                    if (model.GetSymbolInfo(asg.Left).Symbol is not IFieldSymbol field || field.IsStatic || field.DeclaredAccessibility != Accessibility.Public) continue;
                    var owner = field.ContainingType;
                    if (!Bound(owner)) continue;
                    var (key, opt, und) = KeyOf(field);
                    string receiver = asg.Left is MemberAccessExpressionSyntax ma ? ma.Expression.ToString() : "this";
                    int line = asg.GetLocation().GetLineSpan().StartLinePosition.Line;
                    rows.Add(new Row
                    {
                        File = rel,
                        Line = line + 1,
                        Class = owner.Name,
                        Field = field.Name,
                        Key = key,
                        Logged = IsLogged(owner),
                        Optional = opt,
                        Undefined = und,
                        Rhs = asg.IsKind(SyntaxKind.CoalesceAssignmentExpression) ? "??=" : Kind(asg.Right),
                        Log = LogBeside(asg, receiver, key, model, helpers),
                        Method = asg.FirstAncestorOrSelf<LocalFunctionStatementSyntax>()?.Identifier.Text ?? asg.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.Text
                            ?? asg.FirstAncestorOrSelf<ConstructorDeclarationSyntax>()?.Identifier.Text ?? asg.FirstAncestorOrSelf<PropertyDeclarationSyntax>()?.Identifier.Text ?? "?",
                        Cites = Near(tree, line),
                        Code = Fold(asg.ToString()),
                    });
                    keysSeen.Add(key);
                }
            }
            return rows;
        }

        private static (string key, bool opt, bool und) KeyOf(IFieldSymbol f)
        {
            var js = f.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "JsAttribute");
            string key = js != null && js.ConstructorArguments.Length > 0 && js.ConstructorArguments[0].Value is string k ? k : char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1);
            bool opt = js?.NamedArguments.Any(n => n.Key == "Optional" && n.Value.Value is true) ?? false;
            bool und = js?.NamedArguments.Any(n => n.Key == "Undefined" && n.Value.Value is true) ?? false;
            return (key, opt, und);
        }

        private static string Kind(ExpressionSyntax e)
        {
            e = e is ParenthesizedExpressionSyntax p ? p.Expression : e;
            if (e is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.NullLiteralExpression)) return "null";
            if (e is LiteralExpressionSyntax d && d.IsKind(SyntaxKind.DefaultLiteralExpression)) return "default";
            string t = e.ToString();
            if (t == "JsValue.Null") return "JsNull";
            if (t == "JsValue.Undefined") return "JsUndefined";
            if (e is ConditionalExpressionSyntax c)
            {
                string a = Kind(c.WhenTrue), b = Kind(c.WhenFalse);
                return a == "value" && b == "value" ? "value" : "cond(" + a + "|" + b + ")";
            }
            if (e is BinaryExpressionSyntax bin && bin.IsKind(SyntaxKind.CoalesceExpression)) return "value??";
            if (e.DescendantNodesAndSelf().OfType<ConditionalAccessExpressionSyntax>().Any()) return "value?.";
            return "value";
        }

        /// <summary>
        /// The log calls on the same receiver and key in the statements beside the write (two before to four after, in its block or switch
        /// section): JsSet, JsSetUndefined, JsDelete, JsKeysFrom on the receiver, or a log helper handed the key and the receiver (or on it).
        /// </summary>
        private static string LogBeside(AssignmentExpressionSyntax asg, string receiver, string key, SemanticModel model, HashSet<IMethodSymbol> helpers)
        {
            var stmt = asg.FirstAncestorOrSelf<StatementSyntax>();
            IEnumerable<StatementSyntax> near = stmt == null ? Array.Empty<StatementSyntax>() : new[] { stmt };
            if (stmt?.Parent is BlockSyntax block)
            {
                int at = block.Statements.IndexOf(stmt);
                near = block.Statements.Skip(Math.Max(0, at - 2)).Take(7);
            }
            else if (stmt?.Parent is SwitchSectionSyntax sec)
            {
                int at = sec.Statements.IndexOf(stmt);
                near = sec.Statements.Skip(Math.Max(0, at - 2)).Take(7);
            }
            string log = "";
            foreach (var s in near)
                foreach (var inv in s.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                {
                    var lits = inv.ArgumentList.Arguments.Select(a => a.Expression).OfType<LiteralExpressionSyntax>().Select(l => l.Token.ValueText).ToList();
                    if (!lits.Contains(key)) continue;
                    if (inv.Expression is MemberAccessExpressionSyntax call && LogCalls.Contains(call.Name.Identifier.Text))
                    {
                        if (call.Expression.ToString() == receiver || receiver == "this") log += (log.Length > 0 ? "," : "") + call.Name.Identifier.Text;
                        continue;
                    }
                    if (model.GetSymbolInfo(inv).Symbol is not IMethodSymbol target || !helpers.Contains(target.OriginalDefinition)) continue;
                    bool on = receiver == "this" || (inv.Expression is MemberAccessExpressionSyntax m && m.Expression.ToString() == receiver)
                        || inv.ArgumentList.Arguments.Any(a => a.Expression.ToString() == receiver);
                    if (on) log += (log.Length > 0 ? "," : "") + target.Name;
                }
            // A write inside a log helper that logs, on the same receiver, the key it is handed (Intent.Keys.cs SetHand: the field picked by a
            // switch on the key, then `intent.JsSet(key)`).
            SyntaxNode method = asg.FirstAncestorOrSelf<SyntaxNode>(n => n is MethodDeclarationSyntax || n is LocalFunctionStatementSyntax);
            if (log.Length == 0 && method != null && model.GetDeclaredSymbol(method) is IMethodSymbol self && helpers.Contains(self))
            {
                bool handed = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(inv => inv.Expression is MemberAccessExpressionSyntax call
                    && LogCalls.Contains(call.Name.Identifier.Text) && call.Expression.ToString() == receiver
                    && inv.ArgumentList.Arguments.Any(a => a.Expression is IdentifierNameSyntax id && self.Parameters.Any(p => p.Name == id.Identifier.Text)));
                if (handed) log = "helper(" + self.Name + ")";
            }
            return log;
        }

        private static string Near(SyntaxTree tree, int line)
        {
            var lines = tree.GetText().Lines;
            for (int i = line; i >= 0 && i > line - 80; i--)
            {
                var mm = JsRef.Matches(lines[i].ToString());
                if (mm.Count > 0) return mm[mm.Count - 1].Value + (i == line ? "" : " (@-" + (line - i) + ")");
            }
            return "";
        }

        // ---- the baseline ------------------------------------------------------------------------------------------------------------------

        private static string KindOf(Row r) => r.Logged ? "first write" : "nullish, no log";

        private static List<Row> Read(string baseline)
        {
            var rows = new List<Row>();
            if (!System.IO.File.Exists(baseline)) return rows;
            foreach (string text in System.IO.File.ReadAllLines(baseline).Skip(1))
            {
                if (text.Length == 0) continue;
                string[] c = text.Split('\t');
                int colon = c[0].LastIndexOf(':');
                rows.Add(new Row
                {
                    File = c[0].Substring(0, colon),
                    Line = int.Parse(c[0].Substring(colon + 1)),
                    Class = c[1],
                    Field = c[2],
                    Key = c[3],
                    Rhs = c[5],
                    Method = c[6],
                    Cites = c[7],
                    Code = c[8],
                    Verdict = c.Length > 9 ? c[9] : "",
                });
            }
            return rows;
        }

        private static int Write(List<Row> rows, string baseline)
        {
            var verdicts = new Dictionary<string, Queue<string>>();
            foreach (var old in Read(baseline))
            {
                if (!verdicts.TryGetValue(old.Identity, out var q)) verdicts[old.Identity] = q = new Queue<string>();
                q.Enqueue(old.Verdict);
            }
            foreach (var r in rows)
                if (verdicts.TryGetValue(r.Identity, out var q) && q.Count > 0) r.Verdict = q.Dequeue();
            System.IO.File.WriteAllText(baseline, string.Join("\n", new[] { Header }.Concat(rows.Select(r =>
                string.Join("\t", r.Site, r.Class, r.Field, r.Key, KindOf(r), r.Rhs, r.Method, r.Cites, r.Code, r.Verdict)))) + "\n");
            Console.WriteLine("keylog-scan: baseline written, " + rows.Count + " rows (" + rows.Count(r => r.Logged) + " first writes on key-logged classes, "
                + rows.Count(r => !r.Logged) + " nullish writes on classes with no key log), " + rows.Count(r => r.Verdict.Length == 0) + " with no verdict");
            return 0;
        }

        private static int Check(List<Row> rows, string baseline)
        {
            if (!System.IO.File.Exists(baseline))
            {
                Console.WriteLine("keylog-scan: no baseline (" + baseline + "); --write makes it");
                return 1;
            }
            List<Row> held = Read(baseline);
            var left = new Dictionary<string, int>();
            foreach (var old in held) left[old.Identity] = left.TryGetValue(old.Identity, out int n) ? n + 1 : 1;
            var fresh = new List<Row>();
            foreach (var r in rows)
            {
                if (left.TryGetValue(r.Identity, out int n) && n > 0) left[r.Identity] = n - 1;
                else fresh.Add(r);
            }
            int gone = left.Values.Sum();
            foreach (var r in fresh)
                Console.WriteLine("NEW " + r.Site + "  " + r.Class + "." + r.Key + " (" + KindOf(r) + ", " + r.Rhs + ") in " + r.Method + ": " + r.Code
                    + (r.Cites.Length > 0 ? "   [" + r.Cites + "]" : ""));
            if (fresh.Count > 0)
            {
                Console.WriteLine("keylog-scan: " + fresh.Count + " write(s) the baseline lacks: log each where the source adds the key (JsSet after `o.k = v`, "
                    + "JsSetUndefined, JsDelete), or, where the source makes no such write, say why in the baseline (--write, then the verdict column)");
                Console.WriteLine("keylog-scan --check: FAILED, " + fresh.Count + " new row(s); " + rows.Count + " rows, baseline " + held.Count);
                return 1;
            }
            Console.WriteLine("keylog-scan --check: up to date, " + rows.Count + " rows (baseline " + held.Count + (gone > 0 ? ", " + gone + " gone since: --write lowers it" : "") + ")");
            return 0;
        }

        // ---- the JS's own nullish writes, to read a row against ----------------------------------------------------------------------------

        private static void JsWrites(string src, HashSet<string> keysSeen, string outPath)
        {
            var jsRows = new List<string>();
            var asgRe = new Regex(@"\.(\w+)\s*=\s*(null|undefined)\b(?!\s*[=?])");
            var delRe = new Regex(@"\bdelete\s+[\w.\[\]'""]+\.(\w+)");
            foreach (var f in Directory.GetFiles(src, "*.js", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                string rel = Path.GetRelativePath(src, f).Replace('\\', '/');
                var lines = System.IO.File.ReadAllLines(f);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = lines[i];
                    int cmt = code.IndexOf("//", StringComparison.Ordinal);
                    if (cmt >= 0) code = code.Substring(0, cmt);
                    foreach (Match m in asgRe.Matches(code)) if (keysSeen.Contains(m.Groups[1].Value)) jsRows.Add(m.Groups[1].Value + "\t" + m.Groups[2].Value + "\t" + rel + ":" + (i + 1) + "\t" + lines[i].Trim());
                    foreach (Match m in delRe.Matches(code)) if (keysSeen.Contains(m.Groups[1].Value)) jsRows.Add(m.Groups[1].Value + "\tdelete\t" + rel + ":" + (i + 1) + "\t" + lines[i].Trim());
                }
            }
            System.IO.File.WriteAllLines(outPath, new[] { "key\tkind\tsite\tcode" }.Concat(jsRows.OrderBy(r => r, StringComparer.Ordinal)));
            Console.WriteLine("keylog-scan: " + jsRows.Count + " JS null/undefined/delete writes of those keys -> " + outPath);
        }
    }
}
