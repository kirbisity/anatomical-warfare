using System.IO;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>K1: the key census of the body-cycle tables (Tools~/census-tables.mjs) is present and parses.</summary>
    public class CensusTests
    {
        [Test]
        public void TableCensusIsPresentAndParses()
        {
            // Sim is unity/Assets/Hacs/Sim; the census is unity/Tools~/census/tables.json.
            string path = Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "census", "tables.json"));
            Assert.That(File.Exists(path), path);
            DataNode root = null;
            Assert.DoesNotThrow(() => root = Data.Parse(File.ReadAllText(path), "tables.json"));
            Assert.That(root["tables"].IsArray, Is.True);
            Assert.That(root["tables"].Items.Count, Is.GreaterThan(20));
        }
    }
}
