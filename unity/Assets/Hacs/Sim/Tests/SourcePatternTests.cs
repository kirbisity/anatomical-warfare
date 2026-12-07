using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Source patterns of the port that compile and read like the JS but mean something else. Each is a regex over the code of Core (comments
    /// and strings aside), tried on bad and good samples, then run on every file.
    /// </summary>
    public class SourcePatternTests
    {
        /// <summary>
        /// `!x == true` and the like: C#'s `!` binds tighter than `==` and lifts over a nullable, so on a `bool?` that is absent `!x` is null and
        /// `!x == true` is false, where the JS `!x` (absent: undefined) is true. (C7.3b part 2: `!spec.Art == true` made every blow without
        /// `art` cost nothing.) The JS's `!x` on a `bool?` is `x != true`; `x == true` is `x === true`.
        /// </summary>
        private static readonly Regex NegatedCompare = new Regex(@"![A-Za-z_][A-Za-z0-9_.?]*(\([^)]*\))? *[=!]= *(true|false)\b");

        /// <summary>A line with its `//` comment and the text of its string and char literals taken out (the quotes kept).</summary>
        private static string CodeOf(string line)
        {
            var code = new StringBuilder(line.Length);
            char quote = '\0';
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quote != '\0')
                {
                    if (c == '\\' && i + 1 < line.Length) { i++; continue; }
                    if (c == quote) { quote = '\0'; code.Append(c); }
                    continue;
                }
                if (c == '/' && i + 1 < line.Length && line[i + 1] == '/') break;
                if (c == '"' || c == '\'') quote = c;
                code.Append(c);
            }
            return code.ToString();
        }

        private static IEnumerable<string> NegatedCompares(string file, string source)
        {
            string[] lines = source.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match hit = NegatedCompare.Match(CodeOf(lines[i]));
                if (hit.Success) yield return file + ":" + (i + 1) + ": `" + hit.Value + "` (on a bool? `!x` is null when x is: the JS's `!x` is `x != true`)";
            }
        }

        [TestCase("double cost = spec != null && !spec.Art == true ? 1 : 0;")]
        [TestCase("if (!fighter.Player == false) Go();")]
        [TestCase("if (!Truthy(x) == true) Go();")]
        [TestCase("bool b = !a?.B != true;")]
        [TestCase("bool b = !a.B==false;")]
        public void TheNegatedCompareIsFound(string line)
        {
            Assert.That(new List<string>(NegatedCompares("x.cs", line)), Has.Count.EqualTo(1), line);
        }

        [TestCase("double cost = spec != null && spec.Art != true ? 1 : 0;")]
        [TestCase("if (fighter.Player != true && !spec.Art.HasValue) Go();")]
        [TestCase("bool b = a != true || x == false;")]
        [TestCase("bool b = !(a == true);")]
        [TestCase("Go(); // not `!spec.Art == true`")]
        [TestCase("string s = \"!spec.Art == true\";")]
        public void TheRightFormsAreNot(string line)
        {
            Assert.That(new List<string>(NegatedCompares("x.cs", line)), Is.Empty, line);
        }

        [Test]
        public void NoNegatedCompareInCore()
        {
            string[] files = Directory.GetFiles(Path.Combine(SimFiles.Root, "Core"), "*.cs", SearchOption.AllDirectories);
            Assert.That(files.Length, Is.GreaterThan(100), "the Core sources were found");
            var found = new List<string>();
            for (int f = 0; f < files.Length; f++) found.AddRange(NegatedCompares(files[f], File.ReadAllText(files[f])));
            Assert.That(found, Is.Empty, string.Join("\n", found));
        }
    }
}
