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
//     lacks writes no key, and an `= undefined` on a key holding a value writes null (A5a-null's finding 2);
//   A5a-null-2b (DECISION-SETTER-LOG: gen-shape makes a key-logged class's optional field a storage field `Stored<Name>` and a property whose
//   setter logs a value that is not null to a key the log lacks):
//   - every write to such a property whose value Roslyn does not prove not null (NotNull), with no log call beside: a null adds the key in
//     JS too, and only a hand JsSet logs it ("maybe-null, no log");
//   - every `new` of a key-logged class with no log made for it beside (JsKeysFrom on it, or its KeyLog set: JsKeyLog.Copy's), outside the
//     codec, which logs what it makes from rows ("made, no log");
//   - every use of such a storage field outside SnapshotCodec.cs (it binds and writes it) and the generated files (the property, the loaders):
//     a write there logs nothing ("storage access").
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
//   dotnet run -c Release --project "unity/Tools~/keylog-scan" -- --delete [<list.tsv>]
//       A5a-null-2b's commit B: each hand JsSet the setter-logged property's setter made redundant, deleted only where Roslyn proves the
//       value written before it not null (Fix.cs Deleter)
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
        /// <summary>A5a-null-2b's kinds: "setter" (a write to a setter-logged property), "making" (`new` of a key-logged class), "storage"
        /// (a setter-logged property's storage field named outside the codec); "" for a write to a field (the two kinds before).</summary>
        public string Sort = "";
        /// <summary>A setter write's right-hand side is proven not null (the setter logs it): no row of the gate.</summary>
        public bool NonNull;

        public string Site => File + ":" + Line;

        /// <summary>A row's identity in the baseline: its file, class, key, method and code (whitespace folded), not its line.</summary>
        public string Identity => string.Join("\u0001", File, Class, Key, Method, Program.Fold(Code));

        /// <summary>Whether the gate holds this row (the kinds the header lists).</summary>
        public bool Gated => Sort == "storage" || (Sort == "making" ? Log.Length == 0 : Sort == "setter" ? Log.Length == 0 && !NonNull
            : Log.Length == 0 && (Logged ? Optional : Rhs != "value" && Rhs != "value??" && Rhs != "value?."));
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
            if (mode == "--delete") return Deleter.Run(core, args.Length > 1 ? args[1] : null);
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
                    System.IO.File.WriteAllLines(args[1], new[] { "site\tclass\tfield\tkey\tlogged\toptional\tundefined\trhs\tlog\tmethod\tcites\tcode\tkind\tnonnull" }
                        .Concat(rows.Select(r => string.Join("\t", r.Site, r.Class, r.Field, r.Key, r.Logged ? "logged" : "-", r.Optional ? "opt" : "-",
                            r.Undefined ? "und" : "-", r.Rhs, r.Log.Length == 0 ? "NOLOG" : r.Log, r.Method, r.Cites, r.Code, KindOf(r), r.NonNull ? "nonnull" : "-"))));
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
            INamedTypeSymbol masked = comp.GetTypeByMetadataName("Hacs.Sim.Engine.IJsKeyMasked");
            if (masked == null) throw new InvalidOperationException("Hacs.Sim.Engine.IJsKeyMasked not found");
            bool IsLogged(INamedTypeSymbol t) => t.AllInterfaces.Contains(logged, SymbolEqualityComparer.Default);
            bool Bound(INamedTypeSymbol t) => t != null && (t.GetAttributes().Any(a => a.AttributeClass?.Name == "JsKeysAttribute") || IsLogged(t));

            // The log helpers: a method whose body makes a log call with a key it is handed (Intent.Keys.cs Key(intent, key), Weapon's
            // Logged(key, undefined)), so a call of one with the write's key beside the write logs it as a log call itself does.
            var helpers = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
            var makers = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
            foreach (var tree in trees)
            {
                var model = comp.GetSemanticModel(tree);
                foreach (var method in tree.GetRoot().DescendantNodes().Where(n => n is MethodDeclarationSyntax || n is LocalFunctionStatementSyntax))
                {
                    bool logs = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(inv => inv.Expression is MemberAccessExpressionSyntax call
                        && LogCalls.Contains(call.Name.Identifier.Text) && inv.ArgumentList.Arguments.Any(a => a.Expression is IdentifierNameSyntax));
                    if (logs && model.GetDeclaredSymbol(method) is IMethodSymbol symbol) helpers.Add(symbol);
                    // A5a-null-2b: a log maker, whose body gives an object its log (sets a KeyLog, or JsKeysFrom): SoundLog.Data(data, keys).
                    bool makes = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(inv => inv.Expression is MemberAccessExpressionSyntax call && call.Name.Identifier.Text == "JsKeysFrom")
                        || method.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(a => a.Left is MemberAccessExpressionSyntax m && m.Name.Identifier.Text == "KeyLog");
                    if (makes && model.GetDeclaredSymbol(method) is IMethodSymbol maker) makers.Add(maker);
                }
            }

            var rows = new List<Row>();
            keysSeen = new HashSet<string>();
            foreach (var tree in trees)
            {
                string rel = Path.GetRelativePath(core, tree.FilePath).Replace('\\', '/');
                if (rel.EndsWith(".g.cs", StringComparison.Ordinal) || tree.GetText().ToString().StartsWith("// Hand-owned since D57", StringComparison.Ordinal)) continue; // (a table file: generated, or hand-owned since D57)
                var model = comp.GetSemanticModel(tree);
                foreach (var asg in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
                {
                    if (!asg.IsKind(SyntaxKind.SimpleAssignmentExpression) && !asg.IsKind(SyntaxKind.CoalesceAssignmentExpression)) continue;
                    if (asg.Parent is InitializerExpressionSyntax) continue; // a new object's initializer: its making, not a write
                    ISymbol written = model.GetSymbolInfo(asg.Left).Symbol;
                    // A5a-null-2b: a write to a setter-logged property (gen-shape's optional field of a key-logged class): its setter logs a value
                    // that is not null, so the gate holds the writes whose value may be null with no log call beside (JS `o.k = null` adds k too).
                    IFieldSymbol storage = written is IPropertySymbol property && !property.IsStatic ? StorageOf(property, masked) : null;
                    if (storage == null && (written is not IFieldSymbol field || field.IsStatic || field.DeclaredAccessibility != Accessibility.Public)) continue;
                    if (storage == null && IsStorage((IFieldSymbol)written, masked)) continue; // (the storage kind, below)
                    var owner = written.ContainingType;
                    if (!Bound(owner)) continue;
                    var (key, opt, und) = KeyOf(storage ?? (IFieldSymbol)written);
                    string receiver = asg.Left is MemberAccessExpressionSyntax ma ? ma.Expression.ToString() : "this";
                    int line = asg.GetLocation().GetLineSpan().StartLinePosition.Line;
                    rows.Add(new Row
                    {
                        File = rel,
                        Line = line + 1,
                        Class = owner.Name,
                        Field = written.Name,
                        Key = key,
                        Logged = IsLogged(owner),
                        Optional = opt,
                        Undefined = und,
                        Rhs = asg.IsKind(SyntaxKind.CoalesceAssignmentExpression) ? "??=" : Kind(asg.Right),
                        Log = LogBeside(asg, receiver, key, model, helpers),
                        Method = MethodOf(asg),
                        Cites = Near(tree, line),
                        Code = Fold(asg.ToString()),
                        Sort = storage != null ? "setter" : "",
                        NonNull = storage != null && NotNull(asg.Right, model),
                    });
                    keysSeen.Add(key);
                }
                // A5a-null-2b: a setter-logged property's storage named outside the codec (it binds and writes it: SnapshotCodec.cs), Copy
                // (Stance.Copy: MemberwiseClone) and the loaders (generated, .g.cs): a write there would not log, a read there is the
                // property's job.
                if (rel != "Engine/SnapshotCodec.cs")
                    foreach (var name in tree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
                    {
                        if (model.GetSymbolInfo(name).Symbol is not IFieldSymbol stored || !IsStorage(stored, masked)) continue;
                        var (key, _, _) = KeyOf(stored);
                        SyntaxNode at = (SyntaxNode)name.FirstAncestorOrSelf<StatementSyntax>() ?? name.Parent;
                        int line = name.GetLocation().GetLineSpan().StartLinePosition.Line;
                        rows.Add(new Row { File = rel, Line = line + 1, Class = stored.ContainingType.Name, Field = stored.Name, Key = key, Logged = true, Optional = true,
                            Rhs = "storage", Log = "", Method = MethodOf(name), Cites = Near(tree, line), Code = Fold(at.ToString()), Sort = "storage" });
                    }
                // A5a-null-2b: `new` of a key-logged class (its making) with no log made for it beside (JsKeysFrom on it, or a KeyLog set on it:
                // a copy's, JsKeyLog.Copy): a C# object with no log is written in the census' order, not its literal's and then its history's.
                // The codec makes its objects from rows and logs each (SnapshotCodec.cs: not listed).
                if (rel != "Engine/SnapshotCodec.cs")
                    foreach (var made in tree.GetRoot().DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
                    {
                        if (model.GetTypeInfo(made).Type is not INamedTypeSymbol type || !IsLogged(type)) continue;
                        string target = made.Parent is EqualsValueClauseSyntax eq && eq.Parent is VariableDeclaratorSyntax v ? v.Identifier.Text
                            : made.Parent is AssignmentExpressionSyntax a && a.Right == made ? a.Left.ToString() : null;
                        int line = made.GetLocation().GetLineSpan().StartLinePosition.Line;
                        string code = Fold(made.ToString());
                        // (Handed straight to a log maker, `Data(new Sound { ... }, keys)`: logged there.)
                        bool handed = made.Parent is ArgumentSyntax arg && arg.Parent?.Parent is InvocationExpressionSyntax maker
                            && model.GetSymbolInfo(maker).Symbol is IMethodSymbol makerSymbol && makers.Contains(makerSymbol.OriginalDefinition);
                        rows.Add(new Row { File = rel, Line = line + 1, Class = type.Name, Field = "", Key = "(making)", Logged = true, Rhs = "new",
                            Log = handed ? "maker" : target == null ? "" : MadeLogBeside(made, target, model, makers), Method = MethodOf(made), Cites = Near(tree, line),
                            Code = code.Length > 160 ? code.Substring(0, 160) : code, Sort = "making" });
                    }
            }
            return rows;
        }

        private static string MethodOf(SyntaxNode node) => node.FirstAncestorOrSelf<LocalFunctionStatementSyntax>()?.Identifier.Text ?? node.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.Text
            ?? node.FirstAncestorOrSelf<ConstructorDeclarationSyntax>()?.Identifier.Text ?? node.FirstAncestorOrSelf<PropertyDeclarationSyntax>()?.Identifier.Text ?? "?";

        /// <summary>A setter-logged property's storage field (gen-shape: `Stored&lt;Name&gt;`, [Js(Optional = true)], on an IJsKeyMasked class), or null.</summary>
        private static IFieldSymbol StorageOf(IPropertySymbol property, INamedTypeSymbol masked)
        {
            if (!property.ContainingType.AllInterfaces.Contains(masked, SymbolEqualityComparer.Default)) return null;
            return property.ContainingType.GetMembers("Stored" + property.Name).OfType<IFieldSymbol>().FirstOrDefault(f => KeyOf(f).opt);
        }

        private static bool IsStorage(IFieldSymbol field, INamedTypeSymbol masked) =>
            !field.IsStatic && field.Name.StartsWith("Stored", StringComparison.Ordinal) && field.ContainingType.AllInterfaces.Contains(masked, SymbolEqualityComparer.Default)
            && KeyOf(field).opt && field.ContainingType.GetMembers(field.Name.Substring("Stored".Length)).OfType<IPropertySymbol>().Any();

        /// <summary>
        /// Whether Roslyn proves the value not null (so a setter-logged property's setter logs it): a non-nullable value type (a double into a
        /// double?), a literal that is not null or default, `new`, an array or collection made, a string concatenated or interpolated, typeof,
        /// nameof, `this`; a conditional both of whose arms are, a `??` whose right is; a cast or parenthesis of one. A JsValue is one of True,
        /// False, or a number, bool or string literal converted. Anything else (a variable, a call, a field) may be null.
        /// </summary>
        public static bool NotNull(ExpressionSyntax e, SemanticModel model)
        {
            while (e is ParenthesizedExpressionSyntax p) e = p.Expression;
            var info = model.GetTypeInfo(e);
            ITypeSymbol type = info.Type, converted = info.ConvertedType;
            if (converted?.ToString() == "Hacs.Sim.Engine.JsValue")
            {
                if (type?.ToString() == "Hacs.Sim.Engine.JsValue") return e.ToString() == "JsValue.True" || e.ToString() == "JsValue.False";
                return type != null && type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T || e is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression);
            }
            if (type != null && type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T) return true;
            switch (e)
            {
                case LiteralExpressionSyntax l: return !l.IsKind(SyntaxKind.NullLiteralExpression) && !l.IsKind(SyntaxKind.DefaultLiteralExpression);
                case BaseObjectCreationExpressionSyntax _:
                case ArrayCreationExpressionSyntax _:
                case ImplicitArrayCreationExpressionSyntax _:
                case InterpolatedStringExpressionSyntax _:
                case TypeOfExpressionSyntax _:
                case ThisExpressionSyntax _:
                    return true;
                case InvocationExpressionSyntax inv: return inv.Expression.ToString() == "nameof";
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression): return model.GetTypeInfo(b).Type?.SpecialType == SpecialType.System_String;
                case BinaryExpressionSyntax c when c.IsKind(SyntaxKind.CoalesceExpression): return NotNull(c.Right, model);
                case ConditionalExpressionSyntax q: return NotNull(q.WhenTrue, model) && NotNull(q.WhenFalse, model);
                case CastExpressionSyntax cast: return NotNull(cast.Expression, model);
                default: return false;
            }
        }

        /// <summary>
        /// A log made for a new object beside its making (two statements before to six after): `target.JsKeysFrom(...)`, a KeyLog set on it, or
        /// a log maker handed it (a method that sets a KeyLog or calls JsKeysFrom: SoundLog.Data).
        /// </summary>
        private static string MadeLogBeside(SyntaxNode made, string target, SemanticModel model, HashSet<IMethodSymbol> makers)
        {
            var stmt = made.FirstAncestorOrSelf<StatementSyntax>();
            if (stmt == null) return "";
            IEnumerable<StatementSyntax> near = new[] { stmt };
            if (stmt.Parent is BlockSyntax block) near = block.Statements.Skip(Math.Max(0, block.Statements.IndexOf(stmt) - 2)).Take(9);
            else if (stmt.Parent is SwitchSectionSyntax sec) near = sec.Statements.Skip(Math.Max(0, sec.Statements.IndexOf(stmt) - 2)).Take(9);
            foreach (var s in near)
            {
                foreach (var inv in s.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                {
                    if (inv.Expression is MemberAccessExpressionSyntax call && call.Name.Identifier.Text == "JsKeysFrom" && Strip(call.Expression.ToString()) == target) return "JsKeysFrom";
                    if (inv.ArgumentList.Arguments.Any(a => Strip(a.Expression.ToString()) == target) && model.GetSymbolInfo(inv).Symbol is IMethodSymbol m
                        && makers.Contains(m.OriginalDefinition)) return "maker(" + m.Name + ")";
                }
                foreach (var asg in s.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>())
                    if (asg.Left is MemberAccessExpressionSyntax m && m.Name.Identifier.Text == "KeyLog" && Strip(m.Expression.ToString()) == target) return "KeyLog";
            }
            return "";
        }

        /// <summary>`((IJsKeyLogged)x)` and `(IJsKeyLogged)x` as `x`.</summary>
        private static string Strip(string receiver)
        {
            string r = receiver.Trim();
            while (r.StartsWith("(", StringComparison.Ordinal) && r.EndsWith(")", StringComparison.Ordinal) && !r.StartsWith("(IJsKeyLogged)", StringComparison.Ordinal)) r = r.Substring(1, r.Length - 2).Trim();
            if (r.StartsWith("(IJsKeyLogged)", StringComparison.Ordinal)) r = r.Substring("(IJsKeyLogged)".Length).Trim();
            return r;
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

        private static string KindOf(Row r) => r.Sort == "setter" ? "maybe-null, no log" : r.Sort == "making" ? "made, no log" : r.Sort == "storage" ? "storage access"
            : r.Logged ? "first write" : "nullish, no log";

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
            Console.WriteLine("keylog-scan: baseline written, " + rows.Count + " rows (" + string.Join(", ", rows.GroupBy(KindOf).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Count() + " " + g.Key))
                + "), " + rows.Count(r => r.Verdict.Length == 0) + " with no verdict");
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
