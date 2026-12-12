using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// Every custom element a menu UXML names (<c>hacs:Name</c>) is declared <c>[UxmlElement] public partial class</c>. Without the attribute, Unity 6's UXML
    /// cannot make it and the player shows "Unknown type" where it stands (the home title in the 2026-12-11 test build). Read from the files, so the dotnet gate runs it.
    /// </summary>
    public class UxmlElementTests
    {
        [Test]
        public void Every_element_a_uxml_names_is_declared_a_uxml_element()
        {
            string menu = Path.GetFullPath(Path.Combine(TestData.Directory, ".."));
            var named = Directory.GetFiles(menu, "*.uxml", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"<hacs:(\w+)").Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().OrderBy(name => name, System.StringComparer.Ordinal).ToList();
            Assert.That(named, Is.Not.Empty, "no hacs: element in the menu's UXML");
            string[] sources = Directory.GetFiles(menu, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();
            foreach (string name in named)
            {
                var declared = new Regex(@"\[UxmlElement[^\]]*\]\s*public\s+(sealed\s+)?partial\s+class\s+" + name + @"\b");
                Assert.That(sources.Any(source => declared.IsMatch(source)), Is.True, name + " is named in a UXML but not declared [UxmlElement] public partial class");
            }
        }
    }
}
