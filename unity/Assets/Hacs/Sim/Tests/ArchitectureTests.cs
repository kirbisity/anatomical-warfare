using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The rules of CORE-SEAMS.md as checks. Each rule is a function over types or text, tried on bad and good samples, then run on Hacs.Sim.</summary>
    public class ArchitectureTests
    {
        // ---- static state

        private sealed class Bad1 { public static int Counter = 1; }
        private sealed class Bad2 { public static readonly int[] Table = new int[1]; }
        private sealed class Bad3 { public static readonly List<string> Names = new List<string>(); }
        private sealed class Settable { public double X { get; set; } }
        private sealed class Bad4 { public static readonly Settable Config = new Settable(); }
        private sealed class Bad5 { public static readonly OrderedMap<string, int> Map = new OrderedMap<string, int>(); }
        private sealed class Frozen { public readonly double X = 1; public readonly string Name = "a"; }
        private sealed class Good { public const int Count = 3; public static readonly double Scale = 2.5; public static readonly string Name = "n"; public static readonly Frozen Fixed = new Frozen(); }

        /// <summary>A static field is allowed if it is a const, or readonly and of an immutable type (a number, string, enum, or a type whose every field is readonly and immutable): no mutable static state.</summary>
        private static IEnumerable<string> StaticStateViolations(IEnumerable<Type> types)
        {
            foreach (Type type in types)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral) continue;
                    if (!field.IsInitOnly) yield return type.FullName + "." + field.Name + " is a mutable static field";
                    else if (!IsImmutable(field.FieldType)) yield return type.FullName + "." + field.Name + " is static readonly of the mutable type " + field.FieldType.Name;
                }
        }

        private static bool IsImmutable(Type type)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)) return true;
            if (type.IsArray || typeof(IEnumerable).IsAssignableFrom(type)) return false;
            return type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).All(f => f.IsInitOnly && IsImmutable(f.FieldType));
        }

        private static IEnumerable<Type> SimTypes() =>
            typeof(Rng).Assembly.GetTypes().Where(t => t.Namespace != null && t.Namespace.StartsWith("Hacs.Sim", StringComparison.Ordinal) && !t.Namespace.StartsWith("Hacs.Sim.Tests", StringComparison.Ordinal)
                && !t.IsDefined(typeof(CompilerGeneratedAttribute), false) && !(t.DeclaringType != null && t.DeclaringType.IsDefined(typeof(CompilerGeneratedAttribute), false)));

        [Test]
        public void StaticStateCheckCatchesMutableStaticsAndAllowsImmutableOnes()
        {
            foreach (Type bad in new[] { typeof(Bad1), typeof(Bad2), typeof(Bad3), typeof(Bad4), typeof(Bad5) })
                Assert.That(StaticStateViolations(new[] { bad }).Count(), Is.EqualTo(1), bad.Name);
            Assert.That(StaticStateViolations(new[] { typeof(Good) }), Is.Empty);
        }

        [Test]
        public void NoMutableStaticStateInHacsSim_OnlyConstOrStaticReadonlyOfAnImmutableType()
        {
            Assert.That(SimTypes().Any(), Is.True);
            Assert.That(StaticStateViolations(SimTypes()), Is.Empty);
        }

        // ---- source scan

        private static readonly Regex NonCode = new Regex(@"//[^\n]*|/\*.*?\*/|@""(?:[^""]|"""")*""|""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)+'", RegexOptions.Singleline);
        private static readonly Regex Float = new Regex(@"\bfloat\b(?!\s*(?:\[\s*\])?\s*\w*F32\b)");
        private static readonly string[] Banned = { @"Math\.Round\(", @"System\.Random\b", @"\bnew\s+Random\s*\(", @"DateTime\.(?:Now|UtcNow)\b", @"UnityEngine" };

        /// <summary>Banned in Hacs.Sim code (comments and strings aside): Math.Round (banker's rounding: use Js.Round), .Sort( (unstable: Js.StableSort; only Js.cs may name it), float outside names ending F32, System.Random, DateTime.Now, UnityEngine.</summary>
        private static IEnumerable<string> SourceViolations(string file, string source)
        {
            string code = NonCode.Replace(source, " ");
            foreach (string pattern in Banned)
                if (Regex.IsMatch(code, pattern)) yield return file + ": " + pattern;
            if (Regex.IsMatch(code, @"\.Sort\(") && Path.GetFileName(file) != "Js.cs") yield return file + ": .Sort(";
            if (Float.IsMatch(code)) yield return file + ": float outside a name ending F32";
        }

        [TestCase("var x = Math.Round(y);", 1)]
        [TestCase("list.Sort(cmp);", 1)]
        [TestCase("Array.Sort(a);", 1)]
        [TestCase("float x = 1;", 1)]
        [TestCase("var y = (float)x;", 1)]
        [TestCase("float[] a;", 1)]
        [TestCase("var r = new System.Random(1);", 1)]
        [TestCase("var r = new Random(1);", 1)]
        [TestCase("var t = DateTime.Now;", 1)]
        [TestCase("using UnityEngine;", 1)]
        [TestCase("float groundF32;", 0)]
        [TestCase("float[] floorF32;", 0)]
        [TestCase("// Math.Round( float UnityEngine\n/* list.Sort( */ var s = \"Math.Round( float \";", 0)]
        public void SourceScanCatchesWhatItBans(string source, int count)
        {
            Assert.That(SourceViolations("X.cs", source).Count(), Is.EqualTo(count));
        }

        [Test]
        public void SourceScanAllowsSortOnlyInJsCs()
        {
            Assert.That(SourceViolations("Js.cs", "list.Sort(c);"), Is.Empty);
        }

        [Test]
        public void HacsSimSourceHasNoBannedCalls_NoMathRound_NoListSort_NoFloat_NoSystemRandom_NoDateTimeNow_NoUnityEngine()
        {
            string[] files = Directory.GetFiles(Path.Combine(SimFiles.Root, "Core"), "*.cs", SearchOption.AllDirectories);
            Assert.That(files.Length, Is.GreaterThan(4));
            var violations = files.SelectMany(f => SourceViolations(f, File.ReadAllText(f))).ToList();
            Assert.That(violations, Is.Empty);
        }
    }
}
