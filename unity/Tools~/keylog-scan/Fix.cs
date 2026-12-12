// The scan's fixer (A5a-null's): `--fix <decisions.tsv>`, each line `site<TAB>key<TAB>call<TAB>field` (site `<file under Core>:<line>`; call
// JsSet, JsSetUndefined or JsDelete), puts `<receiver>.<call>("<key>");` after the write of <field> on that line: on a line of its own (the
// write's indentation) where the write is a statement alone on its line(s) in a block, else after it on the same line. A write that is the body
// of an if, else or loop with no braces, or not a statement, is refused and listed (done by hand). Every row must still be read against its JS
// line first: a C# write the source does not make must not log.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hacs.Tools.KeyLogScan
{
    internal static class Fixer
    {
        public static int Run(string core, string decisions)
        {
            var rows = File.ReadAllLines(decisions).Where(l => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)).Select(l => l.Split('\t')).ToList();
            int done = 0, refused = 0;
            foreach (var byFile in rows.GroupBy(r => r[0].Substring(0, r[0].LastIndexOf(':'))))
            {
                string path = Path.Combine(core, byFile.Key);
                string text = File.ReadAllText(path);
                string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp9));
                var lines = tree.GetText().Lines;
                var edits = new List<(int at, string insert)>();
                foreach (var r in byFile)
                {
                    int line = int.Parse(r[0].Substring(r[0].LastIndexOf(':') + 1)) - 1;
                    string key = r[1], call = r[2], field = r[3];
                    var asg = tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(a => a.GetLocation().GetLineSpan().StartLinePosition.Line == line
                        && a.Left is MemberAccessExpressionSyntax m && m.Name.Identifier.Text == field).ToList();
                    if (asg.Count != 1)
                    {
                        Console.WriteLine("REFUSED " + r[0] + " " + key + ": " + asg.Count + " matching writes on the line");
                        refused++;
                        continue;
                    }
                    var a = asg[0];
                    string receiver = ((MemberAccessExpressionSyntax)a.Left).Expression.ToString();
                    if (a.Parent is not ExpressionStatementSyntax stmt || !(stmt.Parent is BlockSyntax || stmt.Parent is SwitchSectionSyntax))
                    {
                        Console.WriteLine("REFUSED " + r[0] + " " + key + ": not a statement of a block (" + a.Parent?.Kind() + " in " + a.Parent?.Parent?.Kind() + ")");
                        refused++;
                        continue;
                    }
                    string logCall = receiver + "." + call + "(\"" + key + "\");";
                    var startLine = lines.GetLineFromPosition(stmt.SpanStart);
                    var endLine = lines.GetLineFromPosition(stmt.Span.End);
                    string before = text.Substring(startLine.Start, stmt.SpanStart - startLine.Start);
                    string after = text.Substring(stmt.Span.End, endLine.End - stmt.Span.End);
                    if (before.Trim().Length == 0 && after.Trim().Length == 0) edits.Add((endLine.End, nl + before + logCall));
                    else edits.Add((stmt.Span.End, " " + logCall));
                    done++;
                }
                foreach (var (at, insert) in edits.OrderByDescending(e => e.at)) text = text.Insert(at, insert);
                File.WriteAllText(path, text);
            }
            Console.WriteLine(done + " inserted, " + refused + " refused");
            return refused;
        }
    }

    /// <summary>
    /// A5a-null-2b, commit B (DECISION-SETTER-LOG): `--delete [<list.tsv>]` deletes a hand `<receiver>.JsSet("<key>");` where the setter-logged
    /// property's setter has logged that write already, and only there: the statement is in a block (or switch section), and an earlier
    /// statement of the same block, within six, is `<receiver>.<Property> = <value>;` with the property gen-shape's for that key, the value
    /// proven not null by Roslyn (Program.NotNull), the key not one that can hold undefined ([Js(Undefined = true)]: a JsSet there also clears
    /// the undefined mark), and nothing between them names the receiver in an assignment's left side or calls JsDelete or JsSetUndefined with
    /// that key. The setter logs at the write, so the JsSet after it finds the key there and changes nothing: deleting it moves no record.
    /// `<list.tsv>` gets each deletion (site, key, the write).
    /// </summary>
    internal static class Deleter
    {
        public static int Run(string core, string listPath)
        {
            string[] files = Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parse, f)).ToList();
            var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p)).ToList();
            var comp = CSharpCompilation.Create("keylogdelete", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            int errors = comp.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error);
            if (errors > 0)
            {
                Console.Error.WriteLine("keylog-scan --delete: " + errors + " compile error(s) in Core; nothing deleted");
                return 2;
            }
            INamedTypeSymbol masked = comp.GetTypeByMetadataName("Hacs.Sim.Engine.IJsKeyMasked") ?? throw new InvalidOperationException("Hacs.Sim.Engine.IJsKeyMasked not found");
            var list = new List<string> { "site\tkey\twrite" };
            int deleted = 0;
            foreach (var tree in trees)
            {
                string rel = Path.GetRelativePath(core, tree.FilePath).Replace('\\', '/');
                if (rel.EndsWith(".g.cs", StringComparison.Ordinal) || tree.GetText().ToString().StartsWith("// Hand-owned since D57", StringComparison.Ordinal)) continue; // (a table file: generated, or hand-owned since D57)
                var model = comp.GetSemanticModel(tree);
                var spans = new List<(int start, int end)>();
                string text = tree.GetText().ToString();
                foreach (var stmt in tree.GetRoot().DescendantNodes().OfType<ExpressionStatementSyntax>())
                {
                    if (stmt.Expression is not InvocationExpressionSyntax inv || inv.Expression is not MemberAccessExpressionSyntax call || call.Name.Identifier.Text != "JsSet") continue;
                    if (inv.ArgumentList.Arguments.Count != 1 || inv.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax lit || !lit.IsKind(SyntaxKind.StringLiteralExpression)) continue;
                    string key = lit.Token.ValueText, receiver = call.Expression.ToString();
                    SyntaxList<StatementSyntax> siblings = stmt.Parent is BlockSyntax block ? block.Statements : stmt.Parent is SwitchSectionSyntax sec ? sec.Statements : default;
                    int at = siblings.IndexOf(stmt);
                    if (at < 0) continue;
                    string write = null;
                    for (int back = at - 1; back >= Math.Max(0, at - 6) && write == null; back--)
                    {
                        StatementSyntax before = siblings[back];
                        if (before is ExpressionStatementSyntax es && es.Expression is AssignmentExpressionSyntax asg && asg.IsKind(SyntaxKind.SimpleAssignmentExpression)
                            && asg.Left is MemberAccessExpressionSyntax left && left.Expression.ToString() == receiver
                            && model.GetSymbolInfo(left).Symbol is IPropertySymbol property && !property.IsStatic
                            && property.ContainingType.AllInterfaces.Contains(masked, SymbolEqualityComparer.Default))
                        {
                            IFieldSymbol storage = property.ContainingType.GetMembers("Stored" + property.Name).OfType<IFieldSymbol>().FirstOrDefault();
                            var js = storage?.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "JsAttribute");
                            string bound = js != null && js.ConstructorArguments.Length > 0 && js.ConstructorArguments[0].Value is string k ? k : null;
                            bool undefinedToo = js?.NamedArguments.Any(n => n.Key == "Undefined" && n.Value.Value is true) ?? true;
                            if (bound == key)
                            {
                                if (undefinedToo || !Program.NotNull(asg.Right, model)) break;
                                write = Program.Fold(asg.ToString());
                                for (int mid = back + 1; mid < at && write != null; mid++)
                                {
                                    string between = siblings[mid].ToString();
                                    if (siblings[mid].DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>().Any(a => a.Left.ToString() == receiver)
                                        || between.Contains("JsDelete(\"" + key + "\")") || between.Contains("JsSetUndefined(\"" + key + "\")")) write = null;
                                }
                                break;
                            }
                        }
                        // A statement naming the receiver's log otherwise (another JsSet is fine): stop looking further back past a reassignment.
                        if (before.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>().Any(a => a.Left.ToString() == receiver)) break;
                    }
                    if (write == null) continue;
                    // The statement, and its line where it stands alone on it.
                    var lines = tree.GetText().Lines;
                    var line = lines.GetLineFromPosition(stmt.SpanStart);
                    string lead = text.Substring(line.Start, stmt.SpanStart - line.Start), rest = text.Substring(stmt.Span.End, line.End - stmt.Span.End);
                    if (lead.Trim().Length == 0 && rest.Trim().Length == 0) spans.Add((line.Start, line.EndIncludingLineBreak));
                    // (A comment after it keeps its line and its indentation; after other code on its line, it goes with the space before it.)
                    else if (lead.Trim().Length == 0) spans.Add((stmt.SpanStart, stmt.Span.End + rest.Length - rest.TrimStart().Length));
                    else spans.Add((stmt.SpanStart - (lead.Length - lead.TrimEnd().Length), stmt.Span.End));
                    list.Add(rel + ":" + (line.LineNumber + 1) + "\t" + key + "\t" + write);
                    deleted++;
                }
                if (spans.Count == 0) continue;
                foreach (var (start, end) in spans.OrderByDescending(s => s.start)) text = text.Remove(start, end - start);
                File.WriteAllText(tree.FilePath, text);
            }
            if (listPath != null) File.WriteAllLines(listPath, list);
            Console.WriteLine("keylog-scan --delete: " + deleted + " hand JsSet call(s) deleted (a setter-logged write of a value proven not null before each)");
            return 0;
        }
    }
}
