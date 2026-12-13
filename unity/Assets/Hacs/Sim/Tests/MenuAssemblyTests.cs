// Lane U-S0: the menu's assemblies and what each may reference. The menu's own core (Hacs.Menu) reads no sim; the setup screens need the sim's readers
// (muster, custom battles, rosters, army cost), so they live in Hacs.Menu.Setup, the one menu assembly that references Hacs.Sim; the screens
// (Hacs.Menu.UI) reach the sim through it. No menu assembly references the viewer, by name or by GUID (the viewer is another team's, and the menu
// and the viewer meet only through the game's request: Hacs.Menu.GameRequest).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class MenuAssemblyTests
    {
        private static string HacsRoot => Path.GetDirectoryName(SimFiles.Root);

        private static string Name(string json) => Regex.Match(json, @"""name""\s*:\s*""([^""]+)""").Groups[1].Value;

        private static List<string> References(string json)
        {
            Match list = Regex.Match(json, @"""references""\s*:\s*\[([^\]]*)\]");
            return Regex.Matches(list.Groups[1].Value, @"""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        }

        /// <summary>Every asmdef of the menu (non-test): its name, its text.</summary>
        private static Dictionary<string, string> MenuAsmdefs()
        {
            var found = new Dictionary<string, string>();
            foreach (string path in Directory.GetFiles(Path.Combine(HacsRoot, "Menu"), "*.asmdef", SearchOption.AllDirectories))
                found[Name(File.ReadAllText(path))] = File.ReadAllText(path);
            return found;
        }

        [Test]
        public void TheMenusAssemblies_AreTheseFive()
        {
            Assert.That(MenuAsmdefs().Keys.OrderBy(k => k, StringComparer.Ordinal),
                Is.EqualTo(new[] { "Hacs.Menu", "Hacs.Menu.Editor", "Hacs.Menu.Setup", "Hacs.Menu.Setup.Tests", "Hacs.Menu.Tests", "Hacs.Menu.UI" }),
                "a new menu assembly is a decision: say what it references here");
        }

        [Test]
        public void TheMenusCoreReferencesOnlyThePrefs()
        {
            Assert.That(References(MenuAsmdefs()["Hacs.Menu"]), Is.EqualTo(new[] { "Hacs.Prefs" }));
        }

        [Test]
        public void TheSetupReferencesTheSimAndTheMenuCore_AndNoUnity()
        {
            string setup = MenuAsmdefs()["Hacs.Menu.Setup"];
            Assert.That(References(setup), Is.EqualTo(new[] { "Hacs.Sim", "Hacs.Menu" }));
            Assert.That(Regex.IsMatch(setup, @"""noEngineReferences""\s*:\s*true"), Is.True, "plain view-models: no Unity type");
        }

        [Test]
        public void TheScreensReferenceTheSetup_AndTheCoreAndThePrefs_NotTheSimDirectly()
        {
            Assert.That(References(MenuAsmdefs()["Hacs.Menu.UI"]), Is.EqualTo(new[] { "Hacs.Menu", "Hacs.Menu.Setup", "Hacs.Prefs" }));
        }

        // (the viewer's assembly name, made of two parts: the sim's sources may not spell it, ViewerTests.SimSourcesDoNotMentionTheViewerNamespace)
        private static readonly string ViewerName = "Hacs." + "Viewer";

        [Test]
        public void NoMenuAssemblyReferencesTheViewer_ByNameOrByGuid()
        {
            var viewerGuids = new List<string>();
            foreach (string meta in Directory.GetFiles(Path.Combine(HacsRoot, "Viewer"), "*.asmdef.meta", SearchOption.AllDirectories))
                viewerGuids.Add(Regex.Match(File.ReadAllText(meta), @"guid:\s*([0-9a-f]+)").Groups[1].Value);
            Assert.That(viewerGuids, Is.Not.Empty, "the viewer's assemblies were found");
            foreach (KeyValuePair<string, string> asmdef in MenuAsmdefs())
            {
                Assert.That(asmdef.Value, Does.Not.Contain(ViewerName), asmdef.Key);
                foreach (string guid in viewerGuids) Assert.That(asmdef.Value, Does.Not.Contain(guid), asmdef.Key);
            }
        }

        [Test]
        public void TheSetupsSourcesNameNoViewerAndNoUnity()
        {
            string[] files = Directory.GetFiles(Path.Combine(HacsRoot, "Menu", "Setup"), "*.cs", SearchOption.TopDirectoryOnly);
            Assert.That(files, Is.Not.Empty);
            foreach (string file in files)
            {
                string code = File.ReadAllText(file);
                Assert.That(code, Does.Not.Contain(ViewerName), file);
                Assert.That(code, Does.Not.Contain("UnityEngine"), file);
                Assert.That(code, Does.Not.Contain("UnityEditor"), file);
            }
        }
    }
}
