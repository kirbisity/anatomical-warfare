// Slice D1's tripwire: `decide` (ai.js:4616, AI/AiFns.Decide.cs) cannot be proven before its callees exist, so what is held here is that
// the transliteration is complete. Tools~/decide-calls.mjs lists every call of the source's decide, showOff and sparedOnFloor
// (Tests/Golden/ai-decide-calls.json, made from the frozen src/ai.js). These tests hold:
// - every method of the seam (AiFns.DecidePending) throws NotPorted naming a function that is defined on that line of that source file, and
//   the owner the list gives it;
// - the seam's methods are exactly the list's unported callees;
// - AiFns.Decide.cs calls each callee of the list, ported or seam, exactly as often as the source does (a call deleted from the C#, or
//   one added, fails here by name).
// - with HACS_THINK_CORPUS set to ThinkParity's corpus (ORC's think.json records), where Decide stops for each man of each step, by the
//   seam method it stops at (written to HACS_DECIDE_STOPS if set): the table the join starts from. Ignored without the corpus.
// The join (C8j) deletes seam methods as it swaps them: the list is regenerated then (a ported callee is found by the script), and these
// tests hold the new one.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class AiDecideSeamTests
    {
        private static readonly string[] Owners = { "C8b6", "C8c", "C8d", "C8e", "ranged", "B5", "A2", "C7.3b", "unowned" };

        private static readonly DataNode Calls = Data.Parse(SimFiles.Read("Tests", "Golden", "ai-decide-calls.json"), "ai-decide-calls.json");

        /// <summary>The repository's root: the folder above the Sim folder that holds src/ai.js.</summary>
        private static string RepoRoot()
        {
            for (var dir = new DirectoryInfo(SimFiles.Root); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "src", "ai.js"))) return dir.FullName;
            throw new DirectoryNotFoundException("src/ai.js not found above " + SimFiles.Root);
        }

        private static string[] SourceLines(string module) => File.ReadAllText(Path.Combine(RepoRoot(), "src", module)).Replace("\r\n", "\n").Split('\n');

        private static Type Seam()
        {
            Type seam = typeof(AiFns).GetNestedType("DecidePending", BindingFlags.NonPublic);
            Assert.That(seam, Is.Not.Null, "AiFns.DecidePending is gone: the join is done, and this test with it");
            return seam;
        }

        /// <summary>The seam's methods: every static method it declares but its own exception maker.</summary>
        private static List<MethodInfo> SeamMethods()
        {
            var methods = new List<MethodInfo>();
            MethodInfo[] all = Seam().GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            for (int i = 0; i < all.Length; i++)
                if (!all[i].IsPrivate) methods.Add(all[i]);
            return methods;
        }

        private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        private static DataNode Callee(string name)
        {
            IReadOnlyList<DataNode> callees = Calls["callees"].Items;
            for (int i = 0; i < callees.Count; i++)
                if (callees[i]["name"].Text() == name) return callees[i];
            return null;
        }

        [Test]
        public void TheCallListIsOfTheFrozenSource()
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ai.js")).Replace("\r\n", "\n");
            using (SHA256 sha = SHA256.Create())
            {
                var hex = new StringBuilder();
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                Assert.That(hex.ToString(), Is.EqualTo(Calls["sha256"].Text()), "src/ai.js is not the source ai-decide-calls.json was made from: rerun unity/Tools~/decide-calls.mjs");
            }
        }

        [Test]
        public void EverySeamMethodThrowsNotPortedNamingItsSourceLineAndItsOwner()
        {
            List<MethodInfo> methods = SeamMethods();
            Assert.That(methods.Count, Is.GreaterThan(0));
            var site = new Regex(@"^not ported: ([\w/]+\.js):(\d+) (\w+) \(([\w.]+)\)$");
            var failures = new List<string>();
            for (int m = 0; m < methods.Count; m++)
            {
                MethodInfo method = methods[m];
                ParameterInfo[] parameters = method.GetParameters();
                var arguments = new object[parameters.Length];
                for (int p = 0; p < parameters.Length; p++)
                    arguments[p] = parameters[p].ParameterType.IsValueType ? Activator.CreateInstance(parameters[p].ParameterType) : null;
                Exception thrown = null;
                try
                {
                    method.Invoke(null, arguments);
                }
                catch (TargetInvocationException e)
                {
                    thrown = e.InnerException;
                }
                if (!(thrown is NotPortedException))
                {
                    failures.Add(method.Name + ": threw " + (thrown == null ? "nothing" : thrown.GetType().Name) + ", not NotPortedException");
                    continue;
                }
                Match match = site.Match(thrown.Message);
                if (!match.Success)
                {
                    failures.Add(method.Name + ": its message is not `<module>.js:<line> <name> (<owner>)`: " + thrown.Message);
                    continue;
                }
                string module = match.Groups[1].Value;
                int line = int.Parse(match.Groups[2].Value);
                string name = match.Groups[3].Value;
                string owner = match.Groups[4].Value;
                if (name != Lower(method.Name)) failures.Add(method.Name + ": names " + name);
                if (Array.IndexOf(Owners, owner) < 0) failures.Add(method.Name + ": no such owner as " + owner);
                string[] lines = SourceLines(module);
                if (line < 1 || line > lines.Length || !Regex.IsMatch(lines[line - 1], @"^(export\s+)?(function\s+" + name + @"\s*\(|const\s+" + name + @"\s*=)"))
                    failures.Add(method.Name + ": " + module + ":" + line + " does not define " + name + " in the frozen source");
                DataNode callee = Callee(name);
                if (callee == null)
                {
                    failures.Add(method.Name + ": " + name + " is not a callee of decide in ai-decide-calls.json");
                    continue;
                }
                if (callee["module"].Text() + ".js" != module || callee["line"].Int() != line || callee["lane"].Text() != owner)
                    failures.Add(method.Name + ": the call list has " + callee["module"].Text() + ".js:" + callee["line"].Int() + " (" + callee["lane"].Text() + "), the seam " + module + ":" + line + " (" + owner + ")");
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [Test]
        public void TheSeamIsExactlyTheCallListsUnportedCallees()
        {
            var seam = new List<string>();
            List<MethodInfo> methods = SeamMethods();
            for (int m = 0; m < methods.Count; m++) seam.Add("DecidePending." + methods[m].Name);
            seam.Sort(StringComparer.Ordinal);
            var listed = new List<string>();
            IReadOnlyList<DataNode> callees = Calls["callees"].Items;
            for (int i = 0; i < callees.Count; i++)
                if (callees[i]["cs"].Text().StartsWith("DecidePending.", StringComparison.Ordinal)) listed.Add(callees[i]["cs"].Text());
            listed.Sort(StringComparer.Ordinal);
            Assert.That(seam, Is.EqualTo(listed), "the seam's methods and the call list's unported callees differ (a callee ported since: delete its seam method and rerun unity/Tools~/decide-calls.mjs)");
        }

        /// <summary>
        /// The stop table: Decide on each man of each of the think corpus's records (ThinkParity's: ORC's think.json, the world as thinkAll is
        /// handed it), inside the think's field (Think.SeeingField: the floor grids and the crowd grid), each stop counted by its message. A
        /// man's Decide that ends without a stop is counted as `ran to its end`; any other exception fails. One world a step: a man's Decide
        /// may have written before it stopped, which is what the think does too (the men think one after another on one world).
        /// </summary>
        [Test]
        public void WhereDecideStopsOnTheThinkCorpus()
        {
            string corpus = Environment.GetEnvironmentVariable("HACS_THINK_CORPUS");
            if (string.IsNullOrEmpty(corpus)) Assert.Ignore("HACS_THINK_CORPUS is not set (ThinkParity's corpus directory)");
            Tables tables = HorsesFixture.T;
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            List<ThinkPair> pairs = ThinkPair.Corpus(corpus);
            Assert.That(pairs.Count, Is.GreaterThan(0), "no think records under " + corpus);
            var stops = new List<string>();
            var counts = new List<int>();
            var stepsOf = new List<int>();
            int men = 0;
            for (int p = 0; p < pairs.Count; p++)
            {
                ThinkPair pair = pairs[p];
                World world = new SnapshotCodec(tables).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(pair.Dir, pair.Before))));
                var seenThisStep = new List<string>();
                Hacs.Sim.AI.Think.SeeingField(ai, world, () =>
                {
                    for (int f = 0; f < world.Fighters.Count; f++)
                    {
                        string stop;
                        try
                        {
                            AiFns.Decide(ai, world, world.Fighters[f], pair.Dt);
                            stop = "ran to its end";
                        }
                        catch (NotPortedException e)
                        {
                            stop = e.Message;
                        }
                        men++;
                        int at = stops.IndexOf(stop);
                        if (at < 0)
                        {
                            at = stops.Count;
                            stops.Add(stop);
                            counts.Add(0);
                            stepsOf.Add(0);
                        }
                        counts[at]++;
                        if (!seenThisStep.Contains(stop))
                        {
                            seenThisStep.Add(stop);
                            stepsOf[at]++;
                        }
                    }
                });
            }
            var table = new StringBuilder();
            table.Append("| Decide stops at | men | steps |\n|---|---|---|\n");
            for (int i = 0; i < stops.Count; i++) table.Append("| ").Append(stops[i]).Append(" | ").Append(counts[i]).Append(" | ").Append(stepsOf[i]).Append(" |\n");
            table.Append("\n").Append(men).Append(" men's thinks over ").Append(pairs.Count).Append(" steps\n");
            TestContext.Out.WriteLine(table.ToString());
            string output = Environment.GetEnvironmentVariable("HACS_DECIDE_STOPS");
            if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, table.ToString());
        }

        /// <summary>AiFns.Decide.cs without its comments and without the lines that declare a method (a declaration is not a call).</summary>
        private static string DecideCode()
        {
            string[] lines = SimFiles.Read("Core", "AI", "AiFns.Decide.cs").Replace("\r\n", "\n").Split('\n');
            var code = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment);
                if (Regex.IsMatch(line, @"^\s*(public|private|internal)\s+static\s")) continue;
                code.Append(line).Append('\n');
            }
            return code.ToString();
        }

        [Test]
        public void DecideCallsEveryCalleeAsOftenAsTheSourceDoes()
        {
            string code = DecideCode();
            var failures = new List<string>();
            IReadOnlyList<DataNode> callees = Calls["callees"].Items;
            Assert.That(callees.Count, Is.GreaterThan(100), "the call list is short of decide's callees");
            for (int i = 0; i < callees.Count; i++)
            {
                DataNode callee = callees[i];
                string cs = callee["cs"].Text();
                // (Inside AiFns its own methods are called by their bare names; another class's by Class.Method.)
                string called = cs.StartsWith("AiFns.", StringComparison.Ordinal) ? cs.Substring("AiFns.".Length) : cs;
                int found = Regex.Matches(code, @"(?<![\w.])" + Regex.Escape(called) + @"\(").Count;
                int expected = callee["calls"].Int() + callee["passed"].Int();
                if (found != expected)
                    failures.Add(callee["name"].Text() + " (" + callee["module"].Text() + ".js:" + callee["line"].Int() + "): the source calls it at " + expected + " site(s), AiFns.Decide.cs has " + found + " of " + called + "(");
            }
            // (And no seam call the list lacks: a seam method called under a name the source does not call.)
            MatchCollection seamCalls = Regex.Matches(code, @"DecidePending\.(\w+)\(");
            for (int i = 0; i < seamCalls.Count; i++)
                if (Callee(Lower(seamCalls[i].Groups[1].Value)) == null) failures.Add("AiFns.Decide.cs calls DecidePending." + seamCalls[i].Groups[1].Value + ", which the source's decide does not call");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
