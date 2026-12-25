// The story module's place in the build, held by test: Hacs.Story may read Hacs.Sim; Hacs.Sim never reads Hacs.Story, by reference or by
// name; the module is plain C# with no engine and no viewer; its data is the pack's.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryArchitectureTests
    {
        private static IEnumerable<string> Sources(string folder) => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);

        [Test]
        public void TheSimulationNeverNamesTheStory()
        {
            var naming = new List<string>();
            foreach (string file in Sources(StoryFiles.SimRoot))
                if (File.ReadAllText(file).Contains("Hacs.Story")) naming.Add(file);
            Assert.That(naming, Is.Empty, "sources under Assets/Hacs/Sim that name Hacs.Story");
            foreach (string asmdef in Directory.EnumerateFiles(StoryFiles.SimRoot, "*.asmdef", SearchOption.AllDirectories))
                Assert.That(File.ReadAllText(asmdef), Does.Not.Contain("Hacs.Story"), asmdef);
            string unity = Path.GetFullPath(Path.Combine(StoryFiles.Assets, ".."));
            foreach (string project in Directory.EnumerateFiles(Path.Combine(unity, "dotnet-sim"), "*.csproj", SearchOption.AllDirectories))
                Assert.That(File.ReadAllText(project), Does.Not.Contain("Story"), project);
        }

        [Test]
        public void TheSimulationsAssemblyDoesNotReferenceTheStorys()
        {
            Assembly sim = typeof(Hacs.Sim.Engine.World).Assembly;
            Assert.That(sim.GetName().Name, Is.EqualTo("Hacs.Sim"));
            Assert.That(sim.GetReferencedAssemblies().Select(a => a.Name), Has.None.EqualTo("Hacs.Story"));
            Assembly story = typeof(StoryLevel).Assembly;
            Assert.That(story.GetName().Name, Is.EqualTo("Hacs.Story"));
            Assert.That(story.GetReferencedAssemblies().Select(a => a.Name).Where(n => n.StartsWith("Hacs.", StringComparison.Ordinal)), Is.EquivalentTo(new[] { "Hacs.Sim" }));
        }

        [Test]
        public void TheStorysAsmdefReferencesOnlyTheSimulationAndNoEngine()
        {
            string asmdef = File.ReadAllText(Path.Combine(StoryFiles.StoryRoot, "Core", "Hacs.Story.asmdef"));
            Assert.That(asmdef, Does.Contain("\"noEngineReferences\": true"));
            Assert.That(asmdef, Does.Contain("\"Hacs.Sim\""));
            foreach (string other in new[] { "Hacs.Viewer", "Hacs.Menu", "Hacs.Player", "Hacs.Prefs", "Unity" })
                Assert.That(asmdef, Does.Not.Contain("\"" + other), other);
        }

        [Test]
        public void TheStorysSourcesNameNoEngineAndNoViewer()
        {
            foreach (string file in Sources(Path.Combine(StoryFiles.StoryRoot, "Core")))
            {
                string text = File.ReadAllText(file);
                foreach (string banned in new[] { "UnityEngine", "UnityEditor", "Hacs.Viewer", "Hacs.Menu", "Hacs.Player" })
                    Assert.That(text, Does.Not.Contain(banned), file);
            }
        }

        [Test]
        public void TheStoryHoldsNoStaticState()
        {
            var held = new List<string>();
            foreach (Type type in typeof(StoryLevel).Assembly.GetTypes())
            {
                if (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral || type.IsEnum || field.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                    held.Add(type.Name + "." + field.Name);
                }
            }
            Assert.That(held, Is.Empty, "static fields in Hacs.Story: a level's rules are its data, a run's state is its facts");
        }

        [Test]
        public void EveryStoryFileOfThePackHasItsMeta()
        {
            string stories = Path.Combine(StoryFiles.Content.Root, "stories");
            Assert.That(File.Exists(stories + ".meta"), "stories.meta");
            foreach (string path in Directory.EnumerateFileSystemEntries(stories, "*", SearchOption.AllDirectories))
                if (!path.EndsWith(".meta", StringComparison.Ordinal)) Assert.That(File.Exists(path + ".meta"), path + ".meta");
            foreach (string path in Directory.EnumerateFileSystemEntries(StoryFiles.StoryRoot, "*", SearchOption.AllDirectories))
                if (!path.EndsWith(".meta", StringComparison.Ordinal)) Assert.That(File.Exists(path + ".meta"), path + ".meta");
        }
    }
}
