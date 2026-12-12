using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The rules of CORE-SEAMS.md as checks. Each rule is a function over types or text, tried on bad and good samples, then run on Hacs.Sim.</summary>
    public class ArchitectureTests
    {
        // ---- static state: samples

        private sealed class Counter1 { public static int Counter = 1; }
        private sealed class ArrayTable { public static readonly int[] Table = new int[1]; }
        private sealed class ListNames { public static readonly List<string> Names = new List<string>(); }
        private sealed class Settable { public double X { get; set; } }
        private sealed class SettableConfig { public static readonly Settable Config = new Settable(); }
        private sealed class MapField { public static readonly OrderedMap<string, int> Map = new OrderedMap<string, int>(); }
        private sealed class PrivateBase { private double _x; public void Set(double v) => _x = v; }
        private sealed class PrivateBaseHolder { public static readonly PrivateBase Thing = new PrivateBase(); }
        private class BaseWithPrivate { private double _x; public void Set(double v) => _x = v; }
        private sealed class DerivedFromMutable : BaseWithPrivate { }
        private sealed class DerivedHolder { public static readonly DerivedFromMutable A = new DerivedFromMutable(); }
        private interface IThing { }
        private sealed class MutableThing : IThing { public double X; }
        private sealed class InterfaceHolder { public static readonly IThing A = new MutableThing(); }
        private sealed class ObjectHolder { public static readonly object A = new double[3]; }
        private abstract class Shape { }
        private sealed class Box : Shape { public readonly double[] Values = new double[3]; }
        private sealed class AbstractHolder { public static readonly Shape A = new Box(); }
        private struct MutableVec { public double X, Y; }
        private sealed class MutableStructHolder { public static readonly MutableVec A; }
        private sealed class DelegateHolder { public static readonly Func<double, double> A = x => x; }
        private sealed class PropertyHolder { public static double P { get; set; } }

        private sealed class Frozen { public readonly double X = 1; public readonly string Name = "a"; }
        private readonly struct FrozenVec { public readonly double X; public FrozenVec(double x) { X = x; } }
        private sealed class Ring { public readonly Ring Next; public readonly double V = 1; public Ring() { Next = this; } }
        private sealed class Good
        {
            public const int Count = 3;
            public static readonly double Scale = 2.5;
            public static readonly string Name = "n";
            public static readonly Frozen Fixed = new Frozen();
            public static readonly FrozenVec Vec = new FrozenVec(1);
            public static readonly Ring Cycle = new Ring();
            public static readonly Settable NotYetBuilt = null;
        }

        /// <summary>
        /// A static field is allowed if it is a const, or readonly and its VALUE is immutable: a number, string, enum, or an object whose every
        /// field (private and inherited too) is readonly and itself immutable; arrays, collections (anything enumerable) and delegates are not
        /// (a delegate may capture state). The value is read, not the declared type: an object, interface or abstract field holding a
        /// mutable thing fails. Cycles are followed once.
        /// </summary>
        private static IEnumerable<string> StaticStateViolations(IEnumerable<Type> types)
        {
            foreach (Type type in types)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral) continue;
                    if (!field.IsInitOnly) { yield return type.FullName + "." + field.Name + " is a mutable static field"; continue; }
                    object value = type.IsGenericTypeDefinition ? null : field.GetValue(null);
                    bool immutable = type.IsGenericTypeDefinition ? field.FieldType.IsPrimitive || field.FieldType.IsEnum || field.FieldType == typeof(string) : IsImmutable(value, new List<object>());
                    if (!immutable) yield return type.FullName + "." + field.Name + " is static readonly but holds a mutable " + (value == null ? field.FieldType : value.GetType()).Name;
                }
        }

        private static bool IsImmutable(object value, List<object> visited)
        {
            if (value == null) return true;
            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)) return true;
            if (value is Delegate || type.IsArray || value is IEnumerable) return false;
            if (!type.IsValueType)
            {
                if (visited.Any(seen => ReferenceEquals(seen, value))) return true;
                visited.Add(value);
            }
            for (Type at = type; at != null && at != typeof(object) && at != typeof(ValueType); at = at.BaseType)
                foreach (FieldInfo field in at.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsInitOnly || !IsImmutable(field.GetValue(value), visited)) return false;
            return true;
        }

        private static IEnumerable<Type> SimTypes() =>
            typeof(Rng).Assembly.GetTypes().Where(t => t.Namespace != null && t.Namespace.StartsWith("Hacs.Sim", StringComparison.Ordinal) && !t.Namespace.StartsWith("Hacs.Sim.Tests", StringComparison.Ordinal)
                && !t.IsDefined(typeof(CompilerGeneratedAttribute), false) && !(t.DeclaringType != null && t.DeclaringType.IsDefined(typeof(CompilerGeneratedAttribute), false)));

        [Test]
        public void StaticStateCheckCatchesMutableStaticsAndAllowsImmutableOnes()
        {
            var bad = new[] { typeof(Counter1), typeof(ArrayTable), typeof(ListNames), typeof(SettableConfig), typeof(MapField), typeof(PrivateBaseHolder), typeof(DerivedHolder), typeof(InterfaceHolder),
                typeof(ObjectHolder), typeof(AbstractHolder), typeof(MutableStructHolder), typeof(DelegateHolder), typeof(PropertyHolder) };
            foreach (Type type in bad) Assert.That(StaticStateViolations(new[] { type }).Count(), Is.EqualTo(1), type.Name);
            Assert.That(StaticStateViolations(new[] { typeof(Good) }), Is.Empty);
        }

        [Test]
        public void NoMutableStaticStateInHacsSim_OnlyConstOrStaticReadonlyHoldingAnImmutableValue()
        {
            Assert.That(SimTypes().Any(), Is.True);
            Assert.That(StaticStateViolations(SimTypes()), Is.Empty);
        }

        [Test]
        public void HacsSimAsmdefHasNoEngineReferencesAndNoReferences()
        {
            string asmdef = File.ReadAllText(Path.Combine(SimFiles.Root, "Core", "Hacs.Sim.asmdef"));
            Assert.That(Regex.IsMatch(asmdef, @"""noEngineReferences""\s*:\s*true"), Is.True);
            Assert.That(Regex.IsMatch(asmdef, @"""references""\s*:\s*\[\s*\]"), Is.True);
        }

        // ---- source scan

        /// <summary>Source with comments, strings and char literals blanked (same length, newlines kept): the holes of an interpolated string stay as code.</summary>
        private static string Code(string s)
        {
            var sb = new StringBuilder(s.Length);
            int i = 0;
            void Blank(int from, int to) { for (int k = from; k < to && k < s.Length; k++) sb.Append(s[k] == '\n' ? '\n' : ' '); }
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    int end = s.IndexOf('\n', i);
                    if (end < 0) end = s.Length;
                    Blank(i, end);
                    i = end;
                }
                else if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    end = end < 0 ? s.Length : end + 2;
                    Blank(i, end);
                    i = end;
                }
                else if (c == '\'')
                {
                    int end = i + 1;
                    while (end < s.Length && s[end] != '\'') end += s[end] == '\\' ? 2 : 1;
                    Blank(i, end + 1);
                    i = end + 1;
                }
                else if (c == '"' || ((c == '$' || c == '@') && Regex.IsMatch(s.Substring(i, Math.Min(3, s.Length - i)), "^[$@]{1,2}\"")))
                {
                    int start = i;
                    bool interpolated = false, verbatim = false;
                    while (s[i] != '"') { interpolated |= s[i] == '$'; verbatim |= s[i] == '@'; i++; }
                    i++;
                    Blank(start, i);
                    while (i < s.Length)
                    {
                        if (verbatim && s[i] == '"' && i + 1 < s.Length && s[i + 1] == '"') { Blank(i, i + 2); i += 2; }
                        else if (!verbatim && s[i] == '\\') { Blank(i, i + 2); i += 2; }
                        else if (s[i] == '"') { Blank(i, i + 1); i++; break; }
                        else if (interpolated && s[i] == '{' && i + 1 < s.Length && s[i + 1] == '{') { Blank(i, i + 2); i += 2; }
                        else if (interpolated && s[i] == '{')
                        {
                            sb.Append(' ');
                            i++;
                            int depth = 1;
                            while (i < s.Length && depth > 0)
                            {
                                depth += s[i] == '{' ? 1 : s[i] == '}' ? -1 : 0;
                                sb.Append(depth > 0 ? s[i] : ' ');
                                i++;
                            }
                        }
                        else { Blank(i, i + 1); i++; }
                    }
                }
                else { sb.Append(c); i++; }
            }
            return sb.ToString();
        }

        private const string CoreFolder = "Assets/Hacs/Sim/Core/";
        private const string Transcendentals = @"(?<!\w)Math\s*\.\s*(?:Sin|Cos|Tan|Atan|Atan2|Asin|Acos|Exp|Log|Log2|Log10|Pow|Sqrt|Cbrt|Hypot|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh)\s*\(";

        // Banned outside the Foundation folder (which implements the replacements): .NET calls whose result differs from JS in NaN, -0 or rounding,
        // and that hide an iteration order.
        private static readonly string[] BannedOutsideFoundation =
        {
            @"(?<!\w)Math\s*\.\s*(?:Max|Min|Sign)\s*\(", @"Convert\s*\.\s*ToInt(?:16|32|64)\s*\(", @"\b(?:double|float|Double|Single)\s*\.\s*(?:Try)?Parse\s*\(",
            @"\.\s*ToDictionary\s*\(", @"\.\s*ToHashSet\s*\(", @"\bHashtable\b", @"\bIDictionary\s*<", @"\bRandom\b",
            @"(?<!\bJs)\.\s*(?:Max|Min)\s*\(", @"\.\s*(?:OrderBy|OrderByDescending|ThenBy|ThenByDescending)\s*\(",
            @"\.\s*ToString\s*\(",
            @"\.\s*GetEnumerator\s*\(", @"\bIEnumerator\b", // a manual enumerator never disposed would keep an OrderedMap from compacting; foreach disposes
        };

        private static readonly string[] Banned =
        {
            @"(?<!\w)Math\s*\.\s*Round\s*\(", @"using\s+static\s+System\.Math\s*;", @"using\s+\w+\s*=\s*(?:System\.)?Math\s*;",
            @"\bMathF\b", @"\bSystem\.Single\b", @"\bSingle\b", @"(?<![\w.])\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?[fF]\b",
            @"System\.Numerics\.(?!BigInteger\b)\w+",
            Transcendentals,
            @"System\.Random\b", @"\bnew\s+Random\s*\(", @"\bRandom\s+\w+\s*=\s*new\s*\(\s*\)", @"Guid\s*\.\s*NewGuid", @"Environment\s*\.\s*TickCount",
            @"DateTimeOffset\s*\.\s*(?:Utc)?Now", @"DateTime\s*\.\s*(?:Utc)?(?:Now|Today)\b", @"\bStopwatch\b", @"\.\s*GetHashCode\s*\(", @"UnityEngine",
            @"\.\s*Sort\s*\(",
        };
        private static readonly Regex Float = new Regex(@"\bfloat\b(?!\s*(?:\[\s*\])?\s*\w*F32\b)");
        // The one sanctioned narrowing (JsMath.Fround, Math.fround: how a Float32Array's store rounds): the Float rule's only exemption.
        private static readonly Regex Fround = new Regex(@"public\s+static\s+float\s+Fround\s*\(\s*double\s+x\s*\)\s*=>\s*\(\s*float\s*\)\s*x\s*;");
        private static readonly Regex NumericsUsing = new Regex(@"using\s+System\.Numerics\s*;");
        private static readonly Regex NumericsTypes = new Regex(@"\b(?:Vector2|Vector3|Vector4|Quaternion|Matrix3x2|Matrix4x4|Plane|Complex|Vector)\b");
        private static readonly Regex Unordered = new Regex(@"\b(?:Dictionary|HashSet|SortedDictionary|SortedSet|ConcurrentDictionary)\s*<");
        private static readonly Regex ForEach = new Regex(@"\bforeach\s*\(");

        /// <summary>
        /// The rules of the source scan. Banned in Hacs.Sim code (comments and strings aside, interpolation holes included): Math.Round, .Sort( (unstable:
        /// Js.StableSort), float outside names ending F32 and the other single-precision forms, System.Numerics beyond BigInteger, the transcendentals
        /// (only JsMath.cs calls System.Math's), System.Random, DateTime.Now, Guid.NewGuid, Stopwatch, GetHashCode, UnityEngine; Dictionary/HashSet
        /// (iteration order) outside OrderedMap.cs and OrderedSet.cs; foreach outside Foundation unless its line says // js-for-of.
        /// </summary>
        private static IEnumerable<string> SourceViolations(string file, string source)
        {
            string code = Code(source);
            string path = file.Replace('\\', '/');
            int core = path.IndexOf(CoreFolder, StringComparison.Ordinal);
            string relative = core >= 0 ? path.Substring(core + CoreFolder.Length) : path; // under Core/, or as given
            bool foundation = relative.StartsWith("Foundation/", StringComparison.Ordinal);
            foreach (string pattern in Banned)
                if (relative != "Foundation/JsMath.cs" || pattern != Transcendentals) if (Regex.IsMatch(code, pattern)) yield return file + ": " + pattern;
            if (!foundation)
                foreach (string pattern in BannedOutsideFoundation)
                    if (Regex.IsMatch(code, pattern)) yield return file + ": " + pattern;
            if (Float.IsMatch(relative == "Foundation/JsMath.cs" ? Fround.Replace(code, "") : code)) yield return file + ": float outside a name ending F32";
            if (NumericsUsing.IsMatch(code) && NumericsTypes.IsMatch(code)) yield return file + ": System.Numerics other than BigInteger";
            if (relative != "Foundation/OrderedMap.cs" && relative != "Foundation/OrderedSet.cs" && Unordered.IsMatch(code)) yield return file + ": Dictionary/HashSet (iteration order)";
            if (!foundation)
            {
                string[] raw = source.Split('\n');
                string[] lines = code.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    if (ForEach.IsMatch(lines[i]) && !raw[i].Contains("// js-for-of")) yield return file + ":" + (i + 1) + ": foreach (JS iterators re-read the length each turn: use an index loop, or mark // js-for-of)";
            }
            bool engine = relative.StartsWith("Engine/", StringComparison.Ordinal);
            bool bodyModel = relative.StartsWith("Body/BodyModel", StringComparison.Ordinal) && relative.EndsWith(".cs", StringComparison.Ordinal);
            string[] codeLines = code.Split('\n');
            for (int i = 0; i < codeLines.Length; i++)
            {
                if (!engine && EngineTypes.IsMatch(codeLines[i])) yield return file + ":" + (i + 1) + ": Fighter/World/EngineState may be declared only under Core/Engine/ (a module reaches them through a seam interface)";
                if (!bodyModel && BodyModelType.IsMatch(codeLines[i])) yield return file + ":" + (i + 1) + ": BodyModel may be declared only in Core/Body/BodyModel*.cs";
            }
        }

        /// <summary>
        /// E0's provisional types (Core/Engine/shape.json `provisional`: PunchSpec, BodyInputsRecord, every class of Specs.Fields.g.cs) are
        /// named only under Core/Engine/ and in gen-shape's own Body/BodyModel.Fields.g.cs (and the tests): slice E1 replaces them by the
        /// table kinds their owners declare, so no module may come to depend on them. (E1 did: the list is now empty, the scan kept.)
        /// </summary>
        private static IEnumerable<string> ProvisionalViolations(string file, string source, IReadOnlyList<string> provisional, OrderedMap<string, string> owners = null)
        {
            string path = file.Replace('\\', '/');
            int core = path.IndexOf(CoreFolder, StringComparison.Ordinal);
            string relative = core >= 0 ? path.Substring(core + CoreFolder.Length) : path;
            if (relative.StartsWith("Engine/", StringComparison.Ordinal) || relative == "Body/BodyModel.Fields.g.cs" || relative == "Body/BodyModel.Fields.cs") yield break;
            string code = Code(source);
            // They are Hacs.Sim.Engine types: a file reaches them only through that namespace (a using, a qualified name, or being in it).
            if (!EngineNamespace.IsMatch(code)) yield break;
            string[] lines = code.Split('\n');
            for (int t = 0; t < provisional.Count; t++)
            {
                // A name another slice's type also has (shape.json provisional.owners): in that type's namespace or one inside it (an
                // enclosing namespace's type is found before a using's), or in a file using it (both usings and the bare name would not
                // compile: CS0104), the name is that type.
                if (owners != null && owners.TryGetValue(provisional[t], out string owner)
                    && Regex.IsMatch(code, @"\bnamespace\s+" + Regex.Escape(owner) + @"(?:\.[\w.]+)?\s*[;{]|\busing\s+" + Regex.Escape(owner) + @"\s*;")) continue;
                for (int i = 0; i < lines.Length; i++)
                    if (Regex.IsMatch(lines[i], TypeUse(provisional[t]))) yield return file + ":" + (i + 1) + ": " + provisional[t] + " is provisional until E1 (only Core/Engine may name it)";
            }
        }

        /// <summary>
        /// The name where it is a type (several are also common member names: Feet, Guard, Harm): a declaration's type (`Name x;`,
        /// `Name? x =`, `Name[] F(`), new/is/as, typeof, a generic argument, a cast.
        /// </summary>
        private static string TypeUse(string name)
        {
            string n = Regex.Escape(name);
            return @"\b" + n + @"(?:\s*\?|\s*\[\s*\])*\s+@?[A-Za-z_]\w*\s*(?:[;=,)]|=>|\{|\()"
                + @"|\b(?:new|is|as)\s+(?:[\w.]+\.)?" + n + @"\b"
                + @"|\btypeof\s*\(\s*(?:[\w.]+\.)?" + n + @"\s*\)"
                + @"|<\s*(?:[\w.]+\.)?" + n + @"\s*[,>?\[]|,\s*(?:[\w.]+\.)?" + n + @"\s*[>?\[]"
                + @"|\(\s*(?:[\w.]+\.)?" + n + @"\s*\)\s*[\w(@]";
        }

        private static readonly Regex EngineNamespace = new Regex(@"\b(?:Hacs\.Sim\.)?Engine\b(?!/)|\busing\s+static\s+Hacs\.Sim\.Engine\b");

        private static DataNode Provisional() =>
            Data.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Core", "Engine", "shape.json")), "shape.json")["provisional"];

        [Test]
        public void ProvisionalEngineTypesAreNamedOnlyUnderCoreEngine()
        {
            DataNode node = Provisional();
            var provisional = new List<string>();
            IReadOnlyList<DataNode> types = node["types"].Items;
            for (int i = 0; i < types.Count; i++) provisional.Add(types[i].Text());
            var owners = new OrderedMap<string, string>();
            foreach (var owner in node["owners"].Members) owners[owner.Key] = owner.Value.Text(); // js-for-of
            // E1 retired every provisional type (the census places are typed as their owners' classes, gen-shape OWNED_ELSEWHERE); the scan
            // stays for any a later census names. (E0 asserted PunchSpec, BodyInputsRecord, WeaponSpec, GearTraits and OutfitSpec listed.)
            Assert.That(provisional, Is.Empty);
            Assert.That(ProvisionalViolationsInCore(provisional, owners), Is.Empty);
        }

        /// <summary>The scan of the test above over every file of Core, for the given provisional list.</summary>
        private static List<string> ProvisionalViolationsInCore(IReadOnlyList<string> provisional, OrderedMap<string, string> owners)
        {
            string[] files = Directory.GetFiles(Path.Combine(SimFiles.Root, "Core"), "*.cs", SearchOption.AllDirectories);
            return files.SelectMany(f => ProvisionalViolations(f, File.ReadAllText(f), provisional, owners)).ToList();
        }

        /// <summary>
        /// E2: the scan above, over the real tree, with a list that names a type modules do use: it finds them (with the list empty it could
        /// never fail). Engine's generated Weapon (a fighter's weapon, Fighter.Fields.g.cs) is what Gear/Weapons.cs CreateWeapon returns.
        /// </summary>
        [Test]
        public void ProvisionalEngineTypesScan_FindsASyntheticProvisionalTypeInTheTree()
        {
            List<string> found = ProvisionalViolationsInCore(new List<string> { "Weapon" }, new OrderedMap<string, string>());
            Assert.That(found, Is.Not.Empty);
            Assert.That(found.Exists(v => v.Replace('\\', '/').Contains("/Core/Gear/Weapons.cs:")), Is.True, string.Join("; ", found));
            Assert.That(found.TrueForAll(v => !v.Replace('\\', '/').Contains("/Core/Engine/")), Is.True, "Core/Engine may name it");
        }

        [Test]
        public void ProvisionalEngineTypes_AnOwnersNamespaceNamesItsOwn()
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            var provisional = new List<string> { "WeaponSpec" };
            var owners = new OrderedMap<string, string>();
            owners["WeaponSpec"] = "Hacs.Sim.Gear";
            const string inGear = "using Hacs.Sim.Engine;\nnamespace Hacs.Sim.Gear\n{\n    public WeaponSpec Spec;\n}";
            Assert.That(ProvisionalViolations(core + "Gear\\WeaponsTables.g.cs", inGear, provisional, owners), Is.Empty);
            Assert.That(ProvisionalViolations(core + "Physics\\Press.cs", "using Hacs.Sim.Engine;\nusing Hacs.Sim.Gear;\nWeaponSpec w = null;", provisional, owners), Is.Empty);
            Assert.That(ProvisionalViolations(core + "Physics\\Press.cs", "using Hacs.Sim.Engine;\nnamespace Hacs.Sim.Physics {\nWeaponSpec w = null; }", provisional, owners), Is.Not.Empty, "only the Engine's is reachable here");
            owners["WeaponSpec"] = "Hacs.Sim";
            Assert.That(ProvisionalViolations(core + "Physics\\Press.cs", "using Hacs.Sim.Engine;\nnamespace Hacs.Sim.Physics {\nWeaponSpec w = null; }", provisional, owners), Is.Empty, "Hacs.Sim.WeaponSpec is found before the using's");
        }

        [TestCase("Moves.cs", "public double Reach(PunchSpec spec) => 0; using Hacs.Sim.Engine;")]
        [TestCase("Body\\Physiology.cs", "var inputs = (Hacs.Sim.Engine.BodyInputsRecord)x;")]
        [TestCase("Physics\\Terrain.cs", "Engine.WeaponSpec w = null;")]
        [TestCase("Body\\BodyModel.cs", "public GearTraits Gear; namespace Hacs.Sim.Engine { }")]
        [TestCase("Physics\\Press.cs", "var l = new OrderedMap<string, GearTraits>(); using Hacs.Sim.Engine;")]
        [TestCase("Physics\\Press.cs", "if (x is PunchSpec p) { } using Hacs.Sim.Engine;")]
        public void ProvisionalEngineTypes_Bad(string file, string source)
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            var provisional = new List<string> { "PunchSpec", "BodyInputsRecord", "WeaponSpec", "GearTraits" };
            Assert.That(ProvisionalViolations(core + file, source, provisional), Is.Not.Empty);
            Assert.That(ProvisionalViolations(core + file, source, provisional).First(), Does.Contain(":1:"), "the file:line is reported");
        }

        [Test]
        public void ProvisionalEngineTypes_Good()
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            var provisional = new List<string> { "PunchSpec", "BodyInputsRecord", "WeaponSpec" };
            Assert.That(ProvisionalViolations(core + "Engine\\Fighter.Fields.g.cs", "public PunchSpec Spec; public WeaponSpec W;", provisional), Is.Empty);
            Assert.That(ProvisionalViolations(core + "Body\\BodyModel.Fields.g.cs", "public BodyInputsRecord Inputs;", provisional), Is.Empty, "gen-shape's own output");
            Assert.That(ProvisionalViolations(core + "Moves.cs", "using Hacs.Sim.Engine; public MoveSpec Spec; // a PunchSpec in a comment; WeaponSpecs, \"PunchSpec\"", provisional), Is.Empty, "other names, comments and strings are fine");
            Assert.That(ProvisionalViolations(core + "Moves.cs", "class Spec { WeaponSpec W; }", provisional), Is.Empty, "a file that does not reach Hacs.Sim.Engine names its own WeaponSpec");
            Assert.That(ProvisionalViolations(core + "Armour\\Coverage.cs", "using Hacs.Sim.Engine; public string WeaponSpec; Use(WeaponSpec, x); return WeaponSpec;", provisional), Is.Empty, "a member of the same name is not the type");
            Assert.That(ProvisionalViolations(core + "Body\\BodyInputs.cs", "public sealed partial class BodyInputs { }", provisional), Is.Empty);
        }

        private static readonly Regex EngineTypes =new Regex(@"\b(?:class|struct|record|interface)\s+(?:Fighter|World|EngineState)\b");
        private static readonly Regex BodyModelType = new Regex(@"\b(?:class|struct|record|interface)\s+BodyModel\b");

        [TestCase("partial class Fighter { double X; }")]
        [TestCase("public sealed partial class World { }")]
        [TestCase("partial struct EngineState { }")]
        [TestCase("internal partial class BodyModel { }")]
        public void SourceScanKeepsEngineTypesInTheirFolders_Bad(string source)
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            Assert.That(SourceViolations(core + "Moves.cs", source), Is.Not.Empty);
            Assert.That(SourceViolations(core + "Body\\Other.cs", source), Is.Not.Empty);
            Assert.That(SourceViolations(core + "Body\\Other.cs", source).First(), Does.Contain("Other.cs:1"), "the file:line is reported");
        }

        [Test]
        public void SourceScanKeepsEngineTypesInTheirFolders_Good()
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            Assert.That(SourceViolations(core + "Engine\\Fighter.cs", "public sealed partial class Fighter { }"), Is.Empty);
            Assert.That(SourceViolations(core + "Engine\\Sim.cs", "public sealed class World { } struct EngineState { }"), Is.Empty);
            Assert.That(SourceViolations(core + "Body\\BodyModel.cs", "public sealed partial class BodyModel { }"), Is.Empty);
            Assert.That(SourceViolations(core + "Body\\BodyModelTables.cs", "partial class BodyModel { }"), Is.Empty);
            Assert.That(SourceViolations(core + "Moves.cs", "interface IMovesFighter { } class WorldView { } // class Fighter"), Is.Empty, "other names and comments are fine");
            Assert.That(SourceViolations(core + "Engine\\Sim.cs", "partial class BodyModel { }"), Is.Not.Empty, "BodyModel is declared only in Core/Body/BodyModel*.cs");
            Assert.That(SourceViolations(core + "Engine\\Fighter.cs", "partial class BodyModel { }"), Is.Not.Empty, "the Fighter.cs stub's exemption is gone (C6a moved it)");
        }

        [TestCase("var x = Math.Round(y);", 1)]
        [TestCase("var x = Math.Round (y);", 1)]
        [TestCase("var x = System.Math . Round\n(y);", 1)]
        [TestCase("using static System.Math; var x = Round(y);", 1)]
        [TestCase("using M = System.Math;", 1)]
        [TestCase("var s = $\"{Math.Round(y)}\";", 1)]
        [TestCase("var s = $@\"a {{ {Math.Round(y)} }}\";", 1)]
        [TestCase("list.Sort(cmp);", 1)]
        [TestCase("list.Sort (cmp);", 1)]
        [TestCase("Array.Sort(a, cmp);", 1)]
        [TestCase("float x = 1;", 1)]
        [TestCase("var y = (float)x;", 1)]
        [TestCase("float[] a;", 1)]
        [TestCase("System.Single x = 1;", 2)]
        [TestCase("var x = 1.5f;", 1)]
        [TestCase("var x = 2F;", 1)]
        [TestCase("var x = MathF.Sqrt(y);", 1)]
        [TestCase("var v = new System.Numerics.Vector3(1, 2, 3);", 1)]
        [TestCase("using System.Numerics; var q = Quaternion.Identity;", 1)]
        [TestCase("var r = new System.Random(1);", 1)]
        [TestCase("Random r = new();", 1)]
        [TestCase("var r = new Random(1);", 1)]
        [TestCase("var g = Guid.NewGuid();", 1)]
        [TestCase("var t = Environment.TickCount;", 1)]
        [TestCase("var t = DateTimeOffset.Now;", 1)]
        [TestCase("var t = DateTime.UtcNow;", 1)]
        [TestCase("var t = DateTime.Now;", 1)]
        [TestCase("var w = Stopwatch.StartNew();", 1)]
        [TestCase("var h = name.GetHashCode();", 1)]
        [TestCase("using UnityEngine;", 1)]
        [TestCase("var d = new Dictionary<string, double>();", 1)]
        [TestCase("var d = new HashSet<string>();", 1)]
        [TestCase("var x = Math.Sin(y);", 1)]
        [TestCase("var x = System.Math.Atan2(y, z);", 1)]
        [TestCase("var x = Math.Hypot(y, z) + Math.Pow(a, b);", 1)]
        [TestCase("foreach (var x in list) { }", 1)]
        [TestCase("float groundF32;", 0)]
        [TestCase("float[] floorF32;", 0)]
        [TestCase("using System.Numerics; var b = BigInteger.One; var s = System.Numerics.BigInteger.Zero;", 0)]
        [TestCase("var x = Math.Floor(y) + Math.Abs(z) + 0xFF + 1e3 + 3.0;", 0)]
        [TestCase("foreach (var x in list) { } // js-for-of", 0)]
        [TestCase("// Math.Round( float UnityEngine\n/* list.Sort( */ var s = \"Math.Round( float \"; var t = $\"no hole {{Math.Round(}}\";", 0)]
        [TestCase("var x = Math.Max(a, b);", 1)]
        [TestCase("var x = Math.Min(a, b);", 1)]
        [TestCase("var x = Math.Sign(a);", 1)]
        [TestCase("var x = Convert.ToInt32(a);", 1)]
        [TestCase("var x = Convert.ToInt64 (a);", 1)]
        [TestCase("var x = double.Parse(s);", 1)]
        [TestCase("double.TryParse(s, out var d);", 1)]
        [TestCase("var x = float.Parse(s);", 1)]
        [TestCase("var d = list.ToDictionary(e => e.Key);", 1)]
        [TestCase("var d = list.ToHashSet();", 1)]
        [TestCase("var h = new Hashtable();", 1)]
        [TestCase("IDictionary<string, int> d;", 1)]
        [TestCase("var r = new Random(7);", 1)]
        [TestCase("Random _random;", 1)]
        [TestCase("var m = list.Max(e => e.X);", 1)]
        [TestCase("var m = list.Min();", 1)]
        [TestCase("var m = list.OrderBy(e => e.X);", 1)]
        [TestCase("var m = list.OrderByDescending(e => e.X);", 1)]
        [TestCase("var m = list.OrderBy(e => e.X).ThenBy(e => e.Y);", 1)]
        [TestCase("var x = Math.Asinh(a);", 1)]
        [TestCase("var x = Math.Acosh(a) + Math.Atanh(b);", 1)]
        [TestCase("var e = map.GetEnumerator(); e.MoveNext();", 1)]
        [TestCase("IEnumerator<int> e = null;", 1)]
        [TestCase("foreach (var x in map) { } // js-for-of", 0)]
        [TestCase("var s = value.ToString();", 1)]
        [TestCase("var s = value.ToString(\"R\");", 1)]
        [TestCase("var x = Js.Max(a, b) + Js.Min(a, b) + Js.Sign(a) + JsMath.Sqrt(a) + Js.ToFixed(a, 2) + Js.ToInt32(a);", 0)]
        [TestCase("var s = $\"{Js.ToFixed(a, 2)} {n}\";", 0)]
        public void SourceScanCatchesWhatItBans(string source, int count)
        {
            Assert.That(SourceViolations("Foo.cs", source), count == 0 ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Empty : Is.Not.Empty);
        }

        [Test]
        public void SourceScanExemptionsAreTheNamedFilesOnly()
        {
            const string core = "C:\\x\\unity\\Assets\\Hacs\\Sim\\Core\\";
            Assert.That(SourceViolations(core + "Foundation\\JsMath.cs", "var x = Math.Sin(y) + Math.Sqrt(z) + Math.Asinh(z);"), Is.Empty);
            Assert.That(SourceViolations(core + "Foundation\\Other.cs", "var x = Math.Sin(y);").Count(), Is.EqualTo(1));
            Assert.That(SourceViolations(core + "Physics\\JsMath.cs", "var x = Math.Sin(y);").Count(), Is.EqualTo(1), "only Foundation/JsMath.cs, not any file of that name");
            Assert.That(SourceViolations(core + "Foundation\\JsMath.cs", "public static float Fround(double x) => (float)x;"), Is.Empty, "the one narrowing");
            Assert.That(SourceViolations(core + "Foundation\\JsMath.cs", "public static float Fround(double x) => (float)x; float y = 1;").Count(), Is.EqualTo(1), "no other float in JsMath.cs");
            Assert.That(SourceViolations(core + "Physics\\Knocks.cs", "public static float Fround(double x) => (float)x;").Count(), Is.EqualTo(1), "only in Foundation/JsMath.cs");
            Assert.That(SourceViolations(core + "Foundation\\OrderedMap.cs", "var d = new Dictionary<int, int>(); foreach (var x in d) { }"), Is.Empty);
            Assert.That(SourceViolations(core + "Physics\\OrderedMap.cs", "var d = new Dictionary<int, int>();").Count(), Is.EqualTo(1), "only Foundation/OrderedMap.cs");
            Assert.That(SourceViolations(core + "Foundation\\Js.cs", "list.Sort(c);").Count(), Is.EqualTo(1), "Js.cs has no .Sort( exemption");
            Assert.That(SourceViolations(core + "Foundation\\Js.cs", "var x = Math.Min(a, b) + Convert.ToInt32(c) + double.Parse(s) + n.ToString();"), Is.Empty, "Foundation implements the replacements");
            Assert.That(SourceViolations(core + "Physics\\Terrain.cs", "var x = Math.Min(a, b);"), Is.Not.Empty);
            Assert.That(SourceViolations(core + "Physics\\Foundation\\X.cs", "foreach (var x in list) { }").Count(), Is.EqualTo(1), "a Foundation folder elsewhere is not exempt");
            Assert.That(SourceViolations(core + "Physics\\Terrain.cs", "foreach (var x in list) { }").Count(), Is.EqualTo(1));
            Assert.That(SourceViolations(core + "Physics\\Terrain.cs", "foreach (var x in list) { } // js-for-of"), Is.Empty);
        }

        [Test]
        public void HacsSimSourceHasNoBannedCalls_SeeSourceViolationsForTheList()
        {
            string[] files = Directory.GetFiles(Path.Combine(SimFiles.Root, "Core"), "*.cs", SearchOption.AllDirectories);
            Assert.That(files.Length, Is.GreaterThan(6));
            var violations = files.SelectMany(f => SourceViolations(f, File.ReadAllText(f))).ToList();
            Assert.That(violations, Is.Empty);
        }

        // ---- the T[] vs List rule (Tools~/jskinds.mjs): a table record's arrays are T[], its dictionaries TableMap (tables never change)

        private static IEnumerable<string> TableRecordCollectionViolations(IEnumerable<Type> types)
        {
            foreach (Type type in types)
            {
                if (!typeof(TableRecord).IsAssignableFrom(type) || type.IsAbstract) continue;
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
                {
                    Type t = field.FieldType;
                    while (t.IsArray) t = t.GetElementType();
                    if (t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(List<>) || t.GetGenericTypeDefinition() == typeof(OrderedMap<,>) || t.GetGenericTypeDefinition() == typeof(OrderedSet<>)))
                        yield return type.Name + "." + field.Name + ": a " + t.Name + " in a table record (T[] / TableMap)";
                }
            }
        }

        private sealed class ListRecord : TableRecord
        {
            public List<double> Xs;
            protected override object Field(string key) => null;
            protected override bool IsKey(string key) => false;
        }

        private sealed class ArrayRecord : TableRecord
        {
            public double[][] Xs;
            public TableMap<string[]> Names;
            protected override object Field(string key) => null;
            protected override bool IsKey(string key) => false;
        }

        [Test]
        public void TableRecordsHoldArraysNotLists()
        {
            Assert.That(TableRecordCollectionViolations(new[] { typeof(ListRecord) }), Is.Not.Empty);
            Assert.That(TableRecordCollectionViolations(new[] { typeof(ArrayRecord), typeof(Counter1) }), Is.Empty);
            Assert.That(TableRecordCollectionViolations(typeof(Rng).Assembly.GetTypes()), Is.Empty);
        }
    }
}
