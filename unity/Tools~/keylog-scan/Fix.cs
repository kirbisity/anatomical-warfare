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
}
